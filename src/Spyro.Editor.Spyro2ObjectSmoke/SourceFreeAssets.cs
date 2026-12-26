using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

internal static partial class SourceFree
{
    private sealed class Writer
    {
        private readonly MemoryStream _s = new();
        public int Position => (int)_s.Length;
        public Writer W(params int[] words) { foreach (int w in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, w); _s.Write(b); } return this; }
        public Writer U(params uint[] words) { foreach (uint w in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, w); _s.Write(b); } return this; }
        public Writer B(params byte[] bytes) { _s.Write(bytes); return this; }
        public Writer Pad(int n) { _s.Write(new byte[n]); return this; }
        public byte[] Bytes => _s.ToArray();
    }

    private static byte[] Block(byte[] body) { var w = new Writer(); w.W(4 + body.Length).B(body); return w.Bytes; }
    private static void W32(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);
    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    /// <summary>An animated model: one animation whose face list holds one textured face (page byte, clut halfword,
    /// u from u0 to u0+15, v 0-7) and one plain face; sound slot 0 = <paramref name="sound"/>.</summary>
    internal static byte[] AnimatedModel(int page, int clut, int u0, int sound)
    {
        byte[] m = new byte[0x40 + 0x30 + 4 + 28 + 8];
        W32(m, 0, 1);
        for (int k = 4; k < 20; k++) m[k] = 0xFF;
        m[4] = (byte)sound;
        W32(m, 0x38, 0x70);          // data block
        W32(m, 0x3C, 0x40);          // animation header
        W32(m, 0x40 + 0x10, 0);      // faces at the data block's start
        int faces = 0x70;
        BinaryPrimitives.WriteUInt16LittleEndian(m.AsSpan(faces), 28);
        int f = faces + 4;
        m[f] = 0; m[f + 1] = 1; m[f + 2] = 2; m[f + 3] = 3; W32(m, f + 4, unchecked((int)0x80000000));
        byte[] tex = [(byte)u0, 0, (byte)clut, (byte)(clut >> 8), (byte)(u0 + 15), 0, (byte)page, 0, (byte)u0, 7, (byte)(u0 + 15), 7];
        tex.CopyTo(m, f + 8);
        f += 20;
        m[f] = 0; m[f + 1] = 0; m[f + 2] = 1; m[f + 3] = 2; W32(m, f + 4, 0);
        return m;
    }

    /// <summary>A static model: one part whose face list holds one plain face.</summary>
    internal static byte[] StaticModel()
    {
        byte[] m = new byte[0x48];
        W32(m, 0, -1);
        m[4] = 0xFF; m[5] = 0xFF; m[6] = 0xFF; m[7] = 0xFF;
        W32(m, 0x10, 0x30);          // face area
        W32(m, 0x14, 0x18);          // part 0
        BinaryPrimitives.WriteUInt16LittleEndian(m.AsSpan(0x18 + 8), 0);    // its faces at the area's start
        W32(m, 0x30, 8);             // one plain face
        return m;
    }

    private static void Faces()
    {
        byte[] anim = AnimatedModel(0x0C, 34 | 300 << 6, 16, 1);
        var fields = Spyro2ModelFaces.TextureFields(anim);
        Check(fields.Count == 1 && fields[0].Depth == 4 && fields[0].PageX == 256 && fields[0].PageY == 0, "faces: an animated model's one textured face, its page in the level's half");
        Check(fields[0].ClutX == 544 - 512 && fields[0].ClutY == 300 && fields[0].U.Min() == 16 && fields[0].U.Max() == 31 && fields[0].V.Max() == 7, "faces: its palette and texel box");
        Check(Spyro2ModelFaces.SoundSlots(anim) == (4, 16) && Spyro2ModelFaces.SoundSlots(StaticModel()) == (4, 4), "faces: sound slots (16 animated, 4 static)");
        Check(Spyro2ModelFaces.TextureFields(StaticModel()).Count == 0, "faces: a static model's plain faces have no texture");
        byte[] broken = (byte[])anim.Clone();
        BinaryPrimitives.WriteUInt16LittleEndian(broken.AsSpan(0x70), 30);
        bool refused = false;
        try { Spyro2ModelFaces.TextureFields(broken); } catch (InvalidDataException) { refused = true; }
        Check(refused, "faces: a face list that does not end where it says is refused");
    }

    private static void Space()
    {
        byte[] vram = new byte[0x80000];
        var space = new Spyro2TextureSpace(vram);
        Check(space.FreeHalfwords == 512 * 512, "texture room: an empty level half is all free");
        space.Mark(0, 0, 511, 255);
        var spot = space.Find(8, 8, 64, 1);
        Check(spot is { } s && s.Y >= 256 && s.Y + 8 <= 512, "texture room: a block goes where nothing is read");
        byte[] src = new byte[0x80000];
        for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(src.AsSpan((10 * 512 + 32 + i) * 2), (ushort)(0x7C00 + i));
        space.Copy(src, 32, 10, 64, 300, 16, 1);
        Check(space.Texel(64, 300) == 0x7C00 && space.Texel(79, 300) == 0x7C0F && !space.Free(64, 300, 1, 1), "texture room: a copied block is in place and taken");
        Check(space.FindPalette(src, 32, 10, 16) == (64, 300), "texture room: an equal palette is found to share");
        // Non-zero texels never count as free (they may be pictures the game's code reads).
        byte[] full = new byte[0x80000];
        Array.Fill(full, (byte)1);
        Check(new Spyro2TextureSpace(full).Find(1, 1, 64, 1) is null, "texture room: a full half has no room");
        // The pictures an object file's header names and only the game's own code draws; Summer Forest's places, measured: the
        // sparkles, the round shadow (its corners are blank: a brought texture there shows as torn dark patches), the sparks.
        byte[] objects = new byte[0x40];
        uint[] words = [0x41FC8000, 0x8039FF1F, 0x41FDA020, 0x8059BF3F, 0x41FEC020, 0x8039DF27];
        for (int k = 0; k < words.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(objects.AsSpan(0x14 + 4 * k), words[k]);
        var named = Spyro2TextureSpace.HeaderPictures(objects, 0x14);
        Check(named.SequenceEqual([(64, 384, 8, 128), (448, 263, 16, 1), (72, 416, 8, 32), (464, 263, 16, 1), (72, 448, 2, 32), (480, 263, 16, 1)]),
            "texture room: the sparkles, the round shadow and the sparks, each with its palette");
        var level = new Spyro2TextureSpace(new byte[0x80000]);
        Check(level.Free(78, 416, 2, 4), "texture room: the shadow's blank corner looks free on its own");
        level.MarkHeaderPictures(objects);
        Check(!level.Free(78, 416, 2, 4) && !level.Free(72, 448, 2, 32) && !level.Free(464, 263, 16, 1) && level.Free(74, 448, 2, 32) && level.Free(80, 384, 8, 128),
            "texture room: no brought texture goes into the shadow, the places beside it stay free");
        Check(Spyro2TextureSpace.HeaderPictures(objects.AsSpan(0, 0x28), 0x14).Count == 0, "texture room: an object file without a whole header names no picture");
        ScreenPictures();
        // A block must not cross a page: 4-bit pictures stay within 64 halfwords of their page's left edge.
        var narrow = new Spyro2TextureSpace(new byte[0x80000]);
        narrow.Mark(0, 0, 511, 511);
        narrow.Mark(0, 0, 0, 0);
        Check(narrow.Find(4, 4, 64, 1) is null, "texture room: nothing free, nothing found");
    }

    /// <summary>The pictures the game's own code draws on the screen: every level's file holds the counters at the same places
    /// (the gem's six turns: 48 halfwords from row 317, 20 rows), and their edge rows are blank. A new ground's 256-colour palettes,
    /// one row each, went there and showed as lines of dots above and below the gem (Fracture Hills, up to 1.0.4).</summary>
    private static void ScreenPictures()
    {
        const int Level = 18;
        void Paint(byte[] v, int x, int y, int w, int h) { for (int r = y; r < y + h; r++) v.AsSpan((r * 512 + x) * 2, w * 2).Fill(1); }
        // A level's half with only the rows named left blank: the gem without its first and last rows, and the map's lower half.
        byte[] Half(params int[] blank)
        {
            byte[] v = new byte[0x80000];
            for (int y = 0; y < 512; y++) if (!blank.Contains(y)) Paint(v, 0, y, 512, 1);
            return v;
        }
        var naive = new Spyro2TextureSpace(Half(317, 336));
        Check(naive.Find(256, 1, 512, 16) == (0, 336), "screen pictures: the gem's blank last row looks free on its own");
        var ground = new Spyro2TextureSpace(Half(317, 336));
        ground.MarkScreenPictures(Level, []);
        Check(ground.Find(256, 1, 512, 16) is { X: >= 48 } beside && beside.Y is 317 or 336 && !ground.Free(0, 317, 48, 1) && !ground.Free(47, 336, 1, 1) && ground.Free(64, 317, 448, 1),
            "screen pictures: a ground's palette stays out of the gem's rows, the room beside it is used");
        var rows = new Spyro2TextureSpace(Half([.. Enumerable.Range(470, 42)]));
        rows.MarkScreenPictures(Level, []);
        Check(rows.Find(16, 8, 64, 16) is { X: >= 64 } && !rows.Free(0, 470, 32, 42) && rows.Free(64, 470, 448, 42), "screen pictures: the level's map keeps its blank parts");
        // The picture beside a task's "1/6" (owner, 2026-12-22: Glimmer's gem lamp with garbled corners), right of the map; four levels count nothing.
        Check(!rows.Free(32, 472, 1, 1) && !rows.Free(63, 511, 1, 1), "screen pictures: the pictures of the level's own tasks keep their blank corners");
        var towers = new Spyro2TextureSpace(Half([.. Enumerable.Range(470, 42)]));
        towers.MarkScreenPictures(5, []);
        Check(towers.Free(32, 470, 32, 42) && !towers.Free(0, 470, 32, 42), "screen pictures: a level whose code counts no task keeps no room for another level's pictures");
        // The sparks and glows its terrain file lists: found by their layout wherever they lie, their blank corners kept.
        byte[] terrain = new byte[4000];
        for (int i = 0; i < terrain.Length; i++) terrain[i] = (byte)(i * 7 + 3);
        for (int k = 0; k < 7; k++)
        {
            int at = 1608 + 12 * k;
            BinaryPrimitives.WriteUInt32LittleEndian(terrain.AsSpan(at), (uint)(0x00080000 | 40 + k));
            BinaryPrimitives.WriteUInt32LittleEndian(terrain.AsSpan(at + 4), (uint)(100 << 22 | 48 << 16 | 96 << 8 | 128));       // corner 128, 96; palette 768, 100
            BinaryPrimitives.WriteUInt32LittleEndian(terrain.AsSpan(at + 8), (uint)(0x1D << 16 | 127 << 8 | 159));                // corner 159, 127; page 832, 256
        }
        Check(Spyro2TextureSpace.ParticlePictures(terrain) is [(352, 352, 8, 32), (256, 100, 16, 1)] && Spyro2TextureSpace.ParticlePictures(terrain.AsSpan(0, 1650)).Count == 0,
            "screen pictures: the sparks' list is read from the terrain file, and a few words alike are not one");
        byte[] glow = Half([.. Enumerable.Range(352, 32)]);
        Paint(glow, 0, 352, 352, 32); Paint(glow, 356, 360, 1, 8); Paint(glow, 360, 352, 152, 32);
        Spyro2TextureSpace sparks = new(glow), sparksLast = new(glow) { ScreenPicturesLast = true };
        sparks.MarkScreenPictures(Level, terrain);
        sparksLast.MarkScreenPictures(Level, terrain);
        Check(sparks.Find(4, 4, 64, 4) is null && sparksLast.Find(4, 4, 64, 4) == (352, 380), "screen pictures: a glow's blank corners are kept, and taken only before a level is refused");
        // Objects of other levels and games: the map's blank parts only when nothing else is free, the counters' after those.
        byte[] tight = Half([317, .. Enumerable.Range(500, 8)]);
        Paint(tight, 32, 500, 480, 8); Paint(tight, 48, 317, 464, 1);
        var never = new Spyro2TextureSpace(tight);
        never.MarkScreenPictures(Level, []);
        Check(never.Find(16, 8, 512, 16) is null && never.Find(16, 1, 512, 16) is null && never.FreeHalfwords == 0, "screen pictures: a ground never takes them");
        var last = new Spyro2TextureSpace(tight) { ScreenPicturesLast = true };
        last.MarkScreenPictures(Level, []);
        Check(last.Find(16, 8, 512, 16) == (0, 500) && last.Find(16, 1, 512, 16) == (0, 507), "screen pictures: an object takes the map's room before a level is refused");
        last.Mark(0, 432, 31, 511);
        // What another level left in the file (the words only a speedway shows) goes before the counters; never in a speedway itself.
        Check(last.Find(16, 1, 512, 16) == (32, 431) && never.Find(16, 1, 512, 16) is null, "screen pictures: another level's leftover words are given up before a counter's corners");
        var racing = new Spyro2TextureSpace(tight) { ScreenPicturesLast = true };
        racing.MarkScreenPictures(7, []); racing.Mark(0, 432, 31, 511);
        Check(racing.Find(16, 1, 512, 16) == (0, 317), "screen pictures: a speedway's own words are not given up");
        last.Mark(32, 384, 63, 431);
        Check(last.Find(16, 1, 512, 16) == (0, 317) && last.Copy().Find(16, 1, 512, 16) == (0, 317), "screen pictures: and the counters' only after that");
        // A picture the level's file does not hold keeps nothing.
        var none = new Spyro2TextureSpace(new byte[0x80000]);
        none.MarkScreenPictures(Level, []);
        Check(none.FreeHalfwords == 512 * 512, "screen pictures: a level's file without them keeps no room for them");
        byte[] words = new byte[0x80000];
        Paint(words, 32, 390, 32, 2);
        Spyro2TextureSpace speedway = new(words), plain = new(words);
        speedway.MarkScreenPictures(7, []);
        plain.MarkScreenPictures(Level, []);
        Check(!speedway.Free(40, 400, 8, 8) && plain.Free(40, 400, 8, 8), "screen pictures: the words only a speedway shows are kept in the speedways");
        // A picture nothing the editor knows of reads (the game's own code or Spyro draws it): its blank corners stay; a palette's row keeps nothing.
        byte[] round = Half([.. Enumerable.Range(64, 32)]);
        Paint(round, 0, 64, 512, 32);
        for (int y = 64; y < 96; y++) round.AsSpan((y * 512 + 200) * 2, 8 * 2).Clear();
        Paint(round, 202, 64, 4, 32); Paint(round, 200, 70, 8, 20);
        for (int y = 64; y < 68; y++) round.AsSpan(y * 512 * 2, 64 * 2).Clear();
        Spyro2TextureSpace known = new(round), unknown = new(round), later = new(round) { ScreenPicturesLast = true };
        unknown.KeepUnknown(); later.KeepUnknown();
        Check(known.Find(2, 6, 512, 2) == (200, 90) && unknown.Find(2, 6, 512, 2) is null && later.Find(2, 6, 512, 2) == (200, 90), "screen pictures: an unknown picture's blank corners are kept, and taken only before a level is refused");
        Check(unknown.Find(16, 1, 512, 16) is null, "screen pictures: the blank rows of an unknown picture too");
        byte[] row = Half([.. Enumerable.Range(64, 16)]);
        Paint(row, 0, 64, 256, 1);
        var plainRow = new Spyro2TextureSpace(row);
        plainRow.KeepUnknown();
        Check(plainRow.Find(8, 8, 512, 8) is { Y: 72 }, "screen pictures: a palette's row keeps no room beside it");
        byte[] idle = new byte[0x80000];
        Paint(idle, 32, 390, 32, 20);
        Spyro2TextureSpace here = new(idle), elsewhere = new(idle);
        here.MarkScreenPictures(7, []); here.KeepUnknown();
        elsewhere.MarkScreenPictures(Level, []); elsewhere.KeepUnknown();
        Check(!here.Free(40, 412, 8, 8) && elsewhere.Free(40, 412, 8, 8), "screen pictures: another level's words left in a file keep nothing");
        Check(Spyro2TextureSpace.ScreenPalettes.Append(Spyro2TextureSpace.TaskPictures).All(p => p.X >= 0 && p.X + p.W <= 64 && p.Y >= 256 && p.Y + p.H <= 512), "screen pictures: the task pictures and the palettes lie in their page");
        Check(Spyro2TextureSpace.CounterPictures.All(p => p.X >= 0 && p.X + p.W <= 64 && p.Y >= 256 && p.Y + p.H <= 432), "screen pictures: the counters lie in their own page");
    }

    /// <summary>A sub-file 1 that ends with a sound table of <paramref name="count"/> descriptors (sample i at 0x100 x i).</summary>
    internal static byte[] SoundTable(int count)
    {
        var w = new Writer().W(0x108 + 20 * count);
        w.B([.. Enumerable.Repeat((byte)0xFF, 256)]).W(count);
        for (int i = 0; i < count; i++) w.W(0x100 * i, 0x1000, 0x14, 0x00040004, 0x8000);
        return w.Bytes;
    }

    internal static byte[] Bank(int count)
    {
        byte[] bank = new byte[0x100 * count + 0x100];
        for (int i = 0; i < count; i++)
        {
            for (int k = 0; k < 32; k++) bank[0x100 * i + k] = (byte)(i * 16 + k + 1);
            bank[0x100 * i + 1] = 0; bank[0x100 * i + 16 + 1] = 1;           // two blocks, the second flagged last
        }
        return bank;
    }

    private static void Sounds()
    {
        byte[] sub1 = [.. new byte[64], .. SoundTable(3)];
        byte[] sub0 = [.. new byte[0x86000], .. Bank(3)];
        sub0[0x80101] = 1; // The separate SPU upload comes before the level bank.
        var table = Spyro2SoundTable.Read(sub1, sub0, "synthetic");
        Check(table.Count == 3 && table.TableAt == 64, "sounds: the table at the end of sub-file 1");
        Check(table.Sample(1).Length == 32 && table.Sample(1)[0] == 17, "sounds: a sample runs to its block flagged last");
        Check(I32(table.Descriptor(2), 0) == 0x200 && table.BankUsed == 0x220, "sounds: descriptors and the bank's used bytes");
        bool refused = false;
        try { Spyro2SoundTable.Read(new byte[300], sub0, "synthetic"); } catch (InvalidDataException) { refused = true; }
        Check(refused, "sounds: a level without its table is refused");
    }

    private static void EditsFile()
    {
        var edits = new Spyro2Edits();
        var glimmer = edits.For(Spyro2Levels.All[1]);
        Check(glimmer.IsEmpty, "edits: a new level's edits are empty");
        glimmer.Imported = new Spyro2ImportEdits();
        Check(glimmer.IsEmpty, "edits: an empty list of brought objects is still empty");
        var vase = glimmer.Imported.Add(Spyro2Levels.All[3], 45, new Vector3f(4387.5f, 1937.5f, 592), 0, 2);
        var yak = glimmer.Imported.Add(Spyro2Levels.All[3], 3, new Vector3f(4531.25f, 2062.5f, 592), 128);
        Check(!glimmer.IsEmpty && vase.Id == 1 && yak.Id == 2 && vase.SourceLevel == 3 && vase.GemValue == 2, "edits: brought objects get ids, source and value");
        glimmer.Imported.Move(2, new Vector3f(10, 20, 30)); glimmer.Imported.Turn(2, 64);
        Check(glimmer.Imported.Find(2).Position == new Vector3f(10, 20, 30) && glimmer.Imported.Find(2).Heading == 64, "edits: move and turn a brought object");
        bool refused = false;
        try { glimmer.Imported.SetGemValue(1, 3); } catch (ArgumentOutOfRangeException) { refused = true; }
        Check(refused, "edits: gem values are 1, 2, 5, 10 or 25");
        string json = edits.ToJson();
        var back = Spyro2Edits.FromJson(json);
        var b = back.Find(1)!;
        Check(b.Imported!.Objects.Count == 2 && b.Imported.Objects[0].SourceIndex == 45 && b.Imported.Objects[1].Heading == 64 && json.Contains("\"imported\""), "edits: brought objects round-trip through the edits file");
        Check(glimmer.Imported.Remove(1) && glimmer.Imported.Remove(2) && glimmer.IsEmpty, "edits: removing every brought object empties the level");
        string path = Path.Combine(Path.GetTempPath(), "spyro2-objects-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            edits.Write(path);
            Check(Spyro2Edits.Read(path).Levels.Count == 0, "edits: a level with nothing left is dropped when written");
        }
        finally { File.Delete(path); }
        // An edits file of the earlier editor (no "imported") still reads.
        var old = Spyro2Edits.FromJson("{\"version\":1,\"levels\":[{\"level\":1,\"objects\":[{\"index\":5,\"removed\":true}]}]}");
        Check(old.Find(1) is { Imported: null } l && !l.IsEmpty, "edits: an earlier edits file reads with nothing brought");
        var nulls = Spyro2Edits.FromJson("{\"version\":1,\"levels\":[{\"level\":1,\"imported\":{\"objects\":null}}]}");
        Check(nulls.Levels[0].Imported is { IsEmpty: true } && nulls.Levels[0].IsEmpty, "edits: a list of brought objects written as null reads as empty");
    }
}
