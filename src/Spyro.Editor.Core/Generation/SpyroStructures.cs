using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>What is built on the land rather than being land: the round towers with pointed roofs that stand at the
/// mouths of paths and round courtyards in the game's own levels.</summary>
internal static partial class SpyroStructures
{
    /// <summary>A round tower: <paramref name="sides"/> upright faces in bands, a cone roof wider than the wall. Its
    /// foot is sunk into the ground it stands on.</summary>
    public static IEnumerable<TerrainPiece> Tower(double cx, double cy, double foot, double top, double radius, double roof, int sides = 8)
    {
        var ring = new (double X, double Y)[sides];
        for (int k = 0; k < sides; k++)
        {
            double a = 2 * 3.14159265358979 * (k + 0.5) / sides;
            ring[k] = (SpyroPlanner.Cos(a), SpyroPlanner.Sin(a));
        }
        Vector3f P(int k, double r, double z) => new((float)Math.Round(cx + ring[k % sides].X * r), (float)Math.Round(cy + ring[k % sides].Y * r), (float)Math.Round(z));
        int bands = Math.Max(1, (int)Math.Round((top - foot) / 170));
        for (int b = 0; b < bands; b++)
        {
            double z0 = foot + (top - foot) * b / bands, z1 = foot + (top - foot) * (b + 1) / bands;
            double l0 = 0.25 + 0.5 * b / bands, l1 = 0.25 + 0.5 * (b + 1) / bands;
            for (int k = 0; k < sides; k++)
            {
                // Seen from outside the corners turn anticlockwise: top right is the earlier corner of the ring.
                double side = 0.82 + 0.18 * ring[k].X;
                var piece = TerrainMesher.Clean([P(k + 1, radius, z1), P(k, radius, z1), P(k, radius, z0), P(k + 1, radius, z0)], SurfaceRole.Brick,
                    [l1 * side, l1 * side, l0 * side, l0 * side], null, TerrainPlan.None, true);
                if (piece != null) yield return piece;
            }
        }
        var tip = new Vector3f((float)Math.Round(cx), (float)Math.Round(cy), (float)Math.Round(top + roof));
        for (int k = 0; k < sides; k++)
        {
            double side = 0.75 + 0.25 * ring[k].X;
            var piece = TerrainMesher.Clean([tip, P(k, radius * 1.22, top - 8), P(k + 1, radius * 1.22, top - 8)], SurfaceRole.Roof, [0.95 * side, 0.55 * side, 0.55 * side], null, TerrainPlan.None, true);
            if (piece != null) yield return piece with { Collides = false };
        }
    }

    /// <summary>The report's count of things lifted from the look's level.</summary>
    public const string OwnThings = "own";

    /// <summary>Most of the level's faces that may be things rather than land, and most textures those things may add.</summary>
    public const int PropFaces = 420, PropTextures = 8;

    /// <summary>What stands on the land: the look's own towers, trees, rocks and arches where its level was read
    /// (<paramref name="props"/>), else round towers built here. Tall ones stand either side of where paths leave rooms
    /// (round a castle's yards, at both ends); small ones on the banks and rims round the rooms and at the rooms' edges.</summary>
    /// <param name="look">The look's key (some looks grow no trees).</param>
    /// <param name="real">The games' own trees and rocks chosen for the level (<see cref="SceneryPalette"/>); null: made ones.</param>
    public static List<TerrainPiece> Build(PlannedLevel L, LevelStyle style, LevelRandom rnd, IReadOnlyList<LevelProp>? props = null, FeatureSet? features = null, string? look = null, SceneryPalette? real = null)
    {
        var plan = L.Plan; var pieces = new List<TerrainPiece>();
        bool castle = style == LevelStyle.Castle, free = plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky;
        var tall = props?.Where(p => p.Tall && p.Radius <= 320).ToList() ?? [];
        var small = props?.Where(p => !p.Tall && p.Radius <= 190).ToList() ?? [];
        var textures = new HashSet<int>();
        int faces = 0, towers = 0, things = 0;
        var placed = new List<(double X, double Y, double R)>();
        // Nothing stands at a doorway, behind it, or on the floor in front of it where Spyro comes back out.
        for (int k = 0; k < L.Doors.Count; k++)
        {
            var door = L.Doors[k];
            // (A platform's steps run out wider than a doorway on the bare ground.)
            double wide = L.Courts.TryGetValue(k, out var court) ? Math.Max(200, court.Cut!.Court!.Half + court.Cut.Court.Out - 20) : 200;
            for (double t = -door.Behind; t <= door.Front; t += 130)
                placed.Add((door.X - door.Dx * t, door.Y - door.Dy * t, Math.Abs(t) < 200 ? wide : 130));
        }
        // The games' own buildings are named as they stand ("house 2", "tower 3": a group the editor selects whole).
        var named = new Dictionary<string, int>(StringComparer.Ordinal);
        string Name(string what) => $"{what} {(named[what] = named.GetValueOrDefault(what) + 1)}";
        // Roofs, doors and windows on the houses, battlements and towers on the castle walls; nothing else stands there.
        // (Where the games' own buildings were stood on the houses' blocks, those.)
        pieces.AddRange(Buildings(L, style, rnd, features, placed, ref towers, real, Name));
        bool Room(double x, double y, double r) => placed.All(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) >= (p.R + r + 60) * (p.R + r + 60));
        // One of the games' own buildings at (x, y) on a layer's ground, turned to face (fx, fy) (null: any way), when its
        // faces fit the budget, it has room and the ground under it is not too steep: stood there, sunk a little.
        // A random of its own, so a level made without the games' buildings is the one it always was.
        var turns = new LevelRandom((long)Math.Round(L.Start.X) * 7919 + (long)Math.Round(L.Start.Y) * 104729 + L.Areas.Count);
        string? Real(SceneryPiece? piece, double x, double y, int layer, double sink, (double X, double Y)? face, string what, double clear = 0)
        {
            if (real == null || piece == null) return "no building of the look";
            if (real.BuildingFacesUsed + piece.Faces.Count > real.BuildingFaceBudget) return "no faces left";
            if (!Room(x, y, Math.Max(clear, piece.Radius * 0.9))) return "no room";
            // Never on a trodden path (as laid, or as first planned).
            if (layer >= 0 && plan.Decals.Concat(plan.KeepClear).Any(dl => dl.Sdf(x, y, plan.Noise) < piece.Trunk + 40)) return "no room";
            double angle = face is { } f ? Math.Atan2(f.Y - y, f.X - x) - (piece.Front ?? 0) : turns.NextDouble() * 6.2832;
            if (Under(plan, layer, piece, x, y, angle) is not { } ground) return "too steep";
            pieces.AddRange(PlaceReal(piece, x, y, ground, angle, sink, Name(what)));
            real.Used[piece.Id] = real.Used.GetValueOrDefault(piece.Id) + 1;
            real.BuildingFacesUsed += piece.Faces.Count;
            placed.Add((x, y, piece.Radius));
            return null;
        }
        // A prop is used only while the level has room for its faces and its textures.
        LevelProp? Pick(List<LevelProp> from)
        {
            var fits = from.Where(p => faces + p.Faces.Count <= PropFaces && textures.Union(p.Textures).Count() <= PropTextures).ToList();
            return fits.Count == 0 ? null : rnd.Pick(fits);
        }
        void Use(LevelProp prop, double x, double y, double ground, double sink)
        {
            pieces.AddRange(LevelProps.Place(prop, x, y, ground, Range(rnd, 0, 6.2832), sink));
            faces += prop.Faces.Count; textures.UnionWith(prop.Textures); placed.Add((x, y, prop.Radius)); things++;
        }
        // How far below the wall's top the lowest floor under a piece's foot lies (null: the wall is under all of it).
        double? Down(SceneryPiece piece, double x, double y)
        {
            double top = double.MaxValue, low = double.MaxValue;
            for (int k = 0; k < 12; k++)
            {
                double px = x + SpyroPlanner.Cos(k * 0.5236) * piece.Trunk, py = y + SpyroPlanner.Sin(k * 0.5236) * piece.Trunk; int on = plan.Classify(px, py);
                top = Math.Min(top, plan.Height(TerrainPlan.Enclosure, px, py));
                if (on >= 0) low = Math.Min(low, plan.Height(on, px, py)); else if (on == TerrainPlan.Fill) low = Math.Min(low, plan.Base(px, py));
            }
            return low == double.MaxValue || low > top - 30 ? null : top - low;
        }
        void Stand(double x, double y, double height, (double X, double Y) mouth)
        {
            // Do not bury a tower (or the generated substitute) in the mountain enclosing a route.
            // Landmarks can still stand on the deliberately level summits and in the rooms.
            if (TrueSpyro.On && !castle && style == LevelStyle.Mountain || plan.Land(x, y) < 70) return;
            double ground = plan.Height(TerrainPlan.Enclosure, x, y), floor = plan.Base(x, y);
            // One of the games' towers (its front to the path), else the look's own, else a round tower. Where the bank
            // is too steep for it there, a little further up it, where it levels out.
            string? why = real == null ? null : "no building of the look";
            if (real?.Towers.Count > 0)
            {
                // The level's own tower mostly (a game repeats its towers), now and then another of its set; the one with
                // fewest faces when the level's buildings are near their budget.
                var tower = turns.Chance(0.7) ? real.Towers[0] : real.Towers[turns.Next(real.Towers.Count)];
                if (real.BuildingFacesUsed + tower.Faces.Count > real.BuildingFaceBudget) tower = real.Towers.MinBy(t => t.Faces.Count)!;
                double ox = x - mouth.X, oy = y - mouth.Y, ol = Math.Max(1, Math.Sqrt(ox * ox + oy * oy));
                // (Since 2026-12-22: a wall's top is narrower than a tower's foot, and a tower on it hung half over the yard. As in
                // the games it stands on the yard's floor and the wall runs into it, where its top still rises over the wall.)
                bool inWall = LevelPaint.On && plan.Kind == EnclosureKind.Cliff;
                if (inWall && Down(tower, x, y) is { } first && tower.Height < first + 90)
                    tower = real.Towers.Where(t => real.BuildingFacesUsed + t.Faces.Count <= real.BuildingFaceBudget && t.Height >= (Down(t, x, y) ?? 0) + 90).OrderBy(t => t.Trunk).ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault() ?? tower;
                for (int k = 0; k < 3; k++)
                {
                    double tx = x + ox / ol * 90 * k, ty = y + oy / ol * 90 * k, sink = 40;
                    if (k > 0 && plan.Land(tx, ty) < 70) break;
                    if (inWall && Down(tower, tx, ty) is { } down)
                    {
                        if (tower.Height < down + 90) { why = "no building of the look tall enough for the wall"; break; }
                        sink = down + 20;
                    }
                    if ((why = Real(tower, tx, ty, TerrainPlan.Enclosure, sink, mouth, "tower")) == null) { towers++; return; }
                    if (why is not ("too steep" or "no room")) break;
                }
            }
            if (TrueSpyro.On && !castle && !StableBank(plan, x, y)) return;
            if (Pick(tall) is { } prop && Room(x, y, prop.Radius)) { Use(prop, x, y, ground, 50); return; }
            if (!Room(x, y, 110) || tall.Count > 0 && rnd.Chance(0.5)) return;
            if (why != null) real!.MadeOne("tower", why);
            placed.Add((x, y, 110)); towers++;
            pieces.AddRange(Tower(x, y, ground - 60, Math.Max(ground + 150, floor + height), castle ? 112 : 100, castle ? 150 : 200));
        }
        // Landmarks first: on a hilltop, a mound or an island that asked for one, the look's own tall thing where it has
        // one that fits there, else a round tower.
        foreach (var mark in L.Landmarks)
        {
            double ground = plan.Height(mark.Zone, mark.X, mark.Y);
            // One of the games' landmarks (a tower, a temple, a keep, a great statue) that fits the high place.
            string? why = real == null ? null : real.Landmarks.Count + real.Towers.Count == 0 ? "no building of the look" : "too big for the place";
            if (real?.Landmarks.Concat(real.Towers).FirstOrDefault(p => p.Radius <= mark.Room - 60) is { } landmark)
                if ((why = Real(landmark, mark.X, mark.Y, mark.Zone, 20, null, "landmark")) == null) { L.Count("landmark"); continue; }
            var fitting = tall.Where(p => p.Radius <= mark.Room - 95).ToList();
            if (Pick(fitting) is { } prop && Room(mark.X, mark.Y, prop.Radius)) { Use(prop, mark.X, mark.Y, ground, 20); continue; }
            if (mark.Room < 190 || style == LevelStyle.Caverns || !Room(mark.X, mark.Y, 100)) continue;
            if (why != null) real!.MadeOne("landmark", why);
            placed.Add((mark.X, mark.Y, 100)); towers++;
            pieces.AddRange(Tower(mark.X, mark.Y, ground - 20, ground + Range(rnd, 300, 430), Math.Min(104, mark.Room - 96), castle ? 150 : 200));
        }
        // Every level of the game has a centrepiece seen from afar that the way leads towards (Stone Hill's tower, Dark
        // Hollow's castle, Artisans' keep). Where the plan asked for none, the deepest big room gets one at its back,
        // against its edge and away from its ways in: the look's own tallest thing that fits, else a keep of towers.
        if (L.Landmarks.Count == 0 && L.Cuts.Count == 0 && style != LevelStyle.Caverns) Centrepiece();
        // Spyro starts looking at the centrepiece when it stands near the way he faces (within 65 degrees) and in view.
        void Face(double x, double y)
        {
            if (!TrueSpyro.On || L.FacingAt != null || !InView(L, x, y, plan.Height(plan.ZoneAt(x, y) is int z and >= 0 ? z : L.StartZone, x, y) + 320)) return;
            double fx = L.Facing.X - L.Start.X, fy = L.Facing.Y - L.Start.Y, tx = x - L.Start.X, ty = y - L.Start.Y;
            double fl = Math.Sqrt(fx * fx + fy * fy), tl = Math.Sqrt(tx * tx + ty * ty);
            if (fl > 1 && tl > 1 && (fx * tx + fy * ty) / (fl * tl) >= 0.42) L.Facing = (x, y);
        }
        void Centrepiece()
        {
            var rooms = L.Areas.Where(a => a.Kind is "clearing" or "start" && a.Zone.Kind == "room" && a.Zone.Roof <= 0 && a.R >= 440)
                .OrderByDescending(a => a.Depth).ThenByDescending(a => a.R).Take(3).ToList();
            // (Since 2026-11-28 one Spyro sees from where he starts, if any is: the games put the thing the level is
            // known by in view at its start. Of the rooms in view, the deepest.)
            bool view = TrueSpyro.On;
            if (view)
                rooms = [.. L.Areas.Where(a => a.Kind is "clearing" or "start" && a.Zone.Kind == "room" && a.Zone.Roof <= 0 && a.R >= 440)
                    .OrderByDescending(a => InView(L, a.X, a.Y, plan.Height(a.Zone.Id, a.X, a.Y) + 320) ? 1 : 0).ThenByDescending(a => a.Depth).ThenByDescending(a => a.R).Take(3)];
            foreach (var a in rooms)
                for (int k = 0; k < (view ? 32 : 16); k++)
                {
                    // (In view: the first time round only spots Spyro sees from the start, then any.)
                    bool seen = view && k < 16;
                    var (dx, dy) = (SpyroPlanner.Cos(6.2832 * (k % 16) / 16), SpyroPlanner.Sin(6.2832 * (k % 16) / 16));
                    // Away from every way in and out of the room.
                    if (a.Taken.Any(t => t.X * dx + t.Y * dy > 0.35)) continue;
                    double at = a.R * 0.72, x = a.X + dx * at, y = a.Y + dy * at;
                    int zone = plan.ZoneAt(x, y);
                    if (zone != a.Zone.Id) continue;
                    double floor = plan.Height(zone, x, y);
                    if (seen && !InView(L, x, y, floor + 320)) continue;
                    // One of the games' landmarks, its front to the room's middle.
                    if (real?.Landmarks.Concat(real.Towers).FirstOrDefault(p => p.Radius <= a.R * 0.38) is { } landmark
                        && !plan.Zones.Any(z => z.Kind != "room" && z.Sdf(x, y, plan.Noise) < landmark.Radius + 80) && !SpyroPlanner.OnWay(L, a, x, y, landmark.Radius + 140)
                        && Real(landmark, x, y, zone, 20, (a.X, a.Y), "centrepiece") == null)
                    {
                        L.Count("centrepiece"); L.Spots.Add(("landmark", x, y, zone, x, y, a.Id)); Face(x, y); return;
                    }
                    var fitting = tall.Where(p => p.Radius <= a.R * 0.3 && p.Radius >= 90 && p.Height >= 380).OrderByDescending(p => p.Height).ToList();
                    if (fitting.Count > 0 && Pick(fitting.Take(2).ToList()) is { } prop && Room(x, y, prop.Radius))
                    {
                        if (plan.Zones.Any(z => z.Kind != "room" && z.Sdf(x, y, plan.Noise) < prop.Radius + 80) || SpyroPlanner.OnWay(L, a, x, y, prop.Radius + 140)) continue;
                        Use(prop, x, y, floor, 20); L.Count("centrepiece"); L.Spots.Add(("landmark", x, y, zone, x, y, a.Id)); Face(x, y); return;
                    }
                    // A keep: a tall tower with three lower ones round it.
                    double keep = 210;
                    if (!Room(x, y, keep) || plan.Zones.Any(z => z.Kind != "room" && z.Sdf(x, y, plan.Noise) < keep + 80) || SpyroPlanner.OnWay(L, a, x, y, keep + 140)) continue;
                    real?.MadeOne("landmark", real.Landmarks.Count == 0 ? "no building of the look" : "too big for the place");
                    pieces.AddRange(Tower(x, y, floor - 30, floor + Range(rnd, 420, 520), 112, castle ? 160 : 210));
                    double turn = Range(rnd, 0, 6.2832);
                    for (int n = 0; n < 3; n++)
                    {
                        double ang = turn + 6.2832 * n / 3;
                        pieces.AddRange(Tower(x + SpyroPlanner.Cos(ang) * 150, y + SpyroPlanner.Sin(ang) * 150, floor - 30, floor + Range(rnd, 250, 320), 64, castle ? 110 : 150, 6));
                    }
                    placed.Add((x, y, keep)); towers += 4; L.Count("centrepiece"); L.Spots.Add(("landmark", x, y, zone, x, y, a.Id)); Face(x, y); return;
                }
        }
        if (!free && style is not (LevelStyle.Canyon or LevelStyle.Caverns))
            foreach (var zone in plan.Zones)
            {
                if (zone.Kind != "path" || zone.Roof > 0) continue;
                int count = 0;
                foreach (bool end in new[] { false, true })
                {
                    if (!castle && count > 0) break;
                    if (!castle && !rnd.Chance(0.7)) continue;
                    var s = zone.Spine;
                    for (int k = 1; k < s.Count; k++)
                    {
                        int i = end ? s.Count - 1 - k : k, before = end ? i + 1 : i - 1;
                        if (plan.Zones.Any(z => z.Kind == "room" && z.Sdf(s[i].X, s[i].Y, plan.Noise) < 0)) continue;
                        double tx = s[i].X - s[before].X, ty = s[i].Y - s[before].Y, tl = Math.Sqrt(tx * tx + ty * ty);
                        if (tl <= 0) break;
                        double off = zone.HalfWidth + (castle ? 150 : 170), height = plan.Rise + Range(rnd, 110, 200);
                        Stand(s[i].X - ty / tl * off, s[i].Y + tx / tl * off, height, (s[i].X, s[i].Y));
                        Stand(s[i].X + ty / tl * off, s[i].Y - tx / tl * off, height, (s[i].X, s[i].Y));
                        count++;
                        break;
                    }
                }
            }
        // Small things: round each room, on the land behind its edge (banks and rims; none where the land ends in
        // water or air) and just inside it.
        if (small.Count > 0)
            foreach (var a in L.Areas)
            {
                int want = rnd.Next(2, 5);
                for (int k = 0; k < want; k++)
                {
                    if (Pick(small) is not { } prop) break;
                    double angle = Range(rnd, 0, 6.2832), dx = SpyroPlanner.Cos(angle), dy = SpyroPlanner.Sin(angle);
                    bool inside = free || rnd.Chance(0.35);
                    double target = inside ? -(prop.Radius + 70) : plan.Kind is EnclosureKind.Cliff ? plan.CapWidth * 0.5 : plan.BankWidth + 50;
                    // Out from the room's middle to where the land is that far inside (or outside) its edge.
                    double at = -1;
                    for (double t = a.R * 0.3; t < a.R * 2.2; t += 16)
                    {
                        double land = plan.Land(a.X + dx * t, a.Y + dy * t);
                        if (inside ? land > target : land >= target) { at = inside ? t - 16 : t; break; }
                    }
                    if (at < 0) continue;
                    double x = a.X + dx * at, y = a.Y + dy * at;
                    if (!Room(x, y, prop.Radius)) continue;
                    int zone = plan.ZoneAt(x, y);
                    if (inside)
                    {
                        // On a room's own floor, clear of paths, ledges and pools, and of where Spyro arrives.
                        if (zone < 0 || plan.Zones[zone].Kind != "room" || plan.Zones[zone].Roof > 0) continue;
                        if (plan.Zones.Any(z => z.Kind != "room" && z.Sdf(x, y, plan.Noise) < prop.Radius + 150)) continue;
                        if ((x - L.Start.X) * (x - L.Start.X) + (y - L.Start.Y) * (y - L.Start.Y) < 420 * 420) continue;
                        // Nor on the way from the room's middle to a room it runs on into.
                        if (SpyroPlanner.OnWay(L, a, x, y, prop.Radius + 110)) continue;
                        Use(prop, x, y, plan.Height(zone, x, y), 14);
                    }
                    else
                    {
                        if (zone >= 0 || plan.Land(x, y) <= 0) continue;
                        Use(prop, x, y, plan.Height(TerrainPlan.Enclosure, x, y), 30);
                    }
                }
            }
        // The games' arches, pillars and statues: a few just inside the rooms' edges, off the ways through them.
        if (real?.Small.Count > 0)
            foreach (var a in L.Areas.Where(a => a.Kind is "clearing" or "start" && a.Zone.Kind == "room" && a.Zone.Roof <= 0 && a.R >= 420 && a.Want != "cut"))
            {
                if (!turns.Chance(0.45)) continue;
                var thing = real.Small[turns.Next(real.Small.Count)];
                for (int k = 0; k < 6; k++)
                {
                    double angle = turns.NextDouble() * 6.2832, dx = SpyroPlanner.Cos(angle), dy = SpyroPlanner.Sin(angle);
                    double at = -1;
                    for (double t = a.R * 0.3; t < a.R * 1.6; t += 16)
                        if (plan.Land(a.X + dx * t, a.Y + dy * t) > -(thing.Radius + 90)) { at = t - 16; break; }
                    if (at < 0) continue;
                    double x = a.X + dx * at, y = a.Y + dy * at;
                    int zone = plan.ZoneAt(x, y);
                    if (zone != a.Zone.Id || plan.Zones.Any(z => z.Kind != "room" && z.Sdf(x, y, plan.Noise) < thing.Radius + 150)) continue;
                    if (plan.KeepClear.Any(d => d.Sdf(x, y, plan.Noise) < thing.Radius + 60)) continue;
                    if ((x - L.Start.X) * (x - L.Start.X) + (y - L.Start.Y) * (y - L.Start.Y) < 480 * 480 || SpyroPlanner.OnWay(L, a, x, y, thing.Radius + 130)) continue;
                    if (Real(thing, x, y, zone, 10, (a.X, a.Y), thing.Name, thing.Radius + 40) == null) { L.Count(thing.Name); break; }
                }
            }
        // Trees and rocks, made here: every look has them, whatever its own level has standing free.
        Scenery(L, style, look, rnd.Fork("scenery"), pieces, placed, real);
        if (towers > 0) L.Count("tower", towers);
        if (things > 0) L.Count(OwnThings, things);
        return pieces;
    }

    private static bool StableBank(TerrainPlan plan, double x, double y)
    {
        double z = plan.Height(TerrainPlan.Enclosure, x, y);
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4, px = x + 110 * SpyroPlanner.Cos(a), py = y + 110 * SpyroPlanner.Sin(a);
            if (plan.Land(px, py) < 0 || Math.Abs(plan.Height(TerrainPlan.Enclosure, px, py) - z) > 42) return false;
        }
        return true;
    }

    private static double Range(LevelRandom rnd, double a, double b) => a + (b - a) * rnd.NextDouble();

    /// <summary>Whether Spyro, where he starts (his camera's eye, 190 over his floor), sees the point (x, y, z): no land of
    /// the plan rises over the line between them.</summary>
    internal static bool InView(PlannedLevel L, double x, double y, double z)
    {
        var plan = L.Plan;
        double sx = L.Start.X, sy = L.Start.Y, sz = plan.Height(L.StartZone, sx, sy) + 190;
        double dist = Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
        int steps = Math.Max(2, (int)(dist / 48));
        for (int k = 2; k < steps - 1; k++)
        {
            double t = k / (double)steps, px = sx + (x - sx) * t, py = sy + (y - sy) * t;
            int layer = plan.Classify(px, py);
            if (layer == TerrainPlan.None) continue;
            if (plan.Height(layer, px, py) > sz + (z - sz) * t) return false;
        }
        return true;
    }

    /// <summary>Where a piece's foot goes on a layer's ground at (x, y), turned by <paramref name="angle"/>: the lowest ground
    /// under its footprint (the rest of it sinks into the higher ground, as the games' own buildings sit into their
    /// slopes), or null where the ground under it rises too much for that (more than a fifth of its height, or 90).</summary>
    private static double? Under(TerrainPlan plan, int layer, SceneryPiece piece, double x, double y, double angle)
    {
        double c = SpyroPlanner.Cos(angle), s = SpyroPlanner.Sin(angle), lo = double.MaxValue, hi = double.MinValue;
        // Under its foot (what stands on the ground), not under what overhangs.
        double depth = Math.Max(24, Math.Min(piece.HalfDepth > 0 ? piece.HalfDepth : piece.Trunk, piece.Trunk) * 0.9), width = Math.Max(24, Math.Min(piece.HalfWidth > 0 ? piece.HalfWidth : piece.Trunk, piece.Trunk) * 0.9);
        for (int k = -1; k < 8; k++)
        {
            double u = k < 0 ? 0 : SpyroPlanner.Cos(k * 0.7854) * depth, v = k < 0 ? 0 : SpyroPlanner.Sin(k * 0.7854) * width;
            double z = plan.Height(layer, x + u * c - v * s, y + u * s + v * c);
            lo = Math.Min(lo, z); hi = Math.Max(hi, z);
        }
        // A tower or a keep on a bank's slope sinks into it on its uphill side (a third of it at most); anything else
        // stands on fairly level ground.
        double most = piece.Kind is SceneryKind.Tower or SceneryKind.Castle ? Math.Clamp(0.2 * piece.Height, 38, 90) : Math.Min(90, Math.Max(30, 0.2 * piece.Height));
        return hi - lo > most ? null : lo;
    }
}
