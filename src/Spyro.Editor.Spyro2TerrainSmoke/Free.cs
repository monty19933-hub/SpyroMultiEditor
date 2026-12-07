using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks that need no disc: a synthetic Spyro 2 level laid out as the game's (two sectors of flat ground side
/// by side with a seam, far meshes, collision triangles under every face but one, a lookup, one ground kind) goes through
/// the terrain codec, the map, the edits and the writer.</summary>
internal static class Free
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    private static void Refused(Action action, string contains, string what)
    {
        try { action(); }
        catch (InvalidDataException e)
        {
            Check(e.Message.Contains(contains, StringComparison.Ordinal), $"{what}: refused as '{contains}' (said: {e.Message})");
            return;
        }
        Check(false, what + ": refused");
    }

    public static int Run()
    {
        try
        {
            Codec();
            MapAndEdits();
            Moves();
            PaintsAndGround();
            NewGroundExit();
            Integration();
            Console.WriteLine($"SPYRO2_TERRAIN_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message + (e.Message.StartsWith("check failed", StringComparison.Ordinal) ? "" : "\n" + e.StackTrace));
            return 1;
        }
    }

    // ---- the synthetic level ----

    private static readonly Spyro2Level Level = Spyro2Levels.All[1];
    private const int Spacing = 48, OriginX = 16, OriginY = 16, OriginZ = 32;

    private sealed class W
    {
        private readonly MemoryStream _s = new();
        public W I(params int[] words) { foreach (int x in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, x); _s.Write(b); } return this; }
        public W U(params uint[] words) { foreach (uint x in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, x); _s.Write(b); } return this; }
        public W H(params int[] halves) { foreach (int x in halves) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)x); _s.Write(b); } return this; }
        public W B(params byte[] bytes) { _s.Write(bytes); return this; }
        public W Pad(int n) { _s.Write(new byte[n]); return this; }
        public byte[] Bytes => _s.ToArray();
        public int Length => (int)_s.Length;
    }

    private static byte[] Block(byte[] body) => new W().I(4 + body.Length).B(body).Bytes;

    /// <summary>A grid sector: <paramref name="nx"/> x <paramref name="ny"/> quads of <see cref="Spacing"/> units from
    /// (ox, oy) at height <see cref="OriginZ"/>, a far mesh of its four outer corners (two triangles), texture
    /// <paramref name="texture"/> (bit 7 set on the first face, a depth bias the writer keeps).</summary>
    private static byte[] Sector(int ox, int oy, int nx, int ny, int texture, out List<(Vector3f A, Vector3f B, Vector3f C)> floor)
    {
        int vx = nx + 1, vy = ny + 1;
        var s = new W();
        int radius = (int)MathF.Ceiling(MathF.Sqrt(nx * nx + ny * ny) * Spacing / 2) + 1;
        s.H(oy + ny * Spacing / 2, ox + nx * Spacing / 2, radius, OriginZ, oy, ox, 0x1234, OriginZ);
        int fv = 4, fc = 1, ff = 2;
        s.B((byte)fv, (byte)fc, (byte)ff, 0, (byte)(vx * vy), 1, (byte)(nx * ny), (byte)(fv + fc + 2 * ff)).U(0xFFFFFFFF);
        // Far mesh: the four outer corners; faces as the reader decodes them (corner indices at bits 10, 17, 24 and 3).
        foreach (var (x, y) in new[] { (0, 0), (nx * Spacing, 0), (nx * Spacing, ny * Spacing), (0, ny * Spacing) }) s.U((uint)(x << 21 | y << 10));
        s.B(90, 90, 90, 0);
        s.U((uint)(0 << 10 | 1 << 17 | 2 << 24 | 0 << 3), 0).U((uint)(0 << 10 | 2 << 17 | 3 << 24 | 0 << 3), 0);
        for (int j = 0; j < vy; j++) for (int i = 0; i < vx; i++) s.U((uint)((i * Spacing) << 21 | (j * Spacing) << 10));
        s.B(128, 128, 128, 0).B(100, 100, 100, 0);
        floor = [];
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * vx + i, b = a + 1, c = a + 1 + vx, d = a + vx;
                // Perimeter order, anticlockwise seen from above.
                s.B((byte)a, (byte)b, (byte)c, (byte)d).B(0, 0, 0, 0).U(0x0FC87D33).B((byte)(texture | (i == 0 && j == 0 ? 0x80 : 0)), 0x70).H(0x1000 + 8 * (j * nx + i));
                Vector3f P(int k) => new(ox + (k % vx) * Spacing, oy + (k / vx) * Spacing, OriginZ);
                // The game keeps floors clockwise seen from above.
                floor.Add((P(a), P(c), P(b)));
                floor.Add((P(a), P(d), P(c)));
            }
        return s.Bytes;
    }

    /// <summary>The synthetic level's data entry, and the number of its collision triangles. With
    /// <paramref name="grounds"/> the level has sinking, burning, icy and deadly sinking ground kinds of its own and a
    /// pond of swimmable water (four flat water triangles, 130,000 square units, east of the sectors); without, only a
    /// kind of type 8.</summary>
    internal static byte[] Entry(out int triangles, bool grounds = true)
    {
        var textures = new W().I(2);
        for (int t = 0; t < 2; t++) for (int k = 0; k < 6; k++) textures.B(0, 0, 0, 0, 31, 31, 0x08, 0);
        // Sector 0: 4 x 4 quads from (16, 16); sector 1: 2 x 2 quads from (208, 16), its left column on sector 0's right.
        byte[] s0 = Sector(OriginX, OriginY, 4, 4, 0, out var floor0), s1 = Sector(OriginX + 4 * Spacing, OriginY, 2, 2, 1, out var floor1);
        // Sector 1's last quad is scenery: no collision under it.
        floor1.RemoveRange(floor1.Count - 2, 2);
        var floor = floor0.Concat(floor1).ToList();
        int ground = floor.Count;
        if (grounds)
            foreach (int y in new[] { 16, 280 })
            {
                floor.Add((V(600, y, OriginZ), V(855, y + 255, OriginZ), V(855, y, OriginZ)));
                floor.Add((V(600, y, OriginZ), V(600, y + 255, OriginZ), V(855, y + 255, OriginZ)));
            }
        triangles = floor.Count;
        var sectors = new W().I(4).I(2).I(16).I(16 + s0.Length).B(s0).B(s1);
        // The level's kinds: type 8; with grounds also sink (0; 0, 0), hot (1; 0), ice (4), deadly sink (0; 1, 0).
        var kinds = grounds ? new W().I(5).I(24, 28, 40, 48, 52).I(8).I(0, 0, 0).I(1, 0).I(4).I(0, 1, 0) : new W().I(1).I(8).I(8);
        // Collision: the triangles (lowest corner first, flat), 4 kind bytes (0xFF), 10 sector bytes; the lookup files every
        // triangle in the 256-unit cells its box touches.
        var tris = new W();
        for (int i = 0; i < floor.Count; i++)
        {
            var (a, b, c) = floor[i];
            int x0 = (int)a.X, y0 = (int)a.Y, z0 = (int)a.Z;
            tris.U((uint)x0 | ((uint)((int)b.X - x0) & 511) << 14 | ((uint)((int)c.X - x0) & 511) << 23,
                (uint)y0 | ((uint)((int)b.Y - y0) & 511) << 14 | ((uint)((int)c.Y - y0) & 511) << 23, (uint)z0 | (i >= ground ? 0x4000u : 0));
        }
        var cells = new SortedDictionary<int, List<int>>();
        for (int i = floor.Count - 1; i >= 0; i--)
        {
            var (a, b, c) = floor[i];
            for (int x = (int)Math.Min(a.X, Math.Min(b.X, c.X)) / 256; x <= (int)Math.Max(a.X, Math.Max(b.X, c.X)) / 256; x++)
            { if (!cells.TryGetValue(x, out var list)) cells[x] = list = []; list.Add(i); }
        }
        var blocks = new W();
        List<int> groups = [];
        foreach (var (_, list) in cells) { groups.Add(blocks.Length / 2); for (int k = 0; k < list.Count; k++) blocks.H(list[k] | (k == 0 ? 0x8000 : 0)); }
        blocks.H(0x8000);
        if (blocks.Length % 4 != 0) blocks.H(0);
        var tree = new W().H(1, 4).H(1, 8).H(cells.Count);
        foreach (int g in groups) tree.H(g);
        if (tree.Length % 4 != 0) tree.H(0);
        int treeAt = 0x24, cellsAt = treeAt + tree.Length, trisAt = cellsAt + blocks.Length, kindsAt = trisAt + 12 * triangles, sectorsAt = kindsAt + 4;
        var col = new W().I(triangles, 4, 10, treeAt, cellsAt, trisAt, kindsAt, sectorsAt, 0).B(tree.Bytes).B(blocks.Bytes).B(tris.Bytes)
            .B(0xFF, 0xFF, 0xFF, 0xFF).B(0, 0, 0, 0, 0, 0, 0, 0, 0, 0).Pad(2);
        var sky = new W().U(0x00302010).I(1).I(12).Pad(12).B(1, 1).Pad(2).B(0, 0, 0, 0).U(0).U(0);
        var terrain = new W().B(Block(textures.Bytes)).B(Block(sectors.Bytes)).I(4).I(4).B(Block(kinds.Bytes)).I(4)
            .I(0x100, 0x100, 0x500).B(Block(col.Bytes)).B(Block(sky.Bytes)).I(0x0A0B0C0D);
        // Sub-file 3: header (start), eleven blocks (block 8: one gem and a spare record), no fix-ups.
        var logic = new W().I(1600, 1600, 800).B(0, 0, 64, 0).Pad(0x2C - 16);
        for (int b = 0; b < 8; b++) logic.I(8, 0);
        byte[] gem = new byte[Spyro2Object.RecordBytes];
        BinaryPrimitives.WriteInt32LittleEndian(gem.AsSpan(0x0C), 1600); BinaryPrimitives.WriteInt32LittleEndian(gem.AsSpan(0x10), 1700); BinaryPrimitives.WriteInt32LittleEndian(gem.AsSpan(0x14), 800);
        BinaryPrimitives.WriteUInt16LittleEndian(gem.AsSpan(0x36), 1); gem[0x50] = 5;
        logic.B(Block(new W().I(1).B(gem).Pad(Spyro2Object.RecordBytes).Bytes)).I(8, 0).I(8, 0).I(0).I(0);
        var models = new W().I(0).I(1).Pad(0x3C).I(-1);
        byte[][] subs = [new byte[0x80000], terrain.Bytes, models.Bytes, logic.Bytes];
        var entry = new W();
        int at = 0x800;
        foreach (var s in subs) { int size = (s.Length + 0x7FF) & ~0x7FF; entry.I(at, size); at += size; }
        entry.Pad(0x40 - entry.Length);
        // Model registrations: class 0 at sub-file 2's start, class 201 after it (entry offsets), then the class table.
        int modelsAt = 0x800 + ((subs[0].Length + 0x7FF) & ~0x7FF) + ((subs[1].Length + 0x7FF) & ~0x7FF);
        entry.I(modelsAt, modelsAt + 4, modelsAt + models.Length - 4).Pad(0x140 - 0x40 - 12).H(0, 201, 0);
        entry.Pad(0x800 - entry.Length);
        foreach (var s in subs) { entry.B(s); entry.Pad(((s.Length + 0x7FF) & ~0x7FF) - s.Length); }
        return entry.Bytes;
    }

    private static byte[] Terrain(byte[] entry) { var s = Spyro2LevelData.Subfile(entry, "x")[1]; return entry.AsSpan(s.Offset, s.Size).ToArray(); }
    private static Spyro2TerrainFile File(byte[] entry) => Spyro2TerrainFile.Parse(Terrain(entry), "Synthetic");
    private static Spyro2TerrainWriteResult Write(byte[] entry, Spyro2TerrainEdits edits, int? room = null) => Spyro2TerrainWriter.Apply(Level, entry, edits, room);
    private static Vector3f V(float x, float y, float z) => new(x, y, z);

    /// <summary>Every collision triangle is in the lookup, in each cell its box touches.</summary>
    private static bool Filed(Spyro2Collision col)
    {
        var cells = Spyro2TerrainWriter.CellLists(col);
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, _) = col.Triangle(i);
            for (int x = (int)MathF.Min(a.X, MathF.Min(b.X, c.X)) / 256; x <= (int)MathF.Max(a.X, MathF.Max(b.X, c.X)) / 256; x++)
                for (int z = (int)MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) / 256; z <= (int)MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) / 256; z++)
                    if (!cells.Any(cell => cell.Cell.X == x && cell.Cell.Z == z && cell.Triangles.Contains(i))) return false;
        }
        return true;
    }

    private static void Codec()
    {
        byte[] entry = Entry(out int triangles);
        byte[] terrain = Terrain(entry);
        var file = Spyro2TerrainFile.Parse(terrain, "Synthetic");
        Check(file.Build().AsSpan().SequenceEqual(terrain.AsSpan(0, file.Build().Length)) && terrain.AsSpan(file.Build().Length).IndexOfAnyExcept((byte)0) < 0, "codec: the terrain file rebuilds byte for byte");
        Check(file.Sectors.Count == 2 && file.Sectors[0].NearVertices.Length == 25 && file.Sectors[0].NearFaces.Length == 16 && file.Sectors[1].NearFaces.Length == 4, "codec: two sectors, their vertices and faces");
        Check(file.Sectors[0].OriginX == OriginX && file.Sectors[0].OriginY == OriginY && file.Sectors[0].OriginZ == OriginZ && file.Sectors[0].HeightStep == 2, "codec: origin and height step");
        Check(file.Sectors[0].Near(6) == V(OriginX + Spacing, OriginY + Spacing, OriginZ) && file.Sectors[1].Near(0) == V(OriginX + 4 * Spacing, OriginY, OriginZ), "codec: vertex places (editor units)");
        Check(file.Sectors[0].FarVertices.Length == 4 && file.Sectors[0].FarFaceCorners(0).SequenceEqual([0, 1, 2]), "codec: far mesh");
        Check(file.Collision.Count == triangles && triangles == 32 + 6 + 4 && file.Collision.Kinds.Length == 4 && file.Collision.SectorBytes.Length == 10, "codec: collision counts, kind and sector bytes");
        Check(file.Collision.Triangle(0).A == V(OriginX, OriginY, OriginZ) && !file.Collision.Triangle(0).Water && file.Collision.KindByte(0) == 0xFF && file.Collision.KindByte(30) == 0xFF, "codec: a collision triangle and its kind byte (0xFF past the kinds)");
        Check(file.Kinds.Count == 5 && file.Kinds[0].Type == 8 && file.Kinds[4].Parameters.SequenceEqual([1, 0]), "codec: the level's ground kinds");
        Check(Filed(file.Collision), "codec: the lookup files every triangle");
        Check(Spyro2TerrainWriter.CellLists(file.Collision).Select(c => c.Cell.X).Order().SequenceEqual([0, 1, 2, 3]), "codec: four lookup cells (x 0 to 3)");
        // The reader sees the same level.
        var data = Spyro2LevelData.Parse(Level, entry);
        Check(data.Sectors.Count == 2 && data.Collision.Count == triangles && data.GroundKinds.Count == 5, "codec: the level reader reads the synthetic level");
        // The grounds a level can be given: what it is made with.
        Check(Spyro2TerrainWriter.Grounds(file).Count == Enum.GetValues<Spyro2Ground>().Length, "grounds: a level with water and every kind can have them all");
        var bare = Spyro2TerrainFile.Parse(Terrain(Entry(out _, grounds: false)), "Bare");
        Check(Spyro2TerrainWriter.Grounds(bare).SequenceEqual([Spyro2Ground.Solid, Spyro2Ground.LevelKind]), "grounds: a level without them can have solid ground and its own kinds only");
        Refused(() => Spyro2TerrainFile.Parse(terrain.AsSpan(0, 600).ToArray(), "Synthetic"), "Synthetic", "codec: a cut-short terrain file");
        // No edits: the entry itself.
        Check(ReferenceEquals(Write(entry, new Spyro2TerrainEdits()).Entry, entry), "codec: no edits, same entry");
    }

    private static void MapAndEdits()
    {
        byte[] entry = Entry(out _);
        var map = Spyro2TerrainMap.FromEntry(Level, entry);
        Check(map.SectorCount == 2 && map.TextureCount == 2 && map.GroundKinds.Count == 5, "map: sectors, textures, kinds");
        string id = Spyro2TerrainMap.SurfaceId(Level, 0, 5);
        Check(map.Contains(id) && map.Face(id) == (0, 5) && map.SurfaceIds.Count() == 20, "map: view face ids are the scene's (sector, face)");
        Check(map.Corners(id).Select(c => c.Vertex).SequenceEqual([6, 7, 12, 11]), "map: a view face's corners are its near vertices in order");
        // The scene the editor shows names its faces the same way.
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-terrain-free-" + Guid.NewGuid().ToString("N"));
        try
        {
            var scene = Spyro2Scene.BuildAsync(Spyro2LevelData.Parse(Level, entry), folder).GetAwaiter().GetResult();
            Check(scene.Scene.Surfaces.Count == 20 && scene.Scene.Surfaces.All(s => map.Contains(s.Id)), "map: every scene face is in the map");
            var face = scene.Scene.Surfaces.First(s => s.Id == id);
            Check(face.Vertices.Select((v, k) => v == map.Position(map.Corner(id, k).Sector, map.Corner(id, k).Vertex)).All(x => x), "map: a scene face's corners are the map's vertices");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        // Seams: sector 0's right column stands where sector 1's left column does.
        var seam = map.Coincident(0, 4);
        Check(seam.Count == 2 && seam[0] == (0, 4) && seam[1] == (1, 0), "map: a seam vertex has its twin in the next sector");
        Check(map.Coincident(0, 6).Count == 1, "map: an inner vertex stands alone");
        Check(map.HasGround(id) && !map.HasGround(Spyro2TerrainMap.SurfaceId(Level, 1, 3)) && map.SurfaceIds.Count(map.HasGround) == 19, "map: faces with ground; sector 1's last face is scenery");
        Check(map.Places().Count() == 25 + 9 - 3, "map: places (shared seam counted once)");
        // Edits by the view.
        var edits = new Spyro2TerrainEdits();
        Check(edits.IsEmpty, "edits: new edits are empty");
        edits.MoveCorner(map, Spyro2TerrainMap.SurfaceId(Level, 0, 3), 1, V(208, 16, 60));
        Check(edits.Vertices.Count == 2 && edits.Moved(0, 4) == V(208, 16, 60) && edits.Moved(1, 0) == V(208, 16, 60), "edits: a corner moved with its seam twin");
        edits.MoveCorner(map, id, 0, V(64, 64, 50), weld: false);
        Check(edits.Moved(0, 6) == V(64, 64, 50) && edits.Vertices.Count == 3, "edits: an unwelded corner moves alone");
        edits.MoveSurface(map, id, V(0, 0, 10));
        Check(edits.Moved(0, 6) == V(64, 64, 60) && edits.Moved(0, 7)?.Z == OriginZ + 10, "edits: a face moved up by 10 (its corners from where they are)");
        edits.PaintSurface(map, id, 1);
        edits.SetSurfaceGround(map, id, Spyro2Ground.Water);
        Check(edits.Paints.Single().Texture == 1 && edits.Grounds.Single().Ground == Spyro2Ground.Water, "edits: paint and ground");
        edits.RestoreSurface(map, id);
        Check(edits.Paints.Count == 0 && edits.Grounds.Count == 0 && edits.Moved(0, 6) is null && edits.Moved(0, 4) is not null, "edits: Put Back restores a face and its corners only");
        edits.RestoreAll();
        Check(edits.IsEmpty, "edits: restore all");
        // Brushes.
        Check(edits.Brush(map, Spyro2Brush.Raise, V(64, 64, OriginZ), 60, 30) > 0 && edits.Moved(0, 6)?.Z == OriginZ + 30, "brush: raise lifts the centre by the strength");
        Check(edits.Moved(0, 0) is null, "brush: places beyond the radius stay");
        float side = edits.Moved(0, 7)?.Z ?? OriginZ;
        Check(side > OriginZ && side < OriginZ + 30, "brush: the falloff lifts places part way");
        edits.Brush(map, Spyro2Brush.Flatten, V(64, 64, OriginZ), 60, 1);
        Check(edits.Moved(0, 6)?.Z == OriginZ, "brush: flatten brings the centre to the picked height");
        edits.Brush(map, Spyro2Brush.Lower, V(64, 64, OriginZ), 60, 20);
        Check(edits.Moved(0, 6)?.Z == OriginZ - 20, "brush: lower");
        edits.Brush(map, Spyro2Brush.Smooth, V(64, 64, OriginZ), 60, 1);
        Check(edits.Moved(0, 6)?.Z > OriginZ - 20, "brush: smooth evens a dip out");
        Check(edits.Brush(map, Spyro2Brush.Raise, V(64, 64, OriginZ + 500), 60, 30) == 0, "brush: ground far below the picked point is left alone");
        edits.Tidy(map);
        // JSON: the level's edits keep the ground edits.
        var all = new Spyro2Edits();
        var levelEdits = all.For(Level);
        Check(all.IsEmpty, "json: no ground edits, empty");
        levelEdits.Terrain = edits;
        edits.Paint(0, 1, 1);
        edits.SetGround(1, 0, Spyro2Ground.LevelKind, 0);
        Check(!levelEdits.IsEmpty && !all.IsEmpty, "json: ground edits make the level edited");
        string json = all.ToJson();
        Check(json.Contains("\"terrain\"", StringComparison.Ordinal) && json.Contains("\"LevelKind\"", StringComparison.Ordinal), "json: ground edits are written (grounds by name)");
        var back = Spyro2Edits.FromJson(json).Find(Level.Index)?.Terrain;
        Check(back is not null && back.Vertices.Count == edits.Vertices.Count && back.Paints.Single().Texture == 1 && back.Grounds.Single().LevelKind == 0 &&
            back.Vertices.All(v => edits.Moved(v.Sector, v.Vertex) == v.Position), "json: ground edits read back");
        Check(!Spyro2Edits.FromJson("{\"levels\":[{\"level\":1}]}").Levels[0].IsEmpty == false, "json: a file without ground edits reads (unedited)");
        Refused(() => throw new InvalidDataException("x"), "x", "self-check");
        bool thrown = false;
        try { edits.SetGround(0, 0, Spyro2Ground.LevelKind, null); } catch (ArgumentOutOfRangeException) { thrown = true; }
        Check(thrown, "edits: a level kind needs its number");
    }

    private static void Moves()
    {
        byte[] entry = Entry(out int triangles);
        var map = Spyro2TerrainMap.FromEntry(Level, entry);
        // A seam corner raised by 21 (odd: stored at the nearest step of 2) moves both sectors, the collision and the far mesh.
        var edits = new Spyro2TerrainEdits();
        edits.MoveCorner(map, Spyro2TerrainMap.SurfaceId(Level, 0, 3), 2, V(208.4f, 64, OriginZ + 21));
        var r = Write(entry, edits);
        var file = File(r.Entry);
        var after = Spyro2TerrainMap.FromEntry(Level, r.Entry);
        Check(after.Position(0, 9) == V(208, 64, OriginZ + 22) && after.Position(1, 3) == V(208, 64, OriginZ + 22), "move: the seam corner moved in both sectors (x rounded, z to its step of 2)");
        Check(r.MovedVertices == 2 && Enumerable.Range(0, 25).Where(v => v != 9).All(v => after.Position(0, v) == map.Position(0, v)), "move: no other vertex moved");
        var col = file.Collision;
        Check(Enumerable.Range(0, col.Count).Count(i => { var t = col.Triangle(i); return t.A == V(208, 64, OriginZ + 22) || t.B == V(208, 64, OriginZ + 22) || t.C == V(208, 64, OriginZ + 22); }) == 6,
            "move: the six collision triangles cornered there followed (three in each sector)");
        Check(r.MovedTriangles == 6 && r.AddedTriangles == 0 && col.Count == triangles && r.CellsRebuilt && Filed(col), "move: triangles re-filed in the lookup, none added");
        Check(Enumerable.Range(0, col.Count).All(i => { var t = col.Triangle(i); return t.A.Z <= t.B.Z && t.A.Z <= t.C.Z; }), "move: every triangle stored lowest corner first");
        // Winding kept: a floor stays clockwise seen from above.
        Check(Enumerable.Range(0, col.Count).All(i => { var t = col.Triangle(i); return (t.B.X - t.A.X) * (t.C.Y - t.A.Y) - (t.B.Y - t.A.Y) * (t.C.X - t.A.X) < 0; }), "move: every floor keeps its winding");
        // The far mesh: its corner at (208, 16) stays; a far vertex at the moved place would move (sector 1's corner 0 is (208, 16)).
        Check(file.Sectors[1].Far(0) == V(208, 16, OriginZ), "move: far vertices off the moved ground stay");
        // Sphere: grown to hold the raised corner.
        var s0 = file.Sectors[0];
        Check(MathF.Sqrt(MathF.Pow(208 - s0.CentreX, 2) + MathF.Pow(64 - s0.CentreY, 2) + MathF.Pow(OriginZ + 22 - s0.CentreZ, 2)) <= s0.Radius, "move: the sector's bounding sphere holds the moved corner");
        // The reader sees the move, the rest of the entry is unchanged.
        var data = Spyro2LevelData.Parse(Level, r.Entry);
        Check(data.Sectors[0].NearFaces[3].Corners[2] == V(208, 64, OriginZ + 22), "move: the level reader sees the moved corner");
        var a = Spyro2LevelData.Subfile(entry, "x"); var b = Spyro2LevelData.Subfile(r.Entry, "x");
        Check(r.Entry.AsSpan(b[3].Offset, b[3].Size).SequenceEqual(entry.AsSpan(a[3].Offset, a[3].Size)) && r.Entry.AsSpan(a[0].Offset, a[0].Size).SequenceEqual(entry.AsSpan(a[0].Offset, a[0].Size)), "move: sub-files 0 and 3 unchanged");

        // Ground grown past its stored size: sub-files 2 and 3 move by whole sectors, the table and the model
        // registrations (entry offsets into sub-file 2) with them.
        edits = new Spyro2TerrainEdits();
        for (int f = 0; f < 16; f++) edits.SetGround(0, f, Spyro2Ground.Sink);
        for (int v = 0; v < 25; v++) edits.MoveVertex(0, v, map.Position(0, v) with { Z = OriginZ + (v % 2) * 1000 });
        r = Write(entry, edits);
        b = Spyro2LevelData.Subfile(r.Entry, "x");
        int shift = b[2].Offset - a[2].Offset;
        Check(shift > 0 && shift % 0x800 == 0 && b[1].Size == a[1].Size + shift && b[3].Offset == a[3].Offset + shift, $"grow: sub-files 2 and 3 moved {shift} bytes, whole sectors");
        Check(r.Entry.AsSpan(b[2].Offset, b[2].Size).SequenceEqual(entry.AsSpan(a[2].Offset, a[2].Size)) && r.Entry.AsSpan(b[3].Offset, b[3].Size).SequenceEqual(entry.AsSpan(a[3].Offset, a[3].Size)), "grow: sub-files 2 and 3 unchanged");
        var modelsBefore = Spyro2Models.Registered(entry); var modelsAfter = Spyro2Models.Registered(r.Entry);
        Check(modelsBefore.Count > 0 && modelsAfter.Count == modelsBefore.Count && modelsAfter.Zip(modelsBefore).All(p => p.First.Class == p.Second.Class && p.First.EntryOffset == p.Second.EntryOffset + shift), "grow: model registrations moved with sub-file 2");
        Check(Spyro2LevelData.Parse(Level, r.Entry).Objects.Count == 1, "grow: the level still reads");

        // A far vertex on the moved ground: sector 0's far corner (208, 208) follows its near corner.
        edits = new Spyro2TerrainEdits();
        edits.MoveCorner(map, Spyro2TerrainMap.SurfaceId(Level, 0, 15), 2, V(208, 208, OriginZ + 40));
        r = Write(entry, edits);
        file = File(r.Entry);
        Check(file.Sectors[0].Far(2) == V(208, 208, OriginZ + 40) && r.MovedFarVertices >= 1, "move: a far vertex at a moved corner moves with it");

        // Raised high: triangles taller than 255 units are cut into pieces numbered after the level's.
        edits = new Spyro2TerrainEdits();
        edits.MoveVertex(0, 12, V(112, 112, OriginZ + 600));
        r = Write(entry, edits);
        file = File(r.Entry);
        col = file.Collision;
        Check(r.AddedTriangles > 0 && col.Count == triangles + r.AddedTriangles && Filed(col), $"move: a 600-unit spike cuts its triangles into pieces ({r.AddedTriangles} added), all filed");
        Check(Spyro2TerrainWriter.CellLists(col).Any(c => c.Cell.Z == 2), "move: pieces reaching z 632 are filed in the third height cell");
        Check(Enumerable.Range(0, col.Count).Any(i => { var t = col.Triangle(i); return t.C.Z == OriginZ + 600 || t.B.Z == OriginZ + 600; }), "move: the spike's top is in the collision");
        Check(col.Kinds.Length == 4 && col.SectorBytes.Length == 10, "move: pieces of triangles without kind or sector bytes add none");

        // Lowered below the sector's origin: the origin moves down by whole steps, every other vertex keeps its place.
        edits = new Spyro2TerrainEdits();
        edits.MoveVertex(0, 0, V(16, 16, 5));
        r = Write(entry, edits);
        file = File(r.Entry);
        after = Spyro2TerrainMap.FromEntry(Level, r.Entry);
        Check(file.Sectors[0].OriginZ == 4 && r.ResizedSectors == 1 && after.Position(0, 0).Z == 4 && Enumerable.Range(1, 24).All(v => after.Position(0, v) == map.Position(0, v)), "move: origin moved down 28 (whole steps), others kept");
        // Moved past the left edge: origin x moves.
        edits = new Spyro2TerrainEdits();
        edits.MoveVertex(0, 0, V(3, 16, OriginZ));
        file = File(Write(entry, edits).Entry);
        Check(file.Sectors[0].OriginX == 3 && file.Sectors[0].Near(0) == V(3, 16, OriginZ) && file.Sectors[0].Near(24) == V(208, 208, OriginZ), "move: origin x moved for a corner left of it");

        // Refusals in the owner's words.
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(0, 24, V(16 + 2100, 208, OriginZ));
        Refused(() => Write(entry, edits), "within 2,047 units across", "refuse: a sector spread too wide");
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(0, 24, V(208, 208, OriginZ + 2100));
        Refused(() => Write(entry, edits), "units of height", "refuse: a sector too tall");
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(0, 24, V(208, 208, 20000));
        Refused(() => Write(entry, edits), "outside the level", "refuse: a corner outside the game's space");
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(5, 0, V(1, 1, 1));
        Refused(() => Write(entry, edits), "no ground sector 5", "refuse: an unknown sector");
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(0, 99, V(1, 1, 1));
        Refused(() => Write(entry, edits), "no corner 99", "refuse: an unknown vertex");
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(0, 12, V(112, 112, OriginZ + 30));
        Refused(() => Write(entry, edits, room: 0), "no memory left", "refuse: no memory room");
        Check(Write(entry, edits, room: 1_000_000).Entry.Length >= entry.Length, "memory: with room the same edit writes");
        // A move back to the release's place changes nothing.
        edits = new Spyro2TerrainEdits(); edits.MoveVertex(0, 12, map.Position(0, 12));
        r = Write(entry, edits);
        Check(r.Entry.AsSpan().SequenceEqual(entry) && r.MovedVertices == 0, "move: a corner put back where it was leaves the entry byte for byte");
    }

    private static void PaintsAndGround()
    {
        byte[] entry = Entry(out int triangles);
        var map = Spyro2TerrainMap.FromEntry(Level, entry);
        var file0 = File(entry);
        // Paint: texture 1 on sector 0's first face keeps its depth-bias bit.
        var edits = new Spyro2TerrainEdits();
        edits.Paint(0, 0, 1); edits.Paint(0, 1, 1);
        var r = Write(entry, edits);
        var file = File(r.Entry);
        Check(file.Sectors[0].NearFaces[0][12] == 0x81 && file.Sectors[0].NearFaces[1][12] == 0x01 && r.PaintedFaces == 2, "paint: texture set, depth-bias bit kept");
        Check(file.Sectors[0].NearFaces[0].AsSpan(8, 4).SequenceEqual(file0.Sectors[0].NearFaces[0].AsSpan(8, 4)) && file.Sectors[0].NearFaces[0][13] == 0x70, "paint: the face's other bytes kept");
        Check(Spyro2LevelData.Parse(Level, r.Entry).Sectors[0].NearFaces[0].Texture == 1, "paint: the reader sees it");
        edits = new Spyro2TerrainEdits(); edits.Paint(0, 0, 2);
        Refused(() => Write(entry, edits), "has 2 textures", "refuse: a texture the level lacks");
        edits = new Spyro2TerrainEdits(); edits.Paint(0, 40, 1);
        Refused(() => Write(entry, edits), "has no face 40", "refuse: an unknown face");

        // Water: the face's two triangles get the water bit; nothing else changes.
        edits = new Spyro2TerrainEdits(); edits.SetGround(0, 5, Spyro2Ground.Water);
        r = Write(entry, edits);
        var col = File(r.Entry).Collision;
        var on = Spyro2TerrainWriter.TrianglesOn(file0, 0, 5);
        Check(on.SequenceEqual([10, 11]), "ground: a face's collision triangles are found");
        Check(on.All(i => col.Triangle(i).Water) && Enumerable.Range(0, col.Count).Count(i => col.Triangle(i).Water) == 2 + 4 && r.GroundTriangles == 2, "ground: water on the face's triangles only (and the pond)");
        Check(col.Kinds.Length == 4 && !r.CellsRebuilt && col.Tree.SequenceEqual(file0.Collision.Tree), "ground: water needs no kind bytes and keeps the lookup");

        // Sink: the level's own sink kind (1); kind bytes are lengthened to the face's last triangle, 0xFF between.
        edits = new Spyro2TerrainEdits(); edits.SetGround(0, 5, Spyro2Ground.Sink);
        r = Write(entry, edits);
        file = File(r.Entry);
        col = file.Collision;
        Check(file.Kinds.Count == 5 && file.Kinds[1].Type == 0 && file.Kinds[1].Parameters.SequenceEqual([0, 0]) && file.Kinds.Zip(file0.Kinds).All(k => k.First.Type == k.Second.Type && k.First.Parameters.SequenceEqual(k.Second.Parameters)), "ground: the level's sink kind used, its kind list as it was");
        Check(col.Kinds.Length == 12 && col.KindByte(10) == 0xC1 && col.KindByte(11) == 0xC1 && Enumerable.Range(0, 10).All(i => col.KindByte(i) == 0xFF), "ground: kind bytes lengthened, the gap 0xFF as the game reads past them");
        Check(col.Count == triangles && col.SectorBytes.Length == 10 && r.MemoryGrowth > 0, "ground: no triangle renumbered");
        var data = Spyro2LevelData.Parse(Level, r.Entry);
        Check(data.GroundKinds.Count == 5 && data.Collision[10].Kind == 1 && data.Collision[9].Kind == 0x3F, "ground: the reader sees the kind");
        // Water after a sink takes the kind away again; a level kind of its own; solid.
        edits.SetGround(0, 5, Spyro2Ground.LevelKind, 0);
        col = File(Write(entry, edits).Entry).Collision;
        Check(col.KindByte(10) == 0xC0 && col.KindByte(11) == 0xC0 && File(Write(entry, edits).Entry).Kinds.Count == 5, "ground: the level's own kind 0");
        edits.SetGround(0, 0, Spyro2Ground.Hot);
        file = File(Write(entry, edits).Entry);
        Check(file.Kinds.Count == 5 && (file.Collision.KindByte(0) & 0x3F) == 2 && (file.Collision.KindByte(1) & 0x3F) == 2 && (file.Collision.KindByte(0) & 0xC0) == 0xC0, "ground: hot ground (kind 2) on triangles inside the kind bytes, their top bits kept");
        edits = new Spyro2TerrainEdits(); edits.SetGround(0, 0, Spyro2Ground.Solid);
        col = File(Write(entry, edits).Entry).Collision;
        Check(col.KindByte(0) == 0xFF && !col.Triangle(0).Water, "ground: solid");
        // Ice and a deadly sink are kinds too.
        edits = new Spyro2TerrainEdits(); edits.SetGround(0, 1, Spyro2Ground.Ice); edits.SetGround(0, 2, Spyro2Ground.DeadlySink);
        file = File(Write(entry, edits).Entry);
        Check((file.Collision.KindByte(2) & 0x3F) == 3 && (file.Collision.KindByte(3) & 0x3F) == 3 && (file.Collision.KindByte(4) & 0x3F) == 4 && (file.Collision.KindByte(5) & 0x3F) == 4, "ground: ice (kind 3) and a deadly sink (kind 4)");
        // A level without water or those kinds refuses them, in words.
        byte[] bareEntry = Entry(out _, grounds: false);
        foreach (var (ground, words) in new[] { (Spyro2Ground.Water, "has no water for Spyro to swim in"), (Spyro2Ground.Sink, "has no sinking ground"), (Spyro2Ground.DeadlySink, "has no deadly sinking ground"), (Spyro2Ground.Hot, "has no burning ground"), (Spyro2Ground.Ice, "has no ice") })
        {
            edits = new Spyro2TerrainEdits(); edits.SetGround(0, 5, ground);
            Refused(() => Write(bareEntry, edits), words, $"refuse: {ground} in a level made without it");
        }
        edits = new Spyro2TerrainEdits(); edits.SetGround(0, 5, Spyro2Ground.LevelKind, 0);
        Check((File(Write(bareEntry, edits).Entry).Collision.KindByte(10) & 0x3F) == 0, "ground: a level's own kind is always allowed");
        // Refusals.
        edits = new Spyro2TerrainEdits(); edits.SetGround(1, 3, Spyro2Ground.Water);
        Refused(() => Write(entry, edits), "scenery Spyro never stands on", "refuse: ground on a face without collision");
        edits = new Spyro2TerrainEdits(); edits.SetGround(0, 0, Spyro2Ground.LevelKind, 5);
        Refused(() => Write(entry, edits), "ground kinds of its own", "refuse: a level kind it does not have");
        // A ground change on a moved face: decided on the release's ground, applied to the moved triangles.
        edits = new Spyro2TerrainEdits(); edits.MoveSurface(map, Spyro2TerrainMap.SurfaceId(Level, 0, 5), V(0, 0, 40)); edits.SetGround(0, 5, Spyro2Ground.Water);
        r = Write(entry, edits);
        col = File(r.Entry).Collision;
        Check(col.Triangle(10).Water && col.Triangle(10).A.Z == OriginZ + 40 && col.Triangle(11).Water, "ground: water on a raised face's raised triangles");
    }

    private static void NewGroundExit()
    {
        var entry = Entry(out _);
        var logic = Spyro2LevelData.Subfile(entry, Level.Name)[3];
        int actor = logic.Offset + Spyro2LevelData.Parse(Level, entry).ObjectBlockOffset + 8;
        BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(actor + 0x36), Spyro2RewardGround.ExitClass);
        entry[actor + 0x50] = 255;

        static AuthoredSurface Platform(int x, int y, int z, int size) => new(Guid.NewGuid().ToString("N"),
            [new(x,y,z), new(x+size,y,z), new(x+size,y+size,z), new(x,y+size,z)], new(96,144,112), null);
        var origin = new Vector3f(208, 208, 160);
        var detached = new Vector3f(2176, 2176, 432);
        void PutExit(Vector3f at)
        {
            foreach (var (offset, coordinate) in new[] { (0x0C, at.X), (0x10, at.Y), (0x14, at.Z) })
                BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(actor + offset), (int)(16 * coordinate));
        }
        PutExit(detached);
        var scene = SceneDocument.New("Separate exit roof") with
        {
            Spawn = origin,
            Surfaces = [Platform(64,64,128,704), Platform(2048,2048,432,256)],
        };
        var ground = Spyro2TerrainCompiler.Compile(Level, entry, scene, new() { OwnPictures = false }, memoryRoom: null);
        var edits = new Spyro2Edits().For(Level);
        ground.ApplyTo(edits);
        var move = edits.Change(0);
        var generatedPosition = move.Position;
        Check(generatedPosition.HasValue && generatedPosition.Value != detached && move.PlacesFollow == true,
            "the terrain compiler saves the fitted exit on the new ground");
        move.Position = detached;
        move.PlacesFollow = true;
        var result = Spyro2LevelData.Parse(Level, Spyro2LevelWriter.Apply(Level, entry, edits, null).Entry);
        var floor = Spyro2ScatterFloor.From(result);
        var walk = floor.Walk(result.Start);
        Check(floor.Under(detached, 30, 40) is { } isolated && !walk.ContainsKey(isolated), "the saved exit roof is disconnected");
        Check(floor.Under(result.Objects[0].Position, 30, 40) is { } connected && walk.ContainsKey(connected),
            "an old terrain-generated exit is moved onto the playable walk");
        Check(result.Objects[0].Position == generatedPosition, "new ground and the writer agree about the exit");
        Check(move.Position == detached && result.Objects[0].Class == Spyro2RewardGround.ExitClass,
            "fitting the exit preserves the saved edits and the native exit actor");

        move.PlacesFollow = false;
        var explicitMove = Spyro2LevelData.Parse(Level, Spyro2LevelWriter.Apply(Level, entry, edits, null).Entry);
        Check(explicitMove.Objects[0].Position == detached, "the writer respects an explicit exit position");
        edits.Objects.Clear();
        var retained = Spyro2LevelData.Parse(Level, Spyro2LevelWriter.Apply(Level, entry, edits, null).Entry);
        Check(retained.Objects[0].Position == result.Objects[0].Position, "the writer also fits the original exit if the new ground kept it");

        PutExit(new(896, 192, 128));
        var lava = scene with { Surfaces = [Platform(64,64,128,704), Platform(768,64,128,256) with { Kind = AuthoredSurfaceKind.Lava }] };
        var besideLava = Spyro2TerrainCompiler.Compile(Level, entry, lava, new() { OwnPictures = false }, memoryRoom: null);
        var chosen = besideLava.Moved.Single(m => m.Index == 0).To;
        Check(chosen.X < 768, "the compiler sees the flagged lava triangles and fits the exit on dry ground");
    }

    private static void Integration()
    {
        byte[] entry = Entry(out _);
        var map = Spyro2TerrainMap.FromEntry(Level, entry);
        // Through the level writer: ground only, then ground and an object move together.
        var levelEdits = new Spyro2LevelEdits { Level = Level.Index, LevelName = Level.Name, Terrain = new Spyro2TerrainEdits() };
        levelEdits.Terrain.MoveSurface(map, Spyro2TerrainMap.SurfaceId(Level, 0, 5), V(0, 0, 20));
        var w = Spyro2LevelWriter.Apply(Level, entry, levelEdits, 1_000_000);
        var data = Spyro2LevelData.Parse(Level, w.Entry);
        Check(data.Sectors[0].NearFaces[5].Corners.All(c => c.Z == OriginZ + 20) && data.Objects[0].Position == new Vector3f(100, 106.25f, 50), "level writer: ground written, objects as they were");
        var subs = Spyro2LevelData.Subfile(w.Entry, "x");
        Check(subs[3].Offset + subs[3].Size == w.Entry.Length && subs[2].Offset == subs[1].Offset + subs[1].Size, "level writer: sub-files laid out in order, the object file last");
        levelEdits.Move(0, new Vector3f(64, 64, OriginZ + 40));
        w = Spyro2LevelWriter.Apply(Level, entry, levelEdits, 1_000_000);
        data = Spyro2LevelData.Parse(Level, w.Entry);
        Check(data.Sectors[0].NearFaces[5].Corners.All(c => c.Z == OriginZ + 20) && data.Objects[0].Position == new Vector3f(64, 64, OriginZ + 40), "level writer: ground and an object move together");
        levelEdits.Terrain.RestoreAll();
        levelEdits.Restore(0);
        Check(levelEdits.IsEmpty, "level edits: empty again");
        w = Spyro2LevelWriter.Apply(Level, entry, levelEdits, 1_000_000);
        Check(w.Entry.AsSpan().SequenceEqual(entry), "level writer: no edits, the entry byte for byte");
        // Memory: a ground change's growth counts against the level's room.
        levelEdits.Terrain.SetGround(0, 5, Spyro2Ground.Sink);
        Refused(() => Spyro2LevelWriter.Apply(Level, entry, levelEdits, 4), "no memory left", "level writer: ground growth past the room refused");
    }
}
