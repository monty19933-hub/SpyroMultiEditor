using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Matching textures and levels without paths (2026-11-22), checked without the discs: the texture coherence measure
/// on made-up swatches and on levels; a mix of looks only where the rock matches; the games' pieces of a look's family, at
/// most three levels' worth, and a piece that would clash painted with the level's own textures; "anything goes" and
/// "always" making the levels as they were; the route each kind of level takes as often as the games' own levels of the kind
/// (LevelKinds.RouteShares); levels without paths: no trodden faces, open ground with gems in lines and plazas, every floor
/// still reached, the level otherwise the one it is with paths; paved roads in the look's paving.</summary>
internal static class TexturePathCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        Measure(check);
        Mixes(check, temp);
        Scenery(catalog, check, temp);
        Routes(catalog, check);
    }

    private static void Measure(Action<bool, string> check)
    {
        static ColorRgba C(int r, int g, int b) => new((byte)r, (byte)g, (byte)b);
        check(TextureCoherence.Lab(C(255, 255, 255)).L is > 99 and < 101 && TextureCoherence.Lab(C(0, 0, 0)).L < 1 && TextureCoherence.DeltaE(C(60, 120, 50), C(60, 120, 50)) == 0,
            "coherence: colours in CIELAB, white 100 and black 0");
        check(TextureCoherence.Drawn(C(100, 80, 60), C(128, 128, 128)) == C(100, 80, 60) && TextureCoherence.Drawn(C(100, 80, 60), C(64, 64, 64)) == C(50, 40, 30),
            "coherence: a texture is drawn at its own colour under a paint of 128, darker under less");
        // One level's textures: a green ground, brown paths, grey rock, and water (left out).
        var real = new[]
        {
            new TextureSwatch("s1:stonehill", SceneryGame.SpyroTheDragon, "floor", 600, C(60, 120, 50)), new TextureSwatch("s1:stonehill", SceneryGame.SpyroTheDragon, "floor", 120, C(120, 95, 70)),
            new TextureSwatch("s1:stonehill", SceneryGame.SpyroTheDragon, "rock", 300, C(110, 110, 105)), new TextureSwatch("s1:stonehill", SceneryGame.SpyroTheDragon, "liquid", 900, C(30, 60, 200), true),
        };
        var one = TextureCoherence.Measure(real);
        check(one is { Sources: 1, Games: 1, Score: 100 } && one.BySource.Count == 1, $"coherence: one level's own textures score as the games' own levels do ({one})");
        // A jumble: the same ground with the rock of another game and pieces of five more levels in clashing colours.
        var jumble = real.Concat(
        [
            new TextureSwatch("s3:lostfleet", SceneryGame.YearOfTheDragon, "rock", 400, C(62, 33, 127)), new TextureSwatch("s2:idolsprings", SceneryGame.Spyro2, "scenery", 150, C(123, 124, 68)),
            new TextureSwatch("s1:clifftown", SceneryGame.SpyroTheDragon, "scenery", 80, C(216, 121, 64)), new TextureSwatch("s1:sunnyflight", SceneryGame.SpyroTheDragon, "scenery", 60, C(188, 226, 252)),
            new TextureSwatch("s2:scorch", SceneryGame.Spyro2, "scenery", 60, C(230, 200, 40)), new TextureSwatch("s3:spookyswamp", SceneryGame.YearOfTheDragon, "scenery", 60, C(200, 40, 180)),
        ]).ToList();
        var mess = TextureCoherence.Measure(jumble);
        check(mess.Sources >= 6 && mess.Games == 3 && mess.Score < one.Score - 25 && mess.Spread > one.Spread && mess.Families > one.Families,
            $"coherence: a jumble of six levels of three games in clashing colours scores far lower ({mess})");
        check(TextureCoherence.Measure(real.Where(s => !s.Liquid)).Spread == one.Spread, "coherence: liquids are left out of the measure");
    }

    /// <summary>Mixes of two looks: with matching textures only where the rock matches; anything goes, any two.</summary>
    private static void Mixes(Action<bool, string> check, string temp)
    {
        var looks = CrossGameCases.MadeUpLooks(Path.Combine(temp, "texture-looks"), (_, _) => { });
        if (looks == null) { check(false, "textures: the made-up looks are read back"); return; }
        int mixes = 0, plain = 0; bool allMatch = true, noneLeft = true;
        for (int s = 0; s < 60; s++)
        {
            var t = looks.Choose(LevelStyle.Valley, LookGames.Mixed, new LevelRandom(700 + s), matching: true);
            if (RandomLevelLooks.IsMixKey(t.Key))
            {
                mixes++;
                var key = t.Key[RandomLevelLooks.MixPrefix.Length..];
                var parts = key.Split('+');
                if (looks.Find(parts[0]) is not { } floors || looks.Find(parts[^1]) is not { } rock || !RandomLevelLooks.RockMatches(floors, rock)) allMatch = false;
            }
            else
            {
                plain++;
                // (Made alone only where no look of the other game of its kind has matching rock.)
                var other = t.Game == SceneryGame.Spyro2 ? LevelThemes.All : looks.Spyro2;
                if (other.Any(o => SceneryPalette.LookOf(o.Spyro1Key) == SceneryPalette.LookOf(t.Spyro1Key) && RandomLevelLooks.RockMatches(t, o))) noneLeft = false;
            }
        }
        check(allMatch && noneLeft && mixes + plain == 60, $"textures: matching mixes only looks whose rock matches ({mixes} mixes), else keeps the look alone ({plain})");
        var stone = LevelThemes.Find("stonehill")!;
        check(RandomLevelLooks.RockMatches(stone, stone) && RandomLevelLooks.DrawnOf(stone, SurfaceRole.Cliff) != null, "textures: a look's rock matches itself");
        check(Enumerable.Range(0, 20).All(s => RandomLevelLooks.IsMixKey(looks.Choose(LevelStyle.Valley, LookGames.Mixed, new LevelRandom(700 + s)).Key)), "textures: anything goes mixes any two, as before");
    }

    private static List<SceneryFace> Box(float half, float high, int wall, int roof)
    {
        var grey = new ColorRgba(128, 128, 128);
        Vector3f P(int k, float z) => new(k is 0 or 3 ? -half : half, k is 0 or 1 ? -half : half, z);
        List<SceneryFace> faces = [];
        for (int k = 0; k < 4; k++) faces.Add(new([P((k + 1) % 4, high), P(k, high), P(k, 0), P((k + 1) % 4, 0)], wall, [grey, grey, grey, grey], false, false, true));
        var top = new Vector3f(0, 0, high + 0.6f * half);
        for (int k = 0; k < 4; k++) faces.Add(new([top, P(k, high), P((k + 1) % 4, high)], roof, [grey, grey, grey], false, false, false));
        return faces;
    }

    private static SceneryPiece House(string id, SceneryGame game, string level, int wall, int roof) =>
        new(id, game, level, level, SceneryKind.House, SceneryLook.Grassy, Box(140, 220, wall, roof), 200, 300, 150, 1, new(1000, 1000, 0)) { Reviewed = true, Front = 0, HalfWidth = 150, HalfDepth = 150 };

    /// <summary>The games' pieces of a look's family, three levels at most, and a clashing piece painted with the level's own.</summary>
    private static void Scenery(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        int Wad(string key) => catalog.FindByKey(key)!.SourceWadEntry;
        var artisans = LevelThemes.Find("artisans")!;
        // (Drawn as the look draws its own walls and roofs.)
        ColorRgba Near(SurfaceRole role) => RandomLevelLooks.DrawnOf(artisans, role) ?? new ColorRgba(120, 110, 100);
        SceneryPicture[] pictures =
        [
            new("s1:wall", SceneryGame.SpyroTheDragon, "artisans", Wad("artisans"), 21, Near(SurfaceRole.Brick)),
            new("s1:roof", SceneryGame.SpyroTheDragon, "artisans", Wad("artisans"), 22, Near(SurfaceRole.Roof)),
            // Year of the Dragon's walls and roofs drawn like Artisans' (they match), and Lost Fleet's purple and lime (they clash).
            new("s3:wall", SceneryGame.YearOfTheDragon, "Sunny Villa", 99, 10, Near(SurfaceRole.Brick)) { File = "pictures/s3-01-010.png" },
            new("s3:roof", SceneryGame.YearOfTheDragon, "Sunny Villa", 99, 11, Near(SurfaceRole.Roof)) { File = "pictures/s3-01-011.png" },
            new("s3:purple", SceneryGame.YearOfTheDragon, "Lost Fleet", 120, 3, new(150, 40, 210)) { File = "pictures/s3-20-003.png" },
            new("s3:lime", SceneryGame.YearOfTheDragon, "Lost Fleet", 120, 4, new(190, 250, 20)) { File = "pictures/s3-20-004.png" },
        ];
        var painted = Enumerable.Range(0, 64 * 64).Select(i => new Rgba32(140, 100, 90, 255)).ToArray();
        var files = new Dictionary<string, Rgba32[]> { ["s3:wall"] = painted, ["s3:roof"] = painted, ["s3:purple"] = painted, ["s3:lime"] = painted };
        var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (10 + 2 * (k % 30), 100 + k))], Path.Combine(temp, "texture-pictures"));
        SceneryLibrary? Library(string name, params SceneryPiece[] pieces)
        {
            var made = new SceneryLibrary { Spyro1Levels = ["artisans"], YearOfTheDragonLevels = ["Sunny Villa", "Lost Fleet"], Pictures = pictures, Pieces = pieces };
            string folder = Path.Combine(temp, name);
            made.Save(folder, files);
            return SceneryLibrary.Load(folder);
        }
        var clash = House("s3:20:b0", SceneryGame.YearOfTheDragon, "Lost Fleet", 4, 5);
        var match = House("s3:01:b0", SceneryGame.YearOfTheDragon, "Sunny Villa", 2, 3);
        var both = Library("texture-both", clash, match);
        var only = Library("texture-clash", clash);
        if (both == null || only == null) { check(false, "textures: the made-up libraries are read back"); return; }
        // The first seed whose plan builds houses.
        RandomLevelOptions? options = null;
        for (long seed = 4100; seed < 4140 && options == null; seed++)
        {
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "artisans", Houses = true, SceneryFrom = SceneryFrom.AllGames };
            if (RandomLevelGenerator.Generate(o, catalog, carriers, compile: false, scenery: both).Report.RealScenery.Keys.Any(k => k.StartsWith("house", StringComparison.Ordinal))) options = o;
        }
        check(options != null, "textures: a valley with houses asked for stands the games' houses");
        if (options == null) return;
        static bool Has(RandomLevelResult r, string picture) => r.Materials.Any(m => m.Image?.Contains(picture, StringComparison.Ordinal) == true);
        var matching = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: both);
        var anything = RandomLevelGenerator.Generate(options with { TextureMix = TextureMix.AnythingGoes }, catalog, carriers, compile: false, scenery: both);
        check(!Has(matching, "-120-003") && !Has(matching, "-120-004") && Has(matching, "-99-010"),
            "textures: matching, the house is the one drawn like the look's own (Lost Fleet's purple and lime stay out)");
        var alone = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: only);
        var houseFaces = alone.Scene.Surfaces.Where(s => s.Group?.StartsWith("house", StringComparison.Ordinal) == true).ToList();
        var own = alone.Materials.Where(m => m.Image == null).ToHashSet();
        check(!Has(alone, "-120-") && houseFaces.Count > 0 && houseFaces.All(s => s.Material != null && own.Contains(s.Material)) && houseFaces.Any(s => !s.NoCollision)
            && alone.Report.Notes.Any(n => n.Contains("painted with the level's own textures", StringComparison.Ordinal)),
            $"textures: a house that would clash is stood painted with the level's own textures, solid as it was, and the notes say so ({houseFaces.Count} faces)");
        var clashing = RandomLevelGenerator.Generate(options with { TextureMix = TextureMix.AnythingGoes }, catalog, carriers, compile: false, scenery: only);
        check(Has(clashing, "-120-") && clashing.Report.Coherence!.Score <= alone.Report.Coherence!.Score,
            $"textures: anything goes stands it in its own pictures, as before (coherence {clashing.Report.Coherence.Score} against {alone.Report.Coherence.Score})");
        check(RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, scenery: only).Scene.Fingerprint() == alone.Scene.Fingerprint(), "textures: the same seed and choices make the same level");
        check(matching.Report.Coherence is { } c && c.Sources <= SceneryPalette.MaxSources + 3 && c.BySource[0].Source == "s1:artisans", $"textures: the level's own look covers most of it ({matching.Report.Coherence})");
        // Without a library (the gate's levels, Spyro the Dragon's looks): matching changes nothing.
        var plainMatching = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 3, Style = LevelStyle.Castle, Size = LevelSize.Small, Paths = LevelPaths.Always }, catalog, compile: false);
        var plainAnything = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 3, Style = LevelStyle.Castle, Size = LevelSize.Small, Paths = LevelPaths.Always, TextureMix = TextureMix.AnythingGoes }, catalog, compile: false);
        check(plainMatching.Scene.Fingerprint() == plainAnything.Scene.Fingerprint(), "textures: a Spyro the Dragon look without the games' pieces is the level it always was");
    }

    private static void Routes(LevelCatalog catalog, Action<bool, string> check)
    {
        // The shares, measured from the three games' levels of each kind: every kind sometimes has none.
        foreach (var kind in Enum.GetValues<LevelStyle>())
        {
            var shares = LevelKinds.RouteShares(kind);
            double sum = shares.Sum(s => s.Weight);
            check(shares.Any(s => s.Route == RouteStyle.None && s.Weight > 0) && shares.Any(s => s.Route == RouteStyle.Trodden) && shares.Any(s => s.Route == RouteStyle.Paved)
                && (kind is not (LevelStyle.Islands or LevelStyle.SkyIslands) || shares.Any(s => s.Route == RouteStyle.Stones) && shares.Any(s => s.Route == RouteStyle.Bridges)),
                $"paths: {kind} has trodden paths, paved roads or none{(kind is LevelStyle.Islands or LevelStyle.SkyIslands ? ", bridges or stepping stones" : "")}");
            // Each seed's own: over 600 seeds, each way about as often as its share.
            var counts = Enumerable.Range(0, 600).Select(s => RandomLevelGenerator.RouteOf(new RandomLevelOptions { Seed = 9000 + s }, kind)).GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());
            check(shares.All(s => Math.Abs(counts.GetValueOrDefault(s.Route) / 600.0 - s.Weight / sum) < 0.07),
                $"paths: {kind}'s levels take each way as often as the games' own ({string.Join(", ", shares.Select(s => $"{s.Route} {counts.GetValueOrDefault(s.Route) / 6.0:0}% of {100 * s.Weight / sum:0}%"))})");
            check(RandomLevelGenerator.RouteOf(new RandomLevelOptions { Seed = 5, Paths = LevelPaths.Always }, kind) == RouteStyle.Trodden && RandomLevelGenerator.RouteOf(new RandomLevelOptions { Seed = 5, Paths = LevelPaths.Never }, kind) == RouteStyle.None,
                $"paths: {kind} always or never has paths when asked");
        }
        int open = 0, plazas = 0, gems = 0;
        foreach (var kind in new[] { LevelStyle.Valley, LevelStyle.Canyon, LevelStyle.Lagoon, LevelStyle.TempleTown, LevelStyle.Badlands, LevelStyle.Caverns, LevelStyle.Islands })
            foreach (long seed in new[] { 3L, 8L })
            {
                var o = new RandomLevelOptions { Seed = seed, Style = kind, Size = LevelSize.Medium };
                var with = RandomLevelGenerator.Generate(o with { Paths = LevelPaths.Always }, catalog, compile: false);
                var without = RandomLevelGenerator.Generate(o with { Paths = LevelPaths.Never }, catalog, compile: false);
                string what = $"paths: {kind} {seed} without paths";
                int trodden = without.Faces.Count(f => f.Role == SurfaceRole.Path && !f.Wall);
                check(trodden == 0 && without.Report.RouteStyle == RouteStyle.None && without.Report.Summary.Contains("No paths", StringComparison.Ordinal),
                    $"{what} has no trodden faces, and its summary says how the way on is shown ({trodden})");
                check(without.Report.Unreached + without.Report.NoWayBack <= with.Report.Unreached + with.Report.NoWayBack && without.Report.Areas == with.Report.Areas
                    && without.Scene.Spawn == with.Scene.Spawn && without.Report.Layout == with.Report.Layout,
                    $"{what} is the level with them (its rooms, start and layout), every floor reached as well ({without.Report.Unreached + without.Report.NoWayBack} of {without.Report.RequiredFloors})");
                // (The faces away from the paths are the same faces.)
                var keep = with.Scene.Surfaces.Select(s => string.Join(";", s.Vertices.Select(v => $"{v.X},{v.Y},{v.Z}"))).ToHashSet();
                double same = without.Scene.Surfaces.Count(s => keep.Contains(string.Join(";", s.Vertices.Select(v => $"{v.X},{v.Y},{v.Z}")))) / (double)without.Scene.Surfaces.Count;
                check(same >= 0.6, $"{what}: {same:P0} of its faces are the faces it has with paths (the rest are where they ran)");
                open++;
                plazas += without.Report.Counts.GetValueOrDefault("stone plaza");
                gems += without.Scene.GemSpots?.Count ?? 0;
                check((without.Scene.GemSpots?.Count ?? 0) >= 0.8 * (with.Scene.GemSpots?.Count ?? 0), $"{what} keeps its gems in lines along the way ({without.Scene.GemSpots?.Count} of {with.Scene.GemSpots?.Count})");
                check(RandomLevelGenerator.Generate(o with { Paths = LevelPaths.Never }, catalog, compile: false).Scene.Fingerprint() == without.Scene.Fingerprint(), $"{what}: the same seed and choices make the same level");
            }
        check(plazas > 0, $"paths: big rooms of levels without paths now and then have stone plazas ({plazas} in {open} levels)");
        // Paved roads: the look's paving where trodden paths would be.
        RandomLevelResult? paved = null;
        for (long seed = 1; seed < 80 && paved == null; seed++)
        {
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "artisans" };
            if (RandomLevelGenerator.RouteOf(o, LevelStyle.Valley) == RouteStyle.Paved) paved = RandomLevelGenerator.Generate(o, catalog, compile: false);
        }
        check(paved is { Report.RouteStyle: RouteStyle.Paved } p && p.Faces.Count(f => f.Role == SurfaceRole.Paving && !f.Wall && f.Zone is "room" or "path") > 20 && p.Faces.Count(f => f.Role == SurfaceRole.Path && !f.Wall) == 0
            && p.Report.Counts.ContainsKey("paved road"), "paths: a level of paved roads lays them in the look's paving, none trodden");
        // The usual: a level whose seed takes trodden paths is the level it always was.
        for (long seed = 1; seed < 40; seed++)
        {
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Canyon, Size = LevelSize.Small };
            if (RandomLevelGenerator.RouteOf(o, LevelStyle.Canyon) != RouteStyle.Trodden) continue;
            check(RandomLevelGenerator.Generate(o, catalog, compile: false).Scene.Fingerprint() == RandomLevelGenerator.Generate(o with { Paths = LevelPaths.Always }, catalog, compile: false).Scene.Fingerprint(),
                $"paths: a canyon whose seed takes trodden paths ({seed}) is the level it always was");
            break;
        }
        // Ways over water: islands all bridged, or stepping stones wherever they fit (the first six levels of each).
        List<RandomLevelResult> Islands(RouteStyle route)
        {
            List<RandomLevelResult> list = [];
            for (long seed = 1; seed < 200 && list.Count < 6; seed++)
            {
                var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Islands, Size = LevelSize.Small };
                if (RandomLevelGenerator.RouteOf(o, LevelStyle.Islands) == route) list.Add(RandomLevelGenerator.Generate(o, catalog, compile: false));
            }
            return list;
        }
        var bridged = Islands(RouteStyle.Bridges);
        var stepped = Islands(RouteStyle.Stones);
        check(bridged.Count == 6 && bridged.All(b => b.Report.Counts.GetValueOrDefault("chain of stepping stones") == 0) && bridged.Sum(b => b.Report.Counts.GetValueOrDefault("bridge")) > 0
            && bridged.All(b => b.Report.Summary.Contains("bridges", StringComparison.Ordinal)),
            $"paths: islands whose way is over bridges have no stepping stones ({bridged.Sum(b => b.Report.Counts.GetValueOrDefault("bridge"))} bridges in {bridged.Count} levels)");
        check(stepped.Count == 6 && stepped.Sum(b => b.Report.Counts.GetValueOrDefault("chain of stepping stones")) > 0 && stepped.All(st => st.Faces.Count(f => f.Role == SurfaceRole.Path && !f.Wall) == 0)
            && stepped.Sum(b => b.Report.Counts.GetValueOrDefault("bridge")) <= bridged.Sum(b => b.Report.Counts.GetValueOrDefault("bridge")),
            $"paths: islands whose way is stepping stones have them, and no trodden paths ({stepped.Sum(b => b.Report.Counts.GetValueOrDefault("chain of stepping stones"))} chains in {stepped.Count} levels)");
        Console.WriteLine($"paths: {open} levels without paths, {plazas} plazas, {gems} gems");
    }
}
