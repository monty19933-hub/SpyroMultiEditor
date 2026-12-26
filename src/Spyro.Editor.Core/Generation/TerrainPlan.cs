using Spyro.Editor.Core.Editing;

namespace Spyro.Editor.Core.Generation;

/// <summary>Smooth gradient noise from the generator's own random numbers (no library functions whose last digits differ
/// between machines), about -1..1.</summary>
internal sealed class TerrainNoise
{
    private readonly byte[] _perm = new byte[512];
    private readonly double[] _gx = new double[256], _gy = new double[256];

    public TerrainNoise(LevelRandom rnd)
    {
        var p = new byte[256];
        for (int i = 0; i < 256; i++) p[i] = (byte)i;
        rnd.Shuffle(p);
        for (int i = 0; i < 512; i++) _perm[i] = p[i & 255];
        for (int i = 0; i < 256; i++)
        {
            double x, y, l;
            do { x = rnd.NextDouble() * 2 - 1; y = rnd.NextDouble() * 2 - 1; l = x * x + y * y; } while (l > 1 || l < 0.01);
            l = Math.Sqrt(l);
            _gx[i] = x / l; _gy[i] = y / l;
        }
    }

    public double At(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y);
        int ix = (int)fx & 255, iy = (int)fy & 255;
        double u = x - fx, v = y - fy;
        double Dot(int cx, int cy, double dx, double dy)
        {
            int g = _perm[_perm[(ix + cx) & 255] + ((iy + cy) & 255)];
            return _gx[g] * dx + _gy[g] * dy;
        }
        double su = u * u * u * (u * (u * 6 - 15) + 10), sv = v * v * v * (v * (v * 6 - 15) + 10);
        double a = Dot(0, 0, u, v), b = Dot(1, 0, u - 1, v), c = Dot(0, 1, u, v - 1), d = Dot(1, 1, u - 1, v - 1);
        double top = a + (b - a) * su, bottom = c + (d - c) * su;
        return Math.Clamp((top + (bottom - top) * sv) * 1.6, -1, 1);
    }

    /// <summary>Three octaves, about -1..1.</summary>
    public double Fbm(double x, double y)
    {
        return (At(x, y) + 0.5 * At(x * 2 + 17.3, y * 2 + 9.1) + 0.25 * At(x * 4 + 3.7, y * 4 + 41.9)) / 1.75;
    }
}

/// <summary>How the land outside the floors Spyro walks on is made: the look of a level's edge.</summary>
internal enum EnclosureKind
{
    /// <summary>Steep grassy banks rounding over into hilltops (Artisans, Stone Hill, Dark Hollow).</summary>
    Bank,
    /// <summary>Upright rock walls with a rim (Dry Canyon, Peace Keepers, Ice Cavern).</summary>
    Cliff,
    /// <summary>Banks running up into jagged peaks (Magic Crafters, Alpine Ridge, Dark Passage).</summary>
    Peaks,
    /// <summary>Open water round the land (Twilight Harbor, Gnorc Cove).</summary>
    Sea,
    /// <summary>Nothing: the land floats (Lofty Castle, Dream Weavers, Tree Tops).</summary>
    Sky,
}

/// <summary>A flat-sided outline (a rock shelf, a plateau, a terrace, a yard): a polygon round a middle that moves with
/// the level, its points relative to that middle.</summary>
internal sealed class TerrainHull
{
    public double X, Y;
    public readonly (double X, double Y)[] Points;

    public TerrainHull(double x, double y, (double X, double Y)[] points) { X = x; Y = y; Points = points; }

    /// <summary>Signed distance to the outline (negative inside).</summary>
    public double Sdf(double x, double y) => Distance(Points, x - X, y - Y);

    public double Radius => Points.Max(p => Math.Sqrt(p.X * p.X + p.Y * p.Y));

    /// <summary>Signed distance from a point to a polygon (any simple polygon; negative inside).</summary>
    public static double Distance((double X, double Y)[] v, double px, double py)
    {
        double d = (px - v[0].X) * (px - v[0].X) + (py - v[0].Y) * (py - v[0].Y), s = 1;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            double ex = v[j].X - v[i].X, ey = v[j].Y - v[i].Y, wx = px - v[i].X, wy = py - v[i].Y;
            double ee = ex * ex + ey * ey, t = ee <= 0 ? 0 : Math.Clamp((wx * ex + wy * ey) / ee, 0, 1);
            double bx = wx - ex * t, by = wy - ey * t;
            d = Math.Min(d, bx * bx + by * by);
            bool c1 = py >= v[i].Y, c2 = py < v[j].Y, c3 = ex * wy > ey * wx;
            if (c1 && c2 && c3 || !c1 && !c2 && !c3) s = -s;
        }
        return s * Math.Sqrt(d);
    }
}

/// <summary>A piece of floor: a room (a blob of overlapping discs), a path between rooms (a strip along a line), or a
/// part laid over them (a raised terrace, a pond). Where zones overlap the one with the higher priority is the floor;
/// floors of different heights meet in a wall.</summary>
internal sealed class TerrainZone
{
    public int Id;
    /// <summary>room, path, charge, bridge, stone, ledge, lookout, glide ledge, pond, islet (land in a pond), dell,
    /// terrace, rise (a ramp up onto a terrace), mound, mound top, summit.</summary>
    public string Kind = "room";
    public readonly List<(double X, double Y, double R)> Discs = [];
    /// <summary>Square-cornered parts (a castle's courtyards): middle, half sizes along and across the direction
    /// (<c>Cos</c>, <c>Sin</c>), and how round the corners are.</summary>
    public readonly List<(double X, double Y, double HalfX, double HalfY, double Cos, double Sin, double Round)> Boxes = [];
    /// <summary>Flat-sided parts: a room that is a rock shelf, a plateau, a long terrace or a yard.</summary>
    public readonly List<TerrainHull> Hulls = [];
    public readonly List<(double X, double Y)> Spine = [];
    public double HalfWidth;
    /// <summary>Floor height; a path runs from <see cref="Z"/> at its start to <see cref="Z1"/> at its end.</summary>
    public double Z, Z1;
    public int Priority = 1;
    /// <summary>How softly the discs run together.</summary>
    public double Blend = 140;
    /// <summary>How far the outline wanders (units), and the wander's wavelength.</summary>
    public double Wobble = 45, WobbleScale = 330;
    public double NoiseX, NoiseY;
    public SurfaceRole Floor = SurfaceRole.Ground;
    public AuthoredSurfaceKind? Liquid;
    /// <summary>A liquid's floor (water, lava, ooze: level, lit as liquid); not a supercharge track's, which is ground
    /// with a kind of its own and lies on the land like a path.</summary>
    public bool IsLiquid => Liquid != null && Liquid != AuthoredSurfaceKind.Supercharge;
    /// <summary>The outline is a line of the mesh (a wall foot, a shore, a path's edge).</summary>
    public bool Crisp;
    /// <summary>The area this zone belongs to (rooms count as areas; paths and parts belong to one).</summary>
    public int Area = -1;
    /// <summary>The floor's own ripple is switched off (liquids, bridges).</summary>
    public bool Flat;
    /// <summary>A natural landform: a hill of terraces and the ramp up it, a stepped mound, a hollow, an islet, a stepping
    /// stone. Its sides and slopes take the look's natural textures (rock, earth, grass) even in a castle, where built walls
    /// take its stonework (<see cref="TerrainPlan.NaturalWall"/>).</summary>
    public bool Natural;
    /// <summary>Under a rock roof this far above the floor (0: open sky).</summary>
    public double Roof;
    /// <summary>A part of one of the game's levels stands here (<see cref="LevelCuts"/>): the zone is its floor and the
    /// seam round it, out to <see cref="LevelCuts.Margin"/> past its floor's edge; its height is the edge's.</summary>
    public PlacedCut? Cut;
    /// <summary>A whole place of one of the games' levels stands here (<see cref="PlacedPlace"/>): the zone is it and the seam
    /// round it, out to <see cref="PlacedPlace.Margin"/> past its edge.</summary>
    public PlacedPlace? Place;
    /// <summary>A lake to swim in (<see cref="AuthoredSurfaceKind.SwimWater"/>): how deep its water is at most, over the
    /// ground of its bed (<see cref="TerrainPlan.BedAt"/>); 0: no bed (a pool, a marsh, a river or a moat).</summary>
    public double Depth;
    /// <summary>A lake: how far out round it the floor slopes down to its water. An islet in a lake: how far in from its
    /// edge its floor rises out of the water (0: the shores of a pool, 90 units, and an islet's upright edge).</summary>
    public double Beach;
    public bool IsLake => Depth > 0;
    /// <summary>A lake: how far in from its shore its middle lies (its bed's shelf and slope fit inside that).</summary>
    public double Inner;
    public bool IsPath => Spine.Count > 0;

    public (double X, double Y) Centre => Place != null ? (Place.X, Place.Y) : Cut != null ? (Cut.X, Cut.Y) : IsPath
        ? (Spine.Average(p => p.X), Spine.Average(p => p.Y))
        : Hulls.Count > 0 ? (Hulls[0].X, Hulls[0].Y) : Discs.Count > 0 ? (Discs[0].X, Discs[0].Y) : (Boxes[0].X, Boxes[0].Y);

    public double Sdf(double x, double y, TerrainNoise noise)
    {
        if (Place != null) return Place.Sdf(x, y) - PlacedPlace.Margin;
        if (Cut != null) return Cut.Sdf(x, y) - Cut.Margin;
        double d;
        if (IsPath)
        {
            d = SpineDistance(x, y, out double along);
            d -= StartHalfWidth > HalfWidth && TaperLength > 0 ? HalfWidthAt(along * Length) : HalfWidth;
            if (Swell > 0) d -= Swell * TerrainPlan.Smooth((along - RampFrom + 0.04) / 0.2) * TerrainPlan.Smooth((RampTo + 0.04 - along) / 0.2);
        }
        else
        {
            d = double.MaxValue;
            foreach (var hull in Hulls) d = TerrainPlan.SMin(d, hull.Sdf(x, y), Blend);
            foreach (var (cx, cy, r) in Discs)
            {
                double dx = x - cx, dy = y - cy;
                d = TerrainPlan.SMin(d, Math.Sqrt(dx * dx + dy * dy) - r, Blend);
            }
            foreach (var (cx, cy, hx, hy, c, s, round) in Boxes)
            {
                double dx = x - cx, dy = y - cy, u = Math.Abs(dx * c + dy * s) - (hx - round), v = Math.Abs(-dx * s + dy * c) - (hy - round);
                double outside = Math.Sqrt(Math.Max(u, 0) * Math.Max(u, 0) + Math.Max(v, 0) * Math.Max(v, 0));
                d = TerrainPlan.SMin(d, outside + Math.Min(Math.Max(u, v), 0) - round, Blend);
            }
        }
        if (Wobble > 0) d += Wobble * noise.At(x / WobbleScale + NoiseX, y / WobbleScale + NoiseY);
        return d;
    }

    /// <summary>A trodden path that carries on a wider way into a room: its half width where it starts (at the room's
    /// edge, as wide as the way coming in), narrowing to <see cref="HalfWidth"/> over <see cref="TaperLength"/> units, so
    /// the way does not end at the room's edge in a step of width. 0: as wide all along.</summary>
    public double StartHalfWidth, TaperLength;
    /// <summary>How much wider the strip is each side between its level ends: open ground beside a way between two of the games' own places.</summary>
    public double Swell;

    /// <summary>The half width <paramref name="run"/> units along the line.</summary>
    public double HalfWidthAt(double run) => StartHalfWidth <= HalfWidth || TaperLength <= 0 ? HalfWidth
        : HalfWidth + (StartHalfWidth - HalfWidth) * TerrainPlan.Smooth(1 - run / TaperLength);

    /// <summary>Distance to the path's line, and how far along it the nearest point is (0-1).</summary>
    public double SpineDistance(double x, double y, out double along)
    {
        double best = double.MaxValue, total = 0, at = 0, run = 0;
        for (int k = 0; k + 1 < Spine.Count; k++)
        {
            double ax = Spine[k].X, ay = Spine[k].Y, bx = Spine[k + 1].X, by = Spine[k + 1].Y;
            double sx = bx - ax, sy = by - ay, len2 = sx * sx + sy * sy, len = Math.Sqrt(len2);
            double t = len2 <= 0 ? 0 : Math.Clamp(((x - ax) * sx + (y - ay) * sy) / len2, 0, 1);
            double px = ax + sx * t - x, py = ay + sy * t - y, d = Math.Sqrt(px * px + py * py);
            if (d < best) { best = d; at = run + len * t; }
            run += len;
        }
        total = run;
        along = total <= 0 ? 0 : at / total;
        return best;
    }

    /// <summary>The radius of the biggest round or square part.</summary>
    public double Radius => Place != null ? Place.Place.Radius + PlacedPlace.Margin : Cut != null ? Cut.Cut.Radius + Cut.Margin : Math.Max(Math.Max(Discs.Count > 0 ? Discs.Max(d => d.R) : 0, Boxes.Count > 0 ? Boxes.Max(b => Math.Max(b.HalfX, b.HalfY)) : 0),
        Hulls.Count > 0 ? Hulls.Max(h => h.Radius) : 0);

    public double Length
    {
        get
        {
            double run = 0;
            for (int k = 0; k + 1 < Spine.Count; k++)
                run += Math.Sqrt((Spine[k + 1].X - Spine[k].X) * (Spine[k + 1].X - Spine[k].X) + (Spine[k + 1].Y - Spine[k].Y) * (Spine[k + 1].Y - Spine[k].Y));
            return run;
        }
    }

    /// <summary>The share of a path, at each end, that stays level before the ramp starts.</summary>
    public double RampFrom = 0.14, RampTo = 0.86;

    /// <summary>The floor's height before the level's ripple: a room is level, a path ramps between its ends.</summary>
    public double FloorAt(double x, double y)
    {
        if (Place != null) return Place.FloorAt(x, y);
        if (Cut != null) return Cut.RimHeight(x, y);
        if (!IsPath || Z == Z1) return Z;
        SpineDistance(x, y, out double t);
        return Z + (Z1 - Z) * Ramp((t - RampFrom) / (RampTo - RampFrom));
    }

    /// <summary>0-1 for 0-1, straight in the middle and eased over the first and last 15%: a ramp without a sharp edge
    /// whose steepest part is only 1.18 times its average.</summary>
    public static double Ramp(double e)
    {
        const double a = 0.15;
        e = Math.Clamp(e, 0, 1);
        double peak = 1 / (1 - a);
        if (e < a) return peak * e * e / (2 * a);
        if (e > 1 - a) { double r = 1 - e; return 1 - peak * r * r / (2 * a); }
        return peak * (e - a / 2);
    }
}

/// <summary>The level as a field: floors (<see cref="TerrainZone"/>), what encloses them, and the height, surface and light
/// of every point. <see cref="TerrainMesher"/> turns it into faces.</summary>
internal sealed class TerrainPlan
{
    /// <summary>Layers that are not zones: the enclosure outside the floors, open water, nothing, and floor that fills
    /// the rounded corners where zones meet.</summary>
    public const int Enclosure = -1, Sea = -2, None = -3, Fill = -4;
    /// <summary>Not a layer of the sheet: the faces of a lake's bed (<see cref="BedAt"/>), under its water.</summary>
    public const int Bed = -5;
    /// <summary>The submerged rock face along a sea's swimming limit.</summary>
    public const int SeaRim = -6;

    public readonly List<TerrainZone> Zones = [];
    /// <summary>Strips painted over the floors they cross (trodden paths): a surface, not a floor of their own.</summary>
    public readonly List<TerrainZone> Decals = [];
    /// <summary>Worn or overgrown patches of the look's second ground on the rooms' floors (<see cref="SpyroPlanner"/>, since
    /// 2026-12-21): a surface only, like <see cref="Decals"/>; trees and gems take no notice of them.</summary>
    public readonly List<TerrainZone> Patches = [];
    /// <summary>The surface the level's paths are laid in (the look's path as a rule; paving for paved roads): its lone
    /// scraps are mended into the ground round them (<see cref="TerrainMesher"/>).</summary>
    public SurfaceRole RouteFloor = SurfaceRole.Path;
    /// <summary>The trodden paths as earlier versions of the generator laid them (narrower, the whole way along their
    /// bends): the trees and rocks the generator stands keep clear of these, so a seed's scenery stands where it always
    /// did; any that the paths as now laid (<see cref="Decals"/>) would reach are then taken out.</summary>
    public readonly List<TerrainZone> KeepClear = [];
    public required TerrainNoise Noise;
    public EnclosureKind Kind = EnclosureKind.Bank;
    /// <summary>How high the enclosure stands over the floor, how far out it reaches that height (banks), how far the top
    /// runs on behind it, and how rough it is.</summary>
    public double Rise = 260, BankWidth = 270, CapWidth = 240, Rough = 26, Spikes;
    /// <summary>Water level and how far the water runs out from the land (<see cref="EnclosureKind.Sea"/>).</summary>
    public double SeaLevel, SeaWidth = 900;
    /// <summary>Land meets the water in a beach this wide (0: a quay wall).</summary>
    public double Beach = 170;
    /// <summary>The floors' ripple (units) and its wavelength.</summary>
    public double Ripple = 14, RippleScale = 640;
    /// <summary>How softly zones run together at the enclosure's foot.</summary>
    public double Fillet = 60;
    public SurfaceRole LiquidRole = SurfaceRole.Water;
    public AuthoredSurfaceKind LiquidKind = AuthoredSurfaceKind.Water;

    /// <summary>Whether the land between the level's parts is low enough to see over (<see cref="SeeOverAt"/>): the
    /// games' levels open on to their other parts (a low wall, a hedge, a bank a little over Spyro's head, with the next
    /// part of the level beyond it), where the generator's rooms stood in bowls of banks and cliffs as high as the
    /// level's edge (measured, 2026-11-28: from inside the games' levels Spyro sees 2,160 units on the middle, from
    /// inside ours 860). Off for caves (under rock) and floating or sea-girt land (nothing between).</summary>
    public bool Overlooks = true;
    /// <summary>How far over the higher of two parts' floors the land between them stands: over a held jump's reach
    /// (64 at a wall, 81 at the top of a jump) by a margin, under the camera's eye (about 150 over the floor).</summary>
    public const double SeeOver = 112;
    /// <summary>The level's own: <see cref="SeeOver"/> in Spyro the Dragon; higher for Spyro 2's and Year of the Dragon's
    /// new grounds, whose Spyro pulls himself up onto ledges.</summary>
    public double SeeOverHeight = SeeOver;
    /// <summary>Whether stretches of the level's edge are low too, to look out over (<see cref="SeeOverAt"/>): in Spyro
    /// the Dragon only (there no jump or glide from any floor carries Spyro over them; Spyro 2's and Year of the Dragon's
    /// Spyro climbs ledges, and beyond the edge there is nothing).</summary>
    public bool Vistas = true;
    /// <summary>Land between parts this far apart (or nearer) is low all the way; between parts farther apart it rises
    /// back to the enclosure's height (a hill's worth of land between them stands as it was).</summary>
    public const double OverlookGap = 900, OverlookGapMost = 1400;
    /// <summary>The same since 2026-11-30 (<see cref="LevelFeel"/>): measured, from inside the levels Spyro still saw 820
    /// units against the games' 2,160, so land between parts farther apart is low too.</summary>
    public const double OverlookGapFeel = 1250, OverlookGapMostFeel = 1850;
    /// <summary>Places the enclosure keeps its whole height round (doorways' backs).</summary>
    public readonly List<(double X, double Y, double R)> Walled = [];

    /// <summary>The enclosure's height at a point that lies between two of the level's parts (land each way, across a gap
    /// of up to <see cref="OverlookGapMost"/>): no more than <see cref="SeeOver"/> over the higher of their floors, its
    /// steep lower band kept (still too steep to climb, too high to jump on). <paramref name="full"/>: the height it
    /// would have. Not round a cave's or tunnel's roof, nor at a doorway's back.</summary>
    internal double SeeOverAt(double x, double y, double full)
    {
        // (Cliffs keep their walls: their tops cut down between parts left notches in them that looked wrong, tried
        // 2026-11-30, and the games' canyons are walled as ours are: Dry Canyon's sight 658, ours 625.)
        if (Kind is not (EnclosureKind.Bank or EnclosureKind.Peaks)) return full;
        bool feel = LevelFeel.On;
        double gapFrom = feel ? OverlookGapFeel : OverlookGap, gapTo = feel ? OverlookGapMostFeel : OverlookGapMost;
        double d = Land(x, y);
        if (d <= 0) return full;
        double share = 1;
        foreach (var w in Walled)
        {
            double r = Math.Sqrt((x - w.X) * (x - w.X) + (y - w.Y) * (y - w.Y));
            share = Math.Min(share, Smooth((r - w.R) / 220));
        }
        foreach (var z in Zones)
            if (z.Roof > 0) share = Math.Min(share, Smooth((z.Sdf(x, y, Noise) - 140) / 260));
        if (share <= 0) return full;
        // Which way the nearest land lies, and land the other way across the gap (traced out: each step no longer than
        // the way to the nearest land, so none is stepped over).
        const double e = 24;
        double gx = Land(x + e, y) - Land(x - e, y), gy = Land(x, y + e) - Land(x, y - e), gl = Math.Sqrt(gx * gx + gy * gy) / (2 * e);
        double gap;
        if (gl < 0.3) gap = 2 * d; // on the ridge between two lands
        else
        {
            gx /= gl * 2 * e; gy /= gl * 2 * e;
            gap = double.MaxValue;
            for (double t = 0; t < gapTo; )
            {
                double step = Land(x + gx * t, y + gy * t);
                if (step < 12) { gap = d + t; break; }
                t += Math.Max(step, 24);
            }
        }
        double between = 1 - Smooth((gap - gapFrom) / (gapTo - gapFrom));
        if (between < 1 && !Vistas) share *= between;
        else if (between < 1)
        {
            // The level's edge: in stretches (most of it), low enough to look out over to the sky and what lies far off
            // in it, as from the games' levels' edges; high where the noise raises hills. Never low enough for a jump
            // and glide from any floor near to carry Spyro over it.
            // (Since 2026-11-30 most of it: the games' levels look out over much of their edge.)
            double vista = Smooth((Noise.At(x / 1500 + 41, y / 1500 + 17) + (feel ? 0.42 : 0.15)) / 0.45);
            double floor = Base(x, y), glide = SeeOverHeight;
            foreach (var z in Zones)
            {
                if (z.Liquid != null || z.Kind is "stone" or "house" or "cut" or "bridge") continue;
                glide = Math.Max(glide, Math.Max(z.Z, z.Z1) - floor + 81 + 40 - Math.Max(0, z.Sdf(x, y, Noise) - 100) / 3.3);
            }
            double rim = floor + glide + RippleAt(x, y);
            double low = full - Math.Max(0, full - rim);
            double betweenCap = full;
            if (between > 0)
            {
                double hi = double.MinValue;
                foreach (var z in Zones)
                {
                    if (z.Kind is "pond" or "stone" or "bridge" or "house" or "rampart") continue;
                    if (z.Sdf(x, y, Noise) <= Math.Min(gap, gapTo) + 40) hi = Math.Max(hi, z.FloorAt(x, y));
                }
                if (hi != double.MinValue) betweenCap = full - Math.Max(0, full - (hi + SeeOverHeight + RippleAt(x, y)));
            }
            double mixed = between * betweenCap + (1 - between) * (full + vista * (low - full));
            return full + share * (mixed - full);
        }
        // The higher of the floors either side (of the parts within reach of the gap).
        double high = double.MinValue;
        foreach (var z in Zones)
        {
            if (z.Kind is "pond" or "stone" or "bridge" or "house" or "rampart") continue;
            if (z.Sdf(x, y, Noise) <= Math.Min(gap, gapTo) + 40) high = Math.Max(high, z.FloorAt(x, y));
        }
        if (high == double.MinValue) return full;
        double cap = high + SeeOverHeight + RippleAt(x, y);
        return full - share * Math.Max(0, full - cap);
    }

    public static double SMin(double a, double b, double k)
    {
        if (k <= 0) return Math.Min(a, b);
        double h = Math.Max(k - Math.Abs(a - b), 0) / k;
        return Math.Min(a, b) - h * h * k * 0.25;
    }
    public static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    public TerrainZone Add(TerrainZone z)
    {
        z.Id = Zones.Count;
        z.NoiseX = 13.7 * (z.Id + 1); z.NoiseY = 7.3 * (z.Id + 1);
        Zones.Add(z);
        return z;
    }

    /// <summary>Distance to the land Spyro walks on (negative inside): every solid zone, run together softly.</summary>
    public double Land(double x, double y) => Land(x, y, null);

    private double Land(double x, double y, HashSet<int>? without)
    {
        double d = double.MaxValue;
        foreach (var z in Zones)
        {
            if (z.Kind == "pond" || without != null && without.Contains(z.Id)) continue;
            d = SMin(d, z.Sdf(x, y, Noise), Fillet);
        }
        return d;
    }

    /// <summary>The zone whose floor a point is on (the highest priority, then the deepest inside), or -1.</summary>
    public int ZoneAt(double x, double y)
    {
        int best = -1; double bestD = 0; int bestP = int.MinValue;
        foreach (var z in Zones)
        {
            double d = z.Sdf(x, y, Noise);
            if (d >= 0) continue;
            if (z.Priority > bestP || z.Priority == bestP && d < bestD) { best = z.Id; bestD = d; bestP = z.Priority; }
        }
        return best;
    }

    public double TrimDistance => Kind switch
    {
        EnclosureKind.Bank or EnclosureKind.Peaks => BankWidth + CapWidth,
        EnclosureKind.Cliff => CapWidth,
        EnclosureKind.Sea => SeaWidth,
        _ => 0,
    };

    /// <summary>What a point is: a zone's floor, fill, the enclosure, water or nothing.</summary>
    public int Classify(double x, double y)
    {
        int zone = ZoneAt(x, y);
        if (zone >= 0) return zone;
        double d = Land(x, y);
        if (d <= 0) return Fill;
        return Kind switch
        {
            EnclosureKind.Sky => None,
            EnclosureKind.Sea => d < SeaWidth ? Sea : None,
            // A coast: the sea on its sea side, banks behind.
            _ when Coast && Seaward(x, y) > 0 => d < SeaWidth ? Sea : None,
            _ => d < TrimDistance ? Enclosure : None,
        };
    }

    /// <summary>A coast (a bank- or cliff-enclosed level with the sea along one side, <see cref="LevelStyle.Coast"/>): the
    /// sea's side (unit) and the line beyond which it lies.</summary>
    public bool Coast;
    public double CoastX, CoastY, CoastOffset;
    /// <summary>How far a point lies on the sea's side of a coast's line (negative: inland).</summary>
    public double Seaward(double x, double y) => x * CoastX + y * CoastY - CoastOffset + 240 * Noise.At(x / 1100 + 71, y / 1100 + 29);

    /// <summary>The floor height all round a point: the zones' floors weighted by nearness (a zone's own floor inside it).</summary>
    public double Base(double x, double y)
    {
        double sum = 0, weights = 0;
        foreach (var z in Zones)
        {
            // Water, stepping stones, bridges and what is built on the floor (houses, castle walls) lie on the land; they
            // do not shape it.
            if (z.Kind is "pond" or "stone" or "bridge" or "house" or "rampart") continue;
            double d = Math.Max(z.Sdf(x, y, Noise), 0) + 40;
            double w = 1 / (d * d * d * d);
            sum += w * z.FloorAt(x, y); weights += w;
        }
        return weights <= 0 ? 0 : sum / weights;
    }

    private double RippleAt(double x, double y) => Ripple * Noise.Fbm(x / RippleScale + 31, y / RippleScale + 77);

    /// <summary>How much higher than usual the enclosure stands at a point: where a high place stands near (a hilltop,
    /// a terrace, a room a storey up), high enough that a jump and glide from it does not carry Spyro over the top and
    /// out of the level. <paramref name="floor"/>: the floor height all round the point (<see cref="Base"/>).</summary>
    public double Lift(double x, double y, double floor)
    {
        double lift = 0;
        foreach (var z in Zones)
        {
            if (z.Liquid != null || z.IsPath || z.Kind is "stone" or "house" or "cut") continue;
            double high = z.Z - floor;
            if (high <= 60) continue;
            // A held jump's rise, a margin, less what a glide sinks on the way from the high place's edge.
            lift = Math.Max(lift, high + 81 + 40 - Math.Max(0, z.Sdf(x, y, Noise) - 100) / 3.3 - Rise);
        }
        return lift;
    }

    /// <summary>The enclosure's height over the floor <paramref name="d"/> units outside it.</summary>
    /// <param name="lift">Added to the enclosure's usual rise (<see cref="Lift"/>).</param>
    public double Profile(double d, double x, double y, double lift = 0)
    {
        if (d <= 0) return 0;
        double rough = Rough * Noise.Fbm(x / 240 + 3, y / 240 + 8), Rise = this.Rise + lift;
        switch (Kind)
        {
            case EnclosureKind.Cliff:
                return Rise + rough + 30 * Math.Min(1, d / Math.Max(1, CapWidth));
            case EnclosureKind.Peaks:
            {
                double s = Smooth(d / BankWidth);
                double ridge = 1 - Math.Abs(Noise.At(x / 210 + 50, y / 210 + 20));
                return Rise * s + rough * s + Spikes * ridge * ridge * Smooth((d - BankWidth * 0.55) / (BankWidth * 0.6));
            }
            default:
            {
                // Steep from the floor's edge (the lower band, often bare rock), a gentler shoulder rounding over to the
                // top; behind the top the hill rolls on and falls away.
                double u = Math.Clamp(d / BankWidth, 0, 1), t = Math.Clamp((d - BankWidth) / Math.Max(1, CapWidth), 0, 1);
                double s = u < BankSplit ? 0.72 * u / BankSplit : 0.72 + 0.28 * (1 - (1 - (u - BankSplit) / (1 - BankSplit)) * (1 - (u - BankSplit) / (1 - BankSplit)));
                return Rise * s + rough * Math.Min(1, d / 140) + 30 * 4 * t * (1 - t) - 70 * t * t;
            }
        }
    }

    /// <summary>How far out from a cut's seam the floor round it comes to the cut's height.</summary>
    public const double CutBlend = 260;

    /// <summary>The share of a bank's width taken by its steep lower band.</summary>
    public const double BankSplit = 0.45;

    public double Height(int layer, double x, double y)
    {
        switch (layer)
        {
            case Sea: return SeaLevel;
            case None: return 0;
            case Fill: return Shore(Base(x, y) + RippleAt(x, y), x, y);
            // A corner on the land's very edge is still the enclosure's: a cliff stands its full height there.
            case Enclosure:
            {
                double floor = Base(x, y);
                double bank = floor + RippleAt(x, y) + Profile(Math.Max(Land(x, y), 0.01), x, y, Kind is EnclosureKind.Sea or EnclosureKind.Sky ? 0 : Lift(x, y, floor));
                // Between two of the level's parts the land stands only a little over the higher floor: Spyro sees over it.
                if (Overlooks && TrueSpyro.On) bank = SeeOverAt(x, y, bank);
                bank = PlaceLand(x, y, bank);
                // A coast's banks come down to the sea at its line, as a hillside meets the shore.
                return Coast ? SeaLevel + (bank - SeaLevel) * Smooth(-Seaward(x, y) / 350) : bank;
            }
        }
        var z = Zones[layer];
        if (z.IsLiquid || z.Flat) return z.FloorAt(x, y);
        double h = z.FloorAt(x, y) + RippleAt(x, y);
        // Round a part cut from one of the game's levels the floor comes to the height of the cut's own edge.
        foreach (var cut in Zones)
        {
            if (cut.Cut == null && cut.Place == null || z.Kind is "stone" or "bridge") continue;
            double d = cut.Sdf(x, y, Noise), blend = cut.Cut?.Blend ?? CutBlend;
            if (d < blend) h += (cut.FloorAt(x, y) - h) * Smooth(1 - d / blend);
        }
        // A pond's shore: the floor round it dips to the water (a lake's in a wide, gentle beach Spyro walks out on).
        foreach (var pond in Zones)
        {
            if (pond.Kind != "pond" || pond.Area != z.Area || z.Kind == "islet") continue;
            double d = pond.Sdf(x, y, Noise), beach = pond.Beach > 0 ? pond.Beach : 90;
            if (d < beach) h += (pond.Z - h) * Smooth(1 - d / beach);
        }
        // An islet in a lake rises out of the water from its edge, so Spyro swims up to it and walks out.
        if (z.Kind == "islet" && z.Beach > 0 && LakeOf(z) is { } water)
        {
            double inside = -z.Sdf(x, y, Noise);
            if (inside < z.Beach) h += (water.Z - h) * Smooth(1 - Math.Max(0, inside) / z.Beach);
        }
        // (A coast's paths keep their height across the water, as causeways: a beach would sink them.)
        return z.Kind is "stone" or "bridge" || Coast && z.IsPath ? h : Shore(h, x, y);
    }

    /// <summary>The land near a place of the games' own: up to the height behind its walls at its edge, down to a way's floor
    /// beside the way.</summary>
    private double PlaceLand(double x, double y, double bank)
    {
        foreach (var z in Zones)
        {
            if (z.Place == null) continue;
            double d = z.Sdf(x, y, Noise);
            if (d >= PlacedPlace.Blend) continue;
            double way = double.MaxValue;
            foreach (var p in Zones) if (p.IsPath || p.Kind == "room") way = Math.Min(way, p.Sdf(x, y, Noise));
            double land = z.Place.LandNear(x, y);
            if (land > bank) bank += (land - bank) * Smooth(1 - d / PlacedPlace.Blend) * Smooth(way / 340);
        }
        return bank;
    }

    /// <summary>The lake an islet stands in (null: none).</summary>
    public TerrainZone? LakeOf(TerrainZone islet)
    {
        var (cx, cy) = islet.Centre;
        return Zones.FirstOrDefault(p => p.IsLake && p.Area == islet.Area && p.Sdf(cx, cy, Noise) < 0);
    }

    /// <summary>A lake's bed under its water: a shelf from the shore (as gentle as a ramp Spyro walks: he wades out on it
    /// and walks back up it out of the water), then a slope down to the deep floor, which rolls a little. Shallow round an
    /// islet in it too.</summary>
    public const double ShelfWidth = 150, ShelfSlope = 0.24, DropWidth = 200;
    public double BedAt(int layer, double x, double y)
    {
        var lake = Zones[layer];
        double from = -lake.Sdf(x, y, Noise);
        foreach (var islet in Zones)
            if (islet.Kind == "islet" && islet.Area == lake.Area && islet.Beach > 0 && LakeOf(islet) == lake) from = Math.Min(from, islet.Sdf(x, y, Noise));
        var (shelfWidth, dropWidth) = LakeProfile(lake);
        return lake.Z - BedDepth(Math.Max(0, from), shelfWidth, dropWidth, lake.Depth, x, y);
    }

    /// <summary>A lake's shelf and slope widths: as wide as a big lake's, narrower in a small one so its middle still lies
    /// deep enough to dive.</summary>
    public static (double Shelf, double Drop) LakeProfile(TerrainZone lake)
    {
        if (lake.Inner <= 0) return (ShelfWidth, DropWidth);
        double shelf = Math.Min(ShelfWidth, Math.Max(100, 0.42 * lake.Inner));
        return (shelf, Math.Clamp(0.85 * lake.Inner - shelf, 70, DropWidth));
    }

    private double BedDepth(double from, double shelfWidth, double dropWidth, double deepest, double x, double y)
    {
        double shelf = shelfWidth * ShelfSlope, depth;
        if (from < shelfWidth) depth = from * ShelfSlope;
        else
        {
            double t = Smooth((from - shelfWidth) / dropWidth);
            depth = shelf + (deepest - shelf) * t + 12 * t * Noise.Fbm(x / 300 + 17, y / 300 + 41);
        }
        return Math.Max(0, depth);
    }

    /// <summary>Beside open water the land runs down to it in a beach.</summary>
    private double Shore(double h, double x, double y)
    {
        if (Kind != EnclosureKind.Sea && !Coast || Beach <= 0) return h;
        double d = -Land(x, y);
        if (d >= Beach) return h;
        double shore = SeaLevel + (h - SeaLevel) * Smooth(d / Beach);
        // A coast's beaches are on its sea side; inland the land keeps its height (its banks rise behind it).
        if (Coast) shore += (h - shore) * (1 - Smooth((Seaward(x, y) + 300) / 300));
        // A sea to swim in: its islands' beaches run down to the water, but not under a bridge's end (the bridge comes
        // onto the island at the island's own height).
        if (SeaDepth > 0 || Coast)
            foreach (var bridge in Zones)
            {
                // (On a coast, its paths' ends too.)
                if (!(bridge.Kind == "bridge" || Coast && bridge.IsPath) || bridge.Spine.Count < 2) continue;
                foreach (var end in new[] { bridge.Spine[0], bridge.Spine[^1] })
                {
                    double near = Math.Sqrt((x - end.X) * (x - end.X) + (y - end.Y) * (y - end.Y));
                    if (near < 260) shore += (h - shore) * Smooth(1 - (near - 120) / 140);
                }
            }
        return shore;
    }

    /// <summary>A sea to swim in round the islands (0: the sea costs a life, as in Spyro the Dragon's own island levels):
    /// how deep it is at most over its bed (<see cref="SeaBedAt"/>).</summary>
    public double SeaDepth;

    /// <summary>The bridges the sea runs on under (<see cref="TerrainMesher.UnderBridges"/>): no shore for its bed.</summary>
    internal readonly HashSet<int> Spanned = [];

    /// <summary>The sea's bed: a shelf out from the coast, a slope down, then the deep floor (as a lake's, <see cref="BedAt"/>).</summary>
    public double SeaBedAt(double x, double y)
    {
        // (A coast's sea is shallow too where its banks come down to its line.)
        double from = Math.Max(0, Land(x, y, Spanned.Count > 0 ? Spanned : null));
        if (Coast) from = Math.Min(from, Math.Max(0, Seaward(x, y)));
        return SeaLevel - BedDepth(from, ShelfWidth, DropWidth, SeaDepth, x, y);
    }

    /// <summary>Near-shore zone used to plan the layout and diving rewards. The
    /// remaining seabed and its outer rim are finished on the selected mesh.</summary>
    public double SeaShelfReach => ShelfWidth + DropWidth + 60;

    public AuthoredSurfaceKind? KindOf(int layer) => layer == Sea ? (SeaDepth > 0 ? AuthoredSurfaceKind.SwimWater : LiquidKind) : layer >= 0 ? Zones[layer].Liquid : null;

    /// <summary>The surface of a face: <paramref name="nz"/> is how far it faces up (1 flat, 0 upright).</summary>
    public SurfaceRole Role(int layer, double x, double y, double nz)
    {
        switch (layer)
        {
            case Sea: return SeaDepth > 0 ? SurfaceRole.Water : LiquidRole;
            case Enclosure:
                if (Kind == EnclosureKind.Cliff) return CapRole;
                // One rock from a bank's foot to over its top, and mountains to their peaks: patches of grass or of a
                // second rock on them, and a toothed line where grass met rock along the top, looked like a mistake.
                return SurfaceRole.Cliff;
            case Fill: return Kind == EnclosureKind.Sea && -Land(x, y) < Beach * 0.45 ? SurfaceRole.Sand : SurfaceRole.Ground;
        }
        var z = Zones[layer];
        if (z.Liquid != null) return z.Floor;
        if (Kind == EnclosureKind.Sea && Beach > 0 && z.Kind is "room" or "path" && -Land(x, y) < Beach * 0.45) return SurfaceRole.Sand;
        // (A face of the floor that dips steeply at a corner, down to a shore, is left the floor's own.)
        return (nz >= TrailUp ? Worn(layer, x, y) : null) ?? z.Floor;
    }

    /// <summary>How far a face must face up to be worn by a trodden path (about 25 degrees of slope at most).</summary>
    public const double TrailUp = 0.9;

    /// <summary>The surface of the trodden path a point of a room's or a path's floor lies on (<see cref="Decals"/>), when
    /// it is not the floor's own; null otherwise. The mesh follows these lines as it follows the floors' edges.</summary>
    /// <summary>A trodden path wears only the floor at its own room's height (2026-11-22; false: also a lower room's floor
    /// beyond a step it runs up to, as before, for the tests that compare with levels made before).</summary>
    [ThreadStatic] internal static bool TrailsOnOtherFloors;
    private static bool TrailsOwnHeight => !TrailsOnOtherFloors;
    public SurfaceRole? Worn(int layer, double x, double y)
    {
        if (layer < 0 || Decals.Count + Patches.Count == 0) return null;
        var z = Zones[layer];
        if (z.Liquid != null || z.Kind is not ("room" or "path")) return null;
        if (Kind == EnclosureKind.Sea && Beach > 0 && -Land(x, y) < Beach * 0.45) return null;
        foreach (var decal in Decals)
        {
            if (decal.Sdf(x, y, Noise) >= 0) continue;
            // (Only on its own room's floor's height: where it runs up to a step, the lower floor beyond keeps its own.)
            if (TrailsOwnHeight && Zones.FirstOrDefault(r => r.Kind == "room" && r.Area == decal.Area) is { } room && z.Kind == "room" && Math.Abs(z.Z - room.Z) > 1) continue;
            return decal.Floor == z.Floor || Steep(layer, x, y) ? null : decal.Floor;
        }
        if (z.Kind == "room")
            foreach (var patch in Patches)
                if (patch.Area == z.Area && patch.Floor != z.Floor && patch.Sdf(x, y, Noise) < 0) return Steep(layer, x, y) ? null : patch.Floor;
        return null;
    }

    /// <summary>Whether a floor slopes more steeply at a point than a trodden path is laid on (a pool's or the sea's
    /// shore, the foot of a bank): about 22 degrees.</summary>
    public bool Steep(int layer, double x, double y)
    {
        const double d = 16;
        double gx = (Height(layer, x + d, y) - Height(layer, x - d, y)) / (2 * d), gy = (Height(layer, x, y + d) - Height(layer, x, y - d)) / (2 * d);
        return gx * gx + gy * gy > 0.4 * 0.4;
    }

    /// <summary>The surface of a wall between a lower and a higher layer; its top band has the fringe of the floor above.</summary>
    public SurfaceRole WallRole(int low, int high, bool top, double tall)
    {
        if (high >= 0 && Zones[high].Kind == "bridge") return SurfaceRole.Wood;
        // A house's walls and a castle wall are built of the look's stone or brick, top to foot.
        if (high >= 0 && Zones[high].Kind is "house" or "rampart") return SurfaceRole.Brick;
        // A natural landform's side (a hill's, a mound's, a hollow's, an islet's) is rock even in a castle, whose own walls
        // and steps are its stonework.
        if (Built && !TextureNature.RuleOff && (high >= 0 && Zones[high].Natural || low >= 0 && Zones[low].Natural)) return top ? SurfaceRole.CliffTop : SurfaceRole.Cliff;
        // So is a pond's, a river's, a marsh's or the sea's bank, down to the liquid: a castle's water lies in rock, not in
        // its yards' stonework (a house or a rampart standing in it keeps its own walls).
        if (Built && LiquidBank(low)) return top ? SurfaceRole.CliffTop : SurfaceRole.Cliff;
        return top ? WallTop : WallFace;
    }

    /// <summary>Whether a wall down to <paramref name="low"/> is a liquid's bank (TextureNature's liquid rule on).</summary>
    private bool LiquidBank(int low) => !TextureNature.LiquidOff && (low == Sea || low >= 0 && Zones[low].IsLiquid);

    /// <summary>The surfaces of walls (their top band and the rest), of the enclosure's top, and of rock ceilings.</summary>
    public SurfaceRole WallTop = SurfaceRole.CliffTop, WallFace = SurfaceRole.Cliff, CapRole = SurfaceRole.Rock;

    /// <summary>A castle's (and a temple town's) walls are built: its yards are walled in stone and stepped up in stone.</summary>
    public bool Built => WallFace == SurfaceRole.Brick;

    /// <summary>Whether a wall between a lower and a higher floor is a natural landform's side (a bank, a cliff, a hill's or
    /// a mound's side, a hollow's rim) rather than a built wall (a castle's yard walls and steps, a rampart, a house, a
    /// bridge): in the open every step between floors is rock; in a castle only a natural landform's is.</summary>
    public bool NaturalWall(int low, int high)
    {
        if (high >= 0 && Zones[high].Kind is "bridge" or "house" or "rampart") return false;
        if (high >= 0 && Zones[high].Natural || low >= 0 && Zones[low].Natural) return true;
        // (A liquid's banks too.)
        if (LiquidBank(low)) return true;
        return !Built;
    }

    /// <summary>Whether a floor is a natural landform's (a hill's terraces, a mound's steps, a hollow, an islet, a stepping
    /// stone; the level's banks and peaks round it, and a canyon's rim, but not a castle's walls).</summary>
    public bool NaturalFloor(int layer) => layer switch
    {
        Enclosure => !Built || Kind != EnclosureKind.Cliff,
        Fill => true,
        >= 0 => !Zones[layer].IsLiquid && (Zones[layer].Natural ||
            !Built && Zones[layer].Kind is "room" or "ledge" or "step" or "rise" or "terrace"),
        _ => false,
    };

    /// <summary>How high the rock roof is over a layer's floor at a point (0: open sky): a roof's height over the floor
    /// grows from its edge inwards, so caves are domes and tunnels low.</summary>
    public double RoofAt(int layer, double x, double y)
    {
        if (layer < 0 || Zones[layer].Roof <= 0) return 0;
        double inside = double.MaxValue;
        foreach (var z in Zones)
            if (z.Roof > 0 && z.Kind != "pond") inside = SMin(inside, z.Sdf(x, y, Noise), Fillet);
        return Zones[layer].Roof + 0.42 * Math.Clamp(-inside - 60, 0, 420);
    }

    /// <summary>The point under a floating piece of land its underside runs down to.</summary>
    public (double X, double Y, double Z) Apex(int layer, double x, double y)
    {
        var z = layer >= 0 ? Zones[layer] : Zones.Where(c => c.Kind == "room").MinBy(c => c.Sdf(x, y, Noise))!;
        if (z.Kind is not "room" && z.Area >= 0 && z.Kind is not ("bridge" or "stone" or "path"))
            z = Zones.First(c => c.Kind == "room" && c.Area == z.Area);
        if (z.IsPath) return (x, y, z.FloorAt(x, y) - 40);
        double r = z.Radius;
        return (z.Centre.X, z.Centre.Y, z.Z - (z.Kind == "stone" ? 110 : 150 + 0.55 * r));
    }

    /// <summary>How brightly a point of a layer is lit (0 the level's darkest paint, 1 its lightest): open ground is
    /// bright with slow drifts, the foot of a wall is in shade, banks lighten as they climb.</summary>
    public double Light(int layer, double x, double y)
    {
        double drift = Noise.Fbm(x / 760 + 90, y / 760 + 14);
        switch (layer)
        {
            case Sea:
            {
                double d = Land(x, y);
                return Math.Clamp(0.78 - 0.5 * Smooth(d / 520) + 0.12 * drift, 0, 1);
            }
            case Enclosure:
            {
                double d = Land(x, y), h = Rise <= 0 ? 1 : Math.Clamp(Profile(d, x, y) / Rise, 0, 1.3);
                return Math.Clamp(0.22 + 0.5 * h + 0.14 * drift, 0, 1);
            }
        }
        if (layer >= 0 && Zones[layer].IsLiquid)
        {
            double d = -Zones[layer].Sdf(x, y, Noise);
            return Math.Clamp(0.8 - 0.45 * Smooth(d / 260) + 0.1 * drift, 0, 1);
        }
        double inside = -Land(x, y);
        double shade = Kind is EnclosureKind.Sea or EnclosureKind.Sky ? 0 : 0.3 * (1 - Smooth(inside / 230));
        double roof = layer >= 0 && Zones[layer].Roof > 0 ? 0.3 : 0;
        return Math.Clamp(0.66 + 0.26 * drift - shade - roof, 0, 1);
    }

    /// <summary>The lines the mesh follows: the land's edge, crisp zones' outlines, and the enclosure's far edge. The
    /// trodden paths' edges are of two sets (<see cref="CurveSet"/>): the paths as laid and as first planned
    /// (<see cref="KeepClear"/>), which the mesher follows where a level must stay as it was.</summary>
    public IEnumerable<(Func<double, double, double> Field, double Weight, CurveSet Set)> Curves()
    {
        yield return ((x, y) => Land(x, y), 1, CurveSet.Both);
        foreach (var z in Zones)
            if (z.Crisp) { var zone = z; yield return ((x, y) => zone.Sdf(x, y, Noise), 1.1, CurveSet.Both); }
        // A room's outline where a path runs into it: the line where the path's surface ends.
        foreach (var z in Zones)
            if (z.Kind == "room" && !z.Crisp) { var zone = z; yield return ((x, y) => zone.Sdf(x, y, Noise), 2, CurveSet.Both); }
        foreach (var d in KeepClear) { var decal = d; yield return ((x, y) => decal.Sdf(x, y, Noise), 1.6, CurveSet.AsPlanned); }
        foreach (var d in Decals) { var decal = d; yield return ((x, y) => decal.Sdf(x, y, Noise), 1.6, CurveSet.AsLaid); }
        foreach (var d in Patches) { var patch = d; yield return ((x, y) => patch.Sdf(x, y, Noise), 1.7, CurveSet.AsLaid); }
        if (Kind is EnclosureKind.Bank or EnclosureKind.Peaks)
            yield return ((x, y) => Land(x, y) - BankWidth, 1.8, CurveSet.Both);
        if (Kind is not EnclosureKind.Sky)
            yield return ((x, y) => Land(x, y) - TrimDistance, 3, CurveSet.Both);
    }

    /// <summary>Which trodden paths a line of the mesh belongs to: every mesh's (the land's and the floors' edges), the
    /// paths as laid, or the paths as first planned.</summary>
    public enum CurveSet { Both, AsLaid, AsPlanned }

    /// <summary>The zones laid before the side branches (<see cref="SpyroPlanner"/>): the level is placed and its mesh's
    /// lines laid by them, so a level with branches is the level without them with the branches added.</summary>
    public int BaseZones = int.MaxValue;

    /// <param name="baseOnly">Only the zones laid before the side branches (<see cref="BaseZones"/>).</param>
    public (double X0, double Y0, double X1, double Y1) Bounds(bool baseOnly = false)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var z in Zones)
        {
            if (baseOnly && z.Id >= BaseZones) continue;
            foreach (var (cx, cy, r) in z.Discs) { x0 = Math.Min(x0, cx - r); y0 = Math.Min(y0, cy - r); x1 = Math.Max(x1, cx + r); y1 = Math.Max(y1, cy + r); }
            foreach (var b in z.Boxes) { double r = Math.Sqrt(b.HalfX * b.HalfX + b.HalfY * b.HalfY); x0 = Math.Min(x0, b.X - r); y0 = Math.Min(y0, b.Y - r); x1 = Math.Max(x1, b.X + r); y1 = Math.Max(y1, b.Y + r); }
            foreach (var h in z.Hulls)
                foreach (var p in h.Points) { x0 = Math.Min(x0, h.X + p.X); y0 = Math.Min(y0, h.Y + p.Y); x1 = Math.Max(x1, h.X + p.X); y1 = Math.Max(y1, h.Y + p.Y); }
            foreach (var (sx, sy) in z.Spine) { x0 = Math.Min(x0, sx - z.HalfWidth); y0 = Math.Min(y0, sy - z.HalfWidth); x1 = Math.Max(x1, sx + z.HalfWidth); y1 = Math.Max(y1, sy + z.HalfWidth); }
            if (z.Place != null) foreach (var p in z.Place.PlainEdge) { x0 = Math.Min(x0, p.X - 110); y0 = Math.Min(y0, p.Y - 110); x1 = Math.Max(x1, p.X + 110); y1 = Math.Max(y1, p.Y + 110); }
            if (z.Cut != null) { double r = z.Radius; x0 = Math.Min(x0, z.Cut.X - r); y0 = Math.Min(y0, z.Cut.Y - r); x1 = Math.Max(x1, z.Cut.X + r); y1 = Math.Max(y1, z.Cut.Y + r); }
        }
        double m = Math.Max(TrimDistance, Coast ? SeaWidth : 0) + 160;
        return (x0 - m, y0 - m, x1 + m, y1 + m);
    }
}
