using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Random levels with swimming (no disc): lakes with a beach, a shelf and a deep floor to dive to, an islet a swim
/// reaches, treasure on the deep floor and nothing else under the water, the sea round islands swum in with its outer wall;
/// the level is marked to swim, Create BIN's preparation gives it its swim floors, and the places that cannot swim say so.
/// Levels made without the choice stay the levels they were (CrossGameCases pins them).</summary>
internal static class SwimCases
{
    private static double Up(Vector3f[] p)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int k = 0; k < p.Length; k++)
        {
            var a = p[k]; var b = p[(k + 1) % p.Length];
            nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
        }
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        return len <= 0 ? 0 : nz / len;
    }

    /// <summary>The height of the face under (x, y) among <paramref name="faces"/> (the highest at or below
    /// <paramref name="below"/>), or null.</summary>
    private static float? Under(IEnumerable<Vector3f[]> faces, float x, float y, float below)
    {
        float? best = null;
        foreach (var v in faces)
            for (int t = 1; t + 1 < v.Length; t++)
            {
                var (a, b, c) = (v[0], v[t], v[t + 1]);
                double den = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                if (Math.Abs(den) < 1e-9) continue;
                double l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / den, l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / den, l3 = 1 - l1 - l2;
                if (l1 < -1e-4 || l2 < -1e-4 || l3 < -1e-4) continue;
                float z = (float)(l1 * a.Z + l2 * b.Z + l3 * c.Z);
                if (z <= below && (best == null || z > best)) best = z;
            }
        return best;
    }

    private static void Routes(Action<bool, string> check)
    {
        AuthoredSurface Quad(string id, int x0, int y0, int x1, int y1, int z, AuthoredSurfaceKind? kind = null) =>
            new(id, [new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z)], new(128, 128, 128), null) { Kind = kind };
        var scene = SceneDocument.New("SWIM ROUTES") with
        {
            Spawn = new(80, 80, 254), Swimming = true,
            Surfaces =
            [
                Quad("shore", 0, 0, 192, 192, 240),
                Quad("lake", 192, 0, 384, 192, 220, AuthoredSurfaceKind.SwimWater),
                Quad("deep bed", 192, 0, 320, 192, 100),
                Quad("shallow bed", 320, 0, 384, 192, 180),
                Quad("hazard", 0, 192, 192, 512, 235, AuthoredSurfaceKind.DeadlyWater),
                Quad("hazard bed", 0, 192, 192, 512, 125),
                Quad("drop", -192, 0, 0, 192, 140, AuthoredSurfaceKind.SwimWater),
                Quad("drop bed", -192, 0, 0, 192, 20),
            ],
        };
        var grid = new LevelFill.FloorGrid(scene);
        var wet = grid.Walk(scene.Spawn, swim: true);
        var both = grid.Walk(scene.Spawn, swim: true, requireReturn: true);
        var stranded = grid.Nearest(new(-80, 80, 140));
        check(both.ContainsKey(grid.Nearest(new(240, 80, 220))), "swimming routes: the lake's beach connects both ways");
        check(wet.ContainsKey(stranded) && !both.ContainsKey(stranded), "swimming routes: a drop into water without a way out is one-way");
        check(!grid.IsWater(grid.Nearest(new(80, 220, 235))) && !wet.ContainsKey(grid.Nearest(new(80, 220, 125))),
            "swimming routes: deadly water and the floor under it cannot be used");
        check(grid.DiveBed(240, 80, 100, both) == 100 && grid.DiveBed(336, 80, 180, both) == null
            && grid.DiveBed(-80, 80, 20, both) == null, "swimming routes: treasure needs depth and a two-way swim route");
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        Routes(check);
        var coastalPlan = new TerrainPlan
        {
            Noise = new TerrainNoise(new LevelRandom(5)), Kind = EnclosureKind.Sea, SeaDepth = 160, SeaLevel = 500,
            Rise = 280, BankWidth = 220, CapWidth = 140,
        };
        var island = new TerrainZone { Kind = "room", Z = 510, Z1 = 510, Wobble = 0, Blend = 0 };
        island.Discs.Add((0, 0, 640));
        coastalPlan.Add(island);
        var mesh = new TerrainMesher(coastalPlan, 140);
        mesh.Build(new LevelRandom(7));
        var before = mesh.Reach(0, 0, []);
        Vector3f[] distant = [new(90000, 90000, 500), new(90200, 90000, 500), new(90000, 90200, 500)];
        mesh.Floors.Add((TerrainPlan.Sea, [-1, -2, -3], new(distant, SurfaceRole.Water, [1, 1, 1], AuthoredSurfaceKind.SwimWater, TerrainPlan.Sea, false)));
        var after = mesh.Reach(0, 0, []);
        check(before.SwimRegions > before.StrandedSwimRegions && after.SwimRegions == before.SwimRegions + 1 &&
            after.StrandedSwimRegions == before.StrandedSwimRegions + 1,
            "one unreachable pocket of a shared water layer cannot borrow another basin's shore");
        var swim = AuthoredSurfaceKind.SwimWater;
        // Lakes: a valley, a canyon, a castle.
        foreach (var (seed, style) in new[] { (11L, LevelStyle.Valley), (13L, LevelStyle.Valley), (11L, LevelStyle.Canyon), (13L, LevelStyle.Castle) })
        {
            string what = $"swimming: {style} {seed}";
            var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium, Swimming = true };
            var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
            var scene = r.Scene;
            var water = scene.Surfaces.Where(s => s.Kind == swim).ToList();
            check(water.Count >= 12 && scene.Swimming && r.Report.Features.Contains("swimming") && r.Report.Counts.GetValueOrDefault("lake to swim in") >= 1,
                $"{what}: has a lake to swim in and is marked to swim ({water.Count} water faces, {r.Report.Counts.GetValueOrDefault("lake to swim in")} lakes)");
            check(water.All(s => s.TwoSided && Up(s.Vertices) > 0.999 && s.Material != null), $"{what}: its water is flat, textured and seen from under it too");
            var bed = scene.Surfaces.Where((_, i) => r.Faces[i].Zone == "bed").ToList();
            check(bed.Count >= water.Count && bed.Select(s => s.Material).Distinct().Count() == 1 &&
                bed.All(s => s.Job is { } role && TextureNature.IsGroundJob(role)),
                $"{what}: one natural ground material across the shelf and deep floor");
            // Under every face of water lies its bed; somewhere deep enough to dive (Spyro the Dragon's swimming dives where the
            // bed is 50 under the swim floor, 20 under the water; Spyro 2 in deep water), and no deeper than Fill In's reach.
            var solid = scene.Surfaces.Where(s => s.Kind == null && !s.NoCollision).Select(s => s.Vertices).ToList();
            float waterZ = water[0].Vertices[0].Z;
            var depths = water.Select(s => { var c = s.Vertices; float x = c.Average(p => p.X), y = c.Average(p => p.Y), z = c.Average(p => p.Z); return Under(solid, x, y, z + 0.5f) is float bed ? z - bed : float.NaN; }).ToList();
            check(depths.All(d => float.IsFinite(d) && d >= -0.5f), $"{what}: a bed under every face of its water");
            check(depths.Max() >= 50 + NativeSwimming.SwimDepth + 20 && depths.Max() <= 200, $"{what}: deep enough to dive in, not too deep (deepest {depths.Max():0})");
            // The shore: where the water meets land, the land runs on at the water's height (a beach), and the bed's shelf
            // there is as gentle as a ramp Spyro walks: he wades out of the water and walks up.
            var rim = water.SelectMany(s => s.Vertices).GroupBy(p => (p.X, p.Y)).Where(g => g.Count() < 4).Select(g => g.First()).ToList();
            var landCorners = scene.Surfaces.Where(s => s.Kind == null && !s.NoCollision && Up(s.Vertices) >= Math.Cos(SpyroMoves.MaxWalkSlopeDegrees * Math.PI / 180) && s.Vertices.Average(p => p.Z) >= waterZ - 1)
                .SelectMany(s => s.Vertices).Select(p => (p.X, p.Y, p.Z)).ToHashSet();
            int beach = rim.Count(p => landCorners.Contains((p.X, p.Y, p.Z)));
            check(rim.Count > 0 && beach >= 0.25 * rim.Count, $"{what}: a walkable beach along its shore ({beach} of {rim.Count} shore corners)");
            var shelf = scene.Surfaces.Where(s => s.Kind == null && s.Vertices.All(p => p.Z < waterZ + 0.5f && p.Z > waterZ - 30) && water.Any(w => Math.Abs(w.Vertices.Average(p => p.X) - s.Vertices.Average(p => p.X)) < 1 && Math.Abs(w.Vertices.Average(p => p.Y) - s.Vertices.Average(p => p.Y)) < 1)).ToList();
            check(shelf.Count > 0 && shelf.Count(s => Up(s.Vertices) >= Math.Cos(SpyroMoves.MaxWalkSlopeDegrees * Math.PI / 180)) >= 0.85 * shelf.Count,
                $"{what}: the shelf under the shallow water is walkable ({shelf.Count} faces)");
            // Every floor reached, the islet in a lake by swimming.
            check(r.Report.Unreached + r.Report.NoWayBack == 0, $"{what}: every floor reached and left ({r.Report.Unreached} unreached, {r.Report.NoWayBack} no way back)");
            // Random objects: treasure on the deep floor, nothing else under the water.
            var plan = RandomLevelCases.Scatter(scene, seed, 400, LevelDifficulty.Medium);
            bool Wet(Vector3f p) => Under(water.Select(s => s.Vertices), p.X, p.Y, 16383) is float w && p.Z < w - 4;
            int deepGems = plan.Gems.Count(g => Wet(g.Position));
            bool anyUnder = (scene.Design ?? []).Any(d => d.Kind == "underwater");
            check(!anyUnder || deepGems >= 1, $"{what}: gems on the lake's deep floor ({deepGems})");
            check(plan.Gems.Select((gem, i) => Wet(gem.Position) == plan.UnderwaterGemGroups.Contains(plan.GemGroups[i])).All(correct => correct),
                $"{what}: the placer can distinguish dive gems from those it should snap to dry ground");
            check(plan.Items.All(i => !Wet(i.Position)), $"{what}: nothing but gems under the water ({string.Join(", ", plan.Items.Where(i => Wet(i.Position)).Select(i => i.Kind))})");
            check(plan.Treasure == 400, $"{what}: the treasure still adds up ({plan.Treasure})");
            // Create BIN's preparation: the water drawn only over a swim floor 20 under it; the controller goes in.
            var prepared = NativeSwimming.Prepare(scene);
            int floors = prepared.CollisionFaces?.Count(f => f.Kind == swim) ?? 0;
            check(NativeSwimming.Applies(scene) && floors == water.Count && prepared.Surfaces.Where(s => water.Any(w => w.Id == s.Id)).All(s => s.NoCollision && s.Kind == null),
                $"{what}: Create BIN gives it {floors} swim floors under drawn-only water");
            check(NativeSwimming.WhyNot(scene) is { } fresh && fresh.Contains("new level slot") && NativeSwimming.WhyNot(scene with { WorldLevelId = 71 }) == null,
                $"{what}: the new level slot says why it can't swim; a level of the new world can");
            if (seed == 11 && style == LevelStyle.Valley)
            {
                // It compiles as Create BIN makes it (swim floors, drawn-only water), and the same seed and choices make the same level.
                try { NativeAuthoredMesh.Compile(prepared, prepared.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct().ToList()); check(true, $"{what}: compiles"); }
                catch (InvalidDataException e) { check(false, $"{what}: does not compile: {e.Message}"); }
                var again = RandomLevelGenerator.Generate(options, catalog, compile: false);
                check(again.Scene.Fingerprint() == scene.Fingerprint(), $"{what}: the same seed and choices make the same level");
                var dry = RandomLevelGenerator.Generate(options with { Swimming = false }, catalog, compile: false);
                var plain = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium }, catalog, compile: false);
                check(!dry.Scene.Swimming && dry.Scene.Surfaces.All(s => s.Kind != swim) && dry.Scene.Fingerprint() == plain.Scene.Fingerprint(), $"{what}: without swimming, no swim water");
                // On the Spyro 2 tab the same lakes (Spyro 2's own swimming water where the level has it).
                var s2 = RandomLevelGenerator.Generate(options with { ForGame = SceneryGame.Spyro2, HostLevel = "Idol Springs" }, catalog, compile: false);
                check(s2.Scene.Surfaces.Count(s => s.Kind == swim) >= 12 && s2.Scene.Swimming, $"{what}: made for a Spyro 2 level, it has its lakes");
            }
        }
        // Left to the seed: some levels swim, some don't, the same way every time.
        {
            int swum = 0;
            for (long seed = 41; seed < 49; seed++)
            {
                var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Swimming = null };
                var a = RandomLevelGenerator.Generate(o, catalog, compile: false);
                if (a.Scene.Swimming) swum++;
            }
            check(swum is > 0 and < 8, $"swimming left to the seed: {swum} of 8 levels swim");
        }
        // On islands, verify the rendered geometry separately from the swim limits.
        foreach (long seed in new[] { 11L, 12L })
        {
            string what = $"swimming: Islands {seed}";
            var r = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = LevelStyle.Islands, Size = LevelSize.Medium, Swimming = true }, catalog, compile: false);
            var sea = r.Scene.Surfaces.Where(s => s.Kind == swim && !s.NoCollision).ToList();
            check(r.Scene.Swimming && sea.Count >= 100 && r.Report.Counts.ContainsKey("sea to swim in"), $"{what}: the sea is swum in ({sea.Count} faces)");
            var hidden = r.Scene.CollisionFaces ?? [];
            float seaZ = sea[0].Vertices[0].Z;
            int walls = hidden.Count(f => f.Vertices.Max(p => p.Z) > seaZ + 100 && Up(f.Vertices) is > -0.1 and < 0.1);
            var beds = r.Scene.Surfaces.Where((_, i) => r.Faces[i].Zone == "bed").ToList();
            var rim = r.Scene.Surfaces.Where((_, i) => r.Faces[i].Zone == "sea rim").ToList();
            int deep = beds.Count(f => Up(f.Vertices) > 0.9 && f.Vertices.All(p => p.Z < seaZ - 80));
            check(walls >= 20 && deep >= 20, $"{what}: a wall round the sea's outer edge ({walls}) and a visible deep floor far out ({deep})");
            check(hidden.All(f => Math.Abs(Up(f.Vertices)) < 0.1), $"{what}: no underwater floor exists only as collision");
            check(rim.Count > 0 && rim.All(f => f.NoCollision && f.Material != null && f.NaturalJob &&
                f.Vertices.All(p => p.Z <= seaZ)), $"{what}: textured rock walls stay below water and clear of the playable space ({rim.Count})");
            var solid = beds.Where(f => !f.NoCollision && f.Material != null).Select(f => f.Vertices).ToList();
            int missing = sea.Count(s =>
            {
                float x = s.Vertices.Average(p => p.X), y = s.Vertices.Average(p => p.Y);
                return Under(solid, x, y, seaZ + 0.5f) == null;
            });
            check(missing == 0, $"{what}: a visible solid bed under every water face ({missing} missing)");
            var prepared = NativeSwimming.Prepare(r.Scene);
            try
            {
                NativeAuthoredMesh.Compile(prepared, prepared.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct().ToList());
                check(true, $"{what}: the complete coast and seabed compile");
            }
            catch (InvalidDataException e) { check(false, $"{what}: {e.Message}"); }
            check(r.Report.Unreached + r.Report.NoWayBack == 0, $"{what}: every island reached and left");
            check(NativeSwimming.Prepare(r.Scene).CollisionFaces!.Count(f => f.Kind == swim) == sea.Count, $"{what}: swim floors under the whole sea");
            var plan = RandomLevelCases.Scatter(r.Scene, seed, 300, LevelDifficulty.Medium);
            bool Wet(Vector3f p) => Under(sea.Select(s => s.Vertices), p.X, p.Y, 16383) is float w && p.Z < w - 4;
            check(plan.Gems.Count(g => Wet(g.Position)) >= 1 && plan.Items.All(i => !Wet(i.Position)), $"{what}: gems on the sea's bed, nothing else under the water");
        }
    }
}
