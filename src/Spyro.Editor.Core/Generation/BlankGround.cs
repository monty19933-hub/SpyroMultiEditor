using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Generation;

/// <summary>☰ › Start Blank in Current Level… on the Spyro 2 and Year of the Dragon tabs: the ground a level starts over
/// with, as Spyro the Dragon's Start Blank begins with its meadow (<see cref="StarterLevel"/>). A wide, flat field of grass
/// (<see cref="Tiles"/> × <see cref="Tiles"/> tiles of <see cref="StarterLevel.Tile"/> units) with a stone path from
/// Spyro's start across it, and a place on open floor for each doorway the level keeps (a homeworld's to its levels, a
/// level's into its sub-areas). It goes through the very same way into the game as a random level made in the level's
/// place (the new ground's compiler, the doorways, the objects placed over it), so it is given to that way as a
/// <see cref="RandomLevelResult"/>.</summary>
public static class BlankGround
{
    /// <summary>The field's tiles along each side: 32 × 128 = 4,096 units, about a small random level, so a level's own
    /// objects have room on it.</summary>
    public const int Tiles = 32;
    public const float Floor = StarterLevel.Floor;
    /// <summary>The field's south-west corner: away from the map's edge, as the meadow's.</summary>
    public const float Origin = StarterLevel.Origin;
    /// <summary>The name the new ground is called by ("a blank ground").</summary>
    public const string Name = "Blank ground";

    /// <summary>The field, with <paramref name="doorways"/> places for doorways (0: none).</summary>
    public static RandomLevelResult Make(LevelCatalog catalog, int doorways = 0)
    {
        bool textured = catalog.FindByKey(GroundTypes.Grass.LevelKey) != null && catalog.FindByKey(GroundTypes.Stone.LevelKey) != null;
        AuthoredSurface Face(GroundType ground, Vector3f[] corners) => textured
            ? ground.Apply(new(Guid.NewGuid().ToString("N"), corners, new(128, 128, 128), null), catalog)
            : new(Guid.NewGuid().ToString("N"), corners, ground.Plain, null) { Kind = ground.Kind };
        const float tile = StarterLevel.Tile;
        int middle = Tiles / 2;
        List<AuthoredSurface> faces = [];
        for (int j = 0; j < Tiles; j++)
            for (int i = 0; i < Tiles; i++)
            {
                float x0 = Origin + i * tile, y0 = Origin + j * tile, x1 = x0 + tile, y1 = y0 + tile;
                // The path: two tiles wide, from the start northwards across the field.
                bool path = (i == middle - 1 || i == middle) && j >= 1 && j < Tiles - 1;
                faces.Add(Face(path ? GroundTypes.Stone : GroundTypes.Grass, [new(x0, y0, Floor), new(x1, y0, Floor), new(x1, y1, Floor), new(x0, y1, Floor)]));
            }
        var artisans = catalog.FindByKey("artisans");
        var scene = SceneDocument.New(Name) with
        {
            Spawn = new(Origin + middle * tile, Origin + 3 * tile, Floor + 32), Heading = 64, Surfaces = faces,
            SkyColor = new(104, 152, 208), SkySourceWadEntry = artisans?.SourceWadEntry,
        };
        return WithPlaces(scene, doorways, new RandomLevelReport { Seed = 1, Theme = "", Layout = "blank", Summary = "A blank ground: a flat field of grass with a stone path." }, textured ? GroundTypes.Stone.Material(catalog) : null);
    }

    /// <summary>Any scene (a level of another game, say) as a <see cref="RandomLevelResult"/> with <paramref name="doorways"/>
    /// places for doorways on its open, level floor (<see cref="Spyro2Homeworlds.PlacesFor"/>; fewer when it has no room
    /// for more). Its floor: the faces that lie nearly flat, are not water, lava or ooze, and that Spyro walks to from his
    /// start (faces he can stand on, joined corner to corner, from the one under his start: a level's roofs and ledges
    /// out of reach take no doorway).</summary>
    public static RandomLevelResult WithPlaces(SceneDocument scene, int doorways, RandomLevelReport? report = null, AuthoredMaterial? doorwayMaterial = null)
    {
        var made = Places(scene, doorways, report, doorwayMaterial, jumps: false);
        if (doorways <= 0 || made.Doorways.Count >= doorways) return made;
        // (2026-11-30) Not room for all on the floor Spyro walks to: the floor he jumps or glides to as well (a Spyro the
        // Dragon level's islands and ledges across its deadly water), then places as small as a sub-area doorway's frame
        // needs (SmallClear), then a low stone platform on open floor for each place still missing (Platforms).
        var more = Places(scene, doorways, report, doorwayMaterial, jumps: true, out var reached);
        if (more.Doorways.Count < doorways)
            more = more with { Doorways = Spyro2Homeworlds.PlacesFor(more with { Doorways = [] }, doorways, SmallClear, SmallApart, reached, Front) };
        if (more.Doorways.Count < doorways && Platforms(more, doorways) is { } raised) more = raised;
        return more.Doorways.Count > made.Doorways.Count ? more : made;
    }

    /// <summary>A small place's clear floor round it (editor units: room for a sub-area doorway's frame, 172 wide, and Spyro
    /// in front of it) and how far apart small places stand.</summary>
    public const float SmallClear = 140, SmallApart = 360;
    /// <summary>A platform's half side, its height over the highest floor under it, and how far it may stand over the lowest
    /// (editor units).</summary>
    public const float PlatformHalf = 120, PlatformRise = 24, PlatformSpan = 40;

    /// <summary>Where Spyro comes back out of a sub-area doorway, in front of it (editor units; the compile tries 150, then
    /// 120: <see cref="YearOfTheDragon.YearOfTheDragonSubDoorways.ArriveNear"/>).</summary>
    public const float Front = 130;

    private static RandomLevelResult Places(SceneDocument scene, int doorways, RandomLevelReport? report, AuthoredMaterial? doorwayMaterial, bool jumps) =>
        Places(scene, doorways, report, doorwayMaterial, jumps, out _);

    private static RandomLevelResult Places(SceneDocument scene, int doorways, RandomLevelReport? report, AuthoredMaterial? doorwayMaterial, bool jumps,
        out Func<float, float, float, bool>? reach)
    {
        reach = null;
        static (float Up, bool Liquid) Slope(AuthoredSurface s)
        {
            var v = s.Vertices;
            if (v.Length < 3) return (0, false);
            float ux = v[1].X - v[0].X, uy = v[1].Y - v[0].Y, uz = v[1].Z - v[0].Z, wx = v[2].X - v[0].X, wy = v[2].Y - v[0].Y, wz = v[2].Z - v[0].Z;
            float nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx;
            float length = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            return (length > 1e-3f ? MathF.Abs(nz) / length : 0, s.Kind is { Type: 0 or 3 });   // water, lava, ooze (and swimming water)
        }
        var surfaces = scene.Surfaces;
        var slopes = surfaces.Select(Slope).ToList();
        // Faces Spyro stands on (up to about 45°), joined where they share a corner; the walk from the face under his start.
        bool Standing(int i) => slopes[i].Up > 0.7f && !slopes[i].Liquid;
        static (int, int, int) Key(Vector3f p) => ((int)MathF.Round(p.X / 4), (int)MathF.Round(p.Y / 4), (int)MathF.Round(p.Z / 4));
        Dictionary<(int, int, int), List<int>> byCorner = [];
        for (int i = 0; i < surfaces.Count; i++)
            if (Standing(i))
                foreach (var p in surfaces[i].Vertices)
                {
                    if (!byCorner.TryGetValue(Key(p), out var list)) byCorner[Key(p)] = list = [];
                    list.Add(i);
                }
        var start = scene.Spawn;
        int? first = null; float best = float.MaxValue;
        for (int i = 0; i < surfaces.Count; i++)
        {
            if (!Standing(i)) continue;
            var v = surfaces[i].Vertices;
            float cx = v.Average(p => p.X), cy = v.Average(p => p.Y), cz = v.Average(p => p.Z);
            if (cz > start.Z + 64) continue;
            float d = (cx - start.X) * (cx - start.X) + (cy - start.Y) * (cy - start.Y) + 4 * (start.Z - cz) * (start.Z - cz);
            if (d < best) { best = d; first = i; }
        }
        var reached = new bool[surfaces.Count];
        if (first is int seed)
        {
            var queue = new Queue<int>([seed]);
            reached[seed] = true;
            while (queue.Count > 0)
                foreach (var p in surfaces[queue.Dequeue()].Vertices)
                    foreach (int next in byCorner[Key(p)])
                        if (!reached[next]) { reached[next] = true; queue.Enqueue(next); }
        }
        else Array.Fill(reached, true);
        if (jumps)
        {
            // (Every floor Spyro walks, jumps or glides to from his start, as the compile's own check finds it: the scene's
            // ground surveyed as the compiled ground is, Spyro2ScatterSurvey.)
            var floor = new Spyro2ScatterFloor(SurveyTriangles(scene));
            var survey = floor.Survey(scene.Spawn);
            bool Reached(float x, float y, float z) => floor.Under(new(x, y, z + 24), 24, 96) is { } c && survey.Reached(c);
            reach = Reached;
            for (int i = 0; i < surfaces.Count; i++)
                if (!reached[i] && Standing(i))
                {
                    var v = surfaces[i].Vertices;
                    reached[i] = Reached(v.Average(p => p.X), v.Average(p => p.Y), v.Average(p => p.Z));
                }
        }
        var materials = surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Where(m => !Spyro1Liquids.IsHostLiquid(m)).Distinct().ToList();
        var made = new RandomLevelResult(scene, report ?? new RandomLevelReport { Seed = 1, Theme = "", Summary = scene.Name }, [], materials)
        {
            Map = [], MapWidth = 0, MapHeight = 0,
            DoorwayMaterial = doorwayMaterial ?? materials.FirstOrDefault(),
            PlayFloor = [.. surfaces.Select((s, i) => reached[i] && slopes[i].Up > 0.97f && !slopes[i].Liquid)],
        };
        return doorways <= 0 ? made : made with { Doorways = Spyro2Homeworlds.PlacesFor(made, doorways) };
    }

    /// <summary>A low stone platform (<see cref="PlatformHalf"/> each way from its middle, <see cref="PlatformRise"/> over the
    /// highest floor under it) for each doorway place still missing, on the play floor where nothing stands within the
    /// platform over it and the floor under it lies within <see cref="PlatformSpan"/>, as far from the start and the other
    /// places as can be; null when none fits. The platform's top is play floor; the places are found again.</summary>
    private static RandomLevelResult? Platforms(RandomLevelResult made, int doorways)
    {
        var scene = made.Scene;
        var surfaces = scene.Surfaces;
        var start = scene.Spawn;
        // Play floor faces' middles (candidate middles) and every face's box (for what stands over a platform).
        var floor = new List<(Vector3f C, int I)>();
        for (int i = 0; i < surfaces.Count && i < made.PlayFloor.Count; i++)
            if (made.PlayFloor[i] && surfaces[i].Vertices.Length >= 3)
                floor.Add((new(surfaces[i].Vertices.Average(v => v.X), surfaces[i].Vertices.Average(v => v.Y), surfaces[i].Vertices.Average(v => v.Z)), i));
        if (floor.Count == 0) return null;
        static float D(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        List<Vector3f> taken = [.. made.Doorways.Select(d => d.Position)];
        List<AuthoredSurface> added = [];
        var material = made.DoorwayMaterial;
        for (int need = doorways - made.Doorways.Count; need > 0; need--)
        {
            (Vector3f Top, float Score)? best = null;
            foreach (var (c, _) in floor)
            {
                if (D(c, start) < Spyro2Homeworlds.FromStart || taken.Any(t => D(c, t) < SmallApart)) continue;
                // The floor under the platform (faces near the middle's height: hidden in the platform) and anything in its way
                // (a wall or a rock standing up through it or a roof over it, a liquid under it).
                float lo = float.MaxValue, hi = float.MinValue; bool blocked = false;
                List<(float Z0, float Z1)> near = [];
                foreach (var s in surfaces)
                {
                    var v = s.Vertices;
                    if (v.Length < 3 || v.Max(p => p.X) < c.X - PlatformHalf || v.Min(p => p.X) > c.X + PlatformHalf || v.Max(p => p.Y) < c.Y - PlatformHalf || v.Min(p => p.Y) > c.Y + PlatformHalf) continue;
                    float z0 = v.Min(p => p.Z), z1 = v.Max(p => p.Z);
                    if (z1 < c.Z - 120 || z0 > c.Z + PlatformSpan + PlatformRise + Spyro2Homeworlds.Headroom) continue;
                    if (s.Kind is { Type: 0 or 3 }) { blocked = true; break; }
                    near.Add((z0, z1));
                    if (z1 <= c.Z + PlatformSpan) { lo = MathF.Min(lo, z0); hi = MathF.Max(hi, z1); }
                }
                if (blocked || lo > hi) continue;
                float topZ = hi + PlatformRise;
                if (near.Any(n => n.Z1 > topZ + 4)) continue;
                var top = c with { Z = 2 * MathF.Round((hi + PlatformRise) / 2) };
                float score = MathF.Min(taken.Count == 0 ? 1400 : taken.Min(t => D(top, t)), 1400) - 0.01f * D(top, start);
                if (best is null || score > best.Value.Score) best = (top, score);
            }
            if (best is not { } b) break;
            taken.Add(b.Top);
            float x0 = b.Top.X - PlatformHalf, x1 = b.Top.X + PlatformHalf, y0 = b.Top.Y - PlatformHalf, y1 = b.Top.Y + PlatformHalf, z = b.Top.Z, foot = z - PlatformRise - 2 * PlatformSpan;
            var shade = new ColorRgba(128, 128, 128);
            string id = $"platform:{added.Count / 5}";
            added.Add(new AuthoredSurface(id + ":top", [new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z)], shade, material));
            Vector3f[][] sides = [[new(x0, y0, foot), new(x1, y0, foot), new(x1, y0, z), new(x0, y0, z)], [new(x1, y0, foot), new(x1, y1, foot), new(x1, y1, z), new(x1, y0, z)],
                [new(x1, y1, foot), new(x0, y1, foot), new(x0, y1, z), new(x1, y1, z)], [new(x0, y1, foot), new(x0, y0, foot), new(x0, y0, z), new(x0, y1, z)]];
            for (int k = 0; k < 4; k++) added.Add(new AuthoredSurface($"{id}:side{k}", sides[k], new ColorRgba(104, 104, 104), material));
        }
        if (added.Count == 0) return null;
        var raised = scene with { Surfaces = [.. surfaces, .. added] };
        var again = Places(raised, doorways, made.Report, made.DoorwayMaterial, jumps: true, out var reach);
        if (again.Doorways.Count < doorways)
            again = again with { Doorways = Spyro2Homeworlds.PlacesFor(again with { Doorways = [] }, doorways, PlatformHalf - 20, SmallApart, reach, Front) };
        return again;
    }

    /// <summary>The scene's ground as triangles for <see cref="Spyro2ScatterFloor"/>: water, lava and ooze hazards, swimming
    /// water water, a doorway's entry a doorway, the rest plain; faces drawn only (no collision) left out.</summary>
    internal static IEnumerable<(Vector3f A, Vector3f B, Vector3f C, Spyro2ScatterFloor.Ground Ground)> SurveyTriangles(SceneDocument scene)
    {
        static Spyro2ScatterFloor.Ground G(AuthoredSurfaceKind? k) => k switch
        {
            { Type: 0 } => Spyro2ScatterFloor.Ground.Hazard, { Type: 3 } => Spyro2ScatterFloor.Ground.Water, { Type: 6 } => Spyro2ScatterFloor.Ground.Doorway, _ => Spyro2ScatterFloor.Ground.Plain,
        };
        foreach (var s in scene.Surfaces)
            if (!s.NoCollision && s.Vertices.Length >= 3)
                for (int k = 1; k + 1 < s.Vertices.Length; k++) yield return (s.Vertices[0], s.Vertices[k], s.Vertices[k + 1], G(s.Kind));
        foreach (var c in scene.CollisionFaces ?? [])
            if (c.Vertices.Length >= 3)
                for (int k = 1; k + 1 < c.Vertices.Length; k++) yield return (c.Vertices[0], c.Vertices[k], c.Vertices[k + 1], G(c.Kind));
    }
}
