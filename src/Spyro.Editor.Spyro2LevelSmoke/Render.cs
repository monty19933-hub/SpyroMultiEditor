using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Evidence pictures of a level scene: a top-down and an oblique software render of its textured faces (each
/// face's picture mapped as the editor's view maps it, modulated by its corner colours as the PlayStation does: texel x
/// colour / 128), with every object marked by its catalog colour (gems in their own colour) and the start as a white ring.</summary>
internal static class Render
{
    public static async Task LevelAsync(Spyro2SceneResult scene, string folder, int width = 1024)
    {
        Directory.CreateDirectory(folder);
        string slug = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Slug(scene.Data.Level.Name);
        var pictures = scene.Pictures.ToDictionary(p => p.Key, p => scene.Data.Picture(p.Key));
        foreach (bool oblique in new[] { false, true })
        {
            var (image, w, h) = Draw(scene, pictures, width, oblique);
            await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, $"{scene.Data.Level.Index:00}-{slug}-{(oblique ? "oblique" : "top")}.png"), w, h, image);
        }
    }

    private static (double U, double V, double D) Project(Vector3f p, bool oblique)
    {
        if (!oblique) return (p.X, -p.Y, p.Z);
        // From the south-west, 35 degrees up: x right-down, y right-up.
        const double c = 0.7071, s = 0.5736, k = 0.8192;
        double u = (p.X + p.Y) * c, depth = (p.Y - p.X) * c;
        return (u, -(depth * s + p.Z * k), -depth * k + p.Z * s);
    }

    private static (Rgba32[] Image, int W, int H) Draw(Spyro2SceneResult scene, Dictionary<int, Rgba32[]> pictures, int width, bool oblique)
    {
        var surfaces = scene.Scene.Surfaces;
        var all = surfaces.SelectMany(s => s.Vertices).Concat(scene.Objects.Select(o => o.Object.Position)).Select(v => Project(v, oblique)).ToList();
        double u0 = all.Min(p => p.U), u1 = all.Max(p => p.U), v0 = all.Min(p => p.V), v1 = all.Max(p => p.V);
        double scale = (width - 16) / Math.Max(1, u1 - u0);
        int height = Math.Clamp((int)((v1 - v0) * scale) + 16, 64, 2048);
        if ((v1 - v0) * scale > height - 16) scale = (height - 16) / (v1 - v0);
        var img = new Rgba32[width * height];
        var depth = new double[width * height];
        Array.Fill(depth, double.NegativeInfinity);
        var sky = scene.Scene.SkyColor;
        for (int i = 0; i < img.Length; i++) img[i] = new((byte)(sky.R / 3 + 20), (byte)(sky.G / 3 + 20), (byte)(sky.B / 3 + 20), 255);
        (double X, double Y, double D) Screen(Vector3f p) { var (u, v, d) = Project(p, oblique); return (8 + (u - u0) * scale, 8 + (v - v0) * scale, d); }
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
        // The start, then the objects (gems last so they stay visible).
        var start = Screen(scene.Data.Start);
        Ring(img, width, height, start.X, start.Y, 7, new(255, 255, 255, 255));
        foreach (var o in scene.Objects.OrderBy(o => o.Object.Class == 1 ? 1 : 0))
        {
            var p = Screen(o.Object.Position);
            var cc = Spyro2Classes.Colour(o.Object);
            Dot(img, width, height, p.X, p.Y, o.Object.Class == 1 ? 2.6 : 3.6, new(cc.R, cc.G, cc.B, 255));
        }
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
