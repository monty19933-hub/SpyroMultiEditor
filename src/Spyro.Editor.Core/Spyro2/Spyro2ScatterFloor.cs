using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The ground Spyro walks on in a Spyro 2 level, read from the level's collision triangles (what the game itself
/// walks him on; a new ground's are the compiled ones): on a grid of <see cref="Cell"/>-unit cells, the floors over each
/// cell (lowest first; plain, or the level's water, sinking or burning ground, or a doorway's floor), and the walls that
/// pass through it (from where to where they rise). Floors are the triangles within about 41° of level (either winding:
/// see <see cref="FloorSign"/>); anything steeper is a wall.
/// <para><see cref="Walk"/> goes where Spyro goes on foot: to the next cell when its floor is at most a held jump's
/// height above (<see cref="SpyroMoves.MaxLedge"/>) or at most <see cref="StepDown"/> below and no wall rises there over
/// his knees; over a drop or a wall's foot by a held jump and a glide (Spyro the Dragon's measured moves, which Spyro 2
/// shares), landing on the first floor under the glide. Water, sinking and burning ground are never walked on (so what
/// lies only beyond them counts as out of reach, also where Spyro 2 lets him swim).</para>
/// Used by <see cref="Spyro2Scatter"/> to place a level's objects and by <see cref="Spyro2ScatterStudy"/> to measure
/// where the game's own levels place theirs.</summary>
public sealed class Spyro2ScatterFloor
{
    public const float Cell = 32, StepDown = 640;
    /// <summary>Walls lower than this over the higher of two floors do not stop a step (a kerb, a riser's top).</summary>
    public const float Knee = 20;
    /// <summary>A wall that rises to here over the floor blocks the way (Spyro's height and more).</summary>
    public const float Head = 100;
    /// <summary>The sign along z of most floor triangles' normals (corners B-A × C-A) in Spyro 2's collision; about a fifth
    /// of the release's floors turn the other way, and Spyro stands on both (<see cref="Spyro2ScatterStudy"/> counts them).</summary>
    public const int FloorSign = -1;

    /// <summary>What ground a floor is.</summary>
    public enum Ground : byte { Plain, Hazard, Water, Doorway, ChargeRun }

    /// <summary>A floor in a cell: the cell and the floor's index there (lowest first).</summary>
    public readonly record struct Place(int X, int Y, int Layer);

    private readonly record struct Floor(float Z, Ground Ground, bool Steep);

    private readonly Dictionary<(int, int), List<Floor>> _floors = [];
    private readonly Dictionary<(int, int), List<(float Lo, float Hi)>> _walls = [];

    /// <summary>The level's floors and walls (its collision as the edits leave it: <see cref="Spyro2Export.Preview"/>).</summary>
    public static Spyro2ScatterFloor From(Spyro2LevelData data, bool allowTracks = false)
    {
        var kinds = data.GroundKinds;
        return new(data.Collision.Select(t => (t.A, t.B, t.C,
            Classify(t.Water, t.Kind >= 0 && t.Kind < kinds.Count ? kinds[t.Kind].Type : null, allowTracks))));
    }

    internal static Spyro2ScatterFloor From(Spyro2Collision collision, IReadOnlyList<Spyro2GroundKindRecord> kinds) =>
        new(Enumerable.Range(0, collision.Count).Select(i =>
        {
            var (a, b, c, water) = collision.Triangle(i);
            int kind = collision.KindByte(i) & 0x3F;
            return (a, b, c, Classify(water, kind < kinds.Count ? kinds[kind].Type : null));
        }));

    // Nothing stands on sinking or burning ground, or on the way down a supercharge track.
    private static Ground Classify(bool water, int? kind, bool allowTracks = false) => water ? Ground.Water : kind switch
    {
        SuperchargeGround.KindType when allowTracks => Ground.ChargeRun,
        0 or 1 or SuperchargeGround.KindType => Ground.Hazard,
        6 => Ground.Doorway,
        _ => Ground.Plain,
    };

    /// <summary>Floors and walls from triangles (editor units) and what ground each is.</summary>
    private readonly bool _hasDoorways;

    public Spyro2ScatterFloor(IEnumerable<(Vector3f A, Vector3f B, Vector3f C, Ground Ground)> triangles)
    {
        foreach (var (a, b, c, ground) in triangles)
        {
            if (ground == Ground.Doorway) _hasDoorways = true;
            Add(a, b, c, ground);
        }
        foreach (var list in _floors.Values) list.Sort((p, q) => p.Z.CompareTo(q.Z));
    }

    private void Add(Vector3f a, Vector3f b, Vector3f c, Ground ground)
    {
        float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
        float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
        if (len < 0.01f) return;
        float up = Math.Abs(nz) / len;
        if (up >= 0.75f)
        {
            // Both windings stand Spyro: the release turns most floors one way (FloorSign) and a fifth the other.
            int x0 = (int)MathF.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / Cell), x1 = (int)MathF.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / Cell);
            int y0 = (int)MathF.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / Cell), y1 = (int)MathF.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / Cell);
            float d = ux * vy - uy * vx;
            if (d == 0) return;
            // A charge line can cross a steeper face than a standing pickup. Only
            // the supercharge survey opts in. Normal placement keeps the track clear.
            bool steep = up < (ground == Ground.ChargeRun ? MathF.Cos(SpyroMoves.MaxChargeSlopeDegrees * MathF.PI / 180) : 0.94f);
            if (ground == Ground.ChargeRun) ground = Ground.Plain;
            bool any = false;
            void Put(int i, int j, float z)
            {
                any = true;
                if (!_floors.TryGetValue((i, j), out var list)) _floors[(i, j)] = list = [];
                int near = list.FindIndex(e => Math.Abs(e.Z - z) < 4);
                if (near < 0) list.Add(new(z, ground, steep));
                else
                {
                    // Special ground wins over plain ground at the same height; steep wins over level.
                    var e = list[near];
                    list[near] = e with { Ground = ground != Ground.Plain ? ground : e.Ground, Steep = e.Steep || steep };
                }
            }
            for (int i = x0; i <= x1; i++)
                for (int j = y0; j <= y1; j++)
                {
                    float px = (i + 0.5f) * Cell, py = (j + 0.5f) * Cell;
                    float s = ((px - a.X) * vy - (py - a.Y) * vx) / d, t = (ux * (py - a.Y) - uy * (px - a.X)) / d;
                    if (s < -0.001f || t < -0.001f || s + t > 1.001f) continue;
                    Put(i, j, a.Z + s * uz + t * vz);
                }
            // A piece smaller than a cell still marks the cell its middle lies over.
            if (!any)
            {
                var m = new Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
                Put((int)MathF.Floor(m.X / Cell), (int)MathF.Floor(m.Y / Cell), m.Z);
            }
            return;
        }
        // A wall (or a slope too steep to walk): every cell it passes through, and from where to where it rises there.
        var own = new Dictionary<(int, int), (float Lo, float Hi)>();
        int steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(MathF.Sqrt(ux * ux + uy * uy + uz * uz), MathF.Sqrt(vx * vx + vy * vy + vz * vz)) / 8));
        for (int i = 0; i <= steps; i++)
            for (int j = 0; i + j <= steps; j++)
            {
                float f = (float)i / steps, g = (float)j / steps, z = a.Z + f * uz + g * vz;
                var key = ((int)MathF.Floor((a.X + f * ux + g * vx) / Cell), (int)MathF.Floor((a.Y + f * uy + g * vy) / Cell));
                own[key] = own.TryGetValue(key, out var span) ? (Math.Min(span.Lo, z), Math.Max(span.Hi, z)) : (z, z);
            }
        foreach (var (key, span) in own)
        {
            if (!_walls.TryGetValue(key, out var list)) _walls[key] = list = [];
            list.Add(span);
        }
    }

    public int FloorCells => _floors.Count;

    /// <summary>The middle of a place's cell at its floor's height.</summary>
    public Vector3f Point(Place p) => new((p.X + 0.5f) * Cell, (p.Y + 0.5f) * Cell, _floors[(p.X, p.Y)][p.Layer].Z);

    public static (int X, int Y) CellOf(float x, float y) => ((int)MathF.Floor(x / Cell), (int)MathF.Floor(y / Cell));

    private Floor F(Place p) => _floors[(p.X, p.Y)][p.Layer];

    /// <summary>Whether a place is plain ground (not water, sinking, burning or a doorway's floor) open to the sky (no
    /// water, sinking or burning ground over it: the bottom of a pool is reached only by swimming).</summary>
    public bool IsPlain(Place p) => F(p).Ground == Ground.Plain && !Covered(p.X, p.Y, p.Layer);

    /// <summary>Water, sinking or burning ground within <see cref="CoverReach"/> over floor <paramref name="layer"/> of a cell.</summary>
    private bool Covered(int x, int y, int layer)
    {
        var list = _floors[(x, y)];
        float z = list[layer].Z;
        for (int i = layer + 1; i < list.Count && list[i].Z <= z + CoverReach; i++)
            if (list[i].Ground is Ground.Water or Ground.Hazard) return true;
        return false;
    }

    /// <summary>Whether a thing at <paramref name="at"/> stands on dry ground: no water over it in its cell (within
    /// <see cref="CoverReach"/>), nor at its foot.</summary>
    public bool Dry(Vector3f at)
    {
        var (x, y) = CellOf(at.X, at.Y);
        return !_floors.TryGetValue((x, y), out var list) || !list.Any(f => f.Ground == Ground.Water && f.Z >= at.Z - 16 && f.Z <= at.Z + CoverReach);
    }

    /// <summary>Whether nothing level hangs over <paramref name="at"/> for <paramref name="height"/> units (a ceiling, a ledge, a bridge).</summary>
    public bool OpenAbove(Vector3f at, float height) =>
        !_floors.TryGetValue(CellOf(at.X, at.Y), out var list) || !list.Any(f => f.Z > at.Z + 32 && f.Z < at.Z + height);

    /// <summary>Whether <paramref name="need"/> is met by the ground at <paramref name="at"/> (dry, room above).</summary>
    public bool Meets(ChestGuard.Need need, Vector3f at) =>
        (!need.HasFlag(ChestGuard.Need.Dry) || Dry(at)) && (!need.HasFlag(ChestGuard.Need.RoomAbove) || OpenAbove(at, ChestGuard.SpringRoom));

    /// <summary>Pools' bottoms: level plain floor with Spyro 2's swimming water over it at least <paramref name="depth"/>
    /// units (a dive: the game dives only in deep water), with that water's height.</summary>
    public IEnumerable<(Place Bottom, float Water)> PoolBottoms(float depth)
    {
        foreach (var ((x, y), list) in _floors.OrderBy(p => p.Key.Item1).ThenBy(p => p.Key.Item2))
            for (int i = 0; i + 1 < list.Count; i++)
            {
                if (list[i].Ground != Ground.Plain || list[i].Steep || list[i + 1].Ground != Ground.Water) continue;
                if (list[i + 1].Z - list[i].Z >= depth && list[i + 1].Z - list[i].Z <= CoverReach) yield return (new Place(x, y, i), list[i + 1].Z);
            }
    }

    // An adjacent reachable shore must connect to the SAME body of water. A nearby ledge
    // across a wall or a different pool no longer counts as a way out after a dive.
    public HashSet<Place> DiveSites(IReadOnlyDictionary<Place, int> walk)
    {
        HashSet<Place> wet = [], result = [];
        Queue<Place> queue = new();
        (int X, int Y)[] directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];
        bool Open(int x, int y, float z) => !WallIn(x, y, z - 16, z + 64);
        foreach (var ((x, y), list) in _floors)
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Ground != Ground.Water || !Open(x, y, list[i].Z)) continue;
                float z = list[i].Z;
                foreach (var (dx, dy) in directions)
                {
                    if (!_floors.TryGetValue((x + dx, y + dy), out var shore)) continue;
                    for (int j = 0; j < shore.Count; j++)
                        if (Math.Abs(shore[j].Z - z) <= 48 && walk.ContainsKey(new(x + dx, y + dy, j))
                            && Open(x + dx, y + dy, z) && wet.Add(new(x, y, i))) queue.Enqueue(new(x, y, i));
                }
            }
        while (queue.TryDequeue(out var at))
        {
            float z = F(at).Z;
            if (at.Layer > 0)
            {
                var bed = at with { Layer = at.Layer - 1 };
                var f = F(bed);
                if (f.Ground == Ground.Plain && !f.Steep && z - f.Z is >= 70 and <= CoverReach &&
                    !WallIn(at.X, at.Y, f.Z + 12, z)) result.Add(bed);
            }
            foreach (var (dx, dy) in directions)
            {
                int x = at.X + dx, y = at.Y + dy;
                if (!_floors.TryGetValue((x, y), out var next)) continue;
                for (int j = 0; j < next.Count; j++)
                    if (next[j].Ground == Ground.Water && Math.Abs(next[j].Z - z) < 8 && Open(x, y, z)
                        && wet.Add(new(x, y, j))) queue.Enqueue(new(x, y, j));
            }
        }
        return result;
    }

    /// <summary>How far over a floor water makes it a pool's bottom.</summary>
    public const float CoverReach = 400;
    /// <summary>Whether a place is level enough to stand a thing on (20° or less).</summary>
    public bool IsLevel(Place p) => !F(p).Steep;
    public Ground GroundAt(Place p) => F(p).Ground;

    /// <summary>The floors over (x, y), lowest first: height and ground.</summary>
    public IEnumerable<(float Z, Ground Ground, bool Steep)> Floors(float x, float y) =>
        _floors.TryGetValue(CellOf(x, y), out var list) ? list.Select(f => (f.Z, f.Ground, f.Steep)) : [];

    /// <summary>The floor under a position: the highest floor from <paramref name="down"/> below it to
    /// <paramref name="up"/> above it (null: none).</summary>
    public Place? Under(Vector3f p, float up = 8, float down = 400)
    {
        var (x, y) = CellOf(p.X, p.Y);
        if (!_floors.TryGetValue((x, y), out var list)) return null;
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i].Z <= p.Z + up && list[i].Z >= p.Z - down) return new(x, y, i);
        return null;
    }

    /// <summary>The floor nearest a position's height at (x, y) (null: no floor there).</summary>
    public Place? Nearest(Vector3f p)
    {
        var (x, y) = CellOf(p.X, p.Y);
        if (!_floors.TryGetValue((x, y), out var list) || list.Count == 0) return null;
        int best = 0;
        for (int i = 1; i < list.Count; i++) if (Math.Abs(list[i].Z - p.Z) < Math.Abs(list[best].Z - p.Z)) best = i;
        return new(x, y, best);
    }

    /// <summary>Every cell with a floor.</summary>
    public IEnumerable<(int X, int Y)> AllCells() => _floors.Keys;
    /// <summary>The floors of a cell, lowest first.</summary>
    public IEnumerable<(float Z, Ground Ground, bool Steep)> FloorsIn(int x, int y) => _floors.TryGetValue((x, y), out var list) ? list.Select(f => (f.Z, f.Ground, f.Steep)) : [];

    internal string WallsText(int x, int y) => _walls.TryGetValue((x, y), out var list) ? string.Join(" ", list.Select(w => $"{w.Lo:0}-{w.Hi:0}")) : "";

    /// <summary>Whether a wall passes through cell (x, y) between <paramref name="lo"/> and <paramref name="hi"/>.</summary>
    public bool WallIn(int x, int y, float lo, float hi) => _walls.TryGetValue((x, y), out var list) && list.Any(w => w.Hi > lo && w.Lo < hi);

    /// <summary>Whether something stands over a floor at <paramref name="z"/> in cell (x, y): a wall between Spyro's knees
    /// and his head, or a floor (a roof, a ledge's underside) just over him.</summary>
    public bool Blocked(int x, int y, float z) => WallIn(x, y, z + Knee, z + Head) || _floors.TryGetValue((x, y), out var over) && over.Any(f => f.Z > z + 4 && f.Z < z + 60);

    /// <summary>A wall, at the height of an object standing at <paramref name="p"/>, within <paramref name="radius"/> of it.</summary>
    public bool WallNear(Vector3f p, float radius, float lo = 6, float hi = 60)
    {
        int r = (int)MathF.Ceiling(radius / Cell);
        var (cx, cy) = CellOf(p.X, p.Y);
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
            {
                float qx = Math.Clamp(p.X, (cx + dx) * Cell, (cx + dx + 1) * Cell), qy = Math.Clamp(p.Y, (cy + dy) * Cell, (cy + dy + 1) * Cell);
                if ((qx - p.X) * (qx - p.X) + (qy - p.Y) * (qy - p.Y) > radius * radius) continue;
                if (WallIn(cx + dx, cy + dy, p.Z + lo, p.Z + hi)) return true;
            }
        return false;
    }

    /// <summary>The floor in cell (x, y) Spyro reaches from a floor at <paramref name="z"/> (the highest from
    /// <paramref name="down"/> below to <paramref name="up"/> above), on plain ground and clear of walls; null: none.</summary>
    private Place? Step(int x, int y, float z, float up, float down, bool stable)
    {
        if (!_floors.TryGetValue((x, y), out var list)) return null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var f = list[i];
            if (f.Z > z + up || f.Z < z - down || f.Ground != Ground.Plain || Covered(x, y, i)) continue;
            // A slippery bank or the underside of a bridge is not a second takeoff. Check the
            // actual landing height too, even when the glide passes well above the obstruction.
            if (stable && (f.Steep || Blocked(x, y, f.Z))) return null;
            if (Blocked(x, y, Math.Max(z, f.Z))) return null;
            return new(x, y, i);
        }
        return null;
    }

    /// <summary>Every floor Spyro reaches from <paramref name="start"/> on foot, by a held jump onto a ledge, or by a
    /// jump and glide over a drop, a gap or a low wall, with the walking distance in cells.</summary>
    /// <param name="also">Further places to walk on from once the walk from the start has ended (the places of the
    /// game's own gems in a level's own ground: the game lets Spyro reach them, some only after he has paid Moneybags or
    /// learnt a move); what is reached only from them counts as farther along than anything reached from the start.</param>
    /// <param name="requireReturn">Keep only places with a route back to the actual start, for placed objectives.</param>
    public Dictionary<Place, int> Walk(Vector3f start, IEnumerable<Vector3f>? also = null, bool requireReturn = false) =>
        Walk(start, also, requireReturn, null);

    internal Dictionary<Place, int> Walk(Vector3f start, IEnumerable<Vector3f>? also, bool requireReturn, Dictionary<Place, Place>? parents)
    {
        Dictionary<Place, int> seen = [];
        Dictionary<Place, List<Place>>? incoming = requireReturn ? [] : null;
        var queue = new Queue<Place>();
        Place? Seed(Vector3f p)
        {
            var (sx, sy) = CellOf(p.X, p.Y);
            if (_floors.TryGetValue((sx, sy), out var at))
                for (int i = at.Count - 1; i >= 0; i--)
                    if (at[i].Z <= p.Z + 16 && at[i].Z >= p.Z - 400 && at[i].Ground == Ground.Plain && !Covered(sx, sy, i)
                        && (!requireReturn || !at[i].Steep && !Blocked(sx, sy, at[i].Z))) return new(sx, sy, i);
            return null;
        }
        var first = Seed(start);
        if (first is { } s) { seen[s] = 0; queue.Enqueue(s); Spread(); }
        // Retail reference points are useful for studying authored levels, but an isolated
        // ledge with a one-way drop back to spawn is not reachable just because a gem is on it.
        if (!requireReturn && also is not null)
        {
            int far = seen.Count == 0 ? 0 : seen.Values.Max();
            foreach (var p in also)
                if (Seed(p) is { } more && !seen.ContainsKey(more)) { seen[more] = far + 1; queue.Enqueue(more); Spread(); }
        }
        if (incoming != null)
        {
            if (first is not { } origin) return [];
            HashSet<Place> canReturn = [origin];
            queue.Enqueue(origin);
            while (queue.TryDequeue(out var current))
                if (incoming.TryGetValue(current, out var previous))
                    foreach (var next in previous)
                        if (canReturn.Add(next)) queue.Enqueue(next);
            foreach (var place in seen.Keys.Where(p => !canReturn.Contains(p)).ToArray()) seen.Remove(place);
        }
        return seen;

        void Spread()
        {
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            float z = F(c).Z;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int step = 1;
                    var n = Step(c.X + dx, c.Y + dy, z, SpyroMoves.MaxLedge, StepDown, requireReturn);
                    // Cornerwise only past two open sides (not through the corner of a wall).
                    if (n is { } diag && dx != 0 && dy != 0)
                    {
                        float top = Math.Max(z, F(diag).Z);
                        if (Blocked(c.X + dx, c.Y, top) || Blocked(c.X, c.Y + dy, top)) n = null;
                    }
                    if (n is not { } next)
                    {
                        // A drop, a gap, a low wall: a held jump and a glide straight on, landing on the first plain floor
                        // under the glide (a floor or a wall higher than the glide on the way stops it).
                        next = default; step = 0;
                        float stride = dx != 0 && dy != 0 ? Cell * 1.41421f : Cell;
                        for (int k = 1; k <= 96; k++)
                        {
                            // Near the take-off a held jump clears a ledge's riser (up to MaxLedge) straight up.
                            float height = z + SpyroMoves.GlideHeight(k * stride);
                            if (k <= 3) height = Math.Max(height, z + SpyroMoves.MaxLedge);
                            int x = c.X + k * dx, y = c.Y + k * dy;
                            if (_floors.TryGetValue((x, y), out var under) && under.Any(e => e.Z > height && e.Z < height + 140)) break;
                            if (WallIn(x, y, height + 4, height + 60)) break;
                            // A diagonal rejected by the walking check must not sneak through the
                            // same corner via the glide fallback. Low railings can be jumped over.
                            if (requireReturn && dx != 0 && dy != 0 &&
                                (Blocked(x - dx, y, height) || Blocked(x, y - dy, height))) break;
                            if (k >= 2 && Step(x, y, height, 0, height - (z - StepDown), requireReturn) is { } land) { next = land; step = k; break; }
                            if (height < z - StepDown) break;
                        }
                        if (step == 0) continue;
                    }
                    if (incoming != null)
                    {
                        if (!incoming.TryGetValue(next, out var previous)) incoming[next] = previous = [];
                        previous.Add(c);
                    }
                    if (seen.ContainsKey(next)) continue;
                    if (parents != null) parents[next] = c;
                    seen[next] = seen[c] + step;
                    queue.Enqueue(next);
                }
        }
        }
    }

    /// <summary>How many cells out (up to <paramref name="limit"/>) the floor round a place stays plain, level (within
    /// 12 units of its height) and clear of walls and low ceilings.</summary>
    public int Openness(Place p, int limit = 10)
    {
        var f = F(p);
        if (!IsPlain(p) || Blocked(p.X, p.Y, f.Z)) return 0;
        for (int r = 1; r <= limit; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || dx * dx + dy * dy > r * r + r) continue;
                    if (!_floors.TryGetValue((p.X + dx, p.Y + dy), out var list) || !Enumerable.Range(0, list.Count).Any(i => list[i].Ground == Ground.Plain && Math.Abs(list[i].Z - f.Z) <= 12 && !Covered(p.X + dx, p.Y + dy, i)) ||
                        list.Any(e => e.Z > f.Z + 12 && e.Z < f.Z + 160) || Blocked(p.X + dx, p.Y + dy, f.Z))
                        return r - 1;
                }
        return limit;
    }

    /// <summary>The nearest wall that rises over a place's floor (60 units or more over it, from at most 50 above it)
    /// within <paramref name="reach"/>: how far and where (the middle of its cell), or null. With <paramref name="ray"/>:
    /// only walls within about thirty degrees of that direction.</summary>
    public (float D, float X, float Y)? NearestWall(Vector3f p, float reach, (float X, float Y)? ray = null)
    {
        var (x, y) = CellOf(p.X, p.Y);
        int r = (int)MathF.Ceiling(reach / Cell);
        (float D, float X, float Y)? best = null;
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
            {
                if (!_walls.TryGetValue((x + dx, y + dy), out var list) || !list.Any(e => e.Hi >= p.Z + 60 && e.Lo <= p.Z + 50)) continue;
                float wx = (x + dx + 0.5f) * Cell, wy = (y + dy + 0.5f) * Cell, vx = wx - p.X, vy = wy - p.Y, d = MathF.Sqrt(vx * vx + vy * vy);
                if (d > reach || best is { } b && d >= b.D) continue;
                if (ray is { } q && (d < 1 || (vx * q.X + vy * q.Y) / d < 0.86f)) continue;
                best = (d, wx, wy);
            }
        return best;
    }

    /// <summary>Whether a place is a doorway's floor or lies within <paramref name="reach"/> of one (a homeworld's
    /// doorways are part of its ground: nothing is put in them or in front of them).</summary>
    public bool NearDoorway(Vector3f p, float reach)
    {
        if (!_hasDoorways) return false;
        int r = (int)MathF.Ceiling(reach / Cell);
        var (x, y) = CellOf(p.X, p.Y);
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
                if (_floors.TryGetValue((x + dx, y + dy), out var list) && list.Any(e => e.Ground == Ground.Doorway && Math.Abs(e.Z - p.Z) < 300)) return true;
        return false;
    }

    /// <summary>Spyro's walk from <paramref name="start"/> with the kinds of place along it (<see cref="Spyro2ScatterSurvey"/>).</summary>
    public Spyro2ScatterSurvey Survey(Vector3f start, IEnumerable<Vector3f>? also = null, bool requireReturn = false) => new(this, start, also, requireReturn);
}

/// <summary>The kind of place a floor is, as <see cref="Spyro2ScatterStudy"/> sorts the game's objects and
/// <see cref="Spyro2Scatter"/> chooses where to put them (the same sorting as Spyro the Dragon's Random objects,
/// <see cref="Editing.LevelScatter"/>): in a corner (walls on two sides), by a wall, on a narrow way (walls on both
/// sides, or a narrow strip of floor), out in the open, or on a raised place (a ledge, a hilltop, the top of a climb:
/// half a jump or more over the floor about it, or a small piece of floor at its own height).</summary>
public enum Spyro2ScatterWhere { Corner, Wall, Way, Open, Raised }

/// <summary>Where Spyro walks in a level from his start (<see cref="Spyro2ScatterFloor.Walk"/>), and for every floor he
/// reaches how open it is, how far along the walk, whether it is raised, and its kind of place with the wall it stands
/// by (that wall's foot and the way out from it).</summary>
public sealed class Spyro2ScatterSurvey
{
    public Spyro2ScatterFloor Floor { get; }
    public Vector3f Start { get; }
    /// <summary>Every floor reached, with its walking distance in cells.</summary>
    public IReadOnlyDictionary<Spyro2ScatterFloor.Place, int> Walk => _walk;
    /// <summary>The reached floors that are plain and level, in a fixed order (so a seed always gives the same level).</summary>
    public IReadOnlyList<Spyro2ScatterFloor.Place> Order { get; }
    public int Far { get; }
    private readonly Dictionary<Spyro2ScatterFloor.Place, Spyro2ScatterFloor.Place> _parents = [];

    /// <summary>Aim around a bend at the actual approach, without mistaking an earlier walk on a
    /// different storey or on the other side of a wall for the direction Spyro arrives from.</summary>
    public Vector3f Approach(Vector3f position)
    {
        if (Floor.Under(position, 24, 160) is not { } cell || !_walk.ContainsKey(cell)) return Start;
        var here = cell;
        for (int i = 0; i < 6 && _parents.TryGetValue(here, out var from); i++) here = from;
        return here == cell ? Start : Floor.Point(here);
    }
    /// <summary>Face the visible stretch of the way in. A longer look back up the
    /// path can put the aim on the other side of a corner or underneath a bridge.</summary>
    public Vector3f Arrival(Vector3f position)
    {
        if (Floor.Under(position, 24, 160) is not { } here || !_walk.ContainsKey(here)) return Start;
        var at = Floor.Point(here);
        Vector3f? last = null;
        for (int n = 0; n < 6 && _parents.TryGetValue(here, out var previous); n++)
        {
            var candidate = Floor.Point(previous);
            if (!ClearWalk(at, candidate)) break;
            last = candidate;
            here = previous;
        }
        // A glide or jump has no continuous final walk. Face the takeoff in that case.
        return last ?? (_parents.TryGetValue(here, out var takeoff) ? Floor.Point(takeoff) : Start);
    }

    private Dictionary<(int, int), List<(Vector3f At, int Walk)>>? _blocks;
    private readonly Dictionary<Spyro2ScatterFloor.Place, bool> _ends = [];

    /// <summary>The end of a way: nowhere in sight of it (some 400 units about, on its own storey) does the walk go on. That is
    /// where a found reward belongs: at the back of a side room, on top of a climb, in the last corner of a branch.</summary>
    public bool EndOfWay(Spyro2ScatterFloor.Place c)
    {
        if (_ends.TryGetValue(c, out bool known)) return known;
        if (!_walk.TryGetValue(c, out int here)) return false;
        _blocks ??= _walk.GroupBy(k => (k.Key.X >> 2, k.Key.Y >> 2)).ToDictionary(g => g.Key, g => g.Select(k => (Floor.Point(k.Key), k.Value)).ToList());
        var p = Floor.Point(c);
        for (int dx = -3; dx <= 3; dx++)
            for (int dy = -3; dy <= 3; dy++)
                if (_blocks.TryGetValue(((c.X >> 2) + dx, (c.Y >> 2) + dy), out var list))
                    foreach (var (q, walk) in list)
                        if (walk > here + 6 && Math.Abs(q.Z - p.Z) < 120 && (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) <= 420 * 420) return _ends[c] = false;
        return _ends[c] = true;
    }

    // Leave a straight run in front of a conversation and enough room behind it
    // for the home portal. Choose by actual route length, not distance across a ravine.
    internal sealed record Finish(Vector3f Gate, Vector3f Speaker, Vector3f Guard, Vector3f Approach);
    internal Finish? FindFinish(IReadOnlyCollection<Vector3f> occupied, Func<Vector3f, bool>? allowed = null)
    {
        if (Far < 20) return null;
        static float D(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
        bool Free(Vector3f at) => allowed?.Invoke(at) != false && !Floor.NearDoorway(at, 280) && !Floor.WallNear(at, 60, 6, 112)
            && occupied.All(p => Math.Abs(p.Z - at.Z) > 128 || D(p, at) >= 172 * 172);
        // Try a late clearing first, saving the deepest corners for secrets. In
        // particular, a large opening room should not get the exit by default.
        var choices = Order.Where(c => Depth(c) >= 0.57 && D(Floor.Point(c), Start) >= 800 * 800 && Openness(c) >= 3)
            .OrderBy(c => Math.Abs(Depth(c) - 0.83) - 0.018 * Openness(c)).ToList();
        // Keep a good approach on the route itself. A shortest path can bend
        // around a post or jump just before a perfectly usable plaza, though.
        // Only then look for another straight approach from earlier on the walk.
        foreach (bool alternate in new[] { false, true })
        foreach (var c in choices)
        {
            var gate = Floor.Point(c);
            if (!Free(gate)) continue;
            var back = c;
            while (D(Floor.Point(back), gate) < 416 * 416 && _parents.TryGetValue(back, out var p)) back = p;
            var from = Floor.Point(back);
            if (!alternate)
            {
                if (Stage(gate, from) is { } finish) return finish;
                continue;
            }
            float bearing = MathF.Atan2(from.Y - gate.Y, from.X - gate.X);
            for (int step = 0; step < 16; step++)
            {
                int offset = step % 2 == 0 ? -step / 2 : (step + 1) / 2;
                var (sin, cos) = MathF.SinCos(bearing + offset * (MathF.Tau / 16));
                var entry = new Vector3f(gate.X + 416 * cos, gate.Y + 416 * sin, gate.Z);
                if (Floor.Under(entry, 24, 24) is not { } cell ||
                    !_walk.TryGetValue(cell, out int distance) || distance + 7 > _walk[c] || Openness(cell) < 1) continue;
                if (Stage(gate, Floor.Point(cell)) is { } other) return other;
            }
        }
        return null;

        Finish? Stage(Vector3f gate, Vector3f from)
        {
            float span = MathF.Sqrt(D(from, gate));
            if (span < 384 || span > 480 || !ClearWalk(from, gate) || !Free(from)) return null;
            float x = (from.X - gate.X) / span, y = (from.Y - gate.Y) / span;
            Vector3f? Spot(float ahead, float side)
            {
                var at = new Vector3f(gate.X + ahead * x - side * y, gate.Y + ahead * y + side * x, gate.Z);
                if (Floor.Under(at, 18, 18) is not { } cell || !Reached(cell) || Openness(cell) < 2) return null;
                var q = Floor.Point(cell);
                return Free(q) && ClearWalk(q, gate) ? q : null;
            }
            if (Spot(324, 0) is not { } guard || !ClearWalk(guard, from)) return null;
            foreach (float side in new[] { 96f, -96f })
                if (Spot(112, side) is { } speaker && D(speaker, guard) >= 180 * 180 && ClearWalk(speaker, guard) &&
                    ClearWalk(from, speaker)) return new(gate, speaker, guard, from);
            return null;
        }
    }

    /// <summary>Snap the ends of planned detours to actual, clear floor. A marker on a
    /// rounded edge may move slightly inward, never to the floor above or below a bridge.
    /// Favour longer detours when only a few loose gems remain.</summary>
    internal IEnumerable<Spyro2ScatterFloor.Place> Detours(IReadOnlyList<Editing.DesignSpot>? sites,
        Func<Vector3f, bool> free, bool followBranches = false)
    {
        if (sites is not { Count: > 0 }) yield break;
        var candidates = new List<(Spyro2ScatterFloor.Place Cell, Vector3f At, bool End, int Effort)>();
        // A path that forks early can cost more of a round trip than a distant
        // corner on the main route. Count the extra walk after the last shared
        // step, keeping the two storeys of a crossing distinct.
        var spine = followBranches ? LongRoute().ToHashSet() : null;
        int ExtraWalk(Spyro2ScatterFloor.Place tip)
        {
            if (spine == null) return 0;
            var here = tip;
            while (!spine.Contains(here) && _parents.TryGetValue(here, out var prev)) here = prev;
            return _walk[tip] - _walk[here];
        }
        foreach (var site in sites.Where(m => m.Kind is "end" or "nook" or "top"))
        {
            var p = site.At;
            float best = 160 * 160;
            Spyro2ScatterFloor.Place? choice = null;
            var (x, y) = Spyro2ScatterFloor.CellOf(p.X, p.Y);
            for (int i = x - 5; i <= x + 5; i++)
            for (int j = y - 5; j <= y + 5; j++)
            {
                var q = new Vector3f((i + 0.5f) * Spyro2ScatterFloor.Cell, (j + 0.5f) * Spyro2ScatterFloor.Cell, p.Z);
                float d = (p.X-q.X)*(p.X-q.X) + (p.Y-q.Y)*(p.Y-q.Y);
                if (d >= best || Floor.Under(q, 32, 32) is not { } c || !_walk.TryGetValue(c, out int steps) ||
                    steps <= Spyro2Scatter.NearStartCells || (!followBranches && Depth(c) < 0.15) || !Floor.IsLevel(c) || Openness(c) < 1) continue;
                var at = Floor.Point(c);
                d += 4 * (p.Z-at.Z)*(p.Z-at.Z);
                if (d >= best || Floor.NearDoorway(at, 192) || Floor.WallNear(at, 32) || !free(at)) continue;
                best = d;
                choice = c;
            }
            if (choice is { } tip) candidates.Add((tip, Floor.Point(tip), followBranches && site.Kind == "end", ExtraWalk(tip)));
        }
        List<Vector3f> used = [];
        foreach (var (c, at, _, _) in candidates.OrderByDescending(k => k.End)
            .ThenByDescending(k => k.Effort).ThenByDescending(k => _walk[k.Cell]))
        {
            if (followBranches && !free(at)) continue;
            if (used.Any(u => Math.Abs(u.Z-at.Z) < 96 && (u.X-at.X)*(u.X-at.X)+(u.Y-at.Y)*(u.Y-at.Y) < 420*420)) continue;
            used.Add(at);
            yield return c;
        }
    }

    // A second, lower-value gem on the approach gives a clue to a hidden
    // reward. Stop at the first gap or bend that breaks the continuous line.
    internal Vector3f? ApproachGem(Spyro2ScatterFloor.Place tip, float spacing)
    {
        var at = Floor.Point(tip);
        var here = tip;
        float step = Math.Clamp(spacing, 112, 176);
        while (_parents.TryGetValue(here, out var prev))
        {
            var p = Floor.Point(prev);
            float dx = p.X - at.X, dy = p.Y - at.Y, d2 = dx * dx + dy * dy;
            if (d2 > 208 * 208 || !ClearWalk(p, at)) break;
            if (d2 >= step * step)
            {
                if (Openness(prev) >= 1 && !Floor.NearDoorway(p, 192) && !Floor.WallNear(p, 32)) return p;
                // A shortest walk often hugs a wall. Move the hint a cell
                // into the corridor if both legs still have clear floor.
                Vector3f? best = null;
                float error = float.MaxValue;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                {
                    if (x == 0 && y == 0) continue;
                    var q = new Vector3f(p.X + x * Spyro2ScatterFloor.Cell, p.Y + y * Spyro2ScatterFloor.Cell, p.Z);
                    float a = q.X - at.X, b = q.Y - at.Y, r2 = a * a + b * b;
                    if (r2 < step * step || r2 > 208 * 208 || r2 >= error ||
                        Floor.Under(q, 16, 16) is not { } n || !_walk.TryGetValue(n, out int cost) || cost >= _walk[tip] ||
                        Openness(n) < 1 || Floor.NearDoorway(q, 192) || Floor.WallNear(q, 32)) continue;
                    q = Floor.Point(n);
                    if (!ClearWalk(p, q) || !ClearWalk(q, at)) continue;
                    best = q;
                    error = r2;
                }
                if (best.HasValue) return best;
            }
            here = prev;
        }
        return null;
    }

    /// <summary>The shortest route to a distant part of the walk. Storeys remain distinct.</summary>
    public IEnumerable<Spyro2ScatterFloor.Place> LongRoute()
    {
        if (Order.Count == 0) yield break;
        var here = Order.MaxBy(c => _walk[c]);
        yield return here;
        while (_parents.TryGetValue(here, out var from))
        {
            yield return from;
            here = from;
        }
    }

    /// <summary>The way back from a place to the start, itself first.</summary>
    internal IEnumerable<Spyro2ScatterFloor.Place> WayBack(Spyro2ScatterFloor.Place from)
    {
        yield return from;
        while (_parents.TryGetValue(from, out var before)) yield return from = before;
    }

    private readonly Dictionary<Spyro2ScatterFloor.Place, int> _walk;
    private readonly HashSet<Spyro2ScatterFloor.Place> _raised = [];
    private readonly Dictionary<(int, int), float> _about = [];
    private readonly Dictionary<Spyro2ScatterFloor.Place, int> _open = [];
    private readonly Dictionary<Spyro2ScatterFloor.Place, (Spyro2ScatterWhere, float, float, float, float, bool)> _spot = [];

    internal Spyro2ScatterSurvey(Spyro2ScatterFloor floor, Vector3f start, IEnumerable<Vector3f>? also, bool requireReturn)
    {
        Floor = floor; Start = start;
        _walk = floor.Walk(start, also, requireReturn, _parents);
        Order = [.. _walk.Keys.Where(p => floor.IsPlain(p) && floor.IsLevel(p)).OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Layer)];
        Far = _walk.Count == 0 ? 0 : _walk.Values.Max();
        // Raised: half a jump or more over the middle height of the floor within about six hundred units (by squares of
        // eight cells), or a small piece of floor at its own height (an islet, a pillar's top, a ledge).
        var heights = new Dictionary<(int, int), List<float>>();
        foreach (var c in Order)
        {
            var key = (c.X >> 3, c.Y >> 3);
            if (!heights.TryGetValue(key, out var list)) heights[key] = list = [];
            list.Add(floor.Point(c).Z);
        }
        var middle = heights.ToDictionary(h => h.Key, h => { h.Value.Sort(); return (Z: h.Value[h.Value.Count / 2], N: h.Value.Count); });
        foreach (var key in middle.Keys)
        {
            var near = new List<(float Z, int N)>();
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                    if (middle.TryGetValue((key.Item1 + dx, key.Item2 + dy), out var m)) near.Add(m);
            near.Sort((a, b) => a.Z.CompareTo(b.Z));
            int half = near.Sum(m => m.N) / 2, run = 0;
            float z = near[^1].Z;
            foreach (var m in near) { run += m.N; if (run > half) { z = m.Z; break; } }
            _about[key] = z;
        }
        var byColumn = Order.GroupBy(c => (c.X, c.Y)).ToDictionary(g => g.Key, g => g.ToList());
        var seen = new HashSet<Spyro2ScatterFloor.Place>();
        foreach (var first in Order)
        {
            if (Raised0(first)) _raised.Add(first);
            if (!seen.Add(first)) continue;
            List<Spyro2ScatterFloor.Place> piece = [first];
            for (int k = 0; k < piece.Count; k++)
            {
                float z = floor.Point(piece[k]).Z;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (byColumn.TryGetValue((piece[k].X + dx, piece[k].Y + dy), out var list))
                            foreach (var n in list)
                                if (Math.Abs(floor.Point(n).Z - z) <= 12 && seen.Add(n)) piece.Add(n);
            }
            if (piece.Count < 240) _raised.UnionWith(piece.Where(c => _walk[c] > 10));
        }
    }

    private bool Raised0(Spyro2ScatterFloor.Place c) => Floor.Point(c).Z - (_about.TryGetValue((c.X >> 3, c.Y >> 3), out var z) ? z : Floor.Point(c).Z) >= 50;

    /// <summary>Short direct walk across the same layer. A leap across a gap or a detour
    /// around a wall is valid for the level route but breaks a gem trail or a flame approach.</summary>
    public bool ClearWalk(Vector3f from, Vector3f to)
    {
        float dx = to.X - from.X, dy = to.Y - from.Y;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy) / (Spyro2ScatterFloor.Cell / 2)));
        float z = from.Z;
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            var at = new Vector3f(from.X + t * dx, from.Y + t * dy, z);
            if (Floor.Under(at, 24, 24) is not { } under || !Reached(under) || !Floor.IsPlain(under) || !Floor.IsLevel(under)) return false;
            z = Floor.Point(under).Z;
            if (MathF.Abs(z - (from.Z + t * (to.Z - from.Z))) > 24 || Floor.WallNear(at with { Z = z }, 18, 6, 80)) return false;
        }
        return MathF.Abs(to.Z - z) <= 6;
    }

    public bool Reached(Spyro2ScatterFloor.Place p) => _walk.ContainsKey(p);

    /// <summary>Test branch tips on a return-route survey of the compiled terrain.
    /// Count a branch once, even if several cells around it are reachable. A floor
    /// on a lower storey in the same column cannot stand in for the branch.</summary>
    public (int Reached, int Total) BranchCoverage(IReadOnlyList<Editing.DesignSpot>? sites)
    {
        int reached = 0, total = 0;
        foreach (var site in sites ?? [])
        {
            if (site.Kind != "end") continue;
            total++;
            var p = site.At;
            if (Order.Any(c =>
            {
                var q = Floor.Point(c);
                return Math.Abs(p.Z - q.Z) <= 60 && (p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) < 236 * 236;
            })) reached++;
        }
        return (reached, total);
    }
    public bool Raised(Spyro2ScatterFloor.Place p) => _raised.Contains(p) || Raised0(p);
    /// <summary>How far along the walk a place is, as a share of the farthest (0 at the start).</summary>
    public double Depth(Spyro2ScatterFloor.Place p) => Far == 0 || !_walk.TryGetValue(p, out int w) ? 0 : w / (double)Far;
    public int Openness(Spyro2ScatterFloor.Place p) => _open.TryGetValue(p, out int o) ? o : _open[p] = Floor.Openness(p, 8);

    /// <summary>A place's kind and the wall it stands by: that wall's foot and the way out from it (no wall within 360
    /// units: the place itself, out along +x).</summary>
    public (Spyro2ScatterWhere At, float FootX, float FootY, float OutX, float OutY, bool Wall) Spot(Spyro2ScatterFloor.Place c)
    {
        if (_spot.TryGetValue(c, out var known)) return known;
        var q = Floor.Point(c);
        var near = Floor.NearestWall(q, 360);
        float ox = 1, oy = 0, fx = q.X, fy = q.Y;
        bool wall = near is { D: > 1 };
        if (near is { D: > 1 } w) { ox = (q.X - w.X) / w.D; oy = (q.Y - w.Y) / w.D; fx = w.X; fy = w.Y; }
        Spyro2ScatterWhere at;
        if (Raised(c)) at = Spyro2ScatterWhere.Raised;
        else if (near is { D: <= 190 })
            at = Floor.NearestWall(q, 230, (-oy, ox)) != null || Floor.NearestWall(q, 230, (oy, -ox)) != null ? Spyro2ScatterWhere.Corner : Spyro2ScatterWhere.Wall;
        else if (wall && Floor.NearestWall(q, 460, (ox, oy)) != null || !wall && Openness(c) <= 4) at = Spyro2ScatterWhere.Way;
        else at = Spyro2ScatterWhere.Open;
        return _spot[c] = (at, fx, fy, ox, oy, wall);
    }
}
