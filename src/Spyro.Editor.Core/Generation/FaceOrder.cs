using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Which face is painted over which. The games have no depth buffer: they sort faces by the distance of their middles, so a
/// piece of floor whose middle is nearer than a stone's side is painted over the stone's foot, and the stone seems to hang in the air.
/// Their own levels say it face by face (<see cref="AuthoredSurface.Order"/>): 58 % of Spyro the Dragon's flat ground has 1 and 28 %
/// 2-7, 71 % of the other two games' has it odd, 80-88 % of walls and 91-93 % of slopes have 0; ground a wall stands on has 1-3.</summary>
internal static class FaceOrder
{
    /// <summary>For tests: random levels without it, as up to 1.0.4 (a floor could cover the foot of what stands on it).</summary>
    internal static bool Off { get; set; }

    /// <summary>Flat ground 1; ground under the foot of a thing (a tree, a stone, a building) 2, a big piece of it 3; water, lava and ooze
    /// at least as much as the ground at their shore (<see cref="Shores"/>); all else 0.</summary>
    /// <param name="own">The faces of whole places, by <see cref="AuthoredSurface.Id"/>: they keep what their own level gave them, and only get
    /// more where something is stood on them.</param>
    public static void Set(List<AuthoredSurface> surfaces, IReadOnlySet<string>? own = null)
    {
        if (Off) return;
        const int G = 128; const double Foot = 60, Step = 24;
        static (int, int) Key(double x, double y) => ((int)Math.Floor(x / G), (int)Math.Floor(y / G));
        // Where things stand: points along the sides of their lowest faces, and the middle of each thing.
        var feet = new Dictionary<(int, int), List<Vector3f>>();
        void Stand(double x, double y, double z)
        {
            var key = Key(x, y); if (!feet.TryGetValue(key, out var l)) feet[key] = l = [];
            l.Add(new((float)x, (float)y, (float)z));
        }
        foreach (var thing in surfaces.Where(s => s.Group != null).GroupBy(s => s.Group!, StringComparer.Ordinal))
        {
            double low = thing.Min(s => s.Vertices.Min(v => v.Z)) + Foot, x = 0, y = 0; int n = 0;
            foreach (var s in thing)
                for (int k = 0; k < s.Vertices.Length; k++)
                {
                    var (a, b) = (s.Vertices[k], s.Vertices[(k + 1) % s.Vertices.Length]);
                    if (a.Z > low || b.Z > low) continue;
                    double length = Math.Sqrt((a.X - b.X) * (double)(a.X - b.X) + (a.Y - b.Y) * (double)(a.Y - b.Y)); int steps = Math.Clamp((int)(length / Step), 1, 40);
                    for (int q = 0; q < steps; q++) { double t = q / (double)steps; Stand(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t); }
                    x += a.X; y += a.Y; n++;
                }
            if (n > 0) Stand(x / n, y / n, low - Foot);
        }
        for (int i = 0; i < surfaces.Count; i++)
        {
            var s = surfaces[i];
            if (s.Group != null || s.Kind != null || s.Job is { } job && TextureNature.IsLiquidJob(job)) continue;
            var normal = LevelPaint.Normal(s.Vertices); double length = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y + normal.Z * normal.Z);
            double up = length > 0 ? normal.Z / length * (s.FrontReversed ? -1 : 1) : 0;
            if (up < 0.35) continue;
            int order = own?.Contains(s.Id) == true ? s.Order : up > 0.9 ? 1 : 0;
            if (Stands(s.Vertices))
            {
                double side = Enumerable.Range(0, s.Vertices.Length).Max(k => { var (a, b) = (s.Vertices[k], s.Vertices[(k + 1) % s.Vertices.Length]); return Math.Sqrt((a.X - b.X) * (double)(a.X - b.X) + (a.Y - b.Y) * (double)(a.Y - b.Y)); });
                order = Math.Max(order, side > 150 ? 3 : 2);
            }
            if (order > 0) surfaces[i] = s with { Order = order };
        }
        if (FarSea.On) Shores(surfaces, own);

        bool Stands(Vector3f[] c)
        {
            var (i0, j0) = Key(c.Min(v => v.X), c.Min(v => v.Y)); var (i1, j1) = Key(c.Max(v => v.X), c.Max(v => v.Y));
            for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++)
                foreach (var p in feet.GetValueOrDefault((i, j)) ?? [])
                    for (int t = 2; t < c.Length; t++)
                    {
                        var (a, b, d) = (c[0], c[t - 1], c[t]);
                        double det = (b.X - a.X) * (double)(d.Y - a.Y) - (b.Y - a.Y) * (double)(d.X - a.X); if (Math.Abs(det) < 1e-6) continue;
                        double u = ((p.X - a.X) * (d.Y - a.Y) - (p.Y - a.Y) * (d.X - a.X)) / det, v = ((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X)) / det;
                        if (u < -0.02 || v < -0.02 || u + v > 1.02) continue;
                        if (Math.Abs(a.Z + u * (b.Z - a.Z) + v * (d.Z - a.Z) - p.Z) < 90) return true;
                    }
            return false;
        }
    }

    /// <summary>The most a liquid gets: what lies close under its surface has 7 (<see cref="TerrainMesher"/>) and stays behind it.</summary>
    private const int MostWet = 5;

    /// <summary>A liquid is never taken for nearer than the bank beside it. With the camera low over a bank that has 1 to 3, the water
    /// beyond its edge (0) was painted over the bank in jagged pieces that came and went as Spyro ran: a homeworld's shore by its bridge,
    /// 2026-12-26. (Year of the Dragon's own water has 1 and the ground under it 2.) A whole place's own liquid keeps what its level gave it.</summary>
    private static void Shores(List<AuthoredSurface> surfaces, IReadOnlySet<string>? own)
    {
        const int Cell = 64; const double Step = 32, Below = 8;
        static int At(double v) => (int)Math.Floor(v / Cell);
        static bool Wet(AuthoredSurface s) => s.Group == null && (s.Job is { } job && TextureNature.IsLiquidJob(job) || TextureNature.LiquidOf(s.Kind) != null);
        static double Up(AuthoredSurface s)
        {
            var n = LevelPaint.Normal(s.Vertices); double length = Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
            return length > 0 ? n.Z / length * (s.FrontReversed ? -1 : 1) : 0;
        }
        // The rims of the dry ground, by where they run: the height and what the ground says.
        var rims = new Dictionary<(int, int), List<(double Z, int Order)>>();
        foreach (var s in surfaces)
        {
            if (s.Order is 0 or > MostWet || s.Group != null || Wet(s) || Up(s) < 0.35) continue;
            for (int k = 0; k < s.Vertices.Length; k++)
            {
                var (a, b) = (s.Vertices[k], s.Vertices[(k + 1) % s.Vertices.Length]);
                int steps = Math.Clamp((int)(Math.Sqrt((a.X - b.X) * (double)(a.X - b.X) + (a.Y - b.Y) * (double)(a.Y - b.Y)) / Step), 1, 40);
                for (int q = 0; q < steps; q++)
                {
                    double t = q / (double)steps; var key = (At(a.X + (b.X - a.X) * t), At(a.Y + (b.Y - a.Y) * t));
                    if (!rims.TryGetValue(key, out var l)) rims[key] = l = [];
                    l.Add((a.Z + (b.Z - a.Z) * t, s.Order));
                }
            }
        }
        for (int i = 0; i < surfaces.Count; i++)
        {
            var s = surfaces[i];
            if (!Wet(s) || own?.Contains(s.Id) == true || Up(s) < 0.9) continue;
            double z = s.Vertices.Average(v => v.Z); int order = 1;
            for (int x = At(s.Vertices.Min(v => v.X)) - 1; x <= At(s.Vertices.Max(v => v.X)) + 1; x++)
                for (int y = At(s.Vertices.Min(v => v.Y)) - 1; y <= At(s.Vertices.Max(v => v.Y)) + 1; y++)
                    foreach (var rim in rims.GetValueOrDefault((x, y)) ?? [])
                        if (rim.Order > order && rim.Z >= z - Below) order = rim.Order;
            if (order > s.Order) surfaces[i] = s with { Order = order };
        }
    }
}
