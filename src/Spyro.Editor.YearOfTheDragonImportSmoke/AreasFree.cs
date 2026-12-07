using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The Year of the Dragon tab's reader on a synthetic level entry laid out as the game's (no disc): the release's
/// areas and what each level is; the entry's 18 sub-files; the main area (the level's textures, sectors, ground kinds,
/// collision and sky; models registered in the entry's header; objects in block 12 of its logic file; the start); a
/// sub-area (its models, registrations, sectors and collision in its own first file, objects in its second, the level's
/// textures, kinds and sky, the start object); a sector below height 0 (signed origin); the view-only scene with its
/// pictures, ground kinds, labels and gem spots; the class names; an object's picture from a static model; refusals.</summary>
static class AreasFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static void W32(List<byte> b, uint v) { b.Add((byte)v); b.Add((byte)(v >> 8)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 24)); }
    static void W16(List<byte> b, int v) { b.Add((byte)v); b.Add((byte)(v >> 8)); }
    static void Pad(List<byte> b) { while (b.Count % 4 != 0) b.Add(0); }

    public static int Run()
    {
        Release();
        byte[] entry = Entry();
        var level = YearOfTheDragonLevels.All[1];   // Sunny Villa: the release has two sub-areas; this entry has one
        Check(Throws(() => YearOfTheDragonAreas.Read(level, entry)) && YearOfTheDragonAreas.Read(YearOfTheDragonLevels.All[36], Entry(subAreas: 3)).Count == 4,
            "the entry's sub-areas are checked against the release's count");
        var main = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
        Main(main);
        var sub = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 1), entry);
        Sub(sub, main);
        Scene(main, sub).GetAwaiter().GetResult();
        Classes();
        Pictures(main, sub);
        Console.WriteLine($"YOTD_AREAS_FREE_OK checks={checks}");
        return 0;
    }

    static bool Throws(Action a) { try { a(); return false; } catch (InvalidDataException) { return true; } }

    /// <summary>The release: 37 levels, 38 sub-areas, the four homeworlds and who plays each level.</summary>
    static void Release()
    {
        Check(YearOfTheDragonAreas.All.Count == 75 && YearOfTheDragonAreas.All.Count(a => !a.Main) == 38, "75 areas: 37 levels and 38 sub-areas");
        Check(YearOfTheDragonLevels.All.Count(l => YearOfTheDragonAreas.SubAreaCount(l) == 3) == 4 &&
            new[] { 4, 21, 31, 36 }.All(i => YearOfTheDragonAreas.SubAreaCount(YearOfTheDragonLevels.All[i]) == 3), "Seashell Shore, Fireworks Factory, Dino Mines and the Super Bonus Round have three sub-areas");
        Check(YearOfTheDragonLevels.All.Where(l => YearOfTheDragonAreas.Play(l) == YearOfTheDragonPlay.Homeworld).Select(YearOfTheDragonAreas.Homeworld)
            .SequenceEqual(["Sunrise Spring", "Midday Garden", "Evening Lake", "Midnight Mountain"]), "the four homeworlds in order");
        Check(YearOfTheDragonAreas.Homeworld(YearOfTheDragonLevels.All[8]) == "Sunrise Spring" && YearOfTheDragonAreas.Homeworld(YearOfTheDragonLevels.All[36]) == "Midnight Mountain",
            "each level's homeworld (nine each, Midnight Mountain ten)");
        Check(string.Join(",", new[] { 6, 15, 24, 33, 8, 35 }.Select(i => YearOfTheDragonAreas.Player(YearOfTheDragonLevels.All[i]))) == "Sheila,Sgt. Byrd,Bentley,Agent 9,Sparx,Sparx" &&
            YearOfTheDragonAreas.KindWords(YearOfTheDragonLevels.All[6]) == "Sheila's level" && YearOfTheDragonAreas.KindWords(YearOfTheDragonLevels.All[5]) == "speedway (flying)" &&
            YearOfTheDragonAreas.KindWords(YearOfTheDragonLevels.All[35]) == "Sparx level" && YearOfTheDragonAreas.KindWords(YearOfTheDragonLevels.All[34]) == "boss",
            "who plays each level and the kind in words (Bugbot Factory is a Sparx level, not a boss)");
        var area = new YearOfTheDragonArea(YearOfTheDragonLevels.All[21], 3);
        Check(area.TerrainSubfile == 8 && area.LogicSubfile == 9 && area.Name == "Fireworks Factory – sub-area 3" &&
            new YearOfTheDragonArea(YearOfTheDragonLevels.All[21], 0) is { TerrainSubfile: 1, LogicSubfile: 3 }, "an area's sub-files: main 1 and 3, sub-area n 2+2n and 3+2n");
    }

    const int OriginX = 1000, OriginY = 2000, OriginZ = 300, Tile = 128;

    /// <summary>A level entry: 18 sub-file pairs and the model registrations in a 0x800-byte header; sub-files 0-3 the
    /// main area (texture memory; terrain with textures, two sectors, a ground kind, a block, three words, collision and a
    /// sky; models; logic) and 4-5 a sub-area (models, registrations, one sector below height 0, collision; logic).</summary>
    internal static byte[] Entry(int subAreas = 1)
    {
        // Sub-file 0: texture memory; palette at (512, 500): index 0 orange, 1 blue; page 8 (x 512) 4-bit texels.
        byte[] vram = new byte[0x80000];
        void Px(int x, int y, ushort c) => BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(2 * (y * 512 + x - 512)), c);
        Px(512, 500, 31 | 16 << 5); Px(513, 500, 31 << 10);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 8; x++) Px(512 + x, y, (ushort)(x < 4 ? 0x0000 : 0x1111));

        // Sub-file 1: textures, sectors, kinds, a block, three words, collision, sky.
        List<byte> sub1 = [];
        W32(sub1, 8 + 2 * 48); W32(sub1, 2);
        for (int t = 0; t < 2; t++)
            for (int k = 0; k < 6; k++) { sub1.Add((byte)(t * 16)); sub1.Add(0); W16(sub1, 500 << 6 | 32); sub1.Add((byte)(t * 16 + 15)); sub1.Add(31); sub1.Add(0x08); sub1.Add((byte)(t == 1 ? 0x80 : 0)); }   // texture 1 see-through
        AddSectors(sub1, [Sector(OriginX, OriginY, OriginZ, 0), Sector(OriginX + Tile, OriginY, OriginZ, 1)]);
        // Ground kinds: one, a deadly sink (water).
        List<byte> kinds = []; W32(kinds, 1); W32(kinds, 8); W32(kinds, 0); W32(kinds, 1); W32(kinds, 0);
        W32(sub1, (uint)(kinds.Count + 4)); sub1.AddRange(kinds);
        W32(sub1, 8); W32(sub1, 0);                                    // block 3
        W32(sub1, 0x200); W32(sub1, 0x300); W32(sub1, 0x400);          // three words
        sub1.AddRange(Collision([(OriginX + Tile, OriginY, OriginZ, 0x80)]));
        sub1.AddRange(Sky());

        // Sub-file 2: models (a static gem at 0x10, an animated-looking word elsewhere is not needed).
        List<byte> sub2 = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        int gemModel = sub2.Count; sub2.AddRange(StaticModel());
        // Sub-file 3: logic: header (start 1100,2100,400 heading 64), 12 small blocks, the objects.
        byte[] sub3 = Logic(new Vector3f(1100, 2100, 400), 64,
            [(0x001, new Vector3f(1050, 2050, 360), 5, 0), (0x0C9, new Vector3f(1300, 2050, 360), 10, 0), (0x3F3, new Vector3f(1200, 2200, 360), 0, 3)]);

        List<byte[]> subs = [vram, [.. sub1], [.. sub2], sub3];
        for (int n = 1; n <= subAreas; n++)
        {
            // Sub-area n: [registrations offset][models][64 offsets, 64 classes][sectors][drawing][empty][small][collision];
            // the model offsets count from after the first word (slot 0 is an empty model, as the game's sub-areas have).
            List<byte> a = [0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF];
            int model = a.Count; a.AddRange(StaticModel());
            Pad(a);
            int reg = a.Count;
            BinaryPrimitives.WriteInt32LittleEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(a)[..4], reg);
            W32(a, 0); W32(a, (uint)(model - 4)); for (int i = 2; i < 64; i++) W32(a, 0);
            W16(a, 0); W16(a, 0x0C9); for (int i = 2; i < 64; i++) W16(a, 0);
            // One sector whose height origin is -102 (0xFF9A) with points 494 and 822 high.
            AddSectors(a, [Sector(5000, 6000, -102, 0, low: 298, high: 462)]);
            W32(a, 12); W32(a, 0x00331033); W32(a, 0x020100FF);       // drawing block
            W32(a, 4);                                                  // empty block
            W32(a, 0x1C); for (int i = 0; i < 6; i++) W32(a, 0);        // small block
            a.AddRange(Collision([(5000, 6000, 494, 0x3F)]));
            subs.Add([.. a]);
            subs.Add(Logic(new Vector3f(1100, 2100, 400), 64,
                [(0x0C9, new Vector3f(5100, 6100, 600), 2, 0), (YearOfTheDragonAreaData.StartClass, new Vector3f(5050, 6050, 540), 0, 0)], startHeading: 128));
        }

        int size = 0x800 + subs.Sum(s => (s.Length + 0x7FF) & ~0x7FF);
        byte[] entry = new byte[size];
        int offset = 0x800;
        for (int k = 0; k < subs.Count; k++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(8 * k), offset);
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(8 * k + 4), subs[k].Length);
            subs[k].CopyTo(entry, offset);
            if (k == 2)
            {
                // Registrations (entry offsets): slot 0 class 0 at the start of sub-file 2, slot 1 the gem, slot 2 class 0 ends.
                BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(0xA0), offset);
                BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(0xA4), offset + gemModel);
                BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(0xA8), offset + subs[2].Length);
                BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(0x1A2), 0x001);
            }
            offset += (subs[k].Length + 0x7FF) & ~0x7FF;
        }
        return entry;
    }

    /// <summary>A sector block: [length][header length 4][count][offsets from the second word][sectors].</summary>
    static void AddSectors(List<byte> file, byte[][] sectors)
    {
        List<byte> list = [];
        W32(list, 4); W32(list, (uint)sectors.Length);
        int cursor = 8 + 4 * sectors.Length;
        foreach (var s in sectors) { W32(list, (uint)cursor); cursor += s.Length; }
        foreach (var s in sectors) list.AddRange(s);
        W32(file, (uint)(list.Count + 4)); file.AddRange(list);
    }

    /// <summary>A sector of one textured quad (tile x tile, corner heights low/high above its origin, in editor units).</summary>
    static byte[] Sector(int x, int y, int z, int texture, int low = 0, int high = 0)
    {
        List<byte> b = [];
        W16(b, 0); W16(b, 0); W16(b, 0); W16(b, 0);
        W16(b, y); W16(b, x); W16(b, 0); W16(b, z & 0xFFFF);
        b.AddRange([0, 0, 0, 0, 4, 1, 1, 0]);
        while (b.Count < 0x1C) b.Add(0);
        foreach (var (px, py, pz) in new[] { (0, 0, low), (Tile, 0, low), (Tile, Tile, high), (0, Tile, high) }) W32(b, (uint)(px << 21 | py << 10 | pz / 2));
        W32(b, 0x00808080); W32(b, 0x00404040);                 // near colour, far colour
        b.AddRange([0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0, (byte)texture, 0, 0, 0]);
        return [.. b];
    }

    /// <summary>A collision block with one triangle per (x, y, z, kind byte): the tile's first half (deltas are 9-bit signed).</summary>
    static byte[] Collision(IReadOnlyList<(int X, int Y, int Z, int Kind)> tris)
    {
        List<byte> coll = [];
        int special = tris.Count(t => t.Kind != 0x3F);
        int cells = 0x40, tri = 0x80, kindsAt = tri + 12 * tris.Count;
        W32(coll, (uint)tris.Count); W32(coll, (uint)special); W32(coll, 0); W32(coll, 0x24); W32(coll, (uint)cells); W32(coll, (uint)tri); W32(coll, (uint)kindsAt);
        while (coll.Count < tri) coll.Add(0);
        foreach (var t in tris)
        {
            W32(coll, (uint)(t.X & 0x3FFF) | (uint)(Tile & 0x1FF) << 14 | (uint)(Tile & 0x1FF) << 23);
            W32(coll, (uint)(t.Y & 0x3FFF) | 0u << 14 | (uint)(Tile & 0x1FF) << 23);
            W32(coll, (uint)(t.Z & 0x3FFF));
        }
        foreach (var t in tris.Where(t => t.Kind != 0x3F)) coll.Add((byte)t.Kind);
        Pad(coll);
        List<byte> block = []; W32(block, (uint)(coll.Count + 4)); block.AddRange(coll);
        return [.. block];
    }

    /// <summary>A sky block: background (40, 80, 200), one part with three vertices, one colour and one strip.</summary>
    static byte[] Sky()
    {
        List<byte> part = [];
        W16(part, 0); W16(part, 0); W16(part, 0); W16(part, 0); W16(part, 0); W16(part, 0);
        part.Add(3); part.Add(1); W16(part, 0); W16(part, 2); W16(part, 4);
        foreach (var (x, y, z) in new[] { (1000, 0, 100), (0, 1000, 100), (0, 0, 1000) }) W32(part, (uint)(x << 21 | y << 10 | z));
        part.AddRange([200, 100, 50, 0x30]);
        W32(part, 0u | 0 << 3 | 0 << 10 | 0 << 17 | 0u << 24);          // head: first vertex 0, no extra triangles
        W16(part, 1 | 2 << 8);                                            // stream: vertices 1 and 2
        Pad(part);
        List<byte> sky = [];
        W32(sky, (uint)(4 + 4 + 4 + 4 + part.Count)); sky.AddRange([40, 80, 200, 0]); W32(sky, 1); W32(sky, 12); sky.AddRange(part);
        return [.. sky];
    }

    /// <summary>A static model (Spyro 2's layout) of one part: a textured quad of four vertices.</summary>
    static byte[] StaticModel()
    {
        List<byte> m = [];
        W32(m, unchecked((uint)-1)); W32(m, 0xFFFFFFFF); W32(m, 0); W32(m, 0);
        int areaAt = 0x18 + 16 + 4 * 4;
        W32(m, (uint)areaAt); W32(m, 0x18);
        // Part: header (vertex count 4; face list at area + 0, colours at area + 0x20), vertices.
        m.AddRange([0, 4, 0, 0, 0, 0, 0, 0]); W16(m, 0); W16(m, 0x20); W16(m, 0); W16(m, 0);
        // x in bits 21-31, y in 11-21, z in 0-11 (each field's sign is the next one's lowest bit: even, non-negative values).
        foreach (var (x, y, z) in new[] { (0, 0, 0), (0, 80, 0), (0, 80, 80), (0, 0, 80) }) W32(m, (uint)(x << 21 | y << 11 | z));
        // Face area: list [length 20][corners 0,1,2,3][mode 0, colours 0, textured][12 texture bytes]; colours.
        W32(m, 20); W32(m, 0u | 3u << 7 | 2u << 14 | 1u << 21); W32(m, 0x80000000u);   // corners 0,3,2,1: front towards the camera
        const int Clut = 32 | 500 << 6;
        m.AddRange([0, 0, Clut & 0xFF, Clut >> 8, 15, 0, 8, 0, 15, 31, 0, 31]);
        while (m.Count < areaAt + 0x20) m.Add(0);
        W32(m, 0x00808080);
        return [.. m];
    }

    /// <summary>A logic file: the 0x30-byte header (start, heading at 0x0E), blocks 0-11 (8 bytes each) and block 12, the
    /// object list (with one spare record), then a closing block.</summary>
    static byte[] Logic(Vector3f start, int heading, IReadOnlyList<(int Class, Vector3f At, int Byte50, int Anim)> objects, int startHeading = -1)
    {
        List<byte> b = [];
        W32(b, (uint)(start.X * 16)); W32(b, (uint)(start.Y * 16)); W32(b, (uint)(start.Z * 16)); b.AddRange([0, 0, (byte)heading, 0]);
        while (b.Count < 0x30) b.Add(0);
        for (int k = 0; k < 12; k++) { W32(b, 8); W32(b, 0); }
        W32(b, (uint)(8 + 0x58 * (objects.Count + 1))); W32(b, (uint)objects.Count);
        foreach (var o in objects)
        {
            byte[] r = new byte[0x58];
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), (int)(o.At.X * 16));
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), (int)(o.At.Y * 16));
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), (int)(o.At.Z * 16));
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)o.Class);
            r[0x3C] = (byte)o.Anim; r[0x46] = (byte)(o.Class == YearOfTheDragonAreaData.StartClass && startHeading >= 0 ? startHeading : 32); r[0x50] = (byte)o.Byte50;
            b.AddRange(r);
        }
        b.AddRange(new byte[0x58]);
        W32(b, 8); W32(b, 0);
        return [.. b];
    }

    static void Main(YearOfTheDragonAreaData d)
    {
        Check(d.Textures.Count == 2 && d.Sectors.Count == 2 && d.Sectors.All(s => s.NearFaces.Count == 1), "main area: the level's two textures and its two sectors");
        Check(d.Sectors[1].NearFaces[0].Corners[0] == new Vector3f(OriginX + Tile, OriginY, OriginZ), "a near face's corners at its sector's origin");
        Check(d.GroundKinds.Count == 1 && d.GroundKinds[0].Type == 0 && d.GroundKinds[0].Parameters[0] == 1, "the level's ground kind (a deadly sink)");
        Check(d.Collision.Count == 1 && d.Collision[0].Kind == 0 && d.Collision[0].A == new Vector3f(OriginX + Tile, OriginY, OriginZ) && d.Collision[0].C == new Vector3f(OriginX + 2 * Tile, OriginY + Tile, OriginZ), "its collision with its kind");
        Check(d.SkyBlock != null && d.SkyBackground == new ColorRgba(40, 80, 200) && Spyro2Sky.Decode(d.SkyBlock!).Parts == 1, "the sky block, decoded as Spyro 2's (same layout)");
        Check(d.Objects.Count == 3 && d.Objects[0] is { Class: 0x001, Byte50: 5, Heading: 32 } && d.Objects[0].Position == new Vector3f(1050, 2050, 360) && d.Objects[2].AnimationByte == 3,
            "the objects of block 12 (class, place, heading, animation byte, +0x50)");
        Check(d.Start == new Vector3f(1100, 2100, 400) && d.StartHeading == 64, "the start from the logic header");
        Check(d.Models.Count == 2 && d.FindModel(0x001) is { Slot: 1, Animated: false } && d.FindModel(0x0C9) == null, "models registered in the entry's header (a class-0 slot ends them)");
    }

    static void Sub(YearOfTheDragonAreaData s, YearOfTheDragonAreaData main)
    {
        Check(s.Area.Number == 1 && s.Sectors.Count == 1 && ReferenceEquals(s.Textures, s.Textures) && s.Textures.Count == main.Textures.Count && s.GroundKinds.Count == 1 && s.SkyBlock != null,
            "a sub-area: its own sectors, the level's textures, kinds and sky");
        var zs = s.Sectors[0].NearFaces[0].Corners.Select(c => c.Z).ToList();
        Check(zs.Min() == 196 && zs.Max() == 360, $"a sector whose height origin is below 0 keeps its points' real heights ({zs.Min()}..{zs.Max()})");
        Check(s.Collision.Count == 1 && s.Collision[0].Kind == 0x3F, "the sub-area's own collision");
        Check(s.Objects.Count == 2 && s.Objects[0].Class == 0x0C9 && s.Start == new Vector3f(5050, 6050, 540) && s.StartHeading == 128,
            "its objects, and the view starts at its start object (the header repeats the main area's start)");
        Check(s.FindModel(0x0C9) is { Slot: 1, Offset: 4, Animated: false } && s.FindModel(0x001) == null && s.ModelBytes(s.FindModel(0x0C9)!)[0] == 0xFF,
            "its own models and registrations (offsets from after the sub-file's first word)");
    }

    static async Task Scene(YearOfTheDragonAreaData main, YearOfTheDragonAreaData sub)
    {
        string folder = Path.Combine(Path.GetTempPath(), "yotd-areas-free-" + Guid.NewGuid().ToString("N"));
        try
        {
            var r = await YearOfTheDragonScene.BuildAsync(main, folder);
            Check(r.Scene.ViewOnlyGame == YearOfTheDragonScene.GameName && r.Scene.Surfaces.Count == 2 && r.Pictures.Count == 2 && r.Pictures.Values.All(File.Exists),
                "the main area's scene: view-only, a face per near face, a picture per texture");
            Check(r.Scene.Surfaces.Count(f => f.Kind != null) == 1, "the face under the sink's collision shows as liquid");
            Check(r.Scene.Surfaces.Count(f => f.Material?.SeeThrough == 0) == 1 && r.Pictures[1].EndsWith("-see-through.png") && !r.Pictures[0].Contains("see-through"),
                "a see-through texture's picture keeps its texels' alpha (its own file) and its face is marked see-through");
            Check(r.Objects.Select(o => o.Label).SequenceEqual(["Gem (5)", "Gem vase (10)", "Object 0x3F3"]) && r.Scene.GemSpots!.Single() == new Vector3f(1050, 2050, 360),
                "labels with gem values, and the gem's spot");
            Check(r.Scene.Spawn == main.Start && r.Report.Count == 5, "the start and the report");
            var s = await YearOfTheDragonScene.BuildAsync(sub, folder);
            Check(s.Scene.Surfaces.Count == 1 && s.Scene.Surfaces[0].Vertices.All(v => v.Z >= 0) && s.Scene.Id != r.Scene.Id && s.Pictures.Values.All(p => r.Pictures.Values.Contains(p)),
                "the sub-area's scene (heights at or above 0; its own identity; the level's picture files shared)");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    static void Classes()
    {
        Check(YearOfTheDragonClasses.Find(0x001) is { Name: "Gem", Kind: "gem", Known: true } && YearOfTheDragonClasses.Find(0x084).Kind == "egg" &&
            YearOfTheDragonClasses.Find(0x0C8).Kind == "container", "named classes: gem, egg, gem holders");
        Check(YearOfTheDragonClasses.Find(0x123) is { Name: "Object 0x123", Kind: "other", Known: false } && YearOfTheDragonClasses.Find(0x3F3).Kind == "controller",
            "an unnamed class keeps its number; 0x3E0 and up are the levels' unseen helpers");
        var vase = new YotdAreaObject(0, 0x0C9, default, 0, 0, 10);
        Check(YearOfTheDragonClasses.Label(vase) == "Gem vase (10)" && YearOfTheDragonClasses.Gems(vase) == 10 && YearOfTheDragonClasses.Gems(vase with { Class = 0x0FD }) == 0,
            "a gem holder's label and gems");
    }

    static void Pictures(YearOfTheDragonAreaData main, YearOfTheDragonAreaData sub)
    {
        var shift = new uint[128];
        var gem = main.Objects[0];
        var key = YearOfTheDragonModelPictures.KeyFor(gem);
        Check(key.Class == 1 && key.Part == Spyro2ModelPictures.GemPart(5) && key.Light == Spyro2ModelPictures.GemLight(5) && YearOfTheDragonModelPictures.FileName(key) == "001-p2-325AFF",
            "a gem's picture key by its value");
        var picture = YearOfTheDragonModelPictures.Render(main, shift, 0x001);
        Check(picture != null && picture.Length == 96 * 96 && picture.Count(p => p.A > 0) > 500, "a static model's picture from the area's model and texture memory");
        Check(YearOfTheDragonModelPictures.Render(main, shift, 0x0C9) == null && YearOfTheDragonModelPictures.Render(sub, shift, 0x0C9) != null, "only the area's own registered models");
        Check(Throws(() => YearOfTheDragonModelPictures.ShiftTable(new byte[0x60000])), "the executable's step table is checked against the release");
    }
}
