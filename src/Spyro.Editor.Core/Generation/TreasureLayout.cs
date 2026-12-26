using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Generation;

/// <summary>Puts a new ground's treasure in order once all of it has a place, by what the games' own levels show: chests, baskets
/// and vases stand in little groups of one or two kinds at the foot of a wall or in a corner (Spyro 2: 78 of 100 have another
/// beside them, Year of the Dragon: 63), few loose gems lie alone, and rows of gems lead somewhere: to an orb, an egg, a group of
/// chests, the end of a side way, the way home. Nothing is added or taken away: what stands alone out in the open moves.
/// The same seed gives the same places.</summary>
internal static class TreasureLayout
{
    /// <summary>As far apart as two pieces of treasure still belong together (the games' groups).</summary>
    internal const float Beside = 220;
    /// <summary>The shares aimed at: containers in a group, gems in a row, gems alone.</summary>
    internal const double Grouped = 0.76, Grouped3 = 0.68, InRows = 0.24, Alone = 0.15;
    internal const int MostInGroup = 4;

    /// <summary>One piece of treasure on its floor point.</summary>
    internal sealed class Thing(Vector3f at, int kind, bool holder)
    {
        public Vector3f At { get; internal set; } = at;
        public int Kind { get; } = kind;
        public bool Holder { get; } = holder;
        public bool Moved { get; internal set; }
        /// <summary>The group a moved thing belongs to now.</summary>
        public int Group { get; internal set; }
    }

    internal static float Gap(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <param name="rewards">Where orbs, talismans or eggs lie: rows of gems lead there first.</param>
    /// <param name="ends">The level's way home.</param>
    /// <param name="fits">Whether a thing may stand at a floor point, as far as walls, doorways, people, enemies and the start go.</param>
    /// <param name="moved">Called after each move with the place it left.</param>
    internal static void Compose(long seed, Spyro2ScatterSurvey survey, IReadOnlyList<Thing> things, IReadOnlyList<Vector3f> rewards, IReadOnlyList<Vector3f> ends,
        IReadOnlyList<Vector3f> foes, Func<Thing, Vector3f, bool> fits, Action<Thing, Vector3f>? moved = null, double grouped = Grouped)
    {
        var floor = survey.Floor;
        var rnd = new LevelRandom(seed ^ 0x54524541);
        var holders = things.Where(t => t.Holder).ToList();
        var gems = things.Where(t => !t.Holder).ToList();
        int group = 0;
        Spyro2ScatterFloor.Place? Cell(Vector3f p) => floor.Under(p, 24, 48) is { } c && survey.Reached(c) ? c : null;
        double Depth(Vector3f p) => Cell(p) is { } c ? survey.Depth(c) : 0.5;
        Vector3f? Ground(float x, float y, float z)
        {
            if (floor.Under(new(x, y, z + 24), 0, 48) is not { } u || !floor.IsPlain(u) || !floor.IsLevel(u) || !survey.Reached(u) || survey.Openness(u) < 1) return null;
            return new(MathF.Round(x), MathF.Round(y), floor.Point(u).Z);
        }
        // How good a place is to find treasure at: with its back to something, at the end of a way, behind a guard, by a reward.
        double Site(Vector3f p)
        {
            if (Cell(p) is not { } c) return -1;
            double v = survey.Spot(c).At switch { Spyro2ScatterWhere.Corner => 1, Spyro2ScatterWhere.Wall => 0.8, Spyro2ScatterWhere.Raised => 0.5, Spyro2ScatterWhere.Way => 0.1, _ => 0 };
            if (survey.EndOfWay(c)) v += 0.4;
            if (foes.Any(f => Gap(f, p) <= 350)) v += 0.3;
            if (rewards.Any(r => Gap(r, p) is > 130 and < 420)) v += 0.3;
            return v;
        }
        List<Thing> Group(Thing of, List<Thing> among)
        {
            List<Thing> all = [of];
            for (int k = 0; k < all.Count; k++) all.AddRange(among.Where(o => !all.Contains(o) && Gap(o.At, all[k].At) <= Beside).ToList());
            return all;
        }
        void Move(Thing t, Vector3f to, int id)
        {
            var was = t.At;
            t.At = to; t.Moved = true; t.Group = id;
            moved?.Invoke(t, was);
        }

        // Containers: the most exposed of those standing alone joins another, by a wall or in a corner.
        HashSet<Thing> stuck = [];
        for (int guard = 0; guard < 3 * holders.Count; guard++)
        {
            var alone = holders.Where(h => holders.All(o => o == h || Gap(o.At, h.At) > Beside)).ToList();
            if (alone.Count <= (1 - grouped) * holders.Count + 1e-6) break;
            if (alone.Where(h => !stuck.Contains(h)).OrderBy(h => Site(h.At)).FirstOrDefault() is not { } mover) break;
            double depth = Depth(mover.At), bestScore = double.MinValue;
            (Thing By, Vector3f At)? best = null;
            foreach (var by in holders)
            {
                if (by == mover) continue;
                var about = Group(by, holders);
                about.Remove(mover);
                if (about.Count >= MostInGroup || about.Select(o => o.Kind).Append(mover.Kind).Distinct().Count() > 2) continue;
                double worth = 0.5 * Site(by.At) + (about.All(o => o.Kind == mover.Kind) ? 0.25 : 0) - 1.2 * Math.Abs(Depth(by.At) - depth) - 0.08 * (about.Count - 1);
                if (worth + 0.9 <= bestScore) continue;
                for (int k = 0; k < 24; k++)
                {
                    var (sin, cos) = MathF.SinCos(k % 12 * MathF.Tau / 12);
                    float reach = k < 12 ? 92 : 112;
                    if (Ground(by.At.X + reach * cos, by.At.Y + reach * sin, by.At.Z) is not { } at || things.Any(o => o != mover && Gap(o.At, at) < (o.Holder ? 84 : 60)) ||
                        !survey.ClearWalk(by.At, at) || !fits(mover, at)) continue;
                    double score = worth + 0.6 * Math.Min(1.4, Site(at)) + 0.04 * rnd.NextDouble();
                    if (score > bestScore) { bestScore = score; best = (by, at); }
                }
            }
            if (best is not { } found) { stuck.Add(mover); continue; }
            if (!found.By.Moved) { found.By.Group = ++group; }
            Move(mover, found.At, found.By.Group);
        }

        // Gems: rows back along the way from a reward, a group, a side way's end, the way home.
        bool Lone(Thing g) => things.All(o => o == g || Gap(o.At, g.At) > Beside);
        bool InRow(Thing x)
        {
            foreach (var a in gems)
            {
                float r = Gap(a.At, x.At);
                if (a == x || r is < 24 or > 260) continue;
                foreach (var b in gems)
                    if (b != a && b != x && Gap(b.At, x.At) is >= 24 and <= 260 &&
                        (Gap(new(2 * x.At.X - a.At.X, 2 * x.At.Y - a.At.Y, b.At.Z), b.At) < 0.3f * r || Gap(new(2 * a.At.X - x.At.X, 2 * a.At.Y - x.At.Y, b.At.Z), b.At) < 0.3f * r)) return true;
            }
            return false;
        }
        double Share(Func<Thing, bool> of) => gems.Count == 0 ? 0 : gems.Count(of) / (double)gems.Count;
        HashSet<Thing> keep = [];
        // Who can be spared: gems alone in the open first, then those alone at an end, then the odd ones of big heaps.
        List<Thing> Spare()
        {
            var alone = gems.Where(g => !keep.Contains(g) && Lone(g)).ToList();
            var crowd = gems.Where(g => !keep.Contains(g) && !alone.Contains(g) && !InRow(g) && gems.Count(o => o != g && Gap(o.At, g.At) <= 150) >= 3);
            return [.. alone.OrderBy(g => Site(g.At) >= 1 ? 1 : 0), .. crowd];
        }
        var sideEnds = gems.Where(g => Cell(g.At) is { } c && survey.Depth(c) >= 0.15 && survey.EndOfWay(c)).Select(g => (g.At, Room: 112f, Prize: false, Of: (Thing?)g)).ToList();
        var groups = holders.Where(h => Depth(h.At) >= 0.12 && Group(h, holders).Count >= 2).Select(h => (h.At, Room: 112f, Prize: false, Of: (Thing?)h)).ToList();
        rnd.Shuffle(sideEnds); rnd.Shuffle(groups);
        var goals = rewards.Select(r => (At: r, Room: 144f, Prize: true, Of: (Thing?)null)).Concat(ends.Select(e => (At: e, Room: 208f, Prize: false, Of: (Thing?)null))).ToList();
        for (int k = 0; k < Math.Max(sideEnds.Count, groups.Count); k++) { if (k < groups.Count) goals.Add(groups[k]); if (k < sideEnds.Count) goals.Add(sideEnds[k]); }
        List<Vector3f> led = [];
        foreach (var goal in goals)
        {
            if (!goal.Prize && Share(InRow) >= InRows && Share(Lone) <= Alone) break;
            if (goal.Prize && Share(InRow) >= InRows + 0.12) continue;
            if (led.Any(l => Gap(l, goal.At) < 420) || floor.Under(goal.At, 40, 260) is not { } from || !survey.Reached(from)) continue;
            int want = goal.Prize ? rnd.Next(4, 7) : rnd.Next(3, 6);
            var spare = Spare();
            if (goal.Of is { } mine) spare.Remove(mine);
            if (spare.Count < 3) { if (goal.Prize) continue; break; }
            var trail = Trail(from, goal.At, goal.Room, want, rnd.Next(100, 125), gems[0]);
            if (trail.Count < 3) continue;
            double depth = survey.Depth(from);
            int id = ++group;
            spare = [.. spare.Select((g, i) => (g, Key: (Lone(g) ? 0 : 1) + Math.Abs(Depth(g.At) - depth))).OrderBy(x => x.Key).Select(x => x.g)];
            for (int k = 0; k < Math.Min(trail.Count, spare.Count); k++) { Move(spare[k], trail[k], id); keep.Add(spare[k]); }
            if (goal.Of is { Holder: false } end) keep.Add(end);
            led.Add(goal.At);
        }
        // Still too many alone: little heaps of two or three at the best of their places (a corner, a wall's foot, behind a guard).
        stuck.Clear();
        while (Share(Lone) > Alone)
        {
            var alone = gems.Where(g => !keep.Contains(g) && !stuck.Contains(g) && Lone(g)).OrderBy(g => Site(g.At)).ToList();
            if (alone.Count == 0) break;
            var mover = alone[0];
            double depth = Depth(mover.At), bestScore = double.MinValue;
            (Thing By, Vector3f At)? best = null;
            foreach (var by in gems.Concat(holders))
            {
                if (by == mover || gems.Count(o => o != mover && Gap(o.At, by.At) <= 150) > 2) continue;
                double worth = 0.6 * Site(by.At) + (Lone(by) ? 0.5 : 0) - 1.5 * Math.Abs(Depth(by.At) - depth);
                if (worth <= bestScore) continue;
                for (int k = 0; k < 8; k++)
                {
                    var (sin, cos) = MathF.SinCos(k * MathF.Tau / 8);
                    if (Ground(by.At.X + 88 * cos, by.At.Y + 88 * sin, by.At.Z) is not { } at || things.Any(o => o != mover && Gap(o.At, at) < 64) || !survey.ClearWalk(by.At, at) || !fits(mover, at)) continue;
                    bestScore = worth; best = (by, at);
                    break;
                }
            }
            if (best is not { } heap) { stuck.Add(mover); continue; }
            if (!heap.By.Moved) heap.By.Group = ++group;
            Move(mover, heap.At, heap.By.Group);
        }

        // Places at a steady step back along the way Spyro comes, a clear walk from one to the next.
        List<Vector3f> Trail(Spyro2ScatterFloor.Place from, Vector3f goal, float room, int count, float step, Thing gem)
        {
            List<Vector3f> trail = [];
            var last = floor.Point(from);
            var before = last;
            float along = 0, next = room;
            foreach (var c in survey.WayBack(from).Skip(1))
            {
                var p = floor.Point(c);
                float hop = MathF.Sqrt((p.X - before.X) * (p.X - before.X) + (p.Y - before.Y) * (p.Y - before.Y));
                // (A jump or a glide breaks a row.)
                if (hop > 1.6f * Spyro2ScatterFloor.Cell) { if (trail.Count > 0) break; along = 0; next = step; before = p; last = p; continue; }
                along += hop; before = p;
                if (along < next) continue;
                // The way hugs the walls and corners it goes round: a cell or two into the open where that keeps the row's line.
                Vector3f? at = null;
                double least = double.MaxValue;
                for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        if (Ground(p.X + 32 * dx, p.Y + 32 * dy, p.Z) is not { } q || Gap(q, goal) < room - 16 || trail.Any(t => Gap(t, q) < step - 24) || things.Any(o => Gap(o.At, q) < (keep.Contains(o) ? 190 : 64)) || !fits(gem, q)) continue;
                        float gap = Gap(q, last);
                        if (trail.Count > 0 && (gap > step + 40 || !survey.ClearWalk(last, q))) continue;
                        double bend = 0;
                        if (trail.Count > 1) { var s = trail[^2]; bend = Gap(new(2 * last.X - s.X, 2 * last.Y - s.Y, q.Z), q) / step; }
                        double cost = 0.35 * (Math.Abs(dx) + Math.Abs(dy)) + (trail.Count > 0 ? Math.Abs(gap - step) / 24 : 0) + 2.2 * bend - 0.3 * Math.Min(3, survey.Openness(Cell(q)!.Value));
                        if (cost < least) { least = cost; at = q; }
                    }
                if (at is not { } put)
                {
                    if (trail.Count > 0 || along > room + 3 * step) break;
                    continue;
                }
                trail.Add(put); last = put;
                next = along + step;
                if (trail.Count >= count) break;
            }
            return trail;
        }
    }
}
