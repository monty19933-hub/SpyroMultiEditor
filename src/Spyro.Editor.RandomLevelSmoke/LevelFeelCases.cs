using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.Primitives;

/// <summary>The random levels' gaps to the games' own closed on 2026-11-30 (<see cref="LevelFeel"/>), checked without the
/// discs against the same levels made with the rules off: the land between parts farther apart is low too and more of
/// the edge looks out; from inside the levels Spyro sees farther; rooms grow where the faces allow; more side branches,
/// each end rewarded; dragons deeper along the walk; trees and rocks in clumps of four and more; the games' own bridges
/// (cut, measured, stretched to a gap, their deck's ends on the floor); every floor still reached; the same seed the same
/// level.</summary>
internal static class LevelFeelCases
{
    private static T Off<T>(Func<T> make)
    {
        LevelFeel.Off = true;
        try { return make(); }
        finally { LevelFeel.Off = false; }
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        Rocks(check);
        static bool CanCross(float rise, float length, bool avoidSlides, bool charging = false)
        {
            AuthoredSurface Strip(string id, float a, float b, float low, float high) => new(id,
                [new(a, 0, low), new(b, 0, high), new(b, 256, high), new(a, 256, low)], default, null);
            var start = new Vector3f(80, 112, 0);
            var top = new Vector3f(224 + length, 112, rise);
            var floor = new LevelFill.FloorGrid(new SceneDocument(1, "bank", "Bank", start, 0, default, 0,
                [Strip("in", 0, 160, 0, 0), Strip("rise", 160, 160 + length, 0, rise) with
                    { Kind = charging ? AuthoredSurfaceKind.Supercharge : null },
                 Strip("out", 160 + length, 320 + length, rise, rise)], [], new(1, [])));
            var walk = avoidSlides ? floor.RewardWalk(start, false) : floor.Walk(start, requireReturn: true);
            return walk.ContainsKey(floor.Nearest(top));
        }
        check(CanCross(176, 256, false) && !CanCross(176, 256, true),
            "a tall sliding bank cannot stand in for a staircase to a guest reward");
        check(!CanCross(256, 512, true) && CanCross(256, 512, true, true) && !CanCross(352, 512, true, true),
            "the steeper return route is only available on an actual charge ramp within the movement limit");
        check(CanCross(80, 256, true) && CanCross(40, 64, true),
            "a gentle ramp and a short bank cleared by one real jump remain connected");
        var divided = new SceneDocument(1, "wall", "Wall", new(80, 112, 0), 0, default, 0,
            [new("floor", [new(0,0,0), new(1024,0,0), new(1024,512,0), new(0,512,0)], default, null),
             new("wall", [new(512,0,0), new(512,512,0), new(512,512,300), new(512,0,300)], default, null)], [], new(1, []));
        var statue = new Moby { SourceByte36 = LevelCompletionCheck.DragonStatueClass, Position = new(800, 240, 0) };
        var moved = divided with { Design = [new("end", statue.Position, default, 0)], RandomObjects = ["statue"], Objects = [new("statue", statue)] };
        check(Spyro1RandomGameLogic.FromScene(moved, 11) is { Dragons: 0, RouteProblem: not null },
            "the campaign no longer counts a statue moved behind a wall after generation");
        statue.Position = new(288, 240, 0);
        check(Spyro1RandomGameLogic.FromScene(moved, 11) is { Dragons: 1, RouteProblem: null },
            "moving a statue back onto the route restores it to the campaign");
        var soldier = new Moby { SourceByte36 = 0xCB, Flag4B = 0x55, Position = new(288, 240, 54.5f) };
        var guarded = moved with { Objects = [new("soldier", soldier)] };
        check(Spyro1RandomGameLogic.FromScene(guarded, 11) is { Treasure: 5, RouteProblem: null },
            "a Tin Soldier drops its gem on the floor under its raised model");
        soldier.Position = new(800, 240, 54.5f);
        check(Spyro1RandomGameLogic.FromScene(guarded, 11) is { Treasure: 0, RouteProblem: not null },
            "a Tin Soldier behind the wall cannot count toward treasure");
        var bounded = LevelFill.Make(divided, 0, [], true, 10, [new(800, 240, 0)]);
        check(bounded.Exit?.Position.X < 512 && bounded.Gems.Count > 0 && bounded.Gems.All(g => g.Position.X < 512),
            "a collidable wall stops the route and an unreachable gem hint is replaced");
        var decorative = divided with { Surfaces = [divided.Surfaces[0], divided.Surfaces[1] with { NoCollision = true }] };
        check(new LevelFill.FloorGrid(decorative).RewardWalk(divided.Spawn, false).Keys.Any(p => p.X > 24),
            "a decorative face does not block the walk");
        List<(char, Vector3f)> formation = [('E', new(0, 0, 0)), ('g', new(0, 200, 0)), ('B', new(200, 200, 0))];
        check(EncounterLayout.Together(formation, (a, b) => a.X == b.X || a.Y == b.Y) &&
            !EncounterLayout.Together(formation, (a, b) => a.X == b.X), "a formation can bend around an obstruction but never split across it");
        foreach (bool mirror in new[] { true, false })
        {
            var turn = EncounterLayout.Turn([('E', -100, 0), ('B', 100, 0)], mirror, default, new(150, 0, 0), false, 0);
            check((mirror ? 1 : -1) * Math.Sin(turn) > 0.999, "the guard stands on the near side of the reward even when mirrored");
        }
        check(Math.Abs(EncounterLayout.Turn([('g', 30, 0), ('g', 160, 0)], false, default, new(0, 100, 0), true, 2.1)) < 0.001,
            "a long gem trail follows the path direction");
        Plan(check);
        Levels(catalog, check);
        Bridges(catalog, check);
    }

    private static void Rocks(Action<bool, string> check)
    {
        var face = new SceneryFace([new(-100, 0, 0), new(100, 0, 0), new(70, 0, 380), new(-70, 0, 380)],
            1, [.. Enumerable.Repeat(new ColorRgba(120, 120, 120), 4)], false, false, true);
        var rock = new SceneryPiece("stack", SceneryGame.Spyro2, "test", "test", SceneryKind.Rock, SceneryLook.Dark,
            [face], 100, 380, 100, 1, default);
        TerrainPiece Place(SceneryPiece piece, int seed) =>
            SpyroStructures.PlaceReal(piece, 0, 0, 100, 8 * Math.PI, 0, "rock", new LevelRandom(seed)).Single();
        var one = Place(rock, 71);
        check(one.Collides && one.Natural && one.Scenery == 1 && one.Corners[0].Z == 100 &&
            Math.Abs(one.Corners[2].X) < 70 && one.Corners[2].Z <= 480, "rock retains collision, foot and natural material with a narrower top");
        check(one.Corners.SequenceEqual(Place(rock, 71).Corners) &&
            Enumerable.Range(0, 8).Select(seed => Place(rock, seed).Corners[2].Z).Distinct().Count() >= 4, "seeded variation in rock silhouettes");
        var wall = new SceneryPicture("wall", SceneryGame.SpyroTheDragon, "twilightharbor", 1, 14, default);
        var stone = RandomLevelGenerator.NaturalStone(one, wall);
        check(stone.Scenery == null && stone.Role == SurfaceRole.Rock && stone.Natural && stone.Collides &&
            stone.Corners == one.Corners && stone.Light.All(x => Math.Abs(x - 120.0 / 255) < 0.001),
            "a library rock loses masonry but keeps shadows and its collision mesh");
        check(RandomLevelGenerator.NaturalStone(one, wall with { Texture = 0 }) == one, "a measured rock retains its own texture");
        var building = Place(rock with { Kind = SceneryKind.Tower }, 71);
        check(RandomLevelGenerator.NaturalStone(building, wall) == building && !building.Natural && building.Corners[2].Z == 480, "tower geometry and material identity are preserved");
    }

    /// <summary>Two rooms <paramref name="apart"/> between their edges, floor 500.</summary>
    private static TerrainPlan TwoRooms(double apart)
    {
        var plan = new TerrainPlan { Noise = new TerrainNoise(new LevelRandom(5)), Kind = EnclosureKind.Bank, Rise = 280, BankWidth = 220, CapWidth = 140, Ripple = 0, Rough = 0 };
        foreach (double x in new[] { 0.0, 1000 + apart })
        {
            var z = new TerrainZone { Kind = "room", Z = 500, Z1 = 500, Wobble = 0, Blend = 0 };
            z.Discs.Add((x, 0, 500));
            plan.Add(z);
        }
        return plan;
    }

    private static void Plan(Action<bool, string> check)
    {
        // Rooms 1,300 apart: the land between them was as high as the level's edge, now seen over.
        var wide = TwoRooms(1300);
        double mid = wide.Height(TerrainPlan.Enclosure, 1150, 0), before = Off(() => wide.Height(TerrainPlan.Enclosure, 1150, 0));
        check(before > 500 + 180 && mid <= 500 + TerrainPlan.SeeOver + 15 && mid >= 500 + SpyroMoves.JumpHeight + 20,
            $"level feel: the land between rooms 1,300 apart stands {mid - 500:0} over their floor ({before - 500:0} before)");
        // More of the level's edge low enough to look out over (never under what a jump and glide reaches: TrueSpyroCases).
        int low = 0, lowBefore = 0, n = 0;
        for (double a = 0; a < 2 * Math.PI; a += Math.PI / 90)
        {
            double x = 1150 + Math.Cos(a) * 2000, y = Math.Sin(a) * 900;
            if (wide.Land(x, y) is <= 60 or > 400) continue;
            n++;
            double full = Off(() => { TrueSpyro.Off = true; try { return wide.Height(TerrainPlan.Enclosure, x, y); } finally { TrueSpyro.Off = false; } });
            if (wide.Height(TerrainPlan.Enclosure, x, y) < full - 40) low++;
            if (Off(() => wide.Height(TerrainPlan.Enclosure, x, y)) < full - 40) lowBefore++;
        }
        check(n > 40 && low > lowBefore && low >= 0.5 * n, $"level feel: more of the edge is low enough to look out over ({low} of {n} places, {lowBefore} before)");
    }

    private static void Levels(LevelCatalog catalog, Action<bool, string> check)
    {
        var specs = new (LevelStyle Style, long Seed)[] { (LevelStyle.Valley, 3), (LevelStyle.Lagoon, 1), (LevelStyle.Swamp, 3), (LevelStyle.Coast, 7), (LevelStyle.Valley, 1), (LevelStyle.Castle, 1) };
        var sightOn = new List<double>(); var sightOff = new List<double>();
        int branchesOn = 0, branchesOff = 0, bigger = 0, four = 0, pieces = 0, fourOff = 0, piecesOff = 0, ends = 0, rewarded = 0;
        var dragons = new double[10];
        foreach (var (style, seed) in specs)
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium };
            var on = RandomLevelGenerator.Generate(options, catalog, compile: false);
            var off = Off(() => RandomLevelGenerator.Generate(options, catalog, compile: false));
            string where = $"level feel: {style} {seed}";
            var geometry = on.Scene.ProjectGeometry();
            var saved = on.Scene.Capture(geometry, []);
            check(on.Scene.Surfaces.Any(f => f.NaturalJob) &&
                saved.Surfaces.Select(f => (f.Job, f.NaturalJob)).SequenceEqual(on.Scene.Surfaces.Select(f => (f.Job, f.NaturalJob))),
                $"{where}: saving keeps the jobs of natural ground, rocks and buildings");
            int index = on.Scene.Surfaces.Select((f, i) => (f, i)).First(pair => pair.f.NaturalJob && pair.f.Material != null).i;
            geometry.Polygons[index].ApplyTextureOverride(on.Scene.Surfaces[index].Material!.TextureId == 0 ? 1 : 0);
            var painted = on.Scene.Capture(geometry, []);
            check(painted.Surfaces[index] is { Job: null, NaturalJob: false } &&
                painted.Surfaces.Where((f, i) => i != index).Select(s => s.Job).SequenceEqual(saved.Surfaces.Where((f, i) => i != index).Select(s => s.Job)),
                $"{where}: manual material override clears only the selected face's job");
            check(on.Report.Summary.Contains("Every floor can be reached from the start and left again"), $"{where}: every floor can be reached from the start and left again");
            sightOn.Add(TrueSpyroCases.Sight(on)); sightOff.Add(TrueSpyroCases.Sight(off));
            static int Branches(RandomLevelResult r) => r.Report.Counts.Where(c => c.Key is "alcove" or "nook up a side path" or "perch a jump up").Sum(c => c.Value);
            branchesOn += Branches(on); branchesOff += Branches(off);
            if (Floor(on) > 1.05 * Floor(off)) bigger++;
            var (f1, p1) = Fours(on); var (f0, p0) = Fours(off);
            four += f1; pieces += p1; fourOff += f0; piecesOff += p0;
            // Random objects on it: the dragons along the walk, and something at each side branch's end.
            var plan = RandomLevelCases.Scatter(on.Scene, seed, 300, LevelDifficulty.Medium);
            var f = InsomniacCases.Measure(on.Scene, plan);
            for (int t = 0; t < 10; t++) dragons[t] += f.Dragons[t];
            var treasure = plan.Gems.Select(g => g.Position).Concat(plan.Items.Where(i => LevelScatter.Chests.Contains(i.Kind)).Select(i => i.Position)).ToList();
            foreach (var end in on.Scene.Design?.Where(s => s.Kind == "end") ?? [])
            {
                if (MathF.Sqrt((end.At.X - on.Scene.Spawn.X) * (end.At.X - on.Scene.Spawn.X) + (end.At.Y - on.Scene.Spawn.Y) * (end.At.Y - on.Scene.Spawn.Y)) < 1200) continue;
                ends++;
                if (treasure.Any(p => (p.X - end.At.X) * (p.X - end.At.X) + (p.Y - end.At.Y) * (p.Y - end.At.Y) <= 320 * 320 && Math.Abs(p.Z - end.At.Z) <= 150)) rewarded++;
            }
            if (style == LevelStyle.Valley && seed == 3)
                check(on.Scene.Fingerprint() == RandomLevelGenerator.Generate(options, catalog, compile: false).Scene.Fingerprint(), $"{where}: the same seed makes the same level");
        }
        sightOn.Sort(); sightOff.Sort();
        double medOn = sightOn[sightOn.Count / 2], medOff = sightOff[sightOff.Count / 2];
        check(medOn >= 1.08 * medOff, $"level feel: from inside the levels Spyro sees farther (median {medOn:0} units, {medOff:0} before)");
        check(branchesOn >= 1.1 * branchesOff, $"level feel: more side branches ({branchesOn}, {branchesOff} before)");
        check(ends >= 6 && rewarded >= 0.7 * ends, $"level feel: the side branches' ends away from the start each have treasure ({rewarded} of {ends})");
        check(bigger >= 1, $"level feel: a level with faces to spare has bigger rooms ({bigger} of {specs.Length} levels)");
        check(pieces > 0 && four >= 0.12 * pieces && four * piecesOff > fourOff * pieces,
            $"level feel: trees and rocks in clumps of four and more ({four} of {pieces}, {fourOff} of {piecesOff} before)");
        double all = dragons.Sum(), early = dragons[0] + dragons[1] + dragons[2], mean = Enumerable.Range(0, 10).Sum(t => (t + 0.5) * dragons[t]) / Math.Max(1, all) / 10;
        check(all >= 12 && early <= 0.15 * all && mean >= 0.55, $"level feel: dragons stand deep along the walk (mean {mean:0.00} of it, {early} of {all} in its first three tenths)");
        double profile = Enumerable.Range(0, 10).Sum(t => (t + 0.5) / 10 * LevelScatter.DragonsDeep[t]);
        check(Math.Abs(LevelScatter.DragonsDeep.Sum() - 1) < 1e-9 && profile > 0.62, $"level feel: the dragons' share by tenths of the walk sums to one, its middle at {profile:0.00}");
    }

    /// <summary>The level's play floor's area (how big its rooms are).</summary>
    private static double Floor(RandomLevelResult r)
    {
        double area = 0;
        for (int f = 0; f < r.Scene.Surfaces.Count && f < r.PlayFloor.Count; f++)
            if (r.PlayFloor[f]) area += SceneryCutter.Area(r.Scene.Surfaces[f].Vertices);
        return area;
    }

    /// <summary>The level's trees and rocks (named groups, not buildings), and how many stand in clumps of four or more
    /// (chained within 400, as the study measures the games').</summary>
    private static (int Four, int Pieces) Fours(RandomLevelResult r)
    {
        var sums = new Dictionary<string, (double X, double Y, int N)>(StringComparer.Ordinal);
        for (int k = 0; k < r.Faces.Count && k < r.Scene.Surfaces.Count; k++)
        {
            if (r.Faces[k].Group is not { } g || !(g.StartsWith("tree", StringComparison.Ordinal) || g.StartsWith("rock", StringComparison.Ordinal))) continue;
            var s = sums.GetValueOrDefault(g);
            foreach (var v in r.Scene.Surfaces[k].Vertices) { s.X += v.X; s.Y += v.Y; s.N++; }
            sums[g] = s;
        }
        var pts = sums.Values.Where(s => s.N > 0).Select(s => (s.X / s.N, s.Y / s.N)).ToList();
        var parent = Enumerable.Range(0, pts.Count).ToArray();
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
                if ((pts[i].Item1 - pts[j].Item1) * (pts[i].Item1 - pts[j].Item1) + (pts[i].Item2 - pts[j].Item2) * (pts[i].Item2 - pts[j].Item2) <= 400 * 400) parent[Find(i)] = Find(j);
        var size = Enumerable.Range(0, pts.Count).GroupBy(Find).ToDictionary(g => g.Key, g => g.Count());
        return (Enumerable.Range(0, pts.Count).Count(i => size[Find(i)] >= 4), pts.Count);
    }

    private static CutFace Quad(float x0, float y0, float x1, float y1, float z, int picture, bool up = true) =>
        new(up ? [new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z)] : [new(x0, y1, z), new(x1, y1, z), new(x1, y0, z), new(x0, y0, z)],
            picture, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], false, false, true);
    private static CutFace Wall(float x0, float y0, float x1, float y1, float z0, float z1, int picture) =>
        new([new(x0, y0, z1), new(x1, y1, z1), new(x1, y1, z0), new(x0, y0, z0)], picture, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], true, false, true);

    /// <summary>Two floors of land (picture 1) with a drop between, a plank deck (picture 7) across, rails along it (picture 8);
    /// <paramref name="ground"/>: land under the deck too (a plank floor on the ground, no bridge).</summary>
    private static List<CutFace> Crossing(bool ground)
    {
        var faces = new List<CutFace>();
        for (float x = 0; x < 400; x += 100) for (float y = -400; y < 400; y += 100) faces.Add(Quad(x, y, x + 100, y + 100, 0, 1));
        for (float x = 900; x < 1300; x += 100) for (float y = -400; y < 400; y += 100) faces.Add(Quad(x, y, x + 100, y + 100, 0, 1));
        if (ground) for (float x = 400; x < 900; x += 100) for (float y = -400; y < 400; y += 100) faces.Add(Quad(x, y, x + 100, y + 100, -60, 1));
        else for (float x = 400; x < 900; x += 100) faces.Add(Wall(x, -400, x + 100, -400, -600, 0, 1));
        // The deck from one floor's edge to the other's, at their height, and its rails.
        for (float x = 400; x < 900; x += 100) { faces.Add(Quad(x, -60, x + 50, 60, 0, 7)); faces.Add(Quad(x + 50, -60, x + 100, 60, 0, 7)); }
        for (float x = 400; x < 900; x += 100) { faces.Add(Wall(x, -60, x + 100, -60, 0, 60, 8)); faces.Add(Wall(x + 100, 60, x, 60, 0, 60, 8)); }
        return faces;
    }

    private static void Bridges(LevelCatalog catalog, Action<bool, string> check)
    {
        // The cut: a plank deck over a drop between two floors is a bridge (its rails with it), along its way across;
        // the same planks lying on the ground are not.
        TextureRole Role(int p) => p == 7 ? TextureRole.Wood : p == 1 ? TextureRole.Ground : TextureRole.Unknown;
        var cut = SceneryCutter.Bridges(Crossing(false), _ => true, 1, Role);
        check(cut.Count == 1 && Math.Abs(Math.Cos(cut[0].Front!.Value)) > 0.99 && Math.Abs(cut[0].HalfDepth - 250) < 2 && Math.Abs(cut[0].HalfWidth - 60) < 2
            && cut[0].Faces.Count == 20 && Math.Abs(cut[0].At.X - 650) < 2 && Math.Abs(cut[0].At.Y) < 2,
            $"bridges: a deck over a drop between two floors is cut as a bridge with its rails ({string.Join("; ", cut.Select(c => $"{c.Faces.Count} faces {2 * c.HalfDepth:0}x{2 * c.HalfWidth:0} at {c.At}"))})");
        check(SceneryCutter.Bridges(Crossing(true), _ => true, 1, Role).Count == 0, "bridges: planks lying on the ground are no bridge");
        // Looked at one by one: the listed bridges are bridges.
        check(SceneryReview.Bridges.Length >= 4 && SceneryReview.Bridges.All(b => SceneryReview.Find(b.Game, b.Level, new Vector3f(b.X, b.Y, 0), true, b.Faces) is { Kind: SceneryKind.Bridge })
            && SceneryReview.Find(SceneryGame.SpyroTheDragon, "mistybog", new Vector3f(10435, 7660, 0), true, 10) == null,
            "bridges: the bridges looked at are found by game, level, foot and face count (and only so)");
        // Stood across a gap: stretched to it, each end of its deck exactly on the floor's height there.
        var c0 = cut[0];
        var piece = new SceneryPiece("s1:test:r0", SceneryGame.SpyroTheDragon, "mistybog", "Misty Bog", SceneryKind.Bridge, SceneryLook.Grassy,
            [.. c0.Faces.Select(f => new SceneryFace(f.Corners, 0, f.Paint, f.TwoSided, f.FrontReversed, f.Solid))], c0.Radius, c0.Height, c0.Trunk, 1, c0.At)
        { Reviewed = true, Front = c0.Front, HalfDepth = c0.HalfDepth, HalfWidth = c0.HalfWidth };
        check(RealBridges.Usable(piece) && RealBridges.Scale(piece, 1600) == null && RealBridges.Scale(piece, 120) == null, "bridges: a bridge is not stretched past what it can be");
        var s = RealBridges.Scale(piece, 380);
        check(s is { } sc && Math.Abs(sc.Along - (380 + 2 * RealBridges.Overlap) / 500.0) < 1e-6 && 120 * sc.Across >= RealBridges.MinDeck, $"bridges: stretched to the gap along its way, wide enough to cross ({s})");
        var from = (X: 1000.0, Y: 2000.0, Z: 500.0); var to = (X: 1000.0, Y: 2000.0 + 500 * s!.Value.Along, Z: 540.0);
        var stood = RealBridges.Stand(piece, s.Value, from, to, "bridge 1").ToList();
        var deck = stood.Where(p => p.Collides && Math.Abs(SceneryCutter.Up(p.Corners, p.FrontReversed)) >= 0.72).SelectMany(p => p.Corners).ToList();
        var near = deck.Where(v => v.Y <= from.Y + 4).ToList(); var far = deck.Where(v => v.Y >= to.Y - 4).ToList();
        check(stood.Count == 20 && near.Count > 0 && far.Count > 0 && near.All(v => Math.Abs(v.Z - from.Z) <= 1) && far.All(v => Math.Abs(v.Z - to.Z) <= 1)
            && deck.All(v => Math.Abs(v.X - from.X) <= 60 * s.Value.Across + 1) && stood.All(p => p.Group == "bridge 1"),
            $"bridges: stood across a gap, its deck's ends on the floor's heights ({near.Select(v => v.Z).DefaultIfEmpty().Min():0}..{far.Select(v => v.Z).DefaultIfEmpty().Max():0}), along the way across");
        // A board standing up across a deck's end (its own level's floor met it a step higher) is left out: here the floor
        // at the end is the deck's height, and the board would be a step Spyro cannot walk over.
        var riser = new SceneryFace([new(250, -60, 40), new(250, 60, 40), new(250, 60, 0), new(250, -60, 0)], 0, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], true, false, true);
        var withRiser = piece with { Faces = [.. piece.Faces, riser] };
        var stoodRiser = RealBridges.Stand(withRiser, s.Value, from, to, "bridge 1").ToList();
        check(stoodRiser.Count == stood.Count && stoodRiser.All(p => p.Corners.Max(v => v.Z) <= Math.Max(from.Z, to.Z) + 61),
            $"bridges: a board standing up across a deck's end is left out ({stoodRiser.Count} faces, {stood.Count} without it)");
        // In a level: islands' made bridges become the games' own where one fits.
        var pictures = new List<SceneryPicture> { new("s1:planks", SceneryGame.SpyroTheDragon, "mistybog", catalog.FindByKey("mistybog")!.SourceWadEntry, 7, new(120, 90, 50)) };
        var library = new SceneryLibrary { Spyro1Levels = ["mistybog"], Spyro2Levels = [], Pictures = pictures, Pieces = [piece with { Look = (SceneryLook)127 }] };
        var options = new RandomLevelOptions { Seed = 3, Style = LevelStyle.SkyIslands, Size = LevelSize.Medium, Theme = "mistybog" };
        var level = RandomLevelGenerator.Generate(options, catalog, compile: false, scenery: library);
        var before = Off(() => RandomLevelGenerator.Generate(options, catalog, compile: false, scenery: library));
        int real = level.Report.RealScenery.Where(k => k.Key.StartsWith("bridge", StringComparison.Ordinal)).Sum(k => k.Value);
        check(real > 0 && level.Report.MadeScenery.GetValueOrDefault("bridge") < before.Report.MadeScenery.GetValueOrDefault("bridge") + real
            && level.Scene.Surfaces.Any(f => f.Group is { } g && g.StartsWith("bridge ", StringComparison.Ordinal) && !f.NoCollision),
            $"bridges: in a level the games' own bridge stands where it fits ({real} real, {level.Report.MadeScenery.GetValueOrDefault("bridge")} made; {before.Report.MadeScenery.GetValueOrDefault("bridge")} made before)");
    }
}
