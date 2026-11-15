using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Evidence pictures of a level as the editor's view shows it, edits applied (Spyro2Export.Preview, then
/// Spyro2Scene): a software render of the faces within a radius of a point, seen from above or obliquely from a
/// heading, each face's picture modulated by its corner colours (texel x colour / 128) as the PlayStation does, with the
/// start ring and the objects. (Adapted from the reader's Spyro2LevelSmoke Render.)</summary>
internal static class View
{
    public static async Task<int> RunAsync(string bin, string editsPath, string levelName, float cx, float cy, float radius, string output, int heading)
    {
        var disc = new Spyro2Disc(bin);
        var level = Spyro2Levels.Find(levelName);
        var edits = File.Exists(editsPath) ? Spyro2Edits.Read(editsPath).Find(level.Index) : null;
        var data = edits is null ? Spyro2LevelData.Read(disc, level) : Spyro2Export.Preview(disc, level, edits).Level;
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-view-" + Guid.NewGuid().ToString("N"));
        try
        {
            var scene = await Spyro2Scene.BuildAsync(data, folder);
            var pictures = scene.Pictures.ToDictionary(p => p.Key, p => data.Picture(p.Key));
            var surfaces = scene.Scene.Surfaces.Where(s => { float x = s.Vertices.Average(v => v.X) - cx, y = s.Vertices.Average(v => v.Y) - cy; return x * x + y * y <= radius * radius; }).ToList();
            var (image, w, h) = Draw(scene, surfaces, pictures, 900, heading);
            await TerrainTexturePngWriter.WriteRgbaAsync(output, w, h, image);
            Console.WriteLine($"{level.Name}: {surfaces.Count} faces drawn to {output}");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        return 0;
    }

    /// <summary>heading &lt; 0: from above (north up); else looking along that heading byte, 35 degrees down.</summary>
    private static (double U, double V, double D) Project(Vector3f p, int heading)
    {
        if (heading < 0) return (p.X, -p.Y, p.Z);
        double a = heading / 256.0 * 2 * Math.PI, fx = Math.Cos(a), fy = Math.Sin(a);
        double forward = p.X * fx + p.Y * fy, right = p.X * fy - p.Y * fx;
        const double s = 0.5736, k = 0.8192;
        return (right, -(forward * s + p.Z * k), -forward * k + p.Z * s);
    }

    private static (Rgba32[] Image, int W, int H) Draw(Spyro2SceneResult scene, List<AuthoredSurface> surfaces, Dictionary<int, Rgba32[]> pictures, int width, int heading)
    {
        var all = surfaces.SelectMany(s => s.Vertices).Select(v => Project(v, heading)).ToList();
        double u0 = all.Min(p => p.U), u1 = all.Max(p => p.U), v0 = all.Min(p => p.V), v1 = all.Max(p => p.V);
        double scale = (width - 16) / Math.Max(1, u1 - u0);
        int height = Math.Clamp((int)((v1 - v0) * scale) + 16, 64, 1400);
        if ((v1 - v0) * scale > height - 16) scale = (height - 16) / (v1 - v0);
        var img = new Rgba32[width * height];
        var depth = new double[width * height];
        Array.Fill(depth, double.NegativeInfinity);
        var sky = scene.Scene.SkyColor;
        for (int i = 0; i < img.Length; i++) img[i] = new((byte)(sky.R / 3 + 20), (byte)(sky.G / 3 + 20), (byte)(sky.B / 3 + 20), 255);
        (double X, double Y, double D) Screen(Vector3f p) { var (u, v, d) = Project(p, heading); return (8 + (u - u0) * scale, 8 + (v - v0) * scale, d); }
        (double, double)[] uvQuad = [(0, 63.99), (63.99, 63.99), (63.99, 0), (0, 0)];
        foreach (var s in surfaces)
        {
            var picture = s.Material is { } m && pictures.TryGetValue(m.TextureId, out var pic) ? pic : null;
            var colours = s.NearColors ?? [.. Enumerable.Repeat(s.Color, s.Vertices.Length)];
            var a = s.Vertices[0]; var b = s.Vertices[1]; var c = s.Vertices[2];
            double nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z), nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            double light = len == 0 ? 1 : 0.55 + 0.45 * Math.Abs(nz / len) + 0.15 * (nx - ny) / len;
            int[][] tris = s.Vertices.Length == 4 ? [[0, 1, 2], [0, 2, 3]] : [[0, 1, 2]];
            foreach (var t in tris)
            {
                var p = t.Select(k => Screen(s.Vertices[k])).ToArray();
                var uv = t.Select(k => s.Vertices.Length == 4 ? uvQuad[k] : uvQuad[k + 1]).ToArray();
                var col = t.Select(k => colours[k]).ToArray();
                Fill(img, depth, width, height, p, uv, col, picture, light);
            }
        }
        var start = Screen(scene.Data.Start);
        Ring(img, width, height, start.X, start.Y, 7, new(255, 255, 255, 255));
        return (img, width, height);
    }

    private static void Fill(Rgba32[] img, double[] depth, int w, int h, (double X, double Y, double D)[] p, (double U, double V)[] uv, ColorRgba[] col, Rgba32[]? picture, double light)
    {
        int x0 = (int)Math.Max(0, Math.Floor(p.Min(q => q.X))), x1 = (int)Math.Min(w - 1, Math.Ceiling(p.Max(q => q.X)));
        int y0 = (int)Math.Max(0, Math.Floor(p.Min(q => q.Y))), y1 = (int)Math.Min(h - 1, Math.Ceiling(p.Max(q => q.Y)));
        double det = (p[1].X - p[0].X) * (p[2].Y - p[0].Y) - (p[2].X - p[0].X) * (p[1].Y - p[0].Y);
        if (Math.Abs(det) < 1e-9) return;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double px = x + 0.5, py = y + 0.5;
                double l1 = ((p[1].X - px) * (p[2].Y - py) - (p[2].X - px) * (p[1].Y - py)) / det;
                double l2 = ((p[2].X - px) * (p[0].Y - py) - (p[0].X - px) * (p[2].Y - py)) / det;
                double l3 = 1 - l1 - l2;
                if (l1 < -1e-6 || l2 < -1e-6 || l3 < -1e-6) continue;
                double d = l1 * p[0].D + l2 * p[1].D + l3 * p[2].D;
                int i = y * w + x;
                if (d < depth[i]) continue;
                depth[i] = d;
                double r = l1 * col[0].R + l2 * col[1].R + l3 * col[2].R, g = l1 * col[0].G + l2 * col[1].G + l3 * col[2].G, b = l1 * col[0].B + l2 * col[1].B + l3 * col[2].B;
                Rgba32 t = new(128, 128, 128, 255);
                if (picture != null)
                {
                    int u = Math.Clamp((int)(l1 * uv[0].U + l2 * uv[1].U + l3 * uv[2].U), 0, 63), v = Math.Clamp((int)(l1 * uv[0].V + l2 * uv[1].V + l3 * uv[2].V), 0, 63);
                    t = picture[v * 64 + u];
                }
                img[i] = new((byte)Math.Clamp(t.R * r / 128 * light, 0, 255), (byte)Math.Clamp(t.G * g / 128 * light, 0, 255), (byte)Math.Clamp(t.B * b / 128 * light, 0, 255), 255);
            }
    }

    private static void Dot(Rgba32[] img, int w, int h, double cx, double cy, double r, Rgba32 c)
    {
        for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++)
            for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                double d = Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy));
                if (d <= r) img[y * w + x] = c;
                else if (d <= r + 1) img[y * w + x] = new(0, 0, 0, 255);
            }
    }

    private static void Ring(Rgba32[] img, int w, int h, double cx, double cy, double r, Rgba32 c)
    {
        for (int y = (int)(cy - r - 2); y <= cy + r + 2; y++)
            for (int x = (int)(cx - r - 2); x <= cx + r + 2; x++)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                double d = Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy));
                if (Math.Abs(d - r) <= 1.2) img[y * w + x] = c;
                else if (Math.Abs(d - r) <= 2.2) img[y * w + x] = new(0, 0, 0, 255);
            }
    }
}
