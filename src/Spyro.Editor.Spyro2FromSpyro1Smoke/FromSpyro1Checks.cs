using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Source-free checks (no disc): Spyro the Dragon models read (animated with deltas, quads, textures; a gem's
/// still model), Spyro 2 models written and read back by the game's decoder, palette stacks, the edits file, and whole
/// conversions on synthetic Spyro 2 levels (the objects helper's synthetic levels and test CPU): a gem doing the level's
/// own gem code under a class of its own, a charge chest doing another level's vase code (with what that code makes), a
/// prop with no code, chained after objects brought from another Spyro 2 level, and the refusals.</summary>
internal static class FromSpyro1Checks
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    public static int Run()
    {
        try
        {
            Reader();
            Writer();
            Stacks();
            EditsFile();
            Catalog();
            Whole();
            Sizes();
            Console.WriteLine($"SPYRO2_FROM_SPYRO1_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"FAILED after {_checks} checks: {e.Message}");
            Console.WriteLine(e.StackTrace);
            return 1;
        }
    }

    private static void W32(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);
    private static void U32(byte[] b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), v);
    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    /// <summary>A Spyro the Dragon absolute vertex word (x bits 21-31, y 11-21, z/2 0-11; bit 0: the next is a delta).</summary>
    private static uint Abs(int x, int y, int z, bool next) => Spyro.Editor.Core.Crash.CrashSpyroModel.Absolute((x, y, z), next).Word;
    private static (int X, int Y, int Z) Decoded(int x, int y, int z) => Spyro.Editor.Core.Crash.CrashSpyroModel.Absolute((x, y, z), false).Decoded;

    /// <summary>A Spyro the Dragon animated package: one animation of two frames over four vertices; faces: a textured
    /// triangle (0 1 2, page at x 768 of texture memory, palette at x 544 row 300) and a both-sided quad (0 1 2 3);
    /// three colours; a collision capsule (radius 100, centres 40 and 160).</summary>
    internal static byte[] Spyro1Package()
    {
        var body = new List<byte>();
        void Word(uint w) { body.AddRange(BitConverter.GetBytes(w)); }
        // Near faces: length, then the triangle (8 + 12) and the quad (12).
        Word(20 + 12);
        Word(0u << 22 | 1u << 13 | 2u << 4 | 2);
        Word(0u << 19 | 1u << 10 | 2u << 1);
        body.AddRange(new byte[] { 0, 0, (544 / 16 & 0x3F) | (300 << 6) & 0xFF, (300 << 6) >> 8, 15, 0, 768 / 64, 0, 0, 15, 0, 15 });
        Word(0x80000000u | 0u << 22 | 1u << 13 | 2u << 4 | 1);
        Word(0u << 19 | 1u << 10 | 2u << 1);
        Word(3u << 2 | 1u << 11);
        int palette = body.Count;
        foreach (var (r, g, b) in new[] { (200, 10, 10), (10, 200, 10), (10, 10, 200) }) { body.Add((byte)r); body.Add((byte)g); body.Add((byte)b); body.Add(0xFF); }
        // Frames: frame 0 all absolute; frame 1 one absolute then three deltas in steps of 8.
        int frame0 = body.Count;
        Word(Abs(0, 0, 0, false)); Word(Abs(100, 0, 0, false)); Word(Abs(0, 100, 0, false)); Word(Abs(100, 100, -60, false));
        int frame1 = body.Count;
        Word(Abs(8, 0, 0, true));
        ushort Delta(int dx, int dy, int dz, bool next) => (ushort)((dx & 31) << 11 | (dy & 31) << 6 | (dz & 31) << 1 | (next ? 1 : 0));
        body.AddRange(BitConverter.GetBytes(Delta(11, 0, 0, true)));     // +88 in x: 11 x 8
        body.AddRange(BitConverter.GetBytes(Delta(-11, -12, 0, true)));  // back in x, y +96 (y -= -12 x 8)
        body.AddRange(BitConverter.GetBytes(Delta(11, 0, 8, false)));    // +88 in x, z -64 (z -= 8 x 8)
        while (body.Count % 4 != 0) body.Add(0);
        int header = 0x38 + 4, md = (header + 0x24 + 16 + 7) & ~7, trailer = md + body.Count;
        byte[] p = new byte[trailer + 24];
        W32(p, 0, 1);
        for (int k = 4; k < 20; k++) p[k] = 0xFF;
        p[4] = 3;
        U32(p, 0x14, 0x80000000u | (uint)trailer);
        W32(p, 0x34, md);
        W32(p, 0x38, header);
        BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(header), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(header + 2), 3);
        p[header + 6] = 2;                 // deltas in steps of 8
        p[header + 8] = 4; p[header + 9] = 4; p[header + 0xC] = 32;
        W32(p, header + 0x14, 0); W32(p, header + 0x18, palette);
        U32(p, header + 0x24, 0x05000000u | (uint)frame0); U32(p, header + 0x28, 4u << 24);
        U32(p, header + 0x2C, 0xFF000000u | (uint)frame1); U32(p, header + 0x30, 1u << 24);
        body.ToArray().CopyTo(p, md);
        BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(trailer), 260);
        U32(p, trailer + 4, 100u << 16 | 0x0201);
        U32(p, trailer + 8, 160u << 16 | 40); U32(p, trailer + 12, 160u << 16 | 40);
        return p;
    }

    /// <summary>A gem's still model: an octahedron of six vertices and eight lit faces (lighting normals, no colours).</summary>
    internal static byte[] GemPackage()
    {
        (int, int, int)[] v = [(40, 0, 0), (-40, 0, 0), (0, 40, 0), (0, -40, 0), (0, 0, -50), (0, 0, 50)];
        int[][] faces = [[0, 2, 4], [2, 1, 4], [1, 3, 4], [3, 0, 4], [2, 0, 5], [1, 2, 5], [3, 1, 5], [0, 3, 5]];
        int vat = 0x10, cat = (vat + 18 + 3) & ~3, fat = cat + 4;
        byte[] p = new byte[fat + 8 * faces.Length + 8];
        p[0] = 6; p[1] = (byte)faces.Length; p[2] = 0x36; p[3] = 0xFF;
        W32(p, 4, vat); W32(p, 8, cat); W32(p, 12, fat);
        for (int i = 0; i < v.Length; i++) { p[vat + 3 * i] = (byte)(sbyte)(v[i].Item1 / 2); p[vat + 3 * i + 1] = (byte)(sbyte)(v[i].Item2 / 2); p[vat + 3 * i + 2] = (byte)(sbyte)(v[i].Item3 / 2); }
        U32(p, cat, 0x7F7F7F);
        for (int k = 0; k < faces.Length; k++)
        {
            var f = faces[k];
            U32(p, fat + 8 * k, (uint)(f[0] << 23 | f[1] << 16 | f[2] << 9 | f[2] << 2 | 3));
            U32(p, fat + 8 * k + 4, 0x35B75B00);
        }
        return p;
    }

    private static void Reader()
    {
        var m = Spyro1Models.Read(Spyro1Package());
        var a = m.Animations[0];
        Check(m.Animations.Count == 1 && a.Frames.Count == 2 && a.VertexCount == 4 && a.Speed == 32 && !m.Still, "reader: one animation, two frames, four vertices, its speed");
        Check(a.Frames[0].SequenceEqual([Decoded(0, 0, 0), Decoded(100, 0, 0), Decoded(0, 100, 0), Decoded(100, 100, -60)]), "reader: absolute vertex words (their shared sign bits as the game reads them)");
        var d0 = Spyro.Editor.Core.Crash.CrashSpyroModel.Absolute((8, 0, 0), true).Decoded;
        Check(a.Frames[1].SequenceEqual([d0, (d0.X + 88, d0.Y, d0.Z), (d0.X, d0.Y + 96, d0.Z), (d0.X + 88, d0.Y + 96, d0.Z - 64)]), "reader: deltas in the animation's step, each from the vertex before");
        Check(a.FrameSounds.SequenceEqual([5, -1]) && m.SoundSlots[0] == 3, "reader: a frame's sound slot and the model's sound slots");
        Check(a.Faces.Count == 2 && a.Faces[0].Textured && !a.Faces[0].TwoSided && a.Faces[0].Corners.Select(c => c.Vertex).SequenceEqual([0, 1, 2]), "reader: the textured triangle");
        Check(a.Faces[0].Corners[1].U == 15 && a.Faces[0].Corners[2].V == 15 && a.Faces[0].Corners[0].R == 200 && a.Faces[0].Corners[2].B == 200, "reader: the triangle's corners keep their texture places and colours");
        Check(a.Faces[0].Clut == ((544 / 16 & 0x3F) | 300 << 6) && (a.Faces[0].Page & 15) == 12, "reader: palette and page words");
        Check(a.Faces[1].Corners.Length == 4 && a.Faces[1].TwoSided && a.Faces[1].Corners[3].Vertex == 3 && !a.Faces[1].Textured, "reader: the both-sided quad and its fourth corner");
        Check(m.Capsule == (100, 40, 160), "reader: the collision capsule (radius, low and high centres)");
        var gem = Spyro1Models.Read(GemPackage());
        Check(gem.Still && gem.Animations[0].Frames[0].Length == 6 && gem.Animations[0].Faces.Count == 8 && gem.Animations[0].Frames[0][4] == (0, 0, -50), "reader: a still model (signed bytes x 2), its lit faces");
        bool refused = false;
        byte[] patched = Spyro1Package();
        int h = I32(patched, 0x38);
        U32(patched, h + 0x28, 4u << 24 | 0x12);
        try { _ = Spyro1Models.Read(patched); } catch (InvalidDataException e) { refused = e.Message.Contains("changes its faces"); }
        Check(refused, "reader: a first animation that changes its faces per frame is refused in words");
    }

    private static uint[] Steps()
    {
        // A step table of the game's shape: steps of -12..12 in sixes on each axis (as the executable packs them).
        var t = new uint[128];
        int k = 0;
        foreach (int z in new[] { 12, 6, 0, -6, -12 })
            foreach (int y in new[] { 12, 6, 0, -6, -12 })
                foreach (int x in new[] { -12, -6, 0, 6, 12 })
                    if (k < 128) t[k++] = (uint)((x & 0x7FF) << 21 | ((-y) & 0x7FF) << 10 | ((-z) >> 1 & 0x3FF));
        return t;
    }

    private static void Writer()
    {
        var steps = Steps();
        var rnd = new Random(7);
        // Two animations: one still, one moving by small and large steps (step bytes, deltas and full positions).
        var rest = Enumerable.Range(0, 30).Select(i => (X: (i % 5) * 40 - 80, Y: (i / 5) * 30 - 75, Z: -(i % 7) * 20)).ToArray();
        var moving = Enumerable.Range(0, 6).Select(f => rest.Select((v, i) => (v.X + (f * i % 3) * 5, v.Y - f * 2, v.Z + (i == 7 ? f * 300 : 0))).ToArray()).ToList();
        List<Spyro2ModelFace> faces = [];
        for (int i = 0; i + 2 < 30; i += 3)
            faces.Add(new([i, i + 1, i + 2], [((byte)(i * 8), 20, 30), (40, 50, 60), (70, 80, 90)], i % 2 == 0,
                i == 3 ? new(0x1C, 0, 0x4C21, [(1, 2), (3, 4), (5, 6)]) : null));
        byte[] slots = new byte[16]; slots.AsSpan().Fill(0xFF); slots[0] = 9;
        var spec = new Spyro2ModelSpec([new([rest], [3], [-1]), new(moving, [2, 2, 3, 3, 4, 4], [-1, 0, -1, -1, -1, -1])], faces, slots, (120, 50, 300));
        byte[] model = Spyro2ModelWriter.Write(spec, steps);
        var back = YearOfTheDragonModels.FromBlock(model, new byte[0x80000], steps).Animated(0);
        Check(back.Count == 2 && back[0].Frames.Count == 1 && back[1].Frames.Count == 6, "writer: animations and frames read back by the game's decoder");
        int worst = 0;
        for (int a = 0; a < 2; a++)
            for (int f = 0; f < back[a].Frames.Count; f++)
                for (int i = 0; i < 30; i++)
                {
                    var want = a == 0 ? rest[i] : moving[f][i];
                    var got = back[a].Frames[f][i];
                    worst = Math.Max(worst, Math.Max(Math.Abs(got.X - want.Item1), Math.Max(Math.Abs(got.Y - want.Item2), Math.Abs(got.Z - want.Item3))));
                }
        int scale = back[1].Shift;
        Check(scale == 1 && worst <= Spyro2ModelWriter.DeltaTolerance << scale, $"writer: every vertex of every frame within {Spyro2ModelWriter.DeltaTolerance} stored units (the model reaches past 1,000, so it is stored at half size; worst {worst})");
        var bf = back[1].Faces;
        Check(bf.Count == 10 && bf.All(f => f.Vertices.Length == 3) && bf[2].Vertices.SequenceEqual([6, 7, 8]) && bf[2].TwoSided && !bf[1].TwoSided, "writer: faces read back in the order written, both-sided where asked");
        Check(bf[0].Colours[0] == (0, 20, 30) && bf[0].Colours[2] == (70, 80, 90), "writer: corner colours read back");
        Check(bf[1].Texture is { } t && t.Page == 0x1C && t.ClutX == (0x4C21 & 0x3F) * 16 && t.ClutY == 0x4C21 >> 6 && t.Uv.SequenceEqual([(1, 2), (3, 4), (5, 6)]), "writer: a texture's page, palette and corner places read back per corner");
        Check(back[1].FrameSounds.SequenceEqual([-1, 0, -1, -1, -1, -1]), "writer: a frame's sound slot");
        int h1 = I32(model, 0x3C + 4);
        Check(model[h1] == 6 && model[h1 + 4] == 30 && model[h1 + 3] == 2 && model[h1 + 6] == 2 && model[h1 + 1] >= 3, "writer: the animation header (frames, vertices, colours)");
        Check((I32(model, h1 + 0x28 + 8 * 4) >> 9 & 15) == 4 && (BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(h1 + 0x28 + 8)) >> 16 & 0xFF) == 0, "writer: frame lengths and sounds in the frames' second words");
        int col = I32(model, 0x14);
        Check(col > 0 && I32(model, 0x34) == col && model[col + 4] == 1 && model[col + 5] == 3 && BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(col + 6)) == 120 && I32(model, col) == (300 + 120) / 32 + 1, "writer: the collision capsule, as the game's creatures carry it");
        Check(model.AsSpan(4, 16).SequenceEqual(slots), "writer: the sound slots");
        // Large models are stored at a larger scale; colours beyond 128 are refused.
        var big = new Spyro2ModelSpec([new([rest.Select(v => (v.X * 20, v.Y * 20, v.Z * 20)).ToArray()], [1], [-1])], faces, slots, null);
        var bigBack = YearOfTheDragonModels.FromBlock(Spyro2ModelWriter.Write(big, steps), new byte[0x80000], steps).Animated(0);
        Check(bigBack[0].Shift >= 1 && Math.Abs(bigBack[0].Frames[0][29].X - rest[29].X * 20) <= 8, "writer: a model past 1,000 units is stored at a larger scale");
        var many = faces.Select((f, i) => f with { Colours = [((byte)i, 0, 0), ((byte)(100 + i), 0, 0), ((byte)(200 + i), 1, 0)] }).ToList();
        many.AddRange(Enumerable.Range(0, 50).Select(i => new Spyro2ModelFace([0, 1, 2], [((byte)i, 7, 7), ((byte)i, 8, 8), ((byte)i, 9, 9)], false, null)));
        bool refused = false;
        try { _ = Spyro2ModelWriter.Write(spec with { Faces = many }, steps); } catch (InvalidDataException e) { refused = e.Message.Contains("128 colours"); }
        Check(refused, "writer: more than 128 colours is refused (the converter reduces them first)");
        // The far count (a header's sixth byte): the game draws a far-off model from its first this-many vertices only, so a
        // model of more than 128 vertices (Spyro the Dragon's small gnorc has 147) must count every vertex its far faces use.
        // Capped at 128, the far faces used vertices the game had not placed: Year of the Dragon froze as Sunny Villa loaded
        // (a face sorted past the end of its depth table; emulator, 2026-11-29). The game's own models: none breaks it.
        var wide = Enumerable.Range(0, 150).Select(i => (X: (i % 10) * 12 - 60, Y: (i / 10 % 5) * 12 - 30, Z: -(i / 50) * 40)).ToArray();
        List<Spyro2ModelFace> wideFaces = [];
        for (int i = 0; i + 2 < 150; i += 3) wideFaces.Add(new([i, i + 1, i + 2], [(10, 20, 30), (40, 50, 60), (70, 80, 90)], false, null));
        byte[] wideModel = Spyro2ModelWriter.Write(new Spyro2ModelSpec([new([wide], [1], [-1]), new([wide, wide], [2, 2], [-1, -1])], wideFaces, slots, (60, 0, 80)), steps);
        var use = Spyro2ModelWriter.FarFaceUse(wideModel);
        Check(use.Count == 2 && use.All(u => u.Highest == 149 && u.FarCount == 150), $"writer: a 150-vertex model's far count covers every vertex its far faces use ({string.Join(", ", use)})");
        Check(Spyro2ModelWriter.FarFaceUse(model).All(u => u.Highest < u.FarCount && u.FarCount == 30), "writer: a small model's far count is its vertices (as before)");
        // The points the games' creatures read from their models (0x80055FA4: the k-th word of the frame's vertex stream): every
        // frame starts on a whole word with its first four vertices in full, so a word read there is never half a word in
        // (Charmed Ridge with Spyro the Dragon's dockworkers faulted on an odd address as it loaded, emulator 2026-11-29).
        bool aligned = true, points = true;
        foreach (var bytes in new[] { model, wideModel })
        {
            int count = I32(bytes, 0x00), data = I32(bytes, 0x38);
            for (int a = 0; a < count; a++)
            {
                int h = I32(bytes, 0x3C + 4 * a), frames = bytes[h], stream = data + I32(bytes, h + 0x20);
                var decoded = YearOfTheDragonModels.FromBlock(bytes, new byte[0x80000], steps).Animated(0)[a];
                for (int f = 0; f < frames; f++)
                {
                    uint w0 = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(h + 0x24 + 8 * f));
                    int at = stream + (int)(w0 & 0xFFFF) * 2;
                    aligned &= at % 4 == 0 && (w0 >> 25 & 1) == 1;
                    for (int k = 0; k < 4; k++)
                    {
                        uint w = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 4 * k));
                        int px = (int)w >> 21, py = (int)(w << 10) >> 21, pz = (int)(w << 20) >> 20;
                        var v = decoded.Frames[f][k];
                        int shift = decoded.Shift;
                        points &= Math.Abs((px << shift) - v.X) <= 2 << shift && Math.Abs((py << shift) - v.Y) <= 2 << shift && Math.Abs((pz << shift) - v.Z) <= 4 << shift;
                    }
                }
            }
        }
        Check(aligned, "writer: every frame's vertices start on a whole word, the first in full");
        Check(points, "writer: the first 4 words of every frame are its first vertices, as the games' creatures read them");
        // Each gem colour is an animation drawing the same faces in other colours.
        var gem = new Spyro2ModelSpec([.. Enumerable.Range(0, 3).Select(c => new Spyro2ModelAnimation([rest], [1], [-1]) { Recolour = s => ((byte)(c * 50), s.G, s.B) })], faces, slots, null);
        var gemBack = YearOfTheDragonModels.FromBlock(Spyro2ModelWriter.Write(gem, steps), new byte[0x80000], steps).Animated(0);
        Check(gemBack[2].Faces[0].Colours[0] == (100, 20, 30) && gemBack[0].Faces[0].Colours[0] == (0, 20, 30), "writer: an animation's own colours");
    }

    private static void Stacks()
    {
        // A level whose model palettes fade towards grey (16, 16, 16) over 8 rows.
        byte[] vram = new byte[0x80000];
        ushort C(int r, int g, int b) => (ushort)(r | g << 5 | b << 10);
        for (int i = 0; i < 16; i++)
            for (int k = 0; k < 8; k++)
            {
                int r = 2 * i, g = 31 - 2 * i, b = i;
                int Fade(int v) => (int)Math.Round(v + (16 - v) * k / 8.0);
                BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(((100 + k) * 512 + 64 + i) * 2), i == 0 ? (ushort)0 : C(Fade(r), Fade(g), Fade(b)));
            }
        byte[] anim = SourceFree.AnimatedModel(0x0C, (512 + 64) / 16 | 100 << 6, 16, 1);
        var fade = Spyro2PaletteStacks.Read(vram, [anim]);
        var stack = fade.Stack([0, C(30, 0, 0), C(0, 0, 0x1F)]);
        Check(stack[0, 1] == C(30, 0, 0) && stack[0, 0] == 0 && stack[7, 0] == 0, "stacks: row 0 is the palette; see-through stays see-through in every row");
        int r7 = stack[7, 1] & 31, g7 = stack[7, 1] >> 5 & 31;
        Check(Math.Abs(r7 - 18) <= 2 && Math.Abs(g7 - 14) <= 2, $"stacks: row 7 fades as the level's own palettes do (towards its fog), here {r7},{g7}");
        var space = new Spyro2TextureSpace(vram);
        Spyro2PaletteStacks.MarkModel(space, anim);
        Check(!space.Free(64, 107, 1, 1) && space.Free(64, 108, 1, 1), "stacks: a model's whole stack is marked used");
        var spot = Spyro2PaletteStacks.Place(space, vram, stack, out bool added);
        Check(spot is { } s && added && s.Y + Spyro2PaletteStacks.Rows <= 512 && s.X % 16 == 0, "stacks: a new stack goes where the memory is empty, never past its bottom");
        var again = Spyro2PaletteStacks.Place(space, vram, stack, out bool addedAgain);
        Check(again == spot && !addedAgain, "stacks: an equal stack already in place is shared");
        var empty = Spyro2PaletteStacks.Read(new byte[0x80000], []);
        Check((empty.Stack([C(31, 31, 31)])[7, 0] & 31) <= 4, "stacks: a level without model palettes fades to black");
    }

    private static void EditsFile()
    {
        var edits = new Spyro2Edits();
        var glimmer = edits.For(Spyro2Levels.All[1]);
        glimmer.FromSpyro1 = new();
        var gem = glimmer.FromSpyro1.Add(0x55, "", new Vector3f(100, 200, 30), 64);
        var sheep = glimmer.FromSpyro1.Add(0x0A, "artisans", new Vector3f(120, 210, 30), 0, null);
        glimmer.FromSpyro1.SetGemValue(gem.Id, 10);
        glimmer.FromSpyro1.Move(sheep.Id, new Vector3f(1, 2, 3));
        Check(gem.Id == 1 && sheep.Id == 2 && !glimmer.IsEmpty, "edits: ids in order; the level has edits");
        var back = Spyro2Edits.FromJson(edits.ToJson());
        var b = back.Find(1)!;
        Check(b.FromSpyro1!.Objects.Count == 2 && b.FromSpyro1.Objects[0].Class == 0x55 && b.FromSpyro1.Objects[0].GemValue == 10 && b.FromSpyro1.Objects[1].SourceLevel == "artisans" && b.FromSpyro1.Objects[1].Position == new Vector3f(1, 2, 3), "edits: written and read back as JSON");
        Check(edits.ToJson().Contains("\"fromSpyro1\""), "edits: saved under \"fromSpyro1\"");
        glimmer.FromSpyro1.Remove(1); glimmer.FromSpyro1.Remove(2);
        glimmer.Tidy();
        Check(glimmer.FromSpyro1 is null && glimmer.IsEmpty, "edits: emptied, tidied away; an empty list is no edit");
        // The game-wide colours carry every part of a level's edits (a dropped part once lost edits).
        var withColours = new Spyro2Edits { WholeGame = new Spyro2GameEdits { SpyroColours = new() { [Spyro2SpyroColours.Parts[0].Key] = "#204080" } } };
        var lv = withColours.For(Spyro2Levels.All[1]);
        lv.FromSpyro1 = new(); lv.FromSpyro1.Add(0x53, "", new Vector3f(1, 1, 1), 0);
        var found = Spyro2LookWriter.Find(withColours, Spyro2Levels.All[1]);
        Check(found?.FromSpyro1?.Objects.Count == 1, "edits: Spyro 2's game-wide colours keep the level's objects from Spyro the Dragon");
        Check(Bad(() => new Spyro2Spyro1Edits().Add(0x55, "", default, 300)) && Bad(() => new Spyro2Spyro1Edits().Add(0x55, "", default, 0, 3)) && Bad(() => new Spyro2Spyro1Edits().Add(0x300, "", default, 0)), "edits: headings 0-255, gem values 1/2/5/10/25 and Spyro the Dragon's classes are checked");
    }

    private static bool Bad(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }

    private static void Catalog()
    {
        var kinds = Spyro2Spyro1Catalog.Kinds;
        Check(kinds.Select(k => k.Class).Distinct().Count() == kinds.Count, "catalog: each Spyro the Dragon class once");
        Check(Enumerable.Range(0x53, 5).All(c => Spyro2Spyro1Catalog.Find(c)!.Role == Spyro2Spyro1Role.Gem) && Spyro2Spyro1Catalog.GemValue(0x53) == 1 && Spyro2Spyro1Catalog.GemValue(0x57) == 25, "catalog: the five gems and their values");
        Check(Spyro2Spyro1Catalog.Find(0x0C2)!.Role == Spyro2Spyro1Role.Basket && Spyro2Spyro1Catalog.Find(0x0C3)!.Role == Spyro2Spyro1Role.Vase && Spyro2Spyro1Catalog.Find(0x191)!.Role == Spyro2Spyro1Role.StrongChest && Spyro2Spyro1Catalog.Find(0x1A5)!.Role == Spyro2Spyro1Role.LifeChest, "catalog: chests by what opens them, the life chest");
        Check(Spyro2Spyro1Catalog.Find(0x0FA)!.Role == Spyro2Spyro1Role.Talker && Spyro2Spyro1Catalog.Find(0x14B)!.Role == Spyro2Spyro1Role.Statue && Spyro2Spyro1Catalog.Find(0x0A)!.Role == Spyro2Spyro1Role.Fodder && Spyro2Spyro1Catalog.Find(0x72)!.Role == Spyro2Spyro1Role.Enemy && Spyro2Spyro1Catalog.Find(0x0DE)!.Role == Spyro2Spyro1Role.Prop, "catalog: statues, fodder, enemies, props");
        // A talker's settings: a header word, pointers to its name and two lines (script bytes, then text), the strings.
        byte[] talk = new byte[64];
        W32(talk, 0, 0x01000007);
        System.Text.Encoding.ASCII.GetBytes("Pogo\0").CopyTo(talk, 16);
        talk[24] = 5; talk[25] = 0x28; talk[26] = 0x19; talk[27] = 0x27; talk[28] = 0x03; System.Text.Encoding.ASCII.GetBytes("Hi Spyro\0").CopyTo(talk, 29);
        talk[40] = 2; talk[41] = 0x2A; System.Text.Encoding.ASCII.GetBytes("Bye\0").CopyTo(talk, 42);
        List<(int Word, int Target)> inner = [(4, 16), (8, 24), (12, 40)];
        byte[] said = Spyro2Spyro1Import.Words(talk, inner, "Crystal Dragon", "Hello there", "test", "test");
        string At(int o) { int e = Array.IndexOf(said, (byte)0, o); return System.Text.Encoding.ASCII.GetString(said, o, e - o); }
        Check(said.AsSpan(0, 64).SequenceEqual(talk) && At(inner[0].Target) == "Crystal Dragon" && inner[1].Target == inner[2].Target, "talker: the new name and words follow the settings; both lines say the words");
        Check(said[inner[1].Target] == 3 && said[inner[1].Target + 1] == 0x27 && said[inner[1].Target + 2] == 0x03 && At(inner[1].Target + 3) == "Hello there", "talker: the line keeps its script bytes before the words, all but the speech (0x28 n)");
        Check(Spyro2Spyro1Catalog.Gems(new Spyro2Spyro1Object { Class = 0x56 }) == 10 && Spyro2Spyro1Catalog.Gems(new Spyro2Spyro1Object { Class = 0x56, GemValue = 2 }) == 2
            && Spyro2Spyro1Catalog.Gems(new Spyro2Spyro1Object { Class = 0xC2 }) == Spyro2Spyro1Catalog.DefaultHolderGems && Spyro2Spyro1Catalog.Gems(new Spyro2Spyro1Object { Class = 0x0A }) == 0,
            "catalog: the gems each object adds (for the level's gem line)");
        Check(Spyro2Spyro1Catalog.HoldsGems(Spyro2Spyro1Role.Basket) && !Spyro2Spyro1Catalog.HoldsGems(Spyro2Spyro1Role.LifeChest) && !Spyro2Spyro1Catalog.HoldsGems(Spyro2Spyro1Role.Fodder), "catalog: what holds gems");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Whole conversions on synthetic levels.

    private const uint Base = Spyro2Overlay.Base;
    private const int Zero = 0, At = 1, V0 = 2, V1 = 3, A0 = 4, A1 = 5, T0 = 8, T6 = 14, S0 = 16, S1 = 17, S4 = 20, Sp = 29, Ra = 31;

    /// <summary>A synthetic overlay whose update runs each listed class's case (it marks the object's +0x49 with its own
    /// byte; one may make another class through the spawn global), whose spawn function sets up <paramref name="setUp"/>
    /// (marking +0x49 0x77), and the particle functions.</summary>
    internal static byte[] Overlay((int Class, byte Mark, int Makes)[] cases, int setUp)
    {
        var a = new Asm(Base);
        a.L("ptable");
        for (int k = 0; k < 83; k++) a.Addr("pdef");
        a.Words(4);
        a.L("update").Addiu(Sp, Sp, -64).Sw(Ra, 60, Sp).Sw(S4, 56, Sp).Sw(S1, 52, Sp)
            .Lui(T6, 0x8007).Addiu(T6, T6, -31248)
            .Jal(Spyro2Overlay.BuildActiveList).Sw(T6, 32, Sp)
            .Lw(A0, 32, Sp).Jal(Spyro2Overlay.StepAnimations).Addiu(A1, Zero, 2)
            .L("loop").Lw(T6, 32, Sp).Nop().Lw(S4, 0, T6).Addiu(T6, T6, 4).Beq(S4, Zero, "end").Sw(T6, 32, Sp)
            .L("head").Lbu(V0, 72, S4).Nop().Sltiu(V0, V0, 128).Beq(V0, Zero, "next").Nop()
            .Lbu(V0, 66, S4).Lh(V1, 54, S4).Andi(V0, V0, 1);
        foreach (var c in cases) a.Addiu(V0, Zero, c.Class).Beq(V1, V0, $"case{c.Class}").Nop();
        a.J("next").Nop();
        foreach (var c in cases)
        {
            // A case that tests its own object's class (as the vases' case does): marks 0x22 instead when it isn't c.Class.
            a.L($"case{c.Class}").Addiu(T0, Zero, c.Mark).Lh(V1, 54, S4).Addiu(V0, Zero, c.Class).Beq(V1, V0, $"own{c.Class}").Nop()
                .Addiu(T0, Zero, 0x22).L($"own{c.Class}").Sb(T0, 0x49, S4);
            if (c.Makes > 0) a.LoadGlobal(V0, Spyro2Overlay.SpawnGlobal).Addiu(A0, Zero, c.Makes).Jalr(V0).Addu(A1, S4, Zero).Sw(V0, 0x4C, S4);
            a.J("next").Nop();
        }
        a.L("next").Lw(T6, 32, Sp).Nop().Lw(S4, 0, T6).Addiu(T6, T6, 4).Bne(S4, Zero, "head").Sw(T6, 32, Sp)
            .L("end").Lw(Ra, 60, Sp).Lw(S4, 56, Sp).Lw(S1, 52, Sp).Addiu(Sp, Sp, 64).Jr(Ra).Nop();
        a.L("spawn").Addiu(Sp, Sp, -32).Sw(Ra, 28, Sp).Sw(S1, 24, Sp).Sw(S0, 20, Sp).Addu(S1, A0, Zero)
            .Jal(Spyro2Overlay.TakeDynamicSlot).Nop().Addu(S0, V0, Zero).Sh(S1, 54, S0)
            .Addiu(V0, Zero, setUp).Beq(S1, V0, "init").Nop().J("sdone").Nop()
            .L("init").Addiu(T0, Zero, 0x77).Sb(T0, 0x49, S0)
            .L("sdone").Addu(V0, S0, Zero).Lw(Ra, 28, Sp).Lw(S1, 24, Sp).Lw(S0, 20, Sp).Jr(Ra).Addiu(Sp, Sp, 32);
        a.L("pupdate").Addiu(Sp, Sp, -8).Addiu(Sp, Sp, 8).Jr(Ra).Nop();
        a.L("pspawn").Addiu(Sp, Sp, -8).Jal(Spyro2Overlay.TakeParticle).Nop().Sltiu(V0, A1, 83).Beq(V0, Zero, "pdef").Sll(V0, A1, 2)
            .Hi(At, "ptable").Addu(At, At, V0).Lo(35, V0, At, "ptable").Nop().Jr(V0).Nop()
            .L("pdef").Addiu(Sp, Sp, 8).Jr(Ra).Nop();
        return a.Build(4096);
    }

    /// <summary>A record field of object <paramref name="index"/> in a level entry, set.</summary>
    private static void SetRecord(byte[] entry, int index, int at, byte value)
    {
        var subs = Spyro2LevelData.Subfile(entry, "test");
        var file = Spyro2LogicFile.Parse(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), "test");
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        entry[subs[3].Offset + objectsAt + 8 + index * 0x58 + at] = value;
    }

    private static void Whole()
    {
        var glimmer = Spyro2Levels.All[1];
        var colossus = Spyro2Levels.All[3];
        var steps = Steps();
        // Glimmer: gems (class 1) and its own class 100; its texture memory full above row 256, with one model palette
        // stack there; object 0 a gem (remembered for good, value 2), object 1 a 100.
        byte[] bvram = new byte[0x80000];
        for (int i = 0; i < 256 * 512; i++) bvram[2 * i] = 1;
        var bOverlay = Overlay([(1, 0xC1, 0), (100, 0xB1, 0)], 999);
        var bEntry = SourceFree.Entry(bvram, SourceFree.Bank(2), 2, [(1, SourceFree.StaticModel()), (100, SourceFree.StaticModel())], [(1, new byte[24], []), (100, new byte[24], [])]);
        SetRecord(bEntry, 0, 0x3B, 125); SetRecord(bEntry, 0, 0x50, 2);
        // Colossus: vases (201: mark 0x21, makes a 307) whose pieces (307: mark 0x37) are set up by its spawn function.
        var aOverlay = Overlay([(201, 0x21, 307), (307, 0x37, 0)], 307);
        var aEntry = SourceFree.Entry(new byte[0x80000], SourceFree.Bank(1), 1, [(201, SourceFree.StaticModel()), (307, SourceFree.StaticModel())], [(201, new byte[4], [])]);
        SetRecord(aEntry, 0, 0x3B, 125); SetRecord(aEntry, 0, 0x50, 5);
        Spyro2SourceLevel Source(Spyro2Level l) => l.Index == 3 ? Spyro2SourceLevel.From(l, aEntry, aOverlay) : Spyro2SourceLevel.From(l, bEntry, bOverlay);
        // Spyro the Dragon: the gem's shared model, a charge chest and a tree (the animated test package), at x 768 of its
        // texture memory with a palette at x 544 row 300.
        byte[] s1vram = new byte[0x80000];
        for (int y = 0; y < 16; y++) for (int x = 0; x < 4; x++) BinaryPrimitives.WriteUInt16LittleEndian(s1vram.AsSpan((y * 512 + 256 + x) * 2), (ushort)(0x1234 + x + y));
        for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(s1vram.AsSpan((300 * 512 + 32 + i) * 2), (ushort)(0x0421 * i + 1));
        (byte[], byte[]) Spyro1(int cls, string level) => cls == 0x53 ? (GemPackage(), new byte[0x80000]) : (Spyro1Package(), s1vram);
        var edits = new Spyro2Spyro1Edits();
        edits.Add(0x55, "", new Vector3f(300, 400, 50), 0);              // a blue gem (5)
        edits.Add(0x0C3, "stonehill", new Vector3f(320, 400, 50), 64, 2); // a charge chest holding 2
        edits.Add(0x0DE, "stonehill", new Vector3f(340, 400, 50), 0);    // a tree
        edits.Add(0x53, "", new Vector3f(360, 400, 50), 0);              // a red gem (1): the same kind as the blue one
        var release = (byte[])bOverlay.Clone();
        var (entry, overlay, report) = Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, edits, Spyro1, Source, steps, 1 << 20);

        Check(report.Kinds.Count == 3 && report.Kinds[0].Class == Spyro2Spyro1Import.FirstClass && report.Kinds.Select(k => k.Class).Distinct().Count() == 3, "whole: three kinds (both gems one kind), each a class of its own from 223");
        Check(report.Kinds[0].HostClass == 1 && report.Kinds[0].HostLevel == "Glimmer" && report.Kinds[1].HostClass == 201 && report.Kinds[1].HostLevel == "Colossus" && report.Kinds[2].HostClass == 0, "whole: the gem does Glimmer's own gem code, the charge chest Colossus's vase code, the tree none");
        Check(report.Gems == 5 + 2 + 1 && report.Objects == 4, "whole: the gems they add (5, the chest's 2, 1)");
        var data = Spyro2LevelData.Parse(glimmer, entry);
        Check(data.Objects.Count == 6 && data.Objects[2].Class == 223 && data.Objects[3].Class == 224 && data.Objects[4].Class == 225 && data.Objects[5].Class == 223, "whole: the objects follow the level's own, each with its kind's class");
        Check(data.Objects[2].Byte50 == 5 && data.Objects[5].Byte50 == 1 && data.Objects[3].Byte50 == 2 && data.Objects[3].Heading == 64 && data.Objects[2].Position == new Vector3f(300, 400, 50), "whole: gem values (a gem's own colour, a holder's given value), place and heading");
        Check(data.Objects[2].Record[0x3B] == 125 && data.Objects[3].Record[0x3B] == 125 && data.Objects[4].Record[0x3B] == 0x7F && data.Objects[2].Record[0x43] == 0xFF, "whole: gems and holders remembered for good as their Spyro 2 kinds; the prop as scenery; no activation group");
        var regs = Spyro2Models.Registered(entry);
        Check(regs.Select(r => r.Class).SequenceEqual([0, 1, 100, 223, 224, 225, 307, 0]), "whole: the converted models and the vase's pieces' model are registered before the list's end");
        IReadOnlyList<YotdAnimation> Anims(int cls) => YearOfTheDragonModels.FromBlock(ModelBytes(entry, cls), new byte[0x80000], steps).Animated(0);
        var gemAnims = Anims(223);
        Check(gemAnims.Count == 5 && gemAnims.All(a => a.Frames.Count == 1) && gemAnims[2].Faces[0].Colours[0].B > gemAnims[2].Faces[0].Colours[0].R && gemAnims[0].Faces[0].Colours[0].R > gemAnims[0].Faces[0].Colours[0].B,
            "whole: the gem model has an animation per colour (the gem code picks it by value): red first, blue third");
        var tree = Anims(225);
        Check(tree.Count == 1 && tree[0].Frames.Count == 2 && Math.Abs(tree[0].Frames[1][1].X - tree[0].Frames[1][0].X - 88) <= 4, "whole: the prop keeps its own animation");
        var chest = Anims(224)[0];
        // Spyro the Dragon's one-sided triangle 0 1 2 turns front out as 0 2 1 in Spyro 2; its quad as 0 1 3 + 0 3 2.
        Check(chest.Faces[0].Vertices.SequenceEqual([0, 2, 1]) && chest.Faces[1].Vertices.SequenceEqual([0, 1, 3]) && chest.Faces[2].Vertices.SequenceEqual([0, 3, 2]) && chest.Faces[1].TwoSided,
            "whole: a one-sided triangle is reversed, a quad split into two triangles turning the same way");
        var subs = Spyro2LevelData.Subfile(entry, "Glimmer");
        byte[] vram = entry.AsSpan(subs[0].Offset, 0x80000).ToArray();
        var field = Spyro2ModelFaces.TextureFields(ModelBytes(entry, 224))[0];
        Check(field.PageY >= 256 && field.ClutY >= 256 && field.ClutY + 7 <= 511, "whole: pictures and palette stacks go to empty room, a stack never past the bottom");
        ushort Half(byte[] v, int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(v.AsSpan((y * 512 + x) * 2));
        int index = Half(vram, field.PageX + field.U[2] / 4, field.PageY + field.V[2]) >> (field.U[2] % 4 * 4) & 15;
        int srcIndex = Half(s1vram, 256, 0) & 15;
        Check(Half(vram, field.ClutX + index, field.ClutY) == Half(s1vram, 32 + srcIndex, 300), "whole: a converted face's corner reads the texel colour it had in Spyro the Dragon");
        Check(Enumerable.Range(1, 7).All(k => Half(vram, field.ClutX + 1, field.ClutY + k) != 0), "whole: the palette's faded rows are written under it");

        // The code: Glimmer's update, then the copies: a gem of class 223 runs Glimmer's gem case, a 224 Colossus's vase
        // case (making a 307 set up by Colossus's spawn code), the tree nothing.
        var cpu = new Cpu();
        cpu.Images.Add((Base, overlay));
        uint list = 0x800685F0, objects = 0x80100000, slot = 0x80110000;
        int[] classes = [1, 100, 223, 224, 225, 201];
        for (int k = 0; k < classes.Length; k++)
        {
            uint o = objects + 0x58 * (uint)k;
            cpu.W32(list + 4 * (uint)k, o);
            cpu.Mem[o + 0x36] = (byte)classes[k]; cpu.Mem[o + 0x37] = (byte)(classes[k] >> 8);
        }
        cpu.W32(list + 4 * (uint)classes.Length, 0);
        var bo = Spyro2Overlay.Parse(glimmer, bOverlay);
        cpu.W32(Spyro2Overlay.SpawnGlobal, bo.Spawn.Function);
        cpu.W32(Spyro2Overlay.ParticleSpawnGlobal, bo.ParticleSpawner);
        cpu.ExeResult = (t, c) => t == Spyro2Overlay.TakeDynamicSlot ? slot : 0;
        cpu.Call(bo.Update.Function);
        byte Mark(int k) => cpu.R8(objects + 0x58 * (uint)k + 0x49);
        Check(Mark(0) == 0xC1 && Mark(1) == 0xB1, "run: the level's own gem and class 100 run their own code once");
        Check(Mark(2) == 0xC1, "run: the Spyro the Dragon gem (223) runs the gem's code");
        Check(Mark(3) == 0x21 && cpu.R8(slot + 0x36) == 307 % 256 && cpu.R8(slot + 0x49) == 0x77, "run: the charge chest (224) runs Colossus's vase code, which makes a piece set up by Colossus's spawn code");
        Check(report.Kinds[1].ClassTests == 1 && report.Kinds[0].ClassTests == 1, "run: the host code's tests of its own class (the vase's \"am I a 201\") name the new class, so the alias takes the host's own branch");
        Check(Mark(4) == 0 && Mark(5) == 0, "run: the tree has no code; a vase of the real class 201 is not run by the alias");
        Check(cpu.Calls.GetValueOrDefault(Spyro2Overlay.BuildActiveList) == 1 && cpu.Reg[29] == 0x801F0000, "run: one frame's work done once, the stack back where it was");

        // After objects brought from another Spyro 2 level: their copy runs first, then these.
        var imports = new Spyro2ImportEdits();
        imports.Add(colossus, 0, new Vector3f(200, 400, 50), 0);
        var (ie, io, ir) = Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, imports, Source, [], 1 << 20);
        var gemOnly = new Spyro2Spyro1Edits();
        gemOnly.Add(0x54, "", new Vector3f(300, 400, 50), 0);
        var (e2, o2, r2) = Spyro2Spyro1Import.Apply(glimmer, ie, io, release, ir, gemOnly, Spyro1, Source, steps, 1 << 20);
        var cpu2 = new Cpu();
        cpu2.Images.Add((Base, o2));
        int[] classes2 = [201, 223, 1];
        for (int k = 0; k < classes2.Length; k++)
        {
            uint o = objects + 0x58 * (uint)k;
            cpu2.W32(list + 4 * (uint)k, o);
            cpu2.Mem[o + 0x36] = (byte)classes2[k]; cpu2.Mem[o + 0x37] = (byte)(classes2[k] >> 8);
        }
        cpu2.W32(list + 12, 0);
        cpu2.W32(Spyro2Overlay.SpawnGlobal, bo.Spawn.Function);
        cpu2.ExeResult = (t, c) => t == Spyro2Overlay.TakeDynamicSlot ? slot : 0;
        cpu2.Call(bo.Update.Function);
        Check(cpu2.R8(objects + 0x49) == 0x21 && cpu2.R8(objects + 0x58 + 0x49) == 0xC1 && cpu2.R8(objects + 0xB0 + 0x49) == 0xC1 && cpu2.Reg[29] == 0x801F0000,
            "run: with a vase brought from Colossus, its copy and the Spyro the Dragon gem's both run, chained, and return to the game");
        Check(Spyro2LevelData.Parse(glimmer, e2).Objects.Count == 4 && Spyro2Models.Registered(e2).Select(r => r.Class).Contains(201), "whole: the gem follows the brought vase; the vase's model stays registered");

        // Only props: no code at all.
        var props = new Spyro2Spyro1Edits();
        props.Add(0x0DE, "stonehill", new Vector3f(300, 400, 50), 0);
        var (pe, po, pr) = Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, props, Spyro1, Source, steps, 1 << 20);
        Check(po.SequenceEqual(bOverlay) && pr.OverlayGrowth == 0 && pr.Kinds[0].HostClass == 0, "whole: props alone leave the program as it was");

        // A host whose code makes more of its own kind (Scorch's and Colossus' hooded swordsman, class 279, does: the creature
        // whose job Spyro the Dragon's creatures take in the 11 levels with none of their own): followed once, not for ever.
        // (Followed for ever, the stack overflowed and the editor closed while Add Object listed Spyro the Dragon's kinds for
        // Summer Forest: the owner's crash of 2026-11-24.)
        var selfOverlay = Overlay([(201, 0x21, 307), (307, 0x37, 307)], 307);
        Spyro2SourceLevel SelfSource(Spyro2Level l) => l.Index == 3 ? Spyro2SourceLevel.From(l, aEntry, selfOverlay) : Spyro2SourceLevel.From(l, bEntry, bOverlay);
        var chestOnly = new Spyro2Spyro1Edits();
        chestOnly.Add(0x0C3, "stonehill", new Vector3f(320, 400, 50), 0, 2);
        (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report)? self = null;
        string? selfRefusal = null;
        var worker = new Thread(() =>
        {
            try { self = Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, chestOnly, Spyro1, SelfSource, steps, 1 << 20); }
            catch (InvalidDataException e) { selfRefusal = e.Message; }
        }, 256 * 1024);
        worker.Start();
        worker.Join();
        Check(selfRefusal == null && self is { } made && made.Report.Kinds.Count == 1 && made.Report.Kinds[0].HostClass == 201 && made.Report.Kinds[0].HostLevel == "Colossus",
            $"whole: a host whose code makes more of the kind it makes is followed once and builds (on a small stack){(selfRefusal != null ? ": " + selfRefusal : "")}");
        var selfCopied = self!.Value.Report.Code?.Sources.SelectMany(x => x.Classes).ToList() ?? [];
        Check(selfCopied.Count(c => c == 307) == 1 && selfCopied.Contains(201) && self.Value.Overlay.Length > bOverlay.Length, "whole: the piece it makes gets its own code once, the chest the vase's");
        Check(Spyro2Spyro1Import.MaxDependencyDepth is >= 64 and <= 1024, "whole: what a host's code makes is followed only so deep (a refusal, never the editor's stack)");

        // Refusals, in words.
        bool Refused(Func<object> f, string words)
        {
            try { f(); return false; }
            catch (InvalidDataException e) { return e.Message.Contains(words); }
        }
        Check(Refused(() => Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, edits, Spyro1, Source, steps, 3000), "no memory left"), "refused: no memory left");
        byte[] full = new byte[0x80000];
        Array.Fill(full, (byte)1);
        var fullEntry = SourceFree.Entry(full, SourceFree.Bank(2), 2, [(1, SourceFree.StaticModel()), (100, SourceFree.StaticModel())], [(1, new byte[24], [])]);
        // A level whose texture memory is full: the kind comes in its pictures' colours (no picture, no palette), with a word said.
        var (_, _, plainReport) = Spyro2Spyro1Import.Apply(glimmer, fullEntry, bOverlay, release, null, props, Spyro1, Source, steps, 1 << 20);
        Check(plainReport.TextureHalfwords == 0 && plainReport.Palettes == 0 && plainReport.Warnings.Any(w => w.Contains("plain colours")), "no texture room: drawn in plain colours instead of refused");
        var lastSlot = SourceFree.Entry(bvram, SourceFree.Bank(2), 2, [.. Enumerable.Range(400, 60).Select(c => (c, SourceFree.StaticModel()))], [(100, new byte[24], [])]);
        var (filledSlots, _, _) = Spyro2Spyro1Import.Apply(glimmer, lastSlot, bOverlay, release, null, props, Spyro1, Source, steps, 1 << 20);
        Check(Spyro2Models.Registered(filledSlots).Count == 63 &&
              BinaryPrimitives.ReadInt32LittleEndian(filledSlots.AsSpan(Spyro2Models.RegistrationOffsets + 63 * 4)) == 0,
            "whole: a crossover prop in the last object model slot leaves a zero offset for the native loader");
        var many = SourceFree.Entry(bvram, SourceFree.Bank(2), 2, [.. Enumerable.Range(400, 61).Select(c => (c, SourceFree.StaticModel()))], [(100, new byte[24], [])]);
        Check(Refused(() => Spyro2Spyro1Import.Apply(glimmer, many, bOverlay, release, null, props, Spyro1, Source, steps, 1 << 20), "no room for more kinds of objects"), "refused: a crossover model cannot use the zero offset slot");
        var unknown = new Spyro2Spyro1Edits();
        unknown.Objects.Add(new Spyro2Spyro1Object { Id = 1, Class = 0x1FF, Position = new Vector3f(1, 1, 1) });
        Check(Refused(() => Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, unknown, Spyro1, Source, steps, 1 << 20), "does not know what it would do"), "refused: a class the editor has no job for");
        var far = new Spyro2Spyro1Edits();
        far.Add(0x0DE, "stonehill", new Vector3f(20000, 1, 1), 0);
        Check(Refused(() => Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, far, Spyro1, Source, steps, 1 << 20), "outside the level"), "refused: a place outside the level");
        var notGem = new Spyro2Spyro1Edits();
        notGem.Add(0x0DE, "stonehill", new Vector3f(1, 1, 1), 0, 5);
        Check(Refused(() => Spyro2Spyro1Import.Apply(glimmer, bEntry, bOverlay, release, null, notGem, Spyro1, Source, steps, 1 << 20), "holds no gems"), "refused: a gem value on a prop");
        bool noDisc = false;
        try
        {
            var le = new Spyro2LevelEdits { Level = 1, LevelName = "Glimmer", FromSpyro1 = edits };
            _ = Spyro2Spyro1Import.Write(null!, new Spyro2LevelWriteResult(glimmer, bEntry, 2, 0, 0, 2, 2, 2, 0, 1 << 20), le, null);
        }
        catch (InvalidDataException e) { noDisc = e.Message.Contains("Spyro the Dragon (USA) disc"); }
        Check(noDisc, "refused: building without the Spyro the Dragon disc says to open it");
        var nothing = Spyro2Spyro1Import.Write(null!, new Spyro2LevelWriteResult(glimmer, bEntry, 2, 0, 0, 2, 2, 2, 0, 1 << 20), new Spyro2LevelEdits { Level = 1 }, null);
        Check(ReferenceEquals(nothing.Entry, bEntry), "whole: no objects from Spyro the Dragon, nothing changed (and no disc needed)");
    }

    /// <summary>Sizes (the owner, 2026-11-24: "make sure all objects from all games are the size they are from the original
    /// game"; then "resized to match" for gems): a Spyro the Dragon model converted for Spyro 2 or for Year of the Dragon is, as
    /// that game decodes it, the size Spyro the Dragon draws it, and a gem the host's own gem's size (its still models at twice their stored bytes, its animated ones at their decoded size;
    /// Spyro stands as high in all three games): a gem, a creature and a prop, into each game.</summary>
    private static void Sizes()
    {
        var steps = Steps();
        static (int H, int W) Ext(IEnumerable<(int X, int Y, int Z)> v)
        {
            var a = v.ToList();
            return (a.Max(p => p.Z) - a.Min(p => p.Z), Math.Max(a.Max(p => p.X) - a.Min(p => p.X), a.Max(p => p.Y) - a.Min(p => p.Y)));
        }
        static bool Near(int got, int want) => Math.Abs(got - want) <= Math.Max(8, want / 20);
        byte[] s1vram = new byte[0x80000];
        for (int y = 0; y < 16; y++) for (int x = 0; x < 4; x++) BinaryPrimitives.WriteUInt16LittleEndian(s1vram.AsSpan((y * 512 + 256 + x) * 2), (ushort)(0x1234 + x + y));
        for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(s1vram.AsSpan((300 * 512 + 32 + i) * 2), (ushort)(0x0421 * i + 1));
        foreach (var (what, package, role) in new[] { ("a gem", GemPackage(), Spyro2Spyro1Role.Gem), ("a creature", Spyro1Package(), Spyro2Spyro1Role.Enemy), ("a prop", Spyro1Package(), Spyro2Spyro1Role.Prop) })
            foreach (var (host, radiusUnit) in new[] { ("Spyro 2", 16), ("Year of the Dragon", 8) })
            {
                var m = Spyro1Models.Read(package);
                var own = m.Animations.Select(a => Ext(a.Frames[0])).ToList();
                byte[] dest = new byte[0x80000];
                var spec = Spyro2Spyro1Convert.Spec(m, s1vram, new Spyro2TextureSpace(dest), dest, Spyro2PaletteStacks.Read(dest, []), new Spyro2Spyro1Kind(0x55, what, role),
                    null, steps, what, host, out _, out _, out _);
                var decoded = YearOfTheDragonModels.FromBlock(Spyro2ModelWriter.Write(spec, steps, radiusUnit), dest, steps).Animated(0);
                var got = Ext(decoded[0].Frames[0]);
                if (role == Spyro2Spyro1Role.Gem)
                {
                    // Gems: each colour at the host's own gem of that value (the owner: "resized to match"), the mean of
                    // height and width within 5%.
                    static double Mean((int H, int W) e) => Math.Sqrt((double)e.H * e.W);
                    var sizes = Spyro2Spyro1Convert.Spyro2GemSizes;
                    Check(decoded.Count == 5 && decoded.Select((a, c) => Math.Abs(Mean(Ext(a.Frames[0])) / Mean(sizes[c]) - 1) <= 0.05).All(x => x),
                        $"sizes: Spyro the Dragon's gems in {host} at the host's own gem size, value by value ({string.Join(", ", decoded.Select(a => $"{Ext(a.Frames[0]).H}x{Ext(a.Frames[0]).W}"))})");
                    Check(spec.Capsule is { } cap && cap.Radius >= 48 && cap.High >= cap.Low, $"sizes: the resized gem's capsule follows its new size ({spec.Capsule})");
                    continue;
                }
                Check(Near(got.H, own[0].H) && Near(got.W, own[0].W),
                    $"sizes: {what} of Spyro the Dragon in {host} is the size Spyro the Dragon draws it ({got.H}x{got.W}, own {own[0].H}x{own[0].W})");
            }
        // A still model of Spyro 2 (or Year of the Dragon) brought into Year of the Dragon: drawn at twice its stored size there
        // as in its own game.
        var part = new Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2StaticPart([(0, 0, 0), (60, 0, 0), (0, 40, -90)], [new Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2StaticFace([0, 1, 2], [(128, 128, 128), (128, 128, 128), (128, 128, 128)], null, 0)]);
        Check(YearOfTheDragonForeignWriter.StillFrame(part).SequenceEqual([(0, 0, 0), (120, 0, 0), (0, 80, -180)]), "sizes: Spyro 2's still models come into Year of the Dragon at twice their stored size, as both games draw them");
    }

    /// <summary>The bytes of a registered model of a level entry.</summary>
    private static byte[] ModelBytes(byte[] entry, int cls)
    {
        var regs = Spyro2Models.Registered(entry);
        int end = regs.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).First();
        var r = regs.First(x => x.Slot > 0 && x.Class == cls);
        int next = regs.Where(x => x.EntryOffset > r.EntryOffset).Select(x => x.EntryOffset).DefaultIfEmpty(end).Min();
        return entry.AsSpan(r.EntryOffset, next - r.EntryOffset).ToArray();
    }
}
