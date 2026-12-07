using System.Buffers.Binary;
using System.IO.Compression;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Research: other games' models drawn to PNG (to find the orb and the egg), in their own data.</summary>
static class Research
{
    /// <summary>A Year of the Dragon level's model of a class: every animation's first frame, or every static part.</summary>
    public static void YotdLook(string yotd, string levelName, int cls, string outPrefix)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        var level = YearOfTheDragonLevels.Find(levelName);
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        int sub2 = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(16)), sub2Size = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(20));
        byte[] vramFile = entry.AsSpan(BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(0)), 0x80000).ToArray();
        byte[] block = entry.AsSpan(sub2, sub2Size).ToArray();
        var regs = Enumerable.Range(0, 64).Select(i => (Off: BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(0xA0 + 4 * i)), Cls: (int)BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(0x1A0 + 2 * i)))).ToList();
        var reg = regs.FirstOrDefault(r => r.Cls == cls && r.Off != 0);
        if (reg.Off == 0) throw new ArgumentException($"{level.Name} has no model for class {cls}");
        int set = reg.Off - sub2;
        int next = regs.Where(r => r.Off > reg.Off).Select(r => r.Off - sub2).DefaultIfEmpty(block.Length).Min();
        byte[] model = block.AsSpan(set, next - set).ToArray();
        if (Spyro2StaticModels.IsStatic(model))
        {
            var parts = Spyro2StaticModels.Read(model);
            for (int k = 0; k < parts.Count; k++)
            {
                var p = parts[k];
                Console.WriteLine($"{level.Name} class {cls} static part {k}: {p.Vertices.Count} vertices, {p.Faces.Count} faces, modes {string.Join(",", p.Faces.Select(f => f.Mode).Distinct())}, textured {p.Faces.Count(f => f.Texture != null)}, " +
                    $"x {p.Vertices.Min(v => v.X)}..{p.Vertices.Max(v => v.X)} y {p.Vertices.Min(v => v.Y)}..{p.Vertices.Max(v => v.Y)} z {p.Vertices.Min(v => v.Z)}..{p.Vertices.Max(v => v.Z)}");
                Render([.. p.Vertices], [.. p.Faces.Select(f => (f.Vertices, f.Colours, f.Texture))], vramFile, $"{outPrefix}-part{k}.png");
            }
            return;
        }
        // An animated model: decoded with the reader (Lost Fleet's step table is the game's).
        var models = typeof(YearOfTheDragonModels).GetMethod("FromBlock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [block, vramFile, Shift(disc)]) as YearOfTheDragonModels;
        var anims = models!.Animated(set);
        for (int a = 0; a < anims.Count; a++)
        {
            var an = anims[a];
            var f0 = an.Frames[0];
            Console.WriteLine($"{level.Name} class {cls} animation {a}: {an.Frames.Count} frames, {f0.Length} vertices, {an.Faces.Count} faces, textured {an.Faces.Count(f => f.Texture != null)}, " +
                $"x {f0.Min(v => v.X)}..{f0.Max(v => v.X)} y {f0.Min(v => v.Y)}..{f0.Max(v => v.Y)} z {f0.Min(v => v.Z)}..{f0.Max(v => v.Z)}");
            Render(f0, [.. an.Faces.Select(f => (f.Vertices, f.Colours, f.Texture))], vramFile, $"{outPrefix}-anim{a}.png");
        }
    }

    static uint[] Shift(YearOfTheDragonDisc disc)
    {
        byte[] exe = disc.Executable();
        return [.. Enumerable.Range(0, 128).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(YearOfTheDragonModels.ShiftTableOffset + 4 * i)))];
    }

    /// <summary>A Spyro 2 level's model of a class drawn the same way.</summary>
    public static void Spyro2Look(string spyro2, string levelName, int cls, string outPrefix)
    {
        var disc = new Spyro2Disc(spyro2);
        var level = Spyro2Levels.Find(levelName);
        var models = Spyro2Models.Read(disc, level);
        var entry = models.Find(cls) ?? throw new ArgumentException($"{level.Name} has no model for class {cls}");
        if (entry.Animated)
        {
            var anims = models.Animations(entry);
            for (int a = 0; a < anims.Count; a++)
            {
                var an = anims[a]; var f0 = an.Frames[0];
                Console.WriteLine($"{level.Name} class {cls} animation {a}: {an.Frames.Count} frames, {f0.Length} vertices, {an.Faces.Count} faces, textured {an.Faces.Count(f => f.Texture != null)}, " +
                    $"x {f0.Min(v => v.X)}..{f0.Max(v => v.X)} y {f0.Min(v => v.Y)}..{f0.Max(v => v.Y)} z {f0.Min(v => v.Z)}..{f0.Max(v => v.Z)}");
                Render(f0, [.. an.Faces.Select(f => (f.Vertices, f.Colours, f.Texture))], models.Vram, $"{outPrefix}-anim{a}.png");
            }
            return;
        }
        byte[] whole = Spyro2Levels.ReadEntry(disc, level);
        var (start, _) = Spyro2LevelData.Subfile(whole, level.Name)[2];
        var parts = Spyro2StaticModels.Read(whole.AsSpan(start + entry.Offset, entry.Length).ToArray());
        for (int k = 0; k < parts.Count; k++)
        {
            var p = parts[k];
            Console.WriteLine($"{level.Name} class {cls} static part {k}: {p.Vertices.Count} vertices, {p.Faces.Count} faces, modes {string.Join(",", p.Faces.Select(f => f.Mode).Distinct())}, textured {p.Faces.Count(f => f.Texture != null)}, " +
                $"x {p.Vertices.Min(v => v.X)}..{p.Vertices.Max(v => v.X)} y {p.Vertices.Min(v => v.Y)}..{p.Vertices.Max(v => v.Y)} z {p.Vertices.Min(v => v.Z)}..{p.Vertices.Max(v => v.Z)}");
            Render([.. p.Vertices], [.. p.Faces.Select(f => (f.Vertices, f.Colours, f.Texture))], models.Vram, $"{outPrefix}-part{k}.png");
        }
    }

    static ushort Half(byte[] vram, int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x) * 2)) : (ushort)0;

    static (int, int, int)? Texel(byte[] vram, YotdTexture t, double u, double v)
    {
        int px = (t.Page & 15) * 64 - 512, py = (t.Page >> 4 & 1) * 256, cx = t.ClutX - 512, cy = t.ClutY;
        int iu = (int)u, iv = (int)v;
        ushort c = t.Depth switch
        {
            0 => Half(vram, cx + (Half(vram, px + iu / 4, py + iv) >> (iu % 4 * 4) & 15), cy),
            1 => Half(vram, cx + (Half(vram, px + iu / 2, py + iv) >> (iu % 2 * 8) & 255), cy),
            _ => Half(vram, px + iu, py + iv),
        };
        if (c == 0) return null;
        return ((c & 31) << 3, (c >> 5 & 31) << 3, (c >> 10 & 31) << 3);
    }

    /// <summary>Faces with corners counter-clockwise from the side they show; model axes x forward, y right, z down.</summary>
    public static void Render((int X, int Y, int Z)[] v, List<(int[] V, (byte R, byte G, byte B)[] C, YotdTexture? T)> faces, byte[] vram, string png)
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
        double cx0 = (tv.Min(a => a.Sx) + tv.Max(a => a.Sx)) / 2, cy0 = (tv.Min(a => a.Sy) + tv.Max(a => a.Sy)) / 2;
        double m = tv.Max(a => Math.Max(Math.Abs(a.Sx - cx0), Math.Abs(a.Sy - cy0))) + 1, k = W * 0.45 / m;
        var z = Enumerable.Repeat(double.MaxValue, W * H).ToArray(); var px = Enumerable.Repeat((40, 40, 60), W * H).ToArray();
        foreach (var (vi, cs, tf) in faces)
        {
            int[][] tris = vi.Length == 3 ? [[0, 1, 2]] : [[0, 1, 2], [0, 2, 3]];
            foreach (var tri in tris)
            {
                var s = tri.Select(i => (X: W / 2 + (tv[vi[i]].Sx - cx0) * k, Y: H / 2 - (tv[vi[i]].Sy - cy0) * k, D: tv[vi[i]].D)).ToArray();
                var cc = tri.Select(i => cs[i]).ToArray();
                var uv = tf == null ? null : tri.Select(i => tf.Uv[i]).ToArray();
                double area = (s[1].X - s[0].X) * (s[2].Y - s[0].Y) - (s[2].X - s[0].X) * (s[1].Y - s[0].Y);
                if (Math.Abs(area) < 1e-9) continue;
                int x0 = Math.Max(0, (int)s.Min(a => a.X)), x1 = Math.Min(W - 1, (int)s.Max(a => a.X) + 1), y0 = Math.Max(0, (int)s.Min(a => a.Y)), y1 = Math.Min(H - 1, (int)s.Max(a => a.Y) + 1);
                for (int yy = y0; yy <= y1; yy++)
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        double pxx = xx + 0.5, pyy = yy + 0.5;
                        double a = ((s[1].X - pxx) * (s[2].Y - pyy) - (s[2].X - pxx) * (s[1].Y - pyy)) / area;
                        double b = ((s[2].X - pxx) * (s[0].Y - pyy) - (s[0].X - pxx) * (s[2].Y - pyy)) / area, c = 1 - a - b;
                        if (a < 0 || b < 0 || c < 0) continue;
                        double d = a * s[0].D + b * s[1].D + c * s[2].D; int at = yy * W + xx;
                        if (d >= z[at]) continue;
                        (int R, int G, int B) col = ((int)(cc[0].R * a + cc[1].R * b + cc[2].R * c), (int)(cc[0].G * a + cc[1].G * b + cc[2].G * c), (int)(cc[0].B * a + cc[1].B * b + cc[2].B * c));
                        if (tf != null)
                        {
                            double u = uv![0].U * a + uv[1].U * b + uv[2].U * c, vv = uv[0].V * a + uv[1].V * b + uv[2].V * c;
                            if (Texel(vram, tf, u, vv) is not { } t) continue;
                            col = (Math.Min(255, t.Item1 * col.R / 128), Math.Min(255, t.Item2 * col.G / 128), Math.Min(255, t.Item3 * col.B / 128));
                        }
                        z[at] = d; px[at] = col;
                    }
            }
        }
        Png(px, W, H, png);
    }

    public static void Png((int, int, int)[] px, int W, int H, string png)
    {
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

    static uint Crc(byte[] b)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte x in b) { c ^= x; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
        return ~c;
    }
}

/// <summary>Class numbers no retail level registers, places or dispatches, the shared model table does not hold, no small
/// immediate in the executable or an overlay names, and no other editor object uses.</summary>
static class FreeClasses
{
    public static HashSet<int> Used(Spyro.Editor.Core.Universal.UniversalSourceLibrary library, Spyro.Editor.Core.Levels.LevelCatalog catalog)
    {
        HashSet<int> used = [.. library.SharedClasses];
        void Immediates(byte[] bytes)
        {
            for (int o = 0; o + 4 <= bytes.Length; o += 4)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                if (Spyro.Editor.Core.Universal.UniversalMips.Op(w) is 9 or 10 or 11 or 12 or 13 or 14 && Spyro.Editor.Core.Universal.UniversalMips.Imm(w) is > 0 and < 0x200)
                    used.Add(Spyro.Editor.Core.Universal.UniversalMips.Imm(w));
            }
        }
        Immediates(library.Disc.Exe.ToArray());
        foreach (var level in catalog.Levels.Where(l => l.SourceWadEntry > 0))
        {
            var (_, data, overlay) = library.Get(level.Key);
            foreach (var r in data.Registrations()) used.Add(r.ClassId);
            for (int i = 0; i < data.Scene().RowCount; i++) used.Add(BinaryPrimitives.ReadUInt16LittleEndian(data.Row(i).AsSpan(0x36)));
            Immediates(overlay.Bytes.ToArray());
        }
        return used;
    }

    public static void Run(string usa, string catalogRoot)
    {
        var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(catalogRoot);
        var library = new Spyro.Editor.Core.Universal.UniversalSourceLibrary(usa, catalog);
        var used = Used(library, catalog);
        int[] editor = [.. Spyro.Editor.Core.Universal.UniversalDragonflyEggs.Variants.Select(v => v.Class), Spyro.Editor.Core.Universal.UniversalDragonflyEggs.SignClass,
            Spyro.Editor.Core.Universal.UniversalSpecialBehaviors.EggHeaderClass, Spyro.Editor.Core.Universal.UniversalHighValueGems.TealClass, Spyro.Editor.Core.Universal.UniversalHighValueGems.RainbowClass,
            .. Spyro.Editor.Core.Universal.UniversalCrashEnemies.AllClasses, 0x112, 0x114, 0x117, 0x11A, 0x123, 0x124, 0x129, 0x152, 0x1A3, 0x19A, 0x19B, 0x1FE];
        var free = Enumerable.Range(1, 0x1FD).Where(c => !used.Contains(c) && !editor.Contains(c)).ToList();
        Console.WriteLine("free: " + string.Join(" ", free.Select(c => $"0x{c:X3}")));
        // ... and no level's update switch dispatches them (a switch can reach a class through a range).
        foreach (int c in free)
        {
            var handled = catalog.Levels.Where(l => l.SourceWadEntry > 0).Where(l =>
            {
                var overlay = library.Get(l.Key).Overlay;
                return Spyro.Editor.Core.Universal.UniversalDispatchAnalysis.Handles(overlay, Spyro.Editor.Core.Universal.UniversalDispatchAnalysis.FindUpdateSwitch(overlay), c);
            }).Select(l => l.Key).ToList();
            Console.WriteLine($"0x{c:X3} dispatched by: {(handled.Count == 0 ? "none" : string.Join(",", handled))}");
        }
        // Classes no level registers, places or shares: kept out only by an immediate somewhere (listed with where).
        HashSet<int> data = [.. library.SharedClasses];
        Dictionary<int, List<string>> sites = [];
        void Scan(byte[] bytes, uint baseAddress, string name)
        {
            for (int o = 0; o + 4 <= bytes.Length; o += 4)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                if (Spyro.Editor.Core.Universal.UniversalMips.Op(w) is 9 or 10 or 11 or 12 or 13 or 14 && Spyro.Editor.Core.Universal.UniversalMips.Imm(w) is > 0x100 and < 0x200 && (w >> 21 & 31) is var rs)
                {
                    int imm = Spyro.Editor.Core.Universal.UniversalMips.Imm(w);
                    if (!sites.TryGetValue(imm, out var l)) sites[imm] = l = [];
                    l.Add($"{name}:{baseAddress + o:X8} op{Spyro.Editor.Core.Universal.UniversalMips.Op(w)} rs{rs} rt{w >> 16 & 31}");
                }
            }
        }
        Scan(library.Disc.Exe.ToArray(), 0x80010000, "exe");
        foreach (var level in catalog.Levels.Where(l => l.SourceWadEntry > 0))
        {
            var (_, d, overlay) = library.Get(level.Key);
            foreach (var r in d.Registrations()) data.Add(r.ClassId);
            for (int i = 0; i < d.Scene().RowCount; i++) data.Add(BinaryPrimitives.ReadUInt16LittleEndian(d.Row(i).AsSpan(0x36)));
            Scan(overlay.Bytes.ToArray(), Spyro.Editor.Core.Universal.UniversalOverlay.Base, level.Key);
        }
        foreach (int c in Enumerable.Range(0x101, 0xFD).Where(c => !data.Contains(c) && !editor.Contains(c)))
            Console.WriteLine($"0x{c:X3} only immediates: {(sites.TryGetValue(c, out var l) ? l.Count + ": " + string.Join("; ", l.Take(6)) : "none")}");
    }
}
