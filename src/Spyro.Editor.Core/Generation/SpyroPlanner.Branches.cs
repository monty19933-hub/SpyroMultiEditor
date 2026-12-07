namespace Spyro.Editor.Core.Generation;

/// <summary>Side branches off the way, as Insomniac lays its levels out: a short path out to a nook, an alcove let into
/// a room's edge, a perch a jump up beside the room; each a dead end with something waiting in it. Measured with the
/// study's walk (work/insomniac-study-20261121 insomniac.py: dead ends of the walk 700 apart, 350 or more off the main
/// route), Spyro the Dragon's own levels on foot have 24 of them (median), Spyro 2's 13.5; the random levels had 10 and
/// 5, their rooms joined in a chain with little off it. Branches are laid after the rooms, joins and doorways, from a
/// random of their own, so the rest of a level is laid as it was.</summary>
internal static partial class SpyroPlanner
{
    /// <summary>The side branches' own random numbers (taken aside from the level's: <see cref="LevelRandom.Aside"/>).</summary>
    [ThreadStatic] private static LevelRandom? _branchRnd;
    /// <summary>How many side branches the level asks for, by its size (set in <see cref="Build"/>).</summary>
    [ThreadStatic] private static int _branchWant;

    /// <summary>A side branch's room: a nook at the end of a short path, an alcove of the room's own floor, a perch a
    /// jump up.</summary>
    internal static bool IsBranch(PlannedArea a) => a.Kind is "spur" or "alcove" or "perch";
    /// <summary>Two dead ends nearer than this are one (the study keeps ends 700 apart).</summary>
    internal const double BranchApart = 700;
    /// <summary>The side branches a level asks for: about as many dead ends as the game's levels have, the rooms'
    /// own ends taken into account (a level of the game's size; a smaller one fewer).</summary>
    /// <remarks>Since 2026-11-30 (<see cref="LevelFeel"/>) more: measured, the levels still had 15 dead ends against the
    /// game's 22 (Spyro 2's tab 7 against 15), most of them asking for no more than they had, by their few rooms.</remarks>
    internal static int BranchesWanted(LevelSize size, int shrink) =>
        int.TryParse(Environment.GetEnvironmentVariable("SPYRO_RANDOM_BRANCHES"), out int asked) ? asked
        : LevelFeel.On ? Math.Max(4, size switch { LevelSize.Small => 12, LevelSize.Large => 24, _ => 19 } - 2 * shrink)
        : Math.Max(3, size switch { LevelSize.Small => 9, LevelSize.Large => 18, _ => 14 } - 2 * shrink);

    /// <summary>The room a side branch leaves.</summary>
    private static PlannedArea BranchParent(PlannedLevel L, PlannedArea a) => L.Areas[L.Joins.First(j => j.B == a.Id).A];

    /// <summary>Where a branch's dead end is: its floor's far side from the room it leaves (a little in from the edge).</summary>
    internal static (double X, double Y) BranchTip(PlannedLevel L, PlannedArea a, double inset = 0.45)
    {
        var p = BranchParent(L, a);
        var d = Unit(a.X - p.X, a.Y - p.Y);
        return (a.X + d.X * a.R * inset, a.Y + d.Y * a.R * inset);
    }

    /// <summary>Why branches did not fit (SPYRO_RANDOM_LEVEL_DEBUG=branches).</summary>
    [ThreadStatic] private static Dictionary<string, int>? _branchNo;
    private static (double X, double Y, double Z)? No(string why)
    {
        if (_branchNo != null) _branchNo[why] = _branchNo.GetValueOrDefault(why) + 1;
        return null;
    }

    private static void Branches(PlannedLevel L, LevelRandom rnd, PlannedArea? host, FeatureSet features, LevelStyle style)
    {
        _branchNo = Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "branches" ? [] : null;
        _branchRnd = rnd;
        L.Plan.BaseZones = L.Plan.Zones.Count;
        // (A level of few rooms has fewer, a small level stays small: about as many as the game's levels have for their
        // size; and the game's levels differ, from 9 dead ends to 51: some have fewer than others.)
        // (A lagoon's water is a tenth of its floor, measured: fewer side floors there.)
        int rooms = L.Areas.Count;
        // (A lagoon's water is a tenth of its floor, a cave's tunnels keep the levels' sizes apart: their branches as before.)
        bool more = LevelFeel.On && _kind is not (LevelStyle.Lagoon or LevelStyle.Caverns);
        int want = more
            ? (int)Math.Round(Math.Min(_branchWant, 2.4 * rooms + 4) * Math.Clamp((rooms + 3) / 10.0, 0.5, 1) * Range(rnd, 0.8, 1.0) * (_kind == LevelStyle.Lagoon ? 0.6 : 1))
            : (int)Math.Round(Math.Min(_branchWant, 1.6 * rooms + 2) * Math.Clamp((rooms - 1) / 10.0, 0.3, 1) * Range(rnd, 0.75, 1.0) * (_kind == LevelStyle.Lagoon ? 0.6 : 1));
        if (want <= 0 || L.Areas.Count == 0) return;
        var plan = L.Plan;
        bool apart = plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky, cliffs = plan.Kind == EnclosureKind.Cliff;
        bool castle = style == LevelStyle.Castle, caves = style == LevelStyle.Caverns;
        // Where the walk ends already: the far side of each room with one way into it (but the start's).
        var ends = new List<(double X, double Y, double Z)>();
        foreach (var a in L.Areas)
            if (a.Id != 0 && a.Taken.Count == 1) ends.Add((a.X - a.Taken[0].X * a.R, a.Y - a.Taken[0].Y * a.R, a.Z));
        // The rooms a branch may leave: the level's rooms (a hill or a lake in the middle keeps off the ways out, these
        // among them), not a room holding a part of the game's level, nor an overlook or a nook.
        var parents = L.Areas.Where(a => a != host && a.Kind is "start" or "clearing" && a.Want is "" or "mount" or "mount+" or "mound" or "lake" or "lagoon").ToList();
        // With swimming the biggest room keeps its sides for its lake (Furnish: LakeRooms takes it first).
        if (_swim != null && _kind != LevelStyle.Lagoon &&
            L.Areas.Where(a => a.Id != 0 && a.R >= LakeRoom && a.Kind == "clearing" && a.Want == "" && !L.Doors.Any(d => d.Area == a.Id)).OrderByDescending(a => a.R).ThenBy(a => a.Id).FirstOrDefault() is { } lake)
            parents.Remove(lake);
        rnd.Shuffle(parents);
        var made = new Dictionary<int, int>();
        int count = 0;
        for (int round = 0; round < (more ? 4 : 3) && count < want; round++)
            foreach (var p in parents)
            {
                if (count >= want) break;
                // (Castle walls run along rooms' straight edges: a level with them leaves its rooms more edge.)
                int most = p.R >= 1000 ? 7 : p.R >= 800 ? 5 : p.R >= 540 ? 4 : 2;
                if (more) most += p.R >= 540 ? 2 : 1;
                if (features.Walls) most = Math.Max(1, most - 1);
                if (made.TryGetValue(p.Id, out int n) && n >= most) continue;
                for (int tries = 0; tries < (more ? 20 : 12); tries++)
                {
                    // Away from the room's ways in and out (what stands in the room is kept clear of below, by its place).
                    var d = Dir(Range(rnd, 0, 6.2832));
                    // (Since 2026-11-30 a coast's or a swamp's branches are tried landward only, a way to the sea turned
                    // back to the land: seaward they never fit.)
                    if (more && plan.Coast && d.X * plan.CoastX + d.Y * plan.CoastY is double sea && sea > 0.15) d = (d.X - 2 * sea * plan.CoastX, d.Y - 2 * sea * plan.CoastY);
                    if (L.Joins.Any(j => (j.A == p.Id || j.B == p.Id) && Cosine(L.Areas[j.A == p.Id ? j.B : j.A].X - p.X, L.Areas[j.A == p.Id ? j.B : j.A].Y - p.Y, d.X, d.Y) > 0.6)) continue;
                    // Out of the far side of the room from its way in, where the walk goes on (a branch back beside the
                    // way in is no dead end of its own: the room beyond it is farther along).
                    if (p.Id != 0 && p.Taken.Count > 0 && p.Taken[0].X * d.X + p.Taken[0].Y * d.Y > 0.2) continue;
                    // (Between cliffs a nook up a path of its own is walled all the way: mostly alcoves and perches there.)
                    // (Since 2026-11-30 more nooks up paths of their own: an alcove let into a room's edge is seldom a dead
                    // end of its own as the study walks it, a nook out along a path is.)
                    string kind = more ? rnd.Pick<string>(apart ? new (string, double)[] { ("spur", 0.75), ("alcove", 0.25) }
                        : cliffs ? new (string, double)[] { ("spur", 0.4), ("perch", 0.35), ("alcove", 0.25) }
                        : _kind == LevelStyle.Badlands ? new (string, double)[] { ("spur", 0.35), ("perch", 0.35), ("alcove", 0.3) }
                        : new (string, double)[] { ("spur", 0.6), ("alcove", 0.15), ("perch", 0.25) })
                        : rnd.Pick<string>(apart ? new (string, double)[] { ("spur", 0.6), ("alcove", 0.4) }
                        : cliffs ? new (string, double)[] { ("spur", 0.25), ("perch", 0.35), ("alcove", 0.4) }
                        // (Badlands: many low steps, measured on 8 to 11 terraces within a few hundred units.)
                        // (Badlands: on the floors' own few heights, the mesas' sides let in.)
                        : _kind == LevelStyle.Badlands ? new (string, double)[] { ("spur", 0.2), ("perch", 0.3), ("alcove", 0.5) }
                        : new (string, double)[] { ("spur", 0.45), ("alcove", 0.3), ("perch", 0.25) });
                    if (Branch(L, p, d, kind, rnd, ends, features, (apart, cliffs, castle, caves)) is not { } tip) continue;
                    ends.Add(tip);
                    made[p.Id] = n + 1;
                    count++;
                    break;
                }
            }
        if (_branchNo != null) Console.Error.WriteLine($"branches {count} of {want} ({parents.Count} rooms): {string.Join(" ", _branchNo.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))}");
    }

    /// <summary>One side branch out of a room in a direction, or null where it does not fit.</summary>
    private static (double X, double Y, double Z)? Branch(PlannedLevel L, PlannedArea p, (double X, double Y) d, string kind, LevelRandom rnd,
        List<(double X, double Y, double Z)> ends, FeatureSet features, (bool Apart, bool Cliffs, bool Castle, bool Caves) level)
    {
        var plan = L.Plan;
        var (apart, cliffs, castle, caves) = level;
        bool path = kind == "spur";
        // (A nook is wide enough for its path to come in whole: Zones keeps a branch's path within 0.6 of it.)
        double r = path ? Range(rnd, 260, 320) * (apart ? 0.92 : 1) : kind == "alcove" ? Range(rnd, 250, 320) : Range(rnd, 240, 300);
        // A perch stands one ledge up (a jump); a nook at the end of a path a little up or down it (a ramp Spyro walks);
        // an alcove on the room's own floor.
        double gap = path ? (apart ? Range(rnd, _gapFrom, Math.Min(_gapTo, 420)) : cliffs ? Range(rnd, 220, 340) : Range(rnd, 240, 440)) : 0;
        double at = path ? p.R + gap + r : p.R + r - (kind == "perch" ? 150 : 140);
        if (kind == "perch" && p.R < 400) return No("small");
        double x = p.X + d.X * at, y = p.Y + d.Y * at;
        double z = kind == "perch" ? p.Z + SpyroMoves.DesignLedge
            : path ? p.Z + (rnd.Chance(0.6) ? 1 : -1) * Math.Min(apart ? 60 : 110, Climb(gap, 110)) * Range(rnd, 0.4, 1) : p.Z;
        // (Badlands: on the level's own low steps, a ledge or two up or down.)
        if (path && _kind == LevelStyle.Badlands && !apart)
            z = p.Z + Math.Sign(z - p.Z) * SpyroMoves.DesignLedge * (Climb(gap, 110) >= 2 * SpyroMoves.DesignLedge && rnd.Chance(0.4) ? 2 : 1);
        (double X, double Y) tip = (x + d.X * r, y + d.Y * r);
        // A dead end of its own: well away from every other.
        foreach (var e in ends)
            if (Math.Abs(e.Z - z) < 300 && Dist(e.X, e.Y, tip.X, tip.Y) < BranchApart) return No("apart");
        // Spyro arrives on plain floor; the level stays inside the built level's coordinates.
        var start = L.StartAt ?? (L.Areas[0].X, L.Areas[0].Y);
        if (Dist(start.X, start.Y, x, y) < r + 420) return No("start");
        double x0 = Math.Min(L.Areas.Min(a => a.X - a.R), x - r), x1 = Math.Max(L.Areas.Max(a => a.X + a.R), x + r);
        double y0 = Math.Min(L.Areas.Min(a => a.Y - a.R), y - r), y1 = Math.Max(L.Areas.Max(a => a.Y + a.R), y + r);
        if (x1 - x0 >= 9000 || y1 - y0 >= 9000) return No("bounds");
        // A coast's branches keep to the land.
        if (plan.Coast && x * plan.CoastX + y * plan.CoastY + 0.5 * r > plan.CoastOffset - 40) return No("coast");
        // Clear of the other rooms (behind a bank of their own) and of the paths between them.
        double clear = apart ? 190 : 230;
        (double X, double Y) mouth = (p.X + d.X * p.R, p.Y + d.Y * p.R);
        // (Its way out too keeps off the floor round the start, which the game wants flat and whole for Spyro to land on.)
        if (SegmentDistance(start.X, start.Y, mouth.X - d.X * 160, mouth.Y - d.Y * 160, x, y) < 480) return No("start");
        foreach (var o in L.Areas)
        {
            if (o == p) continue;
            bool together = Together(o, p);
            if (Dist(o.X, o.Y, x, y) - o.R < r + (together ? 90 : clear)) return No("room");
            if (path && SegmentDistance(o.X, o.Y, mouth.X, mouth.Y, x, y) < o.R + (together ? 110 : 240) + 130) return No("roompath");
        }
        foreach (var j in L.Joins)
        {
            if (j.Kind is not ("path" or "charge") || j.A == p.Id || j.B == p.Id) continue;
            var a = L.Areas[j.A]; var b = L.Areas[j.B];
            if (SegmentDistance(x, y, a.X, a.Y, b.X, b.Y) < r + 330) return No("path");
            if (path)
                for (int q = 0; q <= 6; q++)
                {
                    double t = q / 6.0;
                    if (SegmentDistance(mouth.X + (x - mouth.X) * t, mouth.Y + (y - mouth.Y) * t, a.X, a.Y, b.X, b.Y) < 360) return No("pathpath");
                }
        }
        // Clear of everything already planned round the rooms (the ledges at a room's edge, its pool or lake, a river,
        // houses and castle walls, the paths), the way out to a nook too.
        if (Overlaps(L, plan.Zones.Count, x, y, r + 20)) return No("planned");
        if (path)
            for (int q = 1; q <= 6; q++)
            {
                double t = q / 6.0;
                if (Overlaps(L, plan.Zones.Count, mouth.X + (x - mouth.X) * t - d.X * 80, mouth.Y + (y - mouth.Y) * t - d.Y * 80, 170, 170)) return No("planned2");
            }
        // Off the room's own ways in and out, and its doorways (in front, behind and beside).
        if (!OffJoins(L, p, x, y, r)) return No("offjoins");
        // (Since 2026-11-30, with more branches: its way out keeps off the room's houses, which keep off its ways.)
        if (LevelFeel.On)
        {
            double fx = p.X + d.X * 0.5 * p.R, fy = p.Y + d.Y * 0.5 * p.R;
            foreach (var house in plan.Zones.Where(z => z.Kind == "house" && z.Boxes.Count > 0))
                foreach (var b in house.Boxes)
                    if (SegmentDistance(b.X, b.Y, fx, fy, x, y) < 270 + Math.Sqrt(b.HalfX * b.HalfX + b.HalfY * b.HalfY)) return No("house");
        }
        if (path && !OffJoins(L, p, (mouth.X + x) / 2, (mouth.Y + y) / 2, 150)) return No("offjoins2");
        foreach (var door in L.Doors)
        {
            if (path && SegmentDistance((mouth.X + x) / 2, (mouth.Y + y) / 2, door.X + door.Dx * door.Behind, door.Y + door.Dy * door.Behind,
                door.X - door.Dx * door.Front, door.Y - door.Dy * door.Front) < 300) return No("door");
        }
        var room = Room(L, x, y, r, z, kind);
        room.Look = "round";
        Join(L, p, room, path ? "path" : kind == "perch" ? "step" : "open");
        if (!path)
        {
            Unite(L, p, room);
            // A perch's floor lies over the room's where they meet (the step Spyro jumps up).
            room.Priority = p.Priority + (kind == "perch" ? 1 : 0);
        }
        // Its floor (under the rock its room is under), and the way to it.
        room.Zone = plan.Add(new TerrainZone
        {
            Kind = "room", Z = z, Z1 = z, Area = room.Id, Priority = room.Priority, Blend = 0.3 * r, Crisp = room.Priority > 1,
            Wobble = Math.Min(kind == "perch" ? 14 : castle ? 16 : apart ? 30 : cliffs ? 60 : 45, 0.09 * r),
            Floor = castle ? SurfaceRole.Paving : SurfaceRole.Ground, Roof = p.Zone.Roof,
        });
        room.Zone.Discs.Add((x, y, r));
        JoinZone(L, L.Joins[^1], features, rnd, apart, castle, cliffs, caves);
        L.Count(kind switch { "spur" => "nook up a side path", "perch" => "perch a jump up", _ => "alcove" });
        return (tip.X, tip.Y, z);
    }
}
