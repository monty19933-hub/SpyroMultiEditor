using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Labs for random levels hosted in Year of the Dragon (a disc needed; not in the gate):
/// <c>--yotd-terrain YOTD.bin</c> parses every level's main-area ground file (block for block, rebuilt byte for byte) and
/// says which levels can take a new ground and why not;
/// <c>--yotd-random YOTD.bin level seed style size [edits.json [out.bin]]</c> makes a random level (run from the repo root:
/// it reads ./spyro-level-catalog.json), compiles it into the level, checks the level as written (memory, gems) and, with
/// the paths, writes the edits, the places of its gems, baskets and start for the emulator (edits.spots.json) and the
/// image.</summary>
static class RandomLab
{
    public static int Terrain(string path)
    {
        var disc = new YearOfTheDragonDisc(path);
        int ok = 0, refused = 0;
        foreach (var level in YearOfTheDragonLevels.Read(disc))
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
            byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
            string parts;
            try
            {
                var file = YearOfTheDragonTerrainCompiler.Terrain(level, entry);
                if (!file.Build().AsSpan().SequenceEqual(terrain)) throw new InvalidOperationException($"{level.Name}'s ground file does not rebuild byte for byte.");
                if (file.ModelFile is { } models && file.BuildModels(new YotdNewGround { Collision = file.CollisionBlock, Sectors = file.SectorBlock }) is { } again
                    && !again.AsSpan(8).SequenceEqual(models.AsSpan(4 + file.VisibilityBytes)))
                    throw new InvalidOperationException($"{level.Name}'s model file does not rebuild byte for byte (after its block A).");
                var liquid = YearOfTheDragonTerrainCompiler.LiquidTextures(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry));
                parts = $"visibility {file.VisibilityBytes:N0} bytes, {(file.CollisionInModels ? $"collision in its model file at {file.ModelCollisionAt}, " : "")}liquid textures [{string.Join(",", liquid.Order())}], {file.Sectors.Count} sectors, {file.Collision.Count} triangles, kinds {string.Join(",", file.Kinds.Select(k => k.Type))}, grounds {string.Join(",", YearOfTheDragonTerrainCompiler.Grounds(level, entry, file))}";
                ok++;
            }
            catch (InvalidDataException e) { parts = "not parsed: " + e.Message; refused++; }
            string? why = YearOfTheDragonTerrainCompiler.Refusal(level, entry);
            Console.WriteLine($"{level.Index,2} {level.Name,-24} {(why == null ? "CAN" : "no ")}  {parts}{(why != null ? "  — " + why : "")}");
        }
        if (Environment.GetEnvironmentVariable("YOTD_LAB_LIQUID") is { Length: > 0 } which)
        {
            var lv = YearOfTheDragonLevels.All[int.Parse(which)];
            byte[] e = YearOfTheDragonLevels.ReadEntry(disc, lv);
            var d = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(lv, 0), e);
            var liquid = YearOfTheDragonTerrainCompiler.LiquidTextures(d);
            for (int t = 0; t < d.Textures.Count; t++)
            {
                var pic = d.Picture(t);
                int floors = d.Sectors.SelectMany(x => x.NearFaces).Count(f => f.Texture == t);
                if (floors == 0) continue;
                Console.WriteLine($"  texture {t,3}: faces {floors,5} {(liquid.Contains(t) ? "LIQUID" : "      ")} see-through {d.Textures[t].SeeThrough} colour {(pic.Length == 0 ? "-" : $"{pic.Average(c => c.R):0},{pic.Average(c => c.G):0},{pic.Average(c => c.B):0}")}");
            }
        }
        Console.WriteLine($"YOTD_TERRAIN_LAB parsed {ok}, not parsed {refused}");
        return 0;
    }

    /// <summary>Research builds (Sunny Villa): <c>own-ground</c> its own ground written back as a "new ground" (sector
    /// animations stopped, block 3 emptied); <c>far-start</c> its own ground with Spyro's start moved far away.</summary>
    public static int Variant(string path, string levelName, string which, string binOut)
    {
        var disc = new YearOfTheDragonDisc(path);
        var level = YearOfTheDragonLevels.Find(levelName);
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var file = YearOfTheDragonTerrainCompiler.Terrain(level, entry);
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
        var edits = new YotdEdits();
        var main = edits.For(new YearOfTheDragonArea(level, 0));
        if (which == "own-ground")
            main.NewGround = new YotdNewGround { Name = "own", Level = level.Index, Against = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(terrain)), Sectors = file.SectorBlock, Collision = file.CollisionBlock };
        else if (which == "far-start")
        {
            var far = data.Objects.Where(o => o.Class == 1).OrderByDescending(o => (o.Position.X - data.Start.X) * (o.Position.X - data.Start.X) + (o.Position.Y - data.Start.Y) * (o.Position.Y - data.Start.Y)).First();
            main.SetStart(far.Position with { Z = far.Position.Z + 20 }, 0);
            Console.WriteLine($"start moved from {data.Start} to {far.Position} (gem {far.Index})");
        }
        else if (which is "sectors-only" or "collision-only")
        {
            // A random level (seed 11, valley, small) compiled; only its sectors or only its collision go in.
            var catalog = LevelCatalog.Load(Environment.CurrentDirectory);
            var made = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 11, Style = LevelStyle.Valley, Size = LevelSize.Small, ForGame = SceneryGame.Spyro2 }, catalog, compile: false);
            var r = YearOfTheDragonTerrainCompiler.Compile(disc, level, made.Scene, new YotdTerrainCompileOptions { MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = 11 });
            bool sectors = which == "sectors-only";
            main.NewGround = new YotdNewGround { Name = which, Level = level.Index, Against = r.Ground.Against,
                Sectors = sectors ? r.Ground.Sectors : file.SectorBlock, Collision = sectors ? file.CollisionBlock : r.Ground.Collision };
            if (!sectors) main.SetStart(r.Start, r.Heading);
            Console.WriteLine($"{which}: start {(sectors ? data.Start : r.Start)}");
        }
        else throw new ArgumentException("own-ground, far-start, sectors-only or collision-only");
        var built = YearOfTheDragonExport.Build(disc.ImagePath, edits, binOut);
        Console.WriteLine($"built {built.BinPath}");
        return 0;
    }

    /// <summary>Research: decodes a level's collision lookup with the shared codec (Spyro the Dragon's and Spyro 2's layout)
    /// and checks every triangle is listed in the 256-unit cells its corners lie in.</summary>
    public static int Tree(string path, string levelName)
    {
        var disc = new YearOfTheDragonDisc(path);
        var level = YearOfTheDragonLevels.Find(levelName);
        var file = YearOfTheDragonTerrainCompiler.Terrain(level, YearOfTheDragonLevels.ReadEntry(disc, level));
        var col = file.Collision;
        int used = col.Cells.Length;
        while (used > 2 && col.Cells[used - 1] == 0 && col.Cells[used - 2] == 0) used -= 2;
        var snap = Spyro.Editor.Core.Scene.NativeCollisionIndexCodec.Decode(col.Tree, col.Cells, used, col.Count, requireDescendingOrder: false);
        var listed = new Dictionary<int, HashSet<(int, int, int)>>();
        foreach (var (cell, binding) in snap.Cells)
            foreach (int t in binding.OrderedTriangleIndexes) { if (!listed.TryGetValue(t, out var set)) listed[t] = set = []; set.Add((cell.X, cell.Y, cell.Z)); }
        int ok = 0, missing = 0;
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, _) = col.Triangle(i);
            var key = ((int)a.X / 256, (int)a.Y / 256, (int)a.Z / 256);
            if (listed.TryGetValue(i, out var set) && set.Contains(key)) ok++; else missing++;
        }
        Console.WriteLine($"{level.Name}: {snap.Cells.Count} cells, triangles listed at their first corner's cell: {ok}, not: {missing}; descending {snap.RequiresDescendingOrder}");
        var sizes = snap.Cells.Values.Select(v => v.OrderedTriangleIndexes.Count).OrderBy(n => n).ToList();
        Console.WriteLine($"  per cell: max {sizes[^1]}, p99 {sizes[sizes.Count * 99 / 100]}, median {sizes[sizes.Count / 2]}");
        if (Environment.GetEnvironmentVariable("YOTD_LAB_EDITS") is { Length: > 0 } editsPath)
        {
            var ng = YotdEdits.Read(editsPath).Areas[0].NewGround!;
            var c2 = Spyro2Collision.Read(ng.Collision, 0, "compiled");
            int used2 = c2.Cells.Length;
            while (used2 > 2 && c2.Cells[used2 - 1] == 0 && c2.Cells[used2 - 2] == 0) used2 -= 2;
            var s2 = Spyro.Editor.Core.Scene.NativeCollisionIndexCodec.Decode(c2.Tree, c2.Cells, used2, c2.Count, requireDescendingOrder: false);
            var z2 = s2.Cells.Values.Select(v => v.OrderedTriangleIndexes.Count).OrderBy(n => n).ToList();
            Console.WriteLine($"compiled: {s2.Cells.Count} cells, per cell: max {z2[^1]}, p99 {z2[z2.Count * 99 / 100]}, median {z2[z2.Count / 2]}");
        }
        foreach (var (cell, binding) in snap.Cells.Take(5)) Console.WriteLine($"  cell {cell} -> {string.Join(",", binding.OrderedTriangleIndexes.Take(8))}");
        return 0;
    }

    /// <summary>Research: the level's own collision triangles re-indexed the way the compiler indexes its own (256-unit
    /// cells, boxes a unit wider, descending), compared with the release's lookup.</summary>
    public static int Reindex(string path, string levelName, string? binOut)
    {
        var disc = new YearOfTheDragonDisc(path);
        var level = YearOfTheDragonLevels.Find(levelName);
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        var file = YearOfTheDragonTerrainCompiler.Terrain(level, entry);
        var col = file.Collision;
        foreach (int margin in new[] { 1, 0 })
        {
            var cells = new Dictionary<Spyro.Editor.Core.Scene.NativeCollisionCell, List<int>>();
            for (int i = col.Count - 1; i >= 0; i--)
            {
                var (a, b, c, _) = col.Triangle(i);
                var lo = new Vector3f(MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), MathF.Min(a.Z, MathF.Min(b.Z, c.Z)));
                var hi = new Vector3f(MathF.Max(a.X, MathF.Max(b.X, c.X)), MathF.Max(a.Y, MathF.Max(b.Y, c.Y)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z)));
                static int C(float v) => Math.Max(0, (int)MathF.Floor(v) / 256);
                for (int z = C(lo.Z - margin); z <= C(hi.Z + margin); z++)
                    for (int y = C(lo.Y - margin); y <= C(hi.Y + margin); y++)
                        for (int x = C(lo.X - margin); x <= C(hi.X + margin); x++)
                        {
                            var cell = new Spyro.Editor.Core.Scene.NativeCollisionCell(x, y, z);
                            if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = [];
                            list.Add(i);
                        }
            }
            var index = Spyro.Editor.Core.Scene.NativeCollisionIndexCodec.Create(cells.Select(p => new KeyValuePair<Spyro.Editor.Core.Scene.NativeCollisionCell, IReadOnlyList<int>>(p.Key, p.Value)), col.Count);
            byte[] t = index.CopyTree(), bl = index.CopyBlocks();
            Console.WriteLine($"margin {margin}: tree {t.Length} (release {col.Tree.Length}) same {t.AsSpan().SequenceEqual(col.Tree)}; blocks {bl.Length} (release {col.Cells.Length}) same {bl.AsSpan().SequenceEqual(col.Cells)}");
            if (margin == 1 && binOut != null)
            {
                var re = Spyro2Collision.Read(file.CollisionBlock, 0, level.Name);
                re.Tree = t; re.Cells = bl;
                var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
                var edits = new YotdEdits();
                edits.For(new YearOfTheDragonArea(level, 0)).NewGround = new YotdNewGround { Name = "reindexed", Level = level.Index,
                    Against = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(entry.AsSpan(subs[1].Offset, subs[1].Size))), Sectors = file.SectorBlock, Collision = re.Build() };
                Console.WriteLine("built " + YearOfTheDragonExport.Build(disc.ImagePath, edits, binOut).BinPath);
            }
        }
        return 0;
    }

    public static int Random(string path, string levelName, long seed, string style, string size, string? editsOut, string? binOut)
    {
        // Several levels (names joined by commas) go into one edits file and one image, each its own random level.
        if (levelName.Contains(','))
        {
            var all = new YotdEdits();
            var names = levelName.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int k = 0; k < names.Length; k++)
            {
                string? one = editsOut is null ? null : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(editsOut))!, $"{Path.GetFileNameWithoutExtension(editsOut)}-{YearOfTheDragonLevels.Find(names[k]).Index:D2}.json");
                Console.WriteLine($"=== {names[k]}");
                if (Random(path, names[k], seed + k, style, size, one, null) != 0) return 1;
                if (one != null) foreach (var a in YotdEdits.Read(one).Areas) all.Areas.Add(a);
            }
            if (editsOut != null) all.Write(editsOut);
            if (binOut != null)
            {
                var built = YearOfTheDragonExport.Build(path, all, binOut);
                Console.WriteLine($"built {built.BinPath}: WAD {built.WadBytes:N0} (release {built.ReleaseWadBytes:N0}), {built.SectorsWritten} sectors written");
            }
            return 0;
        }
        var disc = new YearOfTheDragonDisc(path);
        var level = YearOfTheDragonLevels.Find(levelName);
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        var file = YearOfTheDragonTerrainCompiler.Terrain(level, entry);
        var grounds = YearOfTheDragonTerrainCompiler.Grounds(level, entry, file);
        var catalog = LevelCatalog.Load(Environment.CurrentDirectory);
        var options = new RandomLevelOptions
        {
            Seed = seed, Style = Enum.Parse<LevelStyle>(style, true), Size = Enum.Parse<LevelSize>(size, true),
            // (YOTD_LAB_SWIM=1: lakes Spyro swims in, where the level swims.)
            ForGame = SceneryGame.Spyro2, Swimming = grounds.Contains(Spyro2Ground.Water) ? Environment.GetEnvironmentVariable("YOTD_LAB_SWIM") == "1" ? true : null : false,
            Hazards = grounds.Count > 1 ? null : false, Rivers = grounds.Count > 1 ? null : false,
            // (YOTD_LAB_CHARGE=1: supercharge tracks down to metal chests.)
            SuperchargeTracks = Environment.GetEnvironmentVariable("YOTD_LAB_CHARGE") == "1" ? true : false,
        };
        options = YearOfTheDragonTerrainCompiler.ForPlayer(options, level) with { Doorways = YearOfTheDragonHomeworlds.Places(level), DoorwayLooks = YearOfTheDragonHomeworlds.Behind(level) };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var made = RandomLevelGenerator.Generate(options, catalog, compile: false);
        Console.WriteLine($"random level: {made.Report.Summary} ({made.Scene.Surfaces.Count} faces, theme {made.Report.Theme}) {watch.ElapsedMilliseconds} ms");
        watch.Restart();
        var result = YearOfTheDragonTerrainCompiler.Compile(disc, level, made.Scene, new YotdTerrainCompileOptions
        {
            // (a level's sub-area doorways as the app places them: YearOfTheDragonSubDoorways.Places)
            MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = seed, Name = $"a random level ({made.Scene.Name}, seed {seed})", Doorways = YearOfTheDragonSubDoorways.Places(level, made),
        });
        var r = result.Report;
        Console.WriteLine($"compiled into {r.Level}: {r.Faces} faces in {r.Sectors} sectors, {r.Triangles} triangles, lifted {r.Lifted}, turns {r.Turns}, shift {r.Shifted.X},{r.Shifted.Y}, start {result.Start.X:0},{result.Start.Y:0},{result.Start.Z:0} h{result.Heading}, memory {r.MemoryGrowth:+#,0;-#,0;0} of room {r.MemoryRoom:N0}; placed {r.ObjectsPlaced}, kept {r.ObjectsKept}, gems {r.Gems}, eggs {r.Eggs}; {watch.ElapsedMilliseconds} ms");
        foreach (var n in r.Notes) Console.WriteLine("  note: " + n);
        // Swimming water (the water bit) with flat ground beside it (for the emulator).
        {
            var c = Spyro.Editor.Core.Spyro2.Spyro2Collision.Read(result.Ground.Collision, 0, "lab");
            List<Vector3f> wet = [], dry = [];
            for (int i = 0; i < c.Count; i++)
            {
                var (a, b, cc, w) = c.Triangle(i);
                var m = new Vector3f((a.X + b.X + cc.X) / 3, (a.Y + b.Y + cc.Y) / 3, (a.Z + b.Z + cc.Z) / 3);
                var n = Spyro.Editor.Core.Spyro2.Spyro2TerrainWriter.Cross(Spyro.Editor.Core.Spyro2.Spyro2TerrainWriter.Sub(b, a), Spyro.Editor.Core.Spyro2.Spyro2TerrainWriter.Sub(cc, a));
                float l = MathF.Sqrt(Spyro.Editor.Core.Spyro2.Spyro2TerrainWriter.Dot(n, n));
                if (w) wet.Add(m); else if (l > 0 && MathF.Abs(n.Z) / l > 0.95f && c.KindByte(i) == Spyro.Editor.Core.Spyro2.Spyro2Collision.NoKind) dry.Add(m);
            }
            Console.WriteLine($"  {wet.Count} swimming water triangles");
            foreach (var p in wet.Where((_, k) => k % Math.Max(1, wet.Count / 12) == 0))
            {
                var near = dry.Where(q => MathF.Abs(q.Z - p.Z) < 64 && MathF.Abs(q.X - p.X) < 300 && MathF.Abs(q.Y - p.Y) < 300).OrderBy(q => (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)).Cast<Vector3f?>().FirstOrDefault();
                Console.WriteLine($"SWIM {(near is { } sh ? $"{sh.X:0},{sh.Y:0},{sh.Z:0}" : "-")} -> WET {p.X:0},{p.Y:0},{p.Z:0} (start {result.Start.X:0},{result.Start.Y:0},{result.Start.Z:0})");
            }
        }
        // The supercharge tracks as the made ground has them (for the emulator).
        if (result.Ground.Kinds is { } brought)
            foreach (var run in SuperchargeGround.Runs(SuperchargeGround.Triangles(Spyro2Collision.Read(result.Ground.Collision, 0, "lab"), [.. brought.Select(k => k[0])])))
                Console.WriteLine($"CHARGE top {run.Top.X:0},{run.Top.Y:0},{run.Top.Z:0} foot {run.Foot.X:0},{run.Foot.Y:0},{run.Foot.Z:0} chest {run.Chest.X:0},{run.Chest.Y:0},{run.Chest.Z:0} h{run.ChestHeading} runin {run.RunIn().X:0},{run.RunIn().Y:0},{run.RunIn().Z:0} ({run.Triangles} triangles)");
        var edits = new YotdEdits();
        result.ApplyTo(edits.For(new YearOfTheDragonArea(level, 0)));
        // (YOTD_LAB_FLYIN=1: the level's fly-in. YOTD_LAB_CHEST=1: a metal chest at each supercharge track's foot, in place of
        // one of the level's baskets, as the app's Random objects put it.)
        if (Environment.GetEnvironmentVariable("YOTD_LAB_FLYIN") == "1") edits.For(new YearOfTheDragonArea(level, 0)).FlyIn = true;
        if (Environment.GetEnvironmentVariable("YOTD_LAB_CHEST") == "1")
        {
            var main = edits.For(new YearOfTheDragonArea(level, 0));
            var objects = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry).Objects;
            foreach (var run in YearOfTheDragonSupercharge.Runs(main.NewGround, level.Name))
            {
                var basket = objects.First(o => YearOfTheDragonNewGroundObjects.Role(o) == "container" && main.Find(o.Index) is not { Removed: true });
                int gems = main.Find(basket.Index)?.GemValue ?? basket.Byte50;
                var change = main.Change(basket.Index); change.Removed = true; change.Position = run.Chest;
                main.AddForeign(YearOfTheDragonSupercharge.MetalChestKind, run.Chest, run.ChestHeading, gems);
                Console.WriteLine($"CHEST metal chest at {run.Chest.X:0},{run.Chest.Y:0},{run.Chest.Z:0} with {gems} gems (in place of basket {basket.Index})");
            }
        }
        // Research: YOTD_LAB_HELPERS=park moves the unseen helpers (with their places) to the far corner of the object grid.
        if (Environment.GetEnvironmentVariable("YOTD_LAB_HELPERS") == "park")
        {
            var areaData = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
            var main = edits.For(new YearOfTheDragonArea(level, 0));
            foreach (var o in areaData.Objects.Where(o => YearOfTheDragonNewGroundObjects.Role(o) == "helper"))
            {
                var c = main.Change(o.Index); c.Position = new Vector3f(16128, 16128, o.Position.Z); c.PlacesFollow = true;
            }
            Console.WriteLine("research: helpers parked " + areaData.Objects.Count(o => YearOfTheDragonNewGroundObjects.Role(o) == "helper"));
        }
        // Research: YOTD_LAB_OBJECTS=none leaves the objects where the game has them (only the ground and the start change).
        if (Environment.GetEnvironmentVariable("YOTD_LAB_OBJECTS") == "none") edits.For(new YearOfTheDragonArea(level, 0)).Objects.Clear();
        // (YOTD_LAB_S1=<Spyro the Dragon disc>: its objects' models, for other games' objects such as the metal chest.)
        YotdForeignSources? foreign = Environment.GetEnvironmentVariable("YOTD_LAB_S1") is { Length: > 0 } s1
            ? new YotdForeignSources(new Spyro.Editor.Core.Universal.UniversalSourceLibrary(s1, catalog), null) : null;
        var written = YearOfTheDragonExport.Preview(disc, level, edits.OfLevel(level.Index), foreign: foreign);
        YearOfTheDragonExport.CheckGems(written);
        Console.WriteLine($"written: gems {written.Gems}/{written.ReleaseGems}, entry {written.Entry.Length:N0}, room left {written.MemoryRoom:N0}");
        // The written level reads back: its main area's ground is the new one, its sub-areas as released.
        var back = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), written.Entry);
        Console.WriteLine($"read back: {back.Sectors.Count} sectors, {back.Sectors.Sum(s => s.NearFaces.Count)} faces, {back.Collision.Count} triangles, start {back.Start.X:0},{back.Start.Y:0},{back.Start.Z:0}");
        foreach (var a in YearOfTheDragonAreas.Of(level).Skip(1))
        {
            var before = YearOfTheDragonAreaData.Parse(a, entry); var after = YearOfTheDragonAreaData.Parse(a, written.Entry);
            if (before.Sectors.Count != after.Sectors.Count || before.Collision.Count != after.Collision.Count || before.Objects.Count != after.Objects.Count)
                throw new InvalidOperationException($"{a.Name} changed.");
        }
        // Research: YOTD_LAB_KINDS=3f gives every triangle a kind byte 0x3F (none, sound 0); YOTD_LAB_SECTORS=none drops the
        // sector bytes.
        if (Environment.GetEnvironmentVariable("YOTD_LAB_BIT15") == "clear")
        {
            var main = edits.For(new YearOfTheDragonArea(level, 0));
            var col = Spyro2Collision.Read(main.NewGround!.Collision, 0, level.Name);
            for (int i = 0; i < col.Count; i++) col.Triangles[3 * i + 2] &= ~0x8000u;
            main.NewGround.Collision = col.Build();
            Console.WriteLine("research collision: bit 15 cleared");
        }
        if (Environment.GetEnvironmentVariable("YOTD_LAB_KINDS") == "3f" || Environment.GetEnvironmentVariable("YOTD_LAB_SECTORS") == "none")
        {
            var main = edits.For(new YearOfTheDragonArea(level, 0));
            var col = Spyro2Collision.Read(main.NewGround!.Collision, 0, level.Name);
            if (Environment.GetEnvironmentVariable("YOTD_LAB_KINDS") == "3f")
                col.Kinds = [.. Enumerable.Range(0, col.Count).Select(i => i < col.Kinds.Length ? col.Kinds[i] : (byte)0x3F)];
            if (Environment.GetEnvironmentVariable("YOTD_LAB_SECTORS") == "none") col.SectorBytes = [];
            main.NewGround.Collision = col.Build();
            Console.WriteLine($"research collision: kinds {col.Kinds.Length}, sector bytes {col.SectorBytes.Length}");
        }
        if (editsOut != null)
        {
            edits.Write(editsOut);
            var spots = result.Placed.Where(p => p.Role is "gem" or "container" or "egg" or "enemy" or "character" || p.Class == YearOfTheDragonTerrainCompiler.DoorwayMarker)
                .Select(p => new { p.Index, p.Role, Class = $"0x{p.Class:X3}", p.Position.X, p.Position.Y, p.Position.Z }).ToList();
            File.WriteAllText(Path.ChangeExtension(editsOut, ".spots.json"), JsonSerializer.Serialize(new { Start = new { result.Start.X, result.Start.Y, result.Start.Z, result.Heading }, Spots = spots }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"edits {editsOut} ({new FileInfo(editsOut).Length:N0} bytes), {spots.Count} spots");
        }
        if (binOut != null)
        {
            var built = YearOfTheDragonExport.Build(disc.ImagePath, edits, binOut, foreign);
            Console.WriteLine($"built {built.BinPath}: WAD {built.WadBytes:N0} (release {built.ReleaseWadBytes:N0}), {built.SectorsWritten} sectors written");
        }
        return 0;
    }
}
