using System.Buffers.Binary;
using System.IO.Compression;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Offline pictures of models (no emulator): a Spyro 2 model as the game's decoder reads it, textured from a
/// level's texture memory, and the Spyro the Dragon original, both drawn with one-sided faces culled the way each game
/// keeps them, so a model turned inside out shows at once.</summary>
static class Render
{
    public sealed record Tri((double X, double Y, double Z)[] P, (byte R, byte G, byte B)[] C, bool TwoSided, Func<double, double, double, (byte, byte, byte)?>? Texel);

    /// <summary>A Spyro 2 animated model's frame (editor axes: x, -y, -z), faces counter-clockwise from outside.</summary>
    public static List<Tri> Spyro2(byte[] model, byte[] vram, uint[] steps, int anim = 0, int frame = 0)
    {
        var a = YearOfTheDragonModels.FromBlock(model, vram, steps).Animated(0)[anim];
        var f = a.Frames[frame];
        List<Tri> tris = [];
        foreach (var face in a.Faces)
        {
            int[][] parts = face.Vertices.Length == 3 ? [[0, 1, 2]] : [[0, 1, 2], [0, 2, 3]];
            foreach (var p in parts)
            {
                var pts = p.Select(i => f[face.Vertices[i]]).Select(v => ((double)v.X, (double)-v.Y, (double)-v.Z)).ToArray();
                var cols = p.Select(i => face.Colours[i]).ToArray();
                Func<double, double, double, (byte, byte, byte)?>? tex = null;
                if (face.Texture is { } t)
                {
                    var uv = p.Select(i => t.Uv[i]).ToArray();
                    tex = (w0, w1, w2) => Sample(vram, t.Page, t.Flags, t.ClutX, t.ClutY, (int)(uv[0].U * w0 + uv[1].U * w1 + uv[2].U * w2), (int)(uv[0].V * w0 + uv[1].V * w1 + uv[2].V * w2));
                }
                tris.Add(new(pts, cols, face.TwoSided, tex));
            }
        }
        return tris;
    }

    /// <summary>A Spyro the Dragon model's first frame, its triangles reversed to the outward turn Spyro 2's reader gives.</summary>
    public static List<Tri> Spyro1(Spyro1Model m, byte[] vram)
    {
        var a = m.Animations[0];
        var f = a.Frames[0];
        List<Tri> tris = [];
        foreach (var face in a.Faces)
        {
            int[][] parts = face.Corners.Length == 3 ? [[0, 2, 1]] : [[0, 1, 3], [0, 3, 2]];
            foreach (var p in parts)
            {
                var pts = p.Select(i => f[face.Corners[i].Vertex]).Select(v => ((double)v.X, (double)-v.Y, (double)-v.Z)).ToArray();
                var cols = p.Select(i => (face.Corners[i].R, face.Corners[i].G, face.Corners[i].B)).ToArray();
                Func<double, double, double, (byte, byte, byte)?>? tex = null;
                if (face.Textured)
                {
                    var c = p.Select(i => face.Corners[i]).ToArray();
                    int clutX = (face.Clut & 0x3F) * 16, clutY = face.Clut >> 6 & 0x1FF;
                    tex = (w0, w1, w2) => Sample(vram, face.Page & 0xFF, face.Page >> 8 & 1, clutX, clutY, (int)(c[0].U * w0 + c[1].U * w1 + c[2].U * w2), (int)(c[0].V * w0 + c[1].V * w1 + c[2].V * w2));
                }
                tris.Add(new(pts, cols, face.TwoSided, tex));
            }
        }
        return tris;
    }

    private static (byte, byte, byte)? Sample(byte[] vram, int page, int flags, int clutX, int clutY, int u, int v)
    {
        ushort Half(int x, int y) => x is >= 512 and < 1024 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x - 512) * 2)) : (ushort)0;
        int depth = (flags & 1) != 0 ? 2 : (page >> 7) & 1;
        int px = (page & 15) * 64, py = (page >> 4 & 1) * 256, y = py + v;
        ushort c = depth switch
        {
            0 => Half(clutX + (Half(px + u / 4, y) >> (u % 4 * 4) & 15), clutY),
            1 => Half(clutX + (Half(px + u / 2, y) >> (u % 2 * 8) & 255), clutY),
            _ => Half(px + u, y),
        };
        if ((c & 0x7FFF) == 0) return null;
        return ((byte)((c & 31) << 3), (byte)((c >> 5 & 31) << 3), (byte)((c >> 10 & 31) << 3));
    }

    /// <summary>Draws views side by side (each from the front-left, a little above), back faces of one-sided triangles
    /// left out; returns how many one-sided triangles face the viewer in each.</summary>
    public static int[] Png(string path, IReadOnlyList<List<Tri>> views, int size = 256, double yaw = 0.7)
    {
        int w = size * views.Count, h = size;
        byte[] rgb = new byte[w * h * 3];
        for (int i = 0; i < rgb.Length; i++) rgb[i] = 0xD8;
        int[] front = new int[views.Count];
        double pitch = 0.35;
        for (int vi = 0; vi < views.Count; vi++)
        {
            var tris = views[vi];
            if (tris.Count == 0) continue;
            (double X, double Y, double D) P((double X, double Y, double Z) p)
            {
                double x = p.X * Math.Cos(yaw) - p.Y * Math.Sin(yaw), d = p.X * Math.Sin(yaw) + p.Y * Math.Cos(yaw);
                double y = p.Z * Math.Cos(pitch) - d * Math.Sin(pitch); d = d * Math.Cos(pitch) + p.Z * Math.Sin(pitch);
                return (x, -y, d);
            }
            var all = tris.SelectMany(t => t.P).Select(P).ToList();
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            double scale = (size - 16) / Math.Max(1, Math.Max(maxX - minX, maxY - minY));
            double[] z = Enumerable.Repeat(double.MaxValue, size * size).ToArray();
            foreach (var t in tris)
            {
                var s = t.P.Select(P).Select(p => (X: (p.X - (minX + maxX) / 2) * scale + size / 2.0, Y: (p.Y - (minY + maxY) / 2) * scale + size / 2.0, p.D)).ToArray();
                double area = (s[1].X - s[0].X) * (s[2].Y - s[0].Y) - (s[2].X - s[0].X) * (s[1].Y - s[0].Y);
                // Screen y grows downward: counter-clockwise from outside shows as a negative area.
                bool facing = area < 0;
                if (!t.TwoSided && facing) front[vi]++;
                if (!t.TwoSided && !facing) continue;
                if (Math.Abs(area) < 1e-6) continue;
                int x0 = Math.Max(0, (int)s.Min(p => p.X)), x1 = Math.Min(size - 1, (int)s.Max(p => p.X) + 1);
                int y0 = Math.Max(0, (int)s.Min(p => p.Y)), y1 = Math.Min(size - 1, (int)s.Max(p => p.Y) + 1);
                for (int yy = y0; yy <= y1; yy++)
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        double px = xx + 0.5, py = yy + 0.5;
                        double w1 = ((s[2].X - s[0].X) * (py - s[0].Y) - (px - s[0].X) * (s[2].Y - s[0].Y)) / -area;
                        double w2 = ((px - s[0].X) * (s[1].Y - s[0].Y) - (s[1].X - s[0].X) * (py - s[0].Y)) / -area;
                        double w0 = 1 - w1 - w2;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        double depth = s[0].D * w0 + s[1].D * w1 + s[2].D * w2;
                        int zi = yy * size + xx;
                        if (depth >= z[zi]) continue;
                        double r = t.C[0].R * w0 + t.C[1].R * w1 + t.C[2].R * w2, g = t.C[0].G * w0 + t.C[1].G * w1 + t.C[2].G * w2, b = t.C[0].B * w0 + t.C[1].B * w1 + t.C[2].B * w2;
                        if (t.Texel is { } tex)
                        {
                            if (tex(w0, w1, w2) is not { } c) continue;
                            r = Math.Min(255, c.Item1 * r / 128); g = Math.Min(255, c.Item2 * g / 128); b = Math.Min(255, c.Item3 * b / 128);
                        }
                        z[zi] = depth;
                        int o = (yy * w + vi * size + xx) * 3;
                        rgb[o] = (byte)Math.Clamp(r, 0, 255); rgb[o + 1] = (byte)Math.Clamp(g, 0, 255); rgb[o + 2] = (byte)Math.Clamp(b, 0, 255);
                    }
            }
        }
        WritePng(path, rgb, w, h);
        return front;
    }

    public static void WritePng(string path, byte[] rgb, int w, int h)
    {
        using var raw = new MemoryStream();
        for (int y = 0; y < h; y++) { raw.WriteByte(0); raw.Write(rgb, y * w * 3, w * 3); }
        using var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) raw.WriteTo(zs);
        using var f = File.Create(path);
        f.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        void Chunk(string type, byte[] data)
        {
            Span<byte> len = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(len, data.Length); f.Write(len);
            byte[] t = System.Text.Encoding.ASCII.GetBytes(type); f.Write(t); f.Write(data);
            uint crc = Crc(t.Concat(data).ToArray()); Span<byte> c = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(c, crc); f.Write(c);
        }
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, w); BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), h); ihdr[8] = 8; ihdr[9] = 2;
        Chunk("IHDR", ihdr); Chunk("IDAT", z.ToArray()); Chunk("IEND", []);
    }

    private static uint Crc(byte[] data)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in data) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
        return c ^ 0xFFFFFFFF;
    }
}
