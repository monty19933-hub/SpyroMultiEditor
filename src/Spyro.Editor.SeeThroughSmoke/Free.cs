using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The source-free checks (see Program.cs).</summary>
static class Free
{
    static int checks;
    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
        if (!ok) throw new InvalidOperationException("check failed: " + what);
        checks++;
    }
    static bool Refused(Action a, string? words = null)
    {
        try { a(); return false; }
        catch (InvalidDataException e) { return words == null || e.Message.Contains(words, StringComparison.Ordinal); }
    }

    /// <summary>Taken with Spyro.Editor.Core before see-through faces (base bb00704, `--pins`): levels without see-through
    /// faces build byte for byte as they did.</summary>
    static readonly Dictionary<string, string> Pinned = new()
    {
        ["editor-level"] = "07354ce39284383b1f76dc8b544d92a9482fe54da22136eda805a454f394ebd0",
        ["imported-level"] = "9c9d47f110069631d078c6becfcecf5af185334f71ebd0c8e7c2822cfbb6ea9d",
        ["texture-write"] = "66d3bc6ea6ed5c27dfbe59d1e086f9b86336b8b9ae627721142b82da180a21ba",   // (row by row since 2026-12-22: pieces changed places up close before)
    };

    public static int Run()
    {
        PinsHold();
        Scene();
        Compile();
        Texture();
        Source();
        Import(withSeeThrough: true, maxTextures: 127).GetAwaiter().GetResult();
        Import(withSeeThrough: true, maxTextures: 3).GetAwaiter().GetResult();
        Import(withSeeThrough: false, maxTextures: 127).GetAwaiter().GetResult();
        Console.WriteLine($"SEE_THROUGH_FREE_OK checks={checks}");
        return 0;
    }

    static void PinsHold()
    {
        // Since 2026-12-21 a near face also names the faces beside it (NativeFaceNeighbours: no dotted lines between them). Without
        // those names the levels are the old ones to the byte; with them only the names' own bits differ, all empty before.
        NativeFaceNeighbours.Off = true;
        Dictionary<string, byte[]> unnamed;
        try
        {
            foreach (var (name, hash) in Pins.Hashes())
                Check(Pinned[name] == hash, $"{name} builds byte for byte as before see-through faces ({hash[..12]})");
            unnamed = Pins.Levels().ToDictionary(l => l.Name, l => l.Bundle);
        }
        finally { NativeFaceNeighbours.Off = false; }
        foreach (var (name, bundle) in Pins.Levels())
        {
            var (shared, named) = Beside(bundle);
            Check(Nameless(unnamed[name]).AsSpan().SequenceEqual(unnamed[name]) && Nameless(bundle).AsSpan().SequenceEqual(unnamed[name]) && shared > 0 && named == shared,
                $"{name}: the names of the faces beside it are all that is new ({named} of {shared} shared edges name the right one)");
        }
    }

    /// <summary>The level without its near faces' names of the faces beside them (word 2's and word 3's upper bits; a triangle's
    /// word 2 bits 8-19 are its picture's).</summary>
    static byte[] Nameless(byte[] bundle)
    {
        var r = (byte[])bundle.Clone();
        void Keep(int at, uint mask) => BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(at), U(r, at) & mask);
        for (int i = 0; i < (int)U(bundle, 4); i++)
        {
            int a = 4 + (int)U(bundle, 8 + 4 * i), faces = a + 28 + 4 * (bundle[a + 16] + bundle[a + 17]) + 8 * bundle[a + 18] + 4 * bundle[a + 20] + 8 * bundle[a + 21];
            for (int at = faces; at < faces + 16 * bundle[a + 22]; at += 16) { Keep(at + 8, bundle[at] == bundle[at + 1] ? 0xFFFFFu : 0xFFu); Keep(at + 12, 0xFF); }
        }
        return r;
    }
    static (int Shared, int Named) Beside(byte[] bundle) => NativeFaceNeighbours.Count([.. Sectors(bundle).Select(s => bundle[s.Start..s.End])]);

    static readonly AuthoredMaterial Ground = new(10, 3) { Image = "/see/ground.png" };
    static readonly AuthoredMaterial Water = new(12, 4) { Image = "/see/water.png", SeeThrough = 1 };
    static ColorRgba Grey(int v) => new((byte)v, (byte)v, (byte)v);
    static AuthoredSurface Quad(string key, float x, float y, float z, AuthoredMaterial m, int? sector) =>
        new(Pins.Id(key), [new(x, y, z), new(x + 64, y, z), new(x + 64, y + 64, z), new(x, y + 64, z)], Grey(128), m,
            [Grey(128), Grey(120), Grey(110), Grey(100)], [Grey(64), Grey(60), Grey(55), Grey(50)]) { Sector = sector };

    /// <summary>A pool: sector 3 is a 4 x 4 floor whose middle four tiles are water (a little lower, and listed first);
    /// sector 5 is plain floor elsewhere.</summary>
    static SceneDocument Pool()
    {
        List<AuthoredSurface> s = [];
        for (int i = 1; i <= 2; i++) for (int j = 1; j <= 2; j++) s.Add(Quad($"w:{i}:{j}", 1000 + 64 * i, 1000 + 64 * j, 580, Water, 3) with { Kind = AuthoredSurfaceKind.Water });
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) if (i is not (1 or 2) || j is not (1 or 2)) s.Add(Quad($"g:{i}:{j}", 1000 + 64 * i, 1000 + 64 * j, 600, Ground, 3));
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) s.Add(Quad($"f:{i}:{j}", 2000 + 64 * i, 1000 + 64 * j, 600, Ground, 5));
        return SceneDocument.New("SEE POOL") with { Id = Pins.Id("pool"), Spawn = new(1032, 1032, 640), Surfaces = s };
    }

    static void Scene()
    {
        var doc = Pool();
        doc.Validate();
        // JSON: absent unless used; the number round-trips; a file without it reads as solid.
        string plain = System.Text.Encoding.UTF8.GetString(SceneDocument.New("PLAIN").Serialize());
        string withWater = System.Text.Encoding.UTF8.GetString(doc.Serialize());
        Check(!plain.Contains("SeeThrough") && !System.Text.Encoding.UTF8.GetString(Pins.ImportedLevel().Serialize()).Contains("SeeThrough"),
            "a scene without see-through faces writes no SeeThrough field (its file is as before)");
        Check(withWater.Contains("\"SeeThrough\": 1"), "a see-through face's material is saved as \"SeeThrough\": 1");
        var read = JsonSerializer.Deserialize<SceneDocument>(doc.Serialize())!;
        read.Validate();
        Check(read.Surfaces.Count(s => s.Material?.SeeThrough == 1) == 4 && read.Surfaces.Count(s => s.Material?.SeeThrough == null) == doc.Surfaces.Count - 4,
            "read back: the four water faces are see-through, the rest solid");
        Check(read.Surfaces.Where(s => s.Material?.SeeThrough != null).All(s => s.Material == Water) && Water != (Water with { SeeThrough = null }),
            "the material reads back equal; a see-through material is not the same material as its solid self");
        var node = System.Text.Json.Nodes.JsonNode.Parse(withWater)!;
        foreach (var surface in node["Surfaces"]!.AsArray()) (surface!["Material"] as System.Text.Json.Nodes.JsonObject)?.Remove("SeeThrough");
        string old = node.ToJsonString();
        Check(!old.Contains("SeeThrough") && old.Contains("water.png"), "an older file (the field taken out, the picture kept)");
        var older = JsonSerializer.Deserialize<SceneDocument>(old)!;
        Check(older.Surfaces.All(s => s.Material?.SeeThrough == null), "reads as solid, as before");
        // Refusals.
        Check(Refused(() => (doc with { Surfaces = [.. doc.Surfaces.Select(s => s.Material == Water ? s with { Material = Water with { SeeThrough = 4 } } : s)] }).Validate(), "see-through"),
            "a blend outside 0-3 is refused");
        Check(Refused(() => (doc with { Surfaces = [.. doc.Surfaces.Select(s => s.Material == Water ? s with { Material = new(12, 4) { SeeThrough = 1 } } : s)] }).Validate(), "picture"),
            "a see-through face without a picture of its own is refused");
        Check(AuthoredMaterial.SeeThroughBlends.Count == 4, "four blends named");
        // Saving in the editor (the view, then Capture, as Save Level and Create BIN do) keeps it on the same faces.
        var captured = doc.Capture(doc.ProjectGeometry(), []);
        Check(captured.Surfaces.Count == doc.Surfaces.Count && captured.Surfaces.Zip(doc.Surfaces).All(p => p.First.Id == p.Second.Id && p.First.Material == p.Second.Material),
            "a save (view, then Capture) keeps every face's material, see-through or not");
        var again = captured.Capture(captured.ProjectGeometry(), []);
        Check(again.Surfaces.Count(s => s.Material?.SeeThrough == 1) == 4, "and a second save");
        Check(captured.Serialize().AsSpan().SequenceEqual(doc.Serialize()), "the saved file is the same file");
    }

    // ---------------------------------------------------------------- compiled terrain
    static uint U(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    sealed record Sector(int Start, int End, List<(Vector3f[] Points, uint Word2, uint Word3)> Hp, List<uint> LpWord1);
    static List<Sector> Sectors(byte[] bundle)
    {
        List<Sector> result = [];
        int count = (int)U(bundle, 4), envEnd = (int)U(bundle, 0);
        for (int i = 0; i < count; i++)
        {
            int a = 4 + (int)U(bundle, 8 + 4 * i), end = i + 1 < count ? 4 + (int)U(bundle, 12 + 4 * i) : envEnd;
            int x = (int)(U(bundle, a + 8) >> 16), y = (int)(U(bundle, a + 8) & 0xFFFF), z = (int)(U(bundle, a + 12) >> 16);
            int lv = bundle[a + 16], lc = bundle[a + 17], lf = bundle[a + 18], v = bundle[a + 20], c = bundle[a + 21], f = bundle[a + 22];
            int lpv = a + 28, lpc = lpv + 4 * lv, lpf = lpc + 4 * lc, hpv = lpf + 8 * lf, hpf = hpv + 8 * c + 4 * v;
            Vector3f Unpack(uint p) => new(x + (p >> 21), y + (p >> 10 & 0x7FF), z + (p & 0x3FF));
            var hpVertices = Enumerable.Range(0, v).Select(k => Unpack(U(bundle, hpv + 4 * k))).ToList();
            List<(Vector3f[], uint, uint)> hp = [];
            for (int k = 0; k < f; k++)
            {
                uint w = U(bundle, hpf + 16 * k);
                int[] i4 = [(int)(w >> 24 & 255), (int)(w >> 16 & 255), (int)(w >> 8 & 255), (int)(w & 255)];
                hp.Add(([.. i4.Distinct().Select(r => hpVertices[r])], U(bundle, hpf + 16 * k + 8), U(bundle, hpf + 16 * k + 12)));
            }
            result.Add(new(a, end, hp, [.. Enumerable.Range(0, lf).Select(k => U(bundle, lpf + 8 * k + 4))]));
        }
        return result;
    }

    static void Compile()
    {
        var doc = Pool();
        AuthoredMaterial solidWater = Water with { SeeThrough = null };
        var bundle = Pins.Compile(doc, [Ground, Water]);
        var solidDoc = doc with { Surfaces = [.. doc.Surfaces.Select(s => s.Material == Water ? s with { Material = solidWater } : s)] };
        var solid = Pins.Compile(solidDoc, [Ground, solidWater]);
        var see = Sectors(bundle); var before = Sectors(solid);
        var water = see.Single(s => s.Hp.Any(f => f.Points.Contains(new Vector3f(1064, 1064, 580))));
        var floor = see.Single(s => s.Hp.Any(f => f.Points.Contains(new Vector3f(2000, 1000, 600))));
        bool IsWater((Vector3f[] Points, uint Word2, uint Word3) f) => f.Points.All(p => p.Z == 580);
        Check(water.Hp.Where(IsWater).All(f => (f.Word2 & 0xFF) == 0x81) && water.Hp.Count(IsWater) == 4,
            "the water faces' material byte is texture 1 with bit 7 (see-through), as Twilight Harbor's water");
        Check(water.Hp.Where(f => !IsWater(f)).All(f => (f.Word2 & 0xFF) == 0x00) && floor.Hp.All(f => (f.Word2 & 0xFF) == 0x00),
            "the other faces keep their plain material byte");
        int lastSolid = water.Hp.FindLastIndex(f => !IsWater(f)), firstWater = water.Hp.FindIndex(IsWater);
        Check(lastSolid < firstWater, $"in their sector the see-through faces are drawn after the solid ones (faces {firstWater}.. after {lastSolid})");
        Check(water.LpWord1.All(w => (w & 7) == 0), "the far copies stay solid (no semi-transparency bits), as Spyro 2's own distant meshes");
        Check(bundle.Length == solid.Length && see.Count == before.Count, "the same sectors and sizes as the same level drawn solid");
        var solidWaterSector = before.Single(s => s.Hp.Any(f => f.Points.Contains(new Vector3f(1064, 1064, 580))));
        Check(water.Hp.Select(f => (string.Join(";", f.Points), f.Word2 & 0x7F, f.Word3 & 0xFF)).Order().SequenceEqual(solidWaterSector.Hp.Select(f => (string.Join(";", f.Points), f.Word2 & 0x7F, f.Word3 & 0xFF)).Order()),
            "the same faces with the same texture and flags, only the bit and the order differ");
        var (sharedEdges, namedRight) = Beside(bundle);
        Check(sharedEdges > 0 && namedRight == sharedEdges, $"though drawn last, they are still named rightly by the faces beside them ({namedRight} of {sharedEdges} shared edges)");
        // (A face's name is its place in the order, so the names are left out of this comparison.)
        bundle = Nameless(bundle); solid = Nameless(solid);
        bool sameOutside = true;
        for (int i = 0; i < see.Count; i++)
            if (see[i].Start != water.Start && !bundle.AsSpan(see[i].Start, see[i].End - see[i].Start).SequenceEqual(solid.AsSpan(before[i].Start, before[i].End - before[i].Start))) sameOutside = false;
        int envEnd = (int)U(bundle, 0);
        Check(sameOutside && bundle.AsSpan(envEnd).SequenceEqual(solid.AsSpan(envEnd)), "every other sector, the collision (water still costs a life) and the rest are byte for byte the same");
        // The 128th texture cannot be see-through (texture 127 with bit 7 is 0xFF, the untextured sentinel).
        List<AuthoredMaterial> many = [.. Enumerable.Range(0, 128).Select(i => new AuthoredMaterial(10 + 2 * (i % 30), i / 30) { Image = $"/see/{i}.png", SeeThrough = i == 127 ? 1 : null })];
        var row = doc with { Surfaces = [.. many.Select((m, i) => Quad($"m:{i}", 1000 + 64 * (i % 16), 3000 + 64 * (i / 16), 600, m, 20 + i / 16))] };
        Check(Refused(() => Pins.Compile(row, many), "128th"), "a see-through texture numbered 127 is refused");
        Check(!Refused(() => Pins.Compile(row with { Surfaces = [.. row.Surfaces.Select(s => s with { Material = s.Material! with { SeeThrough = null } })] },
            [.. many.Select(m => m with { SeeThrough = null })])), "the same level drawn solid builds");
    }

    // ---------------------------------------------------------------- the texture slot
    static void Texture()
    {
        var (vram, list) = Pins.TextureFixture();
        var records = NativeTerrainTextureImageWriter.Records(list);
        Check(records.Count == 1 && records[0] != null, "fixture: one texture in the canonical layout");
        // The blend: bits 5-6 of every descriptor's page byte, nothing else.
        byte[] blended = list.ToArray();
        NativeTerrainTextureImageWriter.SetBlend(blended, 0, 1);
        int[] pages = [.. Enumerable.Range(0, 23).Select(i => i < 2 ? 8 + i * 8 + 6 : 24 + (i - 2) * 8 + 6)];
        Check(pages.All(p => blended[p] == (list[p] | 0x20)) && Enumerable.Range(0, list.Length).Where(i => !pages.Contains(i)).All(i => blended[i] == list[i]),
            "SetBlend(1): all 23 page bytes get ABR 1 (0x20), as Twilight Harbor's water (pages 0x3B/0xAA..)");
        NativeTerrainTextureImageWriter.SetBlend(blended, 0, 0);
        Check(blended.AsSpan().SequenceEqual(list), "SetBlend(0) puts them back");
        Check(NativeTerrainTextureImageWriter.Records(blended)[0]!.Descriptors.Count == 23, "the record still decodes");

        // A see-through picture: alpha 0 never drawn, 128 blended, 255 solid.
        var (normal, close) = Pins.Picture();
        var image = new NativeTerrainTextureImageWriter.Image(normal, close) { SeeThrough = true };
        byte[] written = NativeTerrainTextureImageWriter.Write(vram, list, new Dictionary<int, NativeTerrainTextureImageWriter.Image> { [0] = image });
        var d = records[0]!.Descriptors;
        ushort Entry(NativeTerrainTextureImageWriter.Tile t, int index, int row = 0) => BinaryPrimitives.ReadUInt16LittleEndian(written.AsSpan(t.PaletteByteOffset + row * 1024 + index * 2));
        int wrong = 0, total = 0, drawn = 0; double error = 0;
        for (int q = 0; q < 4; q++)
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    var c = normal[((q >> 1) * 32 + y) * 64 + (q & 1) * 32 + x];
                    ushort e = Entry(d[3 + q], written[d[3 + q].PixelByteOffset + y * 1024 + x]);
                    bool ok = c.A == 0 ? e == 0 : c.A < 255 ? (e & 0x8000) != 0 : e != 0 && (e & 0x8000) == 0;
                    total++; if (!ok) wrong++;
                    if (c.A > 0) { error += Math.Abs((e & 31) * 8 - c.R) + Math.Abs((e >> 5 & 31) * 8 - c.G) + Math.Abs((e >> 10 & 31) * 8 - c.B); drawn++; }
                }
        Check(wrong == 0, $"normal tiles: never-drawn texels 0x0000, blended ones bit 15, solid ones without ({total} texels)");
        Check(error / drawn / 3 < 12, $"and their colours kept (mean error {error / drawn / 3:0.0} of 255 a channel)");
        wrong = 0; total = 0;
        for (int k = 0; k < 16; k++)
        {
            var (cx, cy) = NativeTerrainTextureImageWriter.CloseCell(k);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    var c = close[(cy * 32 + y) * 128 + cx * 32 + x];
                    ushort e = Entry(d[7 + k], written[d[7 + k].PixelByteOffset + y * 1024 + x]);
                    bool ok = c.A == 0 ? e == 0 : c.A < 255 ? (e & 0x8000) != 0 : e != 0 && (e & 0x8000) == 0;
                    total++; if (!ok) wrong++;
                }
        }
        Check(wrong == 0, $"close tiles the same ({total} texels)");
        var far = d[0];
        ushort[] row0 = [.. Enumerable.Range(0, 16).Select(i => Entry(far, i))];
        Check(row0.Contains((ushort)0) && row0.Any(e => (e & 0x8000) != 0) && row0.Any(e => e != 0 && (e & 0x8000) == 0), "far tile: never-drawn, blended and solid colours");
        Check(Enumerable.Range(0, 16).All(r => Enumerable.Range(0, 16).All(i => Entry(far, i, r) == NativeTerrainTextureImageWriter.FadeToBlack(row0[i], r))),
            "its sixteen distance rows fade to black, keeping bit 15 and 0x0000, as Spyro the Dragon's own water");
        Check(row0.Where(e => (e & 0x8000) != 0).All(e => (Entry(far, Array.IndexOf(row0, e), 15) & 0x7FFF) <= 0x0C63), "row 15 is nearly black");
        int leftBlock = written[far.PixelByteOffset] & 15, midBlock = written[far.PixelByteOffset + 7] & 15, rightBlock = written[far.PixelByteOffset + 15] >> 4;
        Check(row0[leftBlock] == 0 && (row0[midBlock] & 0x8000) != 0 && row0[rightBlock] != 0 && (row0[rightBlock] & 0x8000) == 0,
            "far texels follow the picture (left never drawn, middle blended, right solid)");
        // Without SeeThrough alpha is ignored: exactly the bytes written before (also pinned).
        byte[] plain = NativeTerrainTextureImageWriter.Write(vram, list, new Dictionary<int, NativeTerrainTextureImageWriter.Image> { [0] = new(normal, close) });
        Check(!plain.AsSpan().SequenceEqual(written) && Enumerable.Range(0, 16).All(i => (BinaryPrimitives.ReadUInt16LittleEndian(plain.AsSpan(d[3].PaletteByteOffset + 2 * i)) & 0x8000) == 0),
            "a solid picture with the same alpha writes no bit 15");
        // Clear swim water (BlendAll): every colour of every palette of the texture gets bit 15, 0x0000 stays, pixels unchanged.
        byte[] cleared = plain.ToArray();
        Check(NativeTerrainTextureImageWriter.BlendAll(cleared, list, 0), "a texture in the canonical layout can be made to blend");
        var palettes = d.Select((t, i) => (t, n: i < 3 ? 16 : 256)).SelectMany(x => Enumerable.Range(0, x.t.PaletteRowCount).Select(r => (at: x.t.PaletteByteOffset + r * 1024, x.n))).Distinct().ToList();
        Check(palettes.All(p => Enumerable.Range(0, p.n).All(i =>
            {
                ushort before = BinaryPrimitives.ReadUInt16LittleEndian(plain.AsSpan(p.at + 2 * i)), after = BinaryPrimitives.ReadUInt16LittleEndian(cleared.AsSpan(p.at + 2 * i));
                return before == 0 ? after == 0 : after == (before | 0x8000);
            })), $"every palette colour blends but never-drawn 0x0000 ({palettes.Count} palette rows)");
        var paletteBytes = palettes.SelectMany(p => Enumerable.Range(p.at, p.n * 2)).ToHashSet();
        Check(Enumerable.Range(0, cleared.Length).Where(i => cleared[i] != plain[i]).All(paletteBytes.Contains), "nothing but the palettes changes (the picture's texels stay)");
        // Palette shares.
        ushort[] keys = [0, 0x8001, 0x8002, 0x8003, 5, 6];
        var p16 = NativeTerrainTextureImageWriter.SeeThroughPalette(keys, 16);
        Check(p16[0] == 0 && p16.Take(6).Order().SequenceEqual(keys.Order()), "few colours: each kept exactly");
        ushort[] crowd = [0, .. Enumerable.Range(1, 400).Select(i => (ushort)(0x8000 | i * 37 % 0x7FFF + 1)), .. Enumerable.Range(1, 100).Select(i => (ushort)(i * 91 % 0x7FFF + 1))];
        var p256 = NativeTerrainTextureImageWriter.SeeThroughPalette(crowd, 256);
        Check(p256[0] == 0 && p256.Count(e => (e & 0x8000) != 0) is > 180 and < 210 && p256.Count(e => e != 0 && (e & 0x8000) == 0) is > 40 and < 70,
            $"many colours: 0x0000 kept, the rest shared by kind ({p256.Count(e => (e & 0x8000) != 0)} blended, {p256.Count(e => e != 0 && (e & 0x8000) == 0)} solid)");
        Check(NativeTerrainTextureImageWriter.NearestKey(p16, 0x8003) == Array.IndexOf(p16, (ushort)0x8003) && (p16[NativeTerrainTextureImageWriter.NearestKey(p16, 0x8007)] & 0x8000) != 0 &&
              (p16[NativeTerrainTextureImageWriter.NearestKey(p16, 0x0004)] & 0x8000) == 0 && NativeTerrainTextureImageWriter.NearestKey(p16, 0) == 0, "a texel maps to a colour of its own kind");
    }

    // ---------------------------------------------------------------- the source games' textures
    static YotdTerrainTexture Texture(bool seeThrough, int blend) =>
        new([.. Enumerable.Range(0, 6).Select(_ => new YotdTextureQuad(0, 0, 500 << 6 | 32, 31, 31, (byte)(0x08 | blend << 5 | 0x80), (byte)(seeThrough ? 0x80 : 0)))]);

    static void Source()
    {
        Check(Texture(true, 1).SeeThrough && Texture(true, 1).Blend == 1 && Texture(true, 0).Blend == 0 && !Texture(false, 0).SeeThrough, "a texture's see-through flag and blend (page bits 5-6)");
        // Texture memory: page 8 (x 512), 8 bpp; palette at (512, 500): 0x0000, a blended blue, a solid blue.
        byte[] vram = new byte[0x80000];
        void Px(int x, int y, ushort c) => BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(2 * (y * 512 + x - 512)), c);
        Px(512, 500, 0); Px(513, 500, 0x8000 | 20 << 10 | 8 << 5); Px(514, 500, 20 << 10 | 8 << 5);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 16; x++) Px(512 + x, y, (ushort)((x < 4 ? 0 : x < 10 ? 1 : 2) * 0x0101));
        var texture = Texture(true, 1);
        var seen = YearOfTheDragonLevelData.Picture(vram, texture, seeThrough: true);
        var solid = YearOfTheDragonLevelData.Picture(vram, texture);
        Check(seen.Count(c => c.A == 0) > 0 && seen.Count(c => c.A == YearOfTheDragonLevelData.BlendedAlpha) > 0 && seen.Count(c => c.A == 255) > 0 &&
              seen.All(c => c.A is 0 or YearOfTheDragonLevelData.BlendedAlpha or 255), "a see-through picture: 0x0000 alpha 0, bit 15 alpha 128, others 255");
        Check(solid.All(c => c.A == 255) && seen.Zip(solid).All(p => p.First.A == 0 || p.First with { A = 255 } == p.Second), "the solid picture is as before (alpha 255), the colours the same");
    }

    // ---------------------------------------------------------------- the importers' shared build
    static async Task Import(bool withSeeThrough, int maxTextures)
    {
        // Six textures: 0 and 1 grey (solid), 2 and 3 blue (see-through, added), 4 blue (see-through, half and half), 5 blank
        // (solid, every texel 0x0000: drawn as nothing in its game, black in the solid picture).
        YotdTerrainTexture[] textures = [Texture(false, 0), Texture(false, 0), Texture(true, 1), Texture(true, 1), Texture(true, 0), Texture(false, 0)];
        Rgba32 Colour(int t) => t switch { 0 => new(100, 100, 100, 255), 1 => new(108, 104, 100, 255), 2 => new(20, 60, 120, 255), 3 => new(24, 64, 124, 255), 4 => new(30, 70, 140, 255), _ => new(0, 0, 0, 255) };
        Rgba32[] Picture(int t) => [.. Enumerable.Repeat(Colour(t), 64 * 64)];
        Rgba32[] SeeThroughPicture(int t) => t == 5 ? [.. Enumerable.Repeat(new Rgba32(0, 0, 0, 0), 64 * 64)] : !textures[t].SeeThrough ? Picture(t)
            : [.. Enumerable.Range(0, 64 * 64).Select(i => Colour(t) with { A = i % 64 < 8 ? (byte)0 : i % 64 < 56 ? (byte)128 : (byte)255 })];
        List<YotdSector> sectors = [];
        for (int j = 0; j < 4; j++)
        {
            List<YotdNearFace> faces = [];
            for (int i = 0; i < 6; i++)
            {
                float x = 1000 + 64 * i, y = 1000 + 64 * j;
                faces.Add(new(j, [new(x, y, 1000), new(x + 64, y, 1000), new(x + 64, y + 64, 1000), new(x, y + 64, 1000)],
                    [Grey(128), Grey(128), Grey(128), Grey(128)], [Grey(64), Grey(64), Grey(64), Grey(64)], i, 0, false));
            }
            sectors.Add(new(j, faces, null));
        }
        string folder = Path.Combine(Path.GetTempPath(), "see-through-smoke-" + Guid.NewGuid().ToString("N"));
        try
        {
            var source = new YearOfTheDragonLevelImport.TerrainFamilyLevel
            {
                Game = "Spyro 2", LevelName = "Test Springs", SceneName = "TEST SPRINGS", IdPrefix = "see",
                Sectors = sectors, Textures = textures, Picture = Picture, SeeThroughPicture = withSeeThrough ? SeeThroughPicture : null,
                Collision = [], GroundKinds = [], Map = (_, _, _) => null, Unmapped = _ => null,
                PicturePath = (f, t) => Path.Combine(f, $"test-{t:00}.png"), Refuse = m => new InvalidDataException(m),
            };
            var options = new YearOfTheDragonImportOptions { PictureFolder = folder, CheckTextureMemory = false, MaxTextures = maxTextures, Spawn = new(1100, 1100, 1040), Heading = 0 };
            YearOfTheDragonLevelImport.Carrier[] carriers = [.. Enumerable.Range(0, 10).Select(i => new YearOfTheDragonLevelImport.Carrier(10, i, 100))];
            var result = await YearOfTheDragonLevelImport.BuildAsync(source, null, carriers, null, options);
            var m = result.Materials;
            string label = $"{(withSeeThrough ? "with" : "without")} see-through pictures, at most {maxTextures} textures";
            if (!withSeeThrough)
            {
                Check(m.Count == 6 && m.All(x => x.SeeThrough == null) && result.Report.Warnings.Any(w => w.Contains("drawn opaque")) &&
                      result.Scene.Surfaces.Count == 24 && result.Scene.CollisionFaces == null,
                    $"{label}: every texture solid, the blank one drawn (black), the old words (an importer that gives no see-through pictures imports as before)");
                Check(Directory.GetFiles(folder).All(p => PngRgbaImage.ReadRgba(p, out _, out _).All(c => c.A == 255)), $"{label}: its pictures are all solid");
                return;
            }
            if (maxTextures >= 5)
            {
                Check(m.Count == 5 && m.Select(x => x.SeeThrough).SequenceEqual([null, null, 1, 1, 0]), $"{label}: see-through textures carry their blend (1 added, 0 half and half)");
                Check(result.Scene.Surfaces.Count == 20 && result.Scene.Surfaces.All(s => s.Vertices.All(v => v.X <= 1320)) &&
                      result.Scene.CollisionFaces is { Count: 8 } blankCollision && blankCollision.All(f => f.Vertices.Length == 3 && f.Vertices.All(v => v.X >= 1320 && v.Z == 1000)),
                    $"{label}: the blank texture's 4 faces are not drawn; their collision stays (8 undrawn triangles)");
                Check(result.Report.Warnings.Any(x => x.Contains("4 faces drawn with 1 blank textures")), $"{label}: the report says so");
                Check(result.Scene.Surfaces.All(s => s.Material!.SeeThrough == (s.Vertices[0].X >= 1128 ? s.Vertices[0].X >= 1256 ? 0 : 1 : (int?)null)),
                    $"{label}: the faces drawn with them are the see-through ones");
                var water = PngRgbaImage.ReadRgba(m[2].Image!, out int w, out int h);
                Check(w == 64 && h == 64 && water.Count(c => c.A == 0) == 8 * 64 && water.Count(c => c.A == 128) == 48 * 64 && water.Count(c => c.A == 255) == 8 * 64,
                    $"{label}: the water picture keeps its texels' alpha (0, 128, 255)");
                Check(PngRgbaImage.ReadRgba(m[0].Image!, out _, out _).All(c => c.A == 255), $"{label}: a solid picture stays solid");
                Check(result.Report.Warnings.Any(x => x.Contains("3 see-through textures") && x.Contains("drawn see-through") && x.Contains("solid")), $"{label}: the report says so");
                result.Scene.Validate();
                Check(result.Scene.Serialize().Length > 0 && System.Text.Encoding.UTF8.GetString(result.Scene.Serialize()).Contains("\"SeeThrough\": 0"), $"{label}: the scene saves them");
            }
            else
            {
                Check(m.Count == 3 && m.Select(x => x.SeeThrough).Order().SequenceEqual(new int?[] { null, 0, 1 }.Order()),
                    $"{label}: merged within their kind only (grey with grey, added water with added water; the half-and-half one stays)");
                Check(result.Scene.Surfaces.Where(s => s.Vertices[0].X < 1128).All(s => s.Material!.SeeThrough == null) &&
                      result.Scene.Surfaces.Where(s => s.Vertices[0].X is >= 1128 and < 1256).All(s => s.Material!.SeeThrough == 1), $"{label}: no solid face became see-through, no water solid");
                bool refused = false;
                try { await YearOfTheDragonLevelImport.BuildAsync(source, null, carriers, null, options with { MaxTextures = 2 }); }
                catch (InvalidDataException) { refused = true; }
                Check(refused, "at most 2 textures: refused rather than water merged into grass");
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
