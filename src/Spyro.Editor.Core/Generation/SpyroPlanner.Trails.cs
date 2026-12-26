namespace Spyro.Editor.Core.Generation;

/// <summary>Trodden paths across the rooms, as the game's levels have them (Artisans, Stone Hill, Town Square, Dry
/// Canyon): worn ground from every way in (a path's mouth, a doorway, where Spyro starts) to a meeting place near the
/// room's middle, carrying on the paths between rooms. They are painted on the room's floor in the look's path
/// surface (<see cref="TerrainPlan.Decals"/>: ledges, mounds, houses and water keep their own), and they are where the
/// level's gems lie in lines, as the game lays its gems along the way.</summary>
internal static partial class SpyroPlanner
{
    private static void Trails(PlannedLevel L, LevelRandom rnd)
    {
        var plan = L.Plan;
        double drawn = Range(rnd, 46, 62);
        int made = 0, plazas = 0;
        // (Paved roads: the look's paving, mended like trodden paths where a scrap of it is left.)
        if (_route == RouteStyle.Paved) plan.RouteFloor = SurfaceRole.Paving;
        // Plazas where a level has no paths: from a random of their own, so the level is otherwise the one it is with paths.
        var plazaRandom = rnd.Aside("plazas");
        foreach (var a in L.Areas)
        {
            if (a.Zone.Kind != "room" || a.Zone.Liquid != null || a.R < 260 || IsBranch(a)) continue;
            // Every room's ways in and meeting place are noted (Random objects' guards); only grass, sand or dirt is worn.
            bool worn = a.Zone.Floor is SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Sand or SurfaceRole.Dirt;
            // The ways in: joins (the floor's edge towards the other room), doorways (the floor in front), the start.
            List<(double X, double Y)> mouths = [];
            foreach (var j in L.Joins)
            {
                if (j.A != a.Id && j.B != a.Id) continue;
                var o = L.Areas[j.A == a.Id ? j.B : j.A];
                // (Not to a side branch: no way on, a side way to a nook; and a perch's floor lies over the room's where they
                // meet, the step is the way up.)
                if (IsBranch(o)) continue;
                var u = Unit(o.X - a.X, o.Y - a.Y);
                double at = -1;
                for (double t = 0; t < a.Reach + 200; t += 16)
                    if (a.Zone.Sdf(a.X + u.X * t, a.Y + u.Y * t, plan.Noise) > -30) { at = t; break; }
                if (at > 0.3 * a.R) mouths.Add((a.X + u.X * at, a.Y + u.Y * at));
            }
            HashSet<(double X, double Y)> doorMouths = [];
            foreach (var d in L.Doors.Where(d => d.Area == a.Id))
            {
                // (Up to its platform's steps, where it stands on one.)
                double at = L.Courts.TryGetValue(L.Doors.IndexOf(d), out var court) ? court.Cut!.Court!.Front + DoorCourt.Margin + 4 : Math.Min(220, 0.5 * d.Front);
                (double X, double Y) front = (d.X - d.Dx * at, d.Y - d.Dy * at);
                mouths.Add(front); doorMouths.Add(front);
            }
            if (a.Id == 0 && L.StartAt is { } start) mouths.Add(start);
            if (mouths.Count == 0) continue;
            // The meeting place: near the middle, on the room's own floor.
            (double X, double Y) hub = (a.X, a.Y);
            for (int k = 0; k < 8; k++)
            {
                var e = Dir(Range(rnd, 0, 6.2832));
                double r = Range(rnd, 0, 0.2 * a.R);
                if (plan.ZoneAt(a.X + e.X * r, a.Y + e.Y * r) == a.Zone.Id) { hub = (a.X + e.X * r, a.Y + e.Y * r); break; }
            }
            if (plan.ZoneAt(hub.X, hub.Y) != a.Zone.Id) continue;
            L.Spots.Add(("hub", hub.X, hub.Y, a.Zone.Id, hub.X, hub.Y, a.Id));
            // No paths: a big room's meeting place is now and then a round paved plaza (the games' squares and courtyards),
            // on its own gentle floor.
            if (!LaysPaths && a.R >= PlazaRoom && plazaRandom.Chance(PlazaChance) && !plan.Steep(a.Zone.Id, hub.X, hub.Y))
            {
                double r = Math.Clamp(0.3 * a.R, 170, 280);
                var plaza = new TerrainZone { Kind = "plaza", Area = a.Id, Blend = 0, Wobble = 10, WobbleScale = 160, Floor = SurfaceRole.Paving };
                plaza.Discs.Add((hub.X, hub.Y, r));
                if (Enumerable.Range(0, 12).All(k => { var e = Dir(k * 0.5236); return plan.ZoneAt(hub.X + e.X * (r + 40), hub.Y + e.Y * (r + 40)) == a.Zone.Id && !plan.Steep(a.Zone.Id, hub.X + e.X * r, hub.Y + e.Y * r); }))
                {
                    plan.Decals.Add(plaza);
                    plazas++;
                    // A ring of gems round it, as the games ring a square's middle.
                    for (int k = 0; k < 6; k++) { var e = Dir(k * 1.0472 + 0.3); L.Gems.Add((hub.X + e.X * r * 0.7, hub.Y + e.Y * r * 0.7, a.Zone.Id)); }
                }
            }
            foreach (var m in mouths)
                L.Spots.Add((doorMouths.Contains(m) ? "door" : a.Id == 0 && L.StartAt is { } s0 && m == s0 ? "start" : "mouth", m.X, m.Y, a.Zone.Id, hub.X, hub.Y, a.Id));
            foreach (var m in mouths)
            {
                if (!worn) break;
                double len = Dist(m.X, m.Y, hub.X, hub.Y);
                if (len < 160) continue;
                // A path from another room comes in as wide as it is and narrows to the trodden path.
                double wayIn = plan.Zones.Where(z => z.Kind == "path" && z.Liquid == null && (z.Floor == SurfaceRole.Path || _route == RouteStyle.Paved && z.Floor == SurfaceRole.Paving) && z.Sdf(m.X, m.Y, plan.Noise) < 0)
                    .Select(z => z.HalfWidth).DefaultIfEmpty(0).Max();
                var u = Unit(hub.X - m.X, hub.Y - m.Y);
                // A gentle bend, one way or the other, round whatever stands in the way: the one that runs furthest before
                // anything built or wet (a house, a wall, a pool) stops it.
                List<(double X, double Y)>? best = null;
                foreach (double bend in rnd.Chance(0.5) ? new[] { 0.18, -0.18, 0.0 } : new[] { -0.18, 0.18, 0.0 })
                {
                    double bx = (m.X + hub.X) / 2 - u.Y * bend * len * Range(rnd, 0.6, 1.2), by = (m.Y + hub.Y) / 2 + u.X * bend * len * Range(rnd, 0.6, 1.2);
                    int n = Math.Max(4, (int)(len / 60));
                    List<(double X, double Y)> spine = [];
                    for (int q = 0; q <= n; q++)
                    {
                        var p = Bend(m, (bx, by), hub, q / (double)n);
                        int z = plan.ZoneAt(p.X, p.Y);
                        if (z >= 0 && (IsBuilt(plan.Zones[z].Kind) || plan.Zones[z].Liquid != null)) break;
                        spine.Add(p);
                    }
                    if (best == null || spine.Count > best.Count) best = spine;
                    if (spine.Count == n + 1) break;
                }
                if (best == null || best.Count < 4) continue;
                double width = drawn * Range(rnd, 0.85, 1.1);
                // What stands beside the path keeps clear of it as it was first laid (narrower, the whole way along the
                // bend), so a seed's trees and rocks stand where they did (TerrainPlan.KeepClear).
                var line = new TerrainZone { Kind = "trail", Area = a.Id, HalfWidth = width, Wobble = 16, WobbleScale = 180, Blend = 0, Floor = SurfaceRole.Path };
                line.Spine.AddRange(best);
                plan.KeepClear.Add(line);
                // The path as it is laid, along the same bend: on the room's own floor where that is gentle. It starts
                // where the room's own floor does (a way in from a room that overlaps this one, a terrace or plateau,
                // comes down onto it at that room's edge) and ends at anything laid on the floor (a ledge, a mound) or
                // where the floor runs steeply down to water or up a bank: it never climbs a slope, runs up a wall or
                // carries on in pieces past what stands in its way.
                List<(double X, double Y)> laid = [];
                foreach (var p in best)
                {
                    if (plan.ZoneAt(p.X, p.Y) == a.Zone.Id && !plan.Steep(a.Zone.Id, p.X, p.Y)) laid.Add(p);
                    else if (laid.Count > 0) break;
                }
                // A mound, bank or pool can cut the trail short even when
                // there is room to go round it. Use the same curve for the
                // worn strip, the scenery clearance and the treasure hints.
                if (LevelFeel.On && laid.Count > 0 && Dist(laid[^1].X, laid[^1].Y, hub.X, hub.Y) > 100 &&
                    AroundObstacle(plan, a.Zone.Id, laid[0], hub) is { } detour)
                {
                    laid = detour;
                    line.Spine.Clear();
                    line.Spine.AddRange(laid);
                    L.ReroutedTrails++;
                }
                if (laid.Count < 4) continue;
                var trail = new TerrainZone { Kind = "trail", Area = a.Id, HalfWidth = Math.Max(TrailHalfLeast, width * TrailScale), Wobble = 16, WobbleScale = 180, Blend = 0,
                    Floor = _route == RouteStyle.Paved ? SurfaceRole.Paving : SurfaceRole.Path };
                trail.Spine.AddRange(laid);
                // A path from another room comes in as wide as it is and narrows to the trodden path.
                if (wayIn > trail.HalfWidth && laid[0] == m) { trail.StartHalfWidth = Math.Min(wayIn, 2.2 * trail.HalfWidth); trail.TaperLength = Math.Min(0.5 * trail.Length, 340); }
                // (No paths: the way stays open ground, clear of trees and rocks as the path would be, its gems still in a line.)
                if (LaysPaths) plan.Decals.Add(trail);
                made++;
                // Gems lie along it, as the game's lie along the way (not at its ends: the mouth and the meeting place).
                for (int q = 2; q < laid.Count - 1; q += 2) L.Gems.Add((laid[q].X, laid[q].Y, a.Zone.Id));
            }
        }
        if (LevelPaint.On) Patches(L, rnd.Aside("patches"));
        if (made > 0) L.Count(_route switch { RouteStyle.Trodden => "trodden path", RouteStyle.Paved => "paved road", _ => "gem trail across open ground" }, made);
        if (plazas > 0) L.Count("stone plaza", plazas);
    }

    /// <summary>The natural grounds a look's rooms are patched with besides their floors' own (<see cref="GroundDress.Patches"/>).</summary>
    [ThreadStatic] private static IReadOnlyList<SurfaceRole>? _patches;

    /// <summary>How much of a room's floor its second ground covers, and its third, as measured on the games' own levels.</summary>
    private const double SecondShare = 0.32, ThirdShare = 0.12;

    /// <summary>Bare or overgrown ground on the rooms' floors, as the games break theirs up: the second ground in wide spreads
    /// from the walls into the open, the third along the foot of the walls where little grows, each a few blobs grown
    /// together with a clean edge the mesh follows, until each covers its share of the room.</summary>
    private static void Patches(PlannedLevel L, LevelRandom rnd)
    {
        var plan = L.Plan;
        if (_patches is not { Count: > 0 } grounds) return;
        foreach (var a in L.Areas)
        {
            if (a.Zone.Kind != "room" || a.Zone.Liquid != null || a.R < 230 || IsBranch(a)) continue;
            if (a.Zone.Floor is not (SurfaceRole.Ground or SurfaceRole.GroundAlt)) continue;
            // Points of the room's own floor, evenly spread, to tell how much of it is covered.
            var floor = new List<(double X, double Y)>();
            double step = Math.Max(48, a.R / 9);
            for (double x = a.X - a.Reach; x <= a.X + a.Reach; x += step)
                for (double y = a.Y - a.Reach; y <= a.Y + a.Reach; y += step)
                    if (plan.ZoneAt(x, y) == a.Zone.Id) floor.Add((x, y));
            if (floor.Count < 12) continue;
            for (int layer = 0; layer < grounds.Count; layer++)
            {
                // (A room floored with the second ground is patched with the first.)
                var with = grounds[layer] == a.Zone.Floor ? SurfaceRole.Ground : grounds[layer];
                double share = (layer == 0 ? SecondShare : ThirdShare) * Range(rnd, 0.7, 1.25), covered = 0;
                for (int n = 0; n < 9 && covered < share; n++)
                {
                    double turn = Range(rnd, 0, 6.2832); bool wall = layer > 0 || rnd.Chance(0.6);
                    var u = Dir(turn);
                    // Out to the room's edge that way, then a little back in: the patch runs under the wall.
                    double edge = -1;
                    for (double t = 60; t < a.Reach + 200; t += 24) if (a.Zone.Sdf(a.X + u.X * t, a.Y + u.Y * t, plan.Noise) > 0) { edge = t; break; }
                    if (edge < 0) continue;
                    double wide = Math.Clamp(a.R / 520, 0.85, 1.5);
                    double at = wall ? edge - Range(rnd, 0, 70) : Range(rnd, 0.25, 0.7) * edge, r = wide * (layer > 0 ? Range(rnd, 110, 160) : Range(rnd, wall ? 150 : 160, wall ? 250 : 240));
                    double x = a.X + u.X * at, y = a.Y + u.Y * at;
                    if (!wall && plan.ZoneAt(x, y) != a.Zone.Id) continue;
                    var patch = new TerrainZone { Kind = "patch", Area = a.Id, Blend = 0, Wobble = 14, WobbleScale = 190, Floor = with };
                    patch.Discs.Add((x, y, r));
                    // Along the wall (or any way in the open) from the first.
                    var along = wall ? (X: -u.Y, Y: u.X) : Dir(Range(rnd, 0, 6.2832));
                    for (int k = 0, more = 1 + rnd.Next(3); k < more; k++)
                    {
                        double s = (k % 2 == 0 ? 1 : -1) * (0.75 + 0.7 * (k / 2)) * r, q = r * Range(rnd, 0.6, 0.95), px = x + along.X * s, py = y + along.Y * s;
                        if (wall)
                        {
                            // (Kept to the wall as it bends.)
                            var v = Unit(px - a.X, py - a.Y);
                            double e = Dist(px, py, a.X, a.Y);
                            for (double t = 60; t < a.Reach + 200; t += 24) if (a.Zone.Sdf(a.X + v.X * t, a.Y + v.Y * t, plan.Noise) > 0) { e = t - Range(rnd, 0, 60); break; }
                            px = a.X + v.X * e; py = a.Y + v.Y * e;
                        }
                        patch.Discs.Add((px, py, q));
                    }
                    // (The first ground found at a point is the one laid: a later patch shows round the earlier ones.)
                    if (layer > 0) plan.Patches.Insert(0, patch); else plan.Patches.Add(patch);
                    covered = floor.Count(f => plan.Patches.Any(p => p.Area == a.Id && p.Floor == with && p.Sdf(f.X, f.Y, plan.Noise) < 0)) / (double)floor.Count;
                }
            }
        }
    }

    /// <summary>Try a gentle bend on each side before trying a wider sweep.
    /// Keep at least one body radius clear on both sides. A ledge or a separate
    /// floor never counts as an extension of this trail.</summary>
    internal static List<(double X, double Y)>? AroundObstacle(TerrainPlan plan, int zone,
        (double X, double Y) start, (double X, double Y) end)
    {
        double length = Dist(start.X, start.Y, end.X, end.Y);
        if (length < 240) return null;
        var d = Unit(end.X - start.X, end.Y - start.Y);
        bool Floor(double x, double y) => plan.ZoneAt(x, y) == zone && !plan.Steep(zone, x, y);
        if (!Floor(start.X, start.Y) || !Floor(end.X, end.Y)) return null;
        foreach (double bow in new[] { 0, 0.24, -0.24, 0.44, -0.44, 0.64, -0.64 })
        {
            double offset = bow * length;
            if (Math.Abs(offset) > 720) continue;
            var control = ((start.X + end.X) / 2 - d.Y * offset, (start.Y + end.Y) / 2 + d.X * offset);
            int steps = (int)Math.Ceiling(length * (1 + 0.5 * Math.Abs(bow)) / 56);
            List<(double X, double Y)> points = [start];
            for (int k = 1; k <= steps; k++)
            {
                var next = Bend(start, control, end, k / (double)steps);
                var prev = points[^1];
                var axis = Unit(next.X - prev.X, next.Y - prev.Y);
                double dx = -axis.Y * 32, dy = axis.X * 32;
                bool Clear()
                {
                    for (int j = 1; j <= 3; j++)
                    {
                        double x = prev.X + (next.X - prev.X) * j / 3, y = prev.Y + (next.Y - prev.Y) * j / 3;
                        if (!Floor(x, y) || !Floor(x - dx, y - dy) || !Floor(x + dx, y + dy)) return false;
                    }
                    return true;
                }
                if (!Clear()) break;
                points.Add(next);
            }
            if (points.Count == steps + 1) return points;
        }
        return null;
    }

    /// <summary>How much wider a trodden path is laid than the half width drawn for it (46-62, which made paths narrower
    /// than a cell of the sheet, so they were laid as a zigzag of single faces that met only at their corners), and the
    /// narrowest it is laid (half its width, a cell and a quarter of the sheet): a path the sheet's lines follow along
    /// both edges, about as wide as the game's own (Dry Canyon's 120-240, Magic Crafters' about 230).</summary>
    internal const double TrailScale = 1.75, TrailHalfLeast = 80;
    /// <summary>A room without paths has a plaza at its meeting place this often, when it is at least this big.</summary>
    internal const double PlazaRoom = 520, PlazaChance = 0.55;

    /// <summary>A point of a gentle bend from <paramref name="a"/> to <paramref name="b"/> about <paramref name="c"/>.</summary>
    private static (double X, double Y) Bend((double X, double Y) a, (double X, double Y) c, (double X, double Y) b, double t)
    {
        double s = 1 - t;
        return (s * s * a.X + 2 * s * t * c.X + t * t * b.X, s * s * a.Y + 2 * s * t * c.Y + t * t * b.Y);
    }

    /// <summary>The tops of the level's climbs, for Random objects' rewards: every ledge, glide ledge, lookout, terrace,
    /// islet or rise that stands half a jump or more over its room's floor and has no higher step of its own climb on it,
    /// the summits, and the nooks' middles.</summary>
    private static void TopSpots(PlannedLevel L)
    {
        var plan = L.Plan;
        var steps = plan.Zones.Where(z => z.Kind is "ledge" or "glide ledge" or "lookout" or "terrace" or "islet" or "rise" && z.Discs.Count > 0 && z.Liquid == null &&
            z.Area >= 0 && z.Area < L.Areas.Count && z.Z - L.Areas[z.Area].Z >= 50).ToList();
        foreach (var z in steps)
        {
            var (x, y, r) = z.Discs[^1];
            // A step with a higher one of the same climb standing on it is on the way up, not the top.
            if (steps.Any(o => o != z && o.Area == z.Area && o.Z > z.Z && Dist(o.Discs[^1].X, o.Discs[^1].Y, x, y) < r + o.Discs[^1].R)) continue;
            if (plan.ZoneAt(x, y) != z.Id) continue;
            L.Spots.Add(("top", x, y, z.Id, x, y, z.Area));
        }
        foreach (var (x, y, zone, _) in L.Landmarks) L.Spots.Add(("top", x, y, zone, x, y, zone >= 0 && zone < plan.Zones.Count ? plan.Zones[zone].Area : -1));
        foreach (var a in L.Areas.Where(a => a.Kind == "nook")) L.Spots.Add(("nook", a.X, a.Y, a.Zone.Id, a.X, a.Y, a.Id));
        // The side branches' dead ends, each rewarded (on the branch's own floor, in from its far side).
        foreach (var a in L.Areas.Where(IsBranch))
        {
            var (x, y) = BranchTip(L, a);
            if (plan.ZoneAt(x, y) is int z && z >= 0 && plan.Zones[z].Liquid == null) L.Spots.Add(("end", x, y, z, x, y, a.Id));
        }
    }
}
