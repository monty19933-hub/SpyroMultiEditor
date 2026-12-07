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
        // A block must not cross a page: 4-bit pictures stay within 64 halfwords of their page's left edge.
        var narrow = new Spyro2TextureSpace(new byte[0x80000]);
        narrow.Mark(0, 0, 511, 511);
        narrow.Mark(0, 0, 0, 0);
        Check(narrow.Find(4, 4, 64, 1) is null, "texture room: nothing free, nothing found");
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
