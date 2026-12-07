using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The games' own bridges in random levels (2026-11-30, <see cref="LevelFeel"/>): where the plan lays a bridge
/// (between islands, over a river, a boardwalk over a marsh), the stretch of it over the drop or the water is one of the
/// three games' bridges looked at one by one (<see cref="SceneryCutter.Bridges"/>, <see cref="SceneryReview"/>), turned
/// along the way across, made as big as the gap needs (within <see cref="MinScale"/> to <see cref="MaxScale"/>), its deck
/// on the made bridge's height at both ends (tilted as the way climbs); the made bridge's faces over the gap are taken
/// out, those lying on the rooms' floors at its ends kept. Where none fits a bridge stays made (counted).</summary>
internal static class RealBridges
{
    /// <summary>How much a bridge may be made shorter or longer to fit its gap (along its way across).</summary>
    public const double MinScale = 0.4, MaxScale = 1.7;
    /// <summary>The deck reaches this far onto the floor at each end of the gap.</summary>
    public const double Overlap = 24;
    /// <summary>Spyro needs a deck at least this wide to cross it (the made bridges are 170 to 236 wide).</summary>
    public const double MinDeck = 110;
    /// <summary>The most a deck may climb along its length (one in five), tilted to the way.</summary>
    public const double MostSlope = 0.2;
    /// <summary>The steepest a deck's own hump or sag may come out, end to top over half its length (18 degrees: Spyro
    /// walks up to 20).</summary>
    public const double MostHump = 0.33;

    /// <summary>Whether a library piece is a bridge the generator can stand: looked at, with its way across and deck
    /// measured (<see cref="SceneryCutter.Bridges"/>).</summary>
    public static bool Usable(SceneryPiece p) => p.Kind == SceneryKind.Bridge && p.Reviewed && p.Front != null && p.HalfDepth > 0 && p.HalfWidth > 0;

    /// <summary>The gap a made bridge crosses: its faces that lie over no room's floor at their own height, and the way
    /// across from the first to the last of them (null: none; the whole bridge lies on floor).</summary>
    public static (List<int> Faces, (double X, double Y) From, (double X, double Y) To)? Gap(TerrainPlan plan, TerrainZone bridge, IReadOnlyList<TerrainPiece> pieces)
    {
        if (bridge.Spine.Count < 2) return null;
        var (sx, sy) = bridge.Spine[0];
        var (ex, ey) = bridge.Spine[^1];
        double len = Math.Sqrt((ex - sx) * (ex - sx) + (ey - sy) * (ey - sy));
        if (len < 1) return null;
        double ux = (ex - sx) / len, uy = (ey - sy) / len;
        var faces = new List<int>();
        double t0 = double.MaxValue, t1 = double.MinValue;
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (p.Layer != bridge.Id || p.Group != null || p.Scenery != null) continue;
            double cx = p.Corners.Average(v => v.X), cy = p.Corners.Average(v => v.Y), top = p.Corners.Max(v => v.Z);
            // (On a room's floor at its height: the bridge's landing, kept.)
            if (plan.Zones.Any(z => z != bridge && z.Liquid == null && !z.IsLiquid && z.Kind is not ("bridge" or "stone" or "pond") && z.Sdf(cx, cy, plan.Noise) < -4
                && Math.Abs(z.FloorAt(cx, cy) - top) <= 40)) continue;
            faces.Add(i);
            double t = (cx - sx) * ux + (cy - sy) * uy;
            t0 = Math.Min(t0, t); t1 = Math.Max(t1, t);
        }
        if (faces.Count == 0) return null;
        // (The faces' middles lie half a cell in from the gap's edges.)
        t0 = Math.Max(0, t0 - 64); t1 = Math.Min(len, t1 + 64);
        return (faces, (sx + ux * t0, sy + uy * t0), (sx + ux * t1, sy + uy * t1));
    }

    /// <summary>How a bridge is stretched to a gap of <paramref name="span"/>: along its way across as far as the gap needs
    /// (<see cref="MinScale"/> to <see cref="MaxScale"/>), across and up a little with it (so its deck stays wide enough to
    /// cross and its rails stand as high); null where it cannot be made to fit, or its deck's hump or sag would then be
    /// steeper than Spyro walks (<see cref="MostHump"/>).</summary>
    public static (double Along, double Across, double Up)? Scale(SceneryPiece bridge, double span)
    {
        if (!Usable(bridge)) return null;
        double along = (span + 2 * Overlap) / (2 * bridge.HalfDepth);
        if (along < MinScale || along > MaxScale) return null;
        double across = Math.Clamp(along, 0.85, 1.25), up = Math.Clamp(along, 0.8, 1.2);
        if (2 * bridge.HalfWidth * across < MinDeck) across = MinDeck / (2 * bridge.HalfWidth);
        if (across > 1.6) return null;
        // (The deck's own shape between its ends, against a straight line from end to end.)
        var (a0, a1, lo, hi) = Ends(bridge);
        double ca = Math.Cos(bridge.Front!.Value), sa = Math.Sin(bridge.Front.Value), most = 0;
        foreach (var f in bridge.Faces.Where(f => f.Solid && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) >= 0.72))
            foreach (var v in f.Corners)
            {
                double a = v.X * ca + v.Y * sa, t = Math.Clamp((a - a0) / Math.Max(1, a1 - a0), 0, 1);
                most = Math.Max(most, Math.Abs(v.Z - (lo + (hi - lo) * t)));
            }
        if (most * up > MostHump * 0.5 * (a1 - a0) * along) return null;
        return (along, across, up);
    }

    /// <summary>A bridge's deck along its way across: where it starts and ends (along <see cref="SceneryPiece.Front"/>) and
    /// its height at each end (the highest deck corner within 30 of the end).</summary>
    public static (double From, double To, double FromZ, double ToZ) Ends(SceneryPiece bridge)
    {
        double ca = Math.Cos(bridge.Front!.Value), sa = Math.Sin(bridge.Front.Value);
        var deck = bridge.Faces.Where(f => f.Solid && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) >= 0.72).SelectMany(f => f.Corners).ToList();
        if (deck.Count == 0) return (-bridge.HalfDepth, bridge.HalfDepth, bridge.Trunk, bridge.Trunk);
        double A(Vector3f v) => v.X * ca + v.Y * sa;
        double a0 = deck.Min(A), a1 = deck.Max(A);
        return (a0, a1, deck.Where(v => A(v) <= a0 + 30).Max(v => v.Z), deck.Where(v => A(v) >= a1 - 30).Max(v => v.Z));
    }

    /// <summary>A board standing up across a deck's end (where its own level's floor met it a step higher): in a random
    /// level the floor at the deck's end is the deck's own height, so the board would be a step Spyro cannot walk over.
    /// Upright faces lying wholly within <see cref="EndBand"/> of an end and rising over that end's deck are left out
    /// (seen in the emulator 2026-11-30: Misty Bog's boardwalk ends in one).</summary>
    public const double EndBand = 16;

    public static bool EndRiser(SceneryPiece bridge, SceneryFace f, double a0, double a1, double lo, double hi)
    {
        if (Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) >= 0.5) return false;
        double ca = Math.Cos(bridge.Front!.Value), sa = Math.Sin(bridge.Front.Value);
        var along = f.Corners.Select(v => v.X * ca + v.Y * sa).ToList();
        double top = f.Corners.Max(v => v.Z);
        return along.All(a => a <= a0 + EndBand) && top > lo + 8 || along.All(a => a >= a1 - EndBand) && top > hi + 8;
    }

    /// <summary>The bridge's faces across from <paramref name="from"/> to <paramref name="to"/> (each at its deck's height
    /// there), at <paramref name="scale"/>: its way across along the gap, its deck's middle on the gap's middle, tilted so
    /// its deck meets both heights.</summary>
    public static IEnumerable<TerrainPiece> Stand(SceneryPiece bridge, (double Along, double Across, double Up) scale, (double X, double Y, double Z) from, (double X, double Y, double Z) to, string group)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, len = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        double angle = Math.Atan2(dy, dx) - bridge.Front!.Value;
        double c = Math.Cos(angle), s = Math.Sin(angle);
        double ux = dx / len, uy = dy / len, mx = (from.X + to.X) / 2, my = (from.Y + to.Y) / 2;
        // Its deck's own heights at its two ends: each end goes exactly on the floor's height there (Spyro walks on and off
        // without a step); between them the deck keeps its own shape (a hump, a sag), tilted as the way climbs.
        var (a0, a1, lo, hi) = Ends(bridge);
        foreach (var f in bridge.Faces)
        {
            if (EndRiser(bridge, f, a0, a1, lo, hi)) continue;
            var corners = f.Corners.Select(v =>
            {
                // (Along and across its own way, stretched each its own, then turned onto the gap's.)
                double ca = Math.Cos(bridge.Front.Value), sa = Math.Sin(bridge.Front.Value);
                double a = v.X * ca + v.Y * sa, b = -v.X * sa + v.Y * ca, t = (a - a0) / Math.Max(1, a1 - a0);
                double px = a * scale.Along * ca - b * scale.Across * sa, py = a * scale.Along * sa + b * scale.Across * ca;
                double x = mx + px * c - py * s, y = my + px * s + py * c;
                double deck = lo + (hi - lo) * t, floor = from.Z + (to.Z - from.Z) * t;
                return new Vector3f((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(floor + scale.Up * (v.Z - deck)));
            }).ToArray();
            if (corners.Distinct().Count() != corners.Length) continue;
            if (f.Picture < 0)
                yield return new TerrainPiece(corners, (SurfaceRole)(-1 - f.Picture), [.. f.Paint.Select(p => p.R / 255.0)], null, TerrainPlan.None, true)
                { TwoSided = f.TwoSided, FrontReversed = f.FrontReversed, Collides = f.Solid, Group = group };
            else
                yield return new TerrainPiece(corners, SurfaceRole.Brick, [.. corners.Select(_ => 0.5)], null, TerrainPlan.None, true)
                { Scenery = f.Picture, Paint = f.Paint, TwoSided = f.TwoSided, FrontReversed = f.FrontReversed, Collides = f.Solid, Group = group };
        }
    }
}
