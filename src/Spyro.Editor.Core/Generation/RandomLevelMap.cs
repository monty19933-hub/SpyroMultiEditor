using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Map annotations for the Random Level preview only. They never enter the saved scene.</summary>
public static class RandomLevelMap
{
    internal const float Units = 30;
    private static readonly Rgba32 Ink = new(16, 20, 35, 255), White = new(255, 251, 232, 255),
        Start = new(80, 246, 255, 255), Detour = new(255, 157, 222, 255);

    // Sample each triangle on the same north-up grid as the texture preview. Interpolate
    // ramps and take the upper surface at crossings, independent of the order of the faces.
    internal static Rgba32[] Elevation(int width, int height, float left, float bottom,
        IEnumerable<(Vector3f[] Points, SurfaceRole Role)> floors)
    {
        var z = new float[width * height];
        Array.Fill(z, float.NegativeInfinity);
        var roles = new SurfaceRole[z.Length];
        foreach (var (points, role) in floors)
            for (int j = 2; j < points.Length; j++)
            {
                var a = points[0]; var b = points[j - 1]; var c = points[j];
                float bx = b.X - a.X, by = b.Y - a.Y, cx = c.X - a.X, cy = c.Y - a.Y;
                float det = bx * cy - cx * by;
                if (Math.Abs(det) < 0.001f) continue;
                int Col(float x) => Math.Clamp((int)((x - left) / Units), 0, width - 1);
                int Row(float y) => Math.Clamp((int)((y - bottom) / Units), 0, height - 1);
                int x0 = Col(Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Col(Math.Max(a.X, Math.Max(b.X, c.X)));
                int y0 = Row(Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Row(Math.Max(a.Y, Math.Max(b.Y, c.Y)));
                for (int row = y0; row <= y1; row++)
                    for (int col = x0; col <= x1; col++)
                    {
                        float dx = left + (col + 0.5f) * Units - a.X, dy = bottom + (row + 0.5f) * Units - a.Y;
                        float u = (dx * cy - dy * cx) / det, v = (dy * bx - dx * by) / det;
                        if (u < 0 || v < 0 || u + v > 1.00001f) continue;
                        int i = (height - row - 1) * width + col;
                        float h = a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z);
                        if (h < z[i] || h == z[i] && !Liquid(role)) continue;
                        z[i] = h;
                        roles[i] = role;
                    }
            }
        static bool Liquid(SurfaceRole r) => r is SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo;
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        for (int i = 0; i < z.Length; i++)
            if (float.IsFinite(z[i]) && !Liquid(roles[i])) { low = Math.Min(low, z[i]); high = Math.Max(high, z[i]); }
        var pixels = new Rgba32[z.Length];
        for (int i = 0; i < z.Length; i++)
        {
            if (!float.IsFinite(z[i])) { pixels[i] = new(24, 28, 40, 255); continue; }
            float t = high > low ? (z[i] - low) / (high - low) : 0.5f;
            pixels[i] = roles[i] switch
            {
                SurfaceRole.Water => new(54, 128, 238, 255),
                SurfaceRole.Lava or SurfaceRole.Goo => new(255, 103, 59, 255),
                _ => new((byte)(23 + 219 * t * t), (byte)(90 + 148 * t), (byte)(89 + 92 * t), 255)
            };
        }
        return pixels;
    }

    public sealed record Route(string Name, Vector3f[] Points, int Crossings, bool Water)
    {
        // A gap in the floor walk uses the jump/glide search. This excludes
        // ordinary steps and single-cell seams in the triangulation.
        internal static bool Crossing(Vector3f a, Vector3f b) =>
            Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) > 2 * LevelFill.Cell;
    }

    /// <summary>Compute both map layers from the same returnable floor survey.
    /// Keep only the displayed lines, so inspecting different routes is cheap.</summary>
    public static (IReadOnlyList<Vector3f[]> Climbs, IReadOnlyList<Route> Routes) Survey(SceneDocument scene)
    {
        var grid = new LevelFill.FloorGrid(scene);
        Dictionary<LevelFill.FloorGrid.Place, LevelFill.FloorGrid.Place> parents = [];
        var walk = grid.PreviewWalk(scene.Spawn, scene.Swimming, parents);
        var climbs = StairTrails.Find(grid, walk.Keys, scene.Spawn, 14, p =>
            MathF.Pow(p.X - scene.Spawn.X, 2) + MathF.Pow(p.Y - scene.Spawn.Y, 2) >= 400 * 400);
        List<Route> routes = [];
        if (walk.Count == 0) return (climbs, routes);
        var dry = walk.Keys.Where(c => !grid.IsWater(c)).OrderByDescending(c => walk[c]).ToList();
        HashSet<LevelFill.FloorGrid.Place> shown = [];
        void Trace(LevelFill.FloorGrid.Place here, string name)
        {
            if (walk[here] < 40 || !shown.Add(here)) return;
            List<Vector3f> points = [grid.Point(here)];
            int gaps = 0;
            bool water = false;
            while (parents.TryGetValue(here, out var prev))
            {
                var p = grid.Point(prev);
                if (Route.Crossing(points[^1], p)) gaps++;
                water |= grid.IsWater(prev);
                points.Add(p);
                here = prev;
            }
            points.Reverse();
            routes.Add(new(name, [.. points], gaps, water));
        }
        if (dry.Count > 0) Trace(dry[0], "Far side");
        foreach (var mark in RewardLandmarks.FromScene(scene) ?? [])
        {
            // A rounded ledge can move the final step off the design mark.
            // Never snap across a storey or to the water below a bridge.
            LevelFill.FloorGrid.Place? best = null;
            float limit = 144 * 144;
            foreach (var c in dry)
            {
                var p = grid.Point(c);
                float x = p.X - mark.At.X, y = p.Y - mark.At.Y, z = p.Z - mark.At.Z;
                float d = x * x + y * y + 4 * z * z;
                if (Math.Abs(z) > 40 || d >= limit) continue;
                limit = d;
                best = c;
            }
            if (best is { } tip)
                Trace(tip, mark.Kind switch { "top" => "Lookout", "end" => "Branch", _ => "Nook" });
        }
        return (climbs, routes);
    }

    // The enlarged image is centred with uniform scaling. Include the letterbox
    // margins and the north-up Y flip when selecting a destination.
    public static int Pick(RandomLevelResult level, IReadOnlyList<Route> routes,
        double width, double height, double x, double y)
    {
        if (width <= 0 || height <= 0) return -1;
        double scale = Math.Min(width / level.MapWidth, height / level.MapHeight);
        x = (x - (width - level.MapWidth * scale) / 2) / scale;
        y = (y - (height - level.MapHeight * scale) / 2) / scale;
        if (x < 0 || x >= level.MapWidth || y < 0 || y >= level.MapHeight) return -1;
        var (left, bottom) = Origin(level.Scene);
        int best = -1;
        double radius = Math.Max(9, 16 / scale);
        double limit = radius * radius;
        for (int i = 0; i < routes.Count; i++)
        {
            var p = routes[i].Points[^1];
            double dx = (p.X - left) / Units - x, dy = level.MapHeight - (p.Y - bottom) / Units - y;
            double d = dx * dx + dy * dy;
            if (d < limit) { limit = d; best = i; }
        }
        return best;
    }

    private static (float Left, float Bottom) Origin(SceneDocument scene) =>
        (scene.Surfaces.Min(f => f.Vertices.Min(v => v.X)), scene.Surfaces.Min(f => f.Vertices.Min(v => v.Y)));

    // PlayFloor is the ordinary terrain used by the layout study. A charge
    // ramp has a special collision kind, and a fitted bridge is scenery. Both
    // carry the walk. Omit railings, decorative shells and the deck underside.
    internal static bool ExtraFloor(AuthoredSurface surface, string? group)
    {
        if (surface.NoCollision) return false;
        if (surface.Kind == AuthoredSurfaceKind.Supercharge) return true;
        if (surface.Kind != null || group?.StartsWith("bridge ", StringComparison.Ordinal) != true) return false;
        var v = surface.Vertices;
        for (int i = 2; i < v.Length; i++)
        {
            var a = v[0]; var b = v[i - 1]; var c = v[i];
            float x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z;
            float u = c.X - a.X, w = c.Y - a.Y, h = c.Z - a.Z;
            float nx = y * h - z * w, ny = z * u - x * h, nz = x * w - y * u;
            float up = surface.TwoSided ? Math.Abs(nz) : surface.FrontReversed ? -nz : nz;
            if (up > 0 && up >= 0.75f * MathF.Sqrt(nx * nx + ny * ny + nz * nz)) return true;
        }
        return false;
    }

    // On the first game's height map, a blue patch promises a swimming
    // surface. Use the hazard colour for ordinary water, even when the user
    // deliberately gives a moat the same material as the lake.
    internal static SurfaceRole HeightRole(SurfaceRole role, AuthoredSurfaceKind? kind, bool swimming, bool markWaterHazards)
        => markWaterHazards && role == SurfaceRole.Water && (!swimming || kind != AuthoredSurfaceKind.SwimWater)
            ? SurfaceRole.Goo : role;

    public static Rgba32[] Annotate(RandomLevelResult level, bool details, bool elevation = false,
        IReadOnlyList<Vector3f[]>? climbs = null, Route? route = null, bool markWaterHazards = false)
    {
        int width = level.MapWidth, height = level.MapHeight;
        var scene = level.Scene;
        var (left, bottom) = Origin(scene);
        bool Marker(int i) => level.Map[i] is { R: 255, G: 0, B: 0 } or { R: 255, G: 236, B: 96 };
        var pixels = elevation
            ? Elevation(width, height, left, bottom, Enumerable.Range(0, level.Faces.Count)
                .Where(k => level.PlayFloor[k] || ExtraFloor(scene.Surfaces[k], level.Faces[k].Group) || !level.Faces[k].Wall &&
                    level.Faces[k].Role is SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo)
                .Select(k => (scene.Surfaces[k].Vertices, HeightRole(level.Faces[k].Role, scene.Surfaces[k].Kind, scene.Swimming, markWaterHazards))))
            : level.Map.ToArray();
        if (elevation)
            for (int i = 0; i < pixels.Length; i++)
                if (Marker(i)) pixels[i] = level.Map[i];
        (int X, int Y) Pixel(Vector3f p) => ((int)((p.X - left) / Units), height - 1 - (int)((p.Y - bottom) / Units));
        void Paint(int x, int y, Rgba32 colour)
        {
            if ((uint)x >= width || (uint)y >= height) return;
            int i = y * width + x;
            // Keep the generator's fault markers and doorway bars legible.
            if (Marker(i)) return;
            pixels[i] = colour;
        }
        if (details)
        {
            foreach (var path in scene.Ways ?? [])
                foreach (var p in path)
                {
                    var (x, y) = Pixel(p);
                    Paint(x - 1, y, Ink); Paint(x + 1, y, Ink);
                    Paint(x, y - 1, Ink); Paint(x, y + 1, Ink);
                    Paint(x, y, White);
                }
            foreach (var mark in RewardLandmarks.FromScene(scene) ?? [])
            {
                var (x, y) = Pixel(mark.At);
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int radius = Math.Abs(dx) + Math.Abs(dy);
                        if (radius <= 3) Paint(x + dx, y + dy, radius == 2 ? Detour : Ink);
                    }
            }
        }

        // A connected line with dots for each landing and a chevron at the high end.
        foreach (var run in climbs ?? [])
        {
            if (run.Length < 2) continue;
            var (x, y) = Pixel(run[0]);
            var (tx, ty) = Pixel(run[^1]);
            int dx = Math.Sign(tx - x), dy = Math.Sign(ty - y);
            int steps = Math.Max(Math.Abs(tx - x), Math.Abs(ty - y));
            if (steps == 0) continue;
            var lime = new Rgba32(194, 255, 76, 255);
            void Dot(int a, int b, int r, Rgba32 color)
            {
                for (int i = -r; i <= r; i++)
                    for (int j = -r; j <= r; j++)
                        if (Math.Abs(i) + Math.Abs(j) <= r) Paint(a + i, b + j, color);
            }
            for (int pass = 1; pass >= 0; pass--)
            {
                var color = pass == 1 ? Ink : lime;
                for (int i = 0; i <= steps; i++) Dot(x + i * dx, y + i * dy, pass, color);
                foreach (var p in run.SkipLast(1))
                {
                    var (a, b) = Pixel(p);
                    Dot(a, b, pass + 1, color);
                }
                for (int i = 0; i <= (dx * dy == 0 ? 3 : 2); i++)
                {
                    Dot(tx - i * (dx + dy), ty - i * (dy - dx), pass, color);
                    Dot(tx - i * (dx - dy), ty - i * (dy + dx), pass, color);
                }
            }
        }
        if (route is { Points.Length: > 1 })
        {
            // Keep the route legible over light ground, dark terrain and climbs.
            // A dashed line spans only the segments with no adjacent foothold.
            var trace = new Rgba32(75, 229, 255, 255);
            for (int border = 1; border >= 0; border--)
                for (int k = 1; k < route.Points.Length; k++)
                {
                    var a = route.Points[k - 1]; var b = route.Points[k];
                    var (x, y) = Pixel(a); var (tx, ty) = Pixel(b);
                    int steps = Math.Max(1, Math.Max(Math.Abs(tx - x), Math.Abs(ty - y)));
                    bool gap = Route.Crossing(a, b);
                    for (int i = 0; i <= steps; i++)
                    {
                        int cx = x + (int)Math.Round((tx - x) * (double)i / steps);
                        int cy = y + (int)Math.Round((ty - y) * (double)i / steps);
                        for (int u = -border; u <= border; u++)
                            for (int v = -border; v <= border; v++)
                                Paint(cx + u, cy + v, border == 1 || gap && i % 4 >= 2 && i < steps ? Ink : trace);
                    }
                }
            var (ex, ey) = Pixel(route.Points[^1]);
            for (int i = -6; i <= 6; i++)
                for (int j = -6; j <= 6; j++)
                {
                    int r = i * i + j * j;
                    if (r <= 36) Paint(ex + i, ey + j, r <= 5 ? White : r is >= 13 and <= 26 ? trace : Ink);
                }
        }
        var origin = Pixel(scene.Spawn);
        double angle = scene.Heading * Math.Tau / 256, fx = Math.Cos(angle), fy = -Math.Sin(angle);
        double scale = Math.Clamp(Math.Max(width, height) / 255.0, 0.8, 2);
        int extent = (int)Math.Ceiling(10 * scale);
        for (int dy = -extent; dy <= extent; dy++)
            for (int dx = -extent; dx <= extent; dx++)
            {
                double along = (dx * fx + dy * fy) / scale, across = Math.Abs(dy * fx - dx * fy) / scale;
                double inside = Math.Min(8 - along - 2 * across, along + 1.5 + 0.5 * across);
                if (inside >= -1.6) Paint(origin.X + dx, origin.Y + dy, inside < 0.2 ? Ink : Start);
            }
        return pixels;
    }
}
