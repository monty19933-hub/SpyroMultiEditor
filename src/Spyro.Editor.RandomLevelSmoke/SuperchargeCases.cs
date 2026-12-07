using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Supercharge tracks down to metal chests (2026-11-22), checked without the discs: the rules
/// (<see cref="SuperchargeRules"/>: the run-up measured in Haunted Towers, the slopes that work, plain refusals), levels
/// asked for without them are as they were, and every kind that takes one lays it as the rules ask: a straight run of
/// supercharge ground, downhill all the way, long enough at its slope, walked to and back from the start, with the metal
/// chest of Random objects at its foot and nothing else standing on the way down.</summary>
internal static class SuperchargeCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        // 1. The rules.
        check(SuperchargeRules.RunUpNeeded(15) is double r15 && r15 > 700 && r15 < 780, $"supercharge: about 740 units at 15 degrees ({SuperchargeRules.RunUpNeeded(15):F0})");
        check(SuperchargeRules.RunUpNeeded(12) > SuperchargeRules.RunUpNeeded(15) && SuperchargeRules.RunUpNeeded(18) < SuperchargeRules.RunUpNeeded(15), "supercharge: gentler slopes need longer runs");
        check(SuperchargeRules.RunUpNeeded(11) == null && SuperchargeRules.RunUpNeeded(19) == null, "supercharge: no run-up outside the slopes measured to work");
        static Vector3f V(float x, float y, float z) => new(x, y, z);
        string? Problem(float run, float drop, double half = 125) => SuperchargeRules.TrackProblem(V(0, 0, 500), V(run, 0, 500 - drop), half);
        check(Problem(900, 240) == null, "supercharge: 900 units dropping 240 (15 degrees), 250 wide works");
        check(Problem(900, -100) is { } up && up.Contains("downhill"), "supercharge: an uphill track is refused");
        check(Problem(900, 90) is { } gentle && gentle.Contains("gentle"), "supercharge: a gentle track is refused");
        check(Problem(900, 400) is { } steep && steep.Contains("walk back up"), "supercharge: a steep track is refused");
        check(Problem(500, 134) is { } shortRun && shortRun.Contains("units long"), "supercharge: a short track is refused");
        check(Problem(900, 240, 60) is { } narrow && narrow.Contains("narrow"), "supercharge: a narrow track is refused");
        string none = SuperchargeRules.NoGroundMessage("MY LEVEL");
        check(none.Contains("MY LEVEL") && none.Contains("supercharge") && none.Contains("Tile Type") && !none.Contains("0x"), "supercharge: the no-ground refusal is in plain words");
        check(SuperchargeRules.HasSuperchargeGround(SceneryGame.SpyroTheDragon) && SuperchargeRules.HasSuperchargeGround(SceneryGame.YearOfTheDragon) &&
              !SuperchargeRules.HasSuperchargeGround(SceneryGame.Spyro2), "supercharge: ground in Spyro the Dragon and Year of the Dragon, a power-up only in Spyro 2");
        // A level made by hand (no tracks in its design): a metal chest is breakable when the level has supercharge ground.
        {
            AuthoredSurface Tile(float x, AuthoredSurfaceKind? kind) => new(Guid.NewGuid().ToString("N"), [new(x, 0, 500), new(x + 256, 0, 500), new(x + 256, 256, 500), new(x, 256, 500)], new(128, 128, 128), null) { Kind = kind };
            var hand = SceneDocument.New("BY HAND") with { Surfaces = [Tile(0, null), Tile(256, null)] };
            check(!SuperchargeRules.MetalChestBreakable(hand, new(100, 100, 500)), "supercharge: a hand-made level without supercharge ground: its metal chest cannot be broken");
            check(SuperchargeRules.MetalChestBreakable(hand with { Surfaces = [Tile(0, null), Tile(256, AuthoredSurfaceKind.Supercharge)] }, new(100, 100, 500)),
                "supercharge: a hand-made level with supercharge ground: its metal chest can be broken");
        }
        check(SuperchargeRules.MetalChestClass(SceneryGame.SpyroTheDragon) == 0x191 && LevelScatter.Chests.Contains(LevelScatter.Kind.MetalChest), "supercharge: Spyro the Dragon's metal chest is class 0x191, a chest Random objects knows");

        // 2. Asked for as before (the default): no supercharge ground, no track, the same level as asking for none.
        foreach (var (seed, style) in new[] { (11L, LevelStyle.Valley), (15L, LevelStyle.Canyon), (16L, LevelStyle.Castle) })
        {
            var plain = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Small }, catalog, compile: false);
            var off = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Small, SuperchargeTracks = false }, catalog, compile: false);
            check(plain.Scene.Fingerprint() == off.Scene.Fingerprint() && !plain.Scene.Surfaces.Any(s => s.Kind == AuthoredSurfaceKind.Supercharge) &&
                  plain.Report.Counts.GetValueOrDefault("supercharge track to a metal chest") == 0 && !(plain.Scene.Design ?? []).Any(d => d.Kind == SuperchargeRules.TrackSpot),
                $"supercharge: {style} {seed} asked for as before has no track and is the level with none asked for");
        }

        // 3. Asked for: every kind that takes one, a few seeds each.
        int levels = 0, made = 0;
        var kinds = new[] { LevelStyle.Valley, LevelStyle.Canyon, LevelStyle.Caverns, LevelStyle.Castle, LevelStyle.Coast, LevelStyle.TempleTown, LevelStyle.Badlands };
        foreach (var style in kinds)
            foreach (long seed in new long[] { 3, 8, 21 })
            {
                if (Environment.GetEnvironmentVariable("SUPERCHARGE_ONLY") is { Length: > 0 } only && only != $"{style}:{seed}") continue;
                var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium, SuperchargeTracks = true };
                var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
                levels++;
                string where = $"{style} {seed}";
                check(RandomLevelGenerator.Generate(options, catalog, compile: false).Scene.Fingerprint() == r.Scene.Fingerprint(), $"supercharge: {where} the same seed the same level");
                var design = r.Scene.Design ?? [];
                var tops = design.Where(d => d.Kind == SuperchargeRules.TrackSpot).ToList();
                int counted = r.Report.Counts.GetValueOrDefault("supercharge track to a metal chest");
                check(tops.Count == counted, $"supercharge: {where} marks each track it counts ({tops.Count} marked, {counted} counted)");
                if (Environment.GetEnvironmentVariable("SUPERCHARGE_DEBUG") == "1") Console.Error.WriteLine($"LEVEL {where}: {tops.Count} tracks, {r.Report.Faces} faces, superfaces {r.Scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.Supercharge)}");
                if (tops.Count == 0) continue;
                made++;
                var grid = new LevelFill.FloorGrid(r.Scene);
                var walk = grid.Walk(r.Scene.Spawn);
                var superFaces = r.Scene.Surfaces.Where(s => s.Kind == AuthoredSurfaceKind.Supercharge).ToList();
                check(superFaces.Count > 0 && NativeSuperchargeAnimationsNeeded(r.Scene), $"supercharge: {where} has supercharge ground (Create BIN gives Spyro his supercharge moves)");
                foreach (var top in tops)
                {
                    var foot = design.FirstOrDefault(d => d.Kind == SuperchargeRules.ChestSpot && d.Room == top.Room);
                    check(foot != null, $"supercharge: {where} track {top.Room} has its metal chest spot");
                    if (foot == null) continue;
                    float dx = foot.At.X - top.At.X, dy = foot.At.Y - top.At.Y, length = MathF.Sqrt(dx * dx + dy * dy);
                    // Down the line from the top to the chest: the floor under each step, never rising, supercharge ground
                    // for long enough at the slope it has.
                    float? last = null; bool down = true; float superRun = 0, superDrop = 0; float? superFrom = null;
                    for (float s = 0; s <= length; s += 20)
                    {
                        float x = top.At.X + dx * s / length, y = top.At.Y + dy * s / length;
                        float? z = grid.FloorNear(x, y, (last ?? top.At.Z) + 12);
                        if (z == null) { down = false; break; }
                        // (Downhill from where the supercharge ground starts; the room's floor before it is the run-in.)
                        if (last != null && superFrom != null && z > last + 3) down = false;
                        if (superFrom == null && Math.Abs(z.Value - top.At.Z) > 24) down = false;
                        bool onSuper = superFaces.Any(f => Inside(f, x, y) && Math.Abs(HeightOn(f, x, y) - z.Value) < 6);
                        if (onSuper) { superFrom ??= z; superRun += 20; superDrop = superFrom.Value - z.Value; }
                        if (Environment.GetEnvironmentVariable("SUPERCHARGE_DEBUG") == "1") Console.Error.WriteLine($"{where} t{top.Room} s {s:F0} at {x:F0},{y:F0} z {z} super {onSuper} floors {string.Join("/", grid.Floors(x, y).Select(f => $"{f.Z:F0}{(f.Plain ? "" : "*")}"))}");
                        last = z;
                    }
                    double slope = Math.Atan2(superDrop, Math.Max(1, superRun)) * 180 / Math.PI;
                    check(down, $"supercharge: {where} track {top.Room} runs downhill all the way from its top to the chest");
                    check(slope >= 12 && slope <= 18.5, $"supercharge: {where} track {top.Room} slopes {slope:F1} degrees on average (12 to 18.5)");
                    double need = SuperchargeRules.RunUpNeeded(Math.Clamp(slope, 12, 18)) ?? double.MaxValue;
                    check(superRun >= need * 0.95, $"supercharge: {where} track {top.Room} has {superRun:F0} units of supercharge ground down the line ({need:F0} needed at {slope:F1} degrees)");
                    // Walked to from the start, and back: the top and the chest are on the walk from where Spyro arrives.
                    bool Reached(Vector3f p) => walk.Keys.Any(c => { var q = grid.Point(c); return Math.Abs(q.X - p.X) <= 48 && Math.Abs(q.Y - p.Y) <= 48 && Math.Abs(q.Z - p.Z) <= 30; });
                    check(Reached(top.At) && Reached(foot.At), $"supercharge: {where} track {top.Room}: its top and its chest are reached on foot from the start");
                    // The faces of the track steep enough to walk back up (with the eased ramp's peak).
                    double steepest = superFaces.Where(f => Near(f, top.At, foot.At, 140)).Select(Steepness).DefaultIfEmpty(0).Max();
                    check(steepest <= SpyroMoves.MaxWalkSlopeDegrees, $"supercharge: {where} track {top.Room} is at most {steepest:F1} degrees steep (walked back up)");
                }
                // Random objects: the metal chest at each track's foot, nothing else standing on the way down.
                var plan = LevelScatter.Make(r.Scene, new LevelScatter.Request(seed, 6, 4, 300, 200) { ChestKinds = LevelScatter.Chests.ToHashSet(), Exit = true }, r.Scene.GemSpots);
                var metal = plan.Items.Where(i => i.Kind == LevelScatter.Kind.MetalChest).ToList();
                check(metal.Count == tops.Count && metal.All(m => design.Any(d => d.Kind == SuperchargeRules.ChestSpot && Dist(d.At, m.Position) < 1)) && metal.All(m => m.Reward >= 5),
                    $"supercharge: {where} Random objects puts a metal chest with good gems at each track's foot ({metal.Count} for {tops.Count})");
                foreach (var top in tops)
                {
                    var foot = design.First(d => d.Kind == SuperchargeRules.ChestSpot && d.Room == top.Room);
                    var inWay = plan.Items.Where(i => i.Kind != LevelScatter.Kind.MetalChest && SegmentDistance(i.Position, top.At, foot.At) < 80).ToList();
                    check(inWay.Count == 0, $"supercharge: {where} track {top.Room}: nothing stands on the way down ({string.Join(", ", inWay.Select(i => i.Kind))})");
                }
                // The logic's rule: a metal chest at a working track's foot can be broken; moved off it, or in the same
                // level without its supercharge ground, it cannot.
                foreach (var m in metal)
                {
                    check(SuperchargeRules.MetalChestBreakable(r.Scene, m.Position), $"supercharge: {where} the logic counts the metal chest at the track's foot as breakable");
                    check(!SuperchargeRules.MetalChestBreakable(r.Scene, m.Position with { X = m.Position.X + 400 }), $"supercharge: {where} the logic counts a metal chest away from the track as unbreakable");
                    var noGround = r.Scene with { Surfaces = [.. r.Scene.Surfaces.Select(s => s.Kind == AuthoredSurfaceKind.Supercharge ? s with { Kind = null } : s)] };
                    check(!SuperchargeRules.MetalChestBreakable(noGround, m.Position), $"supercharge: {where} the logic counts the metal chest as unbreakable without its supercharge ground");
                }
                var without = LevelScatter.Make(r.Scene, new LevelScatter.Request(seed, 6, 4, 300, 200) { ChestKinds = LevelScatter.Chests.Where(k => k != LevelScatter.Kind.MetalChest).ToHashSet() }, r.Scene.GemSpots);
                check(!without.Items.Any(i => i.Kind == LevelScatter.Kind.MetalChest) && without.Notes.Any(n => n.Contains("supercharge track")), $"supercharge: {where} with no metal chest to place, none is placed and the note says so");
            }
        check(made >= levels / 2, $"supercharge: most kinds' levels asked for a track have one ({made} of {levels})");
        // Never a metal chest without a track.
        var noTrack = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 11, Style = LevelStyle.Valley, Size = LevelSize.Small }, catalog, compile: false);
        check(!LevelScatter.Make(noTrack.Scene, new LevelScatter.Request(11, 6, 4, 300, 200) { ChestKinds = LevelScatter.Chests.ToHashSet() }, noTrack.Scene.GemSpots).Items.Any(i => i.Kind == LevelScatter.Kind.MetalChest),
            "supercharge: no metal chest in a level without a supercharge track");
        var openGround = noTrack.Scene with
        {
            Design = [new(SuperchargeRules.TrackSpot, new(1400, 1600, 500), new(2600, 1600, 500), 0),
                new(SuperchargeRules.ChestSpot, new(2600, 1600, 500), new(1400, 1600, 500), 0)],
        };
        var marked = LevelScatter.Make(openGround, new LevelScatter.Request(11, 6, 4, 300, 200) { ChestKinds = LevelScatter.Chests.ToHashSet() }, openGround.GemSpots);
        check(!marked.Items.Any(i => i.Kind == LevelScatter.Kind.MetalChest) && marked.Notes.Any(n => n.Contains("unusable supercharge chest")),
            "supercharge: a track marker without chargeable terrain cannot put treasure in a metal chest");
        // Islands and homeworlds have none.
        foreach (var (style, doors) in new[] { (LevelStyle.Islands, 0), (LevelStyle.SkyIslands, 0), (LevelStyle.Valley, 3) })
        {
            var r = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 5, Style = style, Size = LevelSize.Medium, SuperchargeTracks = true, Doorways = doors }, catalog, compile: false);
            check(!r.Scene.Surfaces.Any(s => s.Kind == AuthoredSurfaceKind.Supercharge), $"supercharge: {(doors > 0 ? "a homeworld" : style.ToString())} has no track");
        }
    }

    private static bool NativeSuperchargeAnimationsNeeded(SceneDocument scene) => Spyro.Editor.Core.Exporting.NativeSuperchargeAnimations.Needed(scene);
    private static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    private static float SegmentDistance(Vector3f p, Vector3f a, Vector3f b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        float t = l2 <= 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1);
        float x = a.X + dx * t - p.X, y = a.Y + dy * t - p.Y;
        return MathF.Sqrt(x * x + y * y);
    }
    private static bool Near(AuthoredSurface f, Vector3f a, Vector3f b, float d) => f.Vertices.Any(v => SegmentDistance(v, a, b) < d);
    private static double Steepness(AuthoredSurface f)
    {
        var v = f.Vertices;
        float ux = v[1].X - v[0].X, uy = v[1].Y - v[0].Y, uz = v[1].Z - v[0].Z, wx = v[2].X - v[0].X, wy = v[2].Y - v[0].Y, wz = v[2].Z - v[0].Z;
        float nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx, len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
        return len == 0 ? 0 : Math.Acos(Math.Abs(nz) / len) * 180 / Math.PI;
    }
    private static bool Inside(AuthoredSurface f, float x, float y)
    {
        var v = f.Vertices;
        for (int t = 1; t + 1 < v.Length; t++)
        {
            var (a, b, c) = (v[0], v[t], v[t + 1]);
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(d) < 1e-6f) continue;
            float l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d;
            if (l1 >= -1e-4f && l2 >= -1e-4f && 1 - l1 - l2 >= -1e-4f) return true;
        }
        return false;
    }
    private static float HeightOn(AuthoredSurface f, float x, float y)
    {
        var v = f.Vertices;
        for (int t = 1; t + 1 < v.Length; t++)
        {
            var (a, b, c) = (v[0], v[t], v[t + 1]);
            float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(d) < 1e-6f) continue;
            float l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, l3 = 1 - l1 - l2;
            if (l1 >= -1e-4f && l2 >= -1e-4f && l3 >= -1e-4f) return l1 * a.Z + l2 * b.Z + l3 * c.Z;
        }
        return float.NaN;
    }
}
