using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a reward's place is like (<see cref="Spyro2RewardGround.Profile"/>): how far along Spyro's walk (0 at his
/// start, 1 the farthest), how high over the floor about it (the middle height of the walked floor within
/// <see cref="Spyro2RewardGround.AboutReach"/>) and over the main way (the walk from the start to its far end and to the
/// level's exit), whether Spyro reaches it on foot (steps, held jumps onto ledges, drops: no glide), a dead end, its kind
/// of place, and whether it lies near the start or on the main way.</summary>
public sealed record Spyro2RewardSpot(Vector3f At, double Depth, float Rise, float AboveWay, bool OnFoot, bool DeadEnd, Spyro2ScatterWhere Kind, bool NearStart, bool OnWay)
{
    /// <summary>A ledge: up over the floor about it, or reached only by a glide (or a climb).</summary>
    public bool Ledge => !OnFoot || Rise >= Spyro2RewardGround.LedgeRise;
}

/// <summary>A level's ground as the rewards see it: Spyro's walk from his start (<see cref="Spyro2ScatterFloor.Walk"/>), the
/// floor he reaches on foot alone, the main way through and the middle floor height about every place. Used to measure
/// where Spyro 2's own levels put their rewards (<see cref="Profile"/>; the measured shares are <see cref="Spyro2Rewards"/>'
/// targets) and to choose the spots of rewards placed on a new ground (<see cref="Spots"/>).</summary>
public sealed class Spyro2RewardGround
{
    /// <summary>The floor about a place: the walked floor within this many units.</summary>
    public const float AboutReach = 640;
    /// <summary>A place this far or more over the floor about it is a ledge: a jump up at least (a held jump reaches
    /// <see cref="SpyroMoves.MaxLedge"/>).</summary>
    public const float LedgeRise = 48;
    /// <summary>The main way is this wide (units each side of its line).</summary>
    public const float WayHalfWidth = 96;
    /// <summary>The level's way out (the exit vortex), when it has one: the main way leads to it too.</summary>
    public const int ExitClass = 426;

    public Spyro2ScatterFloor Floor { get; }
    public Spyro2ScatterSurvey Survey { get; }
    public Vector3f Start { get; }
    private readonly HashSet<Spyro2ScatterFloor.Place> _foot;
    private readonly HashSet<(int, int)> _way = [];
    private readonly List<Vector3f> _wayPoints = [];
    private readonly Dictionary<(int, int), List<Spyro2ScatterFloor.Place>> _byColumn;
    private readonly Dictionary<(int, int), float> _about = [];

    /// <param name="also">Further places Spyro reaches (a release level's gems: <see cref="Spyro2ScatterFloor.Walk"/>).</param>
    public Spyro2RewardGround(Spyro2LevelData data, IEnumerable<Vector3f>? also = null, bool requireReturn = false)
        : this(Spyro2ScatterFloor.From(data), data.Start, data.Objects, also, requireReturn) { }

    /// <summary>The ground of a floor (<see cref="Spyro2ScatterFloor"/>) with Spyro's start and the level's objects (its exit
    /// leads the main way).</summary>
    public Spyro2RewardGround(Spyro2ScatterFloor floor, Vector3f start, IEnumerable<Spyro2Object> objects, IEnumerable<Vector3f>? also = null,
        bool requireReturn = false) : this(floor, start, also, requireReturn, [.. objects.Where(o => o.Class == ExitClass && !o.Removed).Select(o => o.Position)]) { }

    /// <summary>The ground of any game's floor, with where its ways out are.</summary>
    public static Spyro2RewardGround WithExits(Spyro2ScatterFloor floor, Vector3f start, IEnumerable<Vector3f> exits, bool requireReturn = false) => new(floor, start, null, requireReturn, [.. exits]);

    private Spyro2RewardGround(Spyro2ScatterFloor floor, Vector3f start, IEnumerable<Vector3f>? also, bool requireReturn, IReadOnlyList<Vector3f> exits)
    {
        Start = start;
        Floor = floor;
        also = also?.ToList();
        Survey = Floor.Survey(start, also, requireReturn);
        _byColumn = Survey.Walk.Keys.GroupBy(p => (p.X, p.Y)).ToDictionary(g => g.Key, g => g.ToList());
        var alsoList = also?.ToList() ?? [];
        _foot = FootWalk(alsoList.Select(p => Floor.Under(p, 16, 400)).OfType<Spyro2ScatterFloor.Place>().Where(Survey.Walk.ContainsKey));
        // The main way: back from the walk's far end, and from the exit, to the start.
        if (Survey.Walk.Count > 0)
        {
            var far = Survey.Walk.MaxBy(kv => kv.Value).Key;
            Trace(far);
            foreach (var exit in exits)
                if (Floor.Under(exit, 64, 400) is { } at && Survey.Walk.ContainsKey(at)) Trace(at);
        }
        // The middle floor height about each square of four cells.
        var squares = Survey.Order.GroupBy(c => (c.X >> 2, c.Y >> 2)).ToDictionary(g => g.Key, g => g.Select(c => Floor.Point(c).Z).ToList());
        int r = (int)MathF.Ceiling(AboutReach / (Spyro2ScatterFloor.Cell * 4));
        foreach (var key in squares.Keys)
        {
            var near = new List<float>();
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                    if (dx * dx + dy * dy <= r * r && squares.TryGetValue((key.Item1 + dx, key.Item2 + dy), out var list)) near.AddRange(list);
            near.Sort();
            _about[key] = near[near.Count / 2];
        }
    }

    /// <summary>The walk's floors reached without a glide: steps up to a held jump's ledge, down any drop the walk takes
    /// (from the start, and from the further places the walk was given).</summary>
    private HashSet<Spyro2ScatterFloor.Place> FootWalk(IEnumerable<Spyro2ScatterFloor.Place> more)
    {
        var seen = new HashSet<Spyro2ScatterFloor.Place>();
        var queue = new Queue<Spyro2ScatterFloor.Place>();
        foreach (var (p, w) in Survey.Walk) if (w == 0 && seen.Add(p)) queue.Enqueue(p);
        foreach (var p in more) if (seen.Add(p)) queue.Enqueue(p);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            float z = Floor.Point(c).Z;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0 || !_byColumn.TryGetValue((c.X + dx, c.Y + dy), out var list)) continue;
                    foreach (var n in list.OrderByDescending(n => n.Layer))
                    {
                        float nz = Floor.Point(n).Z;
                        if (nz > z + SpyroMoves.MaxLedge || nz < z - Spyro2ScatterFloor.StepDown) continue;
                        float top = Math.Max(z, nz);
                        if (Floor.Blocked(n.X, n.Y, top) || dx != 0 && dy != 0 && (Floor.Blocked(c.X + dx, c.Y, top) || Floor.Blocked(c.X, c.Y + dy, top))) break;
                        if (seen.Add(n)) queue.Enqueue(n);
                        break;
                    }
                }
        }
        return seen;
    }

    /// <summary>Marks the way from a place back to the start: each step to the nearest walked floor (within a glide) with
    /// less walk.</summary>
    private void Trace(Spyro2ScatterFloor.Place from)
    {
        var c = from;
        int width = (int)MathF.Ceiling(WayHalfWidth / Spyro2ScatterFloor.Cell);
        for (int guard = 0; guard < 100_000; guard++)
        {
            _wayPoints.Add(Floor.Point(c));
            for (int dx = -width; dx <= width; dx++)
                for (int dy = -width; dy <= width; dy++)
                    if (dx * dx + dy * dy <= width * width) _way.Add((c.X + dx, c.Y + dy));
            int here = Survey.Walk[c];
            if (here == 0) return;
            Spyro2ScatterFloor.Place? next = null;
            int best = here;
            for (int r = 1; r <= 96 && next is null; r = r < 3 ? r + 1 : r * 2)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                        if (_byColumn.TryGetValue((c.X + dx, c.Y + dy), out var list))
                            foreach (var n in list)
                                if (Survey.Walk[n] < best) { best = Survey.Walk[n]; next = n; }
            if (next is not { } step) return;
            c = step;
        }
    }

    public bool OnFoot(Spyro2ScatterFloor.Place p) => _foot.Contains(p);
    public bool OnWay(Spyro2ScatterFloor.Place p) => _way.Contains((p.X, p.Y));

    /// <summary>How high a place is over the floor about it.</summary>
    public float Rise(Spyro2ScatterFloor.Place p) => Floor.Point(p).Z - (_about.TryGetValue((p.X >> 2, p.Y >> 2), out float z) ? z : Floor.Point(p).Z);

    /// <summary>How high a place is over the nearest point of the main way.</summary>
    public float AboveWay(Vector3f q)
    {
        if (_wayPoints.Count == 0) return 0;
        if (_wayBuckets.Count == 0)
            foreach (var w in _wayPoints)
            {
                var key = ((int)MathF.Floor(w.X / WayBucket), (int)MathF.Floor(w.Y / WayBucket));
                if (!_wayBuckets.TryGetValue(key, out var list)) _wayBuckets[key] = list = [];
                list.Add(w);
            }
        int bx = (int)MathF.Floor(q.X / WayBucket), by = (int)MathF.Floor(q.Y / WayBucket);
        Vector3f? best = null; float bestD = float.MaxValue;
        for (int r = 0; r < 64; r++)
        {
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !_wayBuckets.TryGetValue((bx + dx, by + dy), out var list)) continue;
                    foreach (var w in list)
                    {
                        float d = (w.X - q.X) * (w.X - q.X) + (w.Y - q.Y) * (w.Y - q.Y);
                        if (d < bestD) { bestD = d; best = w; }
                    }
                }
            // Once found, one more ring settles it (a nearer point lies at most a ring further out).
            if (best is not null && MathF.Sqrt(bestD) < r * WayBucket) break;
        }
        return best is { } n ? q.Z - n.Z : 0;
    }
    private const float WayBucket = 256;
    private readonly Dictionary<(int, int), List<Vector3f>> _wayBuckets = [];

    /// <summary>A dead end: no walked floor within five cells (at about its height) lies farther along the walk.</summary>
    public bool DeadEnd(Spyro2ScatterFloor.Place c)
    {
        int here = Survey.Walk[c];
        float z = Floor.Point(c).Z;
        for (int dx = -5; dx <= 5; dx++)
            for (int dy = -5; dy <= 5; dy++)
                if (_byColumn.TryGetValue((c.X + dx, c.Y + dy), out var list) && list.Any(n => Survey.Walk[n] > here && MathF.Abs(Floor.Point(n).Z - z) < 200)) return false;
        return true;
    }

    /// <summary>The profile of a walked place.</summary>
    public Spyro2RewardSpot Spot(Spyro2ScatterFloor.Place c)
    {
        var q = Floor.Point(c);
        return new(q, Survey.Depth(c), Rise(c), AboveWay(q), OnFoot(c), DeadEnd(c), Survey.Spot(c).At, Dist(q, Start) < Spyro2Rewards.ClearOfStart, OnWay(c));
    }

    /// <summary>The profile of the place of each of <paramref name="things"/> (the walked floor under it; null: Spyro's walk
    /// doesn't reach it).</summary>
    public static List<Spyro2RewardSpot?> Profile(Spyro2LevelData data, IEnumerable<Vector3f> things, IEnumerable<Vector3f>? also = null)
    {
        var ground = new Spyro2RewardGround(data, also);
        return [.. things.Select(t => ground.Floor.Under(t, 64, 400) is { } at && ground.Survey.Walk.ContainsKey(at) ? ground.Spot(at) : null)];
    }

    // ---- Choosing spots (Spyro2Rewards.Place) ----

    /// <summary>The share of rewards that sit on a ledge (measured: 24% of Spyro 2's reward givers and free orbs that its
    /// walk reaches stand a jump or more over the floor about them or a glide away; the rest stand on reachable ground off
    /// the main way).</summary>
    public const double LedgeShare = 0.24;
    /// <summary>How far along the walk rewards sit, as the inverse of its spread: (share of rewards, depth). From Spyro 2's
    /// own (quartiles 0.25 / 0.59 / 0.72, nine in ten before 0.87), with the start's greeters left out (a placed reward
    /// never stands near the start).</summary>
    public static readonly (double Share, double Depth)[] DepthSpread = [(0, 0.25), (0.25, 0.42), (0.5, 0.6), (0.75, 0.75), (1, 0.95)];
    /// <summary>What each stage of the search allows, strictest first: a reward finds no spot by one stage's rules, the
    /// next's are tried (the spot found keeps its stage).</summary>
    public static readonly string[] Stages =
    [
        "as Spyro 2 hides them (its height and depth, off the main way)",
        "either height",
        "on narrow ways too, closer to the others",
        "anywhere on the walk away from the start",
    ];
    public const double MinDepth = 0.2;

    /// <summary>Spyro 2's own rewards stand at most about this high over the main way (nine in ten: 384, three in four: 160;
    /// one in five 200 or more); a spot higher than this counts against it, the more the higher.</summary>
    public const float HighOverWay = 400;

    /// <summary>The room kept round a reward's place.</summary>
    public const float KeptRoom = 88;

    private sealed record Candidate(Spyro2ScatterFloor.Place Place, Vector3f At, double Depth, bool Ledge, bool OnFoot, float Rise, bool DeadEnd,
        Spyro2ScatterWhere Kind, int Open, float FromStart, bool OnWay, int Guards, float AboveWay);

    /// <summary>Where a depth of the spread falls (<see cref="DepthSpread"/>), for a share between 0 and 1.</summary>
    public static double DepthAt(double share)
    {
        share = Math.Clamp(share, 0, 1);
        for (int i = 1; i < DepthSpread.Length; i++)
            if (share <= DepthSpread[i].Share)
            {
                var (s0, d0) = DepthSpread[i - 1]; var (s1, d1) = DepthSpread[i];
                return d0 + (d1 - d0) * (share - s0) / (s1 - s0);
            }
        return DepthSpread[^1].Depth;
    }

    /// <summary>Spots for <paramref name="count"/> rewards (floor points, the kind of place in words, the stage that let it
    /// in: <see cref="Stages"/>), as Spyro 2 places its own: <see cref="LedgeShare"/> of them on ledges, the rest on reachable
    /// ground; their depths spread as <see cref="DepthSpread"/>; each preferring a dead end, a corner or a wall, and enemies
    /// near by; never on another object (<paramref name="things"/>, <paramref name="avoid"/>), by a doorway, near the start
    /// or on the main way. A reward that finds no spot by those rules tries the next stage's; one that finds none at all is
    /// left out of the list (fewer spots than asked). Cutscenes prefer open ground away from enemies so the player can see the scene.
    /// The same seed gives the same spots.</summary>
    public List<(Vector3f At, string Where, int Stage)> Spots(int count, long seed, IEnumerable<Spyro2Object> things, IEnumerable<Vector3f>? avoid = null,
        IReadOnlyList<DesignSpot>? landmarks = null, bool forCutscene = false,
        (Spyro2Level Level, Spyro2LevelEdits Edits)? routes = null, IReadOnlyList<Vector3f>? kept = null)
    {
        var lanes = routes is { } r ? Spyro2LampChase.Lanes(r.Level, r.Edits) : null;
        return Spots(count, seed, things.Where(o => !o.Removed && o.Position.Z > -4096).Select(o => (o.Position,
                o.Class == ExitClass ? Thing.Exit : o.Class == Spyro2ObjectImport.OrbGiver || Spyro2Classes.Find(o.Class).Category is Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman ? Thing.Reward
                : Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Enemy ? Thing.Enemy : Thing.Other)), avoid, landmarks, forCutscene, lanes == null ? null : lanes.Clear, kept);
    }

    /// <summary>What a level's object is to a reward: an enemy near it guards it, and it keeps away from the way out and from the other rewards.</summary>
    public enum Thing { Other, Enemy, Exit, Reward }

    /// <summary>The same for any game's objects. <paramref name="free"/>: whether a place is this far (editor units) from the ways a chase takes.</summary>
    public List<(Vector3f At, string Where, int Stage)> Spots(int count, long seed, IEnumerable<(Vector3f At, Thing What)> things, IEnumerable<Vector3f>? avoid,
        IReadOnlyList<DesignSpot>? landmarks, bool forCutscene, Func<Vector3f, float, bool>? free, IReadOnlyList<Vector3f>? kept = null)
    {
        var rng = new Random((int)(seed % int.MaxValue) ^ 0x5EED2);
        var taken = new HashSet<(int, int)>();
        int clear = (int)MathF.Ceiling(Spyro2Rewards.ClearOfObjects / Spyro2ScatterFloor.Cell);
        void Take(Vector3f p) { var (cx, cy) = Spyro2ScatterFloor.CellOf(p.X, p.Y); for (int dx = -clear; dx <= clear; dx++) for (int dy = -clear; dy <= clear; dy++) taken.Add((cx + dx, cy + dy)); }
        var live = things.ToList();
        foreach (var o in live) Take(o.At);
        foreach (var p in avoid ?? []) Take(p);
        var enemies = live.Where(o => o.What == Thing.Enemy).Select(o => o.At).ToList();
        var all = new List<(Candidate C, double Tie, float Landmark)>();
        foreach (var c in Survey.Order)
        {
            var q = Floor.Point(c);
            if (taken.Contains((c.X, c.Y)) || Floor.NearDoorway(q, Spyro2Rewards.ClearOfDoorways)
                || free?.Invoke(q, forCutscene ? 240 : 160) == false) continue;
            float fromStart = Dist(q, Start);
            if (fromStart < Spyro2Rewards.ClearOfStart / 2) continue;
            bool foot = OnFoot(c);
            float rise = Rise(c);
            all.Add((new Candidate(c, q, Survey.Depth(c), !foot || rise >= LedgeRise, foot, rise, DeadEnd(c), Survey.Spot(c).At, Floor.Openness(c, forCutscene ? 6 : 2),
                fromStart, OnWay(c), enemies.Count(e => Dist(e, q) < 500), AboveWay(q)), rng.NextDouble(), RewardLandmarks.Proximity(landmarks, q)));
        }
        bool Quiet(Candidate c) => !forCutscene || c.Guards == 0 && c.Open >= 4;
        // A reward is what a side way is for: its end counts for as much as a third of the level's length.
        double AtEnd(Candidate c) => LevelFeel.On && !forCutscene && Survey.EndOfWay(c.Place) ? 0.9 : 0;
        var stages = new Dictionary<Vector3f, int>();
        int Stage(Vector3f p)
        {
            if (stages.TryGetValue(p, out int known)) return known;
            return stages[p] = RewardLandmarks.StageRoom(p, (x, y) =>
                Floor.Floors(x, y).Any(f => !f.Steep && MathF.Abs(f.Z - p.Z) <= 26));
        }
        bool Allowed(Candidate c, int stage, bool? ledge) => stage switch
        {
            0 => c.Depth >= MinDepth && c.FromStart >= Spyro2Rewards.ClearOfStart && !c.OnWay && c.Kind != Spyro2ScatterWhere.Way && c.Open >= 1 && c.Ledge == ledge && Quiet(c),
            1 => c.Depth >= MinDepth && c.FromStart >= Spyro2Rewards.ClearOfStart && !c.OnWay && c.Kind != Spyro2ScatterWhere.Way && c.Open >= 1 && Quiet(c),
            2 => c.Depth >= MinDepth / 2 && c.FromStart >= Spyro2Rewards.ClearOfStart && !c.OnWay && c.Open >= 1,
            _ => true,
        };
        float[] apart = [Spyro2Rewards.Apart, Spyro2Rewards.Apart, Spyro2Rewards.Apart / 2, Spyro2Rewards.Apart / 4];
        // Which rewards sit on ledges and how deep each is wanted (spread evenly over the measured depths, in a seeded order).
        int ledges = Math.Min(count, (int)Math.Floor(count * LedgeShare + rng.NextDouble()));
        var wants = Enumerable.Range(0, count).Select(i => (Ledge: i < ledges, Depth: DepthAt((i + rng.NextDouble()) / count))).OrderBy(_ => rng.Next()).ToList();
        // Each reward its own part of the level: as far from the others along the walk as there is room for, and not beside the
        // level's end. (A straight distance alone put three into one large room.) The end of a way of its own as long as there is
        // one far enough from the others; the two strictest stages differ only in the height wanted, which gives way to both.
        double[] shares = LevelFeel.On ? RewardSpread.Shares : [0];
        var tries = shares.SelectMany(share => share >= RewardSpread.OwnArea && !forCutscene ? new[] { (Stage: 0, Share: share, End: true), (1, share, true), (0, share, false), (1, share, false) } : [(0, share, false), (1, share, false)])
            .Concat(shares.Select(share => (2, share, false))).Append((3, 0, false)).ToList();
        var ends = live.Where(o => o.What == Thing.Exit).Select(o => o.At).ToList();
        var before = live.Where(o => o.What == Thing.Reward).Select(o => o.At).ToList();
        // A first choice in the middle can leave no room for the rest: then from the far end, then from the near one.
        var best = Choose(wants);
        if (LevelFeel.On && best.Least < RewardSpread.OwnArea && count > 1)
            foreach (var order in new[] { wants.OrderByDescending(w => w.Depth), wants.OrderBy(w => w.Depth) })
                if (Choose([.. order]) is var other && other.Chosen.Count >= best.Chosen.Count && other.Least > best.Least + 0.02) best = other;
        return best.Chosen;

        (List<(Vector3f At, string Where, int Stage)> Chosen, double Least) Choose(List<(bool Ledge, double Depth)> wanted)
        {
            List<(Vector3f At, string Where, int Stage)> chosen = [];
            var spread = new RewardSpread(Survey, ends, before);
            double least = 1;
            void Add(Vector3f at, Spyro2ScatterFloor.Place place, string where, int stage)
            {
                least = Math.Min(least, spread.Nearest(place));
                chosen.Add((at, where, stage));
                spread.Add(at);
            }
            // First the places kept free for them when the level was arranged (its gems lead there and its enemies stand before them).
            foreach (var at in kept ?? [])
                if (chosen.Count < count && Floor.Under(at, 24, 48) is { } c && Survey.Reached(c) && live.All(o => MathF.Abs(o.At.Z - at.Z) > 200 || Dist(o.At, at) >= KeptRoom)
                    && free?.Invoke(at, 160) != false)
                    Add(at, c, Words(new Candidate(c, at, Survey.Depth(c), !OnFoot(c) || Rise(c) >= LedgeRise, OnFoot(c), Rise(c), DeadEnd(c), Survey.Spot(c).At, Floor.Openness(c, 2),
                        Dist(at, Start), OnWay(c), enemies.Count(e => Dist(e, at) < 500), AboveWay(at))), 0);
            foreach (var (ledge, depth) in wanted.Skip(chosen.Count))
            {
                foreach (var (stage, share, end) in tries)
                {
                    Candidate? best = null; double bestScore = double.MinValue;
                    foreach (var (c, tie, landmark) in all)
                    {
                        if (!Allowed(c, stage, ledge) || chosen.Any(x => Dist(x.At, c.At) < apart[stage]) || end && landmark < 0.5f && !Survey.EndOfWay(c.Place) || !spread.Suits(c.Place, share)) continue;
                        double company = forCutscene ? c.Open * 0.45 + Stage(c.At) * 0.38 - c.Guards * 1.25 : Math.Min(c.Guards, 2) * 0.15;
                        double score = -3 * Math.Abs(c.Depth - depth) + (c.DeadEnd ? 0.6 : 0) + c.Kind switch { Spyro2ScatterWhere.Corner => 0.25, Spyro2ScatterWhere.Wall => 0.15, _ => 0 }
                            + company + AtEnd(c) - Math.Max(0, c.AboveWay - HighOverWay) / 300 + 0.5 * tie + 1.4 * landmark;
                        if (score > bestScore) { bestScore = score; best = c; }
                    }
                    if (best is null) continue;
                    Add(best.At, best.Place, Words(best), stage);
                    break;
                }
            }
            return (chosen, least);
        }
    }

    private static string Words(Candidate c)
    {
        string where = c.Ledge ? (c.OnFoot ? "a raised ledge" : "a ledge reached with a glide") : c.DeadEnd ? "a dead end" : c.Kind switch
        {
            Spyro2ScatterWhere.Corner => "a corner",
            Spyro2ScatterWhere.Wall => "the foot of a wall",
            Spyro2ScatterWhere.Way => "a narrow way",
            Spyro2ScatterWhere.Raised => "a rise",
            _ => "open ground",
        };
        return c.Guards > 0 ? where + ", by enemies" : where;
    }

    internal static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
