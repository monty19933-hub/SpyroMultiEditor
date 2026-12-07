using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Grounding;

/// <summary>How an object stands on the floor under it.</summary>
public enum GroundVerdict
{
    /// <summary>At its resting height, its whole footprint on the floor.</summary>
    Fits,
    /// <summary>Lower than its resting height: partly in the ground.</summary>
    Sunk,
    /// <summary>Higher than its resting height: over the floor.</summary>
    Floating,
    /// <summary>Its footprint straddles a slope or a step: the ground rises into one side of it.</summary>
    Slope,
    /// <summary>Its footprint hangs over an edge: a side of it has no floor under it.</summary>
    Edge,
    /// <summary>A wall passes through it.</summary>
    Wall,
    /// <summary>No floor under it at all (over a drop, or the level has none there).</summary>
    NoFloor,
    /// <summary>In or over water Spyro swims in: not judged (things there swim, float or lie on the bed).</summary>
    Liquid,
    /// <summary>Something Spyro must reach (a gem, a chest, an orb, an egg, a key, a dragon, a talisman, an enemy that gives
    /// gems) where he can't: past the level's edge or its walk, over a pit or ground that kills, under the death height.</summary>
    OutOfBounds,
}

/// <summary>An object to stand on the floor: where it is, how high over the floor its own game stands it (its
/// position's height over the floor; <see cref="ObjectRest"/>), how far its model reaches round it and how tall it is
/// (editor units). <see cref="MaxShift"/>: how far it may be moved sideways to flat floor (0: only its height is set).
/// <see cref="Free"/> objects (things that fly, swim, hang on walls, or whose game stands them at no one height) are
/// left as they are.</summary>
public sealed record GroundObject(int Key, Vector3f Position, float Rest, float Radius, float Height)
{
    public float MaxShift { get; init; } = ObjectGrounding.MaxShift;
    public bool Free { get; init; }
    /// <summary>Its model hangs over its position (an orb in its cage): only its height is checked, not its footprint.</summary>
    public bool Hovers { get; init; }
    /// <summary>Spyro must reach it (a collectible, a gem holder, a creature that gives gems): it must stand inside the
    /// level, on or just over floor he walks, jumps or glides to (<see cref="GroundReach"/>).</summary>
    public bool Reach { get; init; }
    /// <summary>What it is, in words ("a red gem", "a Spyro 2 pot"), for the check's report.</summary>
    public string Name { get; init; } = "an object";
}

/// <summary>What the check found for one object: its verdict, the floor's height under its middle, how far it is off
/// its resting height (+ over, - under), how high the ground rises into its footprint and how many footprint points
/// have no floor near.</summary>
public readonly record struct GroundCheck(GroundVerdict Verdict, float FloorZ, float Off, float Rise, int Missing)
{
    public bool Fits => Verdict is GroundVerdict.Fits or GroundVerdict.Liquid;
}

/// <summary>One object after grounding: where it now is, and the check before and after.</summary>
public sealed record GroundedObject(GroundObject Object, Vector3f Position, GroundCheck Before, GroundCheck After)
{
    public bool Changed => Position != Object.Position;
    public float Moved => MathF.Sqrt((Position.X - Object.Position.X) * (Position.X - Object.Position.X) + (Position.Y - Object.Position.Y) * (Position.Y - Object.Position.Y));
}

/// <summary>What one grounding pass did.</summary>
public sealed record GroundingReport(IReadOnlyList<GroundedObject> Objects)
{
    public int Checked => Objects.Count(Judged);
    public int WrongBefore => Objects.Count(o => Judged(o) && !o.Before.Fits);
    public int WrongAfter => Objects.Count(o => Judged(o) && !o.After.Fits);
    public int Changed => Objects.Count(o => o.Changed);
    public IEnumerable<GroundedObject> Wrong => Objects.Where(o => Judged(o) && !o.After.Fits);
    private static bool Judged(GroundedObject o) => !o.Object.Free || o.Object.Reach;
    public int Count(GroundVerdict verdict, bool after = false) => Objects.Count(o => Judged(o) && (after ? o.After : o.Before).Verdict == verdict);

    /// <summary>The check in plain words (null: every object stands right).</summary>
    public string? Words(bool after = false)
    {
        var wrong = Objects.Where(o => Judged(o) && !(after ? o.After : o.Before).Fits).ToList();
        if (wrong.Count == 0) return null;
        static string What(GroundVerdict v) => v switch
        {
            GroundVerdict.Sunk => "half in the ground",
            GroundVerdict.Floating => "floating over the floor",
            GroundVerdict.Slope => "on a slope, half in the ground on its high side",
            GroundVerdict.Edge => "hanging over an edge",
            GroundVerdict.Wall => "in a wall or in scenery",
            GroundVerdict.OutOfBounds => "out of Spyro's reach (past the level's edge, over a pit or under where he can go)",
            _ => "over a drop with no floor under it",
        };
        var parts = wrong.GroupBy(o => What((after ? o.After : o.Before).Verdict)).OrderByDescending(g => g.Count())
            .Select(g => $"{g.Count()} {g.Key}" + (g.Count() <= 3 ? $" ({string.Join(", ", g.Select(o => o.Object.Name).Distinct())})" : ""));
        return $"{wrong.Count} object{(wrong.Count == 1 ? " is" : "s are")} not standing right: {string.Join("; ", parts)}.";
    }
}

/// <summary>Stands objects on the floor the way the three games stand theirs, the same on every tab: each at its
/// class's resting height over the floor (<see cref="ObjectRest"/>: measured in the games' own levels, or, for a
/// class not measured, with its model's lowest point on the floor), its whole footprint tested, not only its middle.
/// An object whose footprint straddles a slope or a step, hangs over an edge or meets a wall is moved a little, to the
/// nearest flat floor at about the same height (so it stays where Spyro reaches it), at most
/// <see cref="GroundObject.MaxShift"/>; where there is none it is left with only its height set, and the check says
/// so. Water, lava and ooze are not judged. Deterministic: objects are taken in order, a moved object keeps clear of
/// the ones before it.</summary>
public static class ObjectGrounding
{
    /// <summary>Off only for comparisons (SPYRO_GROUNDING=0: the editor places objects as it did before the pass, to set
    /// pictures of before and after side by side).</summary>
    public static bool Enabled => Environment.GetEnvironmentVariable("SPYRO_GROUNDING") != "0";

    /// <summary>How far an object may move sideways by default (editor units: about Spyro's length).</summary>
    public const float MaxShift = 96;
    /// <summary>How much lower the flat floor may lie that an object left on a slope is moved down to, when nothing at its
    /// own height fits (a basket on a bank's foot goes down onto the floor beside it).</summary>
    public const float BankFoot = 48;
    /// <summary>How far an object out of Spyro's reach may be moved to the nearest floor he reaches.</summary>
    public const float OutOfBoundsShift = 1500;

    /// <summary>The least room kept between a moved object and the others.</summary>
    public const float Gap = 12;

    /// <summary>How far off its resting height an object may stand: a sixth of its height, 2 to 8 units (32 to 128 of
    /// the games' world units).</summary>
    public static float Tolerance(float height) => Math.Clamp(height / 6, 2, 8);

    /// <summary>How far the ground may rise into one side of an object: its tolerance, or the rise of a gentle slope (10°)
    /// across its footprint when that is more (the games stand wide, low things on gentle slopes too).</summary>
    public static float SlopeTolerance(float height, float radius) => MathF.Max(Tolerance(height), Footprint(radius) * 0.18f);

    /// <summary>The footprint's radius tested: most of the model's reach round it (a creature's legs, a chest's
    /// corners), 3 to 40 units.</summary>
    public static float Footprint(float radius) => Math.Clamp(radius * 0.6f, 3, 40);

    private const float UnitsPerEditorUnit = 16f;
    private const float WorldUnit = 1f / UnitsPerEditorUnit;

    private static Vector3f RoundPosition(Vector3f p) =>
        new(MathF.Round(p.X * UnitsPerEditorUnit) / UnitsPerEditorUnit,
            MathF.Round(p.Y * UnitsPerEditorUnit) / UnitsPerEditorUnit,
            MathF.Round(p.Z * UnitsPerEditorUnit) / UnitsPerEditorUnit);

    private static readonly (float Cos, float Sin)[] Ring = [.. Enumerable.Range(0, 8).Select(k => (MathF.Cos(k * MathF.PI / 4), MathF.Sin(k * MathF.PI / 4)))];

    /// <summary>The ground under a point for an object whose base is at <paramref name="baseZ"/>: the highest floor
    /// that is not water, lava or ooze, from far under the base to <paramref name="reach"/> over it (null: none), and
    /// whether a liquid's surface lies over that floor at the base's height.</summary>
    private static (GroundHit? Floor, bool Liquid, float? WallTop) Under(GroundFloor floor, float x, float y, float baseZ, float reach, float height)
    {
        GroundHit? best = null; float? wall = null;
        var hits = floor.At(x, y);
        foreach (var h in hits)
        {
            if (h.Surface == GroundSurface.Liquid) continue;
            if (h.Z > baseZ + reach)
            {
                // A wall's face over the base, within the object's body.
                if (!h.Floor && h.Z <= baseZ + Math.Max(reach, height * 0.8f)) wall = h.Z;
                continue;
            }
            if (h.Floor) best = h;
            else if (h.Z > baseZ + Tolerance(height)) wall = h.Z;
        }
        // Under water Spyro swims in: its surface over the floor (a lake's bed, the bottom of a pool).
        bool wet = best is { } b && hits.Any(h => h.Surface == GroundSurface.Liquid && h.Z >= b.Z - 1 && h.Z <= b.Z + 400 && h.Z >= baseZ - 1);
        return (best, wet, wall);
    }

    /// <summary>How an object at <paramref name="p"/> stands (see <see cref="GroundVerdict"/>).</summary>
    public static GroundCheck Check(GroundFloor floor, Vector3f p, float rest, float radius, float height) => Check(floor, p, rest, radius, height, false);

    /// <summary>The same for an object Spyro must reach, judged against <paramref name="reach"/> too.</summary>
    public static GroundCheck Check(GroundFloor floor, GroundObject o, Vector3f p, GroundReach? reach) =>
        Check(floor, p, o.Rest, o.Radius, o.Height, o.Hovers, o.Reach ? reach : null);

    private static GroundCheck Check(GroundFloor floor, Vector3f p, float rest, float radius, float height, bool hangs, GroundReach? reach = null)
    {
        // Judge the coordinates that the game will use, including candidates on the edge of a slope.
        p = RoundPosition(p);
        var c = Stand(floor, p, rest, radius, height, hangs);
        if (reach == null || c.Verdict == GroundVerdict.Liquid) return c;
        // Something Spyro must reach: on (or just over) floor he gets to, over the death height, not over a pit or ground
        // that kills.
        bool ok = c.Verdict != GroundVerdict.NoFloor && float.IsFinite(c.FloorZ)
            && (reach.DeathZ is not { } death || c.FloorZ > death)
            && floor.Floor(p.X, p.Y, c.FloorZ + 1, 0, 2) is not { Surface: GroundSurface.Hazard }
            && reach.Near(new(p.X, p.Y, c.FloorZ), Math.Max(48, Footprint(radius)), 28);
        return ok ? c : c with { Verdict = GroundVerdict.OutOfBounds };
    }

    private static GroundCheck Stand(GroundFloor floor, Vector3f p, float rest, float radius, float height, bool hangs)
    {
        height = MathF.Max(height, 1);
        float tol = Tolerance(height), baseZ = p.Z - rest, reach = MathF.Max(8, height * 0.75f);
        var (under, liquid, _) = Under(floor, p.X, p.Y, baseZ, reach, height);
        // Something that should hover over the floor but stands lower: the floor under it, wherever it is.
        if (under == null && rest > 0) (under, liquid, _) = Under(floor, p.X, p.Y, p.Z, reach, height);
        if (under is not { } g)
            return new(floor.At(p.X, p.Y).Any(h => h.Surface == GroundSurface.Liquid) ? GroundVerdict.Liquid : GroundVerdict.NoFloor, float.NaN, float.NaN, 0, 8);
        if (liquid) return new(GroundVerdict.Liquid, g.Z, p.Z - g.Z - rest, 0, 0);
        float off = p.Z - g.Z - rest;
        // Something its game hangs well over the floor (a key, a fairy) has no footprint on it: only its height counts.
        bool hovers = hangs || rest > height * 0.5f;
        float rise = 0; int missing = 0; bool wall = false;
        if (!hovers)
        {
            float r = Footprint(radius);
            foreach (float share in new[] { 1f, 0.5f })
                foreach (var (c, s) in Ring)
                {
                    float x = p.X + r * share * c, y = p.Y + r * share * s;
                    var (u, wet, top) = Under(floor, x, y, g.Z, reach, height);
                    if (top != null) wall = true;
                    if (u is not { } h || wet) { if (share == 1) missing++; continue; }
                    rise = MathF.Max(rise, h.Z - (p.Z - rest));
                    if (share == 1 && h.Z < g.Z - Math.Max(tol * 2, r * 0.84f)) missing++;
                }
        }
        // Inside scenery: a face over its middle within its body (a rock's or a roof's underside just over it).
        if (!wall && floor.At(p.X, p.Y).Any(h => h.Surface != GroundSurface.Liquid && h.Z > p.Z - rest + tol && h.Z < p.Z - rest + height * 0.85f && h.Z > g.Z + 0.5f)) wall = true;
        // An upright face through its body (a wall, a fence) above the floor it stands on.
        if (!hovers && !wall && floor.UprightNear(p.X, p.Y, Footprint(radius) * 0.75f, p.Z - rest + tol, p.Z - rest + height * 0.8f)) wall = true;
        var verdict = off < -tol ? GroundVerdict.Sunk : off > tol ? GroundVerdict.Floating
            : wall ? GroundVerdict.Wall : rise > SlopeTolerance(height, radius) ? GroundVerdict.Slope : missing >= 2 ? GroundVerdict.Edge : GroundVerdict.Fits;
        return new(verdict, g.Z, off, rise, missing);
    }

    /// <summary>Stands one object (see the class's summary). <paramref name="others"/>: where the objects already stood
    /// are, to keep a moved one clear of them.</summary>
    public static GroundedObject Ground(GroundFloor floor, GroundObject o, IReadOnlyCollection<Vector3f>? others = null, GroundReach? reach = null)
    {
        if (!o.Reach) reach = null;
        if (o.Free && reach == null)
        {
            var free = new GroundCheck(GroundVerdict.Fits, float.NaN, 0, 0, 0);
            return new(o, o.Position, free, free);
        }
        var before = Check(floor, o.Position, o.Rest, o.Radius, o.Height, o.Hovers, reach);
        // A free thing Spyro must reach is judged only on that (where it stands is its own).
        if (o.Free && before.Verdict != GroundVerdict.OutOfBounds) { var kept = before with { Verdict = GroundVerdict.Fits }; return new(o, o.Position, kept, kept); }
        // What stands right (within its tolerance) is left exactly where it is.
        if (before.Fits) return new(o, o.Position, before, before);
        var p = o.Position;
        bool Clear(float x, float y, float z) => others == null || !others.Any(q => (q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y) < (Gap + o.Radius * 0.5f) * (Gap + o.Radius * 0.5f) && Math.Abs(q.Z - z) < 60);
        if (before.Verdict == GroundVerdict.OutOfBounds || reach != null && before.Verdict == GroundVerdict.NoFloor)
        {
            // Out of Spyro's reach: the nearest floor he reaches where it stands right (its own kind of place nearby:
            // an enemy stays by what it guards, a reward goes no farther than it must).
            // First where it is, at its own height over a floor Spyro reaches there (it may only have sunk through it).
            if (floor.Nearest(p.X, p.Y, p.Z - o.Rest, o.Height + 32) is { Surface: GroundSurface.Plain } here)
            {
                var raised = RoundPosition(p with { Z = here.Z + o.Rest });
                if (Check(floor, raised, o.Rest, o.Radius, o.Height, o.Hovers, reach) is { Verdict: GroundVerdict.Fits } c0) return new(o, raised, before, c0);
            }
            var from = p with { Z = float.IsFinite(before.FloorZ) ? before.FloorZ : p.Z - o.Rest };
            foreach (var q in reach!.Around(from, OutOfBoundsShift).Concat(reach.Around(from, float.MaxValue).Skip(reach.Around(from, OutOfBoundsShift).Count())))
            {
                var spot = RoundPosition(q with { Z = q.Z + o.Rest });
                if (!Clear(spot.X, spot.Y, spot.Z)) continue;
                var c = Check(floor, spot, o.Rest, o.Radius, o.Height, o.Hovers, reach);
                if (c.Verdict == GroundVerdict.Fits) return new(o, spot, before, c);
                if (c.Verdict == GroundVerdict.Slope && c.Rise <= SlopeTolerance(o.Height, o.Radius) + Tolerance(o.Height) * 0.9f)
                {
                    var lifted = RoundPosition(spot with { Z = spot.Z + Math.Clamp(c.Rise - SlopeTolerance(o.Height, o.Radius) * 0.95f, 0, Tolerance(o.Height) * 0.95f) });
                    if (Check(floor, lifted, o.Rest, o.Radius, o.Height, o.Hovers, reach) is { Verdict: GroundVerdict.Fits } l) return new(o, lifted, before, l);
                }
            }
            return new(o, p, before, before);
        }
        if (o.Free) return new(o, p, before, before);
        if (before.Verdict == GroundVerdict.NoFloor)
        {
            // Put over a drop: the nearest floor a little way off at about the height it was meant to stand at.
            if (o.MaxShift <= 0) return new(o, p, before, before);
            float want = p.Z - o.Rest, step0 = Math.Max(4, Footprint(o.Radius) / 2);
            for (float d = step0; d <= o.MaxShift + 0.01f; d += step0)
            {
                int n = Math.Max(8, (int)MathF.Ceiling(2 * MathF.PI * d / step0));
                for (int k = 0; k < n; k++)
                {
                    float a = k * 2 * MathF.PI / n, x = p.X + d * MathF.Cos(a), y = p.Y + d * MathF.Sin(a);
                    if (floor.Nearest(x, y, want, 24) is not { Surface: not GroundSurface.Liquid } g) continue;
                    var spot = RoundPosition(new Vector3f(x, y, g.Z + o.Rest));
                    var c = Check(floor, spot, o.Rest, o.Radius, o.Height, o.Hovers, reach);
                    if (c.Verdict == GroundVerdict.Fits) return new(o, spot, before, c);
                }
            }
            return new(o, p, before, before);
        }
        // The height first: its resting height over the floor under its middle.
        var level = RoundPosition(Math.Abs(before.Off) > 0.5f ? p with { Z = before.FloorZ + o.Rest } : p);
        var now = Check(floor, level, o.Rest, o.Radius, o.Height, o.Hovers, reach);
        if (now.Fits) return new(o, level, before, now);
        // Rounding down to a world unit can put a gem just inside a slope. Keep its place on the trail if one unit up fits.
        if (now.Verdict == GroundVerdict.Slope && now.Rise <= SlopeTolerance(o.Height, o.Radius) + WorldUnit)
        {
            var raised = level with { Z = level.Z + WorldUnit };
            var fit = Check(floor, raised, o.Rest, o.Radius, o.Height, o.Hovers, reach);
            if (fit.Verdict == GroundVerdict.Fits) return new(o, raised, before, fit);
        }
        float tol = Tolerance(o.Height), step = Math.Max(4, Footprint(o.Radius) / 2);
        // On a gentle slope its base may sit a little over the floor under its middle, as much in the ground on the high
        // side as over it on the low side (each within its tolerance).
        (Vector3f At, GroundCheck Check)? Fit(Vector3f spot)
        {
            var c = Check(floor, spot, o.Rest, o.Radius, o.Height, o.Hovers, reach);
            if (c.Verdict == GroundVerdict.Fits) return (spot, c);
            float slope = SlopeTolerance(o.Height, o.Radius);
            if (c.Verdict != GroundVerdict.Slope || c.Rise > slope + tol * 0.9f) return null;
            var lifted = RoundPosition(spot with { Z = spot.Z + Math.Clamp(c.Rise - slope * 0.95f, 0, tol * 0.95f) });
            var l = Check(floor, lifted, o.Rest, o.Radius, o.Height, o.Hovers, reach);
            return l.Verdict == GroundVerdict.Fits ? (lifted, l) : null;
        }
        if (o.MaxShift <= 0) return Fit(level) is { } stay ? new(o, stay.At, before, stay.Check) : new(o, level, before, now);
        // Then a little way to flat floor at about the same height (nearest first, in a fixed order); where there is none
        // that near, as gentle a slope as it can sit on, then farther (twice, then four times as far).
        (Vector3f At, GroundCheck Check)? Search(float from, float to, bool flatOnly, float below = 0)
        {
            for (float d = from; d <= to + 0.01f; d += step)
            {
                int n = Math.Max(8, (int)MathF.Ceiling(2 * MathF.PI * d / step));
                for (int k = 0; k < n; k++)
                {
                    float a = k * 2 * MathF.PI / n;
                    float x = p.X + d * MathF.Cos(a), y = p.Y + d * MathF.Sin(a);
                    var (u, wet, _) = Under(floor, x, y, now.FloorZ, Math.Max(tol, 8), o.Height);
                    if (u is not { } g || wet || g.Z - now.FloorZ > Math.Max(16, tol * 2) || now.FloorZ - g.Z > Math.Max(16, tol * 2) + below) continue;
                    var spot = RoundPosition(new Vector3f(x, y, g.Z + o.Rest));
                    if (!Clear(spot.X, spot.Y, spot.Z)) continue;
                    if (flatOnly)
                    {
                        var c = Check(floor, spot, o.Rest, o.Radius, o.Height, o.Hovers, reach);
                        if (c.Verdict == GroundVerdict.Fits) return (spot, c);
                    }
                    else if (Fit(spot) is { } found) return found;
                }
            }
            return null;
        }
        // (Last, one standing on a bank's slope: the flat floor at the bank's foot, a little lower, since 2026-11-30.)
        if ((Search(step, o.MaxShift, true) ?? Fit(level) ?? Search(step, o.MaxShift, false) ?? Search(o.MaxShift + step, o.MaxShift * 2, false) ?? Search(o.MaxShift * 2 + step, o.MaxShift * 4, false)
            ?? (now.Verdict == GroundVerdict.Slope ? Search(step, o.MaxShift * 2, true, BankFoot) : null)) is { } best)
            return new(o, best.At, before, best.Check);
        return new(o, level, before, now);
    }

    /// <summary>A drag from <paramref name="from"/> to <paramref name="to"/> over the floor: the height the object takes
    /// there (at its resting height over the floor under it) when it stood on the floor where it was (near its resting
    /// height, or sunk); null when it was put higher on purpose (or has no floor under it), so the drag keeps its height
    /// over the ground as before.</summary>
    public static float? Follow(GroundFloor floor, GroundObject o, Vector3f from, Vector3f to)
    {
        if (o.Free) return null;
        var was = Check(floor, from, o.Rest, o.Radius, o.Height, o.Hovers);
        if (was.Verdict is GroundVerdict.NoFloor or GroundVerdict.Liquid || was.Off > Tolerance(o.Height) * 2) return null;
        var now = Check(floor, to, o.Rest, o.Radius, o.Height, o.Hovers);
        return now.Verdict is GroundVerdict.NoFloor or GroundVerdict.Liquid ? null : now.FloorZ + o.Rest;
    }

    /// <summary>Stands every object, in order (each moved one clear of those before it).</summary>
    public static GroundingReport Ground(GroundFloor floor, IReadOnlyList<GroundObject> objects, GroundReach? reach = null)
    {
        var done = new List<GroundedObject>(objects.Count);
        var placed = new List<Vector3f>(objects.Count);
        foreach (var o in objects)
        {
            var g = Ground(floor, o, placed, reach);
            done.Add(g);
            placed.Add(g.Position);
        }
        return new(done);
    }

    /// <summary>Checks every object without moving any.</summary>
    public static GroundingReport Check(GroundFloor floor, IReadOnlyList<GroundObject> objects, GroundReach? reach = null) =>
        new([.. objects.Select(o =>
        {
            var c = o.Free && !(o.Reach && reach != null) ? new GroundCheck(GroundVerdict.Fits, float.NaN, 0, 0, 0)
                : Check(floor, o.Position, o.Rest, o.Radius, o.Height, o.Hovers, o.Reach ? reach : null) is var k && o.Free && k.Verdict != GroundVerdict.OutOfBounds ? k with { Verdict = GroundVerdict.Fits } : Check(floor, o.Position, o.Rest, o.Radius, o.Height, o.Hovers, o.Reach ? reach : null);
            return new GroundedObject(o, o.Position, c, c);
        })]);
}
