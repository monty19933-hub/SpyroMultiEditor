using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>The games' own buildings in random levels and Year of the Dragon as the library's third game, checked without
/// the discs (2026-11-21): a library of made shapes stands in for the one made from the user's three discs (a house, a
/// tower, a temple, a pillar of "Year of the Dragon" with pictures painted here, Spyro the Dragon's by texture number), so
/// the library's file, the palette's buildings, the planner's house blocks, the generator's last-resort made buildings,
/// the counts, the budgets and the cutter's buildings pass are all exercised in the gate.</summary>
internal static class SceneryBuildingCases
{
    /// <summary>Faces between rings stacked upward (height, radius, picture), six sides, solid.</summary>
    private static List<SceneryFace> Rings((float Z, float R, int Picture)[] rings)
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

    private static SceneryPiece Piece(string id, SceneryGame game, string level, SceneryKind kind, SceneryLook look, List<SceneryFace> faces)
    {
        var corners = faces.SelectMany(f => f.Corners).ToList();
        float r = corners.Max(v => MathF.Sqrt(v.X * v.X + v.Y * v.Y)), h = corners.Max(v => v.Z);
        float trunk = corners.Where(v => v.Z <= 0.15f * h).Max(v => MathF.Sqrt(v.X * v.X + v.Y * v.Y));
        return new(id, game, level, level, kind, look, faces, r, h, trunk, 1, new(1000, 1000, 0)) { Reviewed = true, Front = 0, HalfWidth = r, HalfDepth = r };
    }

    private static void TowerCases(Action<bool, string> check)
    {
        var tower = Rings([(0, 126, 0), (90, 104, 1), (180, 82, 2), (270, 76, 3), (360, 68, 4), (500, 0, 5)]);
        // The old castle hid more than half the foundation and one upper wall. In the
        // library the origin is the centre of the visible fragment, offset from the axis.
        var clipped = tower.Where((_, i) => i < 2 || i is >= 6 and <= 8 || i >= 13)
            .Select(f => f with { Corners = [.. f.Corners.Select(v => new Vector3f(v.X - 25, v.Y + 60, v.Z))] }).ToList();
        var input = Piece("test", SceneryGame.SpyroTheDragon, "test", SceneryKind.Tower, SceneryLook.Castle, clipped);
        var fixedTower = TowerGeometry.Freestanding(input);
        check(fixedTower.Faces.Count == tower.Count && clipped.Count == 22 && fixedTower.Pictures.SetEquals(input.Pictures),
            "standalone shaft restores missing sides without altering its library or adding texture slots");
        for (int z = 0; z <= 360; z += 90)
        {
            var points = fixedTower.Faces.SelectMany(f => f.Corners).Where(v => v.Z == z).Distinct().ToArray();
            check(points.Length == 6 && points.Average(v => v.X) == 0 && points.Average(v => v.Y) == 0 &&
                fixedTower.Faces.Count(f => f.Corners.Min(v => v.Z) == z && f.Picture == 1 + z / 90 && f.Solid) == 6,
                $"shaft at {z} has six centred sides with the right course, texture and collision");
        }
        check(ReferenceEquals(TowerGeometry.Freestanding(fixedTower), fixedTower), "complete tower is idempotent");
        // How deep a building stands: a hut that widens from a ring its level keeps in the earth, one cut from a slope, and one
        // that already stands flat.
        SceneryPiece Hut(List<SceneryFace> faces) => Piece("hut", SceneryGame.Spyro2, "test", SceneryKind.Hut, SceneryLook.Grassy, faces);
        var ring = SceneryStanding.Grounded(Hut(Rings([(0, 160, 0), (50, 200, 1), (202, 150, 2), (354, 100, 3), (506, 0, 4)]))); var flat = Hut(tower);
        var slope = SceneryStanding.Grounded(Hut([.. tower.Select(f => f with { Corners = [.. f.Corners.Select(v => v.Z == 0 && v.X > 0 ? new Vector3f(v.X, v.Y, 40) : v)] })]));
        var foot = ring.Faces.SelectMany(f => f.Corners).Where(v => v.Z == 0).ToList();
        check(ring.Height == 456 && ring.Faces.All(f => f.Corners.All(v => v.Z >= 0)) && foot.Count > 0 && foot.All(v => Math.Abs(MathF.Sqrt(v.X * v.X + v.Y * v.Y) - 200) < 2)
            && slope.Height == 460 && slope.Faces.Min(f => f.Corners.Min(v => v.Z)) == -40 && ReferenceEquals(SceneryStanding.Grounded(flat), flat),
            "a hut stands on its widest ring, one cut from a slope as deep as its uneven foot, a flat one as it is");
        // A side missing (its roof would hang in the air seen from there), and a round room seen from outside.
        var half = Piece("half", SceneryGame.Spyro2, "test", SceneryKind.Tower, SceneryLook.Castle, [.. tower.Where((_, i) => i >= 24 || i % 6 < 3)]);
        var room = Piece("room", SceneryGame.Spyro2, "test", SceneryKind.Tower, SceneryLook.Castle, [.. tower.Select(f => f with { FrontReversed = !f.FrontReversed })]);
        check(SceneryStanding.Bare(fixedTower) == 0 && SceneryStanding.Free(fixedTower) && SceneryStanding.Bare(half) > 0.3 && !SceneryStanding.Free(half) && SceneryStanding.Bare(room) > 0.9 && !SceneryStanding.Free(room),
            $"a building may stand in the open only with walls all round ({SceneryStanding.Bare(half):0.00} of a half tower and {SceneryStanding.Bare(room):0.00} of a room are bare)");
        // The same two mended: the backs that show in the half are drawn too, the room is turned round (closed, so no back shows);
        // a piece not on the lists stays.
        var whole = SceneryStanding.Mended(half with { Id = "s1:artisans:b9" }); var outside = SceneryStanding.Mended(room with { Id = "s1:artisans:12" });
        check(SceneryStanding.Free(whole) && SceneryStanding.Free(outside) && outside.Faces.Zip(tower).All(x => x.First.FrontReversed == x.Second.FrontReversed && !x.First.TwoSided) && whole.Faces.Any(f => f.TwoSided) && ReferenceEquals(SceneryStanding.Mended(half), half),
            $"a tower cut from a wall gets the backs that show ({whole.Faces.Count(f => f.TwoSided)} of {whole.Faces.Count} walls), and a round room is turned round into a building");
        void Reject(SceneryPiece piece, string why) => check(ReferenceEquals(piece, TowerGeometry.Freestanding(piece)), why);
        Reject(input with { Reviewed = false }, "unreviewed scenery is unchanged");
        Reject(input with { Kind = SceneryKind.Arch }, "a passage stays open");
        Reject(input with { Faces = clipped.SkipLast(1).ToList() }, "partial roofs are not regular shafts");
        Reject(input with { Faces = [.. clipped, clipped[0]] }, "duplicate faces are ambiguous");
        Reject(input with { Faces = [clipped[0] with { Solid = false }, .. clipped.Skip(1)] }, "non-solid detail is left alone");
        Reject(input with { Faces = tower.Where((_, i) => i != 1).ToList() }, "a single door stays open");
        Reject(input with { Radius = 70 }, "repair cannot enlarge the reserved footprint");
        var placed = SpyroStructures.PlaceReal(fixedTower, 150, 200, 50, 0.31, 10, "tower 1").ToList();
        var other = placed[0] with { Tower = false, Group = "rock 1" };
        var pieces = placed.Append(other).ToList();
        int[] sectors = [.. pieces.Select((_, i) => i % 2)];
        int[] original = [.. sectors];
        TowerGeometry.KeepTogether(pieces, sectors, 2, 2);
        check(sectors.SequenceEqual(original), "a full sector budget preserves the grid");
        TowerGeometry.KeepTogether(pieces, sectors, 2, 3);
        check(sectors.Take(placed.Count).Distinct().Count() == 1 && sectors[^1] != sectors[0] && sectors.Max() == 1,
            "a spare sector protects the whole shaft, leaving the adjacent rock separate and sector numbers dense");
        var oversized = Enumerable.Repeat(placed[0], 128).ToList();
        int[] packed = [.. oversized.Select((_, i) => i % 2)];
        TowerGeometry.KeepTogether(oversized, packed, 2, 3);
        check(packed.Distinct().Count() == 2, "a shaft over the distant mesh budget stays on the grid");
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        TowerCases(check);
        int Wad(string key) => catalog.FindByKey(key)!.SourceWadEntry;
        SceneryPicture[] pictures =
        [
            new("s1:rock", SceneryGame.SpyroTheDragon, "artisans", Wad("artisans"), 61, new(113, 104, 107)),
            new("s1:brick", SceneryGame.SpyroTheDragon, "artisans", Wad("artisans"), 21, new(150, 120, 110)),
            new("s3:wall", SceneryGame.YearOfTheDragon, "Sunny Villa", 99, 10, new(200, 170, 120)) { File = "pictures/s3-01-010.png" },
            new("s3:roof", SceneryGame.YearOfTheDragon, "Sunny Villa", 99, 11, new(170, 70, 50)) { File = "pictures/s3-01-011.png" },
        ];
        const SceneryLook G = SceneryLook.Grassy | SceneryLook.Castle;
        var pieces = new List<SceneryPiece>
        {
            // A Spyro the Dragon tower (round, its cone roof of brick), a Year of the Dragon house and temple, a pillar.
            Piece("s1:test:b0", SceneryGame.SpyroTheDragon, "artisans", SceneryKind.Tower, G, Rings([(0, 90, 0), (380, 90, 0), (400, 120, 1), (540, 0, 1)])),
            Piece("s3:01:b0", SceneryGame.YearOfTheDragon, "Sunny Villa", SceneryKind.House, G, Rings([(0, 140, 2), (220, 140, 2), (330, 0, 3)])),
            Piece("s3:01:b1", SceneryGame.YearOfTheDragon, "Sunny Villa", SceneryKind.Temple, G, Rings([(0, 190, 2), (480, 150, 2), (690, 0, 3)])),
            Piece("s3:01:3", SceneryGame.YearOfTheDragon, "Sunny Villa", SceneryKind.Statue, G, Rings([(0, 40, 2), (260, 40, 2), (280, 0, 3)])),
        };
        var painted = Enumerable.Range(0, 64 * 64).Select(i => new Rgba32((byte)(i % 64 * 3), (byte)(100 + i / 64), 40, 255)).ToArray();
        var made = new SceneryLibrary { Spyro1Levels = ["artisans"], YearOfTheDragonLevels = ["Sunny Villa"], Pictures = pictures, Pieces = pieces };
        string folder = Path.Combine(temp, "buildings");
        made.Save(folder, new Dictionary<string, Rgba32[]> { ["s3:wall"] = painted, ["s3:roof"] = painted });
        var library = SceneryLibrary.Load(folder);
        check(library != null && library.YearOfTheDragonLevels.SequenceEqual(["Sunny Villa"]) && library.Pieces.Count == 4
            && library.Pieces.Zip(pieces).All(p => p.First.Front == p.Second.Front && p.First.HalfWidth == p.Second.HalfWidth && p.First.Game == p.Second.Game && p.First.Building == p.Second.Building)
            && File.Exists(library.PicturePath(library.Pictures[2])!) && library.Summary()[0].Contains("from Year of the Dragon's 1", StringComparison.Ordinal),
            "scenery library: Year of the Dragon's pieces, their pictures and the buildings' fronts and footprints saved and read back");
        if (library == null) return;

        var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (10 + 2 * (k % 30), 100 + k))], Path.Combine(temp, "building-pictures"));
        // A valley with houses, walls and towers asked for: the first seed whose plan builds houses.
        RandomLevelOptions? options = null; RandomLevelResult? all = null;
        for (long seed = 4100; seed < 4130 && all == null; seed++)
        {
            // (Anything goes: the made-up pieces' colours are not the look's; TexturePathCases checks the matching.)
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "artisans", Houses = true, Walls = true, SceneryFrom = SceneryFrom.AllGames, TextureMix = TextureMix.AnythingGoes };
            var r = RandomLevelGenerator.Generate(o, catalog, carriers, compile: false, scenery: library);
            if (r.Report.Counts.GetValueOrDefault("house") > 0 && r.Report.Counts.GetValueOrDefault("tower") > 0) { options = o; all = r; }
        }
        check(all != null, "buildings: a valley with houses and towers asked for has them");
        if (all == null || options == null) return;
        var groups = all.Scene.Surfaces.Where(s => s.Group != null).GroupBy(s => s.Group!).ToDictionary(g => g.Key, g => g.ToList());
        int Groups(string what) => groups.Keys.Count(g => g.StartsWith(what + " ", StringComparison.Ordinal) && int.TryParse(g[(what.Length + 1)..], out _));
        int houses = all.Report.Counts["house"], realHouses = Groups("house"), madeHouses = all.Report.MadeScenery.GetValueOrDefault("house");
        check(realHouses > 0 && realHouses + madeHouses == houses && madeHouses < houses,
            $"buildings: the plan's houses are the games' own ({realHouses} of {houses}; made {madeHouses}: {string.Join(", ", all.Report.MadeWhy.Select(w => $"{w.Key} {w.Value}"))})");
        int towers = all.Report.Counts["tower"], realTowers = Groups("tower"), madeTowers = all.Report.MadeScenery.GetValueOrDefault("tower");
        check(realTowers > 0 && realTowers + madeTowers == towers, $"buildings: towers are the games' own where they fit ({realTowers} of {towers}; made {madeTowers})");
        check(all.Report.RealScenery.Keys.Any(k => k.EndsWith("(Year of the Dragon)", StringComparison.Ordinal)) && all.Report.RealScenery.Keys.Any(k => k.EndsWith("(Spyro the Dragon)", StringComparison.Ordinal))
            && all.Report.Notes.Any(n => n.StartsWith("The games' own scenery stands in it", StringComparison.Ordinal) && n.Contains("(Year of the Dragon)", StringComparison.Ordinal)),
            $"buildings: all three games: Year of the Dragon's and Spyro the Dragon's stand, the report names them ({string.Join(", ", all.Report.RealScenery.Select(r => $"{r.Key} {r.Value}"))})");
        // Walls solid: every upright face of a house group collides (Spyro bumps into it).
        static bool Upright(AuthoredSurface s)
        {
            var v = s.Vertices;
            float ux = v[1].X - v[0].X, uy = v[1].Y - v[0].Y, uz = v[1].Z - v[0].Z, wx = v[2].X - v[0].X, wy = v[2].Y - v[0].Y, wz = v[2].Z - v[0].Z;
            float nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx;
            return Math.Abs(nz) < 0.5f * MathF.Sqrt(nx * nx + ny * ny + nz * nz);
        }
        var houseFaces = groups.Where(g => g.Key.StartsWith("house ", StringComparison.Ordinal)).SelectMany(g => g.Value).ToList();
        check(houseFaces.Count > 0 && houseFaces.Where(Upright).All(s => !s.NoCollision), "buildings: a house's walls are solid");
        // Standing on its block laid flat at its room's floor: the house's lowest corners are at the floor under it (within a step).
        bool OnFloor(List<AuthoredSurface> faces)
        {
            float lowest = faces.Min(s => s.Vertices.Min(v => v.Z));
            float cx = faces.Average(s => s.Vertices.Average(v => v.X)), cy = faces.Average(s => s.Vertices.Average(v => v.Y));
            var floor = all.Scene.Surfaces.Where(s => s.Group == null && !Upright(s) && s.Vertices.Min(v => v.X) <= cx && s.Vertices.Max(v => v.X) >= cx && s.Vertices.Min(v => v.Y) <= cy && s.Vertices.Max(v => v.Y) >= cy)
                .Select(s => s.Vertices.Average(v => v.Z)).ToList();
            return floor.Count > 0 && floor.Any(z => Math.Abs(z - (lowest + 6)) <= 16);
        }
        check(groups.Where(g => g.Key.StartsWith("house ", StringComparison.Ordinal)).All(g => OnFloor(g.Value)), "buildings: each house stands on its block laid flat at its room's floor (nothing floating, nothing sunk)");
        // Random objects keep out of the buildings: no gem or thing inside one (within half its width of its middle, under
        // its top).
        var scatter = RandomLevelCases.Scatter(all.Scene, 101, 400, LevelDifficulty.Medium);
        var inside = new List<string>();
        foreach (var (name, faces) in groups.Where(g => !g.Key.StartsWith("tree ", StringComparison.Ordinal) && !g.Key.StartsWith("rock ", StringComparison.Ordinal)))
        {
            var corners = faces.SelectMany(f => f.Vertices).ToList();
            float cx = corners.Average(v => v.X), cy = corners.Average(v => v.Y), top = corners.Max(v => v.Z);
            float r = corners.Max(v => MathF.Sqrt((v.X - cx) * (v.X - cx) + (v.Y - cy) * (v.Y - cy)));
            bool In(Vector3f p) => MathF.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy)) < 0.5f * r && p.Z < top - 10;
            inside.AddRange(scatter.Items.Where(i => In(i.Position)).Select(i => $"{i.Kind} in {name}"));
            inside.AddRange(scatter.Gems.Where(g => In(g.Position)).Select(_ => $"gem in {name}"));
        }
        check(inside.Count == 0 && scatter.Gems.Count > 0, $"buildings: random objects keep out of them ({scatter.Gems.Count} gems, {scatter.Items.Count} things; {string.Join(", ", inside.Take(5))})");
        // Year of the Dragon's pictures ride in the level's carrier slots, written with its pictures.
        var yotd = all.Scene.Surfaces.Where(s => s.Group != null && s.Material?.Image is { } image && image.Contains("-yotd-", StringComparison.Ordinal)).Select(s => s.Material!).Distinct().ToList();
        check(yotd.Count > 0 && yotd.All(m => all.Pictures.Any(p => p.Path == m.Image)), $"buildings: Year of the Dragon's pictures carried by texture slots in a Spyro the Dragon level ({yotd.Count})");
        int buildingFaces = groups.Where(g => !g.Key.StartsWith("tree ", StringComparison.Ordinal) && !g.Key.StartsWith("rock ", StringComparison.Ordinal)).Sum(g => g.Value.Count);
        check(buildingFaces <= SceneryPalette.BuildingFaces(options.Size), $"buildings: within the buildings' face budget ({buildingFaces} of {SceneryPalette.BuildingFaces(options.Size)})");
        var again = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: library);
        check(again.Scene.Fingerprint() == all.Scene.Fingerprint(), "buildings: the same seed and choices make the same level");
        // The first two games only (as before Year of the Dragon came in): none of its pieces.
        var both = RandomLevelGenerator.Generate(options with { SceneryFrom = SceneryFrom.BothGames }, catalog, carriers, compile: false, scenery: library);
        check(!both.Report.RealScenery.Keys.Any(k => k.EndsWith("(Year of the Dragon)", StringComparison.Ordinal)) && !both.Scene.Surfaces.Any(s => s.Material?.Image?.Contains("-yotd-", StringComparison.Ordinal) == true),
            "buildings: Spyro the Dragon and Spyro 2 only: no Year of the Dragon pieces");
        var mine = RandomLevelGenerator.Generate(options with { SceneryFrom = SceneryFrom.ThisGame }, catalog, carriers, compile: false, scenery: library);
        check(mine.Report.RealScenery.Keys.All(k => k.EndsWith("(Spyro the Dragon)", StringComparison.Ordinal)) && !mine.Scene.Surfaces.Any(s => s.Group != null && s.Material?.Image != null),
            "buildings: this game only: only Spyro the Dragon's own");
        // No pictures to spare for buildings (the editor's last step when textures do not fit): made buildings, counted.
        var tight = RandomLevelGenerator.Generate(options, catalog, carriers, textureBudget: RandomLevelGenerator.TerrainTextures, compile: false, scenery: library);
        check(Groups2(tight, "house") == 0 && tight.Report.Counts.GetValueOrDefault("house") == tight.Report.MadeScenery.GetValueOrDefault("house")
            && (tight.Report.Counts.GetValueOrDefault("house") == 0 || tight.Report.MadeWhy.Count > 0),
            $"buildings: with no pictures to spare the level's buildings are made ones, counted and explained ({string.Join(", ", tight.Report.MadeWhy.Select(w => $"{w.Key} {w.Value}"))})");
        // Without a library: as before (made houses and towers, nothing of the games').
        var plain = RandomLevelGenerator.Generate(options, catalog, compile: false);
        check(plain.Report.RealScenery.Count == 0 && plain.Report.MadeScenery.GetValueOrDefault("house") == plain.Report.Counts.GetValueOrDefault("house")
            && !plain.Scene.Surfaces.Any(s => s.Group?.StartsWith("house ", StringComparison.Ordinal) == true),
            "buildings: without a library the level's houses and towers are made, as before");
        // The Spyro 2 tab: Year of the Dragon's pictures come in as new textures from the library's files.
        var s2 = RandomLevelGenerator.Generate(options with { ForGame = SceneryGame.Spyro2, HostLevel = "Glimmer" }, catalog, compile: false, scenery: library);
        var s2yotd = s2.Scene.Surfaces.Where(s => s.Material?.SourceWadEntry == 99).ToList();
        check(s2yotd.Count > 0 && s2yotd.All(s => s.Material!.Image is { } image && File.Exists(image)), "buildings on the Spyro 2 tab: Year of the Dragon's pieces bring their pictures from the library");

        // The cutter's buildings pass: a house too big for the small pieces' cut (more than 160 faces) standing on a ground is
        // cut out whole as a building, and only by that pass.
        var level = new List<CutFace>();
        var grey = new ColorRgba(128, 128, 128);
        for (int i = 0; i < 16; i++)
            for (int j = 0; j < 16; j++)
                level.Add(new([new(i * 128 + 128, j * 128 + 128, 0), new(i * 128, j * 128 + 128, 0), new(i * 128, j * 128, 0), new(i * 128 + 128, j * 128, 0)], 9, [grey, grey, grey, grey], false, false, true));
        // Its walls in rows of 24 sides, eight rows up, a cone roof: 216 faces, 700 across.
        int sides = 24;
        Vector3f W(int row, int k, float r) => new(MathF.Round(1000 + r * MathF.Cos(k % sides * 2 * MathF.PI / sides)), MathF.Round(1000 + r * MathF.Sin(k % sides * 2 * MathF.PI / sides)), row < 9 ? row * 40 : 520);
        for (int row = 0; row < 9; row++)
            for (int k = 0; k < sides; k++)
                level.Add(row < 8
                    ? new([W(row + 1, k + 1, 350), W(row + 1, k, 350), W(row, k, 350), W(row, k + 1, 350)], 1, [grey, grey, grey, grey], false, false, true)
                    : new([new(1000, 1000, 520), W(8, k, 350), W(8, k + 1, 350)], 2, [grey, grey, grey], false, false, true));
        var small = SceneryCutter.Cut(level, _ => true);
        var big = SceneryCutter.Cut(level, _ => true, rules: CutRules.Structures);
        check(!small.Any(c => c.Faces.Count >= 200) && big.Count == 1 && big[0].Faces.Count == 8 * sides + sides && big[0].Radius >= 340 && big[0].HalfWidth > 0,
            $"scenery cutter: a building too big for the small pieces' cut is cut whole by the buildings' pass ({string.Join(", ", big.Select(c => c.Faces.Count))})");
    }

    private static int Groups2(RandomLevelResult r, string what) => r.Scene.Surfaces.Where(s => s.Group?.StartsWith(what + " ", StringComparison.Ordinal) == true).Select(s => s.Group).Distinct().Count();
}
