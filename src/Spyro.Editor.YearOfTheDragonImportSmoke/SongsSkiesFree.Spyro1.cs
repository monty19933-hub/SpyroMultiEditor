using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Spyro the Dragon's skies in the other two games (no disc): a sky made the way Spyro the Dragon keeps one turned into
/// Spyro 2's and Year of the Dragon's layout (<see cref="Spyro1SkyConvert"/>): every triangle where it was with its colours
/// (the two drawn the same), the game's limits kept (64 parts, 240 corners and 127 colours a part, a part within 25° of its
/// middle, the culling value the games' own skies follow), triangles drawn over others still drawn after them, a triangle too
/// wide for a part halved with its neighbour (no crack), refusals in words; the sky kept in the edits and given to a level of
/// each game; Spyro the Dragon's 35 skies listed.</summary>
static partial class SongsSkiesFree
{
    /// <summary>A sky laid out as Spyro the Dragon keeps one (NativeSkyBuilder's layout): each part's triangles (corners in the
    /// camera's axes VX, VY, VZ; a colour each), in drawing order; background (r, g, b).</summary>
    internal static byte[] Spyro1Sky(IReadOnlyList<IReadOnlyList<((int, int, int) A, (int, int, int) B, (int, int, int) C, (byte, byte, byte) CA, (byte, byte, byte) CB, (byte, byte, byte) CC)>> parts, byte r, byte g, byte b)
    {
        List<byte[]> written = [];
        foreach (var part in parts)
        {
            var corners = part.SelectMany(t => new[] { t.A, t.B, t.C }).Distinct().ToList();
            var colours = part.SelectMany(t => new[] { t.CA, t.CB, t.CC }).Distinct().ToList();
            int ox = corners.Max(c => c.Item1), oy = corners.Max(c => c.Item2), oz = corners.Min(c => c.Item3);
            byte[] p = new byte[24 + 4 * corners.Count + 4 * colours.Count + 8 * part.Count];
            void S16(int at, int v) => BinaryPrimitives.WriteInt16LittleEndian(p.AsSpan(at), (short)v);
            S16(0, 0); S16(2, 0); S16(4, 1000); S16(6, 1000);
            S16(8, ox); S16(10, oy); S16(12, corners.Count); S16(14, oz); S16(16, part.Count); S16(18, colours.Count);
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(20), 0xFFFFFFFF);
            int at = 24;
            foreach (var (x, y, z) in corners) { BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(at), (uint)(z - oz) << 21 | (uint)(ox - x) << 10 | (uint)(oy - y)); at += 4; }
            foreach (var (cr, cg, cb) in colours) { p[at] = cr; p[at + 1] = cg; p[at + 2] = cb; p[at + 3] = 0x30; at += 4; }
            foreach (var t in part)
            {
                uint V(int a, int bb, int c) => (uint)(4 * a) | (uint)(4 * bb) << 10 | (uint)(4 * c) << 20;
                BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(at), V(corners.IndexOf(t.A), corners.IndexOf(t.B), corners.IndexOf(t.C)));
                BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(at + 4), V(colours.IndexOf(t.CA), colours.IndexOf(t.CB), colours.IndexOf(t.CC)));
                at += 8;
            }
            written.Add(p);
        }
        int size = 12 + 4 * parts.Count + written.Sum(x => x.Length);
        byte[] s = new byte[size];
        BinaryPrimitives.WriteInt32LittleEndian(s, size); s[4] = r; s[5] = g; s[6] = b;
        BinaryPrimitives.WriteInt32LittleEndian(s.AsSpan(8), parts.Count);
        int o = 12 + 4 * parts.Count;
        for (int k = 0; k < written.Count; k++) { BinaryPrimitives.WriteInt32LittleEndian(s.AsSpan(12 + 4 * k), o - 4); written[k].CopyTo(s, o); o += written[k].Length; }
        return s;
    }

    /// <summary>A point of the sky 1,024 units away in the camera's axes (VX = −Y, VY = −Z, VZ = X of the world) at a heading and
    /// height (degrees).</summary>
    static (int, int, int) At(double heading, double height)
    {
        double h = heading * Math.PI / 180, e = height * Math.PI / 180;
        double x = Math.Cos(e) * Math.Cos(h), y = Math.Cos(e) * Math.Sin(h), z = Math.Sin(e);
        return ((int)Math.Round(-y * 1024), (int)Math.Round(-z * 1024), (int)Math.Round(x * 1024));
    }

    /// <summary>The mean colour difference between two skies drawn as panoramas, and the share of pixels differing visibly.</summary>
    static (double Mean, double Bad) Difference(SkyImage a, SkyImage b)
    {
        double sum = 0; int bad = 0;
        for (int i = 0; i < a.Pixels.Length; i++)
        {
            int d = Math.Abs(a.Pixels[i].R - b.Pixels[i].R) + Math.Abs(a.Pixels[i].G - b.Pixels[i].G) + Math.Abs(a.Pixels[i].B - b.Pixels[i].B);
            sum += d; if (d > 30) bad++;
        }
        return (sum / a.Pixels.Length, (double)bad / a.Pixels.Length);
    }

    static void Spyro1Skies_()
    {
        // A whole sky made as Spyro the Dragon's own (the sky importer's builder): turned, it draws the same.
        var pixels = new Rgba32[512 * 256];
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 512; x++)
                pixels[y * 512 + x] = y < 128 ? new((byte)(40 + y), (byte)(90 + y / 2), 230, 255) : new((byte)(60 + x % 64), 120, (byte)(40 + (x / 8) % 50), 255);
        var built = NativeSkyBuilder.Build(SkyPanorama.FromImage(new SkyImage(512, 256, pixels)), new SkyBuildOptions(3000));
        var turned = Spyro1SkyConvert.ToSpyro2(built.Block);
        var sky = Spyro2Sky.Decode(turned.Block);
        Check(sky.Parts == turned.Parts && turned.Parts <= Spyro1SkyConvert.MaxParts && sky.Background == new ColorRgba(built.Block[4], built.Block[5], built.Block[6]),
            $"a Spyro the Dragon sky of {built.Triangles} triangles turns into a Spyro 2 sky of {turned.Parts} parts (at most 64) with its background colour");
        Check(sky.Triangles.Count == NativeSkyPreview.Triangles(built.Block).Count && turned.Halved == 0, "every triangle comes along (none needed halving)");
        var (mean, bad) = Difference(NativeSkyPreview.Render(built.Block, 256), Spyro2Sky.Render(sky, 256));
        Check(mean < 0.01 && bad == 0, $"the turned sky draws exactly as Spyro the Dragon's (mean difference {mean:F3})");
        Check(turned.Block.Length < built.Block.Length, $"strips keep it smaller ({turned.Block.Length:N0} bytes against {built.Block.Length:N0})");
        // Each part as the game needs it.
        var b = turned.Block;
        int n = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8));
        bool limits = true, culling = true;
        for (int p = 0; p < n; p++)
        {
            int a = 4 + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(12 + 4 * p));
            short cx = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a)), cy = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a + 2)), k = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a + 4)), cz = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a + 6));
            int oy = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a + 8)), oz = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a + 10)), ox = BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(a + 14));
            int vertices = b[a + 12], colours = b[a + 13];
            limits &= vertices <= 240 && colours <= 127;
            double cl = Math.Sqrt(cx * cx + cy * cy + cz * cz), reach = 0;
            for (int v = 0; v < vertices; v++)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(a + 0x14 + 4 * v));
                double vx = oy - (int)((w >> 10) & 0x7FF), vy = oz - (int)(w & 0x3FF), vz = ox + (int)(w >> 21), vl = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                reach = Math.Max(reach, Math.Acos(Math.Clamp((vx * cx + vy * cy + vz * cz) / (vl * cl), -1, 1)));
            }
            // The game draws a part while its middle's depth is over +4: within its reach + 45° of the view (the release's
            // own skies, to a unit), and never with a corner behind the camera.
            double r = reach * 180 / Math.PI;
            culling &= Math.Abs(cl - 1024) < 2 && r <= 25.01 && k <= 1024 * Math.Cos(Math.Min(reach + Math.PI / 4, Math.PI / 2 - reach)) && k >= 1024 * Math.Cos(Math.Min(reach + Math.PI / 4, Math.PI / 2 - reach)) - 3;
        }
        Check(limits, "no part holds more than 240 corners (the scratchpad below the visibility bytes) or 127 colours (7-bit numbers)");
        Check(culling, "every part lies within 25° of its middle, 1,024 away, and is culled as the games cull their own (its corners never behind the camera)");
        Check(Spyro1SkyConvert.ToSpyro2(built.Block).Block.AsSpan().SequenceEqual(turned.Block), "the same sky turns the same way every time");

        // Drawing order: a sun drawn over the sky behind it, and a cloud over both; split over parts, still drawn after them.
        (byte, byte, byte) blue = (40, 80, 220), deep = (20, 40, 160), sun = (250, 230, 120), white = (240, 240, 250);
        // (Spyro the Dragon's parts are kept to 1,023 units up and down and 2,047 across: a quarter of a band of the sky each.)
        var behind = new List<List<((int, int, int), (int, int, int), (int, int, int), (byte, byte, byte), (byte, byte, byte), (byte, byte, byte))>>();
        for (int e = -10; e < 80; e += 10)
            for (int h = 0; h < 360; h += 10)
            {
                if (h % 90 == 0) behind.Add([]);
                behind[^1].Add((At(h, e), At(h + 10, e), At(h, e + 10), blue, blue, deep));
                behind[^1].Add((At(h + 10, e), At(h + 10, e + 10), At(h, e + 10), blue, deep, deep));
            }
        var over = new List<((int, int, int), (int, int, int), (int, int, int), (byte, byte, byte), (byte, byte, byte), (byte, byte, byte))>
        {
            (At(22, 15), At(38, 15), At(30, 30), sun, sun, sun),          // the sun, across several of the sky's cells
            (At(26, 22), At(46, 25), At(34, 33), white, white, white),    // a cloud over the sun
        };
        byte[] layered = Spyro1Sky([.. behind, over], 10, 20, 30);
        var layeredTurned = Spyro1SkyConvert.ToSpyro2(layered);
        var layeredSky = Spyro2Sky.Decode(layeredTurned.Block);
        (mean, bad) = Difference(NativeSkyPreview.Render(layered, 256), Spyro2Sky.Render(layeredSky, 256));
        Check(layeredTurned.Layers == 3 && mean < 0.01 && bad == 0, $"a sun drawn over the sky and a cloud over the sun: three drawing layers, drawn as Spyro the Dragon draws them (mean difference {mean:F3})");
        // The same sky with the cloud drawn first: the sun is over it.
        byte[] other = Spyro1Sky([.. behind, [over[1], over[0]]], 10, 20, 30);
        (mean, _) = Difference(NativeSkyPreview.Render(other, 256), Spyro2Sky.Render(Spyro2Sky.Decode(Spyro1SkyConvert.ToSpyro2(other).Block), 256));
        var (apart, _) = Difference(Spyro2Sky.Render(layeredSky, 256), Spyro2Sky.Render(Spyro2Sky.Decode(Spyro1SkyConvert.ToSpyro2(other).Block), 256));
        Check(mean < 0.01 && apart > 0.01, "the other order is kept too (and it looks different)");

        // A triangle wider than a part may be is halved along its longest side, and so is its neighbour on that side.
        var wide = new List<((int, int, int), (int, int, int), (int, int, int), (byte, byte, byte), (byte, byte, byte), (byte, byte, byte))>
        {
            (At(0, 10), At(70, 10), At(35, 60), blue, deep, white),
            (At(0, 10), At(70, 10), At(35, -30), blue, deep, sun),
        };
        byte[] wideSky = Spyro1Sky([[wide[0]], [wide[1]]], 1, 2, 3);
        var wideTurned = Spyro1SkyConvert.ToSpyro2(wideSky);
        (mean, bad) = Difference(NativeSkyPreview.Render(wideSky, 256), Spyro2Sky.Render(Spyro2Sky.Decode(wideTurned.Block), 256));
        Check(wideTurned.Halved > 0 && wideTurned.WidestPart <= 25.01 && mean < 0.5 && bad < 0.001, $"two triangles 70° wide are halved ({wideTurned.Halved} more triangles) and still draw the same (mean difference {mean:F3}, no gap)");
        var halves = Spyro2Sky.Decode(wideTurned.Block).Triangles;
        var (p0, p1) = (At(0, 10), At(70, 10));
        (double X, double Y, double Z) m = (Math.Round((p0.Item3 + p1.Item3) / 2.0, MidpointRounding.AwayFromZero), -Math.Round((p0.Item1 + p1.Item1) / 2.0, MidpointRounding.AwayFromZero), -Math.Round((p0.Item2 + p1.Item2) / 2.0, MidpointRounding.AwayFromZero));
        Check(halves.Count(t => new[] { t.A, t.B, t.C }.Any(v => v.X == m.X && v.Y == m.Y && v.Z == m.Z)) >= 4,
            "both triangles are halved at the same new corner on the side they share (no crack between them)");

        // Refusals in words.
        Check(Refused(() => Spyro1SkyConvert.ToSpyro2([1, 2, 3, 4]), "not a Spyro the Dragon sky"), "a block that is not a sky is refused");
        // 40 parts of 70 small triangles, every corner its own colour: 8,400 colours, more than 64 parts of 127 hold.
        var many = new List<List<((int, int, int), (int, int, int), (int, int, int), (byte, byte, byte), (byte, byte, byte), (byte, byte, byte))>>();
        for (int j = 0; j < 40; j++)
        {
            many.Add([]);
            for (int t = 0; t < 70; t++)
            {
                double h = 9 * j + (t % 10) * 0.6, e = -20 + 2 * j + (t / 10) * 0.6;
                many[^1].Add((At(h, e), At(h + 0.5, e), At(h, e + 0.5), ((byte)j, (byte)t, 10), ((byte)j, (byte)t, 20), ((byte)j, (byte)t, 30)));
            }
        }
        Check(Refused(() => Spyro1SkyConvert.ToSpyro2(Spyro1Sky(many, 0, 0, 0)), "colours"), "a sky with more colours than 64 parts hold is refused, saying why");

        // The sky in the edits and given to a level of each game; the 35 skies listed.
        Check(Spyro1Skies.All.Count == 35 && Spyro1Skies.All[1] is { Key: "stonehill", Name: "Stone Hill", WadEntry: 12 } && Spyro1Skies.All[^1] is { Name: "Gnasty's Loot", WadEntry: 78 }
            && Spyro1Skies.Find("Dark Hollow")?.Index == 2 && Spyro1Skies.Find("darkhollow")?.Index == 2 && Spyro1Skies.Find("glimmer") == null, "Spyro the Dragon's 35 skies, by look key or name");
        var kept = OtherGameSky.Of(OtherGameSky.Spyro1, 1, Spyro1Skies.NameOf(Spyro1Skies.All[1]), turned.Block);
        Check(kept.Key == "spyro1:1" && kept.Name == "Stone Hill (Spyro the Dragon)", "a Spyro the Dragon sky is kept as \"spyro1:1\", Stone Hill (Spyro the Dragon)");
        Check(Refused(() => Spyro1Skies.Sky(Path.Combine(Path.GetTempPath(), "no-such-disc.bin"), Spyro1Skies.All[1]), "Spyro the Dragon (USA) disc"), "without the Spyro the Dragon disc it can't come, said in words");
        var y3 = new YotdEdits();
        YearOfTheDragonSkies.SetSky(y3, L[1], kept);
        Check(YotdEdits.FromJson(y3.ToJson()).LookOf(1)?.Sky is { Game: "spyro1", Level: 1 } back && back.Bytes().AsSpan().SequenceEqual(turned.Block), "a Year of the Dragon level keeps it with its block in the edits file");
        byte[] entry = AreasFree.Entry(2);
        byte[] given = YearOfTheDragonSkies.Apply(L[1], entry, kept);
        Check(YearOfTheDragonSkies.Read(L[1], given).AsSpan().SequenceEqual(turned.Block), "Create BIN writes it into the Year of the Dragon level's ground file");
        // Year of the Dragon lists which of its sky's parts are drawn from where (the main area's model file: [picture offset]
        // [block A, the sectors drawn from where][block B, the sky parts]): with another sky, block B draws every part.
        byte[] own = [6, 0, 1, 0xFF, 0, 2];
        var modelFile = new List<byte>();
        void W(int v) => modelFile.AddRange(BitConverter.GetBytes(v));
        W(0); W(12); W(0x11223344); W(0x55667788);                       // the picture offset, block A (8 bytes of tree)
        W(100); modelFile.AddRange(own); modelFile.AddRange(new byte[100 - 4 - own.Length]);
        modelFile.AddRange(Enumerable.Range(0, 64).Select(i => (byte)(i * 3)));
        byte[] models = [.. modelFile];
        var drawn = YearOfTheDragonSkies.DrawEveryPart(models);
        byte[] allParts = [67, 0, 0xFF, .. Enumerable.Range(0, 64).Select(i => (byte)i)];
        Check(drawn != null && drawn.Length == models.Length && drawn.AsSpan(0, 20).SequenceEqual(models.AsSpan(0, 20)) && drawn.AsSpan(20, allParts.Length).SequenceEqual(allParts)
            && drawn.AsSpan(20 + allParts.Length, 96 - allParts.Length).IndexOfAnyExcept((byte)0) < 0 && drawn.AsSpan(116).SequenceEqual(models.AsSpan(116)) && YearOfTheDragonSkies.SkyPartsBlock(drawn) == (16, 100),
            "Year of the Dragon: block B of the model file draws every sky part from everywhere, at its own length; block A and the models are kept");
        Check(YearOfTheDragonSkies.DrawEveryPart(drawn) == null && YearOfTheDragonSkies.DrawEveryPart(new byte[64]) == null,
            "a model file already drawing every part, or with no lists (the game culls nothing by place), is left as it is");
        var es = YearOfTheDragonAreaData.Subfiles(entry, L[1].Name);
        byte[] listing = YearOfTheDragonLevelWriter.Relayout(entry, es, new Dictionary<int, byte[]> { [2] = models }, L[1].Name);
        byte[] skyGiven = YearOfTheDragonSkies.Apply(L[1], listing, kept);
        var gs = YearOfTheDragonAreaData.Subfiles(skyGiven, L[1].Name);
        Check(skyGiven.AsSpan(gs[2].Offset, gs[2].Size).SequenceEqual(drawn) && YearOfTheDragonSkies.Read(L[1], skyGiven).AsSpan().SequenceEqual(turned.Block),
            "Create BIN's sky for a Year of the Dragon level that lists its sky's parts draws every part of the new one");
        Check(ReferenceEquals(YearOfTheDragonSkies.Replace(L[1], listing, YearOfTheDragonSkies.Read(L[1], listing)), listing), "its own sky again: its own lists kept");

        var s2 = new Spyro2Edits();
        Spyro2OtherSkies.SetSky(s2, Spyro2Levels.All[1], kept);
        Check(Spyro2Edits.FromJson(s2.ToJson()).Find(1)?.Look?.OtherSky is { Game: "spyro1", Level: 1 }, "a Spyro 2 level keeps it in its look edits");
        // Random Game: all three games' skies.
        var tried = Enumerable.Range(1, 20).SelectMany(seed => YotdRandomGame.SkyChoices(L[1], YotdSkyShuffle.AllGames, seed, true, 4, spyro1: true)).ToList();
        Check(tried.Any(c => c.Game == OtherGameSky.Spyro1) && tried.Where(c => c.Game == OtherGameSky.Spyro1).All(c => c.Level is >= 0 and < 35)
            && YotdRandomGame.SkyChoices(L[1], YotdSkyShuffle.AllGames, 3, true).All(c => c.Game != OtherGameSky.Spyro1)
            && YotdRandomGame.SkyChoices(L[1], YotdSkyShuffle.Shuffle, 3, true, 4, spyro1: true).All(c => c.Game == OtherGameSky.YearOfTheDragon),
            "Random Game's \"all three games\" skies try Spyro the Dragon's too (with its disc); the shuffle keeps to Year of the Dragon's");
    }
}
