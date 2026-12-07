using Spyro.Editor.Core.Editing;

namespace Spyro.Editor.Core.Generation;

/// <summary>Lakes Spyro swims in (the owner's choice, 2026-11-16: random levels may swim, in both games), laid out as
/// Spyro 2's water levels have theirs (Idol Springs' pools, Summer Forest's pond, Aquaria Towers' lagoons): a wide lake at
/// a room's side, its near shore a gentle beach Spyro walks into and back out of, the far one running into the bank; under
/// the water a shelf of sand along the shore (as gentle as a ramp Spyro walks), then the bed falls away to a deep floor of
/// bare earth he dives to (<see cref="TerrainPlan.BedAt"/>). Now and then an islet stands in it, reached only by swimming,
/// with treasure on it; treasure lies on the deep floor too.
/// <para>Measured numbers: Spyro 2's dive needs deep water (its 22-unit pool: no dive; its 644-unit one, 40 editor units:
/// a dive) and Spyro the Dragon's swimming dives only where the bed lies at least 50 units under its swim floor
/// (<see cref="Exporting.NativeSwimming.DiveMinDepth"/>, 800 game units; the swim floor is 20 under the water), so a
/// lake's deep floor lies 130 to 185 units under the water; a floor no more than <see cref="TerrainMesher.SwimJumpOut"/>
/// over the water is one Spyro jumps out onto.</para>
/// <para>A lake's random numbers are its own (<see cref="_swim"/>, from the level's seed), so a level made without swimming
/// is the level it always was.</para></summary>
internal static partial class SpyroPlanner
{
    /// <summary>The swimming's own random numbers for this try at the level (null: no swimming).</summary>
    [ThreadStatic] private static LevelRandom? _swim;
    /// <summary>The smallest room a lake goes in, and how deep a lake's floor lies under its water.</summary>
    internal const double LakeRoom = 520, LakeDeepFrom = 130, LakeDeepTo = 185;
    /// <summary>How far below the room's floor a lake's water lies (its beach comes down to it).</summary>
    internal const double LakeBelow = 30;

    /// <summary>The rooms that get a lake: the biggest that can (open to the sky, no doorway, nothing else asked of them,
    /// not where Spyro starts), one or two by the level's size.</summary>
    private static HashSet<int> LakeRooms(PlannedLevel L, LevelRandom rnd)
    {
        var rooms = L.Areas.Where(a => a.Id != 0 && a.R >= LakeRoom && a.Kind != "overlook" && a.Kind != "nook" && a.Want == "" && a.Zone.Roof <= 0 &&
            !L.Doors.Any(d => d.Area == a.Id)).OrderByDescending(a => a.R).ThenBy(a => a.Id).ToList();
        int want = rooms.Count == 0 ? 0 : L.Areas.Count >= 9 ? 2 : L.Areas.Count >= 6 && rnd.Chance(0.5) ? 2 : 1;
        // The biggest first, the second among the next few.
        HashSet<int> chosen = [];
        if (want >= 1) chosen.Add(rooms[0].Id);
        if (want >= 2 && rooms.Count > 1) chosen.Add(rooms[1 + rnd.Next(Math.Min(3, rooms.Count - 1))].Id);
        return chosen;
    }

    /// <summary>A lake at a room's side (see the class): false when the room has no side it fits.</summary>
    private static bool Lake(PlannedLevel L, PlannedArea a, LevelRandom rnd)
    {
        var plan = L.Plan;
        if (a.R < LakeRoom || a.Zone.Roof > 0 || L.Doors.Any(d => d.Area == a.Id)) return LakeNo("room");
        if (FreeDirection(a, rnd, 0.3) is not { } d) return LakeNo("side");
        // Its far shore runs into the bank or the foot of the rock walls (on an island it stays on the island).
        double beyond = plan.Kind switch
        {
            EnclosureKind.Sea or EnclosureKind.Sky => 0,
            EnclosureKind.Cliff => Math.Max(0, plan.TrimDistance - 50),
            _ => Math.Min(220, plan.TrimDistance - 90),
        };
        // As big as the room's side takes: the biggest that fits of a few sizes, its far shore just past the floor's edge.
        double grow = Range(rnd, 0.95, 1.05), reach = beyond > 0 ? Range(rnd, 0.45, 0.8) * beyond : -Range(rnd, 60, 110);
        double r = 0; (double X, double Y) c = default;
        string? miss = null;
        foreach (double share in new[] { 0.56, 0.48, 0.41, 0.35 })
        {
            r = Math.Clamp(a.R * share * grow, 250, 560);
            double off = Math.Clamp(a.R + reach - r, 0.2 * a.R, 0.8 * a.R);
            c = (a.X + d.X * off, a.Y + d.Y * off);
            miss = LakeFits(L, a, c, r, d, Math.Max(beyond, 0));
            if (miss == null) break;
        }
        if (miss != null) return LakeNo(miss);
        (double X, double Y) side = (-d.Y, d.X);
        a.Taken.Add(d);
        var lake = plan.Add(new TerrainZone
        {
            Kind = "pond", Z = a.Z - LakeBelow, Z1 = a.Z - LakeBelow, Area = a.Id, Priority = a.Priority + 6, Blend = 0.45 * r, Wobble = 28, WobbleScale = 260,
            Crisp = true, Flat = true, Floor = SurfaceRole.Water, Liquid = AuthoredSurfaceKind.SwimWater,
            Depth = Math.Round(Range(rnd, LakeDeepFrom, LakeDeepTo)), Beach = 220,
        });
        double s = rnd.Chance(0.5) ? 1 : -1;
        lake.Discs.Add((c.X, c.Y, r));
        lake.Discs.Add((c.X + side.X * s * 0.5 * r, c.Y + side.Y * s * 0.5 * r, 0.68 * r));
        lake.Discs.Add((c.X - side.X * s * 0.35 * r + d.X * 0.3 * r, c.Y - side.Y * s * 0.35 * r + d.Y * 0.3 * r, 0.58 * r));
        L.Count("lake to swim in");
        // Swimming out from the beach and back: for the in-game route checks.
        (double X, double Y) shore = (c.X - d.X * (r + 140), c.Y - d.Y * (r + 140));
        L.Links.Add(new LevelLink(a.Id, a.Id, "swim", P(shore.X, shore.Y, a.Z), P(c.X, c.Y, lake.Z)));
        // An islet out in a big lake, a swim from the shore (no bridge), with treasure on it.
        (double X, double Y)? isle = null; double ir = 0;
        if (r >= 400 && rnd.Chance(0.55))
        {
            // Towards the far shore, leaving deep water between it and the beach.
            ir = Math.Clamp(0.26 * r, 110, 150);
            isle = (c.X + d.X * 0.42 * r - side.X * s * 0.1 * r, c.Y + d.Y * 0.42 * r - side.Y * s * 0.1 * r);
            var islet = plan.Add(new TerrainZone
            {
                Kind = "islet", Natural = true, Z = lake.Z + 24, Z1 = lake.Z + 24, Area = a.Id, Priority = a.Priority + 7, Blend = 0, Wobble = 10, WobbleScale = 200,
                Crisp = true, Floor = plan.Built && !TextureNature.RuleOff ? SurfaceRole.Ground : a.Zone.Floor, Beach = 120,
            });
            islet.Discs.Add((isle.Value.X, isle.Value.Y, ir));
            L.Spots.Add(("top", isle.Value.X, isle.Value.Y, islet.Id, isle.Value.X, isle.Value.Y, a.Id));
            for (int q = 0; q < 2; q++) { var e = Dir(Range(rnd, 0, 6.2832)); L.Gems.Add((isle.Value.X + e.X * ir * 0.35, isle.Value.Y + e.Y * ir * 0.35, islet.Id)); }
            L.Count("islet in a lake");
        }
        LakeFloor(L, a, lake, c, r, isle, ir, r >= 420 ? 3 : 2, rnd);
        a.Piece = a.Piece == "" ? "lake" : a.Piece;
        return true;
    }

    /// <summary>A lake's floor: how far in from its shores (and an islet's) its middle lies, which the bed's shelf and slope
    /// fit in, and up to <paramref name="want"/> places for treasure on the deep floor, well out from the shores, where
    /// only a dive reaches.</summary>
    private static void LakeFloor(PlannedLevel L, PlannedArea a, TerrainZone lake, (double X, double Y) c, double r, (double X, double Y)? isle, double ir, int want, LevelRandom rnd)
    {
        var plan = L.Plan;
        for (double gx = -1.6 * r; gx <= 1.6 * r; gx += 40)
            for (double gy = -1.6 * r; gy <= 1.6 * r; gy += 40)
            {
                double x = c.X + gx, y = c.Y + gy, inside = -lake.Sdf(x, y, plan.Noise);
                if (isle is { } i) inside = Math.Min(inside, Dist(x, y, i.X, i.Y) - ir);
                lake.Inner = Math.Max(lake.Inner, inside);
            }
        var (shelfWidth, dropWidth) = TerrainPlan.LakeProfile(lake);
        int under = 0;
        for (int tries = 0; tries < 70 && under < want; tries++)
        {
            var e = Dir(Range(rnd, 0, 6.2832));
            double f = Range(rnd, 0, 0.75 * r);
            double x = c.X + e.X * f, y = c.Y + e.Y * f;
            // On the deep floor at the slope's foot first (a swimmer keeps clear of the bed and rises with it, so treasure
            // part way up the slope is passed over), then part way down it.
            double down = tries < 30 ? 0.9 : 0.55;
            if (-lake.Sdf(x, y, plan.Noise) < shelfWidth + down * dropWidth) continue;
            if (isle is { } i && Dist(x, y, i.X, i.Y) < ir + shelfWidth + down * dropWidth) continue;
            if (L.Spots.Any(p => p.Kind == "underwater" && Dist(p.X, p.Y, x, y) < 220)) continue;
            L.Spots.Add(("underwater", x, y, lake.Id, x, y, a.Id));
            under++;
        }
    }

    /// <summary>A lagoon kind's lagoon (<see cref="LevelStyle.Lagoon"/>): the great middle room's water, swum in, a beach
    /// all round it and Spyro's start on a porch at the room's edge, an islet in it with treasure, treasure on its deep
    /// floor; the rooms round it climb away from it. Measured: Idol Springs, Sunny Beach and Summer Forest are 8 to 11%
    /// water, which a lagoon of about 0.6 of the middle room's radius makes.</summary>
    private static bool Lagoon(PlannedLevel L, PlannedArea a, LevelRandom rnd)
    {
        var plan = L.Plan;
        if (L.Doors.Any(d => d.Area == a.Id)) return LakeNo("lagoon: doorway");
        // Spyro starts on a porch at the room's edge; where no side has room for one, he starts inside the room's edge
        // across the lagoon from where it leans.
        bool porch = a.Id != 0 || StartPorch(L, a, rnd);
        // As big as the room holds clear of what already stands in it (the steps up to the rooms round it).
        double grow = Range(rnd, 0.95, 1.05), r = 0;
        (double X, double Y) c = (a.X, a.Y), start = L.StartAt ?? (a.X, a.Y);
        bool fits = false;
        foreach (double share in new[] { 0.58, 0.5, 0.43, 0.36 })
        {
            r = Math.Clamp(a.R * share * grow, 300, 680);
            for (int k = 0; k < 8 && !fits; k++)
            {
                var j = Dir(Range(rnd, 0, 6.2832));
                double shift = porch ? (k == 0 ? 0 : Range(rnd, 0.05, 0.2) * a.R) : 0.16 * a.R;
                c = (a.X + j.X * shift, a.Y + j.Y * shift);
                if (!porch) start = (a.X - j.X * 0.72 * a.R, a.Y - j.Y * 0.72 * a.R);
                fits = !Overlaps(L, plan.Zones.Count, c.X, c.Y, r + 60) && RoomGap(a, c.X, c.Y) + r < -120 && Dist(start.X, start.Y, c.X, c.Y) > r + 300 &&
                    (porch || RoomGap(a, start.X, start.Y) < -150 && !Overlaps(L, plan.Zones.Count, start.X, start.Y, 150));
            }
            if (fits) break;
        }
        if (fits && !porch) { L.StartAt = start; L.Start = start; }
        if (!fits) return LakeNo(porch ? "lagoon: porch" : "lagoon: inside");
        var lake = plan.Add(new TerrainZone
        {
            Kind = "pond", Z = a.Z - LakeBelow, Z1 = a.Z - LakeBelow, Area = a.Id, Priority = a.Priority + 6, Blend = 0.4 * r, Wobble = 34, WobbleScale = 300,
            Crisp = true, Flat = true, Floor = SurfaceRole.Water, Liquid = AuthoredSurfaceKind.SwimWater,
            Depth = Math.Round(Range(rnd, LakeDeepFrom + 10, LakeDeepTo)), Beach = 240,
        });
        lake.Discs.Add((c.X, c.Y, r));
        // Bays: two lobes off it, away from the start.
        var at = L.StartAt ?? (a.X, a.Y);
        for (int k = 0; k < 2; k++)
        {
            var e = Dir(Range(rnd, 0, 6.2832));
            if (e.X * (at.X - c.X) + e.Y * (at.Y - c.Y) > 0) e = (-e.X, -e.Y);
            lake.Discs.Add((c.X + e.X * 0.5 * r, c.Y + e.Y * 0.5 * r, Range(rnd, 0.45, 0.6) * r));
        }
        // The islet: off the middle, its treasure on top.
        double ir = Math.Clamp(0.22 * r, 110, 160);
        var t = Dir(Range(rnd, 0, 6.2832));
        (double X, double Y) isle = (c.X + t.X * 0.15 * r, c.Y + t.Y * 0.15 * r);
        var islet = plan.Add(new TerrainZone
        {
            Kind = "islet", Natural = true, Z = lake.Z + 24, Z1 = lake.Z + 24, Area = a.Id, Priority = a.Priority + 7, Blend = 0, Wobble = 10, WobbleScale = 200,
            Crisp = true, Floor = plan.Built && !TextureNature.RuleOff ? SurfaceRole.Ground : a.Zone.Floor, Beach = 120,
        });
        islet.Discs.Add((isle.X, isle.Y, ir));
        L.Spots.Add(("top", isle.X, isle.Y, islet.Id, isle.X, isle.Y, a.Id));
        for (int q = 0; q < 3; q++) { var e = Dir(Range(rnd, 0, 6.2832)); L.Gems.Add((isle.X + e.X * ir * 0.35, isle.Y + e.Y * ir * 0.35, islet.Id)); }
        L.Links.Add(new LevelLink(a.Id, a.Id, "swim", P(at.X, at.Y, a.Z), P(isle.X, isle.Y, lake.Z)));
        LakeFloor(L, a, lake, c, r, isle, ir, 5, rnd);
        L.Count("lagoon to swim in"); L.Count("islet in a lake");
        a.Piece = "lagoon";
        return true;
    }

    /// <summary>A sea to swim in (<see cref="TerrainPlan.SeaDepth"/>): treasure on its bed, out where it lies deep but is
    /// still drawn, round the islands, away from where Spyro starts.</summary>
    private static void SeaSpots(PlannedLevel L, LevelRandom rnd)
    {
        var plan = L.Plan;
        L.Count("sea to swim in");
        var (x0, y0, x1, y1) = plan.Bounds();
        var at = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        int want = Math.Clamp(L.Areas.Count / 2, 3, 6), made = 0;
        for (int tries = 0; tries < 600 && made < want; tries++)
        {
            double x = Range(rnd, x0, x1), y = Range(rnd, y0, y1), land = plan.Land(x, y);
            if (land < TerrainPlan.ShelfWidth + 0.6 * TerrainPlan.DropWidth || land > plan.SeaBedDrawn - 30) continue;
            if (Dist(x, y, at.X, at.Y) < 700 || L.Spots.Any(p => p.Kind == "underwater" && Dist(p.X, p.Y, x, y) < 520)) continue;
            // Clear of the bridges and stepping stones over it.
            if (plan.Zones.Any(z => z.Kind is "bridge" or "stone" && z.Sdf(x, y, plan.Noise) < 160)) continue;
            L.Spots.Add(("underwater", x, y, TerrainPlan.Sea, x, y, -1));
            made++;
        }
    }

    /// <summary>Lab: why lakes were not made (SPYRO_RANDOM_LEVEL_DEBUG=lake), by the check that stopped them.</summary>
    internal static readonly Dictionary<string, int> LakeMisses = [];
    private static bool LakeNo(string why)
    {
        if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "lake") lock (LakeMisses) LakeMisses[why] = LakeMisses.GetValueOrDefault(why) + 1;
        return false;
    }

    /// <summary>Why a lake of radius <paramref name="r"/> at <paramref name="c"/> does not fit room <paramref name="a"/> (null: it fits).</summary>
    private static string? LakeFits(PlannedLevel L, PlannedArea a, (double X, double Y) c, double r, (double X, double Y) d, double beyond)
    {
        var plan = L.Plan;
        var at = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        if (Dist(at.X, at.Y, c.X, c.Y) < 1.2 * r + 420) return "start";
        if (!OffJoins(L, a, c.X, c.Y, Math.Max(30, 1.1 * r - 170))) return "joins";
        if (Overlaps(L, plan.Zones.Count, c.X, c.Y, 1.1 * r + 40)) return "overlaps";
        if (L.Areas.Any(o => o != a && RoomGap(o, c.X, c.Y) < 1.2 * r + 160)) return "rooms";
        if (!DoorsDry(L, c.X, c.Y, 1.25 * r + 260)) return "doors";
        // The room's middle (where its ways meet) stays dry.
        if (Dist(c.X, c.Y, a.X, a.Y) < 1.02 * r + 50) return "middle";
        // All of it on the room's floor or just into its bank, and the near shore the room's own floor, with room for
        // its beach.
        for (int k = 0; k < 16; k++)
        {
            var e = Dir(6.2832 * k / 16);
            if (RoomGap(a, c.X + e.X * 1.12 * r, c.Y + e.Y * 1.12 * r) > beyond + 20) return "bank";
        }
        if (RoomGap(a, c.X - d.X * (r + 230), c.Y - d.Y * (r + 230)) > -40) return "shore";
        return null;
    }

    /// <summary>A level with swimming has a lake at least: the biggest rooms try, every way round. False: none fits.</summary>
    private static bool AnyLake(PlannedLevel L, LevelRandom rnd)
    {
        if (L.Plan.Zones.Any(z => z.IsLake)) return true;
        foreach (var a in L.Areas.Where(a => a.Id != 0 && a.R >= LakeRoom && a.Kind != "overlook" && a.Want != "cut").OrderByDescending(a => a.R).ThenBy(a => a.Id))
            if (Enumerable.Range(0, 10).Any(_ => Lake(L, a, rnd))) return true;
        L.Notes.Add("No room of this level had space for a lake to swim in; another seed or a larger size may.");
        return false;
    }
}
