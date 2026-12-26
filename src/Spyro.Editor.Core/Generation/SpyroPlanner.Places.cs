using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>A way between two of a level's parts as the layout laid it: its line, from inside the one to inside the other,
/// its half width, the shares of it that stay level at its ends, and the openings of places it comes to.</summary>
internal sealed record PlannedWay(IReadOnlyList<(double X, double Y)> Spine, double Half, double RampFrom, double RampTo)
{
    /// <summary>The opening of the place at its start and at its end (-1: a made room there).</summary>
    public int FromOpening { get; init; } = -1;
    public int ToOpening { get; init; } = -1;
    /// <summary>Where the way leaves the one part and comes to the other.</summary>
    public (double X, double Y) Out { get; init; }
    public (double X, double Y) In { get; init; }
    /// <summary>How far each place's floor reaches out past the middle of its opening.</summary>
    public double FrontOut { get; init; }
    public double FrontIn { get; init; }
    /// <summary>How much open ground lies each side of it between its ends.</summary>
    public double Swell { get; init; }
    public double Distance(double x, double y)
    {
        double best = double.MaxValue;
        for (int k = 0; k + 1 < Spine.Count; k++) best = Math.Min(best, SpyroPlanner.SegmentDistance(x, y, Spine[k].X, Spine[k].Y, Spine[k + 1].X, Spine[k + 1].Y));
        return best;
    }
}

/// <summary>Levels laid out from the games' own places (<see cref="RealPlace"/>): a made clearing Spyro starts in, a main way
/// through places and made rooms in turn, each place turned so one of its openings faces the way that comes to it, and side
/// parts off what openings and sides are left.</summary>
internal static partial class SpyroPlanner
{
    /// <summary>The places the next level is laid out from (null: none; set by the generator, as <see cref="RealHouses"/>).</summary>
    [ThreadStatic] internal static PlaceDeal? Deal;
    /// <summary>Land kept between two parts that are not joined, and between a way and a part it passes.</summary>
    private const double PlaceRidge = 420, WayRidge = 330;
    /// <summary>How far on past the seam with a place its way runs level.</summary>
    private const double WayLead = 130;

    /// <summary>Whether places stand joined to each other (<see cref="PlaceJoin"/>); off, each has made land round it.</summary>
    [ThreadStatic] internal static bool JoinOff;
    private static bool JoinPlaces => !JoinOff;

    private sealed class Slot { public RealPlace? Place; public double R; public string Kind = "clearing", Want = ""; }

    private static bool PlacesLayout(PlannedLevel L, int weight, LevelRandom rnd, PlaceDeal deal, int attempt)
    {
        bool debug = Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "places";
        _placeNo = debug ? [] : null;
        // Some of them stand joined, an opening of the one straight before an opening of the next (fewer the more plans failed).
        int dealt = deal.Places.Count, joins = Math.Max(0, (dealt * 2 + 1) / 3 - attempt / 12);
        if (JoinPlaces && joins > 0)
        {
            var dealtOut = deal;
            // (Of the ways they go together rather one with a place Spyro can arrive in: what he sees first should be the games' own.)
            for (int k = 0; k < (PlaceFirst.RuleOff ? 1 : 4); k++)
            {
                deal = new PlaceDeal(PlaceJoin.Runs(dealtOut, rnd, joins, 2600, L.Plan.Kind == EnclosureKind.Cliff));
                if (deal.Places.Any(p => PlaceStart.Of(p) is { } s && s.Score >= ArrivalScore && p.Openings.Count > 0)) break;
            }
        }
        var foot = new List<(double X, double Y)[]>();
        PlannedArea Add(Slot slot, double x, double y, double z, PlacedPlace? placed)
        {
            var a = Room(L, x, y, slot.R, z, slot.Kind);
            a.Want = slot.Want; a.Place = placed;
            if (placed != null)
            {
                a.Want = "cut"; a.R = placed.Place.Radius;
                a.Outline = [.. placed.PlainEdge.Select(p => (p.X - x, p.Y - y))]; a.Out = a.R;
                foot.Add(placed.PlainEdge);
            }
            else foot.Add(Round(x, y, slot.R * 1.06));
            return a;
        }
        // The main way: places with a way through them, a made room now and then between; the last place may be a dead end.
        // The grandest first: it is what Spyro sees as they come.
        var through = deal.Places.Where(p => Pairs(p).Any()).ToList();
        // (When nothing could be joined on after it, the next grandest: another every second layout.)
        if (through.Count > 1) { var grand = through.OrderByDescending(p => p.Faces.Count).ElementAt(attempt / 2 % through.Count); through.Remove(grand); through.Insert(0, grand); }
        var ends = deal.Places.Where(p => !Pairs(p).Any() && p.Openings.Count > 0).ToList();
        // (With enough of the games' own rooms no made ones between: they would be what Spyro sees most of.)
        int made = dealt >= 3 ? 0 : Math.Clamp(weight - dealt, 1, 3);
        // Spyro arrives in a place where one has room for it, as in the games (a dead end first: its one way out is the way on);
        // where none has, in a made clearing before the grandest.
        var arrivals = deal.Places.Select(p => (Place: p, Spot: PlaceStart.Of(p))).Where(p => p.Spot is { } s && s.Score >= ArrivalScore && p.Place.Openings.Count > 0)
            .OrderByDescending(p => p.Spot!.Value.Score + (ends.Contains(p.Place) ? 0.15 : 0) - (p.Place == through.FirstOrDefault() ? 0.1 : 0)).ToList();
        if (debug && attempt == 0) Console.Error.WriteLine("arrivals: " + string.Join(", ", deal.Places.Select(p => $"{p.Id} {(PlaceStart.Of(p) is { } s ? $"{s.Score:0.00}{(s.Opening < 0 ? " no way in view" : "")}" : "no room")}{(ends.Contains(p) ? " (dead end)" : "")}")));
        (RealPlace Place, PlaceStart.Spot Spot)? arrive = arrivals.Count == 0 || deal.Places.Count < 2 ? null : arrivals[attempt / 3 % arrivals.Count] is var (first, spot) ? (first, spot!.Value) : null;
        if (arrive != null) { through.Remove(arrive.Value.Place); ends.Remove(arrive.Value.Place); made = Math.Max(0, made - 1); }
        var main = new List<Slot>();
        Slot Clearing(double from, double to) => new() { R = Range(rnd, from, to) * _scale };
        for (int k = 0; k < through.Count; k++)
        {
            main.Add(new() { Place = through[k] });
            if (made > 1 && (k + 1 < through.Count ? rnd.Chance(0.3) : ends.Count == 0 || rnd.Chance(0.4)))
            {
                var room = Clearing(520, 800);
                if (room.R > 640 && !main.Any(m => m.Want != "") && rnd.Chance(0.6)) room.Want = rnd.Pick<string>([("mount", 2.0), ("mound", 2.0), ("lake", 1.0)]);
                main.Add(room); made--;
            }
        }
        if (ends.Count > 0) { main.Add(new() { Place = ends[0] }); ends.RemoveAt(0); }
        if (arrive == null && main.Count(m => m.Place == null) == 0 && made > 1) { main.Insert(Math.Min(1, main.Count), Clearing(520, 680)); made--; }
        PlannedArea start;
        if (arrive is { } into)
        {
            var home = new PlacedPlace { Place = into.Place, Mirror = rnd.Chance(0.5), Angle = Range(rnd, 0, 6.2832) };
            start = Add(new() { Place = into.Place }, 0, 0, 0, home);
            start.Z = home.FloorAt(0, 0);
            var at0 = home.At(into.Spot.At); var (fx, fy) = home.Way(into.Spot.Fx, into.Spot.Fy);
            L.StartAt = (at0.X, at0.Y); L.FacingAt = (at0.X + 800 * fx, at0.Y + 800 * fy);
            _outward = into.Spot.Opening;
        }
        else { start = Add(new() { R = Range(rnd, 360, 430) * _scale, Kind = "start" }, 0, 0, 0, null); L.StartAt = L.FacingAt = null; _outward = -1; }
        var at = start;
        foreach (var slot in main)
        {
            if (Attach(L, at, slot, rnd, foot, Add, 60) is { } next) { at = next; continue; }
            // (On from another part, the last one first, before it is left for the sides.)
            if (slot.Place != null && L.Areas.Count > 1)
            {
                PlannedArea? other = null;
                foreach (var a in L.Areas.Where(a => a != at && a.Id != 0).Reverse().ToList()) if ((other = Attach(L, a, slot, rnd, foot, Add, 24)) != null) break;
                if (other != null) { at = other; continue; }
            }
            // It fits nowhere on from here: a place is tried again off the way, below.
            if (slot.Place != null) ends.Add(slot.Place);
        }
        // Off the way: the places left, then made rooms and nooks at openings and sides still free.
        foreach (var place in ends)
        {
            var from = L.Areas.OrderBy(_ => rnd.NextDouble()).ToList();
            foreach (var a in from) if (Attach(L, a, new() { Place = place }, rnd, foot, Add, 14) != null) break;
        }
        for (int k = 0; k < made; k++)
        {
            var from = L.Areas.OrderBy(a => (a.Place != null ? 0 : 1) + rnd.NextDouble()).ToList();
            var slot = rnd.Chance(0.5) ? Clearing(420, 640) : new Slot { R = Range(rnd, 300, 380), Kind = "nook" };
            foreach (var a in from) if (Attach(L, a, slot, rnd, foot, Add, 10) != null) { if (slot.Kind == "nook") L.Count("hidden nook"); break; }
        }
        if (debug) Console.Error.WriteLine($"layout {attempt}: {L.Areas.Count(a => a.Place != null)} of {deal.Places.Count} places, {L.Areas.Count} parts; {string.Join(", ", _placeNo!.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"))}");
        // (Every place dealt has its spot, or another layout is tried; only later ones may leave some out.)
        int stood = L.Areas.Count(a => a.Place != null);
        return L.Areas.Count >= (dealt > deal.Places.Count ? 2 : 3) && stood >= Math.Max(Math.Max(1, (deal.Places.Count + 1) / 2), deal.Places.Count - attempt / 8);
    }

    /// <summary>The least a place must show of itself for Spyro to arrive in it (<see cref="PlaceStart.Spot.Score"/>).</summary>
    private const double ArrivalScore = 0.42;
    /// <summary>The opening of the place Spyro arrives in that he looks towards: the way on leaves by it, where it can.</summary>
    [ThreadStatic] private static int _outward;

    /// <summary>Lab: why places found no spot (SPYRO_RANDOM_LEVEL_DEBUG=places).</summary>
    [ThreadStatic] private static Dictionary<string, int>? _placeNo;
    private static void No(Slot slot, string why)
    {
        if (_placeNo == null || slot.Place == null) return;
        string key = slot.Place.Id + ": " + why; _placeNo[key] = _placeNo.GetValueOrDefault(key) + 1;
    }

    /// <summary>The ways through a place: pairs of openings Spyro gets between.</summary>
    private static IEnumerable<(int A, int B)> Pairs(RealPlace p)
    {
        for (int a = 0; a < p.Openings.Count; a++) for (int b = 0; b < p.Openings.Count; b++) if (a != b && p.Through[a][b]) yield return (a, b);
    }

    private static (double X, double Y)[] Round(double x, double y, double r) => [.. Enumerable.Range(0, 16).Select(k => (x + r * Cos(k * 0.3926991), y + r * Sin(k * 0.3926991)))];

    /// <summary>Stands a part on from another: out of one of its openings (or a side of a made room), along a way that bends, to
    /// one of its own openings, clear of everything there is; null when it fits nowhere.</summary>
    private static PlannedArea? Attach(PlannedLevel L, PlannedArea from, Slot slot, LevelRandom rnd, List<(double X, double Y)[]> foot,
        Func<Slot, double, double, double, PlacedPlace?, PlannedArea> add, int tries)
    {
        var taken = from.Place?.Used.Select(u => u.Opening).ToHashSet() ?? [];
        var free = from.Place == null ? [] : Enumerable.Range(0, from.Place.Place.Openings.Count)
            .Where(o => !taken.Contains(o) && (taken.Count == 0 || taken.All(t => from.Place.Place.Through[t][o]))).ToList();
        if (from.Place != null && free.Count == 0) { No(slot, "no opening left"); return null; }
        for (int t = 0; t < tries; t++)
        {
            double ex, ey, dx, dy, ez, lead, half = Range(rnd, Tune.PathFrom, Tune.PathTo);
            int open = -1;
            if (from.Place != null)
            {
                open = from.Id == 0 && taken.Count == 0 && _outward >= 0 && t < tries * 2 / 3 ? _outward : rnd.Pick(free);
                var o = from.Place.Opening(open);
                (ex, ey, dx, dy, ez) = (o.X, o.Y, o.Dx, o.Dy, o.Z);
                lead = Math.Max(0, o.Front) + PlacedPlace.Margin + WayLead; half = Math.Min(half, o.Half + 30);
            }
            else
            {
                if (FreeDirection(from, rnd, 0.35) is not { } d) { No(slot, "no free side"); return null; }
                (dx, dy, ez) = (d.X, d.Y, from.Z); ex = from.X + dx * from.R; ey = from.Y + dy * from.R; lead = 40;
            }
            // Where the way comes to the new part.
            int entry = -1; bool mirror = false; double lead1 = 40;
            if (slot.Place is { } place)
            {
                var ways = Pairs(place).Select(p => p.A).Distinct().ToList();
                entry = ways.Count > 0 ? rnd.Pick(ways) : rnd.Next(0, place.Openings.Count);
                mirror = rnd.Chance(0.5);
                lead1 = Math.Max(0, place.Openings[entry].Front) + PlacedPlace.Margin + WayLead; half = Math.Min(half, place.Openings[entry].Width / 2 + 30);
            }
            half = Math.Max(half, 90);
            // Open ground beside it, as the games have between their places (none when it only fits without).
            double swell = t < tries * 0.6 ? Range(rnd, 90, 230) : t < tries * 0.85 ? Range(rnd, 0, 90) : 0;
            double turn = Range(rnd, -1, 1); turn = turn * Math.Abs(turn) * 1.3;
            // Short: the next place is in sight from the last; from the start, straight on.
            bool arrival = from.Id == 0 && slot.Place != null && from.Taken.Count == 0;
            if (arrival) turn *= 0.25;
            double middle = arrival ? Range(rnd, 90, 200) : Range(rnd, 130, 340) + 140 * Math.Abs(turn);
            // (Longer the more often it did not fit: out of a big place's recess a short way does not clear its walls.)
            middle += (arrival ? 300 : 620) * Math.Max(0, t - tries / 4) / (double)tries;
            var (hx, hy) = Turn((dx, dy), turn);
            double p0x = ex + dx * lead, p0y = ey + dy * lead, p3x = p0x + (dx + hx) * middle / 2, p3y = p0y + (dy + hy) * middle / 2;
            double sx = p3x + hx * lead1, sy = p3y + hy * lead1;
            // (The climb is made between the level stretches; on the inside of a bend it is steeper than along the middle.)
            double run = Dist(p0x, p0y, p3x, p3y), climb = Climb(run + 60, 120) * Math.Clamp(1 - 1.6 * (half + 0.7 * swell) * Math.Abs(turn) / run, 0, 1), rise = Range(rnd, 0.35, 1) * climb * (rnd.Chance(from.Z > 200 ? 0.35 : 0.62) ? 1 : -1), z = ez + rise;
            double x, y; PlacedPlace? placed = null; (double X, double Y)[] shape;
            if (slot.Place != null)
            {
                var o = slot.Place.Openings[entry];
                // Its opening looks back along the way.
                double ox = mirror ? -o.Dx : o.Dx, angle = Math.Atan2(-hy, -hx) - Math.Atan2(o.Dy, ox);
                placed = new PlacedPlace { Place = slot.Place, Mirror = mirror, Angle = angle };
                var m = placed.Opening(entry);
                placed.X = Math.Round(sx - m.X); placed.Y = Math.Round(sy - m.Y); placed.Z = Math.Round(z - m.Z);
                x = placed.X; y = placed.Y; shape = placed.PlainEdge; z = placed.Z;
            }
            else { x = sx + hx * slot.R; y = sy + hy * slot.R; shape = Round(x, y, slot.R * 1.06); }
            // Clear of every other part, and of the ways.
            if (!Apart(L, foot, from.Id, shape)) { No(slot, "no room"); continue; }
            double inset0 = from.Place != null ? 40 : Math.Min(160, 0.45 * from.R), inset1 = placed != null ? 40 : Math.Min(160, 0.45 * slot.R);
            var spine = new List<(double X, double Y)> { (ex - dx * inset0, ey - dy * inset0) };
            for (int q = 0; q <= 8; q++)
            {
                double u = q / 8.0, v = 1 - u, c1x = p0x + dx * middle * 0.38, c1y = p0y + dy * middle * 0.38, c2x = p3x - hx * middle * 0.38, c2y = p3y - hy * middle * 0.38;
                spine.Add((v * v * v * p0x + 3 * v * v * u * c1x + 3 * v * u * u * c2x + u * u * u * p3x, v * v * v * p0y + 3 * v * v * u * c1y + 3 * v * u * u * c2y + u * u * u * p3y));
            }
            spine.Add((sx + hx * inset1, sy + hy * inset1));
            double length = 0; for (int k = 0; k + 1 < spine.Count; k++) length += Dist(spine[k].X, spine[k].Y, spine[k + 1].X, spine[k + 1].Y);
            var way = new PlannedWay(spine, half, (inset0 + lead) / length, 1 - (inset1 + lead1) / length) { FromOpening = open, ToOpening = entry, Out = (ex, ey), In = (sx, sy), Swell = swell,
                FrontOut = open < 0 ? 0 : Math.Max(0, from.Place!.Opening(open).Front), FrontIn = entry < 0 ? 0 : Math.Max(0, slot.Place!.Openings[entry].Front) };
            if (!Passes(L, foot, from, way, shape, placed != null)) { No(slot, "its way does not pass"); continue; }
            var a = add(slot, x, y, z, placed);
            // (Its floor's height at its middle.)
            if (placed != null) a.Z = placed.FloorAt(x, y);
            L.Joins.Add(new(from.Id, a.Id, "path") { Way = way });
            from.Taken.Add((dx, dy)); a.Taken.Add((-hx, -hy)); a.Depth = Math.Max(a.Depth, from.Depth + 1);
            from.Place?.Used.Add((open, [])); placed?.Used.Add((entry, []));
            return a;
        }
        return null;
    }

    private static bool Apart(PlannedLevel L, List<(double X, double Y)[]> foot, int from, (double X, double Y)[] shape)
    {
        double x0 = shape.Min(p => p.X), x1 = shape.Max(p => p.X), y0 = shape.Min(p => p.Y), y1 = shape.Max(p => p.Y);
        for (int k = 0; k < foot.Count; k++)
        {
            x0 = Math.Min(x0, foot[k].Min(p => p.X)); x1 = Math.Max(x1, foot[k].Max(p => p.X)); y0 = Math.Min(y0, foot[k].Min(p => p.Y)); y1 = Math.Max(y1, foot[k].Max(p => p.Y));
            double keep = k == from ? 300 : PlaceRidge;
            foreach (var p in shape) if (TerrainHull.Distance(foot[k], p.X, p.Y) < keep) return false;
            foreach (var p in foot[k]) if (TerrainHull.Distance(shape, p.X, p.Y) < keep) return false;
        }
        if (x1 - x0 > 8600 || y1 - y0 > 8600) return false;
        foreach (var j in L.Joins)
            if (j.Way is { } way)
                foreach (var s in Along(way)) if (TerrainHull.Distance(shape, s.X, s.Y) < way.Half + way.Swell + WayRidge) return false;
        return true;
    }

    /// <summary>Points along a way, 60 apart.</summary>
    private static IEnumerable<(double X, double Y)> Along(PlannedWay way)
    {
        for (int k = 0; k + 1 < way.Spine.Count; k++)
        {
            var (a, b) = (way.Spine[k], way.Spine[k + 1]);
            int n = Math.Max(1, (int)(Dist(a.X, a.Y, b.X, b.Y) / 60));
            for (int s = 0; s < n; s++) yield return (a.X + (b.X - a.X) * s / n, a.Y + (b.Y - a.Y) * s / n);
        }
        yield return way.Spine[^1];
    }

    private static bool Passes(PlannedLevel L, List<(double X, double Y)[]> foot, PlannedArea from, PlannedWay way, (double X, double Y)[] shape, bool place)
    {
        var along = Along(way).ToList(); int n = along.Count;
        for (int i = 0; i < n; i++)
        {
            var s = along[i];
            double wide = way.Half + (i > n * way.RampFrom && i < n * way.RampTo ? way.Swell : 0);
            for (int k = 0; k < foot.Count; k++)
                if (k != from.Id && TerrainHull.Distance(foot[k], s.X, s.Y) < wide + WayRidge) return false;
            // Past its own places' edges it keeps off their walls.
            if (from.Place != null && Dist(s.X, s.Y, way.Out.X, way.Out.Y) > 330 + way.FrontOut && TerrainHull.Distance(foot[from.Id], s.X, s.Y) < way.Half + 170) return false;
            if (place && Dist(s.X, s.Y, way.In.X, way.In.Y) > 330 + way.FrontIn && TerrainHull.Distance(shape, s.X, s.Y) < way.Half + 170) return false;
            foreach (var j in L.Joins)
            {
                if (j.Way is not { } other) continue;
                double d = other.Distance(s.X, s.Y);
                bool share = j.A == from.Id || j.B == from.Id;
                if (d < wide + other.Half + (share && Dist(s.X, s.Y, way.Out.X, way.Out.Y) < 420 ? 60 : WayRidge)) return false;
            }
        }
        return true;
    }

    /// <summary>Whether a disc (a side branch's room, a lobe) and the way to it from a room keep clear of the games' own places
    /// and of the ways to them.</summary>
    private static bool OffPlaces(PlannedLevel L, PlannedArea? from, double x, double y, double r)
    {
        if (!L.Areas.Any(a => a.Place != null)) return true;
        foreach (var a in L.Areas)
            if (a.Place != null)
            {
                if (a.Place.Sdf(x, y) < r + PlaceRidge) return false;
                if (from != null) for (int k = 1; k < 8; k++) if (a.Place.Sdf(from.X + (x - from.X) * k / 8.0, from.Y + (y - from.Y) * k / 8.0) < 150 + WayRidge) return false;
            }
        foreach (var j in L.Joins)
        {
            if (j.Way is not { } way) continue;
            if (way.Distance(x, y) < r + way.Half + way.Swell + 260) return false;
            if (from == null || Dist(from.X, from.Y, x, y) < from.R + r) continue;
            foreach (var s in Along(way))
                if (Dist(s.X, s.Y, from.X, from.Y) > from.R && SegmentDistance(s.X, s.Y, from.X, from.Y, x, y) < way.Half + 260) return false;
        }
        return true;
    }

    private static TerrainZone PlaceZone(TerrainPlan plan, PlannedArea a) => plan.Add(new TerrainZone
    {
        Kind = "cut", Place = a.Place, Z = a.Z, Z1 = a.Z, Area = a.Id, Priority = 40, Flat = true, Crisp = true, Wobble = 0, Blend = 0,
    });

    /// <summary>A way the layout laid, as zones: the way itself, and at each place's opening a level mouth as wide as the opening.</summary>
    private static void LayWay(PlannedLevel L, PlannedJoin j, bool castle, LevelRandom rnd)
    {
        var plan = L.Plan; var way = j.Way!;
        var p = L.Areas[j.A]; var a = L.Areas[j.B];
        double End(PlannedArea area, int opening) => opening < 0 ? area.Z : area.Place!.Opening(opening).Z;
        double z0 = End(p, way.FromOpening), z1 = End(a, way.ToOpening);
        var floor = JoinFloor(castle, p.Place == null ? p : a.Place == null ? a : L.Areas.FirstOrDefault(r => r.Place == null) ?? L.Areas[0]);
        var path = plan.Add(new TerrainZone { Kind = "path", Z = z0, Z1 = z1, Area = a.Id, Priority = 0, HalfWidth = way.Half, Wobble = 14, WobbleScale = 260, Floor = floor, RampFrom = way.RampFrom, RampTo = way.RampTo });
        path.Spine.AddRange(way.Spine);
        if (way.Swell > 0)
        {
            var beside = plan.Add(new TerrainZone { Kind = "path", Z = z0, Z1 = z1, Area = a.Id, Priority = -1, HalfWidth = way.Half, Swell = way.Swell, Wobble = 26, WobbleScale = 300, Floor = castle ? floor : SurfaceRole.Ground, RampFrom = way.RampFrom, RampTo = way.RampTo });
            beside.Spine.AddRange(way.Spine);
        }
        foreach (var (area, opening, s0, s1) in new[] { (p, way.FromOpening, way.Spine[0], way.Spine[1]), (a, way.ToOpening, way.Spine[^1], way.Spine[^2]) })
        {
            if (opening < 0) continue;
            var o = area.Place!.Opening(opening);
            var mouth = plan.Add(new TerrainZone { Kind = "path", Z = o.Z, Z1 = o.Z, Area = a.Id, Priority = 0, HalfWidth = Math.Clamp(o.Half, 80, 300), Wobble = 0, Floor = floor });
            // (Its round end stops where the way starts to climb, so the two never stand at different heights.)
            double along = Dist(s0.X, s0.Y, s1.X, s1.Y), level = Math.Max(20, along - mouth.HalfWidth) / Math.Max(1, along);
            mouth.Spine.Add(s0); mouth.Spine.Add((s0.X + (s1.X - s0.X) * level, s0.Y + (s1.Y - s0.Y) * level));
            int at = area.Place.Used.FindIndex(u => u.Opening == opening);
            area.Place.Used[at] = (opening, [path.Id, mouth.Id]);
        }
        // Walked in two stretches, as it bends.
        int n = way.Spine.Count - 1;
        for (int part = 0; part < 2; part++)
        {
            var from = way.Spine[n * part / 2]; var to = way.Spine[n * (part + 1) / 2];
            L.Links.Add(new LevelLink(p.Id, a.Id, Math.Abs(z1 - z0) < 6 ? "path" : "ramp", new((float)from.X, (float)from.Y, (float)path.FloorAt(from.X, from.Y)), new((float)to.X, (float)to.Y, (float)path.FloorAt(to.X, to.Y))));
        }
        L.Count(Math.Abs(z1 - z0) < 6 ? "path" : "ramp");
        for (int q = 2; q < way.Spine.Count - 2; q++) L.Gems.Add((way.Spine[q].X, way.Spine[q].Y, path.Id));
    }

    /// <summary>Each place's own spots: where ways come in, its middle, its corners off the way and the high floors in it;
    /// treasure lies along its floor.</summary>
    private static void PlaceSpots(PlannedLevel L)
    {
        foreach (var a in L.Areas)
        {
            if (a.Place is not { } place) continue;
            L.Spots.Add(("hub", a.X, a.Y, a.Zone.Id, a.X, a.Y, a.Id));
            foreach (var (opening, _) in place.Used)
            {
                var o = place.Opening(opening);
                L.Spots.Add(("mouth", o.X - 110 * o.Dx, o.Y - 110 * o.Dy, a.Zone.Id, a.X, a.Y, a.Id));
            }
            // Spread over its floor: the most open spots first for the middle ones, then its edges.
            var chosen = new List<Vector3f>();
            foreach (var (at, room) in place.Place.Floor.Where(f => f.Room is >= 56 and <= 110).OrderByDescending(f => f.At.Z > 60 ? 1 : 0).ThenByDescending(f => f.At.X * f.At.X + f.At.Y * f.At.Y))
            {
                if (chosen.Count >= 14) break;
                var w = place.At(at);
                if (chosen.Any(c => Dist(c.X, c.Y, w.X, w.Y) < 240)) continue;
                chosen.Add(w);
                L.Gems.Add((w.X, w.Y, a.Zone.Id));
                if (at.Z > 100) L.Spots.Add(("top", w.X, w.Y, a.Zone.Id, a.X, a.Y, a.Id));
                else if (Math.Sqrt(at.X * at.X + at.Y * at.Y) > 0.6 * place.Place.Radius) L.Spots.Add(("nook", w.X, w.Y, a.Zone.Id, a.X, a.Y, a.Id));
            }
        }
    }
}
