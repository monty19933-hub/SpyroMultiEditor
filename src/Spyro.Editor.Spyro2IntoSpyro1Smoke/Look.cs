using System.Buffers.Binary;
using System.IO.Compression;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Draws a kind's converted Spyro the Dragon package (first frame, near faces, textures from its source's texture
/// image) from the side and a little above, as a PNG: a check of the package itself, before the emulator.</summary>
static class Look
{
    public static void Run(string usa, string catalogRoot, string spyro2, string kindId, string png, int anim = 0, int frame = 0)
    {
        var lib = new UniversalSourceLibrary(usa, LevelCatalog.Load(catalogRoot));
        Spyro2IntoSpyro1.Attach(lib, new Spyro2Disc(spyro2));
        var kind = Spyro2IntoSpyro1.Find(kindId) ?? throw new ArgumentException(kindId);
        var data = lib.Get(kind.SourceKey).Data;
        byte[] p = data.Package(kind.DonorClass);
        byte[] vram = data.Vram().ToArray();
        int I(int o) => BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(o));
        if (I(0) <= 0) throw new ArgumentException("a simple model (gem): see the free checks");
        int md = I(0x34), h = I(0x38 + 4 * anim), count = p[h + 8], scale = 1 << p[h + 5], shift = p[h + 6] + 1;
        uint packed = (uint)I(h + 0x24 + 8 * frame), aux = (uint)I(h + 0x28 + 8 * frame);
        var v = Unpack(p.AsSpan(md + (int)(packed & 0x1FFFFF)).ToArray(), (int)(aux >> 24), count, shift).Select(q => (X: q.X * scale, Y: q.Y * scale, Z: q.Z * scale)).ToArray();
        int faces = md + I(h + 0x14), colours = md + I(h + 0x18);
        List<(int[] V, (int, int, int)[] C, byte[]? T)> tris = [];
        for (int q = faces + 4; q < faces + 4 + I(faces);)
        {
            uint w = (uint)I(q), c = (uint)I(q + 4); bool tex = (w & 2) != 0;
            int[] vi = [(int)(w >> 22 & 511), (int)(w >> 13 & 511), (int)(w >> 4 & 511)];
            int[] ci = [(int)(c >> 19 & 511), (int)(c >> 10 & 511), (int)(c >> 1 & 511)];
            tris.Add((vi, [.. ci.Select(k => ((int)p[colours + 4 * k], (int)p[colours + 4 * k + 1], (int)p[colours + 4 * k + 2]))], tex ? p.AsSpan(q + 8, 12).ToArray() : null));
            q += tex ? 20 : 8;
        }
        Console.WriteLine($"{kind.Id}: {count} vertices, {tris.Count} faces, x {v.Min(a => a.X)}..{v.Max(a => a.X)} y {v.Min(a => a.Y)}..{v.Max(a => a.Y)} z {v.Min(a => a.Z)}..{v.Max(a => a.Z)}");
        Render(v, tris, vram, png);
    }

    static List<(int X, int Y, int Z)> Unpack(byte[] data, int absoluteCount, int count, int shift)
    {
        List<(int, int, int)> v = [];
        int abs = 0, delta = absoluteCount * 4, x = 0, y = 0, z = 0, flag = 0;
        for (int i = 0; i < count; i++)
        {
            int w;
            if (flag == 0) { w = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(abs)); abs += 4; x = w >> 21; y = (w << 10) >> 21; z = (w << 20) >> 19; }
            else { w = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(delta)); delta += 2; x += (w >> 11) << shift; y -= ((w << 21) >> 27) << shift; z -= ((w << 26) >> 27) << shift; }
            v.Add((x, y, z)); flag = w & 1;
        }
        return v;
    }

    static uint Crc(byte[] b)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte x in b) { c ^= x; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
        return ~c;
    }

    static ushort Half(byte[] vram, int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x) * 2)) : (ushort)0;

    static (int, int, int)? Texel(byte[] vram, byte[] f, double u, double vv)
    {
        int page = BinaryPrimitives.ReadUInt16LittleEndian(f.AsSpan(6)), clut = BinaryPrimitives.ReadUInt16LittleEndian(f.AsSpan(2));
        int depth = page >> 7 & 3, px = (page & 15) * 64 - 512, py = (page >> 4 & 1) * 256, cx = (clut & 63) * 16 - 512, cy = clut >> 6;
        int iu = (int)u, iv = (int)vv;
        ushort c = depth switch
        {
            0 => Half(vram, cx + (Half(vram, px + iu / 4, py + iv) >> (iu % 4 * 4) & 15), cy),
            1 => Half(vram, cx + (Half(vram, px + iu / 2, py + iv) >> (iu % 2 * 8) & 255), cy),
            _ => Half(vram, px + iu, py + iv),
        };
        if (c == 0) return null;
        return ((c & 31) << 3, (c >> 5 & 31) << 3, (c >> 10 & 31) << 3);
    }

    static void Render((int X, int Y, int Z)[] v, List<(int[] V, (int, int, int)[] C, byte[]? T)> tris, byte[] vram, string png)
    {
        const int W = 320, H = 320;
        double yaw = Math.PI / 6, pitch = Math.PI / 9;
        (double Sx, double Sy, double D) T((int X, int Y, int Z) q)
        {
            double x = q.X, y = q.Y, up = -q.Z;
            double X = x * Math.Cos(yaw) - y * Math.Sin(yaw), Y = x * Math.Sin(yaw) + y * Math.Cos(yaw);
            double up2 = up * Math.Cos(pitch) - X * Math.Sin(pitch), d2 = up * Math.Sin(pitch) + X * Math.Cos(pitch);
            return (Y, up2, d2);
        }
        var tv = v.Select(T).ToArray();
        double m = tv.Max(a => Math.Max(Math.Abs(a.Sx), Math.Abs(a.Sy))) + 1, k = W * 0.45 / m;
        var z = Enumerable.Repeat(double.MaxValue, W * H).ToArray(); var px = Enumerable.Repeat((40, 40, 60), W * H).ToArray();
        foreach (var (vi, cs, tf) in tris)
        {
            var s = vi.Select(i => (X: W / 2 + tv[i].Sx * k, Y: H / 2 - tv[i].Sy * k, D: tv[i].D)).ToArray();
            double area = (s[1].X - s[0].X) * (s[2].Y - s[0].Y) - (s[2].X - s[0].X) * (s[1].Y - s[0].Y);
            if (Math.Abs(area) < 1e-9) continue;
            bool back = area < 0;   // Spyro the Dragon keeps the other turn as the front: drawn reddish when seen from behind
            int x0 = Math.Max(0, (int)s.Min(a => a.X)), x1 = Math.Min(W - 1, (int)s.Max(a => a.X) + 1), y0 = Math.Max(0, (int)s.Min(a => a.Y)), y1 = Math.Min(H - 1, (int)s.Max(a => a.Y) + 1);
            for (int yy = y0; yy <= y1; yy++)
                for (int xx = x0; xx <= x1; xx++)
                {
                    double pxx = xx + 0.5, pyy = yy + 0.5;
                    double a = ((s[1].X - pxx) * (s[2].Y - pyy) - (s[2].X - pxx) * (s[1].Y - pyy)) / area;
                    double b = ((s[2].X - pxx) * (s[0].Y - pyy) - (s[0].X - pxx) * (s[2].Y - pyy)) / area, c = 1 - a - b;
                    if (a < 0 || b < 0 || c < 0) continue;
                    double d = a * s[0].D + b * s[1].D + c * s[2].D; int at = yy * W + xx;
                    if (d >= z[at]) continue; z[at] = d;
                    (int R, int G, int B) col = (cs[0].Item1 * a + cs[1].Item1 * b + cs[2].Item1 * c is var r ? (int)r : 0,
                        (int)(cs[0].Item2 * a + cs[1].Item2 * b + cs[2].Item2 * c), (int)(cs[0].Item3 * a + cs[1].Item3 * b + cs[2].Item3 * c));
                    if (tf != null)
                    {
                        double u = tf[0] * a + tf[4] * b + tf[8] * c, vv = tf[1] * a + tf[5] * b + tf[9] * c;
                        if (Texel(vram, tf, u, vv) is not { } t) continue;
                        col = (Math.Min(255, t.Item1 * col.R / 128), Math.Min(255, t.Item2 * col.G / 128), Math.Min(255, t.Item3 * col.B / 128));
                    }
                    if (back) col = (Math.Min(255, col.R / 3 + 120), col.G / 3, col.B / 3);
                    px[at] = col;
                }
        }
        using var raw = new MemoryStream();
        for (int y = 0; y < H; y++) { raw.WriteByte(0); for (int x = 0; x < W; x++) { var c = px[y * W + x]; raw.Write([(byte)c.Item1, (byte)c.Item2, (byte)c.Item3]); } }
        using var zs = new MemoryStream();
        using (var zl = new ZLibStream(zs, CompressionLevel.Optimal, true)) raw.WriteTo(zl);
        using var file = File.Create(png);
        void Chunk(string type, byte[] body)
        {
            byte[] len = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(len, body.Length); file.Write(len);
            byte[] t = [.. System.Text.Encoding.ASCII.GetBytes(type), .. body]; file.Write(t);
            byte[] crc = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(crc, Crc(t)); file.Write(crc);
        }
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        byte[] ihdr = new byte[13]; BinaryPrimitives.WriteInt32BigEndian(ihdr, W); BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), H); ihdr[8] = 8; ihdr[9] = 2;
        Chunk("IHDR", ihdr); Chunk("IDAT", zs.ToArray()); Chunk("IEND", []);
    }
}
