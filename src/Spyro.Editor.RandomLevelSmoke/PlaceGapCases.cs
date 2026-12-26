using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

/// <summary>Ground mended where the sky showed through (no disc): no square of it climbs on a wall or on another.</summary>
internal static class PlaceGapCases
{
    public static void Run(Action<bool, string> check)
    {
        // Ground with a bare strip along a low wall: the ground is closed at its own height, never on top of the wall.
        List<TerrainPiece> Ground()
        {
            var pieces = new List<TerrainPiece>();
            void Quad(Vector3f a, Vector3f b, Vector3f c, Vector3f d, SurfaceRole role, bool wall) => pieces.Add(new([a, b, c, d], role, [1, 1, 1, 1], null, 0, wall));
            for (int x = 0; x < 1200; x += 60) for (int y = 0; y < 1200; y += 60)
                if (x is not (>= 540 and < 720) || y is < 300 or >= 900) Quad(new(x, y, 500), new(x + 60, y, 500), new(x + 60, y + 60, 500), new(x, y + 60, 500), SurfaceRole.Ground, false);
            for (int y = 300; y < 900; y += 60)
            {
                Quad(new(600, y, 560), new(720, y, 560), new(720, y + 60, 560), new(600, y + 60, 560), SurfaceRole.Brick, true);
                Quad(new(600, y + 60, 480), new(600, y, 480), new(600, y, 560), new(600, y + 60, 560), SurfaceRole.Brick, true);
                Quad(new(720, y, 480), new(720, y + 60, 480), new(720, y + 60, 560), new(720, y, 560), SurfaceRole.Brick, true);
            }
            return pieces;
        }
        (int Laid, int Climbing, float Highest) Mended(bool before)
        {
            var pieces = Ground(); int had = pieces.Count; PlaceGaps.RuleOff = before;
            try { PlaceGaps.Mend(pieces, new(200, 600, 530), (_, _, _) => 1, (_, _) => true); } finally { PlaceGaps.RuleOff = false; }
            return (PlaceGaps.Last.Laid, PlaceGaps.Last.Climbing, pieces.Skip(had).Select(p => p.Corners[0].Z).DefaultIfEmpty().Max());
        }
        var (was, now) = (Mended(true), Mended(false));
        check(was.Climbing > 0 && was.Highest > 540, $"places: by the rule before, mended ground climbs on the wall ({was.Climbing} of {was.Laid} squares, up to {was.Highest:0} over ground at 500)");
        // A square with a wall slanting through it ends at the wall, on the side that is open.
        Vector3f[] over = [new(0, 0, 498), new(100, 0, 498), new(100, 100, 498), new(0, 100, 498)];
        var slant = new List<TerrainPiece> { new([new(-50, 20, 400), new(150, 80, 400), new(150, 80, 600), new(-50, 20, 600)], SurfaceRole.Brick, [1, 1, 1, 1], null, 0, true) };
        var lines = PlaceGaps.Crossing(slant, over); var kept = PlaceGaps.Within(over, [(50, 90)], lines); var two = PlaceGaps.Within(over, [(50, 90), (50, 10)], lines);
        double Below(Vector3f v) => (v.Y - 20) - (v.X + 50) * 60 / 200.0;
        check(lines.Count == 1 && kept.Count > 0 && kept.All(f => f.All(v => Below(v) > -1)) && Math.Abs(two.Sum(f => (double)SceneryCutter.Area(f)) - 10000) < 60,
            $"places: mended ground stops at a wall that crosses it ({kept.Count} faces on the open side, {two.Sum(f => SceneryCutter.Area(f)):0} of 10,000 square units when both are open)");
        // What Spyro sees first: a place's wall across the view counts, made land before it hides it, and one behind him does not count.
        (Vector3f[], bool, bool, bool) Wall(float x, bool place) => ([new(x, -4000, -10), new(x, 4000, -10), new(x, 4000, 4000), new(x, -4000, 4000)], true, false, place);
        (Vector3f[], bool, bool, bool) ground = ([new(-4000, -4000, 0), new(4000, -4000, 0), new(4000, 4000, 0), new(-4000, 4000, 0)], true, false, false);
        double before = PlaceFirst.Seen([ground, Wall(900, true)], new(0, 0, 0), 1, 0), hidden = PlaceFirst.Seen([ground, Wall(900, true), Wall(500, false)], new(0, 0, 0), 1, 0), behind = PlaceFirst.Seen([ground, Wall(900, true)], new(0, 0, 0), -1, 0);
        check(before is > 0.45 and < 0.65 && hidden == 0 && behind == 0, $"places: how much of the first view is a real place ({before:P0} with its wall ahead, {hidden:P0} with land before it, {behind:P0} with it behind him)");
        // A place's edge that rises from the land's height: a wall stands only where the land is higher than the floor.
        List<SceneryFace> Rim(bool before)
        {
            SceneryFace Stone(float x) => new([new(x, 400, 0), new(x + 120, 400, 0), new(x + 120, 400, 120), new(x, 400, 120)], 1, [new(128, 128, 128), new(128, 128, 128), new(128, 128, 128), new(128, 128, 128)], true, false, true);
            PlaceRim[] rim = [new(new(0, 0, 0), false, 0, 0), new(new(40, 0, 150), false, 0, 150), new(new(200, 0, 150), true, 0, 150), new(new(200, 400, 0), true, 0, 0), new(new(0, 400, 0), true, 0, 0)];
            PlaceClose.LowWalls = before;
            try { return PlaceClose.Walls([Stone(0), Stone(120)], rim, _ => TextureRole.Wall); } finally { PlaceClose.LowWalls = false; }
        }
        static int Strips(List<SceneryFace> of) => of.Count(f => f.Corners.Max(c => c.Z) < 14);
        var (rimWas, rimNow) = (Rim(true), Rim(false));
        check(Strips(rimWas) > 0 && Strips(rimNow) == 0 && rimNow.Count > 0, $"places: no low strip of stone along an edge the land is level with ({Strips(rimWas)} by the rule before, {Strips(rimNow)} now, {rimNow.Count} walls stay)");
        check(now.Laid > 0 && now.Climbing == 0 && now.Highest <= 500, $"places: mended ground never climbs on a wall or on another square ({now.Laid} squares, none over {now.Highest:0})");
    }
}
