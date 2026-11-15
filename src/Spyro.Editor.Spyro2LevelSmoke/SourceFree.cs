using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks that need no disc: the level list, a synthetic level entry laid out as the game's (textures, one
/// sector with one near face, ground kinds, collision, sky, start, two objects, model registrations), the class catalog
/// and the scene built from the synthetic level.</summary>
internal static class SourceFree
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
            Levels();
            Synthetic();
            Catalog();
            Console.WriteLine($"SPYRO2_LEVEL_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message);
            return 1;
        }
    }

    private static void Levels()
    {
        var all = Spyro2Levels.All;
        Check(all.Count == 29, "29 levels");
        Check(all.Select((l, i) => l.Index == i && l.OverlayEntry == 14 + 2 * i && l.DataEntry == 15 + 2 * i).All(x => x), "entries 14 + 2i and 15 + 2i");
        Check(string.Join(",", Spyro2Levels.Homeworlds.Select(h => h.Name)) == "Summer Forest,Autumn Plains,Winter Tundra", "three homeworlds");
        Check(Spyro2Levels.InHomeworld("Summer Forest").Count == 9 && Spyro2Levels.InHomeworld("Autumn Plains").Count == 12 && Spyro2Levels.InHomeworld("Winter Tundra").Count == 8, "levels per homeworld");
        Check(all.Count(l => l.Kind == Spyro2LevelKind.Speedway) == 4 && all.Count(l => l.Kind == Spyro2LevelKind.Boss) == 3, "four speedways, three bosses");
        Check(Spyro2Levels.Find("crush's dungeon").Index == 8 && Spyro2Levels.Find("RIPTOSARENA").Index == 28 && Spyro2Levels.Find("13").Name == "Zephyr", "find by name and index");
        Check(Spyro2Levels.Find("Dragon Shores").Kind == Spyro2LevelKind.Bonus && Spyro2Levels.Find("Dragon Shores").Homeworld == "Winter Tundra", "Dragon Shores");
        Check(all.All(l => l.DataSha256.Length == 64 && l.OverlaySha256.Length == 64) && all.Select(l => l.DataSha256).Distinct().Count() == 29, "pinned entries");
        // The name table reader on a synthetic executable: 29 pointers to names after it.
        byte[] exe = new byte[Spyro2Levels.NameTableOffset + 4 * 29 + 29 * 20];
        int text = Spyro2Levels.NameTableOffset + 4 * 29;
        for (int i = 0; i < 29; i++)
        {
            byte[] name = System.Text.Encoding.Latin1.GetBytes(all[i].Name);
            int at = text + 20 * i;
            name.CopyTo(exe, at);
            BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Spyro2Levels.NameTableOffset + 4 * i), (uint)(0x80010000 + at - 0x800));
        }
        Check(Spyro2Levels.ReadNames(exe).SequenceEqual(all.Select(l => l.Name)), "name table reader");
        string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.Latin1.GetBytes(string.Join('\n', all.Select(l => l.Name)))));
        Check(hash == Spyro2Levels.NamesSha256, "names hash");
    }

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

    /// <summary>A length-prefixed block around a body.</summary>
    private static byte[] Block(byte[] body) { var w = new Writer(); w.W(4 + body.Length).B(body); return w.Bytes; }

    /// <summary>A synthetic level data entry: eight sub-file pairs, model registrations, sub-files 0-3.</summary>
    internal static byte[] SyntheticEntry()
    {
        // Sub-file 1: textures (one record), sectors (one sector with one triangle), blocks 2 and 3, ground kinds
        // (one water kind), block 5, three words, collision (one triangle with kind 0), sky (one part).
        var textures = new Writer().W(1);
        for (int k = 0; k < 6; k++) textures.B(0, 0, 0, 0, 31, 31, 0x08, 0);
        // Sector: header 0x1C (origin y 100, x 200, z 50; no far mesh; 3 near vertices, 1 colour, 1 face).
        var sector = new Writer().Pad(4).W(0).B(100, 0).B(200, 0).Pad(2).B(50, 0).B(0, 0, 0, 0).B(3, 1, 1, 0).Pad(4);
        foreach (var (x, y, z) in new[] { (0, 0, 0), (64, 0, 0), (0, 64, 0) }) sector.U((uint)(x << 21 | y << 10 | z / 2));
        sector.B(128, 128, 128, 0).B(100, 100, 100, 0);                       // near then far colour
        sector.B(0, 0, 1, 2).B(0, 0, 0, 0).W(0).B(0, 0, 0, 0);                 // triangle: corner 0 repeated, texture 0
        byte[] sectorBody = sector.Bytes;
        var sectors = new Writer().W(4).W(1).W(12).B(sectorBody);  // header length 4, count, offset (from the block's second word)
        var kinds = new Writer().W(1).W(8).W(0, 0, 0);                          // one sink kind: type 0, deadly 0, water 0
        // Collision: [length][count 1][special 1][word][0x24][cells 0x28][triangles 0x2C][kinds 0x38] then data.
        var coll = new Writer().W(1, 1, 0, 0x24, 0x28, 0x2C, 0x38);
        coll.Pad(0x24 - 0x1C + 4).Pad(4);                                      // tree area up to cells, cells word
        coll.W(200 * 1 | 0, 100, 50).B(0x00).Pad(3);                          // triangle (origin 200, 100, 50; flat deltas) and its kind byte
        byte[] collisionBody = coll.Bytes;
        var sky = new Writer().U(0x00302010).W(1).W(12);
        sky.Pad(12).B(1, 1).Pad(2).B(0, 0, 0, 0).U(0).U(0);                    // part header: 1 vertex, 1 colour, no stream or heads; vertex, colour
        var terrain = new Writer().B(Block(textures.Bytes)).B(Block(sectors.Bytes)).W(4).W(4).B(Block(kinds.Bytes)).W(4)
            .W(0x100, 0x100, 0x500).B(Block(collisionBody)).B(Block(sky.Bytes)).Pad(4);
        // Sub-file 3: header (start 1600, 3200, 480; heading 64), eight empty blocks, the object block (2 records + 1 spare).
        var logic = new Writer().W(1600, 3200, 480).B(0, 0, 64, 0).Pad(0x2C - 16);
        for (int b = 0; b < 8; b++) logic.W(8, 0);
        var objects = new Writer().W(2);
        foreach (var (cls, x, y, z, heading, value) in new[] { (1, 1600, 1616, 480, 0, 5), (201, 3200, 3216, 496, 128, 10) })
        {
            byte[] r = new byte[Spyro2Object.RecordBytes];
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), x); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), y); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), z);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)cls); r[0x46] = (byte)heading; r[0x50] = (byte)value;
            objects.B(r);
        }
        objects.Pad(Spyro2Object.RecordBytes);
        logic.B(Block(objects.Bytes)).W(8, 0);
        // Sub-file 2: class 0's pieces (one word), then a model for class 201 (an animated set header with count 1), the end.
        var models = new Writer().W(0).W(1).Pad(0x3C).W(-1);
        byte[] vram = new byte[0x80000];
        byte[][] subs = [vram, terrain.Bytes, models.Bytes, logic.Bytes];
        var entry = new Writer();
        int at = 0x800;
        foreach (var s in subs) { entry.W(at, s.Length); at += (s.Length + 0x7FF) & ~0x7FF; }
        entry.Pad(8 * 4);
        int modelsAt = 0x800 + ((vram.Length + 0x7FF) & ~0x7FF) + ((terrain.Bytes.Length + 0x7FF) & ~0x7FF);
        entry.W(modelsAt, modelsAt + 4, modelsAt + models.Bytes.Length - 4).Pad(0x140 - 0x40 - 12);
        entry.B(0, 0, 201, 0, 0, 0).Pad(0x800 - 0x146);
        foreach (var s in subs) { entry.B(s); entry.Pad(((s.Length + 0x7FF) & ~0x7FF) - s.Length); }
        return entry.Bytes;
    }

    private static void Synthetic()
    {
        var level = Spyro2Levels.All[1];
        byte[] entry = SyntheticEntry();
        var data = Spyro2LevelData.Parse(level, entry);
        Check(data.Textures.Count == 1 && data.Vram.Length == 0x80000, "synthetic: one texture, texture memory");
        Check(data.Sectors.Count == 1 && data.Sectors[0].NearFaces.Count == 1 && data.Sectors[0].NearFaces[0].Triangle, "synthetic: one sector with one triangle");
        var face = data.Sectors[0].NearFaces[0];
        Check(face.Corners[1] == new Spyro.Editor.Core.Primitives.Vector3f(200, 100, 50) && face.Corners[2] == new Spyro.Editor.Core.Primitives.Vector3f(264, 100, 50) &&
            face.Corners[3] == new Spyro.Editor.Core.Primitives.Vector3f(200, 164, 50), "synthetic: near vertices are origin + packed offsets (editor units)");
        Check(data.GroundKinds.Count == 1 && data.GroundKinds[0].Type == 0, "synthetic: ground kinds");
        Check(data.Collision.Count == 1 && data.Collision[0].Kind == 0 && data.Collision[0].A == new Spyro.Editor.Core.Primitives.Vector3f(200, 100, 50), "synthetic: collision triangle and kind");
        Check(data.SkyBackground is { R: 0x10, G: 0x20, B: 0x30 }, "synthetic: sky background colour");
        Check(data.Start == new Spyro.Editor.Core.Primitives.Vector3f(100, 200, 30) && data.StartHeading == 64, "synthetic: start position (world / 16) and heading");
        Check(data.Objects.Count == 2 && data.Objects[0].Class == 1 && data.Objects[1].Class == 201, "synthetic: two objects with their classes");
        Check(data.Objects[1].Position == new Spyro.Editor.Core.Primitives.Vector3f(200, 201, 31) && data.Objects[1].Heading == 128, "synthetic: object position (world / 16) and heading");
        Check(data.Objects.All(o => o.Record.Length == 0x58) && data.Objects[1].WorldPosition == (3200, 3216, 496), "synthetic: raw records kept");
        Check(data.PlacedGems == 15 && data.Objects[0].Gems == 5 && data.Objects[1].Gems == 10, "synthetic: gem values of a gem and a vase");
        Check(data.ObjectBlockBytes == 8 + 3 * 0x58, "synthetic: object block keeps its spare record room");
        var registered = Spyro2Models.Registered(entry);
        Check(registered.Count == 3 && registered[1].Class == 201 && registered[2].Class == 0, "synthetic: model registrations (class 0, a model, the end marker)");
        // The view scene (pictures to a temporary folder).
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-free-" + Guid.NewGuid().ToString("N"));
        try
        {
            var scene = Spyro2Scene.BuildAsync(data, folder).GetAwaiter().GetResult();
            Check(scene.Scene.Surfaces.Count == 1 && scene.Scene.Surfaces[0].Vertices.Length == 3, "synthetic scene: the triangle is a face");
            Check(scene.Scene.ViewOnlyGame == Spyro2Scene.GameName && scene.Scene.Surfaces[0].Material?.Image is { } png && File.Exists(png), "synthetic scene: view-only, picture written");
            Check(scene.Scene.Surfaces[0].Kind == Spyro.Editor.Core.Editing.AuthoredSurfaceKind.Water, "synthetic scene: sink ground shows as water");
            Check(scene.Objects.Count == 2 && scene.Objects[0].Label == "Blue gem (5)" && scene.Objects[1].Label == "Vase (10 gems)", "synthetic scene: object labels");
            Check(scene.Objects[1].Marker.Position == data.Objects[1].Position && scene.Objects[1].Marker.Type == 201 && scene.Objects[1].Marker.YawByte == 128, "synthetic scene: markers");
            Check(scene.Scene.GemSpots?.Count == 2, "synthetic scene: gem spots");
            scene.Scene.ProjectGeometry();
            Check(true, "synthetic scene projects for the view");
            bool refused = false;
            try { _ = Spyro.Editor.Core.Exporting.NativeAuthoredMesh.Compile(scene.Scene, [.. scene.Scene.Surfaces.Select(f => f.Material!).Distinct()]); } catch (InvalidDataException) { refused = true; }
            Check(refused, "a view-only scene cannot be built");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        // A level entry cut short is refused, not misread.
        bool failed = false;
        try { Spyro2LevelData.Parse(level, entry.AsSpan(0, 0x900).ToArray()); } catch (InvalidDataException) { failed = true; }
        Check(failed, "a truncated level entry is refused");
    }

    private static void Catalog()
    {
        var all = Spyro2Classes.All;
        Check(all.Select(c => c.Id).Distinct().Count() == all.Count, "catalog: one entry per class");
        Check(all.All(c => c.Name.Length > 0 && c.Evidence.Length > 0 && c.Id is >= 0 and < 0x800), "catalog: every entry has a name and evidence");
        Check(Spyro2Classes.Find(1).Category == Spyro2ClassCategory.Gem && Spyro2Classes.Find(272).Name.StartsWith("Zoe", StringComparison.Ordinal), "catalog: gem and Zoe");
        Check(Spyro2Classes.Find(0x3A5) is { Known: false, Name: "Object 0x3A5", Category: Spyro2ClassCategory.Other }, "catalog: unknown classes are Object 0xNNN");
        Check(new[] { 1, 128, 200, 201, 207, 208, 209, 680 }.All(Spyro2Classes.IsGemHolder) && !Spyro2Classes.IsGemHolder(272), "catalog: gem holders");
        Check(Spyro2Classes.GemColour(25) == "pink" && Spyro2Classes.GemColour(3) == null, "catalog: gem colours");
        foreach (var category in Enum.GetValues<Spyro2ClassCategory>()) Check(Spyro2Classes.Colour(category).A == 255, $"catalog: {category} has a colour");
    }
}
