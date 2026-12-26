using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

/// <summary>Where Spyro can fall beside a place and not come back (<see cref="PlaceTraps"/>), and a place's edge raised to its floor
/// (<see cref="PlaceRaise"/>).</summary>
static class PlaceTrapCases
{
    public static void Run(Action<bool, string> check)
    {
        static CutFace Face(params Vector3f[] c) => new(c, 0, [], false, SceneryCutter.Up(c, false) < 0, true);
        // A floor, and beside it a trench between its side wall and a hill: steep on both sides, so he slides to its bottom.
        CutFace floor = Face(new(0, 0, 500), new(400, 0, 500), new(400, 400, 500), new(0, 400, 500)), side = Face(new(400, 0, 500), new(430, 0, 100), new(430, 400, 100), new(400, 400, 500)),
            hill = Face(new(430, 0, 100), new(560, 0, 700), new(560, 400, 700), new(430, 400, 100)), ends = Face(new(400, 0, 500), new(560, 0, 700), new(430, 0, 100)), end = Face(new(400, 400, 500), new(430, 400, 100), new(560, 400, 700));
        Vector3f start = new(200, 200, 500); CutFace[] trench = [floor, side, hill, ends, end];
        var open = PlaceTraps.Find(trench, start);
        // With a ledge over it, or a way up out of it, it is none.
        var shut = PlaceTraps.Find([.. trench, Face(new(396, 0, 498), new(520, 0, 498), new(520, 400, 498), new(396, 400, 498))], start);
        CutFace low = Face(new(400, 0, 300), new(1400, 0, 300), new(1400, 400, 300), new(400, 400, 300)), wall = Face(new(400, 0, 500), new(400, 0, 300), new(400, 400, 300), new(400, 400, 500));
        CutFace back = Face(new(0, 400, 500), new(0, 600, 500), new(1400, 600, 300), new(1400, 400, 300)), on = Face(new(0, 400, 500), new(400, 400, 500), new(400, 600, 500), new(0, 600, 500));
        var way = PlaceTraps.Find([floor, low, wall, back, on], start);
        check(open.Count > 0 && open.All(t => t.Bed.Z < 200) && shut.Count == 0 && way.Count == 0,
            $"places: a trench Spyro falls into and never leaves is found ({open.Count} ways in; {shut.Count} with a ledge over it, {way.Count} where a slope leads back)");

        // A corner left open between three lands, a steep face under it: ground is laid over it, from corner to corner. A wide one is left.
        static TerrainPiece Made(params Vector3f[] c) => new(c, SurfaceRole.Ground, [.. c.Select(_ => 1.0)], null, 3, false);
        List<TerrainPiece> Hole(float s)
        {
            Vector3f a = new(400, 100, 500), b = new(400 + 80 * s, 200, 500), c = new(400, 100 + 170 * s, 500), deep = new(400, 100 + 170 * s, 210);
            return [Made(new(0, 0, 500), new(400, 0, 500), new(400, 900, 500), new(0, 900, 500)), Made(new(400, 0, 500), new(900, 0, 500), b, a), Made(b, new(900, 0, 500), new(900, 900, 500), c), Made(c, new(900, 900, 500), new(400, 900, 500)),
                Made(a, b, deep), Made(a, deep, c), Made(b, c, deep)];
        }
        List<CutFace> Solid(List<TerrainPiece> of) => [.. of.Select(q => Face(q.Corners))];
        var small = Hole(1); int fallen = PlaceTraps.Find(Solid(small), start).Count, lids = PlaceTraps.Lid(small, start, (_, _, _) => 1, (_, _) => true), still = PlaceTraps.Find(Solid(small), start).Count;
        var wide = Hole(4); int leaves = PlaceTraps.Lid(wide, start, (_, _, _) => 1, (_, _) => true);
        check(fallen > 0 && lids == 1 && still == 0 && leaves == 0 && small[^1].Corners.ToHashSet().SetEquals([new(400, 100, 500), new(480, 200, 500), new(400, 270, 500)]),
            $"places: a small pit Spyro would never leave is shut from corner to corner ({fallen} ways in before, {still} now, {lids} piece), a wide one left ({leaves})");

        // A raised yard on open ground, with a way up on one side: he lands at the foot of its wall and walks round. (The points he walks on
        // are 32 apart and keep clear of a wall: how far the next one is depends on where the wall stands between them.)
        CutFace[] Block(float o)
        {
            float a = o, z = 400 + o; CutFace Low(float x0, float y0, float x1, float y1) => Face(new(x0, y0, 300), new(x1, y0, 300), new(x1, y1, 300), new(x0, y1, 300));
            CutFace Side(float x0, float y0, float x1, float y1) => Face(new(x0, y0, 500), new(x0, y0, 300), new(x1, y1, 300), new(x1, y1, 500));
            return [Face(new(a, a, 500), new(z, a, 500), new(z, z, 500), new(a, z, 500)), Low(-1024, -1024, 1408, a), Low(-1024, z, 1408, 1408), Low(-1024, a, a, z), Low(z, a, 1408, z),
                Side(a, a, z, a), Side(z, a, z, z), Side(z, z, a, z), Side(a, z, a, a), Face(new(a + 100, z, 500), new(a + 300, z, 500), new(a + 300, z + 700, 300), new(a + 100, z + 700, 300))];
        }
        int foot = 0, none = 0;
        for (int o = 0; o < 32; o += 5)
        {
            PlaceTraps.RuleOff = true; foot += PlaceTraps.Find(Block(o), start).Count; PlaceTraps.RuleOff = false; none += PlaceTraps.Find(Block(o), start).Count;
        }
        check(foot > 0 && none == 0, $"places: open ground at the foot of a wall is no trap ({foot} before, {none} now)");

        // A place whose side wall leans out and runs down below its floor: its edge comes up to the floor, with a ledge in to the wall.
        SceneryFace Of(Vector3f[] c, int picture) => new(c, picture, [.. c.Select(_ => new ColorRgba(128, 128, 128))], false, SceneryCutter.Up(c, false) < 0, true);
        PlaceRim At(float x, float y, float z) => new(new(x, y, z), false, 500, z);
        var stairs = new RealPlace
        {
            Id = "test:ramp", Name = "ramp", Game = SceneryGame.SpyroTheDragon, Level = "", LevelName = "", Kind = PlaceKind.Court, Openings = [new(4, 5, new(0, 200, 500), 400, -1, 0, 0)], Through = [[true]], Radius = 400,
            Roles = new Dictionary<int, TextureRole> { [0] = TextureRole.Ground, [1] = TextureRole.Trim }, Thumbs = new Dictionary<int, byte[]>(), Averages = new Dictionary<int, ColorRgba> { [0] = new(128, 128, 128), [1] = new(200, 200, 200) }, Floor = [(start, 200)],
            // (Its floor grass, with a kerb of stone along the drop.)
            Faces = [Of([new(0, 0, 500), new(370, 0, 500), new(370, 400, 500), new(0, 400, 500)], 0), Of([new(370, 0, 500), new(400, 0, 500), new(400, 400, 500), new(370, 400, 500)], 1), Of(side.Corners, 1)],
            Rim = [At(0, 0, 500), At(400, 0, 500), At(430, 0, 100), At(430, 400, 100), At(400, 400, 500), At(0, 400, 500)],
        };
        CutFace[] Land(RealPlace p) { var r = p.Rim; return [.. p.Faces.Select(f => new CutFace(f.Corners, 0, [], f.TwoSided, f.FrontReversed, f.Solid)), Face(r[2].At, new(560, 0, 700), new(560, 400, 700), r[3].At), Face(new(400, 0, 500), new(560, 0, 700), r[2].At), Face(new(400, 400, 500), r[3].At, new(560, 400, 700))]; }
        PlaceRaise.RuleOff = true; var before = PlaceRaise.Of(stairs); PlaceRaise.RuleOff = false; var after = PlaceRaise.Of(stairs);
        int fell = PlaceTraps.Find(Land(before), start).Count, falls = PlaceTraps.Find(Land(after), start).Count;
        check(fell > 0 && falls == 0 && after.Rim[2].At.Z == 498 && after.Rim[3].At.Z == 498 && after.Rim[0].At.Z == 500 && after.Faces.Count > 2,
            $"places: land comes to a place at its floor, not at the foot of a wall that runs on down ({fell} ways into a trench before, {falls} now)");
        check(after.Faces[1].Picture == 0 && after.Faces[2].Picture == 1 && after.Faces.Skip(3).All(f => f.Picture == 0) && before.Faces[1].Picture == 1,
            "places: no strip of kerb left lying where ground goes on past a raised edge; the wall under it keeps its stone");

        // A court with a wall, and made slopes behind it: one nobody can see (the game would draw it through the wall) goes, one that
        // stands over the wall stays.
        SceneryFace[] court = [Of([new(-1200, 0, 500), new(400, 0, 500), new(400, 400, 500), new(-1200, 400, 500)], 0), new([new(400, 0, 500), new(400, 400, 500), new(400, 400, 900), new(400, 0, 900)], 1, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], true, false, true)];
        var yard = new PlacedPlace { Place = stairs.With([.. court], [At(-1200, 0, 500), At(400, 0, 500), At(400, 400, 500), At(-1200, 400, 500)]) };
        TerrainPiece Slope(float far, float top) => new([new(405, 0, 500), new(405, 400, 500), new(405 + far, 400, top), new(405 + far, 0, top)], SurfaceRole.Cliff, [1, 1, 1, 1], null, 0, false) { TwoSided = true };
        List<TerrainPiece> Yard() => [.. court.Select(f => new TerrainPiece(f.Corners, SurfaceRole.Ground, [1, 1, 1, 1], null, 7, false) { Scenery = f.Picture, TwoSided = f.TwoSided, FrontReversed = f.FrontReversed }), Slope(90, 700), Slope(190, 1700)];
        PlaceHug.RuleOff = true; var splinters = Yard(); PlaceHug.Drop(splinters, [(7, yard)], start); PlaceHug.RuleOff = false;
        var plain = Yard(); PlaceHug.Drop(plain, [(7, yard)], start);
        bool Has(List<TerrainPiece> of, float top) => of.Any(q => q.Scenery == null && q.Corners.Max(c => c.Z) == top);
        check(Has(splinters, 700) && !Has(plain, 700) && Has(plain, 1700) && plain.Count == 3, $"places: a slope hidden behind a court's wall is left out, one seen over the wall stays ({splinters.Count} faces before, {plain.Count} now)");
    }
}
