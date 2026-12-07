namespace Spyro.Editor.Core.Generation;

/// <summary>The games' own buildings where the plan built houses (<see cref="SceneryPalette.Houses"/>): each house's
/// block is laid flat at its room's floor and the building stands on it, its front (where its level had its open floor:
/// its door, as a rule) to the room's middle, its back where the block's back was; the block takes the building's
/// footprint where that is bigger, if the room has the floor for it. Where none fits, the house stays the made one.</summary>
internal static partial class SpyroPlanner
{
    /// <summary>Most a building's footprint may grow its house's block by, each way (beyond that the room's layout would
    /// change too much: a smaller model, else the made house).</summary>
    private const double MostGrowth = 240;

    /// <summary>Whether the plan's houses were planned with the games' buildings in mind (<see cref="RealHouses"/>).</summary>
    [ThreadStatic] internal static bool RealHousesPlanned;

    internal static void StandRealBuildings(PlannedLevel L, SceneryPalette palette, LevelRandom rnd)
    {
        var plan = L.Plan;
        var start = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        // A village repeats its house: the first model mostly, now and then the second.
        var houses = plan.Zones.Where(z => z.Kind == "house" && z.Boxes.Count > 0).ToList();
        if (Debug) Console.Error.WriteLine($"buildings: {houses.Count} house blocks (planner misses {string.Join(" ", HouseMisses.Select(m => $"{m.Key} {m.Value}"))}); " + "buildings: houses " + string.Join(", ", palette.Houses.Select(p => $"{p.Id} {p.Kind} {p.HalfWidth:0}x{p.HalfDepth:0}")));
        int faces = 0;
        var misses = new Dictionary<string, int>(StringComparer.Ordinal);
        void Why(string why) => misses[why] = misses.GetValueOrDefault(why) + 1;
        foreach (var z in houses)
        {
            if (palette.Houses.Count == 0) { palette.MadeOne("house", "no building of the look"); continue; }
            // Planned a made house: none of the look's buildings found room there.
            if (RealHousesPlanned && !L.RealBuildings.ContainsKey(z.Id)) { palette.MadeOne("house", "no room for the look's buildings"); continue; }
            var a = L.Areas[z.Area];
            var b = z.Boxes[0];
            // The way out from the room's middle to the house (its back that way, its front to the middle).
            (double X, double Y) e = (b.Sin, -b.Cos);
            if (e.X * (b.X - a.X) + e.Y * (b.Y - a.Y) < 0) e = (-e.X, -e.Y);
            // The model its block was planned for first, then the others (the smaller of the set where it no longer fits).
            var order = palette.Houses.ToList();
            if (L.RealBuildings.TryGetValue(z.Id, out var planned) && order.FindIndex(p => p.Id == planned.Piece.Id) is int at and > 0)
            { order.RemoveAt(at); order.Insert(0, planned.Piece); }
            L.RealBuildings.Remove(z.Id);
            bool stood = false;
            foreach (var piece in order)
            {
                // The level's buildings share a budget of faces; the houses take at most three quarters of it.
                if (faces + piece.Faces.Count > palette.BuildingFaceBudget * 3 / 4) continue;
                double hl = Math.Max(b.HalfX, piece.HalfWidth + 10), hw = Math.Max(b.HalfY, piece.HalfDepth + 10);
                if (hl - b.HalfX > MostGrowth || hw - b.HalfY > MostGrowth) { Why("growth"); continue; }
                // Its back where the block's back was, else a little further in towards the room's middle (a bigger
                // building needs the room's wider part).
                double x = 0, y = 0;
                bool fits = false;
                foreach (double inward in new[] { 0.0, 70, 140, 210 })
                {
                    x = b.X + e.X * (b.HalfY - hw - inward); y = b.Y + e.Y * (b.HalfY - hw - inward);
                    if (Dist(x, y, a.X, a.Y) < 0.2 * a.R) break;
                    if (BuildingFits(L, a, z, x, y, hl, hw, b.Cos, b.Sin, start, Why)) { fits = true; break; }
                }
                if (!fits) continue;
                double floor = plan.Height(a.Zone.Id, x, y);
                // The front to the room's middle: the piece's front (its own coordinates) turned to face -e.
                double angle = Math.Atan2(-e.Y, -e.X) - (piece.Front ?? 0);
                // The gems laid round the old front go round the new one.
                double oldFront = b.HalfY + 120, newFront = hw + 120;
                for (int k = 0; k < L.Gems.Count; k++)
                {
                    var g = L.Gems[k];
                    if (Math.Abs(g.X - (b.X - e.X * oldFront)) < 1 && Math.Abs(g.Y - (b.Y - e.Y * oldFront)) < 1)
                        L.Gems[k] = (x - e.X * newFront, y - e.Y * newFront, g.Zone);
                }
                z.Boxes[0] = (x, y, hl, hw, b.Cos, b.Sin, b.Round);
                z.Z = z.Z1 = Math.Round(floor);
                z.Floor = a.Zone.Floor;
                L.RealBuildings[z.Id] = (piece, angle);
                faces += piece.Faces.Count;
                stood = true;
                break;
            }
            if (Debug) Console.Error.WriteLine($"buildings: house zone {z.Id} in room {a.Id} r {a.R:0} block {b.HalfX:0}x{b.HalfY:0}: {(stood ? "stood " + L.RealBuildings[z.Id].Piece.Id : "made")}; misses {string.Join(" ", misses.Select(m => $"{m.Key} {m.Value}"))}");
            misses.Clear();
            if (!stood) palette.MadeOne("house", order.All(p => faces + p.Faces.Count > palette.BuildingFaceBudget * 3 / 4) ? "no faces left" : "no room for the look's buildings");
        }
    }

    private static bool Debug => Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "buildings";

    /// <summary>Whether a house's block may be (x, y), half <paramref name="hl"/> along its front and
    /// <paramref name="hw"/> deep: every part of its footprint on its room's own floor with a margin to the edge, off the
    /// ways in and out, clear of everything else laid on the floor, of the start, of doorways and of the other houses and
    /// castle walls (tested along its footprint, not round it: a long house may stand beside a way in that a circle as
    /// wide would cross).</summary>
    internal static bool BuildingFits(PlannedLevel L, PlannedArea a, TerrainZone? self, double x, double y, double hl, double hw, double cos, double sin, (double X, double Y) start,
        Action<string> why)
    {
        var plan = L.Plan;
        int before = self?.Id ?? plan.Zones.Count;
        (double X, double Y) u = (cos, sin), v = (-sin, cos);
        var points = new List<(double X, double Y)>();
        foreach (double p in new[] { -1, -0.5, 0, 0.5, 1 })
            foreach (double q in new[] { -1, 0, 1 })
                points.Add((x + u.X * hl * p + v.X * hw * q, y + u.Y * hl * p + v.Y * hw * q));
        foreach (var (px, py) in points)
        {
            if (Dist(px, py, start.X, start.Y) < 380) { why("start"); return false; }
            if (!OffJoins(L, a, px, py, 40)) { why("joins"); return false; }
            if (Overlaps(L, before, px, py, 60)) { why("overlaps"); return false; }
            if (L.Areas.Any(o => o != a && RoomGap(o, px, py) < 80)) { why("rooms"); return false; }
            if (L.Doors.Any(door => Dist(door.X, door.Y, px, py) < 300)) { why("door"); return false; }
            int zone = plan.ZoneAt(px, py);
            if (RoomGap(a, px, py) > -24) { why("edge"); return false; }
            if (zone != a.Zone.Id && (self == null || zone != self.Id)) { why("floor"); return false; }
            foreach (var other in plan.Zones)
            {
                if (other == self || other.Kind == "room") continue;
                if (other.Kind == "house" && other.Boxes.Count > 0)
                {
                    // A lane between houses.
                    if (other.Sdf(px, py, plan.Noise) < 110) { why("house"); return false; }
                }
                else if (other.Kind == "rampart") { if (other.Sdf(px, py, plan.Noise) < 110) { why("wall"); return false; } }
                else if (other.Id > before && other.Sdf(px, py, plan.Noise) < 60) { why("later"); return false; }
            }
        }
        return true;
    }
}
