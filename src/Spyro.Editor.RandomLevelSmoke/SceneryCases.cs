using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>The games' own scenery in random levels, checked without the discs (the same checks with and without the
/// level cache): a library made here from made shapes stands in for the one made from the user's discs (nothing of the
/// games is in it), so the cutter, the sorting, the library's file, the palette and the generator's scenery step are all
/// exercised in the gate.</summary>
internal static class SceneryCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        string temp = Path.Combine(Path.GetTempPath(), "spyro-random-scenery", Environment.ProcessId.ToString());
        try { Cases(catalog, check, temp); SceneryBuildingCases.Run(catalog, check, temp); }
        finally { try { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); } catch (IOException) { } }
    }

    private static List<SceneryFace> Faces(IEnumerable<TerrainPiece> made, Func<SurfaceRole, int> picture)
    {
        var list = made.ToList();
        float z0 = list.Min(p => p.Corners.Min(v => v.Z));
        return [.. list.Select(p => new SceneryFace([.. p.Corners.Select(v => v with { Z = v.Z - z0 })], picture(p.Role),
            [.. p.Light.Select(u => new ColorRgba((byte)(60 + 80 * u), (byte)(60 + 80 * u), (byte)(60 + 80 * u)))], false, false, p.Collides))];
    }

    /// <summary>Faces between rings stacked upward (height, radius, picture), six sides, each ring's corners shared with
    /// the next band's (a band to a point is triangles).</summary>
    private static List<SceneryFace> Welded((float Z, float R, int Picture)[] rings)
    {
        Vector3f P(int b, int k) => new(MathF.Round(rings[b].R * MathF.Cos(k % 6 * MathF.PI / 3)), MathF.Round(rings[b].R * MathF.Sin(k % 6 * MathF.PI / 3)), rings[b].Z);
        var grey = new ColorRgba(128, 128, 128);
        List<SceneryFace> faces = [];
        for (int b = 0; b + 1 < rings.Length; b++)
            for (int k = 0; k < 6; k++)
                faces.Add(rings[b + 1].R <= 0
                    ? new([P(b + 1, k), P(b, k), P(b, k + 1)], rings[b + 1].Picture, [grey, grey, grey], false, false, true)
                    : new([P(b + 1, k + 1), P(b + 1, k), P(b, k), P(b, k + 1)], rings[b + 1].Picture, [grey, grey, grey, grey], false, false, true));
        return faces;
    }

    private static SceneryPiece Piece(string id, SceneryGame game, string level, SceneryKind kind, SceneryLook look, List<SceneryFace> faces, bool reviewed)
    {
        var corners = faces.SelectMany(f => f.Corners).ToList();
        float r = corners.Max(v => MathF.Sqrt(v.X * v.X + v.Y * v.Y)), h = corners.Max(v => v.Z);
        float trunk = corners.Where(v => v.Z <= 0.15f * h).Max(v => MathF.Sqrt(v.X * v.X + v.Y * v.Y));
        return new(id, game, level, level, kind, look, faces, r, h, trunk, 1, new(1000, 1000, 0)) { Reviewed = reviewed };
    }

    private static void Cases(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        int Wad(string key) => catalog.FindByKey(key)!.SourceWadEntry;
        // Pictures: Spyro the Dragon textures by number (bark, leaves, rock; one only an unlooked-at piece uses) and two
        // "Spyro 2" pictures painted here.
        SceneryPicture[] pictures =
        [
            new("s1:bark", SceneryGame.SpyroTheDragon, "mistybog", Wad("mistybog"), 7, new(85, 56, 27)),
            new("s1:leaves", SceneryGame.SpyroTheDragon, "artisans", Wad("artisans"), 32, new(40, 110, 40)),
            new("s1:rock", SceneryGame.SpyroTheDragon, "artisans", Wad("artisans"), 61, new(113, 104, 107)),
            new("s2:bark", SceneryGame.Spyro2, "Summer Forest", 15, 47, new(106, 79, 64)) { File = "pictures/s2-00-047.png" },
            new("s2:leaves", SceneryGame.Spyro2, "Summer Forest", 15, 48, new(83, 120, 51)) { File = "pictures/s2-00-048.png" },
            new("s1:other", SceneryGame.SpyroTheDragon, "darkhollow", Wad("darkhollow"), 9, new(90, 90, 90)),
        ];
        var rnd = new LevelRandom(77);
        int S1(SurfaceRole role) => role == SurfaceRole.Bark ? 0 : 1;
        int S2(SurfaceRole role) => role == SurfaceRole.Bark ? 3 : 4;
        var round = SpyroStructures.MakeTree(SpyroStructures.TreeKind.Round, 0, 0, 0, 240, 90, 0, rnd).ToList();
        var pieces = new List<SceneryPiece>
        {
            Piece("s1:test:0", SceneryGame.SpyroTheDragon, "artisans", SceneryKind.Tree, SceneryLook.Grassy, Faces(round, S1), true),
            Piece("s1:test:1", SceneryGame.SpyroTheDragon, "artisans", SceneryKind.Rock, SceneryLook.Grassy,
                Faces(SpyroStructures.Boulder(0, 0, 0, 110, 70, 0, rnd, SurfaceRole.Rock), _ => 2), true),
            Piece("s2:test:0", SceneryGame.Spyro2, "Summer Forest", SceneryKind.Tree, SceneryLook.Grassy,
                Faces(SpyroStructures.MakeTree(SpyroStructures.TreeKind.Round, 0, 0, 0, 260, 100, 1, rnd), S2), true),
            Piece("s1:test:2", SceneryGame.SpyroTheDragon, "darkhollow", SceneryKind.Tree, SceneryLook.Grassy,
                Faces(SpyroStructures.MakeTree(SpyroStructures.TreeKind.Round, 0, 0, 0, 200, 80, 2, rnd), _ => 5), false),
        };
        var painted = Enumerable.Range(0, 64 * 64).Select(i => new Rgba32((byte)(i % 64 * 3), (byte)(100 + i / 64), 40, 255)).ToArray();
        var made = new SceneryLibrary { Spyro1Levels = ["artisans"], Spyro2Levels = ["Summer Forest"], Pictures = pictures, Pieces = pieces };
        string folder = Path.Combine(temp, "library");
        made.Save(folder, new Dictionary<string, Rgba32[]> { ["s2:bark"] = painted, ["s2:leaves"] = painted });
        var library = SceneryLibrary.Load(folder);
        check(library != null && library.Pieces.Count == 4 && library.Pieces.Zip(pieces).All(p => p.First.Id == p.Second.Id && p.First.Kind == p.Second.Kind && p.First.Reviewed == p.Second.Reviewed
            && p.First.Faces.Count == p.Second.Faces.Count && p.First.Faces.Zip(p.Second.Faces).All(f => f.First.Solid == f.Second.Solid && f.First.Picture == f.Second.Picture))
            && File.Exists(library.PicturePath(library.Pictures[3])!), "scenery library: saved and read back whole, its Spyro 2 pictures beside it");
        if (library == null) return;
        // A library an older version of the editor made (its pieces' colours were not those they are lit with up close) is not
        // used: it is made again from the discs, in the background, before the next level.
        string aged = Path.Combine(temp, "aged"); made.Save(aged, new Dictionary<string, Rgba32[]> { ["s2:bark"] = painted, ["s2:leaves"] = painted });
        string agedFile = Directory.EnumerateFiles(aged, "*.json").Single(); string json = File.ReadAllText(agedFile);
        string older = System.Text.RegularExpressions.Regex.Replace(json, "\"[Vv]ersion\"\\s*:\\s*" + SceneryLibrary.CurrentVersion, m => m.Value.Replace(SceneryLibrary.CurrentVersion.ToString(), "5", StringComparison.Ordinal));
        File.WriteAllText(agedFile, older);
        check(older != json && SceneryLibrary.CurrentVersion > 5 && SceneryLibrary.Load(aged) == null, "scenery library: one made by 1.0.4 is made again, not used with its old colours");

        var options = new RandomLevelOptions { Seed = 3100, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "artisans" };
        var plain = RandomLevelGenerator.Generate(options, catalog, compile: false);
        // Spyro the Dragon's pieces (no texture slots for Spyro 2's pictures), compiled as Create BIN compiles them.
        var real = RandomLevelGenerator.Generate(options, catalog, scenery: library);
        var materialOf = (SceneryPicture p) => new AuthoredMaterial(p.Entry, p.Texture);
        var scenery = real.Scene.Surfaces.Where(s => s.Group != null).ToList();
        bool Has(RandomLevelResult r, SceneryPicture p) => r.Scene.Surfaces.Any(s => s.Material == materialOf(p) && s.Group != null);
        check(real.Report.Notes.Any(n => n.StartsWith("The games' own scenery stands in it", StringComparison.Ordinal)) && Has(real, pictures[1]) && Has(real, pictures[2]) && real.Report.Counts.GetValueOrDefault("tree") > 0,
            $"scenery: the library's trees and rocks stand in the level: {string.Join(" ", real.Report.Notes)}");
        check(real.Report.Notes.Any(n => n.Contains("texture slots", StringComparison.Ordinal)) && !real.Scene.Surfaces.Any(s => s.Material?.Image != null),
            "scenery: without texture slots Spyro 2's pieces stay out of a Spyro the Dragon level, and the report says so");
        // One group a piece, named by what it is; the report counts them.
        var groups = scenery.Select(s => s.Group!).Distinct().Where(g => g.StartsWith("tree ", StringComparison.Ordinal) || g.StartsWith("rock ", StringComparison.Ordinal)).ToList();
        var byName = groups.GroupBy(g => g[..g.LastIndexOf(' ')]).ToDictionary(g => g.Key, g => g.Count());
        check(groups.Count > 0 && byName.All(n => real.Report.Counts.GetValueOrDefault(n.Key) == n.Value) && groups.All(g => int.TryParse(g[(g.LastIndexOf(' ') + 1)..], out _)),
            $"scenery: each piece is one group named by what it is ({string.Join(", ", byName.Select(n => $"{n.Key} {n.Value}"))}), as the report counts them");
        check(!Has(real, pictures[5]), "scenery: a piece nobody looked at is never stood");
        check(scenery.Count(s => groups.Contains(s.Group!)) <= SpyroStructures.SceneryFaces + 60 && scenery.Where(s => pictures.Any(p => s.Material == materialOf(p))).Select(s => s.Material).Distinct().Count() <= SceneryPalette.MaxPictures,
            $"scenery: within the face budget ({scenery.Count}) and the pictures it may add");
        var again = RandomLevelGenerator.Generate(options, catalog, scenery: library);
        check(again.Scene.Fingerprint() == real.Scene.Fingerprint(), "scenery: the same seed and choices make the same level");
        var plainAgain = RandomLevelGenerator.Generate(options, catalog, compile: false);
        check(plainAgain.Scene.Fingerprint() == plain.Scene.Fingerprint() && !plain.Report.Notes.Any(n => n.Contains("games' own", StringComparison.Ordinal))
            && plain.Report.Counts.Keys.All(k => k is not ("crystal" or "palm" or "dead tree" or "bush")),
            "scenery: without a library the level is made with made trees, the same as before");
        // Solid as in their own game: the trunk is, the leaves are not.
        var tree = real.Scene.Surfaces.Where(s => s.Material == materialOf(pictures[0]) && s.Group != null).ToList();
        var leaves = real.Scene.Surfaces.Where(s => s.Material == materialOf(pictures[1]) && s.Group != null).ToList();
        check(tree.Count > 0 && tree.All(s => !s.NoCollision) && leaves.Count > 0 && leaves.All(s => s.NoCollision), "scenery: trunks are solid, leaves are not (as the piece was)");

        // With texture slots (as the editor gives them), both games: Spyro 2's pictures go into the level's own pictures.
        var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (10 + 2 * (k % 30), 100 + k))], Path.Combine(temp, "pictures"));
        var both = RandomLevelGenerator.Generate(options with { SceneryFrom = SceneryFrom.BothGames }, catalog, carriers, compile: false, scenery: library);
        var carried = both.Scene.Surfaces.Where(s => s.Group != null && s.Material?.Image != null).Select(s => s.Material!).Distinct().ToList();
        check(carried.Count > 0 && carried.All(m => m.Image!.StartsWith(Path.GetFullPath(carriers.Folder), StringComparison.Ordinal) && both.Pictures.Any(p => p.Path == m.Image && p.Pixels.Length == 64 * 64)),
            $"scenery: both games: Spyro 2's pictures carried by texture slots, written with the level's pictures ({carried.Count})");
        var mine = RandomLevelGenerator.Generate(options with { SceneryFrom = SceneryFrom.ThisGame }, catalog, carriers, compile: false, scenery: library);
        check(!mine.Scene.Surfaces.Any(s => s.Group != null && s.Material?.Image != null) && mine.Report.Notes.Any(n => n.StartsWith("The games' own", StringComparison.Ordinal)),
            "scenery: this game only: no Spyro 2 pieces in a Spyro the Dragon level");

        // The Spyro 2 tab: in Summer Forest's place its own pieces keep its own textures; in another level's place they bring
        // their pictures from the library; Spyro the Dragon's come by texture number.
        var host = RandomLevelGenerator.Generate(options with { ForGame = SceneryGame.Spyro2, HostLevel = "Summer Forest", SceneryFrom = SceneryFrom.BothGames }, catalog, compile: false, scenery: library);
        check(host.Scene.Surfaces.Any(s => s.Material == new AuthoredMaterial(15, 47) && s.Material.Image == null) && !host.Scene.Surfaces.Any(s => s.Group != null && s.Material?.Image != null),
            "scenery on the Spyro 2 tab: the level's own pieces keep its own textures");
        var away = RandomLevelGenerator.Generate(options with { ForGame = SceneryGame.Spyro2, HostLevel = "Glimmer", SceneryFrom = SceneryFrom.BothGames }, catalog, compile: false, scenery: library);
        check(away.Scene.Surfaces.Where(s => s.Material?.SourceWadEntry == 15).All(s => s.Material!.Image is { } image && File.Exists(image)) && away.Scene.Surfaces.Any(s => s.Material?.SourceWadEntry == 15),
            "scenery on the Spyro 2 tab: another level's pieces bring their pictures from the library");
        // A level that must use fewer textures gets fewer of the games' pictures (none at the least).
        var tight = RandomLevelGenerator.Generate(options, catalog, textureBudget: 16, compile: false, scenery: library);
        check(!tight.Report.Notes.Any(n => n.StartsWith("The games' own", StringComparison.Ordinal)) && tight.Report.Notes.Any(n => n.Contains("no room for more textures", StringComparison.Ordinal)),
            "scenery: a level with no room for more textures gets made trees, and says why");

        // (2026-12-21) Which rocks and trees a level stands: lumpy boulders in two sizes and no plain cones where there is a
        // choice; Misty Bog's painted posts at home only, no roots cut from trunks that go up into a sky; slim trees on islands.
        var all = SceneryLook.Grassy | SceneryLook.Dark | SceneryLook.Snowy | SceneryLook.Desert;
        List<SceneryFace> Stone(float r, float h, int picture) => Welded([(0, r, picture), (h * 0.6f, r * 0.8f, picture), (h, 0, picture)]);
        List<SceneryFace> Stem(float trunk, float crown) => Welded([(0, trunk, 0), (120, trunk, 0), (170, crown, 1), (260, crown, 1), (300, 0, 1)]);
        SceneryPiece Rock(string id, SceneryGame game, float r) => Piece(id, game, game == SceneryGame.Spyro2 ? "Colossus" : id.StartsWith("s1:stonehill", StringComparison.Ordinal) ? "stonehill" : "artisans", SceneryKind.Rock, all, Stone(r, r, 2), true);
        SceneryPiece Tree(string id, string level, float trunk, float crown) => Piece(id, SceneryGame.SpyroTheDragon, level, SceneryKind.Tree, all, Stem(trunk, crown), true);
        var mixed = new SceneryLibrary
        {
            Spyro1Levels = ["artisans"], Spyro2Levels = ["Colossus"], Pictures = pictures,
            Pieces = [Rock("s1:artisans:6", SceneryGame.SpyroTheDragon, 60), Rock("s1:artisans:13", SceneryGame.SpyroTheDragon, 70), Rock("s1:test:r", SceneryGame.SpyroTheDragon, 80), Rock("s1:stonehill:0", SceneryGame.SpyroTheDragon, 90),
                Rock("s2:01:0", SceneryGame.SpyroTheDragon, 90), Rock("s2:01:5", SceneryGame.SpyroTheDragon, 100), Rock("s2:01:7", SceneryGame.SpyroTheDragon, 80),
                Tree("s1:mistybog:9", "mistybog", 40, 60), Tree("s3:12:0", "mistybog", 90, 100), Tree("s1:test:slim", "mistybog", 30, 120), Tree("s1:test:slim2", "mistybog", 40, 140), Tree("s1:test:stump", "mistybog", 160, 200),
                Tree("s2:22:19", "mistybog", 75, 160)],
        };
        (List<string> Rocks, List<string> Trees) Stood(string look, LevelStyle style, bool off)
        {
            LevelPaint.Off = off;
            try
            {
                var c = Enumerable.Range(0, 12).Select(k => SceneryPalette.Choose(mixed, look, options with { Seed = k, Theme = look, Style = style, SceneryFrom = SceneryFrom.BothGames }, true, 40, new LevelRandom(k), kind: style, matching: LevelThemes.Find(look))!).ToList();
                return ([.. c.SelectMany(p => p.Rocks).Select(p => p.Id)], [.. c.SelectMany(p => p.Trees).Select(p => p.Id)]);
            }
            finally { LevelPaint.Off = false; }
        }
        var meadow = Stood("artisans", LevelStyle.Valley, false); var meadow0 = Stood("artisans", LevelStyle.Valley, true); var bog = Stood("mistybog", LevelStyle.Islands, false);
        bool Cone(string id) => id.StartsWith("s1:artisans:", StringComparison.Ordinal);
        bool Stump(string id) => id.StartsWith("s1:stonehill:", StringComparison.Ordinal);
        check(meadow0.Rocks.Any(Cone) && !meadow.Rocks.Any(Cone) && meadow0.Rocks.Any(Stump) && !meadow.Rocks.Any(Stump) && meadow.Rocks.Where(r => r.Contains(SceneryPalette.BoulderMark, StringComparison.Ordinal)).Distinct().Count() == 6,
            $"scenery: a level's rocks are lumpy boulders in two sizes ({string.Join(", ", meadow.Rocks.Distinct())}), not plain cones where it has a choice, nor another level's stumps of towers");
        check(meadow.Trees.Count > 0 && !meadow.Trees.Any(t => t is "s1:mistybog:9" or "s3:12:0") && bog.Trees.Contains("s1:mistybog:9") && bog.Trees.Contains("s2:22:19~bog-young") && !bog.Trees.Contains("s3:12:0") && !bog.Trees.Contains("s1:test:stump") && meadow.Trees.Contains("s1:test:stump"),
            $"scenery: painted posts stand in their own bog only, a stump all trunk not on its islands ({string.Join(", ", bog.Trees.Distinct())}; a valley: {string.Join(", ", meadow.Trees.Distinct())})");

        // A boulder stands in the ground: the lumps are narrower at the foot than in the middle (their own level sets them half in), so
        // stood on a floor they hung over it. At most two together, and as the rock they lie under is drawn there.
        var lumps = new SceneryLibrary
        {
            Spyro1Levels = ["artisans"], Spyro2Levels = ["Colossus"], Pictures = pictures,
            Pieces = [.. new[] { "s2:01:0", "s2:01:5", "s2:01:7" }.Select(id => Piece(id, SceneryGame.SpyroTheDragon, "Colossus", SceneryKind.Rock, all, Welded([(0, 50, 2), (44, 80, 2), (90, 30, 2), (96, 0, 2)]), true)), Rock("s1:test:r", SceneryGame.SpyroTheDragon, 80)],
        };
        var gorge = RandomLevelGenerator.Generate(options with { Seed = 2, Theme = "drycanyon", Style = LevelStyle.Canyon, SceneryFrom = SceneryFrom.BothGames }, catalog, compile: false, scenery: lumps).Scene.Surfaces;
        var ground = gorge.Where(s => s.Group == null && s.Kind == null && LevelPaint.Normal(s.Vertices) is var n && n.Z * n.Z > 0.4 * (n.X * n.X + n.Y * n.Y + n.Z * n.Z)).Select(s => s.Vertices).ToList();
        var stones = gorge.Where(s => s.Group != null && s.Group.StartsWith("rock ", StringComparison.Ordinal) && s.Material == materialOf(pictures[2])).GroupBy(s => s.Group!).Select(g => (Corners: g.SelectMany(s => s.Vertices).Distinct().ToList(), Faces: g.ToList())).Where(g => g.Faces.Count > 0).ToList();
        static float? HeightOn(Vector3f[] v, float x, float y)
        {
            for (int k = 2; k < v.Length; k++)
            {
                var (a, b, c) = (v[0], v[k - 1], v[k]); double d = (b.Y - c.Y) * (double)(a.X - c.X) + (c.X - b.X) * (double)(a.Y - c.Y); if (Math.Abs(d) < 1e-6) continue;
                double u = ((b.Y - c.Y) * (double)(x - c.X) + (c.X - b.X) * (double)(y - c.Y)) / d, w = ((c.Y - a.Y) * (double)(x - c.X) + (a.X - c.X) * (double)(y - c.Y)) / d;
                if (u >= -1e-4 && w >= -1e-4 && u + w <= 1 + 1e-4) return (float)(u * a.Z + w * b.Z + (1 - u - w) * c.Z);
            }
            return null;
        }
        int hang = 0, undercut = 0, crowd = 0, odd = 0; double Hue(ColorRgba c) => (c.R - c.B) / (double)Math.Max(1, c.R + c.G + c.B);
        foreach (var (corners, faces) in stones)
        {
            float cx = corners.Average(c => c.X), cy = corners.Average(c => c.Y); double Out(Vector3f c) => Math.Sqrt((c.X - cx) * (c.X - cx) + (c.Y - cy) * (c.Y - cy));
            // (A foot with no floor over or under it is in the wall the boulder lies against.)
            var under = corners.Where(c => ground.Select(f => HeightOn(f, c.X, c.Y)).OfType<float>().Where(z => Math.Abs(z - c.Z) < 100).ToList() is var z && (z.Count == 0 || z.Max() >= c.Z)).ToList();
            if (under.Count < 3) hang++;
            // (Out as far below the ground as above it, whichever way.)
            else if (corners.Any(c => !under.Contains(c) && Out(c) > 20 && under.Max(f => ((f.X - cx) * (c.X - cx) + (f.Y - cy) * (c.Y - cy)) / Out(c)) < 0.75 * Out(c))) undercut++;
            if (stones.Count(o => Math.Abs(o.Corners.Average(c => c.X) - cx) < 400 && Math.Abs(o.Corners.Average(c => c.Y) - cy) < 400) > 2) crowd++;
            var rock = gorge.Where(s => s.Group == null && s.Kind == null && s.Job is { } job && TextureNature.IsRockJob(job) && Math.Abs(s.Vertices.Average(v => v.X) - cx) < 500 && Math.Abs(s.Vertices.Average(v => v.Y) - cy) < 500).SelectMany(s => s.DistantColors ?? []).ToList();
            if (rock.Count > 0 && Math.Abs(Hue(TextureCoherence.Mean(rock)) - Hue(TextureCoherence.Mean(faces.SelectMany(f => f.DistantColors!)))) > 0.08) odd++;
        }
        check(stones.Count is >= 2 and <= 24 && hang == 0 && undercut <= stones.Count / 10 && crowd == 0 && odd <= stones.Count / 5,
            $"scenery: a canyon's boulders stand in the ground, none over it ({hang} of {stones.Count}) nor narrower there than above it ({undercut}), never three together ({crowd}), in the colour of the rock round them ({odd} not)");

        // What stands on the top of a wall has it under all of its foot. A wall's top is narrower than most towers: those stand on the yard's
        // floor with the wall running into them, higher than it still.
        var towers = new SceneryLibrary { Spyro1Levels = ["artisans"], Pictures = pictures, Pieces = [Piece("s1:test:tower", SceneryGame.SpyroTheDragon, "townsquare", SceneryKind.Tower, all, Welded([(0, 170, 2), (520, 150, 2), (620, 0, 2)]), true), Tree("s1:test:broad", "mistybog", 90, 130)] };
        (int Stand, int Hang) Feet(string look, LevelStyle style, long seed, bool off)
        {
            LevelPaint.Off = off;
            try
            {
                var level = RandomLevelGenerator.Generate(options with { Seed = seed, Theme = look, Style = style }, catalog, compile: false, scenery: towers).Scene.Surfaces;
                var floor = level.Where(s => s.Group == null && LevelPaint.Normal(s.Vertices) is var n && n.Z * n.Z > 0.5 * (n.X * n.X + n.Y * n.Y + n.Z * n.Z)).Select(s => s.Vertices).ToList();
                float? Over(Vector3f[] v, Vector3f p)
                {
                    for (int k = 2; k < v.Length; k++)
                    {
                        var (a, b, c) = (v[0], v[k - 1], v[k]); double d = (b.Y - c.Y) * (double)(a.X - c.X) + (c.X - b.X) * (double)(a.Y - c.Y); if (Math.Abs(d) < 1e-6) continue;
                        double u = ((b.Y - c.Y) * (double)(p.X - c.X) + (c.X - b.X) * (double)(p.Y - c.Y)) / d, w = ((c.Y - a.Y) * (double)(p.X - c.X) + (a.X - c.X) * (double)(p.Y - c.Y)) / d;
                        if (u >= -1e-4 && w >= -1e-4 && u + w <= 1 + 1e-4) return (float)(u * a.Z + w * b.Z + (1 - u - w) * c.Z);
                    }
                    return null;
                }
                int stand = 0, hang = 0;
                foreach (var g in level.Where(s => s.Group != null && (s.Group.StartsWith("tower ", StringComparison.Ordinal) || s.Group.StartsWith("tree ", StringComparison.Ordinal))).GroupBy(s => s.Group))
                {
                    var corners = g.SelectMany(s => s.Vertices).Distinct().ToList(); float foot = corners.Min(v => v.Z); stand++;
                    if (corners.Where(v => v.Z < foot + 20).Any(v => floor.Select(f => Over(f, v)).OfType<float>().ToList() is { Count: > 0 } under && under.All(z => z < foot - 12))) hang++;
                }
                return (stand, hang);
            }
            finally { LevelPaint.Off = false; }
        }
        var walls = new (string Look, LevelStyle Style, long Seed)[] { ("townsquare", LevelStyle.Castle, 4), ("townsquare", LevelStyle.Castle, 7), ("drycanyon", LevelStyle.Canyon, 2), ("drycanyon", LevelStyle.Canyon, 5) };
        var on = walls.Select(w => Feet(w.Look, w.Style, w.Seed, false)).ToList(); var before = walls.Select(w => Feet(w.Look, w.Style, w.Seed, true)).ToList();
        check(on.Sum(f => f.Stand) >= 4 && on.Sum(f => f.Hang) == 0 && before.Sum(f => f.Hang) > 0,
            $"scenery: no tower or tree on a wall's narrow top hangs over its edge ({on.Sum(f => f.Hang)} of {on.Sum(f => f.Stand)}; the old way {before.Sum(f => f.Hang)} of {before.Sum(f => f.Stand)})");

        // The cutter finds a thing welded to no land and sorts it: a tree on a ground of quads, a rock beside it.
        var level = new List<CutFace>();
        for (int i = 0; i < 12; i++)
            for (int j = 0; j < 12; j++)
                level.Add(new([new(i * 128 + 128, j * 128 + 128, 0), new(i * 128, j * 128 + 128, 0), new(i * 128, j * 128, 0), new(i * 128 + 128, j * 128, 0)], 9, [new(128, 128, 128), new(128, 128, 128), new(128, 128, 128), new(128, 128, 128)], false, false, true));
        // A tree welded as the games' are: a trunk whose top ring is its crown's bottom ring.
        var pine = Welded([(0, 26, 0), (100, 24, 0), (140, 110, 1), (230, 100, 1), (270, 60, 1), (285, 0, 1)]);
        foreach (var f in pine) level.Add(new([.. f.Corners.Select(v => v with { X = v.X + 700, Y = v.Y + 700 })], f.Picture, f.Paint, false, false, f.Solid));
        foreach (var f in pieces[1].Faces) level.Add(new([.. f.Corners.Select(v => v with { X = v.X + 300, Y = v.Y + 1200 })], f.Picture, f.Paint, false, false, f.Solid));
        var cut = SceneryCutter.Cut(level, _ => true);
        check(cut.Count == 2 && cut.Any(c => c.Faces.Count == pine.Count) && cut.Any(c => c.Faces.Count == pieces[1].Faces.Count),
            $"scenery cutter: the tree and the rock standing on a ground are cut out whole ({string.Join(", ", cut.Select(c => c.Faces.Count))})");
        ColorRgba Colour(int p) => p switch { 0 => new(90, 60, 30), 1 => new(50, 140, 50), _ => new(120, 116, 112) };
        var kinds = cut.OrderByDescending(c => c.Height).Select(c => SceneryClassifier.Kind(SceneryClassifier.Measure(c, Colour))).ToList();
        check(kinds.SequenceEqual([SceneryKind.Tree, SceneryKind.Rock]), $"scenery sorting: a tree is a tree and a rock a rock ({string.Join(", ", kinds)})");
    }
}
