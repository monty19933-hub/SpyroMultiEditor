using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Generation;

/// <summary>Sets a new ground's treasure and enemies out in pieces that belong to the room they are in, as the games' own levels
/// do (owner, 2026-12-25: "the objects are still so randomly scattered"; the levels of Spyro 2 seen from above beside ours): a
/// pair at both sides of a way in, an even row along a wall, an arc at the back of a side room, a ring round a platform with
/// baskets in its middle, chests round a building, enemies two abreast across the way or one before the treasure. A piece is of
/// one kind and one colour, its steps are even, and it lies about the room's own axis, from the way in to the back. What was
/// chosen before (how much of everything, and about where along the level) stays: only the places within the rooms change.
/// Nothing is added or taken away. The same seed gives the same places.</summary>
internal sealed class SetPieces
{
    /// <summary>The placement as it was before (for the tests' pinned levels, and the environment's SPYRO_SET_PIECES=0 for before pictures).</summary>
    [ThreadStatic] internal static bool Off;
    /// <summary>Why the last layout on this thread was given up (for the tools).</summary>
    [ThreadStatic] internal static string? LastFailure;
    /// <summary>What the last layout on this thread set down, by role: how many of each piece and of how many members (for the tools).</summary>
    [ThreadStatic] internal static string? LastPieces;
    internal static bool On => !Off && LevelFeel.On && !EnvOff;
    private static readonly bool EnvOff = Environment.GetEnvironmentVariable("SPYRO_SET_PIECES") == "0";

    internal enum Role { Gem, Holder, Enemy }

    /// <summary>One thing on its floor point.</summary>
    internal sealed class Thing(Vector3f at, int kind, Role role, int worth = 0)
    {
        public Vector3f At { get; internal set; } = at;
        public int Kind { get; } = kind;
        public Role Role { get; } = role;
        /// <summary>A gem's worth where its kind says it (else 0: the colours are dealt out afterwards, one to a piece).</summary>
        public int Worth { get; } = worth;
        public bool Moved { get; internal set; }
        /// <summary>The piece it belongs to (0: none), and what kind of piece that is.</summary>
        public int Group { get; internal set; }
        public string Piece { get; internal set; } = "";
        /// <summary>Where a chest's front is turned.</summary>
        public Vector3f? Toward { get; internal set; }
    }

    /// <summary>A round piece of open floor (or, <see cref="Hole"/>, a building, pillar or pit with floor all round): its middle, how far the
    /// floor goes in each direction, the ways out of it, and its axis: from the way Spyro comes to the back.</summary>
    internal sealed class Room
    {
        public Vector3f C;
        public float R;
        public required float[] D;
        public bool Hole;
        public double Depth, In, Axis;
        /// <summary>Whether there is a wall at the back (else the axis leads on to another way out).</summary>
        public bool Closed;
        public List<(int From, int To)> Gaps = [], Walls = [];
        public int Pieces;
        public readonly List<string> Used = [];
    }

    private const int Samples = 96;
    private const float Turn = MathF.Tau / Samples;

    private readonly Spyro2ScatterSurvey _survey;
    private readonly Spyro2ScatterFloor _floor;
    private readonly LevelRandom _rnd;
    internal List<Room> Rooms { get; }
    /// <summary>A homeworld's doorways: a point in the opening's middle and the way it looks (radians). A pair stands before each at the foot of its steps.</summary>
    internal List<(Vector3f At, double Front)> Doors { get; init; } = [];
    /// <summary>The ends of the ways that lead nowhere else, the farthest first: each gets a piece of treasure.</summary>
    internal List<Vector3f> Ends { get; init; } = [];
    /// <summary>What lies about the start, how many loose gems may lie there, and whether a few should (the first thing Spyro sees).</summary>
    internal (Func<Vector3f, bool> Near, int Most, bool Cue)? Opening { get; init; }
    /// <summary>Whether gems are laid in trails along the ways between the rooms (Spyro the Dragon's levels have theirs already).</summary>
    internal bool Trails { get; init; }

    internal SetPieces(Spyro2ScatterSurvey survey, long seed)
    {
        _survey = survey; _floor = survey.Floor; _rnd = new(seed ^ 0x53455450);
        Rooms = FindRooms();
    }

    private static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    internal static float Gap(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    private Vector3f? Ground(float x, float y, float z)
    {
        if (_floor.Under(new(x, y, z + 24), 0, 48) is not { } u || !_floor.IsPlain(u) || !_floor.IsLevel(u) || !_survey.Reached(u)) return null;
        return new(x, y, _floor.Point(u).Z);
    }

    /// <summary>The open floor in circles, the widest first, and what stands in the middle of floor.</summary>
    private List<Room> FindRooms()
    {
        // How far each floor cell is from the nearest that is none (a wall, a drop, a step, water).
        var order = _survey.Order;
        var column = order.GroupBy(c => (c.X, c.Y)).ToDictionary(g => g.Key, g => g.ToList());
        Spyro2ScatterFloor.Place? Beside(Spyro2ScatterFloor.Place c, int dx, int dy)
        {
            if (!column.TryGetValue((c.X + dx, c.Y + dy), out var list)) return null;
            float z = _floor.Point(c).Z;
            foreach (var n in list) if (MathF.Abs(_floor.Point(n).Z - z) <= 20) return n;
            return null;
        }
        var far = new Dictionary<Spyro2ScatterFloor.Place, float>();
        var queue = new PriorityQueue<Spyro2ScatterFloor.Place, (float, int, int, int)>();
        foreach (var c in order)
        {
            bool edge = false;
            for (int dx = -1; dx <= 1 && !edge; dx++) for (int dy = -1; dy <= 1 && !edge; dy++) edge = (dx != 0 || dy != 0) && Beside(c, dx, dy) == null;
            if (edge) { far[c] = 0.5f; queue.Enqueue(c, (0.5f, c.X, c.Y, c.Layer)); }
        }
        while (queue.TryDequeue(out var c, out var key))
        {
            if (key.Item1 > far[c]) continue;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if ((dx != 0 || dy != 0) && Beside(c, dx, dy) is { } n && key.Item1 + (dx != 0 && dy != 0 ? 1.4142f : 1) is var d && d < far.GetValueOrDefault(n, float.MaxValue))
                    { far[n] = d; queue.Enqueue(n, (d, n.X, n.Y, n.Layer)); }
        }
        List<Room> rooms = [];
        foreach (var (c, d) in far.OrderByDescending(f => f.Value).ThenBy(f => f.Key.X).ThenBy(f => f.Key.Y).ThenBy(f => f.Key.Layer))
        {
            if (d < 2.6f || rooms.Count >= 90) break;
            var at = _floor.Point(c);
            if (rooms.Any(r => MathF.Abs(r.C.Z - at.Z) < 90 && Flat(r.C, at) < 1.12f * r.R + 40)) continue;
            // (The middle of the widest cells about, not the first of them.)
            var about = far.Where(f => f.Value >= d - 0.45f && MathF.Abs(f.Key.X - c.X) <= 4 && MathF.Abs(f.Key.Y - c.Y) <= 4 && MathF.Abs(_floor.Point(f.Key).Z - at.Z) <= 20).Select(f => _floor.Point(f.Key)).ToList();
            var middle = Ground(about.Average(p => p.X), about.Average(p => p.Y), at.Z) ?? at;
            rooms.Add(Shape(middle, d * Spyro2ScatterFloor.Cell, hole: false, _survey.Depth(c)));
        }
        // Buildings, pillars, ponds and pits with floor all round: no floor of the same storey for at most some ten cells across.
        var seen = new HashSet<(int, int, int)>();
        foreach (var c in order)
        {
            var from = _floor.Point(c);
            for (int side = 0; side < 4; side++)
            {
                var (sx, sy) = side switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
                int storey = (int)MathF.Round(from.Z / 64);
                if (Beside(c, sx, sy) != null || seen.Contains((c.X + sx, c.Y + sy, storey))) continue;
                List<(int X, int Y)> hole = [(c.X + sx, c.Y + sy)];
                HashSet<(int, int)> mine = [hole[0]];
                bool open = false;
                for (int k = 0; k < hole.Count && !open; k++)
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var n = (X: hole[k].X + dx, Y: hole[k].Y + dy);
                        if (mine.Contains(n) || column.TryGetValue(n, out var there) && there.Any(p => MathF.Abs(_floor.Point(p).Z - from.Z) <= 30)) continue;
                        mine.Add(n); hole.Add(n);
                        if (hole.Count > 240) { open = true; break; }
                    }
                foreach (var h in mine) seen.Add((h.Item1, h.Item2, storey));
                if (open || hole.Count < 4) continue;
                float x = (float)(hole.Average(h => h.X) + 0.5) * Spyro2ScatterFloor.Cell, y = (float)(hole.Average(h => h.Y) + 0.5) * Spyro2ScatterFloor.Cell;
                float r = MathF.Sqrt(hole.Count / MathF.PI) * Spyro2ScatterFloor.Cell;
                if (hole.Max(h => MathF.Max(MathF.Abs(h.X * 32 + 16 - x), MathF.Abs(h.Y * 32 + 16 - y))) > 1.9f * r + 32) continue;
                if (rooms.Any(q => q.Hole && Flat(q.C, new(x, y, 0)) < 100 && MathF.Abs(q.C.Z - from.Z) < 90)) continue;
                rooms.Add(Shape(new(x, y, from.Z), r, hole: true, _survey.Depth(c)));
            }
        }
        return rooms;
    }

    private Room Shape(Vector3f c, float r, bool hole, double depth)
    {
        var d = new float[Samples];
        float most = hole ? 2.2f * r + 96 : 2 * r + 64;
        for (int k = 0; k < Samples; k++)
        {
            var (sin, cos) = MathF.SinCos(k * Turn);
            float z = c.Z, s = 16;
            if (hole)
            {
                // Out to the first floor past the thing.
                for (; s <= most; s += 12) if (Ground(c.X + s * cos, c.Y + s * sin, z) != null && Ground(c.X + (s + 40) * cos, c.Y + (s + 40) * sin, z) != null) break;
                d[k] = s <= most ? s : -1;
                continue;
            }
            for (; s <= most; s += 12)
            {
                if (Ground(c.X + s * cos, c.Y + s * sin, z) is not { } p || MathF.Abs(p.Z - z) > 20) break;
                z = p.Z;
            }
            d[k] = s - 8;
        }
        var room = new Room { C = c, R = r, D = d, Hole = hole, Depth = depth };
        // The way in: where the walk from the start enters the circle.
        var here = hole ? Enumerable.Range(0, Samples).Where(k => d[k] > 0).Select(k => Edge(room, k, 40)).OrderBy(p => _floor.Under(p, 24, 48) is { } u && _survey.Walk.TryGetValue(u, out int w) ? w : int.MaxValue).FirstOrDefault(c) : c;
        var entry = here;
        if (!hole && _floor.Under(c, 24, 48) is { } mid)
            foreach (var step in _survey.WayBack(mid)) { entry = _floor.Point(step); if (Flat(entry, c) > 1.15f * r + 30) break; }
        room.In = MathF.Atan2(entry.Y - c.Y, entry.X - c.X);
        if (Flat(entry, c) < 24) room.In = _rnd.NextDouble() * Math.Tau;
        for (int pass = 0; pass < 2; pass++)
        {
            // Runs of directions the floor goes on in, and of those it ends in.
            var list = pass == 0 ? room.Gaps : room.Walls;
            bool Is(int k) => hole ? d[Wrap(k)] > 0 == (pass == 1) : d[Wrap(k)] >= 1.62f * r + 24 == (pass == 0);
            int start = Enumerable.Range(0, Samples).FirstOrDefault(k => Is(k) && !Is(k - 1), -1);
            if (start < 0) { if (Is(0)) list.Add((0, Samples - 1)); continue; }
            for (int k = start; k < start + Samples;)
            {
                if (!Is(k)) { k++; continue; }
                int to = k; while (to + 1 < start + Samples && Is(to + 1)) to++;
                if (to - k >= 1) list.Add((k, to));
                k = to + 1;
            }
        }
        // The axis: to the wall over against the way in, square to it; where the floor goes on there, along the way.
        double back = room.In + Math.PI;
        int b = Sample(back);
        room.Closed = hole || Enumerable.Range(-6, 13).All(k => d[Wrap(b + k)] is > 0 and var x && x < 1.62f * r + 24);
        if (!hole && room.Closed)
        {
            var p = Edge(room, b - 7, 0); var q = Edge(room, b + 7, 0);
            double square = Math.Atan2(q.X - p.X, -(q.Y - p.Y)) + Math.PI;
            double off = Math.IEEERemainder(square - back, Math.Tau);
            if (Math.Abs(off) < 0.55) back += off;
        }
        else if (!hole && room.Gaps.Count > 1)
        {
            var on = room.Gaps.Select(g => (g.From + g.To) / 2.0 * Turn).Select(a => (A: a, Off: Math.Abs(Math.IEEERemainder(a - back, Math.Tau)))).OrderBy(g => g.Off).First();
            if (on.Off < 0.9) back = on.A;
        }
        room.Axis = back;
        return room;
    }

    private static int Wrap(int k) => (k % Samples + Samples) % Samples;
    private static int Sample(double angle) => Wrap((int)Math.Round(angle / Turn));

    /// <summary>A place on a room's edge in a direction, so far in from it (for a hole: out from it), the edge smoothed over a few directions.</summary>
    private static Vector3f Edge(Room r, double k, float inset)
    {
        int at = (int)Math.Floor(k); float sum = 0; int n = 0;
        float own = r.D[Wrap((int)Math.Round(k))];
        for (int j = -4; j <= 5; j++) { float d = r.D[Wrap(at + j)]; if (d > 0 && MathF.Abs(d - own) < 48) { sum += d; n++; } }
        float edge = n > 0 ? sum / n : own;
        var (sin, cos) = MathF.SinCos((float)k * Turn);
        float reach = r.Hole ? edge + inset : edge - inset;
        return new(r.C.X + reach * cos, r.C.Y + reach * sin, r.C.Z);
    }

    /// <summary>Places at even steps along a room's edge about a direction (null: the edge does not go on so far).</summary>
    private static List<Vector3f>? Along(Room r, double middle, int count, float step, float inset, (int From, int To)? within = null)
    {
        double k0 = middle / Turn;
        List<Vector3f> right = [], left = [];
        for (int way = -1; way <= 1; way += 2)
        {
            var list = way > 0 ? left : right;
            var last = Edge(r, k0, inset);
            float next = count % 2 == 1 ? step : step / 2, along = 0;
            int want = count / 2;
            for (double k = k0 + way * 0.25; list.Count < want && Math.Abs(k - k0) < Samples / 2.0 - 1; k += way * 0.25)
            {
                float edge = r.D[Wrap((int)Math.Round(k))];
                if (edge <= 0 || !r.Hole && edge >= 1.62f * r.R + 24) return null;
                if (within is { } w && (k < w.From - 0.5 || k > w.To + 0.5)) return null;
                var p = Edge(r, k, inset);
                float hop = Flat(p, last);
                if (hop > 40) return null;
                along += hop; last = p;
                if (along >= next) { list.Add(p); next += step; }
            }
            if (list.Count < want) return null;
        }
        right.Reverse();
        List<Vector3f> all = count % 2 == 1 ? [.. right, Edge(r, k0, inset), .. left] : [.. right, .. left];
        // (Nearly straight: straight.)
        if (all.Count > 2)
        {
            Vector3f a = all[0], b = all[^1];
            float length = Flat(a, b);
            if (length > 1 && all.All(p => MathF.Abs((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X)) / length < 14 + 0.05f * length))
                for (int k = 1; k < all.Count - 1; k++) { float t = k / (float)(all.Count - 1); all[k] = new(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), all[k].Z); }
        }
        return all;
    }

    private static Vector3f Polar(Room r, double angle, double reach) => new((float)(r.C.X + reach * Math.Cos(angle)), (float)(r.C.Y + reach * Math.Sin(angle)), r.C.Z);

    /// <summary>A piece that would fit a room: where its members stand, and where its chests' fronts are turned.</summary>
    internal sealed record Candidate(string Name, List<Vector3f> Places, double Worth, Vector3f Toward);

    /// <summary>All the pieces of a kind of thing a room has places for, before anything is known of what stands there.</summary>
    internal IEnumerable<Candidate> Pieces(Room r, Role role)
    {
        float inset = role switch { Role.Gem => 56, Role.Holder => 66, _ => 96 }, step = role switch { Role.Gem => 116, Role.Holder => 100, _ => 190 };
        double side = r.Axis + Math.PI / 2;
        Vector3f Off(double along, double across) => new((float)(r.C.X + along * Math.Cos(r.Axis) + across * Math.Cos(side)), (float)(r.C.Y + along * Math.Sin(r.Axis) + across * Math.Sin(side)), r.C.Z);
        var gate = Polar(r, r.In, r.R);
        List<Vector3f> Ring(int n, double reach, double phase) => [.. Enumerable.Range(0, n).Select(k => Polar(r, phase + k * Math.Tau / n, reach))];
        if (r.Hole)
        {
            // Round a building or a pillar: at even turns, the front left free.
            List<Vector3f>? Round(int n)
            {
                var all = Enumerable.Range(0, n).Select(k => (r.In + (k + 0.5) * Math.Tau / n) / Turn).ToList();
                return all.Any(k => r.D[Wrap((int)Math.Round(k))] <= 0) ? null : [.. all.Select(k => Edge(r, k, inset))];
            }
            if (role == Role.Enemy) yield break;
            foreach (int n in role == Role.Gem ? new[] { 8, 6, 5, 4, 3 } : [4, 3])
                if (Round(n) is { } round && Flat(round[0], round[1]) is >= 88 and <= 420) yield return new("round", round, 1.5 + 0.06 * n, r.C with { });
            if (role == Role.Holder && Along(r, r.In, 2, 2 * MathF.Min(r.R, 150) + 40, inset) is { } front) yield return new("front", front, 1.5, gate);
            yield break;
        }
        if (role == Role.Enemy)
        {
            float half = MathF.Min(0.45f * r.R, 150);
            if (r.R >= 150) yield return new("abreast", [Off(0.12 * r.R, -half), Off(0.12 * r.R, half)], 1.5, gate);
            if (r.R >= 260) yield return new("camp", [Off(-0.1 * r.R, 0), Off(0.2 * r.R, -140), Off(0.2 * r.R, 140), Off(0.2 * r.R + 170, 0)], 1.35, gate);
            if (r.R >= 330) yield return new("three", [Off(-0.05 * r.R, 0), Off(0.32 * r.R, -170), Off(0.32 * r.R, 170)], 1.3, gate);
            yield return new("guard", [Off(r.Closed ? 0.18 * r.R : 0, 0)], 1.2, gate);
            foreach (var g in r.Gaps) if (Posts(r, g, inset, 30) is { } posts && !Holds(g, r.In)) yield return new("gate", posts, 1.1, r.C);
            yield break;
        }
        if (r.Closed)
            foreach (int n in role == Role.Gem ? new[] { 5, 4, 3, 2, 1 } : [3, 2, 1])
                if (Along(r, r.Axis, n, step, inset) is { } arc) yield return new(n == 1 ? "end" : "back", arc, n == 1 ? 0.5 : 1.5 + 0.04 * n, r.C);
        // A pile: two by the wall and one before them.
        if (role == Role.Holder && r.Closed && Along(r, r.Axis, 2, 104, inset) is { } two)
            yield return new("pile", [.. two, Edge(r, r.Axis / Turn, inset + 92)], 1.6, r.C);
        // (Before the posts of the ways: Spyro passes between them.)
        foreach (var g in r.Gaps)
            if (Posts(r, g, inset, role == Role.Gem ? 34 : 44) is { } posts) yield return new("gate", posts, Holds(g, r.In) ? 1.15 : 1.35, r.C);
        foreach (int n in role == Role.Gem ? new[] { 8, 6, 5, 4 } : [])
        {
            double reach = Math.Clamp(0.5 * r.R, 96, 230);
            if (reach > r.R - 40 || reach < 116 && r.Used.Contains("middle") || 2 * reach * Math.Sin(Math.PI / n) < 84) continue;
            yield return new("ring", Ring(n, reach, r.In + Math.PI / n), 1.35 + 0.05 * n, r.C);
        }
        if (role == Role.Holder)
        {
            yield return new("middle", [Off(0, -50), Off(0, 50)], 0.9, gate);
            if (r.R >= 200) yield return new("sides", [Off(-50, -r.R + 70), Off(50, -r.R + 70), Off(-50, r.R - 70), Off(50, r.R - 70)], 1.2, r.C);
        }
        else
        {
            if (!r.Closed && r.Gaps.Count >= 2)
                foreach (int n in new[] { 5, 4, 3 })
                    if ((n - 1) * 60 < 1.3 * r.R) yield return new("way", [.. Enumerable.Range(0, n).Select(k => Off((k - (n - 1) / 2.0) * 120, 0))], 1.25, gate);
            if (r.R < 230) yield return new("middle", [Off(0, -58), Off(0, 58)], 0.8, gate);
        }
        // Along the walls at the sides: one side, or both alike.
        foreach (var w in r.Walls)
        {
            if (w.To - w.From >= Samples - 1) { foreach (int s in new[] { 1, -1 }) foreach (int n in role == Role.Gem ? new[] { 4, 3 } : [3, 2]) if (Along(r, r.Axis + s * Math.PI / 2, n, step, inset) is { } row) yield return new("wall", row, 1.0 + 0.04 * n, r.C); continue; }
            double mid = (w.From + w.To) / 2.0 * Turn;
            if (r.Closed && Math.Abs(Math.IEEERemainder(mid - r.Axis, Math.Tau)) < 0.7 && w.To - w.From < Samples / 2) continue;
            foreach (int n in role == Role.Gem ? new[] { 5, 4, 3, 2 } : [3, 2])
                if (Along(r, mid, n, step, inset, w) is { } row) yield return new("wall", row, n == 2 ? 0.95 : 1.1 + 0.04 * n, r.C);
        }
        foreach (int n in role == Role.Gem ? new[] { 3, 2 } : [2])
            if (Along(r, r.Axis + Math.PI / 2, n, step, inset) is { } one && Along(r, r.Axis - Math.PI / 2, n, step, inset) is { } other)
                yield return new("twin", [.. one, .. other], 1.3 + 0.05 * n, r.C);
    }

    /// <summary>Which places of a piece are its heart (0) and which stand about it (1), for a piece of two kinds: null, all alike.</summary>
    private static int[]? Pattern(Candidate c)
    {
        int n = c.Places.Count;
        return c.Name switch
        {
            "back" or "wall" or "way" when n >= 3 => [.. Enumerable.Range(0, n).Select(i => n % 2 == 1 ? i == n / 2 ? 0 : 1 : i is 0 || i == n - 1 ? 1 : 0)],
            "ring" or "round" when n >= 4 && n % 2 == 0 => [.. Enumerable.Range(0, n).Select(i => i % 2)],
            "sides" => [0, 1, 0, 1], "pile" => [1, 1, 0], "three" => [0, 1, 1], "camp" => [0, 1, 1, 0],
            _ => null,
        };
    }

    /// <summary>The pieces for the end of a way: those of the room there that lie about it, else a row across it, a pair, one.</summary>
    private IEnumerable<(Room Room, Candidate Piece)> AtEnd(Vector3f end, Role role)
    {
        if (_floor.Under(end with { Z = end.Z + 16 }, 16, 48) is not { } tip) yield break;
        var from = end; foreach (var step in _survey.WayBack(tip)) { from = _floor.Point(step); if (Flat(from, end) > 160) break; }
        double way = Math.Atan2(end.Y - from.Y, end.X - from.X);
        foreach (var r in Rooms.Where(r => !r.Hole && MathF.Abs(r.C.Z - end.Z) < 48 && Flat(r.C, end) < r.R + 40).OrderBy(r => Flat(r.C, end)).Take(2))
            foreach (var c in Pieces(r, role).Where(c => c.Name is not "gate" && c.Places.Count is >= 2 and <= 5 && c.Places.All(p => Flat(p, end) < 260)).OrderByDescending(c => c.Worth + 0.12 * c.Places.Count + 0.3 * _rnd.NextDouble()))
                yield return (r, c);
        var own = new Room { C = end, R = 120, D = [], Depth = _survey.Depth(tip), Axis = way };
        Vector3f Off(double along, double across) => new((float)(end.X + along * Math.Cos(way) - across * Math.Sin(way)), (float)(end.Y + along * Math.Sin(way) + across * Math.Cos(way)), end.Z);
        double gap = role == Role.Gem ? 104 : 96;
        foreach (double back in new[] { 0.0, -48, -96 })
        {
            yield return (own, new("end", [Off(back - 30, -gap), Off(back, 0), Off(back - 30, gap)], 1.5, from));
            yield return (own, new("end", [Off(back, -gap / 2), Off(back, gap / 2)], 1.2, from));
            if (role == Role.Gem) yield return (own, new("end", [Off(back - gap, 0), Off(back, 0)], 1, from));
        }
        yield return (own, new("end", [end], 0.5, from));
    }

    /// <summary>Trails of three to six places at even steps along the walk into each room, those in the narrow parts between rooms first.</summary>
    private List<(Room Room, Candidate Piece)> Between(List<Room> solid)
    {
        const float step = 116;
        List<(Room Room, Candidate Piece, double Worth)> found = [];
        foreach (var r in solid.Where(r => !r.Hole && r.Depth > 0.08))
        {
            if (_floor.Under(r.C, 24, 48) is not { } mid) continue;
            var path = _survey.WayBack(mid).Take(90).Select(_floor.Point).ToList();
            if (path.Count < 12) continue;
            // (The walk goes from cell to cell: its middle line.)
            var line = Enumerable.Range(0, path.Count).Select(k => { int a = Math.Max(0, k - 4), b = Math.Min(path.Count - 1, k + 4); float n = b - a + 1; return new Vector3f(path.GetRange(a, b - a + 1).Sum(p => p.X) / n, path.GetRange(a, b - a + 1).Sum(p => p.Y) / n, path[k].Z); }).ToList();
            List<Vector3f> even = [];
            float along = 0; bool outside = false;
            for (int k = 1; k < line.Count; k++)
            {
                outside |= Flat(line[k], r.C) > 0.8f * r.R;
                if (!outside) continue;
                if (even.Count == 0) { even.Add(line[k]); along = 0; continue; }
                along += Flat(line[k], line[k - 1]);
                if (along >= step) { even.Add(line[k]); along -= step; }
            }
            for (int n = 6; n >= 3; n--)
                for (int at = 0; at + n <= even.Count; at++)
                {
                    var run = even.GetRange(at, n);
                    bool smooth = true;
                    for (int k = 1; k < n && smooth; k++)
                    {
                        float hop = Flat(run[k], run[k - 1]);
                        smooth = hop is > 84 and < 150 && MathF.Abs(run[k].Z - run[k - 1].Z) < 60;
                        if (k < 2 || !smooth) continue;
                        double turn = Math.Atan2(run[k].Y - run[k - 1].Y, run[k].X - run[k - 1].X) - Math.Atan2(run[k - 1].Y - run[k - 2].Y, run[k - 1].X - run[k - 2].X);
                        smooth = Math.Abs(Math.IEEERemainder(turn, Math.Tau)) < 0.62;
                    }
                    if (!smooth) continue;
                    double narrow = run.Average(p => solid.Any(q => !q.Hole && q.R > 200 && MathF.Abs(q.C.Z - p.Z) < 60 && Flat(q.C, p) < 0.8f * q.R) ? 0 : 1);
                    found.Add((r, new("trail", run, 1.5, r.C), narrow + 0.1 * n + 0.35 * _rnd.NextDouble()));
                }
        }
        return [.. found.OrderByDescending(f => f.Worth).Select(f => (f.Room, f.Piece))];
    }

    private static bool Holds((int From, int To) gap, double angle)
    {
        double k = angle / Turn;
        for (int turn = -1; turn <= 2; turn++) if (k + turn * Samples >= gap.From - 3 && k + turn * Samples <= gap.To + 3) return true;
        return false;
    }

    /// <summary>Both sides of a way out of a room, just inside it by its walls (null: too wide to belong together, or no wall there).</summary>
    private static List<Vector3f>? Posts(Room r, (int From, int To) gap, float inset, float aside)
    {
        List<Vector3f> posts = [];
        foreach (int way in new[] { -1, 1 })
        {
            double k = way < 0 ? gap.From - 1 : gap.To + 1;
            var last = Edge(r, k, inset);
            for (float along = 0; along < aside; k += 0.25 * way)
            {
                float edge = r.D[Wrap((int)Math.Round(k))];
                if (edge >= 1.62f * r.R + 24) return null;
                var p = Edge(r, k, inset); along += MathF.Max(0.5f, Flat(p, last)); last = p;
            }
            posts.Add(last);
        }
        double a = Math.Sqrt(Math.Pow(posts[0].X - r.C.X, 2) + Math.Pow(posts[0].Y - r.C.Y, 2)), b = Math.Sqrt(Math.Pow(posts[1].X - r.C.X, 2) + Math.Pow(posts[1].Y - r.C.Y, 2));
        return Flat(posts[0], posts[1]) is >= 130 and <= 560 && Math.Abs(a - b) < 90 ? posts : null;
    }

    /// <summary>Lays the things out afresh. <paramref name="lift"/> takes a thing off the ground (its place is free from then on),
    /// <paramref name="fits"/> says whether it may stand at a floor point as far as everything already there goes, and
    /// <paramref name="put"/> sets it down. False: they do not all fit, and nothing has changed but what was lifted.</summary>
    internal bool Compose(IReadOnlyList<Thing> things, Action<Thing> lift, Func<Thing, Vector3f, bool> fits, Action<Thing> put, Func<Vector3f, Vector3f, bool>? together = null)
    {
        LastFailure = null;
        if (Rooms.Count == 0 || things.Count == 0) return things.Count == 0;
        var solid = Rooms.OrderBy(r => r.Depth).ThenBy(r => r.C.X).ThenBy(r => r.C.Y).ToList();
        Room Home(Vector3f p) => solid.Where(r => MathF.Abs(r.C.Z - p.Z) < 130).DefaultIfEmpty(solid[0]).MinBy(r => r.Hole ? MathF.Abs(Flat(r.C, p) - r.R - 60) / 110 + 0.35f : Flat(r.C, p) / r.R)!;
        var home = things.ToDictionary(t => t, t => Home(t.At));
        var was = things.ToDictionary(t => t, t => t.At);
        foreach (var t in things) lift(t);
        HashSet<Thing> left = [.. things];
        int group = 0;
        // Which of what is left goes into a piece: all of one kind, those that were nearest in the level first; dearer gems deeper in.
        // Or of two kinds, the one answering the other about the middle: a strong chest between two baskets, a green gem among reds.
        List<Thing>? Choose(Room r, Role role, Candidate c, bool strict)
        {
            int n = c.Places.Count;
            var all = left.Where(t => t.Role == role && (!strict || MathF.Abs((float)(home[t].Depth - r.Depth)) < 0.3)).GroupBy(t => t.Kind).ToList();
            var kinds = all.Where(g => g.Count() >= n).ToList();
            if ((kinds.Count == 0 || role == Role.Holder && _rnd.Chance(0.35)) && Pattern(c) is { } pattern)
            {
                int inner = pattern.Count(p => p == 0);
                foreach (var outer in all.Where(g => g.Count() >= n - inner).OrderBy(g => Near(g, n - inner) + Dear(g)))
                    if (all.Where(g => g != outer && g.Count() >= inner && g.First().Worth >= outer.First().Worth).OrderBy(g => Near(g, inner) + Dear(g)).FirstOrDefault() is { } heart)
                    {
                        var (a, b) = (Nearest(outer, n - inner), Nearest(heart, inner));
                        int i = 0, j = 0;
                        return [.. pattern.Select(p => p == 0 ? b[j++] : a[i++])];
                    }
            }
            if (kinds.Count == 0) return null;
            var kind = kinds.OrderBy(g => Near(g, n) + Dear(g) + 160 * _rnd.NextDouble()).First();
            return Nearest(kind, n);
            List<Thing> Nearest(IEnumerable<Thing> g, int many) => [.. g.OrderBy(t => home[t] == r ? 0 : 1).ThenBy(t => Gap(was[t], r.C)).Take(many)];
            double Near(IEnumerable<Thing> g, int many) => Nearest(g, many).Average(t => home[t] == r ? 0 : Gap(was[t], r.C));
            double Dear(IGrouping<int, Thing> g) => g.First().Worth == 0 ? 0 : Math.Abs(Math.Log2(g.First().Worth) / 4.6 - (0.1 + 0.75 * r.Depth)) * 500;
        }
        int near = 0; // (Loose gems about the start.)
        bool Place(Room r, Candidate c, List<Thing> who)
        {
            List<Vector3f> at = [];
            // (Its caller lets a pair before a doorway stand nearer to it than other things.)
            foreach (var t in who) t.Piece = c.Name;
            for (int k = 0; k < c.Places.Count; k++)
            {
                if (Ground(MathF.Round(c.Places[k].X), MathF.Round(c.Places[k].Y), c.Places[k].Z) is not { } p) return false;
                if (at.Any(q => Flat(q, p) < 60) || !fits(who[k], p)) return false;
                at.Add(p);
            }
            if (who[0].Role == Role.Gem && Opening is { } opening && at.Count(opening.Near) is > 0 and var more && more + near > opening.Most) return false;
            if (who[0].Role == Role.Gem && Opening is { } first) near += at.Count(first.Near);
            if (together != null && at.Count > 1 && c.Name is "abreast" or "three" or "camp" && !together(at[0], at[^1])) return false;
            group++;
            for (int k = 0; k < at.Count; k++)
            {
                var t = who[k];
                t.At = at[k]; t.Moved = true; t.Group = group; t.Piece = c.Name; t.Toward = c.Toward;
                left.Remove(t); put(t);
            }
            r.Pieces++; r.Used.Add(c.Name);
            return true;
        }
        // One piece of a role in a room, of at most so many members: the best that fits, seldom one the room or its neighbours have.
        bool One(Room r, Role role, int most, int least, bool strict = true)
        {
            var about = solid.Where(q => q != r && Flat(q.C, r.C) < 900).SelectMany(q => q.Used).ToList();
            // (Pieces that answer each other: gems round the chests in the middle, an arc behind the guard.)
            double Answers(Candidate c) => c.Name == "ring" && r.Used.Contains("middle") ? 0.8 : c.Name == "back" && r.Used.Contains("guard") ? 0.3
                : c.Name == "middle" && role == Role.Holder && left.Count(t => t.Role == Role.Gem && home[t] == r) >= 4 ? 0.6 : 0;
            foreach (var c in Pieces(r, role).Where(c => c.Places.Count <= most && c.Places.Count >= least)
                .Select(c => (C: c, S: c.Worth + Answers(c) + 0.45 * _rnd.NextDouble() - 0.5 * r.Used.Count(u => u == c.Name) - 0.09 * about.Count(u => u == c.Name) - 0.12 * Math.Abs(most - c.Places.Count))).OrderByDescending(c => c.S).Select(c => c.C))
                if (Choose(r, role, c, strict) is { } who && Place(r, c, who)) return true;
            return false;
        }
        int Room4(Room r) => r.Hole ? 1 : 1 + (int)(r.R / 130) + (r.Gaps.Count == 1 ? 1 : 0);
        int Mine(Room r, Role role) => left.Count(t => t.Role == role && home[t] == r);
        // Enemies first (they need the room), then the chests, then the gems about them.
        foreach (var r in solid)
        {
            if (r.Hole) continue;
            int foes = Mine(r, Role.Enemy);
            // (One here and one next door: now and then the two stand together.)
            if (foes == 1 && _rnd.Chance(0.8)) foes = 2;
            if (foes == 2 && r.R >= 260 && _rnd.Chance(0.4)) foes = r.R >= 330 ? 3 : 4;
            for (int guard = 0; foes > 0 && guard < 4; guard++)
            {
                int before = left.Count;
                if (!One(r, Role.Enemy, foes, foes >= 2 && guard == 0 ? 2 : 1)) { if (foes == 1 || guard > 0) break; continue; }
                foes -= before - left.Count;
            }
        }
        // (All of them before anything else: a level full of enemies had no room left for its last ones.)
        Spread(Role.Enemy);
        if (!Last(Role.Enemy)) return false;
        // A pair before each doorway of a homeworld, at both sides of the foot of its steps: chests or baskets here, gems there.
        int doors = 0;
        foreach (var (door, front) in Doors)
        {
            var (sin, cos) = Math.SinCos(front);
            bool chest = doors % 2 == 0, done = false;
            foreach (var role in chest ? new[] { Role.Holder, Role.Gem } : [Role.Gem, Role.Holder])
                for (int ahead = 200; ahead <= 360 && !done; ahead += 20)
                    foreach (int across in new[] { 140, 160, 120, 184 })
                    {
                        Vector3f At(double u) => new((float)(door.X + ahead * cos - u * sin), (float)(door.Y + ahead * sin + u * cos), door.Z);
                        if (_floor.Under(At(0) with { Z = door.Z + 24 }, 0, 200) is not { } below || !_floor.IsLevel(below)) continue;
                        float z = _floor.Point(below).Z;
                        // (On the ground before the steps, not on them.)
                        if (new[] { -60, 60 }.Any(o => Ground((float)(At(0).X + o * cos), (float)(At(0).Y + o * sin), z) is not { } p || MathF.Abs(p.Z - z) > 6)) continue;
                        var foot = new Room { C = At(0) with { Z = z }, R = across, D = [], Depth = solid.MinBy(q => Gap(q.C, door))!.Depth };
                        var c = new Candidate("door", [At(-across) with { Z = z }, At(across) with { Z = z }], 2, At(0) with { Z = z });
                        if (Choose(foot, role, c, strict: false) is { } who && Place(foot, c, who)) { done = true; break; }
                    }
            if (done) doors++;
        }
        // The first thing Spyro sees: a few gems in the opening.
        if (Opening is { Cue: true, Most: > 1 } start)
            foreach (var r in solid.Where(r => !r.Hole && start.Near(r.C)).OrderByDescending(r => r.Depth)) if (One(r, Role.Gem, Math.Min(4, start.Most), 2, strict: false)) break;
        // The end of every way that leads nowhere else: gems there, or now and then chests, for having come.
        int ends = 0;
        foreach (var end in Ends)
        {
            bool done = false;
            foreach (var role in ends % 3 == 1 ? new[] { Role.Holder, Role.Gem } : [Role.Gem, Role.Holder])
            {
                // (An end for every six or so of a kind of thing: the rest of the level has its share.)
                if (left.Count(t => t.Role == role) < 3) continue;
                foreach (var (room, c) in AtEnd(end, role).Take(12))
                    if (Choose(room, role, c, strict: false) is { } who && Place(room, c, who)) { done = true; break; }
                if (done) break;
            }
            if (done) ends++;
        }
        // Trails: gems at even steps along the way from one room to the next.
        if (Trails)
        {
            int most = (int)Math.Round(0.2 * things.Count(t => t.Role == Role.Gem)), laid = 0;
            foreach (var (room, c) in Between(solid))
            {
                if (laid + 3 > most) break;
                if (c.Places.Count > most - laid) continue;
                if (things.Any(t => t.Piece == "trail" && t.Moved && c.Places.Any(p => Gap(p, t.At) < 420))) continue;
                if (Choose(room, Role.Gem, c, strict: false) is { } who && Place(room, c, who)) laid += who.Count;
            }
        }
        foreach (var role in new[] { Role.Holder, Role.Gem })
        {
            // The level's big pieces first: well over half of what there is goes into them, in the rooms that have most of it; the
            // rooms about then have less, or nothing. A few things that plainly belong together say more than many here and there.
            var (big, least, share) = role == Role.Gem ? (7, 4, 0.7) : (4, 3, 0.6);
            int whole = left.Count(t => t.Role == role), laid = 0;
            for (int pass = 0; pass < 3; pass++)
            foreach (var r in solid.OrderByDescending(r => Mine(r, role) + (r.Closed ? 0.5 : 0) + r.R / 400).ToList())
            {
                if (laid + least > share * whole) break;
                if (pass < 2 && Mine(r, role) == 0 || pass > 0 && r.Pieces >= Room4(r)) continue;
                int before = left.Count;
                if (One(r, role, Math.Clamp(Mine(r, role) + 1, least + 1, big), least)) laid += before - left.Count;
            }
            foreach (var r in solid)
            {
                int n = Mine(r, role), room = Room4(r) - (role == Role.Gem ? r.Pieces / 2 : 0);
                for (int guard = 0; n > 0 && guard < Math.Max(1, room); guard++)
                {
                    int before = left.Count;
                    if (!One(r, role, Math.Max(n, role == Role.Gem ? 3 : 2), Math.Min(2, n))) break;
                    n -= before - left.Count;
                }
            }
        }
        foreach (var role in new[] { Role.Holder, Role.Gem }) Spread(role);
        foreach (var role in new[] { Role.Holder, Role.Gem }) if (!Last(role)) return false;
        LastPieces = string.Join("; ", things.GroupBy(t => t.Role).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}: " + string.Join(", ",
            g.GroupBy(t => t.Group).GroupBy(p => (p.First().Piece, N: p.Count())).OrderByDescending(p => p.Key.N * p.Count()).ThenBy(p => p.Key.Piece).Select(p => $"{p.Count()}x {p.Key.Piece} {p.Key.N}"))));
        return true;

        // What found no place in its own room: pieces in rooms with little in them, near where it was along the level.
        void Spread(Role role)
        {
            for (int size = role == Role.Gem ? 8 : role == Role.Holder ? 4 : 2; size >= 1; size = size > 4 ? size - 2 : size - 1)
                for (int pass = 0; pass < 3; pass++)
                    foreach (var r in solid.OrderBy(r => r.Pieces / (r.Hole ? 1.0 : 0.6 + r.R / 150)).ThenBy(r => r.Depth).ToList())
                    {
                        int count = left.Count(t => t.Role == role);
                        if (count == 0) break;
                        if (r.Pieces >= Room4(r) + pass) continue;
                        One(r, role, size, Math.Max(1, Math.Min(size, size - 1)), strict: pass == 0);
                    }
        }
        // The last few: where they were, if that is still free, else anywhere by a wall.
        bool Last(Role role)
        {
        foreach (var t in left.Where(t => t.Role == role).OrderBy(t => was[t].X).ThenBy(t => was[t].Y).ToList())
        {
            Vector3f? to = fits(t, was[t]) ? was[t] : null;
            if (to == null)
                foreach (var c in _survey.Order.Where((_, i) => i % 3 == 0).OrderBy(c => (Gap(_floor.Point(c), was[t]) + (_survey.Openness(c) > 4 ? 400 : 0))).Take(3000))
                    if (_survey.Openness(c) >= 1 && fits(t, _floor.Point(c))) { to = _floor.Point(c); break; }
            if (to is not { } p) { LastFailure = $"no room for {left.Count} of {things.Count}, a {t.Role} first; "; return false; }
            t.Moved = Gap(p, was[t]) > 1; t.At = p; t.Group = ++group; t.Piece = "alone"; t.Toward = null;
            left.Remove(t); put(t);
        }
        return true;
        }
    }
}
