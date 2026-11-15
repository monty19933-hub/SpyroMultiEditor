using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>A sheet per level of its animated models' first frames (textured, seen from the front-left and a little
/// above), each labelled with its class number and the count of objects of that class the level places.</summary>
internal static class ModelSheet
{
    private const int Cell = 128;

    public static async Task<List<string>> LevelAsync(Spyro2Disc disc, Spyro2Level level, string folder)
    {
        var models = Spyro2Models.Read(disc, level);
        var data = Spyro2LevelData.Read(disc, level);
        var counts = data.Objects.GroupBy(o => o.Class).ToDictionary(g => g.Key, g => g.Count());
        var entries = models.Entries.Where(e => e.Slot > 0).OrderBy(e => e.Class).ToList();
        List<string> lines = [];
        int cols = 8, rows = Math.Max(1, (entries.Count + cols - 1) / cols);
        var img = new Rgba32[cols * Cell * rows * Cell];
        for (int i = 0; i < img.Length; i++) img[i] = new(40, 44, 52, 255);
        for (int k = 0; k < entries.Count; k++)
        {
            var e = entries[k];
            var mesh = models.Mesh(e.Class);
            string info = e.Animated ? (mesh == null ? "animated (no decode)" : $"animated, {models.Animations(e).Count} animations, {mesh.Vertices.Length} vertices, {mesh.Faces.Count} faces") : $"static ({-e.Count} parts)";
            lines.Add($"{level.Index,2} {level.Name,-16} class {e.Class,4} (0x{e.Class:X3}) placed {counts.GetValueOrDefault(e.Class),3}  {info}");
            int ox = k % cols * Cell, oy = k / cols * Cell;
            if (mesh != null) Draw(img, cols * Cell, ox, oy, mesh, models);
            Text(img, cols * Cell, ox + 3, oy + 3, $"{e.Class}", new(255, 255, 255, 255));
            if (counts.TryGetValue(e.Class, out int n)) Text(img, cols * Cell, ox + 3, oy + Cell - 10, $"x{n}", new(255, 220, 90, 255));
            if (!e.Animated) Text(img, cols * Cell, ox + Cell - 22, oy + 3, "S", new(160, 160, 160, 255));
        }
        Directory.CreateDirectory(folder);
        string slug = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Slug(level.Name);
        await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, $"{level.Index:00}-{slug}-models.png"), cols * Cell, rows * Cell, img);
        return lines;
    }

    private static void Draw(Rgba32[] img, int width, int ox, int oy, Spyro2Mesh mesh, Spyro2Models models)
    {
        // View from the front-left (models face +x), 25 degrees up.
        double yaw = -2.4, pitch = 0.45;
        (double X, double Y, double D) View(Vector3f v)
        {
            double x = v.X * Math.Cos(yaw) - v.Y * Math.Sin(yaw), y = v.X * Math.Sin(yaw) + v.Y * Math.Cos(yaw);
            double up = v.Z * Math.Cos(pitch) + y * Math.Sin(pitch), depth = y * Math.Cos(pitch) - v.Z * Math.Sin(pitch);
            return (x, -up, -depth);
        }
        var p = mesh.Vertices.Select(View).ToArray();
        if (p.Length == 0) return;
        double x0 = p.Min(q => q.X), x1 = p.Max(q => q.X), y0 = p.Min(q => q.Y), y1 = p.Max(q => q.Y);
        double s = (Cell - 20) / Math.Max(1e-3, Math.Max(x1 - x0, y1 - y0));
        double cx = ox + Cell / 2.0 - (x0 + x1) / 2 * s, cy = oy + Cell / 2.0 + 4 - (y0 + y1) / 2 * s;
        var depth = new double[Cell * Cell];
        Array.Fill(depth, double.NegativeInfinity);
        foreach (var f in mesh.Faces)
        {
            int[][] tris = f.Corners.Length == 4 ? [[0, 1, 2], [0, 2, 3]] : [[0, 1, 2]];
            foreach (var t in tris)
            {
                var q = t.Select(i => (X: cx + p[f.Corners[i]].X * s, Y: cy + p[f.Corners[i]].Y * s, D: p[f.Corners[i]].D)).ToArray();
                var uv = f.Texture is { } tex ? t.Select(i => tex.Uv[i]).ToArray() : null;
                var col = t.Select(i => f.Colours[i]).ToArray();
                int minX = (int)Math.Max(ox, Math.Floor(q.Min(a => a.X))), maxX = (int)Math.Min(ox + Cell - 1, Math.Ceiling(q.Max(a => a.X)));
                int minY = (int)Math.Max(oy, Math.Floor(q.Min(a => a.Y))), maxY = (int)Math.Min(oy + Cell - 1, Math.Ceiling(q.Max(a => a.Y)));
                double det = (q[1].X - q[0].X) * (q[2].Y - q[0].Y) - (q[2].X - q[0].X) * (q[1].Y - q[0].Y);
                if (Math.Abs(det) < 1e-9) continue;
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        double px = x + 0.5, py = y + 0.5;
                        double l1 = ((q[1].X - px) * (q[2].Y - py) - (q[2].X - px) * (q[1].Y - py)) / det;
                        double l2 = ((q[2].X - px) * (q[0].Y - py) - (q[0].X - px) * (q[2].Y - py)) / det;
                        double l3 = 1 - l1 - l2;
                        if (l1 < -1e-6 || l2 < -1e-6 || l3 < -1e-6) continue;
                        double d = l1 * q[0].D + l2 * q[1].D + l3 * q[2].D;
                        int di = (y - oy) * Cell + (x - ox);
                        if (d < depth[di]) continue;
                        double r = l1 * col[0].R + l2 * col[1].R + l3 * col[2].R, g = l1 * col[0].G + l2 * col[1].G + l3 * col[2].G, b = l1 * col[0].B + l2 * col[1].B + l3 * col[2].B;
                        if (uv != null)
                        {
                            int u = (int)(l1 * uv[0].U + l2 * uv[1].U + l3 * uv[2].U), v = (int)(l1 * uv[0].V + l2 * uv[1].V + l3 * uv[2].V);
                            ushort c = models.Texel(f.Texture!, Math.Clamp(u, 0, 255), Math.Clamp(v, 0, 255));
                            if ((c & 0x7FFF) == 0) continue;
                            r = (c & 31) * 8 * r / 128; g = (c >> 5 & 31) * 8 * g / 128; b = (c >> 10 & 31) * 8 * b / 128;
                        }
                        depth[di] = d;
                        img[y * width + x] = new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), 255);
                    }
            }
        }
    }

    // A 3x5 pixel font for digits, x and S, drawn at twice the size.
    private static readonly Dictionary<char, string> Glyphs = new()
    {
        ['0'] = "111101101101111", ['1'] = "010110010010111", ['2'] = "111001111100111", ['3'] = "111001111001111", ['4'] = "101101111001001",
        ['5'] = "111100111001111", ['6'] = "111100111101111", ['7'] = "111001001001001", ['8'] = "111101111101111", ['9'] = "111101111001111",
        ['x'] = "000101010101000", ['S'] = "111100111001111",
    };
    internal static void Text(Rgba32[] img, int width, int x, int y, string text, Rgba32 colour)
    {
        foreach (char ch in text)
        {
            if (Glyphs.TryGetValue(ch, out var g))
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 3; c++)
                        if (g[r * 3 + c] == '1')
                            for (int dy = 0; dy < 2; dy++)
                                for (int dx = 0; dx < 2; dx++)
                                {
                                    int px = x + c * 2 + dx, py = y + r * 2 + dy;
                                    if (px >= 0 && py >= 0 && px < width && py * width + px < img.Length) img[py * width + px] = colour;
                                }
            x += 8;
        }
    }
}
