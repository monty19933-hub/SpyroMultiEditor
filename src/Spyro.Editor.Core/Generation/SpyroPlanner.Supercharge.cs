namespace Spyro.Editor.Core.Generation;

/// <summary>Supercharge tracks, as the game lays them: a straight run of supercharge ground down from a room's edge to a
/// little room of its own (a "vault") where a metal chest waits that only a supercharged Spyro breaks. The track is off
/// the main route (a dead end, like a side branch), steep enough for Spyro to reach supercharge speed before its foot
/// and gentle enough to walk back up (<see cref="SuperchargeRules"/>), and long enough by the measured run-up with a
/// margin. Laid after the rest of the plan and before the side branches, from a random of their own: a level without a
/// track is the level it was.</summary>
internal static partial class SpyroPlanner
{
    /// <summary>How many supercharge tracks the level asks for (set in <see cref="Build"/>): 0 none.</summary>
    [ThreadStatic] private static int _superchargeWant;
    /// <summary>A track's half width: wide enough to steer a charge down it.</summary>
    internal const double SuperchargeTrackHalf = 125;
    /// <summary>Why tracks did not fit (SPYRO_RANDOM_LEVEL_DEBUG=supercharge).</summary>
    [ThreadStatic] private static Dictionary<string, int>? _trackNo;
    /// <summary>Where each track's ramp leaves its room, by the vault's id: the room's floor's real edge that way (its
    /// lobes and wobble reach past its radius), from the room's middle. The ramp starts just past it, so the track
    /// comes out from under the room's floor at the room's own height (no step down onto it).</summary>
    [ThreadStatic] private static Dictionary<int, double>? _trackEdge;
    private static bool NoTrack(string why)
    {
        if (_trackNo != null) _trackNo[why] = _trackNo.GetValueOrDefault(why) + 1;
        return false;
    }

    /// <summary>The supercharge tracks a level of this kind asks for when the seed decides: measured, the game puts
    /// supercharge ramps in 7 of its 29 ground levels and homeworlds (Magic Crafters, High Caves, Wizard Peak, Tree Tops,
    /// Lofty Castle, Haunted Towers, Twilight Harbor), one or two to a level; islands in the sea or the sky have none.</summary>
    internal static double SuperchargeChance(LevelStyle kind) => kind switch
    {
        LevelStyle.Castle => 0.45, LevelStyle.Canyon => 0.4, LevelStyle.Valley => 0.3, LevelStyle.Caverns => 0.25,
        LevelStyle.Islands or LevelStyle.SkyIslands or LevelStyle.Lagoon or LevelStyle.Swamp => 0, _ => 0.2,
    };

    private static void SuperchargeTracks(PlannedLevel L, LevelRandom rnd, PlannedArea? host, FeatureSet features, LevelStyle style)
    {
        _trackNo = Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "supercharge" ? [] : null;
        _trackEdge = [];
        if (_superchargeWant <= 0 || L.Areas.Count == 0) return;
        var plan = L.Plan;
        // Islands stand apart over the sea or the void: no room for a run down between them.
        if (plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky) { NoTrack("islands"); return; }
        bool castle = style == LevelStyle.Castle, caves = style == LevelStyle.Caverns, cliffs = plan.Kind == EnclosureKind.Cliff;
        var parents = L.Areas.Where(a => a != host && a.Kind is "start" or "clearing" && a.R >= 380 && a.Want is "" or "mount" or "mount+" or "mound" or "lake" or "lagoon").ToList();
        rnd.Shuffle(parents);
        int made = 0;
        foreach (var p in parents)
        {
            if (made >= _superchargeWant) break;
            for (int tries = 0; tries < 24; tries++)
                if (Track(L, p, Dir(Range(rnd, 0, 6.2832)), rnd, features, (castle, cliffs, caves))) { made++; break; }
        }
        if (_trackNo != null) Console.Error.WriteLine($"supercharge tracks {made} of {_superchargeWant}: {string.Join(" ", _trackNo.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))}");
    }

    /// <summary>One track out of a room in a direction, down to its vault; false where it does not fit.</summary>
    private static bool Track(PlannedLevel L, PlannedArea p, (double X, double Y) d, LevelRandom rnd, FeatureSet features, (bool Castle, bool Cliffs, bool Caves) level)
    {
        var plan = L.Plan;
        var (castle, cliffs, caves) = level;
        // Off the room's ways in and out, out of its far side (a dead end).
        if (L.Joins.Any(j => (j.A == p.Id || j.B == p.Id) && Cosine(L.Areas[j.A == p.Id ? j.B : j.A].X - p.X, L.Areas[j.A == p.Id ? j.B : j.A].Y - p.Y, d.X, d.Y) > 0.6)) return NoTrack("joins");
        if (p.Id != 0 && p.Taken.Count > 0 && p.Taken[0].X * d.X + p.Taken[0].Y * d.Y > 0.2) return NoTrack("way in");
        // The slope at its steepest (the ramp is eased at both ends: its average is the steepest over RampPeak), the run
        // the measured run-up asks for at that average with a margin, and a little more.
        double steepest = Range(rnd, SuperchargeRules.TrackSteepestFrom, SuperchargeRules.TrackSteepestTo);
        double average = Math.Atan(Math.Tan(steepest * Math.PI / 180) / SuperchargeRules.RampPeak) * 180 / Math.PI;
        if (SuperchargeRules.RunUpNeeded(average) is not { } need) return NoTrack("slope");
        // (The rooms' edges at both ends may lie a little over the ramp's ends: some more.)
        double run = need + Range(rnd, 110, 190), drop = Math.Tan(average * Math.PI / 180) * run;
        double r = Range(rnd, 250, 300);
        // The room's floor's real edge that way (its lobes reach past its radius), at most half as far again.
        double edge = p.R;
        for (double s = 0.5 * p.R; s <= 1.6 * p.R; s += 10)
        {
            edge = s;
            if (plan.ZoneAt(p.X + d.X * s, p.Y + d.Y * s) != p.Zone.Id) break;
        }
        if (edge >= 1.6 * p.R - 10) return NoTrack("edge");
        // The ramp starts 40 past that edge and ends 40 inside the vault (JoinZone): the gap is the run and those 80.
        double gap = run + 80;
        double at = edge + gap + r, x = p.X + d.X * at, y = p.Y + d.Y * at, z = p.Z - drop;
        var start = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        if (Dist(start.X, start.Y, x, y) < r + 420) return NoTrack("start");
        double x0 = Math.Min(L.Areas.Min(a => a.X - a.R), x - r), x1 = Math.Max(L.Areas.Max(a => a.X + a.R), x + r);
        double y0 = Math.Min(L.Areas.Min(a => a.Y - a.R), y - r), y1 = Math.Max(L.Areas.Max(a => a.Y + a.R), y + r);
        if (x1 - x0 >= 9000 || y1 - y0 >= 9000) return NoTrack("bounds");
        if (plan.Coast && x * plan.CoastX + y * plan.CoastY + 0.5 * r > plan.CoastOffset - 40) return NoTrack("coast");
        (double X, double Y) mouth = (p.X + d.X * edge, p.Y + d.Y * edge);
        if (SegmentDistance(start.X, start.Y, mouth.X - d.X * 160, mouth.Y - d.Y * 160, x, y) < 480) return NoTrack("start");
        // Clear of the other rooms and the paths between them (the track and the vault both).
        foreach (var o in L.Areas)
        {
            if (o == p) continue;
            if (Dist(o.X, o.Y, x, y) - o.R < r + 230) return NoTrack("room");
            if (SegmentDistance(o.X, o.Y, mouth.X, mouth.Y, x, y) < o.R + 240 + SuperchargeTrackHalf) return NoTrack("roompath");
        }
        foreach (var j in L.Joins)
        {
            if (j.Kind is not ("path" or "charge") || j.A == p.Id || j.B == p.Id) continue;
            var a = L.Areas[j.A]; var b = L.Areas[j.B];
            if (SegmentDistance(x, y, a.X, a.Y, b.X, b.Y) < r + 330) return NoTrack("path");
            for (int q = 0; q <= 8; q++)
            {
                double t = q / 8.0;
                if (SegmentDistance(mouth.X + (x - mouth.X) * t, mouth.Y + (y - mouth.Y) * t, a.X, a.Y, b.X, b.Y) < 360) return NoTrack("pathpath");
            }
        }
        // Clear of everything planned round the rooms (ledges, pools, rivers, houses, walls, paths, side branches).
        if (Overlaps(L, plan.Zones.Count, x, y, r + 20)) return NoTrack("planned");
        for (int q = 1; q <= 8; q++)
        {
            double t = q / 8.0;
            if (Overlaps(L, plan.Zones.Count, mouth.X + (x - mouth.X) * t - d.X * 80, mouth.Y + (y - mouth.Y) * t - d.Y * 80, SuperchargeTrackHalf + 60, SuperchargeTrackHalf + 60)) return NoTrack("planned2");
        }
        // The run-in at the top (the room's floor in front of the track) is clear of the room's ways and doorways too, the
        // room's own floor all the way (no ledge, pool, wall or tower on it).
        (double X, double Y) top = (mouth.X - d.X * 220, mouth.Y - d.Y * 220);
        for (int q = 0; q <= 6; q++)
        {
            double t = q / 6.0, qx = top.X + (mouth.X - d.X * 60 - top.X) * t, qy = top.Y + (mouth.Y - d.Y * 60 - top.Y) * t;
            if (plan.ZoneAt(qx, qy) != p.Zone.Id) return NoTrack("run-in floor");
            if (Overlaps(L, plan.Zones.Count, qx, qy, SuperchargeTrackHalf) || Built(L, qx, qy, SuperchargeTrackHalf + 40)) return NoTrack("run-in planned");
        }
        // Nor anything built (a house, a wall, a tower) on the way down or in the vault.
        for (int q = 0; q <= 10; q++)
        {
            double t = q / 10.0;
            if (Built(L, mouth.X + (x - mouth.X) * t, mouth.Y + (y - mouth.Y) * t, SuperchargeTrackHalf + 60)) return NoTrack("built");
        }
        if (Built(L, x, y, r + 40)) return NoTrack("built");
        if (!OffJoins(L, p, x, y, r) || !OffJoins(L, p, (mouth.X + x) / 2, (mouth.Y + y) / 2, SuperchargeTrackHalf + 30) || !OffJoins(L, p, top.X, top.Y, 120)) return NoTrack("offjoins");
        foreach (var door in L.Doors)
            if (SegmentDistance((mouth.X + x) / 2, (mouth.Y + y) / 2, door.X + door.Dx * door.Behind, door.Y + door.Dy * door.Behind,
                door.X - door.Dx * door.Front, door.Y - door.Dy * door.Front) < 300) return NoTrack("door");
        // The track's own check, on the slope as it will be laid (its steepest is the eased ramp's peak).
        if (SuperchargeRules.TrackProblem(P(mouth.X + d.X * 40, mouth.Y + d.Y * 40, p.Z), P(mouth.X + d.X * (40 + run), mouth.Y + d.Y * (40 + run), z), SuperchargeTrackHalf) is { } problem)
            return NoTrack("rules: " + problem);

        var room = Room(L, x, y, r, z, "vault");
        room.Look = "round";
        Join(L, p, room, "charge");
        _trackEdge![room.Id] = edge;
        room.Zone = plan.Add(new TerrainZone
        {
            Kind = "room", Z = z, Z1 = z, Area = room.Id, Priority = room.Priority, Blend = 0.15 * r, Crisp = false,
            Wobble = Math.Min(castle ? 10 : 14, 0.05 * r), Floor = castle ? SurfaceRole.Paving : SurfaceRole.Ground, Roof = p.Zone.Roof,
        });
        room.Zone.Discs.Add((x, y, r));
        JoinZone(L, L.Joins[^1], features, rnd, false, castle, cliffs, caves);
        // The design, for Random objects: the top of the run-in (on the room's floor, toward the chest) and the chest at
        // the track's foot, in line with it a little into the vault (toward the top).
        (double X, double Y) chest = (x - d.X * r * 0.15, y - d.Y * r * 0.15);
        L.Spots.Add((SuperchargeRules.TrackSpot, top.X, top.Y, p.Zone.Id, chest.X, chest.Y, room.Id));
        L.Spots.Add((SuperchargeRules.ChestSpot, chest.X, chest.Y, room.Zone.Id, top.X, top.Y, room.Id));
        L.Count("supercharge track to a metal chest");
        return true;
    }

    /// <summary>Whether anything other than a room's or a path's floor is planned within <paramref name="margin"/> of a point
    /// (houses, walls, towers, ledges, pools: whatever outline they have).</summary>
    private static bool Built(PlannedLevel L, double x, double y, double margin)
    {
        foreach (var z in L.Plan.Zones)
            if (z.Kind is not ("room" or "path") && z.Sdf(x, y, L.Plan.Noise) < margin) return true;
        return false;
    }

    /// <summary>Whether a room is a supercharge track's vault.</summary>
    internal static bool IsVault(PlannedArea a) => a.Kind == "vault";

    /// <summary>Where a track's ramp starts, as a share of its path from <paramref name="sx"/> (its start inside the room it
    /// leaves): 40 past the room's floor's real edge (null for any other path).</summary>
    private static double? TrackRampFrom(PlannedArea p, PlannedArea vault, double sx, double sy, double length) =>
        _trackEdge != null && _trackEdge.TryGetValue(vault.Id, out double edge)
            ? Math.Clamp((Dist(p.X + (vault.X - p.X) / Dist(p.X, p.Y, vault.X, vault.Y) * edge, p.Y + (vault.Y - p.Y) / Dist(p.X, p.Y, vault.X, vault.Y) * edge, sx, sy) + 40) / length, 0, 0.6)
            : null;
}
