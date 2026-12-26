using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Grounding;

/// <summary><see cref="ObjectGrounding"/> for Spyro the Dragon's objects as the editor holds them (<see cref="Moby"/>):
/// the game's own classes at their measured heights, Spyro 2's and Year of the Dragon's kinds (their models converted
/// onto their feet, the gems cut to the host's gem) at their own game's clearance, the orbs and eggs of the other games
/// as the editor builds them. A creature that carries a run of its own is only set to its height (moving it sideways
/// would leave its run behind).</summary>
public static class Spyro1Grounding
{
    /// <summary>Spyro the Dragon's red gem (the size other games' gems are cut to in this game).</summary>
    public const int GemClass = 0x053;

    /// <summary>The object to ground for <paramref name="m"/> (its index in the list is its key).</summary>
    public static GroundObject For(int key, Moby m)
    {
        string name = string.IsNullOrWhiteSpace(m.DisplayLabel) ? "an object" : m.DisplayLabel;
        string source = m.CrossLevelSourceLevelKey ?? "";
        int row = m.CrossLevelSourceTrueIndex;
        GroundObject g;
        if ((Spyro2IntoSpyro1.IsKey(source) ? Spyro2IntoSpyro1.Find(source, row) : YotdIntoSpyro1.IsKey(source) ? YotdIntoSpyro1.Find(source, row) : null) is { } kind)
        {
            var game = YotdIntoSpyro1.IsKey(source) ? RestGame.Yotd : RestGame.Spyro2;
            g = kind.Category == Spyro2IntoSpyro1Category.Gem
                ? ObjectRest.Own(key, RestGame.Spyro1, GemClass, m.Position, name: name)
                : ObjectRest.Foreign(key, game, kind.Spyro2Class, m.Position, ObjectRest.OnItsFeet(ObjectRest.Find(game, kind.Spyro2Class)?.Model), name);
        }
        else if (m.ClassId == ObjectiveCollectibles.OrbClass)
            // Spyro 2's orb, raised in its model so its middle is OrbCentre over its origin (ObjectiveCollectibles.OrbModel); it bounces from there.
            g = new(key, m.Position, 0, 20, 40) { Hovers = true, Name = name };
        else g = ObjectRest.Own(key, RestGame.Spyro1, m.ClassId, m.Position, name: name);
        g = g with { Reach = MustReach(m) };
        return m.UniversalPathNodes is { Count: > 0 } ? g with { MaxShift = 0 } : g;
    }

    /// <summary>Corrects an animal or enemy's position and patrol together when it starts in an obstruction.
    /// The original route is kept unless a new position and every segment of its adjusted patrol fit the floor.</summary>
    public static (GroundedObject Object, List<int[]>? Route) GroundPatrol(GroundFloor floor, LevelFill.FloorGrid? grid,
        Moby moby, GroundObject obj, IReadOnlyCollection<Vector3f> occupied, GroundReach? reach, bool heightOnly = false)
    {
        var original = ObjectGrounding.Ground(floor, obj, occupied, reach);
        if (heightOnly || grid == null || obj.Free || moby.ClassId == LevelCompletionCheck.EggThiefClass
            || moby.UniversalPathNodes is not { Count: > 1 } nodes || nodes.Any(n => n.Length < 3))
            return (original, null);
        if (original.After.Fits && original.Moved == 0) return (original, null);

        var keep = original.Moved == 0 ? original : new GroundedObject(obj, obj.Position, original.Before, original.Before);
        var moved = original.After.Fits ? original
            : ObjectGrounding.Ground(floor, obj with { MaxShift = ObjectGrounding.MaxShift }, occupied, reach);
        var route = nodes.Select(n => new Vector3f(n[0] / 16f, n[1] / 16f, n[2] / 16f)).ToArray();
        IEnumerable<Vector3f> candidates = moved.After.Fits && moved.Changed ? [moved.Position] : [];
        if (reach != null)
        {
            var nearby = reach.Around(obj.Position, 384)
                .Select(p => floor.Nearest(p.X, p.Y, p.Z, 24) is { Surface: GroundSurface.Plain } ground
                    ? new Vector3f(p.X, p.Y, ground.Z + obj.Rest) : (Vector3f?)null)
                .OfType<Vector3f>();
            candidates = candidates.Concat(nearby);
        }
        float gap = ObjectGrounding.Gap + obj.Radius * 0.5f;
        foreach (var position in candidates)
        {
            if (position == obj.Position || occupied.Any(p => MathF.Abs(p.Z - position.Z) < 60
                && (p.X - position.X) * (p.X - position.X) + (p.Y - position.Y) * (p.Y - position.Y) < gap * gap)) continue;
            var check = ObjectGrounding.Check(floor, obj, position, reach);
            if (!check.Fits) continue;
            var start = position with { Z = position.Z - obj.Rest };
            if (LevelFill.FitRoute(grid, obj.Position, route, start, points => PatrolFits(floor, obj, start, points, reach)) is not { } fitted)
                continue;
            return (new(obj, position, original.Before, check),
                [.. fitted.Select(p => new[] { (int)MathF.Round(p.X * 16), (int)MathF.Round(p.Y * 16), (int)MathF.Round(p.Z * 16) })]);
        }
        return (keep, null);
    }

    private static bool PatrolFits(GroundFloor floor, GroundObject actor, Vector3f start, IReadOnlyList<Vector3f> route, GroundReach? reach)
    {
        var from = start;
        foreach (var to in route)
        {
            float dx = to.X - from.X, dy = to.Y - from.Y;
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy) / 24));
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = from.X + dx * t, y = from.Y + dy * t;
                float z = from.Z + (to.Z - from.Z) * t;
                if (floor.Nearest(x, y, z, 24) is not { Surface: GroundSurface.Plain } ground
                    || !ObjectGrounding.Check(floor, actor, new(x, y, ground.Z + actor.Rest), reach).Fits)
                    return false;
            }
            from = to;
        }
        return true;
    }

    /// <summary>Moves a linked group to nearby ground without changing any native offsets. Every member that stands
    /// on the ground needs room for its own footprint. A group that already fits needs no move; null means no fit nearby.</summary>
    public static Vector3f? FitLinked(GroundFloor floor, IReadOnlyList<Moby> members, IEnumerable<Vector3f> occupied,
        GroundReach? reach, float maxShift)
    {
        var objects = members.Select((m, i) => For(i, m)).Where(o => !o.Free || o.Reach).ToArray();
        if (objects.All(o =>
        {
            var before = ObjectGrounding.Check(floor, o, o.Position, reach);
            return o.Free ? before.Verdict != GroundVerdict.OutOfBounds : before.Fits;
        }))
            return default(Vector3f);

        var others = occupied.ToArray();
        Vector3f? At(float dx, float dy)
        {
            float low = -96, high = 96, least = float.MaxValue, rest = 0;
            foreach (var o in objects.Where(o => !o.Free))
            {
                var pos = LinkedPosition(o.Position, new(dx, dy, 0));
                if (floor.Nearest(pos.X, pos.Y, pos.Z - o.Rest, 96) is not { Surface: GroundSurface.Plain } ground)
                    return null;
                float tolerance = ObjectGrounding.Tolerance(o.Height) - 0.125f;
                float lift = ground.Z + o.Rest - pos.Z;
                low = MathF.Max(low, lift - tolerance);
                high = MathF.Min(high, lift + tolerance);
                // The lowest thing in the group may be off by the least: it says where the group stands.
                if (tolerance < least || tolerance == least && lift > rest) (least, rest) = (tolerance, lift);
                if (low > high) return null;
            }

            // At its resting height first. (The least move that still counts as standing set every dragon's pedestal, 6 units
            // tall, 1.9 into the floor, which then showed in pieces: the games' 77 dragons stand 7.7 over their floor, ours 5.8.)
            foreach (float dz in new[] { Math.Clamp(rest, low, high), Math.Clamp(0, low, high), (low + high) / 2, high })
            {
                var shift = new Vector3f(MathF.Round(dx * 16) / 16, MathF.Round(dy * 16) / 16, MathF.Round(dz * 16) / 16);
                if (objects.All(o =>
                {
                    var pos = LinkedPosition(o.Position, shift);
                    var fit = ObjectGrounding.Check(floor, o, pos, reach);
                    if (o.Free ? fit.Verdict == GroundVerdict.OutOfBounds : fit.Verdict != GroundVerdict.Fits) return false;
                    if (dx == 0 && dy == 0) return true;
                    float gap = ObjectGrounding.Gap + o.Radius * 0.5f;
                    return !others.Any(p => MathF.Abs(p.Z - pos.Z) < 60
                        && (p.X - pos.X) * (p.X - pos.X) + (p.Y - pos.Y) * (p.Y - pos.Y) < gap * gap);
                })) return shift;
            }
            return null;
        }

        if (At(0, 0) is { } here) return here;
        const float step = 24;
        for (float radius = step; radius <= maxShift; radius += step)
        {
            int samples = (int)MathF.Ceiling(2 * MathF.PI * radius / step);
            for (int i = 0; i < samples; i++)
            {
                float angle = i * 2 * MathF.PI / samples;
                if (At(radius * MathF.Cos(angle), radius * MathF.Sin(angle)) is { } nearby) return nearby;
            }
        }
        return null;
    }

    /// <summary>A linked position after a common translation in native world units.</summary>
    public static Vector3f LinkedPosition(Vector3f from, Vector3f shift) => new(
        MathF.Round(from.X * 16) / 16 + shift.X,
        MathF.Round(from.Y * 16) / 16 + shift.Y,
        MathF.Round(from.Z * 16) / 16 + shift.Z);

    /// <summary>Spyro must reach it: what gives or holds gems (gems, chests, baskets, enemies that give gems), keys, eggs,
    /// orbs and dragons.</summary>
    public static bool MustReach(Moby m) => m.TreasureValue > 0 || m.IsGemLike || m.IsKey || m.IsChest
        || m.ClassId is ObjectiveCollectibles.OrbClass or ObjectiveCollectibles.EggClass or Spyro.Editor.Core.Spyro2.Spyro2Objectives.DragonModelClass;

    /// <summary>Stands <paramref name="mobys"/> on <paramref name="floor"/> (or only checks them): the report's objects in
    /// the same order; the caller moves each changed one (with what is linked to it).</summary>
    public static GroundingReport Ground(GroundFloor floor, IReadOnlyList<Moby> mobys, bool check = false, GroundReach? reach = null, Func<Moby, bool>? mustReach = null)
    {
        var objects = mobys.Select((m, i) => mustReach is { } must ? For(i, m) with { Reach = must(m) } : For(i, m)).ToList();
        return check ? ObjectGrounding.Check(floor, objects, reach) : ObjectGrounding.Ground(floor, objects, reach);
    }
}
