using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Rules shared by the two editors that fit measured groups onto the terrain.</summary>
internal static class EncounterLayout
{
    // Grounding may still move a creature onto adjacent flat floor. Leave that margin
    // and a unit for coordinate rounding. A ledge above the arrival is still too close.
    internal static bool ClearStart(Vector3f p, Vector3f start, float minimum)
    {
        float dx = p.X - start.X, dy = p.Y - start.Y;
        float radius = minimum + Grounding.ObjectGrounding.MaxShift + 1;
        return dx * dx + dy * dy >= radius * radius;
    }

    // Use the source level's distances, without treating a pair as two separate fights.
    // XY distances are in the native units shared by the second and third games.
    internal static (float Spacing, int[] Partners) Measure(IReadOnlyList<Vector3f> enemies)
    {
        List<(int A, int B, float D)> close = [];
        var nearest = Enumerable.Repeat(float.PositiveInfinity, enemies.Count).ToArray();
        for (int i = 0; i < enemies.Count; i++)
        for (int j = i + 1; j < enemies.Count; j++)
        {
            var a = enemies[i];
            var b = enemies[j];
            if (Math.Abs(a.Z - b.Z) > 90) continue;
            float dx = a.X - b.X, dy = a.Y - b.Y;
            float d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < 90) continue; // stacked actors and linked parts
            if (d < 300) close.Add((i, j, d));
            else
            {
                nearest[i] = Math.Min(nearest[i], d);
                nearest[j] = Math.Min(nearest[j], d);
            }
        }
        var partners = Enumerable.Repeat(-1, enemies.Count).ToArray();
        foreach (var (i, j, _) in close.OrderBy(p => p.D))
            if (partners[i] < 0 && partners[j] < 0) { partners[i] = j; partners[j] = i; }
        var gaps = nearest.Where(float.IsFinite).Order().ToArray();
        // Leave room for turns and for the approach to the next group on smaller maps.
        float spacing = gaps.Length == 0 ? 460 : Math.Clamp(gaps[gaps.Length / 2] * 0.84f, 380, 560);
        return (spacing, partners);
    }

    /// <summary>What an area is: as far as Spyro takes in at once from its middle.</summary>
    internal const float AreaReach = 900;

    /// <summary>Which enemy stands at which of the places found for them (the place's number to the enemy's), so that an area
    /// belongs to one kind, two where areas meet, as in the games' own levels: there three in five enemies have their own
    /// kind beside them. The places stay as they are; enemies of different kinds change places while that leaves fewer
    /// unlike neighbours, or while it brings a kind nearer the part of the way where the level has it
    /// (<paramref name="along"/>: the places', <paramref name="home"/>: the enemies', 0 to 1).</summary>
    internal static int[] Territories(IReadOnlyList<Vector3f> sites, IReadOnlyList<int> kinds, IReadOnlyList<double> along, IReadOnlyList<double> home, Func<int, int, bool> fits, double ownKind = 1)
    {
        int n = sites.Count;
        int[] who = [.. Enumerable.Range(0, n)];
        if (n < 3 || kinds.Distinct().Count() < 2) return who;
        // How much two places have to do with each other: all of it side by side, nothing an area apart.
        var near = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < i; j++)
            {
                float x = sites[i].X - sites[j].X, y = sites[i].Y - sites[j].Y, z = 2 * (sites[i].Z - sites[j].Z);
                near[i, j] = near[j, i] = Math.Max(0, 1 - Math.Sqrt(x * x + y * y + z * z) / AreaReach);
            }
        double Unlike(int site, int kind, int but)
        {
            double sum = 0;
            for (int k = 0; k < n; k++) if (k != site && k != but && kinds[who[k]] != kind) sum += near[site, k];
            return sum;
        }
        for (int round = 0; round < 40; round++)
        {
            double best = -1e-6; int a = -1, b = -1;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                {
                    int p = who[i], q = who[j];
                    if (kinds[p] == kinds[q]) continue;
                    double now = Unlike(i, kinds[p], j) + Unlike(j, kinds[q], i) + 0.6 * (Math.Abs(along[i] - home[p]) + Math.Abs(along[j] - home[q]));
                    double then = Unlike(i, kinds[q], j) + Unlike(j, kinds[p], i) + 0.6 * (Math.Abs(along[i] - home[q]) + Math.Abs(along[j] - home[p]));
                    if (then - now < best && fits(q, i) && fits(p, j)) { best = then - now; a = i; b = j; }
                }
            if (a < 0) break;
            (who[a], who[b]) = (who[b], who[a]);
        }
        // Not one kind alone everywhere, though: a second kind stands in where two areas meet, till no more of the enemies have
        // their own kind beside them than in the games.
        for (int round = 0; round < n; round++)
        {
            double share = OwnKindShare(sites, [.. who.Select(e => kinds[e])]);
            if (share <= ownKind) break;
            double best = 0; int a = -1, b = -1;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                {
                    int p = who[i], q = who[j];
                    if (kinds[p] == kinds[q] || !fits(q, i) || !fits(p, j)) continue;
                    (who[i], who[j]) = (q, p);
                    // (As near to it as one change of places comes, from either side.)
                    double gain = Math.Abs(share - ownKind) - Math.Abs(OwnKindShare(sites, [.. who.Select(e => kinds[e])]) - ownKind);
                    // (The nearest of the other area, not one from the level's far end; at most two kinds to an area.)
                    double worth = gain / (0.15 + Math.Abs(along[i] - along[j])) * (KindsAbout(i) > 2 || KindsAbout(j) > 2 ? 0.2 : 1);
                    (who[i], who[j]) = (p, q);
                    if (gain > 1e-6 && worth > best) { best = worth; a = i; b = j; }
                }
            if (a < 0) break;
            (who[a], who[b]) = (who[b], who[a]);
        }
        return who;

        int KindsAbout(int site) => Enumerable.Range(0, n).Where(k => near[site, k] > 0 || k == site).Select(k => kinds[who[k]]).Distinct().Count();
    }

    /// <summary>Of the (up to two) nearest enemies about each within an area, how many are of its own kind (0 to 1; 1 when none has
    /// another about it). Measured over the games' own levels: Spyro 2 0.59, Year of the Dragon 0.75 (the middle level).</summary>
    internal static double OwnKindShare(IReadOnlyList<Vector3f> sites, IReadOnlyList<int> kinds)
    {
        int own = 0, all = 0;
        for (int i = 0; i < sites.Count; i++)
            foreach (var (_, k) in Enumerable.Range(0, sites.Count).Where(k => k != i).Select(k => (D: Gap3(sites[i], sites[k]), k)).Where(x => x.D <= AreaReach).OrderBy(x => x.D).ThenBy(x => x.k).Take(2))
            {
                all++;
                if (kinds[k] == kinds[i]) own++;
            }
        return all == 0 ? 1 : own / (double)all;

        static float Gap3(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
    }
    internal const double OwnKindBeside2 = 0.59, OwnKindBeside3 = 0.75;

    /// <summary>The same where the enemies' kinds are still to be chosen: the number of the kind (the first is met first) each
    /// place's area belongs to. Areas grow from places far apart from each other, the first nearest the start.</summary>
    internal static int[] Areas(IReadOnlyList<Vector3f> sites, Vector3f start, int kinds)
    {
        static float Apart(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + 4 * (a.Z - b.Z) * (a.Z - b.Z));
        var hearts = new List<Vector3f>();
        if (sites.Count == 0) return [];
        hearts.Add(sites.MinBy(p => Apart(p, start)));
        while (hearts.Count < kinds)
        {
            var next = sites.MaxBy(p => hearts.Min(h => Apart(p, h)));
            if (hearts.Min(h => Apart(next, h)) < AreaReach) break;
            hearts.Add(next);
        }
        hearts = [.. hearts.OrderBy(h => Apart(h, start))];
        return [.. sites.Select(p => Enumerable.Range(0, hearts.Count).MinBy(k => Apart(p, hearts[k])))];
    }

    /// <summary>How many creatures can guard an approach instead of treasure,
    /// and how many of those can fight side by side. Ignore stacked actors.</summary>
    internal static (int Count, int Pairs) ApproachCounts(IReadOnlyList<Vector3f> enemies,
        IReadOnlyList<Vector3f> treasure, int roster)
    {
        if (enemies.Count == 0 || treasure.Count == 0 || roster < 2) return default;
        var unguarded = enemies.Where(p => !Nearby(p, treasure)).ToArray();
        double scale = (double)roster / enemies.Count;
        int count = (int)Math.Round(unguarded.Length * scale * 0.82);
        int pairs = Measure(unguarded).Partners.Count(i => i >= 0) / 2;
        return (count, Math.Min(count / 2, (int)Math.Round(pairs * scale)));
    }

    internal static bool Nearby(Vector3f p, IReadOnlyList<Vector3f> others, float reach = 350)
    {
        foreach (var q in others)
        {
            float dx = p.X - q.X, dy = p.Y - q.Y;
            if (Math.Abs(p.Z - q.Z) < 96 && dx * dx + dy * dy < reach * reach) return true;
        }
        return false;
    }

    // Preserve authored formations and guards at objectives. A surplus solo
    // guard can defend an approach, or join an isolated patrol if pairs are
    // under-represented. Reuse the original encounter depth on the new walk.
    internal static void SpaceFights<T>(long seed, IReadOnlyList<T> floor, IReadOnlyList<Vector3f> prizes,
        IReadOnlyList<Vector3f> originalEnemies, IReadOnlyList<Vector3f> originalPrizes,
        IReadOnlyList<Vector3f> enemies, Func<int, bool> single, Func<T, Vector3f> point,
        Func<Vector3f, double> depth, Func<int, T, bool> allowed, Action<int, T> move,
        Func<Vector3f, Vector3f, bool>? connected = null, Func<Vector3f, Vector3f>? arrival = null)
    {
        if (originalEnemies.Count == 0 || enemies.Count < 2 || floor.Count == 0) return;
        double scale = (double)enemies.Count / originalEnemies.Count;
        int want = (int)Math.Round(originalEnemies.Count(p => Nearby(p, originalPrizes)) * scale);
        int extra = enemies.Count(p => Nearby(p, prizes)) - want;
        if (extra <= 0) return;
        static float Range(Vector3f a, Vector3f b)
        {
            if (Math.Abs(a.Z - b.Z) >= 96) return float.PositiveInfinity;
            float x = a.X - b.X, y = a.Y - b.Y;
            return MathF.Sqrt(x * x + y * y);
        }
        static int Paired(IReadOnlyList<Vector3f> positions)
        {
            int count = 0;
            for (int i = 0; i < positions.Count; i++)
                for (int j = 0; j < positions.Count; j++)
                    if (i != j && Range(positions[i], positions[j]) is >= 90 and < 300) { count++; break; }
            return count;
        }
        int pairs = connected == null ? 0 : (int)Math.Round((Paired(originalEnemies) * scale - Paired(enemies)) / 2);
        // Keep both sides of the approach clear for a charge. A companion
        // should be visible beside its partner, never hidden behind a ridge.
        var random = new LevelRandom(seed ^ 0x504154524F4C);
        int count = Math.Min(3200, floor.Count);
        List<(T Cell, Vector3f P, double Depth, float Room)> options = [];
        for (int j = 0; j < count; j++)
        {
            int index = random.Next((int)((long)j * floor.Count / count), (int)((j + 1L) * floor.Count / count));
            var cell = floor[index];
            var p = point(cell);
            float room = 700;
            foreach (var q in prizes)
            {
                room = Math.Min(room, Range(p, q));
                if (room < 370) break;
            }
            if (room >= 370) options.Add((cell, p, depth(p), room));
        }

        var current = enemies.ToArray();
        bool Alone(int i)
        {
            for (int j = 0; j < current.Length; j++)
                if (i != j && Range(current[i], current[j]) < 300) return false;
            return true;
        }
        for (int i = 0; i < current.Length && extra > 0; i++)
        {
            var old = current[i];
            if (!single(i) || !Nearby(old, prizes) || !Alone(i)) continue;
            double target = depth(old), bestScore = double.NegativeInfinity;
            int best = -1;
            bool joins = false;
            for (int k = 0; k < options.Count; k++)
            {
                var (cell, p, progress, room) = options[k];
                double offset = Math.Abs(progress - target);
                if (offset > 0.22) continue;
                int mate = -1;
                float gap = 640;
                for (int j = 0; j < current.Length; j++)
                {
                    if (j == i) continue;
                    float d = Range(p, current[j]);
                    if (d < 340)
                    {
                        if (pairs <= 0 || mate >= 0 || d is < 174 or > 284 || progress < 0.2)
                        { gap = 0; break; }
                        mate = j;
                    }
                    gap = Math.Min(gap, d);
                }
                if (gap == 0) continue;
                double score = -offset * 2.2 + room / 1120.0 + gap / 3400.0;
                if (mate >= 0)
                {
                    var anchor = current[mate];
                    if (!Alone(mate) || Nearby(anchor, prizes) || Math.Abs(anchor.Z - p.Z) > 32) continue;
                    if (arrival != null)
                    {
                        var from = arrival(anchor);
                        float x = from.X - anchor.X, y = from.Y - anchor.Y;
                        float along = Math.Abs((p.X - anchor.X) * x + (p.Y - anchor.Y) * y);
                        if (along > 0.75f * gap * MathF.Sqrt(x * x + y * y)) continue;
                    }
                    score += 0.72;
                }
                if (score <= bestScore || !allowed(i, cell) ||
                    mate >= 0 && !connected!(current[mate], p)) continue;
                best = k;
                bestScore = score;
                joins = mate >= 0;
            }
            if (best < 0) continue;
            move(i, options[best].Cell);
            current[i] = options[best].P;
            if (joins) pairs--;
            extra--;
        }
    }

    // Give Sparx a chance to recover between fights. Work on the final
    // positions, including guests, after the last patrol has been placed.
    // The existing legal placement is always an option on cramped terrain.
    internal static Vector3f[] RestStops<T>(long seed, Vector3f start, IReadOnlyList<T> floor,
        Vector3f[] animals, IReadOnlyList<Vector3f> enemies, int[] partners,
        Func<T, Vector3f> point, Func<T, double> depth, Func<int, T, bool> allowed,
        Func<Vector3f, Vector3f, bool> connected)
    {
        if (floor.Count == 0 || animals.Length == 0) return animals;
        var random = new LevelRandom(seed ^ 0x535041524B53);
        var result = animals.ToArray();
        static float Gap(Vector3f a, Vector3f b)
        {
            float x = a.X - b.X, y = a.Y - b.Y;
            return MathF.Sqrt(x * x + y * y);
        }
        float Clearance(Vector3f p)
        {
            float distance = 960;
            foreach (var enemy in enemies)
                if (Math.Abs(enemy.Z - p.Z) < 100) distance = Math.Min(distance, Gap(p, enemy));
            return distance;
        }
        // Spread stops along the walk. Keep pairs from the original together
        // only when a continuous stretch of the same floor connects them.
        int stops = animals.Length - partners.Count(k => k >= 0) / 2, stop = 0;
        var targets = new double[animals.Length];
        for (int i = 0; i < animals.Length; i++)
        {
            int companion = partners[i];
            bool paired = companion >= 0 && companion < i;
            double target = targets[i] = paired ? targets[companion] : 0.18 + 0.70 * (stop++ + 0.5) / stops;
            float previous = Clearance(animals[i]);
            double bestScore = double.NegativeInfinity;
            int count = Math.Min(768, floor.Count);
            for (int j = 0; j < count; j++)
            {
                // One sample per strip of the ordered grid. A large plaza
                // should not be the only part of a level the search tries.
                int first = (int)((long)j * floor.Count / count);
                int end = (int)((j + 1L) * floor.Count / count);
                var cell = floor[random.Next(first, end)];
                Consider(cell);
            }
            // A narrow refuge can fall between samples. Only pay for a
            // full scan when the animal would otherwise stay in a fight.
            if (previous < 360 && double.IsNegativeInfinity(bestScore) && count < floor.Count)
                foreach (var cell in floor) Consider(cell);

            void Consider(T cell)
            {
                var at = point(cell);
                float fromStart = Gap(at, start);
                if (fromStart < 560) return;
                double progress = depth(cell);
                float room = Clearance(at);
                if (room < Math.Min(520, previous) || room < 360) return;
                float apart = 720;
                for (int k = 0; k < result.Length; k++)
                    if (k != i && Math.Abs(result[k].Z - at.Z) < 96)
                        apart = Math.Min(apart, Gap(at, result[k]));
                if (apart < 164) return;
                double score = -2.5 * Math.Abs(progress - target) + Math.Min(room, 800) / 1100.0
                    + apart / 1700.0 - Math.Max(0, 1060 - fromStart) / 550;
                if (paired && Math.Abs(at.Z - result[companion].Z) <= 32 &&
                    Gap(at, result[companion]) <= 328 && connected(at, result[companion])) score += 1.1;
                if (score <= bestScore || !allowed(i, cell)) return;
                bestScore = score;
                result[i] = at;
            }
        }
        return result;
    }

    // U runs across an arrangement, V along it. Align the vector from the guards
    // to the treasure with Spyro's approach, including for a mirrored formation.
    internal static double Turn(IEnumerable<(char Kind, int U, int V)> members, bool mirror,
        Vector3f from, Vector3f at, bool path, double fallback)
    {
        double ex = 0, ey = 0, tx = 0, ty = 0;
        int foes = 0, treasure = 0, total = 0, gems = 0;
        int u0 = int.MaxValue, u1 = int.MinValue, v0 = int.MaxValue, v1 = int.MinValue;
        foreach (var (kind, u, v) in members)
        {
            total++;
            if (kind == 'E') { ex += v; ey += u; foes++; }
            if (kind is 'g' or 'V' or 'C' or 'B') { tx += v; ty += u; treasure++; }
            if (kind != 'g') continue;
            gems++;
            u0 = Math.Min(u0, u); u1 = Math.Max(u1, u);
            v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
        }
        if (from.X == at.X && from.Y == at.Y) return fallback;
        double axis = Math.Atan2(at.Y - from.Y, at.X - from.X);
        if (path && total == gems && gems > 1)
            return axis - (u1 - u0 > v1 - v0 ? Math.PI / 2 : 0);
        if (foes == 0 || treasure == 0) return fallback;
        double dx = tx / treasure - ex / foes, dy = ty / treasure - ey / foes;
        if (dx * dx + dy * dy < 64 * 64) return fallback;
        return axis - Math.Atan2(mirror ? -dy : dy, dx);
    }

    // A larger formation has to pass the floor, clearance and approach tests at several
    // points. Give it more chances to fit in a room, keeping the first stretch and paths quiet.
    internal static double RoomWeight(int count, int remaining, int limit, bool narrow)
    {
        if (count == 0) return 1;
        if (count > remaining || count > limit) return 0;
        if (narrow) return count > 2 ? 0 : 1;
        // Crowded difficulty settings already bring neighbouring groups together.
        if (limit > 4) return 1;
        return count switch { 1 => 1, 2 => 1.5, 3 => 3, _ => 14 };
    }

    // A formation can curve around a corner, but every member must be linked to
    // the rest by short unobstructed steps. A solid wall must split the group.
    internal static bool Together<T>(List<(T, Vector3f)> sites, Func<Vector3f, Vector3f, bool> clear)
    {
        if (sites.Count < 2) return true;
        var reached = new bool[sites.Count];
        reached[0] = true;
        Queue<int> next = new();
        next.Enqueue(0);
        int count = 1;
        while (next.TryDequeue(out int i))
        {
            var at = sites[i].Item2;
            for (int j = 1; j < sites.Count; j++)
            {
                if (reached[j]) continue;
                var p = sites[j].Item2;
                float dx = p.X - at.X, dy = p.Y - at.Y;
                if (dx * dx + dy * dy > 420 * 420 || !clear(at, p)) continue;
                if (++count == sites.Count) return true;
                reached[j] = true;
                next.Enqueue(j);
            }
        }
        return false;
    }
}
