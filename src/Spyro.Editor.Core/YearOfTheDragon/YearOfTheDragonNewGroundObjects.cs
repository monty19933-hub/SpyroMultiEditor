using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A Year of the Dragon main area's objects placed afresh over a new ground (<see cref="YearOfTheDragonTerrainCompiler"/>),
/// on the floors Spyro reaches on foot, by a held jump or a glide from his start (<see cref="Spyro2ScatterFloor"/>, the
/// walk Spyro 2's Random objects uses: the two games share Spyro's moves closely enough), the way the games' own levels lay
/// theirs out (measured for Spyro 2's Random objects):
/// <list type="bullet">
/// <item>gems in ones, twos and short lines, at corners, raised places and along the ways, the better gem colours where
/// they are; baskets, vases and bottles by the walls; spread along the whole walk;</item>
/// <item>eggs deep along the walk, on raised places and in corners, far apart (the game counts each level's eggs in its
/// code, so every egg comes along);</item>
/// <item>people (Zoe, Moneybags, the level's friends) along the walk; enemies out in the open and on the ways, none near
/// the start, facing the way Spyro comes; fodder in the open; the level's other things (props, keys, rings) anywhere;
/// creatures, people and props take their homes and paths along (<see cref="YotdObjectChange.PlacesFollow"/>);</item>
/// <item>where Spyro begins (the start marker) at the new start; the unseen helpers (triggers, cameras) stay where they
/// were.</item>
/// </list>
/// The same seed gives the same places.</summary>
public static class YearOfTheDragonNewGroundObjects
{
    /// <summary>Nothing but the start marker goes this near Spyro's start; enemies, people and the level's other things stay
    /// farther (seen in the emulator: one of Sunny Villa's people placed near the start spoke to Spyro as he arrived).</summary>
    public const float StartClear = 140, EnemyFromStart = 520, PeopleFromStart = 700;

    /// <summary>What becomes of an object: "start", "gem", "container", "egg", "character", "enemy", "fodder", "other" (placed)
    /// or "helper" (left where it is).</summary>
    public static string Role(YotdAreaObject o)
    {
        if (o.Class == YearOfTheDragonAreaData.StartClass) return "start";
        string kind = YearOfTheDragonClasses.Find(o.Class).Kind;
        return kind switch
        {
            "gem" or "container" or "egg" or "character" or "enemy" or "fodder" => kind,
            "controller" => o.Remembered ? "other" : "helper",
            _ => "other",
        };
    }

    /// <summary>The floors and walls of a compiled collision (its kind bytes index <paramref name="kinds"/>).</summary>
    public static Spyro2ScatterFloor FloorOf(Spyro2Collision collision, IReadOnlyList<Spyro2GroundKindRecord> kinds) =>
        new(Enumerable.Range(0, collision.Count).Select(i =>
        {
            var (a, b, c, water) = collision.Triangle(i);
            int k = collision.KindByte(i) & 0x3F;
            var ground = water ? Spyro2ScatterFloor.Ground.Water : k < kinds.Count ? kinds[k].Type switch
            {
                // (Supercharge ground too: nothing stands on a supercharge track's way down.)
                0 or 1 or SuperchargeGround.KindType => Spyro2ScatterFloor.Ground.Hazard, 6 => Spyro2ScatterFloor.Ground.Doorway, _ => Spyro2ScatterFloor.Ground.Plain,
            } : Spyro2ScatterFloor.Ground.Plain;
            return (a, b, c, ground);
        }));

    /// <summary>Open floor counts from this many cells (32 units) round a start; the nearest such place within
    /// <see cref="StartReach"/> of the scene's spawn is Spyro's start.</summary>
    public const int StartOpenness = 6;
    public const float StartReach = 2400;

    /// <summary>Clear floor behind a start (for the game's camera, which settles there before Spyro may move: seen in the
    /// emulator, a start with a cliff close behind it leaves him in his arrival with the camera looking down from above)
    /// and ahead of it, in 32-unit cells.</summary>
    public const int StartBehind = 14, StartAhead = 8;

    /// <summary>The level, plain floor nearest <paramref name="near"/> (within <see cref="StartReach"/> across and 300 units
    /// in height) with open floor round it (<see cref="StartOpenness"/> cells, no wall or low roof) and level floor running
    /// on behind it (<see cref="StartBehind"/> cells) and ahead (<see cref="StartAhead"/>), and the way to face there:
    /// <paramref name="heading"/> when it has that room, else the way (of sixteen) with the most. Null: none.</summary>
    public static (Vector3f At, int Heading)? OpenStart(Spyro2ScatterFloor floor, Vector3f near, int heading)
    {
        var (nx, ny) = Spyro2ScatterFloor.CellOf(near.X, near.Y);
        int r = (int)MathF.Ceiling(StartReach / Spyro2ScatterFloor.Cell);
        var candidates = new List<(Spyro2ScatterFloor.Place P, float D)>();
        for (int x = nx - r; x <= nx + r; x++)
            for (int y = ny - r; y <= ny + r; y++)
            {
                int layer = 0;
                foreach (var (z, ground, steep) in floor.FloorsIn(x, y))
                {
                    var p = new Spyro2ScatterFloor.Place(x, y, layer++);
                    if (steep || ground != Spyro2ScatterFloor.Ground.Plain || MathF.Abs(z - near.Z) > 300) continue;
                    float cx = (x + 0.5f) * Spyro2ScatterFloor.Cell - near.X, cy = (y + 0.5f) * Spyro2ScatterFloor.Cell - near.Y;
                    float d = MathF.Sqrt(cx * cx + cy * cy);
                    if (d <= StartReach) candidates.Add((p, d + MathF.Abs(z - near.Z)));
                }
            }
        foreach (var (p, _) in candidates.OrderBy(c => c.D).ThenBy(c => c.P.X).ThenBy(c => c.P.Y))
        {
            if (!floor.IsPlain(p) || floor.Openness(p, StartOpenness) < StartOpenness) continue;
            var at = floor.Point(p);
            int Run(int h)
            {
                double a = h / 256.0 * Math.PI * 2;
                var here = at;
                for (int k = 1; k <= 20; k++)
                {
                    var next = new Vector3f(at.X + 32 * k * (float)Math.Cos(a), at.Y + 32 * k * (float)Math.Sin(a), here.Z);
                    if (floor.Under(next with { Z = next.Z + 24 }, 24, 48) is not { } u || !floor.IsPlain(u) || !floor.IsLevel(u) || floor.Blocked(u.X, u.Y, floor.Point(u).Z)) return k - 1;
                    var q = floor.Point(u);
                    if (MathF.Abs(q.Z - here.Z) > 24) return k - 1;
                    here = q;
                }
                return 20;
            }
            int best = -1, bestScore = -1;
            for (int i = 0; i < 16; i++)
            {
                int h = (heading + 16 * i) & 0xFF, behind = Run((h + 128) & 0xFF), ahead = Run(h);
                if (behind < StartBehind || ahead < StartAhead) continue;
                int score = Math.Min(behind, 20) * 2 + ahead + (i == 0 ? 100 : 0);
                if (score > bestScore) { best = h; bestScore = score; }
            }
            if (best < 0) continue;
            return (new(MathF.Round(at.X), MathF.Round(at.Y), at.Z), best);
        }
        return null;
    }

    /// <summary>The placements for <paramref name="objects"/> over <paramref name="floor"/> (a compiled collision's floors,
    /// <see cref="FloorOf"/>).</summary>
    /// <summary>How far ahead of the start a friend's own level has the friend stand (Sheila, Sgt. Byrd, Bentley, Agent 9:
    /// 104 units in every one of their levels).</summary>
    public const float FriendAhead = 104;

    public static List<YotdPlacement> Place(IReadOnlyList<YotdAreaObject> objects, Spyro2ScatterFloor floor, Vector3f start, int heading, long seed, string name, List<string> notes,
        int? friend = null, IReadOnlyDictionary<int, (Vector3f At, int Heading)>? pinned = null, int level = -1, IReadOnlyList<DesignSpot>? landmarks = null, IEnumerable<Vector3f>? reserved = null,
        Spyro2ScatterSurvey? survey = null, IReadOnlyList<int[]>? subDoors = null)
    {
        survey ??= floor.Survey(start, requireReturn: true);
        var cells = survey.Order.Where(c => Dist2(floor.Point(c), start) > StartClear * StartClear && !floor.NearDoorway(floor.Point(c), 160)).ToList();
        if (cells.Count == 0) throw new InvalidDataException($"The ground for {name} has no plain floor Spyro reaches from his start to put the level's objects on.");
        var rnd = new LevelRandom(seed ^ 0x594F5444);
        var placer = new Placer(floor, survey, cells, rnd, subDoors);
        if (reserved != null)
            foreach (var at in reserved) placer.Reserve(at, "fixed");
        List<YotdPlacement> result = [];
        // Objects whose place is given (a homeworld's doorway markers, in their openings).
        foreach (var o in objects.Where(o => pinned?.ContainsKey(o.Index) == true))
        {
            var (at, h) = pinned![o.Index];
            placer.Reserve(at, "doorway");
            result.Add(new(o.Index, o.Class, "other", at, h, false));
        }
        var byRole = objects.Where(o => pinned?.ContainsKey(o.Index) != true).GroupBy(Role).ToDictionary(g => g.Key, g => g.ToList());
        List<YotdAreaObject> Of(string role) => byRole.TryGetValue(role, out var list) ? list : [];

        foreach (var o in Of("start")) result.Add(new(o.Index, o.Class, "start", start, heading, false));
        // A friend's own level: the friend stands where the level has them, just ahead of the start (on the open floor the
        // start has ahead of it), facing the same way.
        if (friend is int fc && byRole.TryGetValue("character", out var chars) && chars.FirstOrDefault(o => o.Class == fc) is { } f)
        {
            chars.Remove(f);
            double a = heading / 256.0 * Math.PI * 2;
            var ahead = new Vector3f(start.X + FriendAhead * (float)Math.Cos(a), start.Y + FriendAhead * (float)Math.Sin(a), start.Z);
            var z = floor.Under(ahead with { Z = ahead.Z + 24 }, 24, 64) is { } u ? floor.Point(u).Z : start.Z - Spyro2TerrainCompiler.SpyroHeight;
            result.Add(new(f.Index, f.Class, "character", new(MathF.Round(ahead.X), MathF.Round(ahead.Y), MathF.Round(z)), heading, true));
            placer.Reserve(result[^1].Position, "character");
        }
        // The person who walks up to Spyro on his first arrival (Lost Fleet's Crazy Ed): near the start, with a straight walk
        // over level floor to it (else Spyro waits for him, or for good: YearOfTheDragonArrivalWalk), his path along.
        if (YearOfTheDragonArrivalWalk.Class(level) is int wc && byRole.Values.SelectMany(l => l).FirstOrDefault(o => o.Class == wc) is { } walker
            && YearOfTheDragonArrivalWalk.Spot(floor, start, heading, result.Select(r => r.Position)) is { } walk)
        {
            foreach (var list in byRole.Values) list.Remove(walker);
            result.Add(new(walker.Index, walker.Class, Role(walker), walk.At, walk.Heading, true));
            placer.Reserve(walk.At, Role(walker));
        }
        // Eggs: deep along the walk, raised or in a corner, far apart.
        var eggs = Of("egg");
        for (int i = 0; i < eggs.Count; i++)
        {
            var o = eggs[i];
            double target = eggs.Count == 1 ? 0.82 : 0.34 + 0.58 * i / (eggs.Count - 1);
            var p = placer.Take(c => survey.Depth(c) >= 0.24 && survey.Openness(c) >= 2,
                c => -2.5 * Math.Abs(survey.Depth(c) - target) + (survey.Raised(c) ? 0.3 : 0) + (survey.Spot(c).At == Spyro2ScatterWhere.Corner ? 0.2 : 0)
                    + RewardLandmarks.Proximity(landmarks, floor.Point(c)), 480, "egg", c => survey.Openness(c) >= 1 && !floor.WallNear(floor.Point(c), 32));
            result.Add(new(o.Index, o.Class, "egg", p, rnd.Next(256), true));
        }
        // People along the walk, each at its share of the way, on a flat spot (since 2026-11-30: Moneybags is broad, and
        // the grounding pass moves people only a step, so one put on a slope stood on it).
        var people = Of("character");
        for (int i = 0; i < people.Count; i++)
        {
            double target = 0.1 + 0.8 * (i + 0.5) / people.Count;
            var p = placer.Take(c => survey.Spot(c).At is Spyro2ScatterWhere.Open or Spyro2ScatterWhere.Wall,
                c => -Math.Abs(survey.Depth(c) - target), 260, "character",
                c => Dist2(floor.Point(c), start) >= PeopleFromStart * PeopleFromStart && (!LevelFeel.On || Flat(floor, c)));
            result.Add(new(people[i].Index, people[i].Class, "character", p, Spyro2Scatter.Facing(p, survey.Arrival(p)), true));
        }
        // Gem holders by the walls, spread along the walk.
        var holders = Of("container");
        for (int i = 0; i < holders.Count; i++)
        {
            double target = (i + rnd.NextDouble()) / holders.Count;
            var p = placer.Take(c => survey.Spot(c).At is Spyro2ScatterWhere.Wall or Spyro2ScatterWhere.Corner, c => -Math.Abs(survey.Depth(c) - target), 150, "container",
                c => survey.Openness(c) >= 1 && !floor.WallNear(floor.Point(c), 32));
            result.Add(new(holders[i].Index, holders[i].Class, "container", p, rnd.Next(256), false));
        }
        // Gems: small groups and short lines; the better colours where they are (deep, raised, in corners).
        var gems = Of("gem").OrderBy(o => o.Byte50).ThenBy(o => o.Index).ToList();
        // A small share goes to previously empty lookouts. Leave the very best
        // colours for deep trails, and preserve the exact multiset of native gems.
        int tips = Math.Min(8, gems.Count / 8);
        foreach (var cell in survey.Detours(landmarks, at => Dist2(at, start) > StartClear * StartClear &&
            placer.FreeTip(at) && !result.Any(p => p.Role is "egg" or "container" && Dist2(p.Position, at) < 208 * 208)).Take(tips))
        {
            var at = floor.Point(cell);
            int pick = Math.Min(gems.Count - 1, (int)(gems.Count * (0.45 + 0.43 * survey.Depth(cell))));
            var gem = gems[pick];
            gems.RemoveAt(pick);
            placer.Reserve(at, "gem");
            result.Add(new(gem.Index, gem.Class, "gem", at with { Z = MathF.Round(at.Z) }, 0, false));
        }
        int g = 0;
        while (g < gems.Count)
        {
            int size = Math.Min(gems.Count - g, rnd.Pick<int>([1, 2, 2, 3, 3, 4, 5]));
            double target = (double)(g + size / 2) / Math.Max(1, gems.Count);
            var anchor = placer.TakeCell(c => survey.Spot(c).At is not Spyro2ScatterWhere.Open || rnd.Chance(0.25), c => -Math.Abs(survey.Depth(c) - target) + (survey.Raised(c) ? 0.05 : 0), 90, "gem", c => survey.Openness(c) >= 1);
            var line = placer.Line(anchor, size, 56, rnd);
            for (int k = 0; k < line.Count; k++)
                // On the floor, as the game stands its own gems (they rest on it: ObjectRest; 16 over it they floated).
                result.Add(new(gems[g + k].Index, gems[g + k].Class, "gem", line[k], 0, false));
            g += line.Count;
        }
        // Enemies out in the open and on the ways, none near the start, facing the way Spyro comes.
        var enemies = Of("enemy");
        var caches = result.Where(p => p.Role is "egg" or "container")
            .Select(p => (At: p.Position, From: survey.Approach(p.Position))).ToList();
        bool Guards(Vector3f p, (Vector3f At, Vector3f From) cache)
        {
            var (at, from) = cache;
            if (Dist2(p, at) is < 180 * 180 or > 350 * 350 || MathF.Abs(p.Z - at.Z) > 52) return false;
            // In front of the reward along its approach, with a clear walk between them.
            float dx = from.X - at.X, dy = from.Y - at.Y;
            if ((p.X - at.X) * dx + (p.Y - at.Y) * dy <= 0.55f * MathF.Sqrt((dx * dx + dy * dy) * Dist2(p, at))) return false;
            return survey.ClearWalk(p, at);
        }
        for (int i = 0; i < enemies.Count; i++)
        {
            var o = enemies[i];
            double target = 0.18 + 0.72 * (i + 0.5) / enemies.Count;
            // A guard stands on the approach, leaving the actual reward and landing clear.
            bool guard = i % 3 == 1 && caches.Count > 0;
            bool Safe(Spyro2ScatterFloor.Place c) => Dist2(floor.Point(c), start) >= EnemyFromStart * EnemyFromStart
                && !floor.WallNear(floor.Point(c), 48) && survey.Openness(c) >= 1;
            double Score(Spyro2ScatterFloor.Place c)
            {
                double score = -Math.Abs(survey.Depth(c) - target) + 0.14 * rnd.NextDouble();
                if (guard && caches.Any(q => Guards(floor.Point(c), q))) score += 0.34;
                return score;
            }
            var p = placer.Take(c => survey.Spot(c).At is Spyro2ScatterWhere.Open or Spyro2ScatterWhere.Way && survey.Depth(c) >= 0.12,
                Score, 300, "enemy", Safe);
            caches.RemoveAll(q => Guards(p, q));
            result.Add(new(o.Index, o.Class, "enemy", p, Spyro2Scatter.Facing(p, survey.Arrival(p)), true));
        }
        foreach (var o in Of("fodder"))
        {
            var p = placer.Take(c => survey.Spot(c).At == Spyro2ScatterWhere.Open && Dist2(floor.Point(c), start) >= 300 * 300, c => rnd.NextDouble(), 150, "fodder");
            result.Add(new(o.Index, o.Class, "fodder", p, rnd.Next(256), true));
        }
        // The level's other things keep their headings, but for people who speak when Spyro stands behind them (Crystal
        // Islands' people): they face the start, as the game's own levels stand them, else they would speak as he arrives and
        // the arrival would never end (seen in the emulator: black screen, no pause menu; YearOfTheDragonArrivalTalk).
        foreach (var o in Of("other"))
        {
            var p = placer.Take(c => survey.Openness(c) >= 1, c => rnd.NextDouble(), 110, "other",
                c => Dist2(floor.Point(c), start) >= PeopleFromStart * PeopleFromStart);
            result.Add(new(o.Index, o.Class, "other", p, YearOfTheDragonArrivalTalk.Classes.Contains(o.Class) ? YearOfTheDragonArrivalTalk.Facing(p, start) : o.Heading, true));
        }
        if (placer.Crowded > 0) notes.Add($"The new ground of {name} is small for its {result.Count} objects: {placer.Crowded} stand closer together than the game's own levels put them.");
        return [.. result.OrderBy(r => r.Index)];
    }

    private static float Dist2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z) / 4;

    /// <summary>A person's flat spot: level plain floor all round within <see cref="FlatCells"/> cells (64 units, wider than
    /// Moneybags' feet), none of it more than <see cref="FlatRise"/> over or under the middle.</summary>
    public const int FlatCells = 2;
    public const float FlatRise = 5;

    /// <summary>Whether a place is a flat spot for a person (<see cref="FlatCells"/>).</summary>
    public static bool Flat(Spyro2ScatterFloor floor, Spyro2ScatterFloor.Place c)
    {
        if (!floor.IsLevel(c) || !floor.IsPlain(c)) return false;
        float z = floor.Point(c).Z;
        for (int dx = -FlatCells; dx <= FlatCells; dx++)
            for (int dy = -FlatCells; dy <= FlatCells; dy++)
            {
                if (dx * dx + dy * dy > FlatCells * FlatCells + 1) continue;
                bool any = false;
                foreach (var (fz, ground, steep) in floor.FloorsIn(c.X + dx, c.Y + dy))
                    if (!steep && ground == Spyro2ScatterFloor.Ground.Plain && MathF.Abs(fz - z) <= FlatRise) { any = true; break; }
                if (!any) return false;
            }
        return true;
    }

    /// <summary>Eggs to pick up ("everything new": a task's egg on a new ground) stay this far from each other and from the
    /// level's own eggs (then half, then at least 160), this far from every other object, and this far from the start.</summary>
    public const float TaskEggApart = 600, TaskEggClear = 70, TaskEggFromStart = 450;
    private const int HatchClearance = 3;

    /// <summary>Places eggs to pick up the way Insomniac's levels hide theirs (<see cref="YearOfTheDragonEverythingNew"/>): on
    /// floor Spyro reaches from his start (on foot, by a held jump or a glide), preferring the end of a side way (no floor
    /// farther along the walk round it), off the main way (the walk from the start to its farthest floor), raised places (a
    /// ledge to glide to), a sub-area doorway's yard (<paramref name="yards"/>) and a creature nearby to guard it; far from
    /// the other eggs and never in another object's place. A small clearing gives the hatch camera room before the
    /// placement is ranked as a hiding place. The same seed gives the same places.</summary>
    public static List<(int Egg, Vector3f At, int Heading)> PlaceTaskEggs(Spyro2ScatterFloor floor, Vector3f start, IReadOnlyList<int> eggs, IReadOnlyList<YotdPlacement> placed,
        IReadOnlyList<Vector3f> yards, long seed, string name, List<string> notes, IReadOnlyList<DesignSpot>? landmarks = null,
        IReadOnlyList<int[]>? subDoors = null)
    {
        List<(int, Vector3f, int)> result = [];
        if (eggs.Count == 0) return result;
        var survey = floor.Survey(start, requireReturn: true);
        var walk = survey.Walk;
        var open = survey.Order.Where(c => !floor.NearDoorway(floor.Point(c), 96)
            && !YearOfTheDragonSubDoorways.InApproach(subDoors, floor.Point(c), 128) && survey.Openness(c) >= 1).ToList();
        var cells = open.Where(c => Dist2(floor.Point(c), start) >= TaskEggFromStart * TaskEggFromStart && survey.Depth(c) >= 0.2).ToList();
        if (cells.Count == 0) cells = [.. open.Where(c => Dist2(floor.Point(c), start) > StartClear * StartClear)];
        if (cells.Count == 0) throw new InvalidDataException($"The ground for {name} has no floor Spyro reaches from his start to put its eggs to pick up on.");
        var columns = walk.Keys.GroupBy(p => (p.X, p.Y)).ToDictionary(g => g.Key, g => g.ToList());
        // Follow the actual predecessor chain, including takeoffs across a gap. Looking
        // for a smaller distance in adjacent columns could jump down to the wrong storey.
        var routeCells = survey.LongRoute().Select(c => (c.X, c.Y)).ToList();
        float OffRoute(Spyro2ScatterFloor.Place c)
        {
            float d = float.MaxValue;
            foreach (var (x, y) in routeCells) d = MathF.Min(d, (x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y));
            return MathF.Sqrt(d);
        }
        // The end of a side way: no floor within three cells lies farther along the walk.
        bool End(Spyro2ScatterFloor.Place c)
        {
            int w = walk[c];
            for (int dx = -3; dx <= 3; dx++)
                for (int dy = -3; dy <= 3; dy++)
                    if (columns.TryGetValue((c.X + dx, c.Y + dy), out var list) && list.Any(n => walk[n] > w + 1)) return false;
            return true;
        }
        var enemies = placed.Where(p => p.Role == "enemy").Select(p => p.Position).ToList();
        var others = placed.Select(p => p.Position).ToList();
        var eggsAt = placed.Where(p => p.Role == "egg").Select(p => p.Position).ToList();
        var rnd = new LevelRandom(seed ^ 0x5453_4B45);
        int ends = 0, raised = 0, guarded = 0, byYard = 0;
        foreach (int egg in eggs)
        {
            Spyro2ScatterFloor.Place? chosen = null;
            for (int pass = 0; pass < 3 && chosen is null; pass++)
            {
                float apart = pass switch { 0 => TaskEggApart, 1 => TaskEggApart / 2, _ => 160 };
                int bestClearance = -1;
                double bestScore = double.MinValue;
                for (int k = 0; k < 500; k++)
                {
                    var c = cells[rnd.Next(cells.Count)];
                    var p = floor.Point(c);
                    if (eggsAt.Any(q => Dist2(p, q) < apart * apart)) continue;
                    if (others.Any(q => Dist2(p, q) < TaskEggClear * TaskEggClear)) continue;
                    int clearance = Math.Min(survey.Openness(c), HatchClearance);
                    if (clearance < bestClearance) continue;
                    double s = (End(c) ? 1.0 : 0) + 0.6 * Math.Min(OffRoute(c) / 8.0, 1) + (survey.Raised(c) ? 0.4 : 0) + (survey.Spot(c).At == Spyro2ScatterWhere.Corner ? 0.2 : 0)
                        + (enemies.Any(q => Dist2(p, q) < 350 * 350) ? 0.3 : 0) + (yards.Any(q => Dist2(p, q) < 300 * 300) ? 0.3 : 0) + 0.3 * survey.Depth(c)
                        + 1.5 * RewardLandmarks.Proximity(landmarks, p) + 0.1 * rnd.NextDouble();
                    // Keep a detour's payoff at the end of the path. Within comparably good
                    // sites, prefer a level camera stage to the very edge of a drop.
                    s += 0.018 * RewardLandmarks.StageRoom(p, (x, y) =>
                        floor.Floors(x, y).Any(f => !f.Steep && MathF.Abs(f.Z - p.Z) <= 26));
                    if (clearance > bestClearance || s > bestScore)
                    {
                        bestClearance = clearance;
                        bestScore = s;
                        chosen = c;
                    }
                }
            }
            chosen ??= open.OrderByDescending(c => Math.Min(survey.Openness(c), HatchClearance))
                .Cast<Spyro2ScatterFloor.Place?>().FirstOrDefault(c =>
            {
                var point = floor.Point(c!.Value);
                return Dist2(start, point) > StartClear * StartClear && eggsAt.All(q => Dist2(point, q) >= 160 * 160) && others.All(q => Dist2(point, q) >= TaskEggClear * TaskEggClear);
            });
            if (chosen is not { } place)
                throw new InvalidDataException($"{name}: no open floor holds egg {egg + 1} clear of the other objects. Make it again with another seed.");
            var at = floor.Point(place);
            var rounded = new Vector3f(MathF.Round(at.X), MathF.Round(at.Y), MathF.Round(at.Z));
            if (End(place)) ends++;
            if (survey.Raised(place)) raised++;
            if (enemies.Any(q => Dist2(at, q) < 350 * 350)) guarded++;
            if (yards.Any(q => Dist2(at, q) < 300 * 300)) byYard++;
            eggsAt.Add(rounded); others.Add(rounded);
            result.Add((egg, rounded, rnd.Next(256)));
        }
        notes.Add($"{name}'s {eggs.Count} {(eggs.Count == 1 ? "egg" : "eggs")} to pick up lie where Insomniac hides eggs: {ends} at the end of a side way, {raised} on a raised place, {guarded} by a creature, {byYard} by a sub-area doorway; all on floor with a route back to Spyro's start, away from the main way where the ground allows.");
        return result;
    }

    /// <summary>Picks floors one at a time, keeping objects apart (a grid of the places taken).</summary>
    private sealed class Placer(Spyro2ScatterFloor floor, Spyro2ScatterSurvey survey, List<Spyro2ScatterFloor.Place> cells,
        LevelRandom rnd, IReadOnlyList<int[]>? subDoors)
    {
        private const float Grid = 128;
        private static readonly float[] TrailTurns = [0, 0.32f, -0.32f, 0.64f, -0.64f];
        private readonly Dictionary<(int, int), List<(Vector3f P, string Role)>> _taken = [];
        public int Crowded { get; private set; }

        // The egg camera can look back through Spyro from either side. In Sunny
        // Villa a basket 181 units away covered the hatch. Leave the camera orbit
        // free of tall props, guards and containers, but allow loose gems nearby.
        private const float HatchClear = 240;

        private bool Clear(Vector3f p, float apart, string role)
        {
            if (YearOfTheDragonSubDoorways.InApproach(subDoors, p, role switch
                { "egg" => 128, "enemy" or "character" => 80, _ => 24 })) return false;
            int gx = (int)MathF.Floor(p.X / Grid), gy = (int)MathF.Floor(p.Y / Grid), reach = (int)MathF.Ceiling(Math.Max(apart, HatchClear) / Grid);
            for (int x = gx - reach; x <= gx + reach; x++)
                for (int y = gy - reach; y <= gy + reach; y++)
                    if (_taken.TryGetValue((x, y), out var list))
                        foreach (var (q, r) in list)
                        {
                            float need = r == role ? apart :
                                r == "egg" && role != "gem" ? HatchClear :
                                r == "doorway" ? 160 :
                                r == "fixed" ? (role == "enemy" ? 160 : 95) :
                                role == "enemy" || r == "enemy" ? 118 : role == "egg" || r == "egg" ? 90 : 60;
                            if (Dist2(p, q) < need * need) return false;
                        }
            return true;
        }

        /// <summary>Keeps others off a place given beforehand.</summary>
        public void Reserve(Vector3f p, string role) => Mark(p, role);
        public bool FreeTip(Vector3f p) => Clear(p, 144, "gem");

        private void Mark(Vector3f p, string role)
        {
            var key = ((int)MathF.Floor(p.X / Grid), (int)MathF.Floor(p.Y / Grid));
            if (!_taken.TryGetValue(key, out var list)) _taken[key] = list = [];
            list.Add((p, role));
        }

        /// <summary>Prefer well-spaced sites of the right kind. In a crowded room check the
        /// entire walk before giving up. Never drop an encounter's hard constraints.</summary>
        public Spyro2ScatterFloor.Place TakeCell(Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool>? must = null)
        {
            float minimum = role switch { "gem" => 40, "enemy" => 160, "character" => 130, "egg" => 170, _ => 72 };
            for (int pass = 0; pass < 3; pass++)
            {
                float need = pass switch { 0 => apart, 1 => Math.Max(minimum, apart / 2), _ => minimum };
                bool sweep = pass == 2;
                Spyro2ScatterFloor.Place? best = null;
                double bestScore = double.MinValue;
                int attempts = sweep ? cells.Count : 400;
                for (int k = 0; k < attempts; k++)
                {
                    var c = cells[sweep ? k : rnd.Next(cells.Count)];
                    if (!sweep && !suits(c)) continue;
                    if (must != null && !must(c)) continue;
                    if (!Clear(floor.Point(c), need, role)) continue;
                    double s = score(c);
                    if (s > bestScore) { bestScore = s; best = c; }
                }
                if (best is { } found)
                {
                    if (pass > 0) Crowded++;
                    return found;
                }
            }
            throw new InvalidDataException($"There is no safe place left for another {role} on this ground. Try a larger layout or a different seed.");
        }

        public Vector3f Take(Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool>? must = null)
        {
            var c = TakeCell(suits, score, apart, role, must);
            var p = floor.Point(c);
            Mark(p, role);
            return new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z));
        }

        /// <summary>Up to <paramref name="count"/> places in a line from <paramref name="anchor"/>, <paramref name="step"/>
        /// apart, each on reached plain floor within a small step of the one before (at least the anchor).</summary>
        public List<Vector3f> Line(Spyro2ScatterFloor.Place anchor, int count, float step, LevelRandom random)
        {
            var first = floor.Point(anchor);
            List<Vector3f> line = [new(MathF.Round(first.X), MathF.Round(first.Y), MathF.Round(first.Z))];
            Mark(first, "gem");
            var approach = survey.Approach(first);
            double angle = Math.Atan2(first.Y - approach.Y, first.X - approach.X);
            // Lead out of the approach, or back down the trail when the anchor is at a dead end.
            if (survey.Depth(anchor) > 0.72 || random.Chance(0.3)) angle += Math.PI;
            var at = first;
            for (int k = 1; k < count; k++)
            {
                // Bend around an edge or an obstacle instead of breaking a trail or crossing a gap.
                bool fitted = false;
                foreach (float turn in TrailTurns)
                {
                    double direction = angle + turn;
                    var next = new Vector3f(at.X + step * (float)Math.Cos(direction), at.Y + step * (float)Math.Sin(direction), at.Z);
                    if (floor.Under(next, 24, 24) is not { } under || survey.Openness(under) < 1) continue;
                    var p = next with { Z = floor.Point(under).Z };
                    if (Dist2(p, survey.Start) <= StartClear * StartClear || !Clear(p, 40, "gem") ||
                        floor.NearDoorway(p, 140) || !survey.ClearWalk(at, p)) continue;
                    Mark(p, "gem");
                    line.Add(new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z)));
                    at = p;
                    angle = direction + (random.NextDouble() - 0.5) * 0.36;
                    fitted = true;
                    break;
                }
                if (!fitted) break;
            }
            return line;
        }
    }
}
