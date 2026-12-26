using System.Numerics;
using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Place = Spyro.Editor.Core.Spyro2.Spyro2ScatterFloor.Place;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Bounsa's route and the places of the actors it was fitted around, in editor units.</summary>
public sealed record Spyro2GlimmerHuntRoute(Vector3f Start, Vector3f[] Waypoints, Dictionary<int, Vector3f> Actors);

/// <summary>Moves the six lizards in Bounsa's hunt with their burrows and running routes on Glimmer's new ground.</summary>
internal static class Spyro2GlimmerHunt
{
    internal const int Level = 1, Lizard = 559, Burrow = 574, Guide = 37;
    private const int GuideClass = 578, GuidePathPointer = 0x30, WaypointCount = 71;
    private static readonly int[] Lizards = [38, 41, 43, 45, 47, 49];
    private static readonly int[] Burrows = [39, 40, 42, 44, 46, 50];
    private static readonly int[] Stops = [15, 22, 45, 65, 70];
    private static readonly int[] ActorIds = [Guide, .. Lizards, .. Burrows];
    private const int BurrowIndexOffset = 20;
    private const float BurrowSpacing = 380, ClearOfStart = 400;

    internal sealed record Fitted(Dictionary<int, Vector3f> Actors, Spyro2GlimmerHuntRoute? Escort);

    internal static Spyro2GlimmerHuntRoute? Active(Spyro2Level level, Spyro2LevelEdits? edits)
    {
        if (level.TemplateIndex != Level || edits?.NewGround?.GlimmerHunt is not { Waypoints.Length: WaypointCount } route ||
            edits.Start?.Position != route.Start || route.Actors is not { Count: 13 }) return null;
        return ActorIds.All(i => route.Actors.TryGetValue(i, out var position) &&
            edits.Find(i) is { Removed: false, PlacesFollow: true } change && change.Position == position) ? route : null;
    }

    /// <summary>A hunt fitted by 1.0.3 or 1.0.4, whose first or last place may have no floor in front of Bounsa (<see
    /// cref="CanTalk"/>): that place moved to the nearest one beside it that has, as Create BIN writes it. The same edits when
    /// both are safe, or no place near is.</summary>
    internal static Spyro2LevelEdits Mended(Spyro2Level level, Spyro2LevelEdits edits, Func<IReadOnlyList<Spyro2GroundKindRecord>> kinds)
    {
        if (Active(level, edits) is not { } route) return edits;
        var collision = Spyro2Collision.Read(edits.NewGround!.Collision, 0, level.Name);
        var floor = Spyro2ScatterFloor.From(collision, kinds());
        var (first, last) = (route.Actors[Guide], route.Waypoints[^1]);
        var (firstLizard, lastLizard) = (route.Actors[Lizards[0]], route.Actors[Lizards[^1]]);
        if (CanTalk(floor, first, firstLizard) && CanTalk(floor, last, lastLizard)) return edits;
        var triangles = Triangles(collision);
        Vector3f Near(Vector3f at, Vector3f lizard, Vector3f beside, float least, float most, bool aims)
        {
            if (CanTalk(floor, at, lizard)) return at;
            var (cx, cy) = Spyro2ScatterFloor.CellOf(at.X, at.Y);
            return Enumerable.Range(-9, 19).SelectMany(dx => Enumerable.Range(-9, 19).Select(dy =>
                    OnFloor(floor, new((cx + dx + 0.5f) * Spyro2ScatterFloor.Cell, (cy + dy + 0.5f) * Spyro2ScatterFloor.Cell, at.Z)))).OfType<Vector3f>()
                .Where(p => Distance(p, lizard) >= least && Distance(p, lizard) <= most && !floor.WallNear(p, 26, 8, 65) && CanTalk(floor, p, lizard) &&
                    Walkable(floor, p, beside) && (!aims || ShotClear(p, lizard, triangles)))
                .OrderBy(p => Distance(p, at)).Append(at).First();
        }
        first = Near(first, firstLizard, route.Waypoints[0], 260, 2800, false);
        last = Near(last, lastLizard, route.Waypoints[^2], 640, 860, true);
        var copy = System.Text.Json.JsonSerializer.Deserialize<Spyro2LevelEdits>(System.Text.Json.JsonSerializer.Serialize(edits))!;
        copy.NewGround!.GlimmerHunt = route with { Waypoints = [.. route.Waypoints[..^1], last], Actors = new(route.Actors) { [Guide] = first } };
        copy.Move(Guide, first);
        return copy;
    }

    private static (Vector3 A, Vector3 U, Vector3 V)[] Triangles(Spyro2Collision collision) =>
        [.. Enumerable.Range(0, collision.Count).Select(i =>
        {
            var (a, b, c, _) = collision.Triangle(i);
            return (A: Vector(a), U: Vector(b) - Vector(a), V: Vector(c) - Vector(a));
        })];

    internal static Fitted? Fit(Spyro2LevelData release, byte[] entry, Spyro2Collision collision,
        IReadOnlyList<Spyro2GroundKindRecord> kinds, Vector3f start, IReadOnlyList<(int Index, Vector3f To)> moved,
        IReadOnlyCollection<int> removed)
    {
        var lizards = release.Objects.Where(o => o.Class == Lizard && !o.Removed).ToArray();
        if (lizards.Length != Lizards.Length) return null;
        bool originalHunt = lizards.Select(o => o.Index).SequenceEqual(Lizards);
        var paths = Spyro2ScatterPlaces.Of(release.Level, entry);
        var logic = Spyro2LevelData.Subfile(entry, release.Level.Name)[3];
        var floor = Spyro2ScatterFloor.From(collision, kinds);
        var walk = floor.Walk(start, requireReturn: true);
        var anchors = walk.Keys.Where(p => floor.IsPlain(p) && floor.IsLevel(p)).Select(floor.Point).ToList();
        var previous = moved.ToDictionary(m => m.Index, m => m.To);
        Dictionary<int, Vector3f> placements = [];
        List<Vector3f> burrows = [];

        Dictionary<int, Vector3f[]> footprints = [];

        foreach (var lizard in lizards)
        {
            uint properties = lizard.PropertiesOffset;
            if (removed.Contains(lizard.Index) || properties == 0 || properties + (long)BurrowIndexOffset + sizeof(int) > logic.Size ||
                !paths.TryGetValue(lizard.Index, out var route)) return null;
            int id = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(logic.Offset + (int)properties + BurrowIndexOffset));
            if (id < 0 || id >= release.Objects.Count || removed.Contains(id) || placements.ContainsKey(id)) return null;
            var burrow = release.Objects[id];
            if (burrow.Class != Burrow || burrow.Removed) return null;

            var path = Sample(route.Select(p => new Vector3f(p.X / 16f, p.Y / 16f, p.Z / 16f)))
                .Append(lizard.Position).Select(p => new Vector3f(p.X - burrow.Position.X, p.Y - burrow.Position.Y, p.Z - burrow.Position.Z))
                .ToArray();
            if (originalHunt && id != Burrows[Array.IndexOf(Lizards, lizard.Index)]) originalHunt = false;
            footprints.Add(lizard.Index, [default, .. path]);
            var prior = previous.GetValueOrDefault(id, burrow.Position);
            bool Fits(Vector3f anchor) =>
                Distance(anchor, start) >= ClearOfStart && burrows.All(b => Distance(anchor, b) >= BurrowSpacing)
                && footprints[lizard.Index].All(point => Supports(floor, walk, Plus(anchor, point)));

            var at = anchors.OrderBy(p => Distance(p, prior) + MathF.Abs(p.Z - prior.Z) / 2)
                .Where(Fits).Select(p => (Vector3f?)p).FirstOrDefault();
            if (at is not { } found) return null;

            placements.Add(id, found);
            placements.Add(lizard.Index, Plus(found, path[^1]));
            burrows.Add(found);
        }
        var escort = originalHunt && release.Objects[Guide] is { Class: GuideClass, Removed: false } guide && !removed.Contains(Guide)
            ? FitEscort(release, collision, floor, walk, anchors, start, previous.GetValueOrDefault(Guide, guide.Position), placements, footprints)
            : null;
        return new(escort?.Actors ?? placements, escort);
    }

    /// <summary>After the first lizard, and again after the last, the game fades out and puts Spyro in front of Bounsa to talk
    /// (<see cref="Spyro2TalkGround"/>). Bounsa then faces the lizard, or +x when he was off the screen: both need floor.</summary>
    private static bool CanTalk(Spyro2ScatterFloor floor, Vector3f at, Vector3f lizard) =>
        Spyro2TalkGround.Clear(floor, at, 0) && Spyro2TalkGround.Clear(floor, at, Spyro2Scatter.Facing(at, lizard));

    private static bool Supports(Spyro2ScatterFloor floor, Dictionary<Place, int> walk, Vector3f at) =>
        floor.Under(at, 18, 26) is { } place && walk.ContainsKey(place) &&
        floor.IsPlain(place) && floor.IsLevel(place) && !floor.WallNear(at, 18, 10, 70);

    /// <summary>Rewrites only the guide's reserved route and the lift of later shallow hops. The actor positions and
    /// lizard paths are written through the normal object edits.</summary>
    internal static void WriteEscort(Spyro2GlimmerHuntRoute route, byte[] data, int blockStart, int properties,
        IReadOnlyList<int> starts, HashSet<int> fixups)
    {
        const int header = 12, stride = 16;
        int end = starts.FirstOrDefault(p => p > properties, -1) - blockStart;
        int pointer = properties + GuidePathPointer;
        int Read(int at) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));
        void Write(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at), value);
        const string error = "Bounsa's Glimmer route does not match the original game data.";
        if (properties < blockStart || pointer - blockStart + 4 > end || !fixups.Contains(pointer))
            throw new InvalidDataException(error);
        int path = Read(pointer - blockStart) - blockStart;
        if (path <= pointer - blockStart || (long)path + header + WaypointCount * stride > end ||
            (Read(path) & 0xFFFF) != WaypointCount ||
            !Stops.SequenceEqual(Enumerable.Range(0, WaypointCount).Where(i => (Read(path + header + i * stride + 12) & 7) == 1)))
            throw new InvalidDataException(error);
        for (int i = 0; i < WaypointCount; i++)
        {
            int at = path + header + i * stride;
            var (x, y, z) = Spyro2LevelWriter.World(route.Waypoints[i], "Bounsa's Glimmer route");
            Write(at, x); Write(at + 4, y); Write(at + 8, z);
            int flags = Read(at + 12);
            if (i > Stops[1] && (flags & 7) == 2)
            {
                // Keep Bounsa's airborne time short once the two spoken shooting lessons are over.
                // Cap the lift near the release's first small hop and keep the movement and animation flags.
                int lift = (flags >> 8) & 0x3FF;
                Write(at + 12, (flags & ~0x3FF00) | (Math.Min(lift == 0 ? 160 : lift, 72) << 8));
            }
        }
    }

    // The guide follows a route of his own, which has walking, hops, waits, and five shooting stops.
    // Fit the stops and the lizards together so his route doesn't lead Spyro to the wrong part of the map.
    private static Spyro2GlimmerHuntRoute? FitEscort(Spyro2LevelData release, Spyro2Collision collision,
        Spyro2ScatterFloor floor, Dictionary<Place, int> playerWalk, List<Vector3f> anchors, Vector3f start,
        Vector3f origin, Dictionary<int, Vector3f> initial, IReadOnlyDictionary<int, Vector3f[]> lizardFootprints)
    {
        var triangles = Triangles(collision);
        var firstTarget = initial[Lizards[0]];
        var candidates = anchors.Where(p => Distance(p, start) is >= 240 and <= 2800 &&
                Distance(p, firstTarget) >= 260 && !floor.WallNear(p, 26, 8, 65))
            .OrderBy(p => Distance(p, origin) + MathF.Abs(p.Z - origin.Z) / 2);
        List<Vector3f> tried = [];
        foreach (var place in candidates.Prepend(origin))
        {
            if (tried.Any(at => Distance(at, place) < 144) || OnFloor(floor, place) is not { } standing ||
                floor.Under(standing, 8, 8) is not { } cell || !playerWalk.ContainsKey(cell) || !CanTalk(floor, standing, firstTarget)) continue;
            tried.Add(standing);
            // The first lizard is armed when Bounsa gives Spyro a rock. There must be a place to back away
            // from its burrow and aim before Bounsa sets off for the next one.
            if (WalkOnFoot(standing, floor, 1050).Keys.Select(floor.Point).Any(p =>
                Distance(p, firstTarget) is >= 650 and <= 880 && MathF.Abs(p.Z - firstTarget.Z) <= 145 &&
                ShotClear(p, firstTarget, triangles)) &&
                FitLegs(release, floor, playerWalk, anchors, start, standing, initial, lizardFootprints, triangles) is { } escort)
                return escort;
            if (tried.Count == 4) break;
        }
        return null;
    }

    private static Spyro2GlimmerHuntRoute? FitLegs(Spyro2LevelData release, Spyro2ScatterFloor floor,
        Dictionary<Place, int> playerWalk, List<Vector3f> anchors, Vector3f start, Vector3f origin,
        Dictionary<int, Vector3f> initial, IReadOnlyDictionary<int, Vector3f[]> lizardFootprints, (Vector3 A, Vector3 U, Vector3 V)[] triangles)
    {
        var actors = new Dictionary<int, Vector3f>(initial) { [Guide] = origin };
        List<Vector3f> waypoints = [];
        List<Vector3f> usedBurrows = [initial[39]];
        List<Vector3f> usedStops = [];
        for (int stage = 0; stage < Stops.Length; stage++)
        {
            int lizard = Lizards[stage + 1], burrow = Burrows[stage + 1];
            var old = release.Objects[burrow].Position;
            var offset = Minus(release.Objects[lizard].Position, old);
            int slots = Stops[stage] + 1 - waypoints.Count;
            var graph = WalkOnFoot(origin, floor, slots * 340);
            var stands = graph.Where(pair => floor.IsLevel(pair.Key) && pair.Value.Cost >= (stage == 0 ? 850 : 480))
                .Select(pair => (At: floor.Point(pair.Key), Place: pair.Key, pair.Value.Cost))
                .Where(p => usedStops.All(s => Distance(p.At, s) >= 320) && !floor.WallNear(p.At, 26, 8, 65)).ToArray();

            // The third shot is Bounsa's lesson in aiming up. Use a raised target and a shorter shot
            // there; the other targets work with the longer shot from level ground.
            var shot = stage == 1
                ? (Range: 263f, Rise: 140f, MinRange: 210f, MaxRange: 520f, MinRise: 98f, MaxRise: 245f)
                : (Range: 740f, Rise: 0f, MinRange: 640f, MaxRange: 860f, MinRise: -180f, MaxRise: 300f);
            var prior = initial[burrow];
            bool found = false;
            foreach (var anchor in anchors.OrderBy(p => Distance(p, prior) + MathF.Abs(p.Z - prior.Z) / 2))
            {
                if (Distance(anchor, start) < ClearOfStart || usedBurrows.Any(p => Distance(p, anchor) < 440)) continue;
                if (!lizardFootprints[lizard].All(p => Supports(floor, playerWalk, Plus(p, anchor)))) continue;
                var target = Plus(anchor, offset);
                var nearby = stands.Where(p => Distance(p.At, target) >= shot.MinRange && Distance(p.At, target) <= shot.MaxRange
                        && target.Z - p.At.Z >= shot.MinRise && target.Z - p.At.Z <= shot.MaxRise)
                    .OrderBy(p => MathF.Abs(Distance(p.At, target) - shot.Range) + MathF.Abs(p.At.Z + shot.Rise - target.Z) * 0.6f
                        + MathF.Abs(p.Cost - slots * 125) * 0.20f);
                foreach (var stand in nearby)
                {
                    if (!ShotClear(stand.At, target, triangles)) continue;
                    // He gives the orb at the last stop.
                    if (stage == Stops.Length - 1 && !CanTalk(floor, stand.At, target)) continue;
                    var route = WalkRoute(floor, origin, stand.Place, graph, slots);
                    if (route is null) continue;
                    if (stage == 0 ? !ReserveHopLanding(floor, route, slots) : !Fill(floor, route, slots)) continue;
                    waypoints.AddRange(route.Skip(1));
                    actors[lizard] = target;
                    actors[burrow] = anchor;
                    origin = stand.At;
                    usedBurrows.Add(anchor);
                    usedStops.Add(origin);
                    found = true;
                    break;
                }
                if (found) break;
            }
            if (!found) return null;
        }
        return new(start, waypoints.ToArray(), actors);
    }

    private readonly record struct Step(Place? Previous, float Cost);

    private static Dictionary<Place, Step> WalkOnFoot(Vector3f start, Spyro2ScatterFloor floor, float limit)
    {
        Dictionary<Place, Step> graph = [];
        if (floor.Under(start, 22, 35) is not { } root) return graph;
        var open = new PriorityQueue<Place, float>();
        open.Enqueue(root, 0);
        graph[root] = new(null, 0);
        while (open.TryDequeue(out var from, out float cost))
        {
            if (cost > graph[from].Cost) continue;
            var point = floor.Point(from);
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector3f next = new(point.X + dx * Spyro2ScatterFloor.Cell, point.Y + dy * Spyro2ScatterFloor.Cell, point.Z);
                if (floor.Under(next, 23, 23) is not { } place || !floor.IsPlain(place)) continue;
                var at = floor.Point(place);
                float nextCost = cost + Distance(point, at);
                if (nextCost > limit || graph.TryGetValue(place, out var old) && old.Cost <= nextCost || !Walkable(floor, point, at)) continue;
                graph[place] = new(from, nextCost);
                open.Enqueue(place, nextCost);
            }
        }
        return graph;
    }

    private static List<Vector3f>? WalkRoute(Spyro2ScatterFloor floor, Vector3f start, Place end, Dictionary<Place, Step> graph, int slots)
    {
        var raw = new List<Vector3f>();
        for (Place? p = end; p is { } at; p = graph[at].Previous) raw.Add(floor.Point(at));
        if (raw.Count < 2) return null;
        raw.Reverse();
        raw[0] = start;
        List<Vector3f> route = [start];
        for (int i = 0; i < raw.Count - 1;)
        {
            int j = Math.Min(raw.Count - 1, i + 13);
            while (j > i && !Walkable(floor, raw[i], raw[j])) j--;
            if (i == j || route.Count > slots) return null;
            route.Add(raw[j]);
            i = j;
        }
        return route;
    }

    private static bool ReserveHopLanding(Spyro2ScatterFloor floor, List<Vector3f> route, int slots)
    {
        // The native hop is point 11. Let him descend before he reaches his first shooting stop.
        const int beforeHop = 12;
        float remaining = 540;
        for (int i = route.Count - 1; i > 0; i--)
        {
            float length = Distance(route[i - 1], route[i]);
            if (remaining > length) { remaining -= length; continue; }
            var p = Along(route[i], route[i - 1], remaining / length);
            if (OnFloor(floor, p) is not { } hop || Distance(hop, route[^1]) < 330) return false;
            List<Vector3f> prefix = [.. route.Take(i), hop], suffix = [hop, .. route.Skip(i)];
            if (!Walkable(floor, prefix[^2], hop) || !Walkable(floor, hop, suffix[1]) ||
                !Fill(floor, prefix, beforeHop) || !Fill(floor, suffix, slots - beforeHop)) return false;
            route.Clear();
            route.AddRange(prefix);
            route.AddRange(suffix.Skip(1));
            return true;
        }
        return false;
    }

    private static bool Fill(Spyro2ScatterFloor floor, List<Vector3f> route, int slots)
    {
        if (route.Count - 1 > slots) return false;
        while (route.Count - 1 < slots)
        {
            int longest = Enumerable.Range(1, route.Count - 1).MaxBy(i => Distance(route[i - 1], route[i]));
            if (OnFloor(floor, Along(route[longest - 1], route[longest], 0.5f)) is not { } at) return false;
            if (!Walkable(floor, route[longest - 1], at) || !Walkable(floor, at, route[longest])) return false;
            route.Insert(longest, at);
        }
        return true;
    }

    private static Vector3f? OnFloor(Spyro2ScatterFloor floor, Vector3f at)
    {
        if (floor.Under(at, 24, 24) is not { } place || !floor.IsPlain(place)) return null;
        float z = floor.Point(place).Z;
        return floor.Blocked(place.X, place.Y, z) ? null : at with { Z = z };
    }

    private static bool Walkable(Spyro2ScatterFloor floor, Vector3f a, Vector3f b)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Distance(a, b) / 10));
        float height = a.Z;
        for (int i = 0; i <= steps; i++)
        {
            if (OnFloor(floor, Along(a, b, i / (float)steps)) is not { } at || MathF.Abs(at.Z - height) > 24 ||
                floor.WallNear(at, 14, 8, 65)) return false;
            height = at.Z;
        }
        return true;
    }

    private static bool ShotClear(Vector3f at, Vector3f target, (Vector3 A, Vector3 U, Vector3 V)[] triangles)
    {
        Vector3 from = Vector(at) + new Vector3(0, 0, 38);
        Vector3 shot = Vector(target) + new Vector3(0, 0, 19) - from;
        foreach (var (a, u, v) in triangles)
        {
            Vector3 across = Vector3.Cross(shot, v);
            float scale = Vector3.Dot(u, across);
            if (MathF.Abs(scale) < 0.00001f) continue;
            Vector3 offset = from - a;
            float side = Vector3.Dot(offset, across) / scale;
            if (side is < 0 or > 1) continue;
            Vector3 cross = Vector3.Cross(offset, u);
            float along = Vector3.Dot(shot, cross) / scale;
            if (along >= 0 && side + along <= 1 && Vector3.Dot(v, cross) / scale is > 0.005f and < 0.995f) return false;
        }
        return true;
    }

    private static Vector3 Vector(Vector3f p) => new(p.X, p.Y, p.Z);
    private static Vector3f Along(Vector3f a, Vector3f b, float t) => Plus(a, new((b.X - a.X) * t, (b.Y - a.Y) * t, (b.Z - a.Z) * t));
    private static Vector3f Minus(Vector3f a, Vector3f b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    private static IEnumerable<Vector3f> Sample(IEnumerable<Vector3f> route)
    {
        Vector3f? previous = null;
        foreach (var point in route)
        {
            if (previous is { } from)
            {
                int steps = (int)MathF.Ceiling(Distance(from, point) / (Spyro2ScatterFloor.Cell / 2));
                for (int step = 1; step < steps; step++)
                {
                    float t = step / (float)steps;
                    yield return new(from.X + (point.X - from.X) * t, from.Y + (point.Y - from.Y) * t, from.Z + (point.Z - from.Z) * t);
                }
            }
            yield return point;
            previous = point;
        }
    }

    private static float Distance(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    private static Vector3f Plus(Vector3f a, Vector3f b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
}
