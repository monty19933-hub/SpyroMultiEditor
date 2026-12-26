using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The low stone platform a homeworld's doorway stands on, up two broad steps (owner, 2026-12-25: a doorway that
/// stood on the bare grass "looked buggy"). The games' own doorways nearly all stand on one: Spyro 2's Crystal Glacier on two
/// tiers against its wall, Summer Forest's on stone terraces. Its edge is sewn to the ground round it as a part cut from one
/// of the games' levels is (<see cref="PlacedCut"/>), so no ground lies under it, and its steps are slopes Spyro walks up
/// (<see cref="SpyroMoves.MaxWalkSlopeDegrees"/>: he climbs no upright step, however low, without a jump).</summary>
internal sealed class DoorCourt
{
    /// <summary>Doorways on the bare ground, as before 2026-12-25 (for the tests' pinned levels).</summary>
    [ThreadStatic] internal static bool Off;
    internal static bool On => !Off && DoorwayStyles.On;

    /// <summary>How high a step is, how far its slope runs out, how deep the tread between two is, half the top's depth (along
    /// the way in) and how far its corners are cut.</summary>
    public const double Step = 12, Slope = 36, Tread = 44, HalfDepth = 100, Cut = 56;
    /// <summary>How far past the platform's edge the ground's own sheet stops (<see cref="LevelCuts.Margin"/> for a game's part),
    /// and how far out from there the ground comes level with the platform's foot.</summary>
    public const double Margin = 48, Blend = 110;
    /// <summary>The platforms tried at a doorway, the grandest first: half the top's width and how many steps lead up.</summary>
    private static readonly (double Half, int Steps)[] Sizes = [(200, 2), (168, 2), (168, 1), (140, 1)];

    /// <summary>A platform's faces are one group of the level's (<see cref="AuthoredSurface.Group"/>): this and its doorway's number.</summary>
    public const string GroupName = "doorway platform ";

    public required double Half { get; init; }
    public required int Steps { get; init; }
    public required string Name { get; init; }

    /// <summary>How much higher than the ground round it the doorway stands.</summary>
    public double Rise => Steps * Step;
    /// <summary>How far the steps run out all round the top.</summary>
    public double Out => Steps * Slope + (Steps - 1) * Tread;
    /// <summary>How far in front of the doorway the ground starts.</summary>
    public double Front => HalfDepth + Out;

    /// <summary>The outline <paramref name="outward"/> units out from the top's edge, counter-clockwise: x along the way in, y across.</summary>
    private static (double X, double Y)[] Outline(double half, double outward)
    {
        double d = HalfDepth + outward, h = half + outward, c = Cut + outward * (2 - Math.Sqrt(2));
        return [(d, c - h), (d, h - c), (d - c, h), (c - d, h), (-d, h - c), (-d, c - h), (c - d, -h), (d - c, -h)];
    }

    /// <summary>The same with the corners the faces have along its long sides.</summary>
    private (double X, double Y)[] Ring(double outward)
    {
        var o = Outline(Half, outward);
        int along = Along;
        List<(double, double)> ring = [];
        for (int k = 0; k < o.Length; k++)
        {
            var (a, b) = (o[k], o[(k + 1) % o.Length]);
            int n = k is 0 or 4 ? along : 1;
            for (int q = 0; q < n; q++) ring.Add((a.X + (b.X - a.X) * q / n, a.Y + (b.Y - a.Y) * q / n));
        }
        return [.. ring];
    }

    private int Along => Math.Max(2, (int)Math.Round(2 * (Half - Cut) / 96));

    /// <summary>The platform as a part to stand in the level: its edge, no faces of a game's (<see cref="Pieces"/>).</summary>
    private LevelCut Part()
    {
        var rim = Ring(Out);
        return new LevelCut { Name = Name, Level = "", Faces = [], Rim = [.. rim.Select(p => new Vector3f((float)p.X, (float)p.Y, 0))], Radius = rim.Max(p => Math.Sqrt(p.X * p.X + p.Y * p.Y)) };
    }

    public int FaceCount => 3 * (Along + 2) + Ring(0).Length * (2 * Steps - 1);

    /// <summary>The platform's faces: the paved top, and for each step a slope of the look's stonework with a paved tread between.</summary>
    public IEnumerable<TerrainPiece> Pieces(PlacedCut at)
    {
        TerrainPiece Face(SurfaceRole role, (double X, double Y, double Z, double Light)[] c)
        {
            Vector3f[] corners = [.. c.Select(p => at.At(new((float)p.X, (float)p.Y, (float)p.Z)))];
            return new(corners, role, [.. c.Select(p => p.Light)], null, TerrainPlan.None, false) { Group = Name };
        }
        double top = Rise;
        const double Lit = 0.66, Lip = 0.72, Low = 0.46;
        // The top: a grid whose edges are the first ring's.
        double h = Half, d = HalfDepth, inner = h - Cut;
        double[] xs = [-d, Cut - d, d - Cut, d];
        double[] ys = [-h, .. Enumerable.Range(0, Along + 1).Select(q => -inner + 2 * inner * q / Along), h];
        for (int i = 0; i + 1 < xs.Length; i++)
            for (int j = 0; j + 1 < ys.Length; j++)
            {
                bool x0 = i == 0, x1 = i == xs.Length - 2, y0 = j == 0, y1 = j == ys.Length - 2;
                (double X, double Y, double Z, double Light) P(int a, int b) => (xs[a], ys[b], top, a == 0 || b == 0 || a == xs.Length - 1 || b == ys.Length - 1 ? Lip : Lit);
                var (p, q, r, s) = (P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
                // (A cut corner's cell is the half of it inside.)
                yield return Face(SurfaceRole.Paving, x0 && y0 ? [q, r, s] : x1 && y0 ? [p, r, s] : x1 && y1 ? [p, q, s] : x0 && y1 ? [p, q, r] : [p, q, r, s]);
            }
        double outward = 0, z = top;
        for (int step = 0; step < Steps; step++)
        {
            foreach (var f in Band(outward, outward + Slope, z, z - Step, SurfaceRole.Brick, Lip, Low)) yield return f;
            outward += Slope; z -= Step;
            if (step == Steps - 1) break;
            foreach (var f in Band(outward, outward + Tread, z, z, SurfaceRole.Paving, Low + 0.08, Lip)) yield return f;
            outward += Tread;
        }
        IEnumerable<TerrainPiece> Band(double from, double to, double zFrom, double zTo, SurfaceRole role, double lightFrom, double lightTo)
        {
            var a = Ring(from); var b = Ring(to);
            for (int k = 0; k < a.Length; k++)
            {
                int n = (k + 1) % a.Length;
                // (Its top edge first, so its stone stands upright; anticlockwise seen from above.)
                yield return Face(role, [(a[n].X, a[n].Y, zFrom, lightFrom), (a[k].X, a[k].Y, zFrom, lightFrom), (b[k].X, b[k].Y, zTo, lightTo), (b[n].X, b[n].Y, zTo, lightTo)]);
            }
        }
    }

    /// <summary>A platform under each of the plan's doorways whose room has level floor for one all round; the grandest that fits.</summary>
    internal static void Lay(PlannedLevel L)
    {
        if (!On) return;
        var plan = L.Plan;
        int asked = L.Doors.Count;
        for (int k = 0; k < asked; k++) Lay(k);
        // A doorway with no room for one where the layout put it (hard by the start) moves to where there is.
        for (int k = 0; k < asked; k++)
        {
            if (L.Courts.ContainsKey(k)) continue;
            More(L, asked + 1);
            if (L.Doors.Count == asked) break;
            Lay(asked);
            if (L.Courts.Remove(asked, out var there)) { L.Doors[k] = L.Doors[asked]; L.Courts[k] = there; }
            L.Doors.RemoveAt(asked); L.Count("doorway", -1);
        }

        void Lay(int k)
        {
            var planned = L.Doors[k];
            var room = L.Areas[planned.Area].Zone;
            if (room.Kind != "room" || room.IsLiquid) return;
            // (Where none fits, a little forward from the bank behind it.)
            foreach (var (half, steps, forward) in Sizes.SelectMany(s => new[] { 0.0, 50 }.Select(f => (s.Half, s.Steps, f))).Concat([(140.0, 1, 100.0), (140, 1, 150)]))
            {
                var door = planned with { X = planned.X - planned.Dx * forward, Y = planned.Y - planned.Dy * forward, Front = planned.Front - forward, Behind = planned.Behind + forward };
                var court = new DoorCourt { Half = half, Steps = steps, Name = $"{GroupName}{plan.Zones.Count}" };
                if (door.Front < 340 || !Fits(L, court, door.X, door.Y, door.Dx, door.Dy, room)) continue;
                L.Doors[k] = door;
                var zone = plan.Add(new TerrainZone
                {
                    Kind = "cut", Z = room.Z, Z1 = room.Z, Area = door.Area, Priority = room.Priority + 40, Flat = true, Crisp = true, Wobble = 0, Blend = 0, Floor = room.Floor,
                    Cut = new PlacedCut { Cut = court.Part(), Court = court, X = door.X, Y = door.Y, Z = room.Z, Angle = Math.Atan2(door.Dy, door.Dx) },
                });
                L.Courts[k] = zone;
                break;
            }
        }
        if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "courts")
            for (int k = 0; k < L.Doors.Count; k++) Console.Error.WriteLine($"door {k} area {L.Doors[k].Area} r {L.Areas[L.Doors[k].Area].R:0} front {L.Doors[k].Front:0} behind {L.Doors[k].Behind:0}: {(L.Courts.TryGetValue(k, out var laid) ? $"{laid.Cut!.Court!.Half:0} by {laid.Cut.Court.Steps}" : "none, " + _why)}");
        if (L.Courts.Count > 0) L.Count("doorway platform", L.Courts.Count);
    }

    [ThreadStatic] private static string? _why;

    /// <summary>Whether the platform and the seam round it lie on the room's own level floor (or on that of one that runs on from
    /// it at the same height), clear of where Spyro starts.</summary>
    internal static bool Fits(PlannedLevel L, DoorCourt court, double x, double y, double dx, double dy, TerrainZone room)
    {
        var plan = L.Plan;
        bool Floor(double px, double py) => plan.ZoneAt(px, py) is >= 0 and var id && plan.Zones[id] is { Kind: "room", Liquid: null } zone && Math.Abs(zone.Z - room.Z) < 1 && !plan.Steep(id, px, py);
        var start = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        double sd = (start.Item1 - x) * dx + (start.Item2 - y) * dy, su = -(start.Item1 - x) * dy + (start.Item2 - y) * dx, reach = court.Out + Margin;
        if (Math.Abs(sd) < HalfDepth + reach + 60 && Math.Abs(su) < court.Half + reach + 60) { _why = "start"; return false; }
        foreach (double outward in new[] { reach + 20, court.Out, 0 })
        {
            var o = Outline(court.Half, outward);
            for (int k = 0; k < o.Length; k++)
            {
                var (a, b) = (o[k], o[(k + 1) % o.Length]);
                int n = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) / 48));
                for (int q = 0; q < n; q++)
                {
                    double px = a.X + (b.X - a.X) * q / n, py = a.Y + (b.Y - a.Y) * q / n;
                    if (!Floor(x + dx * px - dy * py, y + dy * px + dx * py))
                    {
                        int id = plan.ZoneAt(x + dx * px - dy * py, y + dy * px + dx * py);
                        _why = $"at {px:0},{py:0}: {(id < 0 ? "no floor" : plan.Zones[id].Kind + " " + (plan.Zones[id].Z - room.Z))}";
                        return false;
                    }
                }
            }
        }
        return Floor(x, y);
    }

    /// <summary>Doorways for a homeworld whose layout gave it fewer than it needs (Autumn Plains: ten and its boss's), laid
    /// before the level's paths are: on open level floor with a platform's room all round and a clear way in, facing away
    /// from the room's middle, as far from the others as the land allows. (Until 2026-12-25 such doorways were put on the
    /// finished ground, with no path to them and in no look of their own.)</summary>
    internal static void More(PlannedLevel L, int doorways)
    {
        if (!On || L.Doors.Count >= doorways) return;
        var plan = L.Plan;
        var start = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        // (Farther apart first and with the longer way in; at the last as near as doorways stood before, on the smallest platform.)
        foreach (var (apart, front, half) in new[] { (640.0, 440.0, 168.0), (520, 440, 168), (460, 340, 140) })
            while (L.Doors.Count < doorways)
            {
                Dictionary<string, int> tally = [];
                ((double X, double Y, double Dx, double Dy, int Area, double Front, double Behind) Door, double Far)? best = null;
                foreach (var a in L.Areas)
                {
                    if (a.Zone is not { Kind: "room", Liquid: null } || a.Want != "" || a.R < 420 || a.Place != null) continue;
                    for (double r = 0; r <= a.R - 300; r += 90)
                        for (int k = 0; k < (r == 0 ? 1 : 16); k++)
                        {
                            var e = SpyroPlanner.Dir(k * 0.3927);
                            double x = a.X + e.X * r, y = a.Y + e.Y * r;
                            double far = Math.Min(1400, L.Doors.Select(o => SpyroPlanner.Dist(o.X, o.Y, x, y)).Append(1.4 * SpyroPlanner.Dist(start.Item1, start.Item2, x, y)).Min());
                            if (far < apart || best != null && far <= best.Value.Far || L.Doors.Any(o => SpyroPlanner.Dist(o.X, o.Y, x, y) < apart)) continue;
                            // The way Spyro walks into it: away from the room's middle (from the start, in the middle itself).
                            var (ox, oy) = r > 0 ? (e.X, e.Y) : SpyroPlanner.Unit(x - start.Item1, y - start.Item2);
                            foreach (double turn in new[] { 0, 0.5, -0.5, 1.0, -1.0 })
                            {
                                var d = SpyroPlanner.Turn((ox, oy), turn);
                                if (Way(L, a, x, y, d, front, half) is not { } way) { tally[_why ?? ""] = tally.GetValueOrDefault(_why ?? "") + 1; continue; }
                                best = ((x, y, d.X, d.Y, a.Id, way, HalfDepth + 60), far);
                                break;
                            }
                        }
                }
                if (best is not { } found)
                {
                    if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "courts") Console.Error.WriteLine($"more {L.Doors.Count} of {doorways} at {apart}: {string.Join(", ", tally.OrderByDescending(t => t.Value).Take(7).Select(t => $"{t.Value} {t.Key}"))}");
                    break;
                }
                L.Doors.Add(found.Door);
                L.Count("doorway", 1);
            }
    }

    /// <summary>How far the floor in front of a doorway at (x, y) runs on level and clear (null: too short, or no room for a platform).</summary>
    private static double? Way(PlannedLevel L, PlannedArea a, double x, double y, (double X, double Y) d, double least, double half)
    {
        var plan = L.Plan;
        var court = new DoorCourt { Half = half, Steps = 1, Name = "" };
        bool tight = least < 400;
        // (Its frame not across the ways between the rooms, whose walkers may cross its platform; nor in another doorway's way in.)
        foreach (var j in L.Joins)
        {
            if (j.A != a.Id && j.B != a.Id) continue;
            var o = L.Areas[j.A == a.Id ? j.B : j.A];
            var u = SpyroPlanner.Unit(o.X - a.X, o.Y - a.Y);
            if (SpyroPlanner.SegmentDistance(x, y, a.X + u.X * 0.6 * a.R, a.Y + u.Y * 0.6 * a.R, o.X, o.Y) < (tight ? 180 : 230)) { _why = "way between rooms"; return null; }
        }
        foreach (var o in L.Doors)
            if (SpyroPlanner.SegmentDistance(x, y, o.X, o.Y, o.X - o.Dx * Math.Min(o.Front, 700), o.Y - o.Dy * Math.Min(o.Front, 700)) < (tight ? 300 : 400)) { _why = "another's front"; return null; }
        if (!Fits(L, court, x, y, d.X, d.Y, a.Zone)) return null;
        double front = 0;
        for (double t = court.Front + 60; t <= 860; t += 50)
        {
            bool clear = true;
            foreach (double side in new[] { -90.0, 0, 90 })
            {
                double px = x - d.X * t - d.Y * side, py = y - d.Y * t + d.X * side;
                if (plan.ZoneAt(px, py) is not (>= 0 and var id) || plan.Zones[id] is not { Kind: "room", Liquid: null } zone || Math.Abs(zone.Z - a.Zone.Z) >= 1 || plan.Steep(id, px, py)) clear = false;
            }
            if (!clear || L.Doors.Any(o => SpyroPlanner.Dist(o.X, o.Y, x - d.X * t, y - d.Y * t) < 330)) break;
            front = t;
        }
        _why = "short front";
        return front >= least ? front : null;
    }
}
