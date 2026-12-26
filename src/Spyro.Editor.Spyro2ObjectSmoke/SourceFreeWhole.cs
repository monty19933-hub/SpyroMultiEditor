using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

internal static partial class SourceFree
{
    /// <summary>A synthetic level entry: sub-file 0 (texture memory, sample bank), 1 (one terrain texture, one
    /// sector, ground kinds, collision, sky, then a sound table), 2 (class 0's pieces, then <paramref name="models"/>),
    /// 3 (header, eight empty blocks, the object block with room for two dynamic slots, block 9 with the records'
    /// own data, block 10, the fix-up list).</summary>
    internal static byte[] Entry(byte[] vram, byte[] bank, int sounds, IReadOnlyList<(int Class, byte[] Model)> models,
        IReadOnlyList<(int Class, byte[] Own, int[] InnerPointers)> objects)
    {
        var textures = new Writer().W(1);
        for (int k = 0; k < 6; k++) textures.B(0, 0, 0, 0, 31, 31, 0x08, 0);
        var sector = new Writer().Pad(4).W(0).B(100, 0).B(200, 0).Pad(2).B(50, 0).B(0, 0, 0, 0).B(3, 1, 1, 0).Pad(4);
        foreach (var (x, y, z) in new[] { (0, 0, 0), (64, 0, 0), (0, 64, 0) }) sector.U((uint)(x << 21 | y << 10 | z / 2));
        sector.B(128, 128, 128, 0).B(100, 100, 100, 0);
        sector.B(0, 0, 1, 2).B(0, 0, 0, 0).W(0).B(0, 0, 0, 0);
        var sectors = new Writer().W(4).W(1).W(12).B(sector.Bytes);
        var kinds = new Writer().W(1).W(8).W(0, 0, 0);
        var coll = new Writer().W(1, 1, 0, 0x24, 0x28, 0x2C, 0x38);
        coll.Pad(0x24 - 0x1C + 4).Pad(4);
        coll.W(200, 100, 50).B(0x00).Pad(3);
        var sky = new Writer().U(0x00302010).W(1).W(12);
        sky.Pad(12).B(1, 1).Pad(2).B(0, 0, 0, 0).U(0).U(0);
        var terrain = new Writer().B(Block(textures.Bytes)).B(Block(sectors.Bytes)).W(4).W(4).B(Block(kinds.Bytes)).W(4)
            .W(0x100, 0x100, 0x500).B(Block(coll.Bytes)).B(Block(sky.Bytes)).Pad(4).B(SoundTable(sounds));

        // Sub-file 3.
        var logic = new Writer().W(1600, 3200, 480).B(0, 0, 64, 0).Pad(0x2C - 16);
        for (int b = 0; b < 8; b++) logic.W(8, 0);
        int block8 = logic.Position, length8 = 8 + objects.Count * 0x58 + 2 * 112, block9 = block8 + length8;
        int[] own = new int[objects.Count];
        int at9 = block9 + 4;
        for (int i = 0; i < objects.Count; i++) { own[i] = at9; at9 += (objects[i].Own.Length + 3) & ~3; }
        logic.W(length8, objects.Count);
        for (int i = 0; i < objects.Count; i++)
        {
            byte[] r = new byte[0x58];
            W32(r, 0, own[i]);
            W32(r, 0x0C, 1600 + 160 * i); W32(r, 0x10, 3200); W32(r, 0x14, 480);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)objects[i].Class);
            r[0x3B] = 127; r[0x50] = 255; r[0x43] = 0;   // in activation group 0 of its level
            logic.B(r);
        }
        logic.Pad(2 * 112);
        logic.W(at9 - block9);
        List<int> fixups = [.. Enumerable.Range(0, objects.Count).Select(i => block8 + 8 + i * 0x58)];
        for (int i = 0; i < objects.Count; i++)
        {
            byte[] o = (byte[])objects[i].Own.Clone();
            foreach (int p in objects[i].InnerPointers) { W32(o, p, own[i] + I32(o, p)); fixups.Add(own[i] + p); }
            logic.B(o).Pad(((o.Length + 3) & ~3) - o.Length);
        }
        logic.W(12, 1, 4);
        logic.W(fixups.Count); foreach (int f in fixups) logic.W(f);
        logic.W(0);
        byte[] sub3 = logic.Bytes;
        sub3 = [.. sub3, .. new byte[(0x800 - sub3.Length % 0x800) % 0x800]];

        var modelFile = new Writer().W(0x11223344);
        List<int> modelAt = [];
        foreach (var (_, m) in models) { modelAt.Add(modelFile.Position); modelFile.B(m); }
        int end = modelFile.Position;
        modelFile.W(-1);
        byte[] upperSpu = new byte[0x6000];
        upperSpu[0] = 0x61;
        upperSpu[^1] = 0xA4;
        byte[][] subs = [[.. vram, .. upperSpu, .. bank], terrain.Bytes, modelFile.Bytes, sub3];
        int Align(int n) => (n + 0x7FF) & ~0x7FF;
        byte[] entry = new byte[0x800 + subs.Take(3).Sum(s => Align(s.Length)) + sub3.Length];
        int pos = 0x800;
        int[] offsets = new int[4];
        for (int k = 0; k < 4; k++) { offsets[k] = pos; W32(entry, 8 * k, pos); W32(entry, 8 * k + 4, k == 3 ? sub3.Length : Align(subs[k].Length)); subs[k].CopyTo(entry, pos); pos += Align(subs[k].Length); }
        List<(int Class, int Offset)> regs = [(0, offsets[2]), .. models.Select((m, i) => (m.Class, offsets[2] + modelAt[i])), (0, offsets[2] + end)];
        for (int i = 0; i < regs.Count; i++)
        {
            W32(entry, 0x40 + 4 * i, regs[i].Offset);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(0x140 + 2 * i), (ushort)regs[i].Class);
        }
        return entry;
    }

    /// <summary>What the game's loader does with sub-file 3 at <paramref name="address"/>: the fix-ups applied.</summary>
    private static byte[] Load(byte[] logic, uint address)
    {
        byte[] m = (byte[])logic.Clone();
        int at = 0x2C;
        for (int k = 0; k < 11; k++) at += I32(m, at);
        int n = I32(m, at);
        for (int i = 0; i < n; i++)
        {
            int f = I32(m, at + 4 + 4 * i);
            Check(f >= 0x2C && f + 4 <= at, "load: fix-ups name words inside the blocks");
            W32(m, f, (int)(address + (uint)I32(m, f)));
        }
        return m;
    }

    private static void Whole()
    {
        var colossus = Spyro2Levels.All[3];
        var glimmer = Spyro2Levels.All[1];
        // Colossus: a picture (4-bit, page 12 of the level's half, texels at x 256-259 rows 0-7) and its palette
        // (x 32, row 300), a model for class 300 using them and sound 1, a static model for 301; two objects of class 300
        // (own data 16 bytes with a pointer to its own +8).
        byte[] avram = new byte[0x80000];
        for (int y = 0; y < 8; y++) for (int x = 0; x < 4; x++) BinaryPrimitives.WriteUInt16LittleEndian(avram.AsSpan((y * 512 + 256 + 4 + x) * 2), (ushort)(0x1111 * (x + 1) + y));
        for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(avram.AsSpan((300 * 512 + 32 + i) * 2), (ushort)(0x8000 | i * 0x421));
        int aclut = (512 + 32) / 16 | 300 << 6;
        // Own data: a pointer to its own +8, a value, then its home (where object 1 stands: 1760, 3200, 480) and a path point near it.
        byte[] own = new byte[40]; W32(own, 0, 8); W32(own, 8, 0x5EED);
        W32(own, 16, 1760); W32(own, 20, 3200); W32(own, 24, 480); W32(own, 28, 2000); W32(own, 32, 3300); W32(own, 36, 500);
        var aEntry = Entry(avram, Bank(3), 3, [(300, AnimatedModel(0x0C, aclut, 16, 1)), (301, StaticModel())], [(300, own, [0]), (300, own, [0])]);
        var (aOverlay, _) = Overlay(source: true);
        // Glimmer: class 100's model, its texture memory empty above row 256 and full below; one object of class 100.
        byte[] bvram = new byte[0x80000];
        for (int i = 0; i < 256 * 512; i++) bvram[2 * i] = 1;
        var bEntry = Entry(bvram, Bank(2), 2, [(100, StaticModel())], [(100, new byte[24], [])]);
        var (bOverlay, _) = Overlay(source: false);
        var imports = new Spyro2ImportEdits();
        imports.Add(colossus, 1, new Vector3f(300, 400, 50), 32);
        Spyro2SourceLevel Source(Spyro2Level l) => l.Index == 3 ? Spyro2SourceLevel.From(l, aEntry, aOverlay) : throw new InvalidDataException("no such level");
        var (entry, overlay, report) = Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, imports, Source, [], 1 << 20);

        // The same with a map in Glimmer's texture memory (one painted row; its place is 32 halfwords from row 432): the brought
        // picture and palette go beside it.
        byte[] mapped = (byte[])bvram.Clone();
        mapped.AsSpan(470 * 1024, 64).Fill(1);
        static int InMap(byte[] was, byte[] entry)
        {
            int at = Spyro2LevelData.Subfile(entry, "Glimmer")[0].Offset;
            return Enumerable.Range(0, 80 * 32).Count(i => { int o = ((432 + i / 32) * 512 + i % 32) * 2; return was[o] != entry[at + o] || was[o + 1] != entry[at + o + 1]; });
        }
        var beside = Spyro2ObjectImport.Apply(glimmer, Entry(mapped, Bank(2), 2, [(100, StaticModel())], [(100, new byte[24], [])]), bOverlay, imports, Source, [], 1 << 20);
        Check(InMap(bvram, entry) > 0 && InMap(mapped, beside.Entry) == 0 && beside.Report.TextureHalfwords == report.TextureHalfwords, "whole: brought pictures stay out of the level's map");
        Check(report.Objects == 1 && report.CodeFrom.SequenceEqual(["Colossus"]) && report.CodeClasses.SequenceEqual([300, 301]) && report.SpawnClasses.SequenceEqual([301]), "whole: Colossus's code for 300 and what it makes (301, with its set-up)");
        Check(report.Models.SequenceEqual([300, 301]) && report.Sounds == 1 && report.Palettes == 1 && report.TextureHalfwords == 32, "whole: two models, one sound, one palette, one 4 x 8 picture");
        var data = Spyro2LevelData.Parse(glimmer, entry);
        Check(data.Objects.Count == 2 && data.Objects[1].Class == 300 && data.Objects[1].Position == new Vector3f(300, 400, 50) && data.Objects[1].Heading == 32, "whole: the brought object follows Glimmer's own, at its place and heading");
        var regs = Spyro2Models.Registered(entry);
        Check(regs.Select(r => r.Class).SequenceEqual([0, 100, 300, 301, 0]), "whole: the models are registered before the list's end");
        var b = Spyro2SourceLevel.From(glimmer, entry, bOverlay);
        Check(b.Model(100) is { } m100 && m100.Bytes.SequenceEqual(StaticModel()), "whole: Glimmer's own model is where its registration says");
        var model = b.Model(300)!.Value.Bytes;
        var field = Spyro2ModelFaces.TextureFields(model)[0];
        Check(field.PageY >= 256 && field.ClutY >= 256, "whole: the picture and palette went to free room (Glimmer's rows 0-255 are full)");
        var subs = Spyro2LevelData.Subfile(entry, "Glimmer");
        byte[] vram = entry.AsSpan(subs[0].Offset, 0x80000).ToArray();
        ushort Texel(byte[] v, Spyro2TextureField f, int u, int vv)
        {
            ushort Half(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(v.AsSpan((y * 512 + x) * 2));
            int index = Half(f.PageX + u / 4, f.PageY + vv) >> (u % 4 * 4) & 15;
            return Half(f.ClutX + index, f.ClutY);
        }
        var afield = Spyro2ModelFaces.TextureFields(AnimatedModel(0x0C, aclut, 16, 1))[0];
        bool same = true;
        for (int vv = 0; vv < 8; vv++) for (int u = 0; u < 16; u++)
                same &= Texel(vram, field, field.U[0] + u, field.V[0] + vv) == Texel(avram, afield, afield.U[0] + u, afield.V[0] + vv);
        Check(same, "whole: every texel the brought face shows is the colour it showed in Colossus");
        Check(entry.AsSpan(subs[0].Offset + 0x80000, 0x6000).SequenceEqual(
            bEntry.AsSpan(Spyro2LevelData.Subfile(bEntry, "Glimmer")[0].Offset + 0x80000, 0x6000)),
            "whole: the separate SPU upload before the level bank is preserved");
        var table = b.Sounds;
        Check(table.Count == 3 && model[4] == 2 && table.Sample(2).SequenceEqual(Spyro2SourceLevel.From(colossus, aEntry, aOverlay).Sounds.Sample(1)), "whole: the model's sound is a new descriptor with Colossus's sample");
        Check(I32(table.Descriptor(2), 0) == 0x800 && I32(table.Descriptor(2), 4) == 0x1000, "whole: the sample follows Glimmer's whole bank; the descriptor keeps its settings");
        // Sub-file 3 as the game loads it.
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        uint at = 0x80150000;
        byte[] loaded = Load(logic, at);
        var file = Spyro2LogicFile.Parse(logic, "Glimmer");
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        uint ownPtr = (uint)I32(loaded, objectsAt + 8 + 0x58);
        int ownOff = (int)(ownPtr - at);
        Check(ownOff > objectsAt && I32(loaded, ownOff + 8) == 0x5EED && (uint)I32(loaded, ownOff) == ownPtr + 8, "whole: the brought object's settings came along, their pointer into themselves re-aimed");
        Check(I32(loaded, ownOff + 16) == 300 * 16 && I32(loaded, ownOff + 20) == 400 * 16 && I32(loaded, ownOff + 24) == 50 * 16, "whole: the home kept in its settings moved with it");
        Check(I32(loaded, ownOff + 28) == 2000 + 4800 - 1760 && I32(loaded, ownOff + 32) == 3300 + 6400 - 3200 && I32(loaded, ownOff + 36) == 500 + 800 - 480, "whole: a path point kept in its settings moved by the same distance");
        Check(file.DynamicSlots == 2, "whole: Glimmer keeps its dynamic slots");
        Check(logic[objectsAt + 8 + 0x58 + 0x43] == 0xFF && logic[objectsAt + 8 + 0x43] == 0, "whole: the brought record joins none of Glimmer's activation groups (its own level's group means nothing here)");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(Spyro2Overlay.Parse(glimmer, bOverlay).UpdateReturn - Base))) >> 26 == 2, "whole: Glimmer's update returns into the brought code");
        Check(report.MemoryGrowth > 0 && report.OverlayGrowth == overlay.Length - bOverlay.Length, "whole: memory counted");

        bool Refused(Func<object> f, string words)
        {
            try { f(); return false; }
            catch (InvalidDataException e) { return e.Message.Contains(words); }
        }
        Check(Refused(() => Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, imports, Source, [], 2000), "no memory left"), "whole: refused without memory");
        const int sectorBytes = 0x800;
        byte[] nearLimit = Bank(2);
        Array.Resize(ref nearLimit, Spyro2SoundTable.MaxBankBytes - sectorBytes);
        var soundEntry = Entry(bvram, nearLimit, 2, [(100, StaticModel())], [(100, new byte[24], [])]);
        Spyro2SourceLevel WithLongSound(int sampleBytes)
        {
            byte[] bank = Bank(2);
            Array.Resize(ref bank, 0x100 + sampleBytes);
            bank[0x111] = 0;
            bank[^15] = 1;
            var longSound = Entry(avram, bank, 2, [(300, AnimatedModel(0x0C, aclut, 16, 1)), (301, StaticModel())], [(300, own, [0]), (300, own, [0])]);
            return Spyro2SourceLevel.From(colossus, longSound, aOverlay);
        }
        var exactSource = WithLongSound(sectorBytes);
        var filled = Spyro2ObjectImport.Apply(glimmer, soundEntry, bOverlay, imports, _ => exactSource, [], 1 << 20);
        int uploadEnd = Spyro2SoundTable.SoundMemoryBase
            + Spyro2LevelData.Subfile(filled.Entry, glimmer.Name)[0].Size - Spyro2SoundTable.BankOffset;
        Check(uploadEnd == 0x79810, "whole: a sample can fill the last sector below the shared SPU bank");
        var oneFrameMore = WithLongSound(sectorBytes + 16);
        Check(Refused(() => Spyro2ObjectImport.Apply(glimmer, soundEntry, bOverlay, imports, _ => oneFrameMore, [], 1 << 20),
            "no sound memory left"), "whole: another ADPCM frame would need a sector crossing into the shared SPU bank");
        var twoSources = new Spyro2ImportEdits();
        twoSources.Add(colossus, 1, new Vector3f(300, 400, 50), 0);
        twoSources.Add(Spyro2Levels.All[10], 1, new Vector3f(300, 500, 50), 0);
        Spyro2SourceLevel Both(Spyro2Level l) => Spyro2SourceLevel.From(l, aEntry, aOverlay);
        Check(Refused(() => Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, twoSources, Both, [], 1 << 20), "only one"), "whole: one kind of object from two levels is refused");
        byte[] fullVram = new byte[0x80000];
        Array.Fill(fullVram, (byte)1);
        var fullEntry = Entry(fullVram, Bank(2), 2, [(100, StaticModel())], [(100, new byte[24], [])]);
        // (A speedway: it draws all the pictures its file holds; any other level's leftover speedway words would be given up.)
        Check(Refused(() => Spyro2ObjectImport.Apply(Spyro2Levels.All[7], fullEntry, bOverlay, imports, Source, [], 1 << 20), "texture memory has no room"), "whole: refused without texture room");
        var lastSlots = Entry(bvram, Bank(2), 2, [.. Enumerable.Range(400, 59).Select(c => (c, StaticModel()))], [(100, new byte[24], [])]);
        var (filledSlots, _, _) = Spyro2ObjectImport.Apply(glimmer, lastSlots, bOverlay, imports, Source, [], 1 << 20);
        Check(Spyro2Models.Registered(filledSlots).Count == 63 && I32(filledSlots, Spyro2Models.RegistrationOffsets + 63 * 4) == 0,
            "whole: filling the last two object model slots leaves a zero offset for the native loader");
        var many = Entry(bvram, Bank(2), 2, [.. Enumerable.Range(400, 60).Select(c => (c, StaticModel()))], [(100, new byte[24], [])]);
        Check(Refused(() => Spyro2ObjectImport.Apply(glimmer, many, bOverlay, imports, Source, [], 1 << 20), "no room for more kinds of objects"), "whole: an import cannot use the zero offset slot");
        var self = new Spyro2ImportEdits();
        self.Add(glimmer, 0, new Vector3f(1, 1, 1), 0);
        Check(Refused(() => Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, self, l => Spyro2SourceLevel.From(l, bEntry, bOverlay), [], 1 << 20), "Add a Copy"), "whole: an object of the level itself is sent to Add a Copy");
        var far = new Spyro2ImportEdits();
        far.Add(colossus, 1, new Vector3f(20000, 1, 1), 0);
        Check(Refused(() => Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, far, Source, [], 1 << 20), "outside the level"), "whole: a place outside the level is refused");
        // Glimmer registering its own (different) model for 300 without code for it: Colossus's model replaces it, in its slot.
        var withOwn = Entry(bvram, Bank(2), 2, [(100, StaticModel()), (300, StaticModel())], [(100, new byte[24], [])]);
        var (replacedEntry, _, replacedReport) = Spyro2ObjectImport.Apply(glimmer, withOwn, bOverlay, imports, Source, [], 1 << 20);
        var rregs = Spyro2Models.Registered(replacedEntry);
        var rb = Spyro2SourceLevel.From(glimmer, replacedEntry, bOverlay);
        Check(rregs.Select(r => r.Class).SequenceEqual([0, 100, 300, 301, 0]) && rb.Model(300)!.Value.Bytes.Length == AnimatedModel(0x0C, aclut, 16, 1).Length && replacedReport.Models.Contains(300),
            "whole: a model of the destination's own for a class whose code comes from the source is replaced by the source's, in the same slot");
        Flickers();
        var none = Spyro2ObjectImport.Apply(glimmer, bEntry, bOverlay, new Spyro2ImportEdits(), Source, [], 1 << 20);
        Check(none.Entry.SequenceEqual(bEntry) && none.Overlay.SequenceEqual(bOverlay), "whole: nothing brought, nothing changed");

        // A model whose picture changes as it plays (a power-up gate's flickering flame): a list of changes at +0x34, here the same
        // face's corners and then another picture (rows 16-23) with another palette (row 312).
        void Flickers()
        {
            byte[] lit = (byte[])avram.Clone();
            for (int y = 0; y < 8; y++) for (int x = 0; x < 4; x++) BinaryPrimitives.WriteUInt16LittleEndian(lit.AsSpan(((16 + y) * 512 + 256 + 4 + x) * 2), (ushort)(0x1234 * (x + 1) + y));
            for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(lit.AsSpan((312 * 512 + 32 + i) * 2), (ushort)(0x8000 | i * 0x401));
            int clut2 = (512 + 32) / 16 | 312 << 6;
            byte[] plain = AnimatedModel(0x0C, aclut, 16, 1);
            byte[] flame = [.. plain, .. new Writer().W(4).W(0x01000008, 0x03020100).W(unchecked((int)0x8300000C)).B(16, 16, (byte)clut2, (byte)(clut2 >> 8), 31, 16, 0x0C, 0, 16, 23, 31, 23).Bytes];
            W32(flame, 0x34, plain.Length);
            byte[] other = [.. plain, .. new Writer().W(0x62, 0x00800303, 0x0BB80000, 0x0BB80000, 0x80, 0).Bytes];
            W32(other, 0x34, plain.Length);
            Check(Spyro2ModelFaces.SwapFields(flame).SequenceEqual([(plain.Length + 16, 0x7C)]) && Spyro2ModelFaces.FaceFields(flame).Count == 1 && Spyro2ModelFaces.TextureFields(flame).Count == 2,
                "flicker: the changing picture and the face it goes into are found");
            Check(Spyro2ModelFaces.SwapFields(plain).Count == 0 && Spyro2ModelFaces.SwapFields(other).Count == 0 && Spyro2ModelFaces.TextureFields(other).Count == 1, "flicker: what other models keep there is not taken for pictures");
            Spyro2SourceLevel Lit(byte[] model) => Spyro2SourceLevel.From(colossus, Entry(lit, Bank(3), 3, [(300, model), (301, StaticModel())], [(300, own, [0]), (300, own, [0])]), aOverlay);
            (byte[] Model, byte[] Vram, Spyro2ImportReport Report) Bring(byte[] model, byte[] memory, int level = 1)
            {
                var made = Spyro2ObjectImport.Apply(Spyro2Levels.All[level], Entry(memory, Bank(2), 2, [(100, StaticModel())], [(100, new byte[24], [])]), bOverlay, imports, _ => Lit(model), [], 1 << 20);
                return (Spyro2SourceLevel.From(glimmer, made.Entry, bOverlay).Model(300)!.Value.Bytes, made.Entry.AsSpan(Spyro2LevelData.Subfile(made.Entry, "Glimmer")[0].Offset, 0x80000).ToArray(), made.Report);
            }
            var brought = Bring(flame, bvram);
            Spyro2TextureField from = Spyro2ModelFaces.Field(flame, plain.Length + 16), to = Spyro2ModelFaces.Field(brought.Model, plain.Length + 16);
            bool shown = to.PageY >= 256 && to.ClutY >= 256;
            for (int vv = 0; vv < 8 && shown; vv++) for (int u = 0; u < 16; u++) shown &= Texel(brought.Vram, to, to.U[0] + u, to.V[0] + vv) == Texel(lit, from, from.U[0] + u, from.V[0] + vv);
            Check(shown && brought.Report.Palettes == 2 && brought.Report.TextureHalfwords == 64, "flicker: the changing picture comes along with its palette");
            // Room for the face's own picture and palette only (a speedway draws everything its file holds).
            byte[] tight = new byte[0x80000];
            Array.Fill(tight, (byte)1);
            for (int y = 0; y < 8; y++) { tight.AsSpan(((340 + y) * 512 + 200) * 2, 8).Clear(); tight.AsSpan(((300 + y) * 512 + 64) * 2, 32).Clear(); }
            var kept = Bring(flame, tight, 7);
            Check(kept.Model.AsSpan(plain.Length + 16, 12).SequenceEqual(kept.Model.AsSpan(0x7C, 12)) && kept.Report.Palettes == 1 && kept.Report.TextureHalfwords == 32, "flicker: without room for it the object keeps the picture it has");
            var untouched = Bring(other, bvram);
            Check(untouched.Model.AsSpan(plain.Length, 24).SequenceEqual(other.AsSpan(plain.Length)), "flicker: what other models keep there comes along as it was");
        }
    }
}
