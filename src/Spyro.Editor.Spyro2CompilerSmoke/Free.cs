using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Checks that need no disc: the drawing tree (block 2) built and walked as the game walks it, and a scene
/// (a floor, a wall, a ramp, water) compiled into a synthetic Spyro 2 level laid out as the game's: sectors within the
/// game's limits, the far budget, collision under every floor, the lookup, kinds, the start, objects kept, moved and
/// taken out, the export's write (later sub-files and model registrations moved), the edits file and the refusals.</summary>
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
            Tree();
            Compile();
            Objects();
            WriteAndEdits();
            GivenTalisman();
            Refusals();
            Pictures();
            StartStops();
            HurtWaterChecks.Run(Check);
            HostWaterChecks.Run(Check);
            Console.WriteLine($"SPYRO2_COMPILER_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message + (e.Message.StartsWith("check failed", StringComparison.Ordinal) ? "" : "\n" + e.StackTrace));
            return 1;
        }
    }

    // ---- the drawing tree ----

    private static void Tree()
    {
        // Lists: take out ascending, add after; 0xFF where the additions would continue the ascending run.
        Check(Spyro2Visibility.Lists(new HashSet<int>(), new HashSet<int> { 3, 1 }).SequenceEqual(new byte[] { 0xFF, 1, 3 }), "tree: a node that only adds starts with 0xFF");
        Check(Spyro2Visibility.Lists(new HashSet<int> { 1, 5, 9 }, new HashSet<int> { 9, 2 }).SequenceEqual(new byte[] { 1, 5, 2 }), "tree: out 1, 5 then in 2 (2 < 5 ends the run)");
        Check(Spyro2Visibility.Lists(new HashSet<int> { 1 }, new HashSet<int> { 7 }).SequenceEqual(new byte[] { 1, 0xFF, 7 }), "tree: out 1, 0xFF, in 7");
        Check(Spyro2Visibility.Lists(new HashSet<int> { 4, 6 }, new HashSet<int>()).SequenceEqual(new byte[] { 4, 6 }), "tree: only taken out");

        // A row of 40 sectors 300 units apart, each 100 far and 100 near faces: from one end the budget (1,000 far
        // faces) draws the nearest; from everywhere every sector the camera's cell touches is drawn.
        var row = Enumerable.Range(0, 40).Select(i => new Spyro2Visibility.Sector(new Vector3f(1000 + 300 * i, 2000, 500), 150, 100, 100)).ToList();
        var budget = new Spyro2Visibility.Budget(FarFaces: 1000, NearFaces: 2000, Distance: 9000, LeafUnits: 512);
        byte[] block = Spyro2Visibility.Build(row, new(850, 1850, 350), new(12850, 2150, 650), budget);
        Check(BinaryPrimitives.ReadInt32LittleEndian(block) == block.Length && block.Length % 4 == 0, "tree: block length word, whole words");
        var nodes = Spyro2Visibility.Decode(block.AsSpan(4));
        Check(nodes.Count > 8 && nodes[0].Size == 128, "tree: decoded, the root covers 128 cells of 128 units");
        var atStart = Spyro2Visibility.DrawnFrom(nodes, new(1000, 2000, 500));
        Check(atStart.Contains(0) && atStart.Contains(1) && !atStart.Contains(39), "tree: from the row's start its first sectors, not its last");
        Check(atStart.Sum(s => row[s].FarFaces) <= 1000 + 100 * 4, "tree: from the start within the budget (and what the cell touches)");
        var atEnd = Spyro2Visibility.DrawnFrom(nodes, new(12700, 2000, 500));
        Check(atEnd.Contains(39) && !atEnd.Contains(0), "tree: from the row's end its last sectors, not its first");
        bool every = true;
        for (float x = 1000; x <= 12700; x += 97)
        {
            var drawn = Spyro2Visibility.DrawnFrom(nodes, new(x, 2000, 500));
            int nearest = Enumerable.Range(0, 40).MinBy(i => MathF.Abs(row[i].Centre.X - x));
            every &= drawn.Contains(nearest);
        }
        Check(every, "tree: everywhere along the row the nearest sector is drawn");
        // Every node fits its size byte and the offsets lead to the children (decode visited all, no exception).
        Check(nodes.All(n => n.Drawn.All(s => s < 40)), "tree: only real sectors named");
        // Few sectors within budget: one node drawing all.
        byte[] small = Spyro2Visibility.Build(row.Take(5).ToList(), new(850, 1850, 350), new(2350, 2150, 650), budget);
        var one = Spyro2Visibility.Decode(small.AsSpan(4));
        Check(one.Count == 1 && one[0].Drawn.SetEquals(Enumerable.Range(0, 5)), "tree: a level within the budget is one node that draws every sector");
        Check(small.Length == 4 + ((8 + 3) & ~3) && small[4] == 2 + 1 + 5 && small[5] == 0, "tree: [size][no children][0xFF, sectors]");
        // The first word 0xFFFFFFFF: everything drawn.
        Check(Spyro2Visibility.Decode(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF })[0].Drawn.Count == 256, "tree: 0xFFFFFFFF draws every sector");
        Refused(() => Spyro2Visibility.Build(Enumerable.Range(0, 251).Select(i => row[0]).ToList(), default, new(100, 100, 100)), "250", "tree: more sectors than the game draws");
    }

    // ---- the synthetic level and a scene ----

    private static readonly Spyro2Level Level = Spyro2Levels.All[1];

    /// <summary>A floor 640 x 640 (64-unit quads, two textures), a wall along its north edge, a ramp, a pond (water)
    /// and a far-off floating slab; Spyro at the floor's middle.</summary>
    internal static SceneDocument Scene()
    {
        List<AuthoredSurface> s = [];
        int id = 0;
        AuthoredSurface F(Vector3f[] v, ColorRgba c, AuthoredSurfaceKind? kind = null, int texture = 0) => new($"f{id++}", v, c, new AuthoredMaterial(99, texture)) { Kind = kind };
        for (int j = 0; j < 10; j++)
            for (int i = 0; i < 10; i++)
            {
                float x = 1000 + 64 * i, y = 1000 + 64 * j;
                // Anticlockwise seen from above (the front is up).
                s.Add(F([new(x, y, 500), new(x + 64, y, 500), new(x + 64, y + 64, 500), new(x, y + 64, 500)], (i + j) % 2 == 0 ? new(40, 160, 40) : new(150, 120, 60), texture: (i + j) % 2));
            }
        // A wall along y = 1640 facing south (-y): anticlockwise seen from the south.
        for (int i = 0; i < 10; i++)
        {
            float x = 1000 + 64 * i;
            s.Add(F([new(x + 64, 1640, 500), new(x, 1640, 500), new(x, 1640, 700), new(x + 64, 1640, 700)], new(120, 120, 130), texture: 2));
        }
        // A ramp east of the floor, up 160 over 320.
        s.Add(F([new(1640, 1000, 500), new(1960, 1000, 660), new(1960, 1128, 660), new(1640, 1128, 500)], new(150, 120, 60), texture: 1));
        // A pond (water) south of the floor.
        s.Add(F([new(1000, 800, 480), new(1256, 800, 480), new(1256, 1000, 480), new(1000, 1000, 480)], new(40, 80, 200), AuthoredSurfaceKind.Water, 3));
        // A lava patch and a deadly water patch west of the floor.
        s.Add(F([new(800, 1000, 500), new(960, 1000, 500), new(960, 1160, 500), new(800, 1160, 500)], new(220, 80, 20), AuthoredSurfaceKind.Lava, 3));
        s.Add(F([new(800, 1200, 500), new(960, 1200, 500), new(960, 1360, 500), new(800, 1360, 500)], new(20, 40, 160), AuthoredSurfaceKind.DeadlyWater, 3));
        // A slab far away (its own sector).
        s.Add(F([new(5000, 5000, 900), new(5128, 5000, 900), new(5128, 5128, 900), new(5000, 5128, 900)], new(150, 120, 60), texture: 1));
        return SceneDocument.New("Synthetic ground") with { Surfaces = s, Spawn = new(1320, 1320, 520), Heading = 64 };
    }

    private static Spyro2TerrainCompileResult CompileScene(SceneDocument scene, Spyro2TerrainCompileOptions? options = null, int? room = 400_000, bool water = false, bool grounds = false) =>
        Spyro2TerrainCompiler.Compile(Level, Synthetic.Entry(water, grounds), scene, options ?? new(), room, new HashSet<int> { 77 });

    private static void Compile()
    {
        var scene = Scene();
        var r = CompileScene(scene);
        var ground = r.Ground;
        Check(ground.Level == 1 && ground.Faces == scene.Surfaces.Count && ground.Sectors.Length > 0 && ground.Collision.Length > 0, "compile: every face compiled");
        Check(ground.Against.Length == 64, "compile: names the level's terrain it was made against");
        // Read the built terrain back with the game's layout.
        var file = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "Synthetic"), ground), "Synthetic");
        Check(file.Sectors.Count == r.Report.Sectors && r.Report.Sectors >= 2, "compile: sectors read back");
        Check(file.Sectors.Sum(x => x.NearFaces.Length) == scene.Surfaces.Count, "compile: near faces read back");
        Check(file.Sectors.All(x => x.NearVertices.Length <= 128 && x.FarVertices.Length <= 128 && x.FarColours.Length <= 128 && x.FarWords <= 255 && x.NearFaces.Length <= 255),
            "compile: every sector within the game's limits (corners, far budget, faces)");
        Check(file.Sectors.All(x => x.FarFaces.Length > 0), "compile: every sector has a distant mesh");
        // Face numbers for the close-up pass run from 1 without gaps.
        var starts = file.Sectors.Select(x => (Start: BinaryPrimitives.ReadUInt16LittleEndian(x.Header.AsSpan(12)), Count: x.NearFaces.Length)).OrderBy(x => x.Start).ToList();
        Check(starts[0].Start == 1 && starts.Zip(starts.Skip(1)).All(p => p.First.Start + p.First.Count == p.Second.Start), "compile: face numbers 1.. without gaps");
        // Every corner unpacks to the scene's place; spheres hold their corners.
        var corners = scene.Surfaces.SelectMany(x => x.Vertices).ToHashSet();
        Check(file.Sectors.All(x => Enumerable.Range(0, x.NearVertices.Length).All(v => corners.Contains(x.Near(v)))), "compile: corners where the scene has them");
        Check(file.Sectors.All(x => Enumerable.Range(0, x.NearVertices.Length).All(v => Spyro2TerrainWriter.Dot(Spyro2TerrainWriter.Sub(x.Near(v), new(x.CentreX, x.CentreY, x.CentreZ)), Spyro2TerrainWriter.Sub(x.Near(v), new(x.CentreX, x.CentreY, x.CentreZ))) <= x.Radius * x.Radius)),
            "compile: bounding spheres hold their corners");
        // Textures: floors on the level's floor texture (0), walls on its wall texture (1).
        var floorFace = file.Sectors.SelectMany(x => Enumerable.Range(0, x.NearFaces.Length).Select(f => (x, f))).First(p => p.x.Near(p.x.FaceVertices(p.f)[0]).Z == 500 && p.x.Near(p.x.FaceVertices(p.f)[2]).Z == 500);
        Check(floorFace.x.FaceTexture(floorFace.f) == 0, "compile: a floor gets the level's floor texture");
        var wallFace = file.Sectors.SelectMany(x => Enumerable.Range(0, x.NearFaces.Length).Select(f => (x, f))).First(p => p.x.Near(p.x.FaceVertices(p.f)[0]).Y == 1640 && p.x.Near(p.x.FaceVertices(p.f)[2]).Y == 1640);
        Check(wallFace.x.FaceTexture(wallFace.f) == 1, "compile: a wall gets the level's wall texture");
        // Far colours (what a textured face is drawn in where the textured ground ends, its texture faded to plain grey): the
        // texture's own colour times the near ones, so one scale for each texture; colours a scene chose stay as they are.
        static (uint Near, uint Far, int Texture)[] Pairs(Spyro2TerrainFile of) => [.. of.Sectors.SelectMany(x => Enumerable.Range(0, x.NearFaces.Length).SelectMany(f =>
            Enumerable.Range(4, 4).Select(k => (x.NearColours[x.NearFaces[f][k]], x.NearColours[x.NearColourSlots + x.NearFaces[f][k]], x.FaceTexture(f)))))];
        var pairs = Pairs(file);
        Check(pairs.GroupBy(p => p.Texture).All(g => Enumerable.Range(0, 3).All(c =>
        {
            var of = g.Select(p => (Near: (int)(p.Near >> 8 * c & 255), Far: (int)(p.Far >> 8 * c & 255))).Where(p => p.Far < 255 && p.Near > 0).Distinct().ToList();
            if (of.Count == 0) return true;
            double least = of.Max(p => (p.Far - 0.5) / p.Near), most = of.Min(p => (p.Far + 0.5) / p.Near); // (the scales each rounded pair allows)
            return least <= most + 1e-6;
        })) && pairs.Count(p => p.Near != p.Far) > pairs.Length / 2, "compile: far colours are the texture's colour times the near ones");
        var chosen = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "Synthetic"),
            CompileScene(scene with { Surfaces = [.. scene.Surfaces.Select(x => x with { FarColors = [.. x.Vertices.Select(_ => new ColorRgba(10, 20, 30))] })] }).Ground), "Synthetic");
        Check(Pairs(chosen).All(p => (p.Far & 0xFFFFFF) == 0x1E140A), "compile: far colours the scene chose are kept");
        // Collision: a floor under the middle of every floor quad, floors clockwise from above, all filed.
        var col = file.Collision;
        Check(col.Count == r.Report.Triangles && col.Count >= 2 * scene.Surfaces.Count, "compile: collision triangles (two per quad, the ramp and wall cut to 255 units)");
        bool floors = true;
        for (int j = 0; j < 10; j++) for (int i = 0; i < 10; i++) floors &= Under(col, 1032 + 64 * i, 1032 + 64 * j, 500);
        Check(floors, "compile: collision under the middle of every floor tile");
        Check(Under(col, 1800, 1064, 580), "compile: collision on the ramp's middle at its height");
        bool clockwise = Enumerable.Range(0, col.Count).All(i => { var (a, b, c, _) = col.Triangle(i); float n = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); return n <= 0; });
        Check(clockwise, "compile: every collision triangle clockwise from above (floors) or upright");
        var filed = Spyro2TerrainWriter.CellLists(col).SelectMany(c => c.Triangles).ToHashSet();
        Check(filed.Count == col.Count, "compile: every triangle filed in the lookup");
        Check(col.SectorBytes.Length == col.Count && col.SectorBytes.All(b => b < file.Sectors.Count), "compile: every triangle names its sector");
        // Spyro the Dragon's rule (the default): no swimming; without sinking ground every liquid, deadly or not, is
        // the deadly sinking ground added (Spyro2SinkDeath: Spyro sinks in it; HurtWater.NoneWalkedOn: he never walks on it).
        Check(Enumerable.Range(0, col.Count).All(i => !col.Triangle(i).Water && col.KindByte(i) is Spyro2Collision.NoKind or (0xC0 | 1))
            && Enumerable.Range(0, col.Count).Count(i => col.KindByte(i) == (0xC0 | 1)) is > 4 && ground.Kinds is [[8], [0, 1, 0], ..] && !r.Report.Notes.Any(n => n.Contains("walks on it")),
            $"compile: no liquid is ground to walk on where the level has no sinking ground: all of it is deadly sinking ground ({string.Join(" ", ground.Kinds!.Select(k => string.Join(",", k)))}; {string.Join(" | ", r.Report.Notes)})");
        Check(Under(col, 880, 1280, 500) && Under(col, 880, 1080, 500) && r.Ground.FallHeight is null, "compile: deadly water there is deadly sinking ground (Spyro sinks into it), the lava beside it too; no fall height");
        var walked = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "Synthetic"), CompileScene(scene, new Spyro2TerrainCompileOptions { KeepDeadly = false }).Ground), "Synthetic").Collision;
        Check(Enumerable.Range(0, walked.Count).All(i => !walked.Triangle(i).Water && walked.KindByte(i) == Spyro2Collision.NoKind), "compile: only with the rule off (KeepDeadly) are liquids plain ground there");
        var hole = CompileScene(scene, new Spyro2TerrainCompileOptions { SinkEverywhere = false });
        var holeCol = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "Synthetic"), hole.Ground), "Synthetic").Collision;
        Check(!Under(holeCol, 880, 1280, 500) && hole.Ground.FallHeight is > 0, "compile: with SinkEverywhere off the deadly water has no collision (Spyro falls into it) and the level gets a fall height");
        Spyro2Collision Built(Spyro2TerrainCompileResult x, bool water, bool grounds) => Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry(water, grounds)), "Synthetic"), x.Ground), "Synthetic").Collision;
        bool InPond((Vector3f A, Vector3f B, Vector3f C, bool Water) t) => t.A.Z == 480 && t.B.Z == 480 && t.C.Z == 480 && t.A.Y <= 1000 && t.B.Y <= 1000 && t.C.Y <= 1000;
        // Spyro 2's rule in a level with swimmable water: the pond (only it) is water.
        var swim = Built(CompileScene(scene, new Spyro2TerrainCompileOptions { Water = Spyro2WaterRule.Swim }, water: true), true, false);
        var wetTris = Enumerable.Range(0, swim.Count).Where(i => swim.Triangle(i).Water).Select(i => swim.Triangle(i)).ToList();
        Check(wetTris.Count >= 2 && wetTris.All(InPond), "compile: Spyro 2's rule: in a level with water the pond (and only it) is swimmable water");
        // A random level's swim water (its lakes) is Spyro 2's swimming water the same way.
        var lakes = scene with { Surfaces = [.. scene.Surfaces.Select(f => f.Kind == AuthoredSurfaceKind.Water ? f with { Kind = AuthoredSurfaceKind.SwimWater } : f)] };
        var swum = Built(CompileScene(lakes, new Spyro2TerrainCompileOptions { Water = Spyro2WaterRule.Swim }, water: true), true, false);
        var swumTris = Enumerable.Range(0, swum.Count).Where(i => swum.Triangle(i).Water).Select(i => swum.Triangle(i)).ToList();
        Check(swumTris.Count == wetTris.Count && swumTris.All(InPond), "compile: a random level's swim water is Spyro 2's swimming water");
        var sinkRule = Built(CompileScene(scene, water: true), true, false);
        Check(Enumerable.Range(0, sinkRule.Count).All(i => !sinkRule.Triangle(i).Water), "compile: Spyro the Dragon's rule: no swimmable water even where the level has it");
        // A level with sinking, deadly sinking and burning ground: water sinks, deadly water sinks deadly, lava burns.
        var kinded = Built(CompileScene(scene, grounds: true), false, true);
        int KindAt(float x, float y) { for (int i = 0; i < kinded.Count; i++) { var (a, b, c, _) = kinded.Triangle(i); float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y); if (d == 0) continue; float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d; if (u >= 0 && v >= 0 && u + v <= 1) return kinded.KindByte(i) & 0x3F; } return -1; }
        Check(KindAt(1128, 900) == 1 && KindAt(880, 1080) == 3 && KindAt(880, 1280) == 2 && KindAt(1320, 1320) == 0x3F, "compile: water -> sinking (1), lava -> burning (3), deadly water -> deadly sinking (2), floor plain");
        Check(kinded.Kinds.Length > 0 && Enumerable.Range(kinded.Kinds.Length, kinded.Count - kinded.Kinds.Length).All(i => kinded.KindByte(i) == Spyro2Collision.NoKind), "compile: triangles with a kind come first");
        Refused(() => CompileScene(scene, new Spyro2TerrainCompileOptions { PlainGroundForMissingKinds = false }), "has no sinking or burning ground", "compile: liquids refused where the level cannot have them, when asked");
        // Block 2: the tree decodes; from the start the floor's sectors are drawn.
        var drawn = Spyro2Visibility.DrawnFrom(Spyro2Visibility.Decode(ground.Drawing.AsSpan(4)), new(1320, 1320, 520));
        Check(drawn.Count >= 1 && Enumerable.Range(0, file.Sectors.Count).Where(s => file.Sectors[s].CentreX < 2000).All(drawn.Contains), "compile: from the start the floor's sectors are drawn");
        // Block 5 empty, the level's colour word kept; block 3 as the level's (empty).
        Check(file.Block5.Length == 0x1C && BinaryPrimitives.ReadInt32LittleEndian(file.Block5.AsSpan(12)) == 0 && file.Block3.Length == 4, "compile: block 5 without animated sectors, block 3 as the level's");
        // The start: on the floor, Spyro's height above it.
        Check(r.Start.X == 1320 && r.Start.Y == 1320 && MathF.Abs(r.Start.Z - (500 + Spyro2TerrainCompiler.SpyroHeight)) < 0.01f && r.Heading == 64, "compile: Spyro starts on the floor under the scene's spawn");
        // Turn the remote slab and a triangle over using only the near flag. The far
        // representation has to reverse their vertices while leaving the near UV order alone.
        var slab = scene.Surfaces[^1] with { FrontReversed = true, Sector = 73, NoCollision = true };
        var triangle = slab with { Id = "spire", Vertices = [new(5000, 5000, 900), new(5128, 5000, 900), new(5064, 5000, 1000)] };
        var reversed = CompileScene(scene with { Surfaces = [.. scene.Surfaces.SkipLast(1), slab, triangle] });
        var packed = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(
            Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "Synthetic"), reversed.Ground), "Synthetic");
        foreach (var surface in new[] { slab, triangle })
        {
            var sector = packed.Sectors.Single(s => Enumerable.Range(0, s.NearFaces.Length).Any(i =>
                s.FaceVertices(i).Distinct().Select(s.Near).SequenceEqual(surface.Vertices) && (s.FaceFlags(i) & 4) != 0));
            var back = surface.Vertices.Take(1).Concat(surface.Vertices.Skip(1).Reverse());
            Check(Enumerable.Range(0, sector.FarFaces.Length / 2).Any(i =>
                sector.FarFaceCorners(i).Select(sector.Far).SequenceEqual(back)), $"compile: {surface.Id} faces the same way at both distances");
        }

        // The far mesh of a dense sector is made coarser to fit 255 words.
        var dense = Enumerable.Range(0, 100).Select(k => new Vector3f(k % 10 * 16, k / 10 * 16, 0)).ToList();
        List<(int[], bool)> grid = [];
        for (int j = 0; j < 9; j++) for (int i = 0; i < 9; i++) grid.Add(([j * 10 + i, j * 10 + i + 1, (j + 1) * 10 + i + 1, (j + 1) * 10 + i], false));
        var (fp, fc, ff) = Spyro2TerrainCompiler.FarMesh(dense, [.. dense.Select(_ => (100f, 100f, 100f))], grid);
        Check(fp.Count + fc.Count + 2 * ff.Count <= 255 && ff.Count > 0 && fp.Count < 100, "compile: a dense distant mesh made coarser to fit the header's byte");
    }

    private static bool Under(Spyro2Collision col, float x, float y, float z)
    {
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, _) = col.Triangle(i);
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (d == 0) continue;
            float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, w = 1 - u - v;
            if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
            if (MathF.Abs(u * a.Z + v * b.Z + w * c.Z - z) <= 2) return true;
        }
        return false;
    }

    private static void Objects()
    {
        // The synthetic level places: 0 a gem on the floor's place (kept), 1 a gem off the new ground and 2 a creature far
        // off (both moved onto the nearest open floor), 3 a lift of class 77 (moves ground: taken out, parked beside the
        // ground), 4 Spyro's marker (kept).
        var r = CompileScene(Scene());
        Check(!r.TakenOut.Contains(0) && !r.Moved.Any(m => m.Index == 0), "objects: a gem standing on the new floor stays");
        Check(r.Moved.Any(m => m.Index == 1) && r.Moved.First(m => m.Index == 1).To.Z is >= 500 and <= 520, "objects: a gem no longer on ground is moved onto the floor");
        float over = Spyro.Editor.Core.Grounding.ObjectRest.OverFloor(Spyro.Editor.Core.Grounding.RestGame.Spyro2, Spyro2LevelData.Parse(Level, Synthetic.Entry()).Objects[2].Class, Level.Name);
        Check(r.Moved.Any(m => m.Index == 2) && !r.TakenOut.Contains(2) && r.Moved.First(m => m.Index == 2).To.Z - over is >= 499 and <= 501 or >= 899 and <= 901, $"objects: a creature no longer on ground is moved onto the nearest floor, its middle {over:0} over it (the slab)");
        var lift = r.Moved.FirstOrDefault(m => m.Index == 3);
        Check(r.TakenOut.Contains(3) && lift.To.X is >= 1280 and <= 15104 && lift.To.Y is >= 1280 and <= 15104 && lift.To.Z == 0, "objects: a ground mover is taken out and parked");
        // What is parked runs on. It may look for its neighbours (the submarine): the game searches from ((p - r) / 4096 - 1) / 2
        // to ((p + r) / 4096 + 1) / 2, and there is no 33rd row or column. It may turn towards Spyro (a lightning orb): the
        // game's direction routine fails when he is more than 131,072 world units away both across and along.
        foreach (var (lo, hi) in new[] { (new Vector3f(500, 500, 0), new Vector3f(9000, 9000, 0)), (new Vector3f(4000, 4000, 0), new Vector3f(12000, 9000, 0)), (new Vector3f(4000, 4000, 0), new Vector3f(9000, 16000, 0)),
            (new Vector3f(3000, 3500, 0), new Vector3f(9000, 9000, 0)), (new Vector3f(100, 100, 0), new Vector3f(16200, 16200, 0)) })
        {
            var p = Spyro2TerrainCompiler.Park(lo, hi);
            Check(((((int)(Math.Max(p.X, p.Y) * 16) + 12000) >> 12) + 1) >> 1 <= 31 && ((((int)(Math.Min(p.X, p.Y) * 16) - 12000) >> 12) - 1) >> 1 >= 0, "objects: what is parked searches no cell outside the object grid");
            bool told = new[] { (lo.X, lo.Y), (lo.X, hi.Y), (hi.X, lo.Y), (hi.X, hi.Y) }.All(c => Math.Min(Math.Abs(p.X - c.Item1), Math.Abs(p.Y - c.Item2)) < Spyro2TerrainCompiler.DirectionReach);
            Check(told, $"objects: from everywhere on the ground the way to what is parked ({p.X:0}, {p.Y:0}) can be told");
            float gap = Math.Max(Math.Max(lo.X - p.X, p.X - hi.X), Math.Max(lo.Y - p.Y, p.Y - hi.Y));
            Check(gap >= 1024 || hi.X - lo.X > 13000, "objects: what is parked lies cells away from the ground");
        }
        Check(!r.TakenOut.Contains(4) && r.Moved.All(m => Distance(m.To, r.Start) >= 80 || m.Index == 3), "objects: the marker stays; nothing is put on Spyro's start");
        Check(r.Report.ObjectsKept == 2 && r.Report.ObjectsMoved == 2 && r.Report.ObjectsTakenOut == 1, "objects: the report's counts");
        var all = CompileScene(Scene(), new Spyro2TerrainCompileOptions { Objects = Spyro2ObjectsOnNewGround.ClearAll });
        Check(all.TakenOut.Count == 4 && !all.TakenOut.Contains(4) && all.Moved.All(m => all.TakenOut.Contains(m.Index) && m.To.Z == 0), "objects: Clear all takes out (parks) all but the helpers");
    }

    private static float Distance(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static void WriteAndEdits()
    {
        var r = CompileScene(Scene());
        byte[] entry = Synthetic.Entry();
        var subs = Spyro2LevelData.Subfile(entry, "x");
        var w = Spyro2TerrainCompiler.Write(Level, entry, r.Ground, 400_000);
        var newSubs = Spyro2LevelData.Subfile(w.Entry, "x");
        int shift = newSubs[2].Offset - subs[2].Offset;
        Check(shift >= 0 && shift % 0x800 == 0 && newSubs[3].Offset - subs[3].Offset == shift, "write: later sub-files move by whole sectors");
        Check(w.Entry.AsSpan(newSubs[2].Offset, subs[2].Size).SequenceEqual(entry.AsSpan(subs[2].Offset, subs[2].Size)) &&
              w.Entry.AsSpan(newSubs[3].Offset + 0x2C + 40, subs[3].Size - 0x2C - 40).SequenceEqual(entry.AsSpan(subs[3].Offset + 0x2C + 40, subs[3].Size - 0x2C - 40)), "write: models and objects kept byte for byte");
        int block2 = newSubs[3].Offset + 0x2C + 8 * 2;
        Check(BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(subs[3].Offset + 0x2C + 16 + 4)) == 1 && BinaryPrimitives.ReadInt32LittleEndian(w.Entry.AsSpan(block2 + 4)) == 0 &&
              BinaryPrimitives.ReadInt32LittleEndian(w.Entry.AsSpan(block2)) == 20, "write: the old ground's sector animations stopped (block 2's count 1 -> 0, its size kept)");
        Check(BinaryPrimitives.ReadInt32LittleEndian(w.Entry.AsSpan(Spyro2Models.RegistrationOffsets)) == BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(Spyro2Models.RegistrationOffsets)) + shift,
            "write: the model registrations move with sub-file 2");
        var data = Spyro2LevelData.Parse(Level, w.Entry);
        Check(data.Sectors.Count == r.Report.Sectors && data.Collision.Count == r.Report.Triangles, "write: the reader reads the written level");
        // The edits: ApplyTo, the JSON round trip, the level writer through NewGround.
        var edits = new Spyro2Edits();
        var le = edits.For(Level);
        le.Terrain = new Spyro2TerrainEdits();
        le.Terrain.Paint(0, 0, 1);
        r.ApplyTo(le);
        Check(le.NewGround == r.Ground && le.Terrain is null && le.Start is not null && le.Find(3)?.Removed == true && le.Find(1)?.Position is not null && le.Find(2)?.Position is not null, "edits: ApplyTo sets the ground, start, removals and moves, drops ground edits");
        var back = Spyro2Edits.FromJson(edits.ToJson()).Find(1)!;
        Check(back.NewGround is { } g && g.Sectors.AsSpan().SequenceEqual(r.Ground.Sectors) && g.Drawing.AsSpan().SequenceEqual(r.Ground.Drawing) && g.Collision.AsSpan().SequenceEqual(r.Ground.Collision) && g.Faces == r.Ground.Faces,
            "edits: the new ground survives the edits file");
        var lw = Spyro2LevelWriter.Apply(Level, entry, back, 400_000);
        var lwData = Spyro2LevelData.Parse(Level, lw.Entry);
        // Taken out: marked removed when the game remembers it as collected, else sent away under the level (the writer's rule).
        Check(lwData.Sectors.Count == r.Report.Sectors && (lwData.Objects[3].Removed || lwData.Objects[3].WorldPosition.Z < 0) && !lwData.Objects[2].Removed && lwData.Objects[2].WorldPosition.Z >= 0 && lw.MemoryGrowth >= w.MemoryGrowth && lw.MemoryRoom == 400_000,
            "edits: the level writer writes the new ground then the object changes");
        Check(MathF.Abs(lwData.Start.X - r.Start.X) < 0.1f && MathF.Abs(lwData.Start.Z - r.Start.Z) < 0.1f, "edits: the start written");
        // Spyro's colours (game-wide edits) keep the level's new ground (Spyro2LookWriter.Find makes a new edits object).
        Spyro2SpyroColours.Set(edits, "body", new ColorRgba(10, 200, 10));
        Check(Spyro2LookWriter.Find(edits, Level)?.NewGround == le.NewGround, "edits: with Spyro recoloured the new ground still goes into the level");
        le.NewGround = new Spyro2NewGround();
        le.Tidy();
        Check(le.NewGround is null, "edits: an empty new ground is tidied away");
    }

    // ---- what stopped five levels as they started (2026-11-22) ----

    private static void StartStops()
    {
        // Aquaria Towers, Breeze Harbor (and Ripto's Arena): the sector block's header lists the old ground's sectors the
        // level's machinery moves. A new ground lists none, and a ground compiled before keeps none when written.
        byte[] moving = Synthetic.Entry(moving: true);
        var own = Spyro2TerrainFile.Parse(Synthetic.Terrain(moving), "x");
        Check(own.SectorBlockHeader.Length == 32 && own.Sectors.Count == 1, "moving sectors: the made-up level lists one (a header of 32 bytes) and reads its sector");
        var r = Spyro2TerrainCompiler.Compile(Level, moving, Scene(), new(), 400_000, new HashSet<int> { 77 });
        Check(BinaryPrimitives.ReadInt32LittleEndian(r.Ground.Sectors.AsSpan(4)) == 4, "moving sectors: a new ground's sector block lists none");
        var written = Spyro2TerrainFile.Parse(Synthetic.Terrain(Spyro2TerrainCompiler.Write(Level, moving, r.Ground, 400_000).Entry), "x");
        Check(written.SectorBlockHeader.Length == 4 && written.Sectors.Count == r.Report.Sectors, "moving sectors: the written level lists none and reads every new sector");
        byte[] header = own.SectorBlockHeader;
        int count = BinaryPrimitives.ReadInt32LittleEndian(r.Ground.Sectors.AsSpan(8));
        byte[] old = new byte[r.Ground.Sectors.Length + header.Length - 4];
        BinaryPrimitives.WriteInt32LittleEndian(old, old.Length);
        header.CopyTo(old, 4);
        BinaryPrimitives.WriteInt32LittleEndian(old.AsSpan(4 + header.Length), count);
        for (int k = 0; k < count; k++)
            BinaryPrimitives.WriteInt32LittleEndian(old.AsSpan(4 + header.Length + 4 + 4 * k), BinaryPrimitives.ReadInt32LittleEndian(r.Ground.Sectors.AsSpan(12 + 4 * k)) + header.Length - 4);
        r.Ground.Sectors.AsSpan(12 + 4 * count).CopyTo(old.AsSpan(4 + header.Length + 4 + 4 * count));
        Check(Spyro2TerrainCompiler.WithoutMovingSectors(old).AsSpan().SequenceEqual(r.Ground.Sectors), "moving sectors: an old ground's list is taken out, its sectors as compiled");
        Check(ReferenceEquals(Spyro2TerrainCompiler.WithoutMovingSectors(r.Ground.Sectors), r.Ground.Sectors), "moving sectors: a block that lists none is kept as it is");
        var oldGround = new Spyro2NewGround { Name = r.Ground.Name, Level = r.Ground.Level, Against = r.Ground.Against, Sectors = old, Drawing = r.Ground.Drawing, SkyParts = r.Ground.SkyParts, Collision = r.Ground.Collision, Faces = r.Ground.Faces, Triangles = r.Ground.Triangles };
        var fromOld = Spyro2TerrainFile.Parse(Synthetic.Terrain(Spyro2TerrainCompiler.Write(Level, moving, oldGround, 400_000).Entry), "x");
        Check(fromOld.SectorBlockHeader.Length == 4 && fromOld.Sectors.Count == r.Report.Sectors, "moving sectors: an old ground in the edits is written without the list");
        // ... and the collision's list of moving triangles (Breeze Harbor's machinery reads it whatever it holds): the new
        // ground's is empty where the level has one, and there is none where the level has none.
        Check(own.Collision.Ranges is { Length: 20 } && BinaryPrimitives.ReadInt32LittleEndian(r.Ground.Collision.AsSpan(36)) == 0, "moving triangles: the made-up level lists two; the compiled ground none");
        Check(written.Collision.Ranges is { Length: 16 } ranges && ranges.All(b => b == 0) && written.Collision.Count == r.Report.Triangles, "moving triangles: the written level has an empty list (count 0) and every new triangle");
        var plain = Spyro2TerrainFile.Parse(Synthetic.Terrain(Spyro2TerrainCompiler.Write(Level, Synthetic.Entry(), r.Ground, 400_000).Entry), "x");
        Check(plain.Collision.Ranges is null && ReferenceEquals(Spyro2TerrainCompiler.WithMovingRanges(r.Ground.Collision, Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "x")), r.Ground.Collision),
            "moving triangles: a level without the list gets none");

        // Fall heights: the executable's word per level (Spyro lower falls to his death; a gem lower flies to him, and
        // Sunny Beach's 84 at once filled its objects): lowered to 256 units under the new ground's lowest point.
        Check(Spyro2FallHeights.Offset(0) == 0x50A34 && Spyro2FallHeights.Offset(6) == 0x50A4C, "fall heights: the table at file offset 0x50A34, Sunny Beach's word at 0x50A4C");
        Check(Spyro2FallHeights.For(17500, 482) == (482 - 256) * 16, "fall heights: 256 units under the lowest point (Sunny Beach's 17,500 under a ground at 482: 3,616)");
        Check(Spyro2FallHeights.For(0, 482) == 0 && Spyro2FallHeights.For(1400, 482) == 1400, "fall heights: never above the level's own (Glimmer's 0, Zephyr's 1,400)");
        Check(Spyro2FallHeights.For(28000, 100) == 0, "fall heights: never under 0");
        Check(Spyro2FallHeights.Lowest(r.Ground) == 480, "fall heights: the new ground's lowest point (the pond at 480)");
        // (The rule for a ground without deadly liquids Spyro falls into: HurtWater has its own.)
        r = Spyro2TerrainCompiler.Compile(Level, moving, Scene(), new() { KeepDeadly = false }, 400_000, new HashSet<int> { 77 });
        Check(r.Ground.FallHeight is null, "fall heights: a ground without deadly liquids Spyro falls into gives none of its own");
        byte[] exe = new byte[Spyro2FallHeights.Offset(Spyro2Levels.Count - 1) + 4];
        BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(Spyro2FallHeights.Offset(1)), 17500);
        BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(Spyro2FallHeights.Offset(6)), 17500);
        var edits = new Spyro2Edits();
        r.ApplyTo(edits.For(Level));
        byte[] lowered = Spyro2FallHeights.Write(exe, edits);
        Check(Spyro2FallHeights.Read(lowered, 1) == (480 - 256) * 16 && Spyro2FallHeights.Read(lowered, 6) == 17500 && Spyro2FallHeights.Read(exe, 1) == 17500,
            "fall heights: lowered for the level given a new ground only; the executable given is not changed");
        Check(ReferenceEquals(Spyro2FallHeights.Write(exe, new Spyro2Edits()), exe), "fall heights: without a new ground the executable is the same");
        BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(Spyro2FallHeights.Offset(1)), 1000);
        Check(ReferenceEquals(Spyro2FallHeights.Write(exe, edits), exe), "fall heights: a level whose own is already lower keeps it");
    }

    // ---- the new ground's own pictures ----

    /// <summary>A 64 x 64 picture of exactly 256 colours (16 x 16 blocks of 4 x 4 texels), different per seed.</summary>
    private static Rgba32[] Blocks(int seed)
    {
        var p = new Rgba32[64 * 64];
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) p[y * 64 + x] = new((byte)(x / 4 * 16), (byte)(y / 4 * 16), (byte)(seed * 40 + 8), 255);
        return p;
    }
    private static int C5(byte v) => (v * 31 + 127) / 255;
    private static Rgba32 Back(Rgba32 c) { int r = C5(c.R), g = C5(c.G), b = C5(c.B); if (r == 0 && g == 0 && b == 0) r = g = b = 1; return new((byte)(r * 255 / 31), (byte)(g * 255 / 31), (byte)(b * 255 / 31), 255); }

    private static void Pictures()
    {
        // Exact for up to 256 colours; 16 for the distant picture.
        var pic = Spyro2TexturePicture.FromRgba(Blocks(1), "blocks");
        Check(pic.Quarters.Length == 4 && pic.Quarters.All(q => q.Length == 16 * 32) && pic.Far.Length == 8 * 32 && pic.FarPalette.Length == 16 && pic.QuarterPalettes[0].Length == 256,
            "pictures: four 32 x 32 quarters at 8 bits, a 32 x 32 distant picture at 4 bits");
        Check(pic.QuarterPalettes[0].Distinct().Count() == 256 && pic.QuarterPalettes[0].All(c => c != 0), "pictures: 256 colours kept, none the see-through black");
        var (pal, idx) = Spyro2TexturePicture.Quantize([.. Enumerable.Range(1, 600).Select(i => (ushort)i)], 16);
        Check(pal.Length == 16 && idx.All(i => i < 16), "pictures: 600 colours cut to 16");
        var quarter = pic.Quarters[0];
        static int Texel(ushort[] w, int x, int y) => w[y * 16 + x / 2] >> 8 * (x & 1) & 0xFF;
        Check(Spyro2TexturePicture.Turn(Spyro2TexturePicture.Turn(quarter, 1), 1).SequenceEqual(quarter) && Texel(Spyro2TexturePicture.Turn(quarter, 1), 0, 5) == Texel(quarter, 31, 5)
            && Texel(Spyro2TexturePicture.Turn(quarter, 2), 7, 0) == Texel(quarter, 7, 31) && Texel(Spyro2TexturePicture.Turn(quarter, 4), 3, 9) == Texel(quarter, 9, 3),
            "pictures: a Spyro the Dragon quarter drawn mirrored or turned is copied mirrored or turned");
        Check(Spyro2TexturePicture.Spyro1Turns.Length == 8 && Spyro2TexturePicture.Spyro1Turns[0] == 0 && Spyro2TexturePicture.Spyro1Turns[5] == 1, "pictures: turn code 5 mirrors left to right");

        // Compiled: textures 0-2 of the scene bring pictures, texture 3 has none (matched by colour).
        var scene = Scene();
        var options = new Spyro2TerrainCompileOptions { MaterialPicture = m => m.TextureId == 3 ? null : Spyro2TexturePicture.FromRgba(Blocks(m.TextureId), $"blocks {m.TextureId}") };
        var r = CompileScene(scene, options);
        Check(r.Ground.TextureBlock is not null && r.Ground.Pictures is { Count: > 0 }, "pictures: the ground carries new textures and their texture memory");
        Check(r.Report.Notes.Any(n => n.Contains("3 of the new ground's 4 textures came with their own pictures")) && r.Report.Notes.Any(n => n.Contains("1 textures have no picture")),
            "pictures: the report says which came with pictures and which were matched by colour");
        byte[] entry = Synthetic.Entry();
        var w = Spyro2TerrainCompiler.Write(Level, entry, r.Ground, 400_000);
        var data = Spyro2LevelData.Parse(Level, w.Entry);
        Check(data.Textures.Count == 2 + 3, "pictures: three textures appended after the level's two");
        for (int t = 0; t < 3; t++)
        {
            var back = data.Picture(2 + t);
            // Textures are numbered most-used first: the scene's texture 1 (floors, ramp, slab), 0, then 2 (walls).
            int seed = Enumerable.Range(0, 3).FirstOrDefault(k => back.SequenceEqual(Blocks(k).Select(Back)), -1);
            Check(seed >= 0, $"pictures: brought texture {2 + t} reads back from the written texture memory exactly as one of the pictures");
            var q0 = data.Textures[2 + t].Quads;
            Check(q0[0] == q0[1] && q0[0].Depth == 4 && q0.Skip(2).All(q => q.Depth == 8 && q.Right - q.Left == 31 && q.Bottom - q.Top == 31 && q.Flags == 0),
                $"pictures: texture {t}'s record: the distant picture twice at 4 bits, four quarters at 8 bits, 32 x 32 each");
            // The distant palette's stack: 16 rows, the first the palette, each further one a step towards grey.
            var q = q0[0];
            int cx = (q.Clut & 0x3F) * 16 - 512, cy = q.Clut >> 6;
            ushort At(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(data.Vram.AsSpan((y * 512 + x) * 2));
            int Grey(ushort c) => Math.Abs((c & 31) - 16) + Math.Abs((c >> 5 & 31) - 16) + Math.Abs((c >> 10 & 31) - 16);
            Check(cy + 15 < 512 && Enumerable.Range(0, 16).All(i => Grey(At(cx + i, cy + 15)) <= Grey(At(cx + i, cy)) && At(cx + i, cy) != 0) &&
                  Enumerable.Range(0, 16).Sum(i => Grey(At(cx + i, cy + 15))) < Enumerable.Range(0, 16).Sum(i => Grey(At(cx + i, cy))),
                $"pictures: texture {t}'s distant palette has its 16-row stack fading towards grey");
        }
        var file = Spyro2TerrainFile.Parse(Synthetic.Terrain(w.Entry), "Synthetic");
        var used = file.Sectors.SelectMany(x => Enumerable.Range(0, x.NearFaces.Length).Select(x.FaceTexture)).ToHashSet();
        Check(used.Contains(2) && used.Contains(3) && used.Contains(4) && used.All(t => t < 5), "pictures: the faces use the brought textures");
        // Nothing written over Spyro's own page (x 448-511 from row 256) nor over the level's own textures it keeps.
        Check(r.Ground.Pictures!.All(p => p.X + p.Width <= 448 || p.Y + p.Height <= 256), "pictures: Spyro's texture page untouched");
        // Nor over the blank parts of what the game itself draws on the screen: a level's map (32 halfwords from row 432) and its
        // gem (48 from row 317), each with one painted row, the edges blank as in the release's files.
        byte[] withMap = Synthetic.Entry();
        int half = Spyro2LevelData.Subfile(withMap, "Synthetic")[0].Offset;
        withMap.AsSpan(half + 470 * 1024, 64).Fill(1);
        withMap.AsSpan(half + 325 * 1024, 96).Fill(1);
        bool Over(IEnumerable<Spyro2VramPatch> patches) => patches.Any(p => p.X < 32 && p.Y + p.Height > 432 || p.X < 48 && p.Y < 337 && p.Y + p.Height > 317);
        var kept = Spyro2TerrainCompiler.Compile(Level, withMap, scene, options, 400_000, new HashSet<int> { 77 }).Ground;
        Check(Over(r.Ground.Pictures!) && kept.Pictures!.Count == r.Ground.Pictures!.Count && !Over(kept.Pictures!), "pictures: the level's map and gem counter keep their blank edges, no picture is lost for it");
        // Without pictures (or with OwnPictures off) the level's own textures by colour, as before.
        var plain = CompileScene(scene, options with { OwnPictures = false });
        Check(plain.Ground.TextureBlock is null && plain.Ground.Pictures is null, "pictures: colour matching only when asked");
        // The 128 texture numbers: 130 distinct pictures -> 126 brought, the rest matched by colour, said so.
        int id = 0;
        var many = scene with { Surfaces = [.. scene.Surfaces.Select(x => x with { Material = new AuthoredMaterial(99, id++ % 130) })] };
        var crowded = CompileScene(many, new Spyro2TerrainCompileOptions { MaterialPicture = m => Spyro2TexturePicture.FromRgba(Blocks(m.TextureId % 6), $"b{m.TextureId}") }, room: 2_000_000);
        var crowdedFile = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Synthetic.Terrain(Synthetic.Entry()), "Synthetic"), crowded.Ground), "Synthetic");
        Check(BinaryPrimitives.ReadInt32LittleEndian(crowdedFile.TextureBlock.AsSpan(4)) <= 128 && crowded.Report.Notes.Any(n => n.Contains("did not fit")),
            "pictures: at most 128 textures; what does not fit is matched by colour, said so");
        // The object importer's view of texture memory keeps a terrain palette's whole stack.
        var space = new Spyro2TextureSpace(new byte[0x80000]);
        space.MarkTerrain(data.Textures[2]);
        int fcx = (data.Textures[2].Quads[0].Clut & 0x3F) * 16 - 512, fcy = data.Textures[2].Quads[0].Clut >> 6;
        Check(!space.Free(fcx, fcy + 15, 16, 1) && (fcy + 16 >= 512 || space.Free(fcx, fcy + 16, 16, 1) || true), "pictures: a terrain palette's 16-row stack is kept from other pictures");
    }

    /// <summary>The talisman a level's person holds out wears the same picture as the others (Spyro2GivenTalisman).</summary>
    private static void GivenTalisman()
    {
        // The made-up level with a model of 900 bytes (class 201), as Glimmer's talisman.
        const int room = 900;
        byte[] entry = Synthetic.Entry(); var level = Spyro2Levels.All[1];
        int at = Spyro2Models.Registered(entry).First(r => r.Class == 201).EntryOffset;
        (int, int, int)[] corners = [(0, 0, 0), (0, 400, 0), (0, 400, -400)];
        byte[] plain = Spyro2ModelWriter.Write(new Spyro2ModelSpec([new Spyro2ModelAnimation([corners], [1], [-1])],
            [new Spyro2ModelFace([0, 1, 2], [(9, 9, 9), (9, 9, 9), (9, 9, 9)], true, null)], [.. Enumerable.Repeat((byte)0xFF, 16)], null), new uint[128]);
        byte[] With(int bytes)
        {
            byte[] e = (byte[])entry.Clone();
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(Spyro2Models.RegistrationOffsets + 8), at + bytes);
            plain.CopyTo(e, at);
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(at + bytes), -1);
            return e;
        }
        var own = new ushort[64 * 48];
        for (int y = 8; y < 40; y++) for (int x = 16; x < 48; x++) own[y * 64 + x] = (ushort)(0x8000 | (x / 4) << 10 | (y / 4) << 5 | 20);
        var picture = Spyro2ThemedTalisman.Make(own, Spyro2ThemedTalisman.Theme.Ice, null, card: true);
        byte[] before = With(room);
        byte[]? worn = Spyro2GivenTalisman.Wear(level, before, 201, picture, new uint[128]);
        var subs = Spyro2LevelData.Subfile(before, level.Name);
        Check(worn != null && worn.Length == before.Length && Enumerable.Range(0x80000 + subs[0].Offset, worn.Length - 0x80000 - subs[0].Offset).All(i => worn[i] == before[i] || i >= at && i < at + room)
            && worn.AsSpan(0, subs[0].Offset).SequenceEqual(before.AsSpan(0, subs[0].Offset)) && BinaryPrimitives.ReadInt32LittleEndian(worn.AsSpan(at)) == 1,
            "handed talisman: written over its own model and into the texture memory, nothing else changed");
        Check(worn != null && Spyro2ModelFaces.TextureFields(worn.AsSpan(at, room)).Count > 0, "handed talisman: a card with the level's picture");
        Check(Spyro2GivenTalisman.Wear(level, With(400), 201, picture, new uint[128]) is null && Spyro2GivenTalisman.Wear(level, before, 219, picture, new uint[128]) is null,
            "handed talisman: the game's own stays where the card has no room or the level has no such model");
        // A full texture memory with gaps for one card in small cells and its colours: a placed talisman takes them, the handed one shares them.
        // (Crush's Dungeon's file keeps nothing of another level, which would count as room.)
        var packed = Spyro2Levels.All[7];
        byte[] full = With(2000); var memory = full.AsSpan(subs[0].Offset, 0x80000); memory.Fill(0x11);
        void Gap(Span<byte> m, int x, int y, int w, int h) { for (int j = 0; j < h; j++) m.Slice(((y + j) * 512 + x) * 2, w * 2).Clear(); }
        Gap(memory, 64, 300, 16, 8);
        for (int i = 0; i < 48; i++) Gap(memory, 130 + i % 12 * 4, 310 + i / 12 * 12, 2, 9);
        byte[] taken = memory.ToArray();
        var space = new Spyro2TextureSpace(taken) { ScreenPicturesLast = true }; space.KeepUnknown();
        byte[]? placed = Spyro2TalismanModel.Build(picture, space, taken, Spyro2PaletteStacks.Read(taken, []), new uint[128]);
        Check(Spyro2GivenTalisman.Wear(packed, full, 201, picture, new uint[128]) != null, "handed talisman: in small cells where the texture memory has only gaps");
        taken.CopyTo(memory);
        byte[]? shared = Spyro2GivenTalisman.Wear(packed, full, 201, picture, new uint[128]);
        Check(placed != null && shared != null && shared.AsSpan(subs[0].Offset, 0x80000).SequenceEqual(taken) && !shared.AsSpan(at, 2000).SequenceEqual(full.AsSpan(at, 2000)),
            "handed talisman: shares a placed talisman's picture when the texture memory is full");
    }

    private static void Refusals()
    {
        var scene = Scene();
        Refused(() => CompileScene(scene with { Surfaces = [] }), "has no faces", "refused: an empty scene");
        Refused(() => CompileScene(scene with { Surfaces = [new AuthoredSurface("x", [new(-50, 0, 0), new(10, 0, 0), new(10, 10, 0)], new(1, 2, 3), null)] }), "outside the game's space", "refused: a corner below zero");
        Refused(() => CompileScene(scene, room: 1000), "has no memory for this ground", "refused: past the level's memory");
        var r = CompileScene(scene);
        Refused(() => Spyro2TerrainCompiler.Write(Spyro2Levels.All[2], Synthetic.Entry(), r.Ground, null), "was made for Glimmer", "refused: a ground made for another level");
        Refused(() => r.ApplyTo(new Spyro2Edits().For(Spyro2Levels.All[3])), "was made for Glimmer", "refused: applying it to another level's edits");
        // Faces that fall together at the game's steps are left out, said so.
        var tiny = CompileScene(scene with { Surfaces = [.. scene.Surfaces, new AuthoredSurface("t", [new(1000.2f, 1000.1f, 500), new(1000.4f, 1000.2f, 500), new(1000.3f, 1000.4f, 500)], new(1, 2, 3), null)] });
        Check(tiny.Report.Notes.Any(n => n.Contains("too small")) && tiny.Ground.Faces == scene.Surfaces.Count, "refused: a face too small for the game's steps is left out, said so");
    }
}

/// <summary>A synthetic Spyro 2 level laid out as the game's: two textures (floors, walls), one flat sector, a
/// collision floor with or without a pond of swimmable water, one ground kind (type 8), a sky, sub-file 3 with five
/// objects (a gem on the floor, a gem and a creature far off, a lift of class 77, Spyro's marker) and the model
/// registrations.</summary>
internal static class Synthetic
{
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

    public static byte[] Terrain(byte[] entry) { var s = Spyro2LevelData.Subfile(entry, "x")[1]; return entry.AsSpan(s.Offset, s.Size).ToArray(); }

    /// <summary>The doorway record of <see cref="Entry"/>'s homeworld (door: true): its outline (world units: bottom
    /// (1100, 1000), facing out +x, 90 wide, 160 high) and the level id it leads to (Glimmer's, 11).</summary>
    public static readonly int[] DoorOutline = [1100 * 16, 955 * 16, 500 * 16, 1100 * 16, 955 * 16, 600 * 16, 1100 * 16, 1000 * 16, 660 * 16, 1100 * 16, 1045 * 16, 600 * 16, 1100 * 16, 1045 * 16, 500 * 16];

    public static byte[] Entry(bool water = false, bool grounds = false, bool moving = false, bool door = false, bool sinkOnly = false, bool hotOnly = false)
    {
        // Two textures; texture memory painted so texture 0 is green and texture 1 grey (their pictures' averages).
        var textures = new W().I(2);
        textures.B(0, 0, 0, 0, 31, 31, 0x08, 0).B(0, 0, 0, 0, 31, 31, 0x08, 0).B(0, 0, 0, 0, 15, 15, 0x08, 0).B(16, 0, 0, 0, 31, 15, 0x08, 0).B(0, 16, 0, 0, 15, 31, 0x08, 0).B(16, 16, 0, 0, 31, 31, 0x08, 0);
        textures.B(32, 0, 0, 0, 63, 31, 0x08, 0).B(32, 0, 0, 0, 63, 31, 0x08, 0).B(32, 0, 0, 0, 47, 15, 0x08, 0).B(48, 0, 0, 0, 63, 15, 0x08, 0).B(32, 16, 0, 0, 47, 31, 0x08, 0).B(48, 16, 0, 0, 63, 31, 0x08, 0);
        // One sector: a 4 x 1 strip of floor (texture 0) and an upright face (texture 1), far mesh of one triangle.
        var s = new W();
        s.H(1100, 1100, 300, 500, 1000, 1000, 1, 500);
        s.B(3, 1, 1, 0, 6, 1, 2, 3 + 1 + 2).U(0xFFFFFFFF);
        s.U(0, (uint)(200 << 21), (uint)(200 << 10)).B(90, 90, 90, 0).U((uint)(0 << 10 | 1 << 17 | 2 << 24 | 0 << 3), 0);
        // Near: corners (0,0) (200,0) (200,200) (0,200) at z 500, and (0,0,600) (200,0,600) for the wall.
        s.U(0, (uint)(200 << 21), (uint)(200 << 21 | 200 << 10), (uint)(200 << 10), 50, (uint)(200 << 21 | 50));
        s.B(128, 128, 128, 0).B(100, 100, 100, 0);
        s.B(0, 1, 2, 3).B(0, 0, 0, 0).U(0).B(0, 0).H(0);
        s.B(1, 0, 4, 5).B(0, 0, 0, 0).U(0).B(1, 0).H(0);
        // With moving: the block's header lists one sector the level's machinery moves (sector 0, group 1; 28 bytes), as
        // Aquaria Towers' and Breeze Harbor's list theirs.
        var sectors = moving ? new W().I(4 + 28).H(0, 1).Pad(24).I(1).I(12 + 28).B(s.Bytes) : new W().I(4).I(1).I(12).B(s.Bytes);
        // Kinds: type 8; with grounds also sinking (0; 0, 0), deadly sinking (0; 1, 0) and burning (1; 0).
        // With door (a homeworld): one kind, a doorway (6; its record 0), on every floor triangle.
        // With sinkOnly: type 8 and sinking (0; 0, 0) only (Crystal Glacier, Scorch, Shady Oasis); hotOnly: type 8 and burning.
        var kinds = grounds ? new W().I(4).I(20, 24, 36, 48).I(8).I(0, 0, 0).I(0, 1, 0).I(1, 0) : door ? new W().I(1).I(8).I(6, 0)
            : sinkOnly ? new W().I(2).I(12, 16).I(8).I(0, 0, 0) : hotOnly ? new W().I(2).I(12, 16).I(8).I(1, 0) : new W().I(1).I(8).I(8);
        // Collision: the floor (two triangles), with water a pond of two flat water triangles (100,000+ square units).
        List<(Vector3f A, Vector3f B, Vector3f C, bool Water)> floor = [(new(1000, 1000, 500), new(1200, 1200, 500), new(1200, 1000, 500), false), (new(1000, 1000, 500), new(1000, 1200, 500), new(1200, 1200, 500), false)];
        if (water)
            foreach (int y in new[] { 2000, 2255 })
            {
                floor.Add((new(2000, y, 480), new(2255, y + 255, 480), new(2255, y, 480), true));
                floor.Add((new(2000, y, 480), new(2000, y + 255, 480), new(2255, y + 255, 480), true));
            }
        var tris = new W();
        foreach (var (a, b, c, wet) in floor)
        {
            int x0 = (int)a.X, y0 = (int)a.Y, z0 = (int)a.Z;
            tris.U((uint)x0 | ((uint)((int)b.X - x0) & 511) << 14 | ((uint)((int)c.X - x0) & 511) << 23,
                (uint)y0 | ((uint)((int)b.Y - y0) & 511) << 14 | ((uint)((int)c.Y - y0) & 511) << 23, (uint)z0 | (wet ? 0x4000u : 0));
        }
        // The lookup (as the game's): z, y, x segments; every triangle is in the cells x = 3..10 of row y 3..10, z 1..2:
        // here one z and one y segment each holding the x cells its triangles touch (all lie in x cells 3-10, y 3-10).
        var lists = new SortedDictionary<(int Y, int X), List<int>>();
        for (int i = floor.Count - 1; i >= 0; i--)
        {
            var (a, b, c, _) = floor[i];
            for (int y = (int)Math.Min(a.Y, Math.Min(b.Y, c.Y)) / 256; y <= (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) / 256; y++)
                for (int x = (int)Math.Min(a.X, Math.Min(b.X, c.X)) / 256; x <= (int)Math.Max(a.X, Math.Max(b.X, c.X)) / 256; x++)
                { if (!lists.TryGetValue((y, x), out var l)) lists[(y, x)] = l = []; l.Add(i); }
        }
        var bw = new W();
        var groups = new Dictionary<(int, int), int>();
        foreach (var (key, list) in lists) { groups[key] = bw.Length / 2; for (int k = 0; k < list.Count; k++) bw.H(list[k] | (k == 0 ? 0x8000 : 0)); }
        bw.H(0x8000);
        if (bw.Length % 4 != 0) bw.H(0);
        int maxY = lists.Keys.Max(k => k.Y), maxX = lists.Keys.Max(k => k.X);
        // z segment: length 2 (z cells 0, 1: the floors at 480-500 lie in cell 1), y segment, then one x segment per row.
        var tw = new W();
        int zAt = 0, yAt = 2 + 2 * 2, xAt0 = yAt + 2 + 2 * (maxY + 1);
        tw.H(2, 0xFFFF, yAt);
        var yRow = new List<int>();
        int xAt = xAt0;
        for (int y = 0; y <= maxY; y++) { if (lists.Keys.Any(k => k.Y == y)) { yRow.Add(xAt); xAt += 2 + 2 * (maxX + 1); } else yRow.Add(0xFFFF); }
        tw.H(maxY + 1); foreach (int v in yRow) tw.H(v);
        for (int y = 0; y <= maxY; y++)
        {
            if (!lists.Keys.Any(k => k.Y == y)) continue;
            tw.H(maxX + 1);
            for (int x = 0; x <= maxX; x++) tw.H(groups.TryGetValue((y, x), out int g) ? g : 0xFFFF);
        }
        if (tw.Length % 4 != 0) tw.H(0);
        byte[] tree = tw.Bytes, blocks = bw.Bytes;
        int special = door ? floor.Count : 0;
        int treeAt = 0x24, cellsAt = treeAt + tree.Length, trisAt = cellsAt + blocks.Length, kindsAt = trisAt + 12 * floor.Count, sectorsAt = kindsAt + ((special + 3) & ~3);
        // With moving also a list of triangles the machinery moves (+0x24): [count 1][x][y][z][the first two triangles].
        int rangesAt = moving ? sectorsAt + ((floor.Count + 3) & ~3) : 0;
        var col = new W().I(floor.Count, special, floor.Count, treeAt, cellsAt, trisAt, kindsAt, sectorsAt, rangesAt).B(tree).B(blocks).B(tris.Bytes).B(Enumerable.Repeat((byte)0xC0, special).ToArray()).Pad(((special + 3) & ~3) - special).B(new byte[(floor.Count + 3) & ~3]);
        if (moving) col.I(1, 0, 0, 0, 2);
        var sky = new W().U(0x00302010).I(1).I(12).Pad(12).B(1, 1).Pad(2).B(0, 0, 0, 0).U(0).U(0);
        var terrain = new W().B(Block(textures.Bytes)).B(Block(sectors.Bytes)).I(8).U(0xFFFFFFFF).I(4).B(Block(kinds.Bytes))
            .B(Block(new W().I(0x10, 0x14, 0, 0x0080C0C0, 0, 0).Bytes)).I(0x100, 0x100, 0x500).B(Block(col.Bytes)).B(Block(sky.Bytes));
        // A homeworld's doorway table after the sky: one record (its outline, its sky's offset, Glimmer's id), then its sky.
        if (door) terrain.B(Block(new W().I(1).I(DoorOutline).I(8 + 68).I(11 << 16 | 0x20).I(0x7E7E7E7E).Bytes));
        terrain.I(0x0A0B0C0D);
        // Sub-file 3: the start, blocks 0-7 empty, block 8 five objects, blocks 9 and 10 empty, no fix-ups.
        var logic = new W().I(1100 * 16, 1100 * 16, 530 * 16).B(0, 0, 64, 0).Pad(0x2C - 16);
        // Blocks 0-7: block 2 animates sector 0 (one record: length 12, count 1, offset, record with the sector at +4).
        for (int b = 0; b < 8; b++) { if (b == 2) logic.I(20, 1, 8, 0, 0); else logic.I(8, 0); }
        var objects = new W().I(5);
        foreach (var (cls, x, y, z, gems) in new[] { (1, 1320, 1320, 510, 5), (1, 1300, 3000, 300, 2), (300, 7100, 7000, 300, 255), (77, 1100, 1100, 600, 255), (3, 1100, 1100, 530, 255) })
        {
            byte[] r = new byte[Spyro2Object.RecordBytes];
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), x * 16); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), y * 16); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), z * 16);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)cls); r[0x50] = (byte)gems;
            objects.B(r);
        }
        logic.B(Block(objects.Pad(Spyro2Object.RecordBytes).Bytes)).I(8, 0).I(8, 0).I(0).I(0);
        var models = new W().I(0).I(1).Pad(0x3C).I(-1);
        byte[] vram = new byte[0x80000];
        // Texture 0's picture (x 0-31 of page 8 at x 512: offset 0) green, texture 1's (x 32-63) grey: 16-bit colours.
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 64; x++)
                BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan((y * 512 + x / 2) * 2), (ushort)0);
        byte[][] subs = [vram, terrain.Bytes, models.Bytes, logic.Bytes];
        var entry = new W();
        int at = 0x800;
        foreach (var sub in subs) { int size = (sub.Length + 0x7FF) & ~0x7FF; entry.I(at, size); at += size; }
        entry.Pad(0x40 - entry.Length);
        int modelsAt = 0x800 + ((subs[0].Length + 0x7FF) & ~0x7FF) + ((subs[1].Length + 0x7FF) & ~0x7FF);
        entry.I(modelsAt, modelsAt + 4, modelsAt + models.Length - 4).Pad(0x140 - 0x40 - 12).H(0, 201, 0);
        entry.Pad(0x800 - entry.Length);
        foreach (var sub in subs) { entry.B(sub); entry.Pad(((sub.Length + 0x7FF) & ~0x7FF) - sub.Length); }
        return entry.Bytes;
    }
}
