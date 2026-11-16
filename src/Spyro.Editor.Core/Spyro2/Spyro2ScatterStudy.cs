using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Research over the release (the user's disc, read only): how Spyro 2's own levels place their gems, gem
/// holders, fodder and enemies. The figures <see cref="Spyro2Scatter"/> follows and the groups in
/// <see cref="Spyro2Arrangements"/> come from here (the smoke's --study command prints them).</summary>
public static class Spyro2ScatterStudy
{
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    /// <summary>Every class placed in the game's levels: where, how many, the catalog's category, the record's
    /// remembering byte (+0x3B), its +0x50 values, its own data's size and how many world positions near the object its
    /// own data holds (a home, the points of a path).</summary>
    public static string Classes(Spyro2Disc disc)
    {
        var rows = new Dictionary<int, (List<string> Levels, int Count, SortedSet<int> Persist, SortedSet<int> B50, List<int> Own, List<int> Near, List<int> Far)>();
        foreach (var level in Spyro2Levels.All)
        {
            byte[] entry = Spyro2Levels.ReadEntry(disc, level);
            var data = Spyro2LevelData.Parse(level, entry);
            var sub = Spyro2LevelData.Subfile(entry, level.Name)[3];
            byte[] logic = entry.AsSpan(sub.Offset, sub.Size).ToArray();
            var file = Spyro2LogicFile.Parse(logic, level.Name);
            var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
            int ownEnd = ownAt + ownLength;
            var starts = data.Objects.Select(o => (int)o.PropertiesOffset).Where(o => o > ownAt && o < ownEnd).Append(ownEnd).Distinct().Order().ToList();
            foreach (var o in data.Objects)
            {
                if (!rows.TryGetValue(o.Class, out var row)) rows[o.Class] = row = ([], 0, [], [], [], [], []);
                if (!row.Levels.Contains(level.Name)) row.Levels.Add(level.Name);
                row.Persist.Add(o.Record[0x3B]); row.B50.Add(o.Byte50);
                int own = (int)o.PropertiesOffset;
                if (own > ownAt && own < ownEnd)
                {
                    int next = starts.First(s => s > own);
                    row.Own.Add(next - own);
                    var (x, y, z) = o.WorldPosition;
                    int near = 0, far = 0;
                    for (int k = own; k + 12 <= next; k += 4)
                    {
                        int px = I32(logic, k), py = I32(logic, k + 4), pz = I32(logic, k + 8);
                        if (px <= 0 || py <= 0 || pz <= 0) continue;
                        if (px == x && py == y && pz == z) { near++; k += 8; }
                        else if (Math.Abs(px - x) < 32768 && Math.Abs(py - y) < 32768 && Math.Abs(pz - z) < 32768) { far++; k += 8; }
                    }
                    row.Near.Add(near); row.Far.Add(far);
                }
                rows[o.Class] = row with { Count = row.Count + 1 };
            }
        }
        var sb = new StringBuilder();
        foreach (var (cls, r) in rows.OrderBy(r => r.Key))
        {
            var c = Spyro2Classes.Find(cls);
            static string Mid(List<int> v) => v.Count == 0 ? "-" : $"{v.Order().ElementAt(v.Count / 2)}";
            sb.AppendLine($"{cls,5} {c.Category,-9} {c.Name,-40} x{r.Count,-4} 3B {string.Join("/", r.Persist)} b50 {string.Join("/", r.B50.Take(6))} own {Mid(r.Own)} home {r.Near.Count(n => n > 0)}/{r.Near.Count} triples {Mid(r.Far)} in {string.Join(", ", r.Levels.Take(5))}{(r.Levels.Count > 5 ? ", …" : "")}");
        }
        return sb.ToString();
    }

    /// <summary>How the level's near-horizontal collision triangles face (normal B-A × C-A along z): (down, up).</summary>
    public static (int Down, int Up) FloorFacing(Spyro2LevelData data)
    {
        int down = 0, up = 0;
        foreach (var t in data.Collision)
        {
            var (a, b, c) = (t.A, t.B, t.C);
            float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
            float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
            float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 0.01f || Math.Abs(nz) / len < 0.9f) continue;
            if (nz < 0) down++; else up++;
        }
        return (down, up);
    }

    /// <summary>One of the game's objects as Random objects sees it.</summary>
    public sealed record Fact(Spyro2Level Level, Spyro2Object Object, Spyro2ScatterRole Role, bool Standing, float Above, bool Reached,
        Spyro2ScatterWhere? At, float Wall, int Open, double Depth, float Nearest);

    /// <summary>Every gem, gem holder, fodder and enemy of a level, measured on its own ground from its own start.</summary>
    public static List<Fact> Measure(Spyro2LevelData data, out Spyro2ScatterSurvey survey)
    {
        var floor = Spyro2ScatterFloor.From(data);
        survey = floor.Survey(data.Start, data.Objects.Where(o => o.Gems > 0).Select(o => o.Position));
        List<Fact> facts = [];
        var movable = data.Objects.Where(o => !o.Removed && Spyro2Scatter.Role(o.Class) != Spyro2ScatterRole.Fixed).ToList();
        foreach (var o in movable)
        {
            var role = Spyro2Scatter.Role(o.Class);
            var under = floor.Under(o.Position, up: 16, down: 300);
            bool standing = under is { } u && floor.IsPlain(u) && o.Position.Z - floor.Point(u).Z <= 96;
            float above = under is { } u2 ? o.Position.Z - floor.Point(u2).Z : float.NaN;
            Spyro2ScatterWhere? at = null; float wall = 999; int open = 0; double depth = 0; bool reached = false;
            if (under is { } p)
            {
                reached = survey.Reached(p);
                at = survey.Spot(p).At;
                wall = floor.NearestWall(floor.Point(p), 360)?.D ?? 999;
                open = floor.IsPlain(p) ? survey.Openness(p) : 0;
                depth = survey.Depth(p);
            }
            float nearest = movable.Where(m => m != o && Spyro2Scatter.Role(m.Class) == role)
                .Select(m => Distance(m.Position, o.Position)).DefaultIfEmpty(9999).Min();
            facts.Add(new(data.Level, o, role, standing, above, reached, at, wall, open, depth, nearest));
        }
        return facts;
    }

    private static float Distance(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static string P(IEnumerable<float> values, params double[] at)
    {
        var v = values.Where(float.IsFinite).Order().ToList();
        return v.Count == 0 ? "-" : string.Join("/", at.Select(q => $"{v[Math.Min(v.Count - 1, (int)(q * v.Count))]:0}"));
    }

    /// <summary>Groups of objects within <paramref name="link"/> of one another (chained), at most 40 units apart in height.</summary>
    public static List<List<Spyro2Object>> Groups(IReadOnlyList<Spyro2Object> objects, float link)
    {
        int n = objects.Count;
        int[] root = Enumerable.Range(0, n).ToArray();
        int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                if (Distance(objects[i].Position, objects[j].Position) <= link && Math.Abs(objects[i].Position.Z - objects[j].Position.Z) <= 40)
                    root[Find(i)] = Find(j);
        return [.. Enumerable.Range(0, n).GroupBy(Find).Select(g => g.Select(i => objects[i]).ToList())];
    }

    /// <summary>A group's shape: "line" (three or more, three times longer than wide), "ring" (five or more round a
    /// middle, about as far each, all round), or "cluster".</summary>
    public static string Shape(IReadOnlyList<Vector3f> points)
    {
        if (points.Count < 3) return points.Count == 1 ? "alone" : "pair";
        float mx = points.Average(p => p.X), my = points.Average(p => p.Y);
        double sxx = points.Average(p => (p.X - mx) * (p.X - mx)), syy = points.Average(p => (p.Y - my) * (p.Y - my)), sxy = points.Average(p => (p.X - mx) * (p.Y - my));
        double tr = sxx + syy, det = sxx * syy - sxy * sxy, disc = Math.Sqrt(Math.Max(0, tr * tr / 4 - det));
        double l1 = tr / 2 + disc, l2 = Math.Max(0, tr / 2 - disc);
        if (l1 > 9 * l2) return "line";
        if (points.Count >= 5)
        {
            var r = points.Select(p => Math.Sqrt((p.X - mx) * (p.X - mx) + (p.Y - my) * (p.Y - my))).ToList();
            double mean = r.Average(), sd = Math.Sqrt(r.Average(x => (x - mean) * (x - mean)));
            var angles = points.Select(p => Math.Atan2(p.Y - my, p.X - mx)).Order().ToList();
            double gap = angles.Zip(angles.Skip(1).Append(angles[0] + 2 * Math.PI), (a, b) => b - a).Max();
            if (mean > 30 && sd / mean < 0.25 && gap < Math.PI / 2) return "ring";
        }
        return "cluster";
    }

    /// <summary>The study over every ordinary level and homeworld of the release: the figures (text).</summary>
    public static string Report(Spyro2Disc disc, out string arrangements)
    {
        var sb = new StringBuilder();
        List<Fact> all = [];
        var lines = new List<string>();
        foreach (var level in Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld))
        {
            var data = Spyro2LevelData.Read(disc, level);
            var (down, up) = FloorFacing(data);
            var facts = Measure(data, out var survey);
            all.AddRange(facts);
            sb.AppendLine($"{level.Name,-16} floors facing down {down} up {up}; walk {survey.Walk.Count} places; gems {facts.Count(f => f.Role == Spyro2ScatterRole.Gem)} holders {facts.Count(f => f.Role == Spyro2ScatterRole.Holder)} fodder {facts.Count(f => f.Role == Spyro2ScatterRole.Fodder)} enemies {facts.Count(f => f.Role == Spyro2ScatterRole.Enemy)}; standing {facts.Count(f => f.Standing)}, reached {facts.Count(f => f.Reached)}");
            lines.AddRange(Spyro2Arrangements.Mine(data, facts, survey));
        }
        sb.AppendLine();
        foreach (var role in new[] { Spyro2ScatterRole.Gem, Spyro2ScatterRole.Holder, Spyro2ScatterRole.Fodder, Spyro2ScatterRole.Enemy })
        {
            var f = all.Where(x => x.Role == role).ToList();
            var s = f.Where(x => x.Standing).ToList();
            string where = string.Join(", ", Enum.GetValues<Spyro2ScatterWhere>().Select(w => $"{w} {100.0 * s.Count(x => x.At == w) / Math.Max(1, s.Count):0}%"));
            sb.AppendLine($"{role}: {f.Count}, standing {100.0 * s.Count / Math.Max(1, f.Count):0}%, reached {100.0 * f.Count(x => x.Reached) / Math.Max(1, f.Count):0}%; {where}");
            sb.AppendLine($"   above floor p25/50/75 {P(s.Select(x => x.Above), .25, .5, .75)}; wall p25/50/75 {P(s.Select(x => x.Wall), .25, .5, .75)}; open p50 {P(s.Select(x => (float)x.Open), .5)}; depth p25/50/75 {P(s.Select(x => (float)(100 * x.Depth)), .25, .5, .75)}%; nearest of its kind p25/50/75 {P(f.Select(x => x.Nearest), .25, .5, .75)}");
        }
        sb.AppendLine();
        foreach (var g in all.Where(x => x.Role != Spyro2ScatterRole.Gem).GroupBy(x => x.Object.Class).OrderBy(g => g.Key))
            sb.AppendLine($"  class {g.Key,4} {Spyro2Classes.Find(g.Key).Name,-36} x{g.Count(),-4} standing {g.Count(x => x.Standing),-4} above p50 {P(g.Where(x => x.Standing).Select(x => x.Above), .5)} values {string.Join(" ", g.Where(x => x.Object.Gems > 0).GroupBy(x => x.Object.Gems).OrderBy(v => v.Key).Select(v => $"{v.Key}:{v.Count()}"))}");
        // Gems: values, groups and shapes.
        var gems = all.Where(x => x.Role == Spyro2ScatterRole.Gem).ToList();
        sb.AppendLine();
        sb.AppendLine($"gem values: {string.Join(", ", gems.GroupBy(x => x.Object.Gems).OrderBy(v => v.Key).Select(v => $"{v.Key}: {100.0 * v.Count() / gems.Count:0.#}%"))}");
        int treasure = all.Sum(x => x.Object.Gems), loose = gems.Sum(x => x.Object.Gems);
        sb.AppendLine($"treasure: {treasure} in all, loose {100.0 * loose / Math.Max(1, treasure):0}%, holders {100.0 * all.Where(x => x.Role == Spyro2ScatterRole.Holder).Sum(x => x.Object.Gems) / Math.Max(1, treasure):0}%, other holders (balloons, water, boulders) {100.0 * (treasure - loose - all.Where(x => x.Role == Spyro2ScatterRole.Holder).Sum(x => x.Object.Gems)) / Math.Max(1, treasure):0}%");
        foreach (var w in Enum.GetValues<Spyro2ScatterWhere>())
        {
            var at = gems.Where(x => x.Standing && x.At == w).ToList();
            if (at.Count > 0) sb.AppendLine($"  gems {w}: mean value {at.Average(x => x.Object.Gems):0.00} ({at.Count})");
        }
        foreach (var (lo, hi) in new[] { (0.0, 0.25), (0.25, 0.5), (0.5, 0.75), (0.75, 1.01) })
        {
            var at = gems.Where(x => x.Reached && x.Depth >= lo && x.Depth < hi).ToList();
            if (at.Count > 0) sb.AppendLine($"  gems at depth {lo:0.00}-{hi:0.00}: mean value {at.Average(x => x.Object.Gems):0.00} ({at.Count})");
        }
        var shapes = new Dictionary<string, int>();
        var sizes = new Dictionary<string, int>();
        int sameColour = 0, groupsOf2 = 0;
        foreach (var level in all.GroupBy(x => x.Level))
            foreach (var group in Groups([.. level.Where(x => x.Role == Spyro2ScatterRole.Gem).Select(x => x.Object)], 160))
            {
                string shape = Shape([.. group.Select(o => o.Position)]);
                shapes[shape] = shapes.GetValueOrDefault(shape) + 1;
                string size = group.Count switch { 1 => "1", <= 3 => "2-3", <= 6 => "4-6", <= 12 => "7-12", _ => "13+" };
                sizes[size] = sizes.GetValueOrDefault(size) + group.Count;
                if (group.Count >= 2) { groupsOf2++; if (group.Select(o => o.Gems).Distinct().Count() == 1) sameColour++; }
            }
        sb.AppendLine($"gem groups (160 apart): shapes {string.Join(", ", shapes.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {s.Value}"))}; gems in groups of {string.Join(", ", sizes.OrderBy(s => s.Key).Select(s => $"{s.Key}: {100.0 * s.Value / Math.Max(1, gems.Count):0}%"))}; groups of one colour {100.0 * sameColour / Math.Max(1, groupsOf2):0}%");
        // Enemies: how near treasure and one another.
        var treasureObjects = all.Where(x => x.Role is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder).ToList();
        var enemyToTreasure = all.Where(x => x.Role == Spyro2ScatterRole.Enemy && x.Standing).Select(e => treasureObjects.Where(t => t.Level == e.Level).Select(t => Distance(t.Object.Position, e.Object.Position)).DefaultIfEmpty(9999).Min());
        sb.AppendLine($"enemies: nearest treasure p25/50/75 {P(enemyToTreasure, .25, .5, .75)}");
        var holderGroups = all.Where(x => x.Role == Spyro2ScatterRole.Holder).GroupBy(x => x.Level).SelectMany(l => Groups([.. l.Select(x => x.Object)], 160)).ToList();
        sb.AppendLine($"holders in groups of: {string.Join(", ", holderGroups.GroupBy(g => Math.Min(g.Count, 5)).OrderBy(g => g.Key).Select(g => $"{g.Key}{(g.Key == 5 ? "+" : "")}: {g.Sum(x => x.Count)}"))}");
        sb.AppendLine($"arrangements mined: {lines.Count}");
        arrangements = string.Join("\n", lines);
        return sb.ToString();
    }

    /// <summary>Research: the movable objects of a level Spyro's walk does not reach, with the nearest reached floor.</summary>
    public static string Unreached(Spyro2Disc disc, Spyro2Level level)
    {
        var data = Spyro2LevelData.Read(disc, level);
        var facts = Measure(data, out var survey);
        var floor = survey.Floor;
        var sb = new StringBuilder($"{level.Name}: start {data.Start}, walk {survey.Walk.Count} places, start floor {floor.Under(data.Start, 8, 400)}\n");
        foreach (var f in facts.Where(f => f.Standing && !f.Reached))
        {
            var p = f.Object.Position;
            var best = survey.Walk.Keys.Select(k => (k, q: floor.Point(k))).MinBy(x => (x.q.X - p.X) * (x.q.X - p.X) + (x.q.Y - p.Y) * (x.q.Y - p.Y));
            var u = floor.Under(p, 16, 300);
            sb.AppendLine($"  {f.Object.Index,3} {Spyro2Classes.Find(f.Object.Class).Name,-24} at {p.X:0},{p.Y:0},{p.Z:0} floor {(u is { } uu ? floor.Point(uu).Z.ToString("0") : "-")} blocked {(u is { } b ? floor.Blocked(b.X, b.Y, floor.Point(b).Z) : false)} nearest reached {best.q.X:0},{best.q.Y:0},{best.q.Z:0} ({MathF.Sqrt((best.q.X - p.X) * (best.q.X - p.X) + (best.q.Y - p.Y) * (best.q.Y - p.Y)):0} away)");
        }
        return sb.ToString();
    }

    /// <summary>Research: the floors and walls along a line (every cell), and which the walk reached.</summary>
    public static string Profile(Spyro2Disc disc, Spyro2Level level, float x0, float y0, float x1, float y1)
    {
        var data = Spyro2LevelData.Read(disc, level);
        var floor = Spyro2ScatterFloor.From(data);
        var survey = floor.Survey(data.Start);
        var sb = new StringBuilder();
        int n = (int)(MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / Spyro2ScatterFloor.Cell);
        (int, int)? last = null;
        for (int k = 0; k <= n; k++)
        {
            float x = x0 + (x1 - x0) * k / n, y = y0 + (y1 - y0) * k / n;
            var cell = Spyro2ScatterFloor.CellOf(x, y);
            if (cell == last) continue;
            last = cell;
            var floors = floor.Floors(x, y).ToList();
            sb.Append($"{cell} floors ");
            for (int i = 0; i < floors.Count; i++)
                sb.Append($"{floors[i].Z:0}{(floors[i].Ground != Spyro2ScatterFloor.Ground.Plain ? floors[i].Ground.ToString()[0] : "")}{(floors[i].Steep ? "s" : "")}{(survey.Reached(new(cell.Item1, cell.Item2, i)) ? "+" : "")}{(floor.Blocked(cell.Item1, cell.Item2, floors[i].Z) ? "#" : "")} ");
            sb.AppendLine($" walls {floor.WallsText(cell.Item1, cell.Item2)}");
        }
        return sb.ToString();
    }

    /// <summary>Research: a text grid of the highest floor round a point (height / 16, '.' none; '*' reached, '#' blocked).</summary>
    public static string Grid(Spyro2Disc disc, Spyro2Level level, float x, float y, int radius)
    {
        var data = Spyro2LevelData.Read(disc, level);
        var floor = Spyro2ScatterFloor.From(data);
        var survey = floor.Survey(data.Start);
        var (cx, cy) = Spyro2ScatterFloor.CellOf(x, y);
        var sb = new StringBuilder($"start cell {Spyro2ScatterFloor.CellOf(data.Start.X, data.Start.Y)}\n");
        for (int j = cy + radius; j >= cy - radius; j--)
        {
            for (int i = cx - radius; i <= cx + radius; i++)
            {
                var floors = floor.FloorsIn(i, j).ToList();
                if (floors.Count == 0) { sb.Append("   . "); continue; }
                int top = floors.Count - 1;
                bool r = Enumerable.Range(0, floors.Count).Any(k => survey.Reached(new(i, j, k)));
                sb.Append($"{(int)(floors[top].Z / 16),4}{(floor.Blocked(i, j, floors[top].Z) ? '#' : r ? '*' : ' ')}");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>An object's own data as words (pointers marked *), from its start to the next object's.</summary>
    public static string OwnData(Spyro2Disc disc, Spyro2Level level, int index)
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var data = Spyro2LevelData.Parse(level, entry);
        var sub = Spyro2LevelData.Subfile(entry, level.Name)[3];
        byte[] logic = entry.AsSpan(sub.Offset, sub.Size).ToArray();
        var file = Spyro2LogicFile.Parse(logic, level.Name);
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        var starts = data.Objects.Select(o => (int)o.PropertiesOffset).Where(o => o > ownAt && o < ownEnd).Append(ownEnd).Distinct().Order().ToList();
        var o = data.Objects[index];
        int own = (int)o.PropertiesOffset, next = starts.First(s => s > own);
        var fix = file.Fixups.ToHashSet();
        var sb = new StringBuilder($"{level.Name} object {index} class {o.Class} at {o.WorldPosition} own {own:X} .. {next:X}\n");
        for (int k = own; k + 4 <= next; k += 4) sb.Append($"{I32(logic, k)}{(fix.Contains(k) ? "*" : "")} ");
        return sb.AppendLine().ToString();
    }
}
