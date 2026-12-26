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

    /// <summary>Objects put on a floor point, stood over it as the game has their kind (<see cref="Grounding.ObjectRest"/>): the
    /// record of many a thing is its middle (a giant snowball, an octopus, a chest's key: half in the ground when it was put on
    /// the floor itself), and the fairies and the mosquitoes fly. The places an object keeps in its own data move along
    /// (<see cref="YotdObjectChange.PlacesFollow"/>). Whoever came with a height of their own (not on the floor under them) and
    /// what <paramref name="keep"/> names stay as they are.</summary>
    internal static List<YotdPlacement> OverFloor(IEnumerable<YotdPlacement> placed, Spyro2ScatterFloor floor, string area, Func<int, bool> keep) =>
        [.. placed.Select(p => p.Role is "start" or "helper" || keep(p.Index)
            || Grounding.ObjectRest.OverFloor(Grounding.RestGame.Yotd, p.Class, area) is not (> 1 and var over)
            || floor.Under(p.Position with { Z = p.Position.Z + 8 }, 8, 24) is not { } on || MathF.Abs(floor.Point(on).Z - p.Position.Z) > 2
                ? p : p with { Position = p.Position with { Z = p.Position.Z + over } })];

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

    // Measure short walks between neighbouring loose gems in the original area.
    // Exclude vertical stacks, remote singles and positions shared by script actors.
    internal static (float Step, double SoloChance) GemPattern(IEnumerable<Vector3f> original)
    {
        var sites = original.Distinct().ToArray();
        var gaps = new List<float>();
        foreach (var a in sites)
        {
            float nearest = float.PositiveInfinity;
            foreach (var b in sites)
            {
                if (Math.Abs(a.Z - b.Z) > 80) continue;
                float d = (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
                if (d is >= 40 * 40 and <= 260 * 260) nearest = Math.Min(nearest, d);
            }
            if (float.IsFinite(nearest)) gaps.Add(MathF.Sqrt(nearest));
        }
        if (sites.Length < 4) return (152, 0.7);
        gaps.Sort();
        float step = gaps.Count < 4 ? 152 :
            Math.Clamp(MathF.Round((gaps[(gaps.Count - 1) / 2] + gaps[gaps.Count / 2]) / 2), 104, 208);
        // Translate the fraction of individual gems with no nearby neighbour
        // to the chance of a solo stop. Other stops average 2.75 gems.
        double solo = Math.Clamp(1 - gaps.Count(gap => gap <= 210) / (double)sites.Length, 0.12, 0.75);
        return (step, 2.75 * solo / (1 - solo + 2.75 * solo));
    }

    // A native egg can stay solid if Spyro walks up to its back. Sunny Villa
    // checks the angle twice (within 32 heading units) and the final approach
    // must be closer than 128 units and nearly level. Keep the original trigger.
    internal static int? EggHeading(Spyro2ScatterSurvey survey, Vector3f egg)
    {
        var floor = survey.Floor;
        egg = egg with { X = MathF.Round(egg.X), Y = MathF.Round(egg.Y), Z = MathF.Round(egg.Z) };
        int arrival = Spyro2Scatter.Facing(egg, survey.Arrival(egg));
        // Prefer the actual incoming walk. Turn a little to keep the approach
        // on this platform if the last move was a jump or a tight corner.
        foreach (int reach in new[] { 96, 64 })
        for (int k = 0; k < 16; k++)
        {
            int delta = (k + 1) / 2 * 16 * (k % 2 == 0 ? 1 : -1);
            int heading = (arrival + delta) & 255;
            double angle = heading * Math.Tau / 256;
            var p = new Vector3f(egg.X + reach * (float)Math.Cos(angle), egg.Y + reach * (float)Math.Sin(angle), egg.Z);
            if (floor.Under(p, 20, 20) is not { } foot || !survey.Reached(foot) || !floor.IsPlain(foot) ||
                !floor.IsLevel(foot) || floor.NearDoorway(p, 80)) continue;
            p = p with { Z = floor.Point(foot).Z };
            if (!floor.WallNear(p, 32, 6, 72) && survey.ClearWalk(p, egg)) return heading;
        }
        return null;
    }

    public static List<YotdPlacement> Place(IReadOnlyList<YotdAreaObject> objects, Spyro2ScatterFloor floor, Vector3f start, int heading, long seed, string name, List<string> notes,
        int? friend = null, IReadOnlyDictionary<int, (Vector3f At, int Heading)>? pinned = null, int level = -1, IReadOnlyList<DesignSpot>? landmarks = null, IEnumerable<Vector3f>? reserved = null,
        Spyro2ScatterSurvey? survey = null, IReadOnlyList<int[]>? subDoors = null, IReadOnlyList<YotdThiefChase>? chases = null, bool generated = true, Vector3f? sourceStart = null,
        Func<YotdAreaObject, Vector3f, bool>? canTalk = null, IReadOnlyList<Vector3f>? rewards = null, IReadOnlyList<Vector3f>? ends = null, Action? rewardsLater = null)
    {
        survey ??= floor.Survey(start, requireReturn: true);
        var keepClear = reserved?.ToArray();
        // Loose treasure has many more legal cells than a guard. Only when
        // every suitable guard position is taken, replay the same arrangement
        // up through the baskets, then route loose gems around the guards.
        // A small ground with many creatures may have no room for the rewards' own areas (240 units clear round each egg), or for all of them 160 apart: then the
        // plain way, as before 2026-12-23: the creatures take their places first and the eggs lie where they leave room, rather
        // than the level losing its new ground.
        bool planned = generated && LevelFeel.On;
        List<YotdPlacement>? Arrange(bool guardsFirst, bool plain)
        {
            int said = notes.Count;
            List<YotdPlacement>? made = null;
            try
            {
                made = ArrangeObjects(objects, floor, start, heading, seed, name, notes, friend, level, pinned, landmarks, keepClear,
                    survey, subDoors, chases, generated, sourceStart, guardsFirst, canTalk, plain && rewardsLater != null ? [] : rewards ?? [], ends ?? [], plain);
            }
            catch (InvalidDataException) when (planned && !(plain && guardsFirst)) { }
            if (made is null) notes.RemoveRange(said, notes.Count - said);
            return made;
        }
        const string LastSpaces = "The guards needed the last open spaces. Loose gems follow the paths around them.";
        if (Arrange(false, false) is { } usual) return usual;
        if (Arrange(true, false) is { } fitted) { notes.Add(LastSpaces); return fitted; }
        if (planned && (Arrange(false, true) ?? Arrange(true, true)) is { } plainly)
        {
            if (rewards is { Count: > 0 }) rewardsLater?.Invoke();
            notes.Add($"{name}'s new ground is small for its creatures: they took their places first, and the eggs lie where they left room.");
            return plainly;
        }
        throw new InvalidDataException($"There is no safe place left for another enemy on the ground in {name}. Try a larger layout or a different seed.");
    }

    private static List<YotdPlacement>? ArrangeObjects(IReadOnlyList<YotdAreaObject> objects, Spyro2ScatterFloor floor,
        Vector3f start, int heading, long seed, string name, List<string> notes, int? friend, int level,
        IReadOnlyDictionary<int, (Vector3f At, int Heading)>? pinned, IReadOnlyList<DesignSpot>? landmarks,
        Vector3f[]? reserved, Spyro2ScatterSurvey survey, IReadOnlyList<int[]>? subDoors,
        IReadOnlyList<YotdThiefChase>? chases, bool generated, Vector3f? sourceStart, bool guardsFirst,
        Func<YotdAreaObject, Vector3f, bool>? canTalk, IReadOnlyList<Vector3f> rewards, IReadOnlyList<Vector3f> ends, bool plain)
    {
        var cells = survey.Order.Where(c => Dist2(floor.Point(c), start) > StartClear * StartClear && !floor.NearDoorway(floor.Point(c), 160)).ToList();
        if (cells.Count == 0) throw new InvalidDataException($"The ground for {name} has no plain floor Spyro reaches from his start to put the level's objects on.");
        var rnd = new LevelRandom(seed ^ 0x594F5444);
        var placer = new Placer(floor, survey, cells, rnd, subDoors, YearOfTheDragonThiefChase.Lanes(chases));
        if (reserved != null)
            foreach (var at in reserved) placer.Reserve(at, "fixed");
        // (The places of the eggs its tasks can't give any more: chosen before, laid out after.)
        foreach (var at in rewards) placer.Reserve(at, plain ? "fixed" : "egg");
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
        bool orientEggs = generated && LevelFeel.On;
        // Each its own part of the level, as far from the others along the walk as there is room for (RewardSpread).
        List<Vector3f> wayHome = [.. result.Where(r => r.Class == 0xB6).Select(r => r.Position), .. ends];
        var spread = new RewardSpread(survey, wayHome, rewards);
        for (int i = 0; i < eggs.Count; i++)
        {
            var o = eggs[i];
            double target = eggs.Count == 1 ? 0.82 : 0.34 + 0.58 * i / (eggs.Count - 1);
            bool Suits(Spyro2ScatterFloor.Place c) => survey.Openness(c) >= 1 && !floor.WallNear(floor.Point(c), 32) && (!orientEggs || EggHeading(survey, floor.Point(c)) != null);
            double Score(Spyro2ScatterFloor.Place c) => -2.5 * Math.Abs(survey.Depth(c) - target) + (survey.Raised(c) ? 0.3 : 0) + (survey.Spot(c).At == Spyro2ScatterWhere.Corner ? 0.2 : 0)
                + (orientEggs && survey.EndOfWay(c) ? 0.6 : 0) + RewardLandmarks.Proximity(landmarks, floor.Point(c));
            Vector3f? spot = null;
            foreach (double share in orientEggs && !plain ? RewardSpread.Shares : [])
            {
                bool Apart(Spyro2ScatterFloor.Place c) => survey.Depth(c) >= 0.24 && survey.Openness(c) >= 2 && spread.Suits(c, share) && Suits(c);
                if (cells.Any(Apart) && (spot = placer.TryTake(Apart, Score, 480, "egg", Apart)) is not null) break;
            }
            var p = spot ?? placer.Take(c => survey.Depth(c) >= 0.24 && survey.Openness(c) >= 2, Score, 480, "egg", Suits);
            spread.Add(p);
            int roll = rnd.Next(256); // Keep all subsequent seeded choices stable.
            result.Add(new(o.Index, o.Class, "egg", p, orientEggs ? EggHeading(survey, p)!.Value : roll, true));
        }
        // Whoever talks to Spyro stands where there is floor for him in front of them (YearOfTheDragonTalkGround).
        Vector3f? TryPerson(YotdAreaObject o, Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool> must) =>
            (canTalk is null ? null : placer.TryTake(suits, score, apart, role, c => must(c) && canTalk(o, floor.Point(c)))) ?? placer.TryTake(suits, score, apart, role, must);
        Vector3f Person(YotdAreaObject o, Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool> must) => TryPerson(o, suits, score, apart, role, must) ?? throw Placer.OutOfSpace(role);
        // People along the walk, each at its share of the way, on a flat spot (since 2026-11-30: Moneybags is broad, and
        // the grounding pass moves people only a step, so one put on a slope stood on it).
        var people = Of("character");
        for (int i = 0; i < people.Count; i++)
        {
            double target = 0.1 + 0.8 * (i + 0.5) / people.Count;
            var p = Person(people[i], c => survey.Spot(c).At is Spyro2ScatterWhere.Open or Spyro2ScatterWhere.Wall,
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
        bool guide = generated && LevelFeel.On;
        // Enemies out in the open and on the ways, none near the start, facing the way Spyro comes.
        var enemies = Of("enemy");
        var (spacing, partners) = EncounterLayout.Measure(enemies.Select(o => o.Position).ToList());
        var sites = new Vector3f[enemies.Count];
        var originalRewards = eggs.Concat(Of("container")).Select(o => o.Position).ToList();
        List<(Vector3f At, Vector3f From)> caches = [];
        var sourceLoot = Of("gem").Concat(Of("container")).Select(o => o.Position).ToList();
        List<Vector3f> Loot() => result.Where(r => r.Role is "gem" or "container").Select(r => r.Position).ToList();
        int firstEnemy = -1;
        bool Guards(Vector3f p, (Vector3f At, Vector3f From) cache)
        {
            var (at, from) = cache;
            if (Dist2(p, at) is < 180 * 180 or > 350 * 350 || MathF.Abs(p.Z - at.Z) > 52) return false;
            // In front of the reward along its approach, with a clear walk between them.
            float dx = from.X - at.X, dy = from.Y - at.Y;
            if ((p.X - at.X) * dx + (p.Y - at.Y) * dy <= 0.55f * MathF.Sqrt((dx * dx + dy * dy) * Dist2(p, at))) return false;
            return survey.ClearWalk(p, at);
        }
        bool PlaceGuards()
        {
            var loot = Loot();
            caches = [.. result.Where(p => p.Role is "egg" or "container").Select(p => p.Position).Concat(rewards).Select(p => (p, survey.Approach(p)))];
            firstEnemy = result.Count;
            for (int i = 0; i < enemies.Count; i++)
            {
                var o = enemies[i];
                double target = 0.18 + 0.72 * (i + 0.5) / enemies.Count;
                // A guard stands on the approach, leaving the actual reward and landing clear.
                bool guard = caches.Count > 0 && originalRewards.Any(q => Dist2(o.Position, q) <= 350 * 350 &&
                    Math.Abs(o.Position.Z - q.Z) <= 90);
                bool patrol = guide && !guard && !EncounterLayout.Nearby(o.Position, sourceLoot);
                bool Safe(Spyro2ScatterFloor.Place c) => EncounterLayout.ClearStart(floor.Point(c), start, EnemyFromStart)
                    && !floor.WallNear(floor.Point(c), 48) && survey.Openness(c) >= 1
                    && SafeForHatch(floor.Point(c), o.Class, chases);
                double Score(Spyro2ScatterFloor.Place c)
                {
                    double score = -Math.Abs(survey.Depth(c) - target) + 0.14 * rnd.NextDouble();
                    var at = floor.Point(c);
                    if (patrol && EncounterLayout.Nearby(at, loot, 370)) score -= 0.25;
                    if (guard && caches.Any(q => Guards(at, q))) score += 0.34;
                    else if (!guard && caches.Any(q => Math.Abs(q.At.Z - at.Z) <= 90 && Dist2(at, q.At) <= 350 * 350)) score -= 0.16;
                    return score;
                }
                // A pair from the original level can share a room. If a broad connected floor
                // isn't available, give the second enemy its own approach on the walk.
                int partner = partners[i];
                var alongside = partner >= 0 && partner < i ? placer.Companion(sites[partner],
                    MathF.Sqrt(Dist2(o.Position, enemies[partner].Position)), Safe) : null;
                var at = alongside ?? placer.TryTake(c => survey.Spot(c).At is Spyro2ScatterWhere.Open or Spyro2ScatterWhere.Way && survey.Depth(c) >= 0.12,
                    Score, spacing, "enemy", Safe);
                // The last resort of a crowded small ground (Sgt. Byrd's Base has 45 creatures): as close as other things stand,
                // which is how the game's unnamed creatures were placed before they had their names.
                if (at is null && plain && guardsFirst) at = placer.TryTake(c => survey.Depth(c) >= 0.12, Score, 132, "other", Safe);
                if (at is not { } p) return false;
                sites[i] = p;
                caches.RemoveAll(q => Guards(p, q));
                result.Add(new(o.Index, o.Class, "enemy", p, Spyro2Scatter.Facing(p, survey.Arrival(p)), true));
            }
            return true;
        }
        if (guardsFirst && !PlaceGuards()) return null;
        var (pace, soloChance) = guide ? GemPattern(Of("gem").Select(o => o.Position)) : (56f, 0.0);
        // Use the source level's loose treasure at the entrance as a guide.
        // A bridge overhead is a different room. Reserve at least one cue for
        // a source that opens with a cutscene or a character instead of gems.
        int allowance = guide && sourceStart is { } spawn
            ? OpeningGems(Of("gem").Select(o => o.Position), spawn) : int.MaxValue;
        bool InOpening(Vector3f p) => AtEntrance(p, start);
        void Spend(Vector3f p)
        {
            if (InOpening(p)) allowance--;
        }
        // Pay the far ends of actual branches first. A gem on the way in hints
        // at the reward beyond. Leave most treasure for the main walk and stairs.
        HashSet<int> kept = []; // (In result: what marks a side way's end or the stairs stays where it is put.)
        int tips = guide ? Math.Min(14, gems.Count / 4) : Math.Min(8, gems.Count / 8);
        int clues = guide ? gems.Count / 9 : 0;
        bool Paid(Vector3f at) => result.Any(p => p.Role is "egg" or "container" &&
            (!guide || Math.Abs(at.Z - p.Position.Z) <= 60) && Dist2(p.Position, at) < 208 * 208);
        foreach (var cell in survey.Detours(landmarks, at => Dist2(at, start) > StartClear * StartClear &&
            (!guide || !InOpening(at) || allowance > 1) && placer.FreeTip(at) && !Paid(at), guide).Take(tips))
        {
            var at = floor.Point(cell);
            kept.Add(result.Count);
            int pick = Math.Min(gems.Count - 1, (int)(gems.Count * (0.45 + 0.43 * survey.Depth(cell))));
            PlaceGem(at, pick);
            if (clues > 0 && survey.ApproachGem(cell, Math.Max(144, pace)) is { } lead &&
                Dist2(lead, start) > StartClear * StartClear && !InOpening(lead) && placer.FreeTip(lead) && !Paid(lead))
            {
                kept.Add(result.Count);
                PlaceGem(lead, 0);
                clues--;
            }
        }
        void PlaceGem(Vector3f at, int pick)
        {
            var gem = gems[pick];
            gems.RemoveAt(pick);
            placer.Reserve(at, "gem");
            result.Add(new(gem.Index, gem.Class, "gem", at with { Z = MathF.Round(at.Z) }, 0, false));
            Spend(at);
        }
        if (guide)
        {
            foreach (var run in StairTrails.Find(survey, StairTrails.Budget(gems.Count),
                p => Dist2(p, start) >= 400 * 400 && placer.FreeTip(p)))
            {
                if (run.Count(InOpening) > allowance) continue;
                foreach (var at in run) { kept.Add(result.Count); PlaceGem(at, 0); }
            }
        }
        // Sample rewards by the amount of usable ground at each distance,
        // blended with route length so narrow passages still get a share.
        // Uniform depth alone packs the small initial rings around the spawn.
        var byWalk = guide ? new int[survey.Far + 1] : [];
        if (guide)
        {
            foreach (var c in cells) byWalk[survey.Walk[c]]++;
            for (int i = 1; i < byWalk.Length; i++) byWalk[i] += byWalk[i - 1];
        }
        // Match the original's progression out of the first room, rather
        // than letting every overdue group collect on the edge of that room.
        // Blend with the walk, since a corridor may double back on itself.
        var radii = guide && sourceStart is { } origin
            ? Of("gem").Select(o => MathF.Sqrt(Dist2(o.Position, origin))).Order().ToArray() : [];
        double facing = heading * Math.Tau / 256;
        double GemScore(Spyro2ScatterFloor.Place c, double target, bool first)
        {
            double progress = survey.Depth(c);
            double bonus = survey.Raised(c) ? 0.05 : 0;
            if (guide)
            {
                progress = 0.35 * progress + 0.65 * byWalk[survey.Walk[c]] / cells.Count;
                var at = floor.Point(c);
                if (radii.Length > 0)
                {
                    int index = Math.Min(radii.Length - 1, (int)(target * radii.Length));
                    float wanted = Math.Min(radii[index], 5400);
                    bonus -= Math.Abs(MathF.Sqrt(Dist2(at, start)) - wanted) / 5100;
                }
                if (InOpening(at))
                {
                    // Prefer a clear sightline ahead. A cramped level may
                    // use its opening again only if other options run out.
                    if (allowance <= 0) return -4 - Math.Abs(progress - target);
                    if (first)
                    {
                        double dx = at.X - start.X, dy = at.Y - start.Y;
                        double distance = Math.Sqrt(dx * dx + dy * dy);
                        bonus += 0.85 + 0.22 * (dx * Math.Cos(facing) + dy * Math.Sin(facing)) / Math.Max(1, distance)
                            - Math.Abs(distance - 320) / 1600;
                    }
                }
            }
            return bonus - Math.Abs(progress - target);
        }
        int g = 0;
        while (g < gems.Count)
        {
            int groupSize = !guide ? rnd.Pick<int>([1, 2, 2, 3, 3, 4, 5]) : rnd.Chance(soloChance) ? 1 : rnd.Pick<int>([2, 2, 3, 4]);
            int size = Math.Min(gems.Count - g, groupSize);
            double target = (double)(g + size / 2) / Math.Max(1, gems.Count);
            var anchor = placer.TakeCell(c => survey.Spot(c).At is not Spyro2ScatterWhere.Open || rnd.Chance(0.25), c => GemScore(c, target, g == 0), guide ? 240 : 90, "gem", c => survey.Openness(c) >= 1);
            // Give each group a steady cadence. Shorten the group at bends or gaps
            // instead of compressing it into a pile on the edge.
            float step = guide ? Math.Clamp(pace + rnd.Pick<int>([-24, -8, 0, 16, 32]), 96, 224) : pace;
            var line = placer.Line(anchor, size, step, rnd, allowance);
            foreach (var p in line) Spend(p);
            for (int k = 0; k < line.Count; k++)
                // On the floor, as the game stands its own gems (they rest on it: ObjectRest; 16 over it they floated).
                result.Add(new(gems[g + k].Index, gems[g + k].Class, "gem", line[k], 0, false));
            g += line.Count;
        }
        if (guide && !SetPieces.On) Compose();
        if (!guardsFirst && !PlaceGuards()) return null;
        // Treasure and enemies in pieces that belong to their rooms (SetPieces), the kinds of enemies at home in their areas before; else
        // the treasure in order round where it lies.
        bool pieces = false;
        if (guide && SetPieces.On)
        {
            Territories();
            pieces = Pieces();
            if (!pieces) Compose();
        }
        var loot = Loot();
        if (guide && !pieces)
        {
            var objectives = result.Where(r => r.Role == "egg").Select(r => r.Position).Concat(rewards).ToList();
            EncounterLayout.SpaceFights(seed, cells, loot, enemies.Select(e => e.Position).ToList(), sourceLoot, sites,
                i => !EncounterLayout.Nearby(sites[i], objectives), floor.Point,
                p => floor.Under(p, 24, 144) is { } c ? survey.Depth(c) : 0,
                (i, c) =>
                {
                    var p = floor.Point(c);
                    return EncounterLayout.ClearStart(p, start, EnemyFromStart) && survey.Depth(c) >= 0.14 &&
                        survey.Openness(c) >= 3 && !floor.WallNear(p, 48) && !floor.NearDoorway(p, 210) &&
                        SafeForHatch(p, enemies[i].Class, chases) && placer.FreePatrol(p);
                },
                (i, c) =>
                {
                    var p = sites[i] = placer.AddPatrol(floor.Point(c));
                    result[firstEnemy + i] = result[firstEnemy + i] with
                        { Position = p, Heading = Spyro2Scatter.Facing(p, survey.Arrival(p)) };
                }, survey.ClearWalk, survey.Arrival);
            Territories();
        }
        // One kind of enemy to an area, two where areas meet, each about where on the way its own level has it.
        void Territories()
        {
            float reach = enemies.Select(o => Dist2(o.Position, sourceStart ?? start)).DefaultIfEmpty(1).Max();
            var homes = enemies.GroupBy(o => o.Class).ToDictionary(g => g.Key, g => { var far = g.Select(o => Math.Sqrt(Dist2(o.Position, sourceStart ?? start) / Math.Max(1, reach))).Order().ToList(); return far[far.Count / 2]; });
            var who = EncounterLayout.Territories(sites, [.. enemies.Select(o => (int)o.Class)], [.. sites.Select(p => floor.Under(p, 24, 144) is { } c && survey.Reached(c) ? survey.Depth(c) : 0.5)],
                [.. enemies.Select(o => homes[o.Class])], (i, site) => SafeForHatch(sites[site], enemies[i].Class, chases), EncounterLayout.OwnKindBeside3);
            var stood = Enumerable.Range(0, enemies.Count).Select(i => result[firstEnemy + i]).ToList();
            for (int site = 0; site < who.Length; site++)
                if (who[site] != site) result[firstEnemy + site] = stood[site] with { Index = enemies[who[site]].Index, Class = enemies[who[site]].Class };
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
            var p = TryPerson(o, c => survey.Openness(c) >= 1, c => rnd.NextDouble(), 110, "other",
                c => Dist2(floor.Point(c), start) >= PeopleFromStart * PeopleFromStart)
                // (The last way before the level would lose its ground: closer to its neighbours; whoever speaks as Spyro arrives still away from the start.)
                ?? (plain && guardsFirst ? placer.TryClose(c => Dist2(floor.Point(c), start) >= (YearOfTheDragonArrivalTalk.Classes.Contains(o.Class) ? PeopleFromStart * PeopleFromStart : EnemyFromStart * EnemyFromStart), "other") : null)
                ?? throw Placer.OutOfSpace("object");
            result.Add(new(o.Index, o.Class, "other", p, YearOfTheDragonArrivalTalk.Classes.Contains(o.Class) ? YearOfTheDragonArrivalTalk.Facing(p, start) : o.Heading, true));
        }
        if (guide)
        {
            var food = result.Select((p, i) => (p, i)).Where(q => q.p.Role == "fodder").ToList();
            var buddies = EncounterLayout.Measure(Of("fodder").Select(o => o.Position).ToList()).Partners;
            var stops = EncounterLayout.RestStops(seed, start, cells, food.Select(q => q.p.Position).ToArray(),
                sites, buddies, floor.Point, survey.Depth,
                (_, c) => survey.Openness(c) >= 3 && placer.FreeAnimal(floor.Point(c)), survey.ClearWalk);
            for (int i = 0; i < food.Count; i++)
                result[food[i].i] = food[i].p with { Position = stops[i] with { Z = MathF.Round(stops[i].Z) } };
        }
        // The loose gems, what holds gems and the enemies set out in pieces (SetPieces). False: they did not all find room, and stand as they stood.
        bool Pieces()
        {
            var rows = result.Select((p, i) => (p, i)).Where(q => q.p.Role is "gem" or "container" or "enemy" && !kept.Contains(q.i)).ToList();
            var value = objects.ToDictionary(o => o.Index, o => (int)o.Byte50);
            var row = new Dictionary<SetPieces.Thing, int>();
            foreach (var (p, i) in rows)
                row[new SetPieces.Thing(p.Position, p.Role == "gem" ? -1 - value[p.Index] : p.Class, p.Role switch { "gem" => SetPieces.Role.Gem, "container" => SetPieces.Role.Holder, _ => SetPieces.Role.Enemy },
                    p.Role == "gem" ? value[p.Index] : 0)] = i;
            var before = result.ToList(); var taken = placer.Taken();
            var doors = objects.Where(o => o.Class == YearOfTheDragonTerrainCompiler.DoorwayMarker && pinned?.ContainsKey(o.Index) == true).Select(o => (pinned![o.Index].At, pinned[o.Index].Heading / 128.0 * Math.PI)).ToList();
            var ends = survey.Detours(landmarks, _ => true, true).Select(floor.Point).ToList();
            bool all = new SetPieces(survey, seed) { Doors = doors, Ends = ends, Trails = true, Opening = (InOpening, 5, true) }.Compose([.. row.Keys],
                thing => placer.Lift(result[row[thing]].Position, result[row[thing]].Role),
                (thing, at) => Dist2(at, start) > StartClear * StartClear && thing.Role switch
                {
                    SetPieces.Role.Enemy => EncounterLayout.ClearStart(at, start, EnemyFromStart) && !floor.WallNear(at, 48) && !floor.NearDoorway(at, 210) && placer.FreePiece(at)
                        && floor.Under(at, 24, 48) is { } c && survey.Depth(c) >= 0.12 && SafeForHatch(at, thing.Kind, chases),
                    SetPieces.Role.Holder => !floor.NearDoorway(at, 160) && !floor.WallNear(at, 32) && placer.FreeTreasure(at, "container"),
                    _ => !floor.NearDoorway(at, 160) && !floor.WallNear(at, 20) && placer.FreeTreasure(at, "gem"),
                },
                thing =>
                {
                    int i = row[thing];
                    var at = thing.At with { Z = MathF.Round(thing.At.Z) };
                    int turn = thing.Role switch { SetPieces.Role.Enemy => Spyro2Scatter.Facing(at, survey.Arrival(at)), SetPieces.Role.Holder when thing.Toward is { } front => Spyro2Scatter.Facing(at, front), _ => result[i].Heading };
                    result[i] = result[i] with { Position = at, Heading = turn };
                    placer.Reserve(at, result[i].Role);
                    if (thing.Role == SetPieces.Role.Enemy) sites[i - firstEnemy] = at;
                }, survey.ClearWalk);
            if (all) return true;
            result.Clear(); result.AddRange(before); placer.Restore(taken);
            for (int i = 0; i < sites.Length; i++) sites[i] = result[firstEnemy + i].Position;
            return false;
        }

        // The treasure put in order (TreasureLayout): baskets, vases and chests in little groups by walls and in corners, loose gems
        // in trails that lead to the eggs, the groups and the ends of side ways.
        void Compose()
        {
            var rows = result.Select((p, i) => (p, i)).Where(q => q.p.Role is "gem" or "container").ToList();
            var things = rows.Select(q => new TreasureLayout.Thing(q.p.Position, q.p.Class, q.p.Role == "container")).ToList();
            TreasureLayout.Compose(seed, survey, things, [.. result.Where(r => r.Role == "egg").Select(r => r.Position).Concat(rewards)], wayHome,
                [.. result.Where(r => r.Role == "enemy").Select(r => r.Position)],
                (thing, at) => Dist2(at, start) > StartClear * StartClear && !floor.NearDoorway(at, 160) && !floor.WallNear(at, thing.Holder ? 32 : 20) && !(InOpening(at) && !thing.Holder)
                    && placer.FreeTreasure(at, thing.Holder ? "container" : "gem"),
                (thing, was) => placer.Moved(was, thing.At, thing.Holder ? "container" : "gem"), TreasureLayout.Grouped3);
            for (int k = 0; k < things.Count; k++)
                if (things[k].Moved) result[rows[k].i] = rows[k].p with { Position = things[k].At with { Z = MathF.Round(things[k].At.Z) } };
        }

        if (placer.Crowded > 0) notes.Add($"The new ground of {name} is small for its {result.Count} objects: {placer.Crowded} stand closer together than the game's own levels put them.");
        return [.. result.OrderBy(r => r.Index)];
    }

    private static bool AtEntrance(Vector3f p, Vector3f origin) => Math.Abs(p.Z - origin.Z) <= 140 &&
        (p.X - origin.X) * (p.X - origin.X) + (p.Y - origin.Y) * (p.Y - origin.Y) < 960 * 960;

    internal static int OpeningGems(IEnumerable<Vector3f> positions, Vector3f start) =>
        Math.Clamp(positions.Count(p => AtEntrance(p, start)), 1, 8);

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
    // A ranged Rhynoc can still fire through the camera when the thief
    // is caught far from the egg scene. Protect the return as well as the run.
    internal static bool SafeForHatch(Vector3f at, int type, IReadOnlyList<YotdThiefChase>? chases)
    {
        if (chases == null) return true;
        float gap = type == 0x233 ? 1200 : EnemyFromStart;
        foreach (var chase in chases)
            if (chase.TwoCircuits && chase.Run.Count > 0 &&
                Math.Abs(at.Z - chase.Run[^1].Z) < 240 && Dist2(at, chase.Run[^1]) < gap * gap)
                return false;
        return true;
    }

    private const int HatchClearance = 3;

    /// <summary>Places eggs to pick up the way Insomniac's levels hide theirs (<see cref="YearOfTheDragonEverythingNew"/>): on
    /// floor Spyro reaches from his start (on foot, by a held jump or a glide), preferring the end of a side way (no floor
    /// farther along the walk round it), off the main way (the walk from the start to its farthest floor), raised places (a
    /// ledge to glide to), a sub-area doorway's yard (<paramref name="yards"/>) and a creature nearby to guard it; far from
    /// the other eggs and never in another object's place. A small clearing gives the hatch camera room before the
    /// placement is ranked as a hiding place. The same seed gives the same places.</summary>
    public static List<(int Egg, Vector3f At, int Heading)> PlaceTaskEggs(Spyro2ScatterFloor floor, Vector3f start, IReadOnlyList<int> eggs, IReadOnlyList<YotdPlacement> placed,
        IReadOnlyList<Vector3f> yards, long seed, string name, List<string> notes, IReadOnlyList<DesignSpot>? landmarks = null,
        IReadOnlyList<int[]>? subDoors = null, IReadOnlyList<YotdThiefChase>? chases = null)
    {
        List<(int, Vector3f, int)> result = [];
        if (eggs.Count == 0) return result;
        var survey = floor.Survey(start, requireReturn: true);
        var walk = survey.Walk;
        var lanes = YearOfTheDragonThiefChase.Lanes(chases);
        var open = survey.Order.Where(c => !floor.NearDoorway(floor.Point(c), 96) && lanes.Clear(floor.Point(c), 240)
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
        // Each egg its own part of the level: as far from the others along the walk as there is room for, at a way's end of its own
        // while there is one, and not beside the way home.
        var spread = new RewardSpread(survey, placed.Where(p => p.Class == 0xB6).Select(p => p.Position), eggsAt);
        foreach (int egg in eggs)
        {
            Spyro2ScatterFloor.Place? chosen = null;
            var all = cells;
            if (LevelFeel.On)
                foreach (double share in RewardSpread.Shares.Where(s => s > 0))
                {
                    cells = [.. all.Where(c => (share < RewardSpread.OwnArea || survey.EndOfWay(c)) && spread.Suits(c, share))];
                    if (cells.Count > 0 && Pick(2)) break;
                }
            cells = all;
            if (chosen is null) Pick(3);
            bool Pick(int passes)
            {
            for (int pass = 0; pass < passes && chosen is null; pass++)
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
                    if ((clearance > bestClearance || s > bestScore) && (!LevelFeel.On || EggHeading(survey, p) != null))
                    {
                        bestClearance = clearance;
                        bestScore = s;
                        chosen = c;
                    }
                }
            }
            return chosen is not null;
            }
            chosen ??= open.OrderByDescending(c => Math.Min(survey.Openness(c), HatchClearance))
                .Cast<Spyro2ScatterFloor.Place?>().FirstOrDefault(c =>
            {
                var point = floor.Point(c!.Value);
                return Dist2(start, point) > StartClear * StartClear && eggsAt.All(q => Dist2(point, q) >= 160 * 160) && others.All(q => Dist2(point, q) >= TaskEggClear * TaskEggClear) &&
                    (!LevelFeel.On || EggHeading(survey, point) != null);
            });
            if (chosen is not { } place)
                throw new InvalidDataException($"{name}: no open floor holds egg {egg + 1} clear of the other objects. Make it again with another seed.");
            var at = floor.Point(place);
            var rounded = new Vector3f(MathF.Round(at.X), MathF.Round(at.Y), MathF.Round(at.Z));
            if (End(place)) ends++;
            if (survey.Raised(place)) raised++;
            if (enemies.Any(q => Dist2(at, q) < 350 * 350)) guarded++;
            if (yards.Any(q => Dist2(at, q) < 300 * 300)) byYard++;
            eggsAt.Add(rounded); others.Add(rounded); spread.Add(rounded);
            int roll = rnd.Next(256);
            result.Add((egg, rounded, LevelFeel.On ? EggHeading(survey, at)!.Value : roll));
        }
        notes.Add($"{name}'s {eggs.Count} {(eggs.Count == 1 ? "egg" : "eggs")} to pick up lie where Insomniac hides eggs: {ends} at the end of a side way, {raised} on a raised place, {(guarded > 0 ? $"{guarded} by a creature, " : "")}{byYard} by a sub-area doorway; all on floor with a route back to Spyro's start, away from the main way where the ground allows.");
        return result;
    }

    /// <summary>Picks floors one at a time, keeping objects apart (a grid of the places taken).</summary>
    private sealed class Placer(Spyro2ScatterFloor floor, Spyro2ScatterSurvey survey, List<Spyro2ScatterFloor.Place> cells,
        LevelRandom rnd, IReadOnlyList<int[]>? subDoors, ChaseLanes lanes)
    {
        private const float Grid = 128;
        private static readonly float[] TrailTurns = [0, 0.32f, -0.32f, 0.64f, -0.64f];
        private readonly Dictionary<(int, int), List<(Vector3f P, string Role)>> _taken = [];
        public int Crowded { get; private set; }

        // The egg camera can look back through Spyro from either side. In Sunny
        // Villa a basket 181 units away covered the hatch. Leave the camera orbit
        // free of tall props, guards and containers, but allow loose gems nearby.
        private const float HatchClear = 240;

        private bool Clear(Vector3f p, float apart, string role, Vector3f? partner = null)
        {
            if (role != "gem" && !lanes.Clear(p, role switch
                { "egg" => HatchClear, "enemy" or "character" => 190, _ => 132 })) return false;
            if (YearOfTheDragonSubDoorways.InApproach(subDoors, p, role switch
                { "egg" => 128, "enemy" or "character" => 80, _ => 24 })) return false;
            int gx = (int)MathF.Floor(p.X / Grid), gy = (int)MathF.Floor(p.Y / Grid), reach = (int)MathF.Ceiling(Math.Max(apart, HatchClear) / Grid);
            for (int x = gx - reach; x <= gx + reach; x++)
                for (int y = gy - reach; y <= gy + reach; y++)
                    if (_taken.TryGetValue((x, y), out var list))
                        foreach (var (q, r) in list)
                        {
                            float need = r == "enemy" && partner is { } mate && Dist2(q, mate) < 1 ? 160 :
                                r == role ? apart :
                                r == "egg" && role != "gem" ? HatchClear :
                                r == "doorway" ? 160 :
                                r == "fixed" ? (role == "enemy" ? 160 : 95) :
                                role == "enemy" || r == "enemy" ? (_close ? 80 : 118) : role == "egg" || r == "egg" ? 90 : _close ? apart : 60;
                            if (Dist2(p, q) < need * need) return false;
                        }
            return true;
        }

        public Vector3f? Companion(Vector3f anchor, float originalGap, Func<Spyro2ScatterFloor.Place, bool> safe)
        {
            float wanted = Math.Clamp(originalGap, 168, 280);
            var from = survey.Arrival(anchor);
            float dx = from.X - anchor.X, dy = from.Y - anchor.Y;
            float length = Math.Max(1, MathF.Sqrt(dx * dx + dy * dy));
            Vector3f? best = null;
            float least = float.PositiveInfinity;
            // Prefer a pair visible together across the approach. Keep the entry path,
            // camera orbit, all other groups and each actor's immediate floor clear.
            foreach (var cell in cells)
            {
                var p = floor.Point(cell);
                float d2 = Dist2(p, anchor);
                if (d2 is < 160 * 160 or > 296 * 296 || Math.Abs(p.Z - anchor.Z) > 24) continue;
                float offset = Math.Abs(dx * (p.X - anchor.X) + dy * (p.Y - anchor.Y)) / length;
                float penalty = Math.Abs(MathF.Sqrt(d2) - wanted) + offset * 0.4f;
                if (penalty >= least || survey.Depth(cell) < 0.2 || survey.Openness(cell) < 3 ||
                    survey.Spot(cell).At is not (Spyro2ScatterWhere.Open or Spyro2ScatterWhere.Way) ||
                    !safe(cell) || !Clear(p, 320, "enemy", anchor) || !survey.ClearWalk(anchor, p)) continue;
                least = penalty;
                best = p;
            }
            if (best is not { } found) return null;
            Mark(found, "enemy");
            return new(MathF.Round(found.X), MathF.Round(found.Y), MathF.Round(found.Z));
        }

        /// <summary>Keeps others off a place given beforehand.</summary>
        public void Reserve(Vector3f p, string role) => Mark(p, role);
        public bool FreePatrol(Vector3f p) => Clear(p, 168, "enemy");
        /// <summary>Whether an enemy may stand here in a piece with others (<see cref="SetPieces"/>: two abreast stand 180 apart).</summary>
        public bool FreePiece(Vector3f p) => Clear(p, 132, "enemy");

        /// <summary>A thing put down before is taken up again.</summary>
        public void Lift(Vector3f p, string role)
        {
            if (_taken.TryGetValue(((int)MathF.Floor(p.X / Grid), (int)MathF.Floor(p.Y / Grid)), out var list) &&
                list.FindIndex(q => q.Role == role && Dist2(q.P, p) < 4) is >= 0 and var i) list.RemoveAt(i);
        }

        /// <summary>All that is put down, to be given to <see cref="Restore"/>.</summary>
        public Dictionary<(int, int), List<(Vector3f P, string Role)>> Taken() => _taken.ToDictionary(t => t.Key, t => t.Value.ToList());
        public void Restore(Dictionary<(int, int), List<(Vector3f P, string Role)>> taken)
        {
            _taken.Clear();
            foreach (var (key, list) in taken) _taken[key] = list;
        }

        public Vector3f AddPatrol(Vector3f p)
        {
            Mark(p, "enemy");
            return new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z));
        }

        public bool FreeAnimal(Vector3f p) => Clear(p, 150, "fodder") && !floor.WallNear(p, 48, 6, 80);
        public bool FreeTip(Vector3f p) => Clear(p, 144, "gem");
        public bool FreeTreasure(Vector3f p, string role) => Clear(p, role == "gem" ? 60 : 80, role);

        /// <summary>A thing put down before stands elsewhere now.</summary>
        public void Moved(Vector3f from, Vector3f to, string role)
        {
            if (_taken.TryGetValue(((int)MathF.Floor(from.X / Grid), (int)MathF.Floor(from.Y / Grid)), out var list) &&
                list.FindIndex(q => q.Role == role && Dist2(q.P, from) < 4) is >= 0 and var i) list.RemoveAt(i);
            Mark(to, role);
        }

        private void Mark(Vector3f p, string role)
        {
            var key = ((int)MathF.Floor(p.X / Grid), (int)MathF.Floor(p.Y / Grid));
            if (!_taken.TryGetValue(key, out var list)) _taken[key] = list = [];
            list.Add((p, role));
        }

        /// <summary>Prefer well-spaced sites of the right kind. In a crowded room check the
        /// entire walk before giving up. Never drop an encounter's hard constraints.</summary>
        private Spyro2ScatterFloor.Place? TryCell(Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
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
            return null;
        }

        /// <summary>The place with the most room left of those that suit, though it be close to its neighbours (at least 44 units; eggs, doorways,
        /// the thief's and the sub-areas' ways stay clear as ever); null: none.</summary>
        public Vector3f? TryClose(Func<Spyro2ScatterFloor.Place, bool> must, string role)
        {
            _close = true;
            try
            {
                foreach (float apart in new[] { 64f, 54f, 44f })
                    foreach (var c in cells)
                    {
                        if (!must(c) || !Clear(floor.Point(c), apart, role)) continue;
                        var p = floor.Point(c);
                        Mark(p, role);
                        Crowded++;
                        return new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z));
                    }
                return null;
            }
            finally { _close = false; }
        }
        private bool _close;

        public static InvalidDataException OutOfSpace(string role) =>
            new($"There is no safe place left for another {role} on this ground. Try a larger layout or a different seed.");

        public Spyro2ScatterFloor.Place TakeCell(Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool>? must = null) => TryCell(suits, score, apart, role, must) ?? throw OutOfSpace(role);

        public Vector3f Take(Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool>? must = null) => TryTake(suits, score, apart, role, must) ?? throw OutOfSpace(role);

        public Vector3f? TryTake(Func<Spyro2ScatterFloor.Place, bool> suits, Func<Spyro2ScatterFloor.Place, double> score, float apart, string role,
            Func<Spyro2ScatterFloor.Place, bool>? must = null)
        {
            if (TryCell(suits, score, apart, role, must) is not { } c) return null;
            var p = floor.Point(c);
            Mark(p, role);
            return new(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z));
        }

        /// <summary>Up to <paramref name="count"/> places in a line from <paramref name="anchor"/>, <paramref name="step"/>
        /// apart, each on reached plain floor within a small step of the one before (at least the anchor).</summary>
        public List<Vector3f> Line(Spyro2ScatterFloor.Place anchor, int count, float step, LevelRandom random, int allowance)
        {
            var first = floor.Point(anchor);
            if (AtEntrance(first, survey.Start)) allowance--;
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
                    if (Dist2(p, survey.Start) <= StartClear * StartClear || !Clear(p, Math.Min(step - 16, 112), "gem") ||
                        floor.NearDoorway(p, 140) || !survey.ClearWalk(at, p)) continue;
                    if (AtEntrance(p, survey.Start))
                    {
                        if (allowance <= 0) continue;
                        allowance--;
                    }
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
