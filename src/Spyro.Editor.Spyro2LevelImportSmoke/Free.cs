using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Text;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>New Level from Spyro 2 on synthetic Spyro 2 level entries (no disc): names, ground kinds, the moving ranges,
/// a whole import (faces, Spyro 2's collision: drawn-only faces, undrawn walls and their winding, a flat half of a quad,
/// water, lava, deadly sinking ground, unmapped kinds, the moving and the water-bit sliver left out; pictures, sky, gem
/// places, the start exactly where Spyro 2 starts, identities shared with the Spyro 2 tab's view, lifting), a start in a
/// trench with a landing pad, none on a ledge over a drop, a level cut in halves, and refusals (too many faces, no floor
/// to start on).</summary>
static class Free
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }

    public static int Run()
    {
        Names();
        Kinds();
        Moving();
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-import-free-" + Guid.NewGuid().ToString("N"));
        try
        {
            Whole(folder).GetAwaiter().GetResult();
            Trench(folder).GetAwaiter().GetResult();
            Ledge(folder).GetAwaiter().GetResult();
            Lake(folder).GetAwaiter().GetResult();
            Pool();
            Halves(folder).GetAwaiter().GetResult();
            Refusals(folder).GetAwaiter().GetResult();
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        Console.WriteLine($"SPYRO2_IMPORT_FREE_OK checks={checks}");
        return 0;
    }

    static void Names()
    {
        Check(Spyro2Levels.All.All(l => TextTargetCatalog.IsSafeReplacement(Spyro2LevelImport.SpyroName(l), 19) &&
            TextTargetCatalog.IsSafeReplacement(Spyro2LevelImport.SpyroName(l, Spyro2LevelPart.OtherHalf), 19)), "every name (and every second half's) is a safe Spyro the Dragon level name");
        var crush = Spyro2Levels.Find("Crush's Dungeon");
        Check(Spyro2LevelImport.SpyroName(crush) == "CRUSH'S DUNGEON" && Spyro2LevelImport.SpyroName(Spyro2Levels.Find("Summer Forest"), Spyro2LevelPart.OtherHalf) == "SUMMER FOREST TWO" &&
            Spyro2LevelImport.SpyroName(Spyro2Levels.Find("Summer Forest"), Spyro2LevelPart.StartHalf) == "SUMMER FOREST", "names");
        Check(Spyro2LevelImport.Slug(crush) == "spyro2-crush-s-dungeon", "picture folder");
        Check(Spyro2LevelImport.Note(Spyro2Levels.Find("Ocean Speedway"))!.Contains("flying course") && Spyro2LevelImport.Note(crush)!.Contains("boss") &&
            Spyro2LevelImport.Note(Spyro2Levels.Find("Glimmer")) == null && Spyro2LevelImport.Note(Spyro2Levels.Find("Summer Forest"))!.Contains("two halves"), "notes for speedways, bosses and big homeworlds");
        Check(Spyro2LevelImport.TooBigWhole.Contains("summer forest") && Spyro2LevelImport.TooBigWhole.Contains("Autumn Plains") && !Spyro2LevelImport.TooBigWhole.Contains("Glimmer"), "the levels that come in halves");
    }

    static void Kinds()
    {
        Check(Spyro2LevelImport.Map(new(0, [0, 0]), null) == AuthoredSurfaceKind.Water && Spyro2LevelImport.Map(new(0, [1, 0]), null) == AuthoredSurfaceKind.DeadlyWater, "sinking ground is Spyro the Dragon's hazard record (its deadly one kills)");
        Check(Spyro2LevelImport.Map(new(1, [0]), (200, 80, 20)) == AuthoredSurfaceKind.Lava && Spyro2LevelImport.Map(new(1, [0]), (40, 160, 40)) == AuthoredSurfaceKind.Ooze &&
            Spyro2LevelImport.Map(new(1, [0]), (200, 80, 20), hotIsDeadly: true) == AuthoredSurfaceKind.DeadlyLava, "burning ground hurts as in Spyro 2 (lava, or ooze when green), deadly when asked");
        Check(new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10 }.All(t => Spyro2LevelImport.Map(new(t, [0]), null) == null), "Spyro 2's other kinds have no equivalent (speedway ground is no supercharge)");
        Check(Spyro2LevelImport.GroundLabel(new(6, [1])) == null && Spyro2LevelImport.GroundLabel(new(4, []))!.Contains("icy") && Spyro2LevelImport.GroundLabel(new(7, [0])) == "Spyro 2's type 7",
            "doorways are not reported; others by their Spyro 2 words or number");
    }

    static void Moving()
    {
        byte[] ranges = new byte[16 + 8];
        BinaryPrimitives.WriteInt32LittleEndian(ranges, 2);
        BinaryPrimitives.WriteUInt16LittleEndian(ranges.AsSpan(16), 3); BinaryPrimitives.WriteUInt16LittleEndian(ranges.AsSpan(18), 10);
        BinaryPrimitives.WriteUInt16LittleEndian(ranges.AsSpan(20), 1); BinaryPrimitives.WriteUInt16LittleEndian(ranges.AsSpan(22), 40);
        Check(Spyro2LevelImport.MovingTriangles(ranges).Order().SequenceEqual([10, 11, 12, 40]) && Spyro2LevelImport.MovingTriangles((byte[]?)null).Count == 0,
            "moving ranges: (count, first) pairs after a count word and 12 bytes");
    }

    static readonly YearOfTheDragonLevelImport.Carrier[] Carriers = [.. Enumerable.Range(1, 8).Select(i => new YearOfTheDragonLevelImport.Carrier(10, i, 100))];
    static Spyro2LevelImportOptions Options(string folder) => new() { PictureFolder = folder, CheckTextureMemory = false, TextureMemoryReserve = 0 };

    static async Task Whole(string folder)
    {
        var level = Spyro2Levels.Find("Glimmer");
        byte[] entry = Synthetic.Entry(trench: false);
        var data = Spyro2LevelData.Parse(level, entry);
        var result = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder), moving: [Synthetic.MovingIndex]);
        var scene = result.Scene; var r = result.Report;
        int faces = Synthetic.Columns * Synthetic.Rows + 2;   // the floor's tiles, a leaf and a quad with a flat half
        Check(r.Faces == faces && scene.Surfaces.Count == faces && r.Game == "Spyro 2" && r.Lines()[1].Contains("in Spyro 2"), "every tile, the leaf and the odd quad are faces; the report names Spyro 2");
        Check(scene.Name == "GLIMMER" && scene.ViewOnlyGame == null, "a Spyro the Dragon scene named for the level");
        var leaf = scene.Surfaces.Single(s => s.Vertices.All(v => v.Z == Synthetic.Floor + 200));
        Check(leaf.NoCollision && r.DrawnOnlyFaces == 2, "a face Spyro 2 has no collision for is drawn only (the leaf), as is the quad with a flat half");
        var odd = scene.Surfaces.Single(s => s.Vertices.Length == 4 && s.Vertices[3].X == s.Vertices[0].X + 48);
        Check(odd.NoCollision, "the quad whose second half has no area gives no collision of its own");
        var undrawn = scene.CollisionFaces ?? [];
        Check(r.UndrawnCollisionFaces == 3 && undrawn.Count == 3, "undrawn collision: the two invisible wall triangles and the odd quad's solid half (not the moving one, not the sliver)");
        var wall = Synthetic.WallTriangle;
        Check(undrawn.Any(f => f.Vertices.SequenceEqual([wall.A, wall.C, wall.B]) && f.Kind == null), "an invisible wall keeps Spyro 2's solid side (its corners given the other way round)");
        Check(undrawn.Any(f => f.Vertices.Length == 3 && f.Vertices.SequenceEqual(odd.Vertices[..3])), "the odd quad's solid half is undrawn collision");
        Check(!undrawn.Any(f => f.Vertices.Any(v => v.Z >= 5000)), "the moving triangle is left out");
        // Fill In's floor map sees the undrawn floor (the odd quad's solid half; its drawn face has no collision).
        var grid = new LevelFill.FloorGrid(scene);
        Check(grid.Floors(odd.Vertices[0].X + 70, odd.Vertices[0].Y + 20).Any(f => f.Plain && Math.Abs(f.Z - (Synthetic.Floor + 40)) < 1) &&
            !grid.Floors(leaf.Vertices[0].X + 40, leaf.Vertices[0].Y + 40).Any(f => f.Z > Synthetic.Floor + 100), "Fill In stands things on undrawn floors, never on a drawn-only leaf");
        Check(scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.SwimWater) == 1 && scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.Lava) == 1 &&
            scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.DeadlyWater) == 1 && scene.Surfaces.Count(s => s.Kind != null) == 3 &&
            Spyro.Editor.Core.Exporting.NativeSwimming.Applies(scene), "swimmable water is swim water (Spyro swims, as in Spyro 2); lava hurts; deadly sinking ground kills");
        Check(r.Warnings.Any(w => w.Contains("Spyro 2's icy (type 4)")) && !r.Warnings.Any(w => w.Contains("doorway")), "ice is reported as solid ground");
        Check(r.Warnings.Any(w => w.Contains("see-through")) && r.KeptTextures == 4 && result.Materials.All(m => File.Exists(m.Image)) &&
            result.Materials.All(m => Path.GetFileName(m.Image!).StartsWith("spyro2-glimmer-", StringComparison.Ordinal)), "pictures of the four textures, the Spyro 2 tab's file names");
        Check(scene.SkyColor == new ColorRgba(0x10, 0x20, 0x30) && scene.GemSpots is { Count: 2 }, "Spyro 2's sky colour; its gems' places");
        Check(scene.Spawn == new Vector3f(Synthetic.StartX, Synthetic.StartY, Synthetic.Floor + 32) && scene.Heading == Synthetic.Heading && r.SpawnSource.Contains("as it is"),
            "Spyro starts exactly where he starts in Spyro 2, facing the same way");
        NativeAuthoredSpawn.RequirePortalArrivalSupported(scene);
        Check(r.TerrainBytes > 0 && r.NativeSectors <= 127, "compiled as Create BIN compiles it");
        Check(scene.SourceGame == "Spyro 2" && r.SwimOnlyPlaces.Count == 0 && r.Swimming.Single().StartsWith("everything Spyro walks to"), "nothing here needs swimming");
        // The faces are the ones the Spyro 2 tab shows (the same identities).
        var view = await Spyro2Scene.BuildAsync(data, Path.Combine(folder, "view"));
        Check(scene.Surfaces.Select(s => s.Id).Order().SequenceEqual(view.Scene.Surfaces.Select(s => s.Id).Order()), "face identities are the Spyro 2 tab's");
        var again = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder), moving: [Synthetic.MovingIndex]);
        Check(again.Scene.Surfaces.Select(s => s.Id).SequenceEqual(scene.Surfaces.Select(s => s.Id)) && again.Scene.Spawn == scene.Spawn, "the same import gives the same level");
        // Applied to a blank level: the undrawn collision comes along.
        var blank = SceneDocument.New("STONE HILL");
        var applied = result.ApplyTo(blank);
        Check(applied.CollisionFaces?.Count == 3 && applied.Surfaces.Count == faces && applied.Name == "GLIMMER" && applied.Id == blank.Id, "applied to a blank level with its undrawn collision");
        // Without Spyro 2's collision: every face solid, no undrawn collision but the odd quad's half.
        var plain = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder) with { CollisionAsInSpyro2 = false });
        Check(plain.Scene.Surfaces.Count(s => s.NoCollision) == 1 && plain.Scene.CollisionFaces?.Count == 1 && plain.Report.UndrawnCollisionFaces == 1, "Spyro 2's collision can be left aside (every face solid)");
        // Water kept solid, lava deadly.
        var options = Options(folder) with { WaterCostsALife = false, HotGroundIsDeadly = true };
        var other = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, options);
        Check(other.Scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.Water) == 0 && other.Scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.DeadlyLava) == 1, "the water and lava choices");
        // Lifted above a replaced level's kill height, undrawn collision too.
        var lifted = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder), killHeight: 1200, moving: [Synthetic.MovingIndex]);
        float lift = lifted.Report.Lift;
        Check(lift == 1200 + 64 - Synthetic.Floor && lifted.Scene.Spawn.Z == scene.Spawn.Z + lift && lifted.Scene.CollisionFaces!.Min(f => f.Vertices.Min(v => v.Z)) == undrawn.Min(f => f.Vertices.Min(v => v.Z)) + lift,
            "lifted above the replaced level's kill height with its collision");
    }

    static async Task Trench(string folder)
    {
        var data = Spyro2LevelData.Parse(Spyro2Levels.Find("Glimmer"), Synthetic.Entry(trench: true));
        var r = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder));
        var pad = r.Scene.CollisionFaces!.Where(f => f.Vertices.Length == 4).ToList();
        Check(r.Scene.Spawn == new Vector3f(Synthetic.TrenchX, Synthetic.TrenchY, Synthetic.Floor - 100 + 32) && r.Report.SpawnSource.Contains("landing pad"),
            "a start in a trench narrower than a doorway arrival needs keeps its place");
        Check(pad.Count == 1 && pad[0].Vertices.All(v => v.Z == Synthetic.Floor - 102) && pad[0].Vertices.Max(v => v.X) - pad[0].Vertices.Min(v => v.X) == 2 * Spyro2LevelImport.PadHalf,
            "with an undrawn landing pad 2 units under the trench floor");
        NativeAuthoredSpawn.RequirePortalArrivalSupported(r.Scene);
    }

    static async Task Ledge(string folder)
    {
        // A start on a ledge 192 wide with the ground 100 below all round: a pad there would make a floor over the drop.
        var data = Spyro2LevelData.Parse(Spyro2Levels.Find("Glimmer"), Synthetic.Entry(trench: false, ledge: true));
        var r = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder));
        // Not on the ledge with a pad at its height: down on the ground beside it (any pad there lies under that ground).
        Check(r.Scene.Spawn.Z == Synthetic.Floor - 100 + 32 && r.Report.SpawnSource.Contains("units from") &&
            (r.Scene.CollisionFaces ?? []).Where(f => f.Vertices.Length == 4).All(f => f.Vertices.All(v => v.Z <= Synthetic.Floor - 100 - 2)),
            "no landing pad over a drop more than 90 units deep: the start moves down to the nearest floor that takes the arrival");
        NativeAuthoredSpawn.RequirePortalArrivalSupported(r.Scene);
    }

    static async Task Lake(string folder)
    {
        // An island beyond a lake 576 units wide (wider than a glide): Spyro 2's Spyro swims there; here it is out of reach.
        var data = Spyro2LevelData.Parse(Spyro2Levels.Find("Glimmer"), Synthetic.Entry(trench: false, lake: true));
        var r = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder));
        var places = r.Report.SwimOnlyPlaces;
        float islandX = Synthetic.OriginX + 10 * Synthetic.Tile;
        Check(r.Scene.SourceGame == "Spyro 2", "the level records the game it came from");
        Check(places.Count == 1 && places[0].Centre.X > islandX && places[0].Area >= 2 * 8 * Synthetic.Tile * Synthetic.Tile && places[0].Area <= 2 * 8 * Synthetic.Tile * Synthetic.Tile + 8 * 1024,
            "the island across the lake (and the odd quad's floor beside it) is the one place only swimming reaches, with its size");
        Check(r.Report.SwimOnlyGemPlaces == 1 && r.Scene.GemSpots!.Count == 1 && r.Scene.GemSpots[0].X < islandX, "the island's gem place is left out");
        Check(r.Report.Swimming.Count >= 2 && r.Report.Swimming[0].Contains("Fill In puts nothing there") && r.Report.Lines().Any(l => l.StartsWith("swimming: reached only by swimming")),
            "the swimming report in plain words");
        var plan = LevelFill.Make(r.Scene, dragons: 3, thiefRoutes: [8], exit: true, gemTotal: 100);
        Check(plan.Dragons.Count > 0 && plan.Dragons.All(d => d.Position.X < islandX - 300) && plan.Exit is { } exit && exit.Position.X < islandX - 300 &&
            plan.Thieves.All(t => t.Position.X < islandX - 300) && plan.Gems.All(g => g.Position.X < islandX - 300), "Fill In puts dragons, the egg thief, Return Home and gems on this side of the lake");
        var applied = r.ApplyTo(SceneDocument.New("STONE HILL"));
        Check(applied.SourceGame == "Spyro 2" && SceneDocument.Read(Save(applied, folder)).SourceGame == "Spyro 2", "the game it came from is kept on the level and in its file");
    }

    static string Save(SceneDocument scene, string folder)
    {
        string path = Path.Combine(folder, "saved.scene.json");
        File.WriteAllBytes(path, scene.Serialize());
        return path;
    }

    /// <summary>A floor 100 units under a water surface: walked as before in the editor's own levels, out of reach in a
    /// level from Spyro 2 (unless swimming).</summary>
    static void Pool()
    {
        AuthoredSurface Quad(float x, float y, float z, AuthoredSurfaceKind? kind = null) =>
            new(Guid.NewGuid().ToString("N"), [new(x, y, z), new(x + 400, y, z), new(x + 400, y + 400, z), new(x, y + 400, z)], new(128, 128, 128), null) { Kind = kind };
        var own = SceneDocument.New("POOL") with
        {
            Spawn = new(1200, 1200, 1032),
            Surfaces = [Quad(1000, 1000, 1000), Quad(1400, 1000, 900), Quad(1400, 1000, 1000, AuthoredSurfaceKind.Water)],
        };
        bool Reaches(SceneDocument scene, bool swim) => new LevelFill.FloorGrid(scene).Walk(scene.Spawn, swim: swim).Keys.Any(p => p.X * LevelFill.Cell > 1450);
        var ownGrid = new LevelFill.FloorGrid(own);
        Check(ownGrid.Walk(own.Spawn).Keys.Any(p => p.X * LevelFill.Cell > 1450 && ownGrid.Point(p).Z < 950), "a level of this game walks along a pool's bottom as before");
        // A level from Spyro 2 marks its pool as swim water (only swim water is swum: NativeSwimming, LevelFill.FloorGrid).
        var imported = own with { SourceGame = "Spyro 2", Surfaces = [Quad(1000, 1000, 1000), Quad(1400, 1000, 900), Quad(1400, 1000, 1000, AuthoredSurfaceKind.SwimWater)] };
        Check(!Reaches(imported, false) && Reaches(imported, true), "a level from Spyro 2 keeps out of the pool unless swimming");
    }

    static async Task Halves(string folder)
    {
        var level = Spyro2Levels.Find("Glimmer");
        var data = Spyro2LevelData.Parse(level, Synthetic.Entry(trench: false));
        var first = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder) with { Part = Spyro2LevelPart.StartHalf });
        var second = await Spyro2LevelImport.BuildAsync(data, null, Carriers, null, Options(folder) with { Part = Spyro2LevelPart.OtherHalf });
        int faces = Synthetic.Columns * Synthetic.Rows + 2;
        Check(first.Report.Faces + second.Report.Faces == faces && Math.Abs(first.Report.Faces - second.Report.Faces) <= Synthetic.Rows + 2, "the halves share the faces, about half each");
        Check(first.Scene.Surfaces.Select(s => s.Id).Intersect(second.Scene.Surfaces.Select(s => s.Id)).Count() == 0, "no face in both halves");
        Check(first.Scene.Spawn == new Vector3f(Synthetic.StartX, Synthetic.StartY, Synthetic.Floor + 32) && first.Report.Part == "the half where it begins", "the first half starts where Spyro 2 starts");
        Check(second.Scene.Name == "GLIMMER TWO" && second.Report.SpawnSource.Contains("where the first half ends") && second.Scene.Spawn.X > first.Scene.Surfaces.Max(s => s.Vertices.Max(v => v.X)) - 400,
            "the other half starts where the first ends");
        Check(first.Scene.GemSpots!.Count + second.Scene.GemSpots!.Count == 2, "each gem place goes with its half");
        Check(second.Report.Lines()[0].Contains("(the other half)"), "the report says which half");
    }

    static async Task Refusals(string folder)
    {
        var level = Spyro2Levels.Find("Glimmer");
        bool refused = false;
        try { await Spyro2LevelImport.BuildAsync(Spyro2LevelData.Parse(level, Synthetic.Entry(trench: false, tiny: 7200)), null, Carriers, null, Options(folder)); }
        catch (Spyro2LevelImportException e) { refused = e.Message.Contains("7,167") && e.Message.Contains("two halves"); }
        Check(refused, "a level with more faces than a Spyro the Dragon level holds is refused whole, with halves offered");
        refused = false;
        try { await Spyro2LevelImport.BuildAsync(Spyro2LevelData.Parse(level, Synthetic.Entry(trench: false, allWater: true)), null, Carriers, null, Options(folder)); }
        catch (YearOfTheDragonImportException e) { refused = e is Spyro2LevelImportException && e.Message.Contains("no floor near Spyro 2's start"); }
        Check(refused, "a level with no floor to start on is refused in Spyro 2's words, as an import refusal the editor catches");
    }
}

/// <summary>A synthetic Spyro 2 level entry: a floor of 96-unit tiles (one sector each) with a water tile, a lava tile, an
/// icy tile and a deadly sinking tile; a leaf face with no collision; a quad whose second half has no area; an invisible
/// wall; a moving triangle; a water-bit sliver; four textures (one see-through); a sky colour; Spyro's start; two gems.</summary>
static class Synthetic
{
    public const int OriginX = 1000, OriginY = 1000, Floor = 1000, Tile = 96, Columns = 12, Rows = 8, Heading = 32;
    public const int StartX = OriginX + 3 * Tile + 48, StartY = OriginY + 4 * Tile + 48;
    /// <summary>The trench: columns 5-6, rows 2-5, 100 units deep; its start in the middle.</summary>
    public const int TrenchX = OriginX + 6 * Tile, TrenchY = OriginY + 4 * Tile;
    public static int MovingIndex { get; private set; }
    public static (Vector3f A, Vector3f B, Vector3f C) WallTriangle => (new(OriginX + Columns * Tile, OriginY + 2 * Tile, Floor), new(OriginX + Columns * Tile, OriginY + 3 * Tile, Floor), new(OriginX + Columns * Tile, OriginY + 2 * Tile, Floor + 150));

    static void W32(List<byte> b, int v) { Span<byte> t = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(t, v); b.AddRange(t.ToArray()); }
    static void W16(List<byte> b, int v) { b.Add((byte)v); b.Add((byte)(v >> 8)); }
    static byte[] Block(List<byte> body) { List<byte> b = []; W32(b, 4 + body.Count); b.AddRange(body); return [.. b]; }

    sealed record Face(int[] V, int Texture, int Flags = 0);
    sealed record Sector(List<(int X, int Y, int Z)> V, List<Face> Faces, (byte R, byte G, byte B) Colour);
    record struct Tri((int X, int Y, int Z) A, (int X, int Y, int Z) B, (int X, int Y, int Z) C, int Kind, bool Water);

    /// <summary><paramref name="tiny"/>: instead, that many tiny faces (a level too big); <paramref name="allWater"/>: every
    /// tile swimmable water (nowhere to start).</summary>
    public static byte[] Entry(bool trench, int tiny = 0, bool allWater = false, bool ledge = false, bool lake = false)
    {
        // Sub-file 0: texture memory, page x 512 (8-bit); palette row 500. Texture t's texels are index t.
        byte[] vram = new byte[0x80000];
        void Px(int x, int y, ushort c) => BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(2 * (y * 512 + x - 512)), c);
        ushort[] colours = [(ushort)(4 | 20 << 5 | 4 << 10), (ushort)(16 | 16 << 5 | 16 << 10), (ushort)(4 | 8 << 5 | 28 << 10), (ushort)(28 | 8 << 5 | 2 << 10)];
        for (int t = 0; t < 4; t++)
        {
            Px(512 + t, 500, colours[t]);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 16; x++) Px(512 + t * 16 + x, y, (ushort)(t | t << 8));
        }
        List<byte> textures = []; W32(textures, 4);
        for (int t = 0; t < 4; t++)
            for (int k = 0; k < 6; k++)
            {
                int u = t * 32;
                textures.Add((byte)u); textures.Add(0); W16(textures, 500 << 6 | 32); textures.Add((byte)(u + 31)); textures.Add(31); textures.Add(0x88); textures.Add((byte)(t == 2 ? 0x80 : 0));
            }

        // Sectors and collision.
        List<Sector> sectors = [];
        List<Tri> tris = [];
        int Z(int c, int r) => ledge ? (c is 5 or 6 && r is >= 2 and <= 5 ? Floor : Floor - 100) : trench && c is 5 or 6 && r is >= 2 and <= 5 ? Floor - 100 : Floor;
        if (tiny > 0)
        {
            // Sectors of 14 x 15 tiny quads (240 corners each).
            for (int s = 0; s * 210 < tiny; s++)
            {
                var v = new List<(int, int, int)>(); var faces = new List<Face>();
                for (int j = 0; j <= 15; j++) for (int i = 0; i <= 14; i++) v.Add((i * 4, j * 4, 0));
                for (int j = 0; j < 15; j++) for (int i = 0; i < 14; i++) faces.Add(new([j * 15 + i, j * 15 + i + 1, (j + 1) * 15 + i + 1, (j + 1) * 15 + i], 0));
                sectors.Add(new(v, faces, (128, 128, 128)));
            }
            tris.Add(new((OriginX, OriginY, Floor), (OriginX, OriginY + 4, Floor), (OriginX + 4, OriginY + 4, Floor), 0x3F, false));
        }
        else
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    int x = OriginX + c * Tile, y = OriginY + r * Tile, z = Z(c, r);
                    // Row 0: water, lava (drawn red), ice, deadly sinking ground; the rest grass and stone.
                    int kind = r == 0 && c is >= 1 and <= 3 ? c - 1 : 0x3F;
                    bool water = allWater || r == 0 && c == 0 || lake && c is >= 4 and <= 9;
                    int texture = water ? 2 : kind == 0 ? 3 : (c + r) % 2;
                    sectors.Add(new([(x, y, z), (x + Tile, y, z), (x + Tile, y + Tile, z), (x, y + Tile, z)], [new([0, 1, 2, 3], texture)], (128, 128, 128)));
                    // Spyro 2's floors: clockwise seen from above.
                    tris.Add(new((x, y, z), (x, y + Tile, z), (x + Tile, y + Tile, z), kind, water));
                    tris.Add(new((x, y, z), (x + Tile, y + Tile, z), (x + Tile, y, z), kind, water));
                }
        if (tiny == 0)
        {
            // A leaf over the floor's far corner (no collision), and a quad with a flat second half (its first half solid).
            int lx = OriginX + 11 * Tile, ly = OriginY + 7 * Tile;
            sectors.Add(new([(lx, ly, Floor + 200), (lx + 80, ly, Floor + 200), (lx + 80, ly + 80, Floor + 200), (lx, ly + 80, Floor + 200)], [new([0, 1, 2, 3], 0, 0x08)], (90, 160, 90)));
            int qx = OriginX + 9 * Tile, qy = OriginY + 7 * Tile;
            sectors.Add(new([(qx, qy, Floor + 40), (qx + 96, qy, Floor + 40), (qx + 96, qy + 96, Floor + 40), (qx + 48, qy + 48, Floor + 40)], [new([0, 1, 2, 3], 1)], (128, 128, 128)));
            tris.Add(new((qx, qy, Floor + 40), (qx + 96, qy + 96, Floor + 40), (qx + 96, qy, Floor + 40), 0x3F, false));
            // An invisible wall on the floor's east edge (two triangles), a moving triangle, a water-bit sliver.
            var w = WallTriangle;
            (int, int, int) P(Vector3f v) => ((int)v.X, (int)v.Y, (int)v.Z);
            tris.Add(new(P(w.A), P(w.B), P(w.C), 0x3F, false));
            tris.Add(new(P(w.B), (OriginX + Columns * Tile, OriginY + 3 * Tile, Floor + 150), P(w.C), 0x3F, false));
            MovingIndex = tris.Count;
            tris.Add(new((OriginX + 100, OriginY + 100, 5000), (OriginX + 100, OriginY + 200, 5000), (OriginX + 200, OriginY + 200, 5000), 0x3F, false));
            tris.Add(new((OriginX + 200, OriginY + 200, Floor), (OriginX + 209, OriginY + 228, Floor + 160), (OriginX + 209, OriginY + 228, Floor + 64), 0x3F, true));
        }

        // Sector block: header length 4, count, offsets from the block's second word.
        List<byte[]> bodies = [.. sectors.Select(SectorBytes)];
        List<byte> list = []; W32(list, 4); W32(list, bodies.Count);
        int cursor = 8 + 4 * bodies.Count;
        foreach (var b in bodies) { W32(list, cursor); cursor += b.Length; }
        foreach (var b in bodies) list.AddRange(b);

        // Ground kinds: 0 burning (0), 1 icy, 2 deadly sinking (1, 0).
        List<byte> kinds = []; W32(kinds, 3); W32(kinds, 16); W32(kinds, 24); W32(kinds, 28);
        W32(kinds, 1); W32(kinds, 0); W32(kinds, 4); W32(kinds, 0); W32(kinds, 1); W32(kinds, 0);

        // Collision: every triangle has a kind byte (0x3F none).
        List<byte> coll = [];
        int n = tris.Count, triAt = 0x2C, kindAt = triAt + 12 * n;
        W32(coll, n); W32(coll, n); W32(coll, 0); W32(coll, 0x24); W32(coll, 0x28); W32(coll, triAt); W32(coll, kindAt);
        while (coll.Count < triAt) coll.Add(0);
        foreach (var t in tris)
        {
            // The lowest corner first; x/y deltas are signed 9 bits, z deltas unsigned bytes.
            var (a, b, c) = (t.A, t.B, t.C);
            int Axis(int a0, int b0, int c0) => (a0 & 0x3FFF) | ((b0 - a0) & 0x1FF) << 14 | ((c0 - a0) & 0x1FF) << 23;
            W32(coll, Axis(a.X, b.X, c.X)); W32(coll, Axis(a.Y, b.Y, c.Y));
            W32(coll, (a.Z & 0x3FFF) | (t.Water ? 0x4000 : 0) | (b.Z - a.Z) << 16 | (c.Z - a.Z) << 24);
        }
        foreach (var t in tris) coll.Add((byte)t.Kind);
        while (coll.Count % 4 != 0) coll.Add(0);

        List<byte> sky = []; W32(sky, 0x00302010); W32(sky, 1); W32(sky, 12);
        sky.AddRange(new byte[12]); sky.AddRange([1, 1, 0, 0]); sky.AddRange(new byte[4]); W32(sky, 0); W32(sky, 0);

        List<byte> terrain = [.. Block(textures), .. Block(list)];
        W32(terrain, 4); W32(terrain, 4);
        terrain.AddRange(Block(kinds));
        W32(terrain, 4);
        W32(terrain, 0x100); W32(terrain, 0x100); W32(terrain, 0x500);
        terrain.AddRange(Block(coll)); terrain.AddRange(Block(sky)); W32(terrain, 0);

        // Sub-file 3: Spyro's start (world units) and heading; eight empty blocks; the objects (two gems and a marker).
        int sx = trench || ledge ? TrenchX : StartX, sy = trench || ledge ? TrenchY : StartY, sz = trench ? Floor - 100 : Floor;
        List<byte> logic = []; W32(logic, sx * 16); W32(logic, sy * 16); W32(logic, sz * 16 + 410); logic.AddRange([0, 0, Heading, 0]);
        while (logic.Count < 0x2C) logic.Add(0);
        for (int b = 0; b < 8; b++) { W32(logic, 8); W32(logic, 0); }
        List<byte> objects = []; W32(objects, 3);
        foreach (var (cls, x, y, value) in new[] { (1, OriginX + 2 * Tile, OriginY + 5 * Tile, 5), (201, OriginX + 10 * Tile, OriginY + 5 * Tile, 10), (3, StartX, StartY, 255) })
        {
            byte[] rec = new byte[Spyro2Object.RecordBytes];
            BinaryPrimitives.WriteInt32LittleEndian(rec.AsSpan(0x0C), x * 16); BinaryPrimitives.WriteInt32LittleEndian(rec.AsSpan(0x10), y * 16); BinaryPrimitives.WriteInt32LittleEndian(rec.AsSpan(0x14), (Floor + 20) * 16);
            BinaryPrimitives.WriteUInt16LittleEndian(rec.AsSpan(0x36), (ushort)cls); rec[0x50] = (byte)value;
            objects.AddRange(rec);
        }
        logic.AddRange(Block(objects)); W32(logic, 8); W32(logic, 0);

        byte[][] subs = [vram, [.. terrain], new byte[16], [.. logic]];
        List<byte> entry = [];
        int at = 0x800;
        foreach (var s in subs) { W32(entry, at); W32(entry, s.Length); at += (s.Length + 0x7FF) & ~0x7FF; }
        while (entry.Count < 0x800) entry.Add(0);
        foreach (var s in subs) { entry.AddRange(s); while (entry.Count % 0x800 != 0) entry.Add(0); }
        return [.. entry];
    }

    /// <summary>A sector: header (origin = its corners' smallest x, y, z; heights in steps of 2), no distant mesh, its near
    /// corners, one near and one far colour, 16-byte faces.</summary>
    static byte[] SectorBytes(Sector s)
    {
        int ox = s.V.Min(v => v.X), oy = s.V.Min(v => v.Y), oz = s.V.Min(v => v.Z);
        List<byte> b = [];
        W16(b, 0); W16(b, 0); W16(b, 0); W16(b, 0);
        W16(b, oy); W16(b, ox); W16(b, 0); W16(b, oz);
        b.AddRange([0, 0, 0, 0, (byte)s.V.Count, 1, (byte)s.Faces.Count, 0]);
        W32(b, -1);
        foreach (var (x, y, z) in s.V) W32(b, (x - ox) << 21 | (y - oy) << 10 | (z - oz) / 2);
        b.AddRange([s.Colour.R, s.Colour.G, s.Colour.B, 0]); b.AddRange([60, 60, 60, 0]);
        foreach (var f in s.Faces)
        {
            b.AddRange(f.V.Select(k => (byte)k)); b.AddRange([0, 0, 0, 0]); W32(b, 0);
            b.Add((byte)f.Texture); b.Add((byte)f.Flags); b.Add(0); b.Add(0);
        }
        return [.. b];
    }
}
