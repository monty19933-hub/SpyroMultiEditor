using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Walls built up as the games build theirs (since 2026-12-21, with <see cref="LevelPaint"/>): a lip along the top
/// (a cornice, corbels, grass hanging over), a band across a tall one, a foot (a plinth, grass growing up it), each the
/// look's own texture at its own height and the way up its level draws it (<see cref="WallDressTable"/>), and cliffs that lean
/// out to their feet and swell and hollow a little instead of standing as flat boards. It works on the finished ground, so
/// the level's floors, ways and rooms are the ones the seed always made.</summary>
internal static class WallDress
{
    public static bool On => LevelPaint.On;

    /// <summary>The jobs of the bands (a cliff's, then a built wall's).</summary>
    public static bool IsBand(SurfaceRole role) => role is >= SurfaceRole.CliffLip and <= SurfaceRole.BrickFoot;
    /// <summary>The job of the wall a band runs along.</summary>
    public static SurfaceRole BodyOf(SurfaceRole band) => band is SurfaceRole.BrickLip or SurfaceRole.BrickBand or SurfaceRole.BrickFoot ? SurfaceRole.Brick : SurfaceRole.Cliff;

    /// <summary>One entry of the table: a texture, its band's height and the way it is turned.</summary>
    internal readonly record struct Entry(int Id, int Height, int Turn);

    private static readonly Lazy<Dictionary<string, (Dictionary<SurfaceRole, Entry> Bands, Dictionary<int, int> Turns)>> Table = new(() =>
    {
        SurfaceRole[] cliff = [SurfaceRole.Cliff, SurfaceRole.CliffLip, SurfaceRole.CliffBand, SurfaceRole.CliffFoot], built = [SurfaceRole.Brick, SurfaceRole.BrickLip, SurfaceRole.BrickBand, SurfaceRole.BrickFoot];
        var all = new Dictionary<string, (Dictionary<SurfaceRole, Entry>, Dictionary<int, int>)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (look, (natural, stone, turns)) in WallDressTable.Looks)
        {
            var bands = new Dictionary<SurfaceRole, Entry>(); var turned = new Dictionary<int, int>();
            foreach (var (jobs, words) in new[] { (cliff, natural), (built, stone) })
            {
                var parts = words.Split(' ');
                for (int k = 0; k < jobs.Length; k++)
                    if (parts[k] != "-") { var n = parts[k].Split('/'); bands[jobs[k]] = new(int.Parse(n[0]), int.Parse(n[1]), int.Parse(n[2])); }
            }
            foreach (string t in turns.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var n = t.Split('/'); turned[int.Parse(n[0])] = int.Parse(n[1]); }
            all[look] = (bands, turned);
        }
        return all;
    });

    /// <summary>A look's wall textures by job, from the table (none: the look has none).</summary>
    public static IReadOnlyDictionary<SurfaceRole, Entry> BandsOf(string look) => Table.Value.TryGetValue(look, out var t) ? t.Bands : new Dictionary<SurfaceRole, Entry>();

    /// <summary>The quarter turns a level draws a texture on its walls with: measured, else its game's usual (Spyro the
    /// Dragon's walls show their pictures as stored, the later games' upside down).</summary>
    public static int TurnOf(ThemeTexture t)
    {
        if (t.Turn is int known) return known;
        if (Table.Value.TryGetValue(t.Level, out var look) && look.Turns.TryGetValue(t.Id, out int turn)) return turn;
        return RandomLevelLooks.IsYotdKey(t.Level) || RandomLevelLooks.IsSpyro2Key(t.Level) ? 2 : 0;
    }

    /// <summary>A look of Spyro the Dragon's wall textures.</summary>
    public static IReadOnlyDictionary<SurfaceRole, ThemeTexture> Spyro1(string level) =>
        BandsOf(level).ToDictionary(b => b.Key, b => new ThemeTexture(level, b.Value.Id) { Turn = b.Value.Turn, BandHeight = b.Value.Height });

    /// <summary>The look with its walls' textures among its jobs. A cliff or wall body takes the one that goes with the
    /// bands when its role is right for the job. A mix keeps grass lips and feet only when they are of its floors' level.</summary>
    public static LevelTheme Put(LevelTheme theme)
    {
        if (theme.WallTextures.Count == 0) return theme;
        var textures = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures);
        string floors = theme.Textures[SurfaceRole.Ground].Level;
        foreach (var (role, t) in theme.WallTextures)
        {
            if (!IsBand(role))
            {
                if (role == SurfaceRole.Cliff ? TextureRoles.For(role, true).Contains(TextureRoles.RoleOf(t)) && !TextureNature.IsBuilt(t) : TextureRoles.For(role, false).Contains(TextureRoles.RoleOf(t))) textures[role] = t;
                continue;
            }
            if (role is SurfaceRole.CliffLip or SurfaceRole.CliffFoot && !string.Equals(t.Level, floors, StringComparison.OrdinalIgnoreCase)) continue;
            textures[role] = t;
        }
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors);
        foreach (var (role, c) in LevelThemes.PaintColours(textures)) if (theme.WallTextures.ContainsKey(role)) colours[role] = c;
        return theme with { Textures = textures, Colors = colours };
    }

    /// <summary>One row of a wall from the foot up: its job and height (0: a row of the wall's body, which shares what is left).</summary>
    private readonly record struct Row(SurfaceRole Role, double Height);

    /// <summary>The tallest a row of a wall's body is drawn: a picture of 64 texels on about 180 units, as the games' cliffs.</summary>
    internal const double BodyRow = 185;
    /// <summary>How far a cliff may swell out over the floor below it.</summary>
    internal const double MostLean = 34;

    /// <summary>Rebuilds the walls of the finished ground. <paramref name="keepClear"/>: places whose walls stay upright (doorways).</summary>
    public static (int Walls, int Faces) Apply(TerrainMesher mesher, LevelTheme theme, long seed, IReadOnlyList<(double X, double Y)> keepClear)
    {
        var plan = mesher.Plan; var pieces = mesher.Pieces;
        double H(SurfaceRole role) => theme.Textures.TryGetValue(role, out var t) ? t.BandHeight : 0;
        var index = new Dictionary<TerrainPiece, int>(ReferenceEqualityComparer.Instance);
        for (int k = 0; k < pieces.Count; k++) index[pieces[k]] = k;
        var walls = mesher.Columns.Where(c => c.Pieces.Count > 0 && c.Pieces.All(index.ContainsKey)).ToList();
        var layouts = walls.ConvertAll(c => Layout(plan, c, H, seed));
        // The way each wall corner may lean: only where two walls of one step meet, built up alike.
        var corners = new Dictionary<(int, int), List<int>>();
        static (int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y));
        for (int k = 0; k < walls.Count; k++)
            foreach (var v in new[] { walls[k].LowP, walls[k].LowQ })
            {
                if (!corners.TryGetValue(Key(v), out var at)) corners[Key(v)] = at = [];
                at.Add(k);
            }
        (double X, double Y, double Reach) Lean(int k, Vector3f v, double tall)
        {
            var c = walls[k];
            if (!c.Natural || tall < 110 || !corners.TryGetValue(Key(v), out var at) || at.Count != 2) return default;
            var o = walls[at[0] == k ? at[1] : at[0]];
            if (at[0] == at[1] || o.Low != c.Low || o.High != c.High || !o.Natural || !layouts[at[0]].SequenceEqual(layouts[at[1]])) return default;
            if (c.Low >= 0 && (plan.Zones[c.Low].Kind is "charge" or "bridge" or "stone" || plan.Zones[c.Low].Liquid != null || plan.Zones[c.Low].IsLake)) return default;
            if (c.Low < 0 && c.Low != TerrainPlan.Fill || c.High >= 0 && plan.Zones[c.High].Kind is "bridge" or "house" or "rampart") return default;
            if (keepClear.Any(d => (d.X - v.X) * (d.X - v.X) + (d.Y - v.Y) * (d.Y - v.Y) < 420 * 420)) return default;
            var (ax, ay) = Out(c); var (bx, by) = Out(o);
            double x = ax + bx, y = ay + by, l = Math.Sqrt(x * x + y * y);
            if (l < 0.7) return default;
            x /= l; y /= l;
            return (x, y, Math.Min(MostLean, tall * 0.11) / Math.Max(0.75, x * ax + y * ay));
        }
        // (Out to the foot, with a slow swell along and up the wall; the top edge stays the floor's.)
        double Reach(Vector3f low, double tall, double up, (double X, double Y, double Reach) lean)
        {
            double t = tall < 1 ? 1 : up / tall, swell = plan.Noise.At(low.X / 260.0 + 17, low.Y / 260.0 + (low.Z + up) / 210.0);
            double d = lean.Reach * (0.62 * (1 - t) + 0.95 * swell * Math.Min(1, 3.2 * (1 - t)) * (0.35 + 0.65 * Math.Min(1, 4 * t)));
            return Math.Clamp(d, -lean.Reach * 0.4, lean.Reach);
        }
        var stand = Feet(pieces, walls, (k, v, tall) => { var lean = Lean(k, v, tall); double d = lean.Reach == 0 ? 0 : Reach(v, tall, 0, lean); return (lean.Reach > 0, lean.X * d, lean.Y * d); });
        var left = walls.Select((c, k) => Heights(layouts[k], c.HighP.Z - c.LowP.Z)).ToArray(); var right = walls.Select((c, k) => Heights(layouts[k], c.HighQ.Z - c.LowQ.Z)).ToArray();
        var more = Align(walls, layouts, left, right, pieces);
        var made = new List<TerrainPiece>?[pieces.Count]; var gone = new bool[pieces.Count];
        int faces = 0;
        for (int k = 0; k < walls.Count; k++)
        {
            var c = walls[k]; var rows = layouts[k];
            double hp = c.HighP.Z - c.LowP.Z, hq = c.HighQ.Z - c.LowQ.Z;
            var zp = left[k]; var zq = right[k];
            var lp = stand.Contains(Key(c.LowP)) ? default : Lean(k, c.LowP, hp); var lq = stand.Contains(Key(c.LowQ)) ? default : Lean(k, c.LowQ, hq);
            Vector3f At(Vector3f low, double tall, double up, (double X, double Y, double Reach) lean)
            {
                if (lean.Reach == 0) return new(low.X, low.Y, (float)Math.Round(low.Z + up));
                double d = Reach(low, tall, up, lean);
                return new((float)Math.Round(low.X + lean.X * d), (float)Math.Round(low.Y + lean.Y * d), (float)Math.Round(low.Z + up));
            }
            var column = new List<TerrainPiece>();
            double Lit(bool p, double up, Vector3f v) => mesher.WallLight((p ? hp : hq) < 1 ? up > 0 ? 1 : 0 : up / (p ? hp : hq), v);
            for (int r = 0; r < rows.Count; r++)
            {
                var inP = more[k].P?.Where(z => z > zp[r] + 2 && z < zp[r + 1] - 2).ToList() ?? []; var inQ = more[k].Q?.Where(z => z > zq[r] + 2 && z < zq[r + 1] - 2).ToList() ?? [];
                if (inP.Count + inQ.Count > 0)
                {
                    // (A neighbour has a corner in the middle of this row's side: the row takes it too, in strips from the foot up.)
                    double[] l = [zp[r], .. inP, zp[r + 1]], o = [zq[r], .. inQ, zq[r + 1]];
                    for (int i = 0, j = 0; i < l.Length - 1 || j < o.Length - 1;)
                    {
                        int li = l.Length - 1 - i, lj = o.Length - 1 - j; bool up = li >= lj, over = lj >= li;
                        var strip = new List<(Vector3f V, double Light)>();
                        void Corner(bool p, double z) { var v = p ? At(c.LowP, hp, z, lp) : At(c.LowQ, hq, z, lq); strip.Add((v, Lit(p, z, v))); }
                        if (up) Corner(true, l[i + 1]);
                        if (over) Corner(false, o[j + 1]);
                        Corner(false, o[j]); Corner(true, l[i]);
                        if (up) i++;
                        if (over) j++;
                        if (TerrainMesher.Clean([.. strip.Select(s => s.V)], rows[r].Role, [.. strip.Select(s => s.Light)], null, c.High, true) is { } part) column.Add(c.Natural ? part with { Natural = true } : part);
                    }
                    continue;
                }
                Vector3f[] q = [At(c.LowP, hp, zp[r + 1], lp), At(c.LowQ, hq, zq[r + 1], lq), At(c.LowQ, hq, zq[r], lq), At(c.LowP, hp, zp[r], lp)];
                double[] light = [mesher.WallLight(hp < 1 ? 1 : zp[r + 1] / hp, q[0]), mesher.WallLight(hq < 1 ? 1 : zq[r + 1] / hq, q[1]), mesher.WallLight(hq < 1 ? 0 : zq[r] / hq, q[2]), mesher.WallLight(hp < 1 ? 0 : zp[r] / hp, q[3])];
                if (TerrainMesher.Clean(q, rows[r].Role, light, null, c.High, true) is { } piece) column.Add(c.Natural ? piece with { Natural = true } : piece);
            }
            if (column.Count == 0) continue;
            foreach (var p in c.Pieces) gone[index[p]] = true;
            made[index[c.Pieces[0]]] = column; faces += column.Count;
        }
        var list = new List<TerrainPiece>(pieces.Count + faces);
        for (int k = 0; k < pieces.Count; k++)
        {
            if (made[k] is { } column) list.AddRange(column);
            if (!gone[k]) list.Add(pieces[k]);
        }
        pieces.Clear(); pieces.AddRange(list);
        GroundDress.Slopes(pieces, theme, plan.Noise);
        GroundDress.Scraps(pieces);
        faces += Skirts(pieces, theme, keepClear);
        return (walls.Count, faces);
    }

    /// <summary>Lines up the rows of walls that meet in a corner (each wall has its own bands and its own height), so a face
    /// ends where its neighbour's does: the games' walls have no corner in the middle of a neighbour's side, and the console
    /// leaves a dotted line where one is. Edges of two body rows move most, a band's little, floors and tops not at all.
    /// Returns, for each wall and side, the neighbours' corners that no edge of its own could go to.</summary>
    private static (List<double>? P, List<double>? Q)[] Align(List<WallColumn> walls, List<List<Row>> layouts, double[][] left, double[][] right, IReadOnlyList<TerrainPiece> pieces)
    {
        static (int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y));
        var more = new (List<double>? P, List<double>? Q)[walls.Count];
        var at = new Dictionary<(int, int), List<(int Wall, bool P)>>(); var own = new HashSet<TerrainPiece>(walls.SelectMany(w => w.Pieces), ReferenceEqualityComparer.Instance);
        for (int k = 0; k < walls.Count; k++)
            foreach (bool p in new[] { true, false })
            {
                var key = Key(p ? walls[k].LowP : walls[k].LowQ); if (!at.TryGetValue(key, out var of)) at[key] = of = [];
                of.Add((k, p));
            }
        var others = new Dictionary<(int, int), HashSet<double>>();
        foreach (var p in pieces)
            if (!own.Contains(p) && p.Group == null && p.Kind == null)
                foreach (var v in p.Corners)
                    if (at.ContainsKey(Key(v))) { if (!others.TryGetValue(Key(v), out var of)) others[Key(v)] = of = []; of.Add(Math.Round(v.Z)); }
        foreach (var (key, sides) in at)
        {
            // Every height at this corner: whose (-1: the floor's), which row edge, how far it may move (0: not).
            var nodes = new List<(int Side, int Row, double Z, int Free)>();
            double[] Edges((int Wall, bool P) s) => s.P ? left[s.Wall] : right[s.Wall];
            double Low((int Wall, bool P) s) => s.P ? walls[s.Wall].LowP.Z : walls[s.Wall].LowQ.Z;
            for (int s = 0; s < sides.Count; s++)
            {
                var z = Edges(sides[s]); var rows = layouts[sides[s].Wall]; double low = Low(sides[s]);
                for (int r = 0; r < z.Length; r++) nodes.Add((s, r, Math.Round(low + z[r]), r == 0 || r == z.Length - 1 ? 0 : rows[r - 1].Height == 0 && rows[r].Height == 0 ? 2 : 1));
            }
            foreach (double z in others.GetValueOrDefault(key) ?? []) nodes.Add((-1, 0, z, 0));
            if (nodes.Count(n => n.Free > 0) == 0 && sides.Count < 2) continue;
            int[] group = [.. Enumerable.Range(0, nodes.Count)];
            static double Limit(int a, int b) => (Math.Min(a, b), Math.Max(a, b)) switch { (0, 0) => 0.5, (0, 1) => 24, (0, 2) => 75, (1, 1) => 28, (1, 2) => 75, _ => 80 };
            foreach (var (a, b) in Enumerable.Range(0, nodes.Count).SelectMany(a => Enumerable.Range(a + 1, nodes.Count - a - 1).Select(b => (a, b)))
                .Where(x => (nodes[x.a].Side != nodes[x.b].Side || nodes[x.a].Side < 0) && Math.Abs(nodes[x.a].Z - nodes[x.b].Z) <= Limit(nodes[x.a].Free, nodes[x.b].Free)).OrderBy(x => Math.Abs(nodes[x.a].Z - nodes[x.b].Z)).ThenBy(x => x.a).ThenBy(x => x.b).ToList())
            {
                if (group[a] == group[b]) continue;
                var both = Enumerable.Range(0, nodes.Count).Where(n => group[n] == group[a] || group[n] == group[b]).ToList();
                if (both.Where(n => nodes[n].Side >= 0).GroupBy(n => nodes[n].Side).Any(g => g.Count() > 1)) continue;
                var still = both.Where(n => nodes[n].Free == 0).Select(n => nodes[n].Z).ToList(); if (still.Count > 1 && still.Max() - still.Min() > 0.5) continue;
                int to = group[a]; foreach (int n in both) group[n] = to;
            }
            foreach (var g in Enumerable.Range(0, nodes.Count).GroupBy(n => group[n]).Where(g => g.Count() > 1))
            {
                int least = g.Min(n => nodes[n].Free); double z = Math.Round(g.Where(n => nodes[n].Free == least).Average(n => nodes[n].Z));
                foreach (int n in g) if (nodes[n].Side >= 0 && nodes[n].Free > 0) Edges(sides[nodes[n].Side])[nodes[n].Row] = z - Low(sides[nodes[n].Side]);
            }
            for (int s = 0; s < sides.Count; s++)
            {
                // (A row that came out too thin: its edges go back.)
                var z = Edges(sides[s]); double low = Low(sides[s]); var old = nodes.Where(n => n.Side == s).OrderBy(n => n.Row).Select(n => n.Z - low).ToArray();
                for (bool again = true; again;)
                {
                    again = false;
                    for (int r = 1; r < z.Length; r++)
                        if (z[r] - z[r - 1] < Math.Min(14, 0.4 * (old[r] - old[r - 1])) - 0.01)
                            foreach (int e in new[] { r - 1, r })
                                if (e > 0 && e < z.Length - 1 && z[e] != old[e]) { z[e] = old[e]; again = true; }
                }
            }
            var all = sides.SelectMany(s => Edges(s).Select(z => Math.Round(Low(s) + z))).Concat(others.GetValueOrDefault(key) ?? []).Distinct().Order().ToList();
            foreach (var s in sides)
            {
                var z = Edges(s); double low = Low(s);
                var lack = all.Select(v => v - low).Where(v => v > 2 && v < z[^1] - 2 && z.All(e => Math.Abs(e - v) > 3)).ToList();
                if (lack.Count == 0) continue;
                if (s.P) more[s.Wall].P = lack; else more[s.Wall].Q = lack;
            }
        }
        return more;
    }

    /// <summary>Moves the floor's edge along with the feet of the walls that lean out over it, so floor and wall share their
    /// corners as in the games: a floor that runs on behind the foot is sorted before it piece by piece, and the foot comes
    /// out as stairs. Returns the corners whose wall stays upright: something else hangs on them, or a floor face would fold.</summary>
    private static HashSet<(int, int)> Feet(List<TerrainPiece> pieces, List<WallColumn> walls, Func<int, Vector3f, double, (bool Leans, double X, double Y)> foot)
    {
        static (int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y));
        var stand = new HashSet<(int, int)>(); var moves = new Dictionary<(int, int), (double X, double Y, float Z)>(); var mids = new Dictionary<(int, int), ((int, int) P, (int, int) Q, double Share, float Z)>();
        var own = new HashSet<TerrainPiece>(walls.SelectMany(w => w.Pieces), ReferenceEqualityComparer.Instance);
        var at = new Dictionary<(int, int), List<int>>(); const int Cell = 128; var near = new Dictionary<(int, int), List<(int, int)>>();
        for (int k = 0; k < pieces.Count; k++)
            if (!own.Contains(pieces[k]))
                foreach (var v in pieces[k].Corners)
                {
                    var key = Key(v);
                    if (!at.TryGetValue(key, out var of)) { at[key] = of = []; var c = (key.Item1 / Cell, key.Item2 / Cell); if (!near.TryGetValue(c, out var cell)) near[c] = cell = []; cell.Add(key); }
                    if (of.Count == 0 || of[^1] != k) of.Add(k);
                }
        bool Floor(int k, float z, (int, int) key)
        {
            var p = pieces[k];
            return !p.Wall && p.Kind == null && p.Group == null && p.Scenery == null && LevelPaint.Normal(p.Corners).Z > 0.5 && p.Corners.Where(v => Key(v) == key).All(v => Math.Abs(v.Z - z) <= 2);
        }
        for (int k = 0; k < walls.Count; k++)
            foreach (var (low, high) in new[] { (walls[k].LowP, walls[k].HighP), (walls[k].LowQ, walls[k].HighQ) })
            {
                var key = Key(low); if (moves.ContainsKey(key) || stand.Contains(key)) continue;
                var (leans, x, y) = foot(k, low, high.Z - low.Z); if (!leans) continue;
                // (The floor above the wall has a corner over this one too: it stays.)
                var here = at.GetValueOrDefault(key)?.Where(p => pieces[p].Corners.Any(v => Key(v) == key && Math.Abs(v.Z - low.Z) <= 40)).ToList();
                if (here is not { Count: > 0 } || !here.All(p => Floor(p, low.Z, key))) { stand.Add(key); continue; }
                moves[key] = (Math.Round(low.X + x) - low.X, Math.Round(low.Y + y) - low.Y, low.Z);
            }
        // Corners of the floor on the way between two feet.
        foreach (var w in walls)
        {
            var (p, q) = (Key(w.LowP), Key(w.LowQ)); bool a = moves.ContainsKey(p) && !stand.Contains(p), b = moves.ContainsKey(q) && !stand.Contains(q);
            if (!a && !b) continue;
            double ex = q.Item1 - p.Item1, ey = q.Item2 - p.Item2, l = ex * ex + ey * ey; if (l < 4) continue;
            for (int cx = Math.Min(p.Item1, q.Item1) / Cell - 1; cx <= Math.Max(p.Item1, q.Item1) / Cell + 1; cx++)
                for (int cy = Math.Min(p.Item2, q.Item2) / Cell - 1; cy <= Math.Max(p.Item2, q.Item2) / Cell + 1; cy++)
                    foreach (var key in near.GetValueOrDefault((cx, cy)) ?? [])
                    {
                        if (key == p || key == q || moves.ContainsKey(key)) continue;
                        double dx = key.Item1 - p.Item1, dy = key.Item2 - p.Item2, t = (dx * ex + dy * ey) / l; if (t is <= 0.02 or >= 0.98 || Math.Abs(dx * ey - dy * ex) / Math.Sqrt(l) > 2) continue;
                        float z = (float)(w.LowP.Z + (w.LowQ.Z - w.LowP.Z) * t);
                        var here = at[key].Where(n => pieces[n].Corners.Any(v => Key(v) == key && Math.Abs(v.Z - z) <= 40)).ToList(); if (here.Count == 0) continue;
                        if (here.All(n => !pieces[n].Wall && pieces[n].Kind == null && pieces[n].Group == null && pieces[n].Scenery == null && LevelPaint.Normal(pieces[n].Corners).Z > 0.5)) mids[key] = (p, q, t, z);
                        else { stand.Add(p); stand.Add(q); }
                    }
        }
        (double X, double Y) Of((int, int) key) => !stand.Contains(key) && moves.TryGetValue(key, out var m) ? (m.X, m.Y) : default;
        Vector3f Moved(Vector3f v)
        {
            var key = Key(v);
            if (moves.TryGetValue(key, out var m) && Math.Abs(v.Z - m.Z) <= 2) { var (x, y) = Of(key); return new((float)(v.X + x), (float)(v.Y + y), v.Z); }
            if (mids.TryGetValue(key, out var mid) && Math.Abs(v.Z - mid.Z) <= 40) { var (a, b) = (Of(mid.P), Of(mid.Q)); return new((float)Math.Round(v.X + a.X + (b.X - a.X) * mid.Share), (float)Math.Round(v.Y + a.Y + (b.Y - a.Y) * mid.Share), v.Z); }
            return v;
        }
        var floors = moves.Keys.Concat(mids.Keys).SelectMany(k => at[k]).Distinct().Where(k => !pieces[k].Wall && pieces[k].Group == null).ToList();
        // A face that would fold or shrink to a sliver keeps its corners, and so do the walls on them.
        static double Turn(Vector3f a, Vector3f b, Vector3f c) => ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);
        for (bool again = true; again;)
        {
            again = false;
            foreach (int k in floors)
            {
                var c = pieces[k].Corners; var n = c.Select(Moved).ToArray(); bool bad = false;
                for (int i = 0; i < c.Length && !bad; i++)
                {
                    double was = Turn(c[i], c[(i + 1) % c.Length], c[(i + 2) % c.Length]), now = Turn(n[i], n[(i + 1) % c.Length], n[(i + 2) % c.Length]);
                    bad = was > 1 && now < 0.35 * was;
                }
                if (!bad) continue;
                foreach (var v in c)
                {
                    var key = Key(v);
                    if (moves.ContainsKey(key)) again |= stand.Add(key);
                    if (mids.TryGetValue(key, out var mid)) { if (moves.ContainsKey(mid.P)) again |= stand.Add(mid.P); if (moves.ContainsKey(mid.Q)) again |= stand.Add(mid.Q); }
                }
            }
        }
        foreach (int k in floors)
        {
            var n = pieces[k].Corners.Select(Moved).ToArray();
            if (!n.SequenceEqual(pieces[k].Corners)) pieces[k] = pieces[k] with { Corners = n };
        }
        return stand;
    }

    /// <summary>Where a rock slope (a hill round the level, a bank) comes down to grass: its lowest strip is cut off and drawn
    /// with the look's foot of cliffs (grass growing up the rock), so the two do not meet in a cut line. The slope itself is
    /// cut, nothing is laid over it: the game sorts whole faces, and one lying on another comes out in splinters. Only a foot
    /// that is itself natural; the ground keeps its shape.</summary>
    private static int Skirts(List<TerrainPiece> pieces, LevelTheme theme, IReadOnlyList<(double X, double Y)> keepClear)
    {
        // (The look's own foot only: its other rock came out as odd patches along the bank.)
        var body = theme.Textures[SurfaceRole.Cliff];
        var job = new[] { SurfaceRole.CliffFoot }.FirstOrDefault(r => theme.Textures.TryGetValue(r, out var t) && !TextureNature.IsBuilt(t) && TextureNature.KeyOf(t) != TextureNature.KeyOf(body), SurfaceRole.Ground);
        if (job == SurfaceRole.Ground) return 0;
        var foot = theme.Textures[job];
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        static ((int, int, int), (int, int, int)) Edge(Vector3f a, Vector3f b) { var x = Key(a); var y = Key(b); return x.CompareTo(y) < 0 ? (x, y) : (y, x); }
        static bool Grass(SurfaceRole role) => role is SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.NaturalGround;
        var grass = new HashSet<((int, int, int), (int, int, int))>();
        foreach (var p in pieces)
            if (!p.Wall && p.Kind == null && Grass(p.Role) && p.Group == null)
                for (int k = 0; k < p.Corners.Length; k++) grass.Add(Edge(p.Corners[k], p.Corners[(k + 1) % p.Corners.Length]));
        double high = foot.BandHeight > 0 ? Math.Clamp((double)foot.BandHeight, 56, 116) : 92;
        var mids = new Dictionary<((int, int, int), (int, int, int)), (Vector3f At, (int, int, int) From, double Share)>();
        int cut = 0;
        for (int at = 0, count = pieces.Count; at < count; at++)
        {
            var p = pieces[at]; int n = p.Corners.Length;
            if (p.Wall || !p.Natural || p.Kind != null || p.Group != null || p.Scenery != null || p.Texture != null || n is not (3 or 4) || !TextureNature.IsRockJob(p.Role) || p.Role is SurfaceRole.Ceiling or SurfaceRole.Underside) continue;
            var up = LevelPaint.Normal(p.Corners); double flat = Math.Sqrt((double)up.X * up.X + (double)up.Y * up.Y), grade = up.Z <= 0 ? 0 : flat / up.Z;
            if (grade is < 0.22 or > 3.5) continue;
            var low = Enumerable.Range(0, n).Where(k => grass.Contains(Edge(p.Corners[k], p.Corners[(k + 1) % n]))).ToList();
            if (low.Count != 1) continue;
            int i = low[0], j = (i + 1) % n; Vector3f a = p.Corners[i], b = p.Corners[j], c = p.Corners[(j + 1) % n], d = p.Corners[(i + n - 1) % n];
            double ex = b.X - a.X, ey = b.Y - a.Y, length = Math.Sqrt(ex * ex + ey * ey);
            // (The slope's lower side: both edges from it lead up the slope.)
            if (length < 24 || c.Z < b.Z + 14 || d.Z < a.Z + 14 || Math.Abs(a.Z - b.Z) > 0.6 * length) continue;
            if (keepClear.Any(q => (q.X - a.X) * (q.X - a.X) + (q.Y - a.Y) * (q.Y - a.Y) < 260 * 260)) continue;
            // A point on the way up from a corner: the same for the slope's next face, which shares that edge.
            static double Share(Vector3f from, Vector3f to, double high) => Math.Min(0.62, high / Math.Max(1, Math.Sqrt(((double)to.X - from.X) * ((double)to.X - from.X) + ((double)to.Y - from.Y) * ((double)to.Y - from.Y) + ((double)to.Z - from.Z) * ((double)to.Z - from.Z))));
            static Vector3f On(Vector3f from, Vector3f to, double t) => new((float)Math.Round(from.X + (to.X - from.X) * t), (float)Math.Round(from.Y + (to.Y - from.Y) * t), (float)Math.Round(from.Z + (to.Z - from.Z) * t));
            double ta = Share(a, d, high), tb = Share(b, c, high); var ma = On(a, d, ta); var mb = On(b, c, tb);
            if (Key(ma) == Key(mb) || Key(ma) == Key(a) || Key(mb) == Key(b)) continue;
            double la = p.Light[i], lb = p.Light[j], lc = p.Light[(j + 1) % n], ld = p.Light[(i + n - 1) % n], lma = la + (ld - la) * ta, lmb = lb + (lc - lb) * tb;
            mids[Edge(a, d)] = (ma, Key(a), ta); mids[Edge(b, c)] = (mb, Key(b), tb);
            // (The corners go round the same way as the face's own.)
            pieces[at] = n == 4 ? p with { Corners = [ma, mb, c, d], Light = [lma, lmb, lc, ld] } : p with { Corners = [ma, mb, c], Light = [lma, lmb, lc] };
            pieces.Add(p with { Corners = [a, b, mb, ma], Role = job, Light = [la, lb, lmb, lma] });
            cut++;
        }
        // The slope's next face, where it was not cut, takes the cut's corner on their shared edge too: a corner in the middle
        // of an edge opens hairline gaps.
        for (int at = 0, count = pieces.Count; at < count; at++)
        {
            var p = pieces[at]; int n = p.Corners.Length;
            if (p.Kind != null || p.Group != null || p.Scenery != null || p.Texture != null || n is not (3 or 4)) continue;
            for (int k = 0; k < n; k++)
            {
                int l = (k + 1) % n;
                if (!mids.TryGetValue(Edge(p.Corners[k], p.Corners[l]), out var mid) || Key(mid.At) == Key(p.Corners[k]) || Key(mid.At) == Key(p.Corners[l])) continue;
                double t = Key(p.Corners[k]) == mid.From ? mid.Share : 1 - mid.Share, light = p.Light[k] + (p.Light[l] - p.Light[k]) * t;
                // (Corners k, l, then the rest in order: a triangle beside the edge's first corner, the remainder as it was.)
                int before = (k + n - 1) % n;
                pieces.Add(p with { Corners = [p.Corners[k], mid.At, p.Corners[before]], Light = [p.Light[k], light, p.Light[before]] });
                var rest = Enumerable.Range(1, n - 1).Select(q => (k + q) % n).ToList();
                pieces[at] = p with { Corners = [mid.At, .. rest.Select(q => p.Corners[q])], Light = [light, .. rest.Select(q => p.Light[q])] };
                break;
            }
        }
        return cut;
    }

    /// <summary>The way a wall faces (over the ground, length 1), from the lower floor's side.</summary>
    private static (double X, double Y) Out(WallColumn c)
    {
        double x = c.LowP.Y - c.LowQ.Y, y = c.LowQ.X - c.LowP.X, l = Math.Sqrt(x * x + y * y);
        return l < 1e-6 ? default : (x / l, y / l);
    }

    /// <summary>A wall's rows from its foot up.</summary>
    private static List<Row> Layout(TerrainPlan plan, WallColumn c, Func<SurfaceRole, double> height, long seed)
    {
        bool built = c.Body == SurfaceRole.Brick;
        SurfaceRole lipJob = built ? SurfaceRole.BrickLip : SurfaceRole.CliffLip, bandJob = built ? SurfaceRole.BrickBand : SurfaceRole.CliffBand, footJob = built ? SurfaceRole.BrickFoot : SurfaceRole.CliffFoot;
        double tall = Math.Max(c.HighP.Z - c.LowP.Z, c.HighQ.Z - c.LowQ.Z);
        // (Each step between two floors has its own mind: not every wall of a level wears everything.)
        var pick = new LevelRandom(seed ^ 0x44524553 ^ ((long)(c.Low + 9) << 20) ^ ((long)(c.High + 9) << 36));
        double a = pick.NextDouble(), b = pick.NextDouble();
        double lip = Math.Clamp(height(lipJob), 0, 132), band = b < (built ? 0.75 : 0.5) ? Math.Clamp(height(bandJob), 0, 132) : 0, foot = a < 0.85 && Dry(plan, c.Low, built) ? Math.Clamp(height(footJob), 0, 132) : 0;
        // (Nor on a low wall that runs out into the ground: a bright shard at the foot of a slope.)
        double end = Math.Min(c.HighP.Z - c.LowP.Z, c.HighQ.Z - c.LowQ.Z);
        if (lip > 0 && (tall < 0.5 * lip || tall < lip && end < 0.25 * lip)) lip = 0;
        if (lip > 0 && tall <= 1.45 * lip) return [new(lipJob, tall)];
        var rows = new List<Row>();
        double rest = tall - lip;
        void Body(double of, SurfaceRole role) { int n = Math.Max(1, (int)Math.Ceiling(of / BodyRow)); for (int k = 0; k < n; k++) rows.Add(new(role, 0)); }
        if (foot > 0 && rest >= 0.6 * foot && rest <= 1.45 * foot) { rows.Add(new(footJob, rest)); rest = 0; }
        else if (foot > 0 && rest >= foot + 48) { rows.Add(new(footJob, foot)); rest -= foot; }
        if (rest > 0)
        {
            // (Without a lip of its own the wall keeps its top's texture there, as before.)
            bool capped = lip > 0 || c.Top == c.Body;
            if (band > 0 && rest >= band + 210)
            {
                double under = Math.Clamp((rest - band) * 0.34, 70, 150);
                Body(rest - band - under, c.Body); rows.Add(new(bandJob, band)); rows.Add(new(c.Body, under));
            }
            else if (capped) Body(rest, c.Body);
            else { double top = Math.Min(rest, 120); if (rest - top > 20) Body(rest - top, c.Body); rows.Add(new(c.Top, top)); }
        }
        if (lip > 0) rows.Add(new(lipJob, lip));
        return rows;
    }

    /// <summary>Whether a foot (grass, a plinth) goes at a wall's lower floor: on land, not in a liquid.</summary>
    private static bool Dry(TerrainPlan plan, int low, bool built)
    {
        if (low == TerrainPlan.Sea) return false;
        if (low < 0) return true;
        var z = plan.Zones[low];
        if (z.Liquid != null || z.IsLiquid || z.IsLake || z.Kind is "bridge" or "stone" or "charge") return false;
        return built || z.Floor is SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.NaturalGround or SurfaceRole.Dirt;
    }

    /// <summary>The heights of the rows' edges over the foot of a wall <paramref name="tall"/> high there (one more than the
    /// rows): bands keep their own height and the body shares the rest; a low end of a wall has all of them smaller.</summary>
    private static double[] Heights(List<Row> rows, double tall)
    {
        double bands = rows.Sum(r => r.Height); int body = rows.Count(r => r.Height == 0);
        double share = body == 0 ? 0 : (tall - bands) / body, scale = 1;
        if (body == 0) scale = bands < 1e-6 ? 0 : tall / bands;
        else if (share < 36) { scale = Math.Max(0, tall) / (bands + 36 * body); share = 36 * scale; }
        var z = new double[rows.Count + 1];
        for (int k = 0; k < rows.Count; k++) z[k + 1] = z[k] + (rows[k].Height == 0 ? share : rows[k].Height * scale);
        z[^1] = Math.Max(0, tall);
        return z;
    }

    /// <summary>A wall face's corners begun so its picture is drawn <paramref name="turn"/> quarter turns round, whichever
    /// corner it began at: how far to move its corners on. A triangle shows half the picture, the left side from its first
    /// corner to its second and the bottom from its second to its third, so a picture's level lines (a rock's layers) run
    /// level where its most level edge is the second one (the first, where the picture lies on its side); of two as level,
    /// the one that also has it the right way up.</summary>
    public static int Shift(Vector3f[] corners, int turn)
    {
        if (corners.Length == 4) return (turn - WallBands.Turn(corners) + 4) & 3;
        if (corners.Length != 3) return 0;
        int best = 0; double least = double.MaxValue;
        for (int k = 0; k < 3; k++)
        {
            Vector3f a = corners[k], b = corners[(k + 1) % 3], c = corners[(k + 2) % 3];
            var (from, to, off) = (turn & 1) == 0 ? (b, c, a) : (a, b, c);
            double along = Math.Sqrt(((double)to.X - from.X) * ((double)to.X - from.X) + ((double)to.Y - from.Y) * ((double)to.Y - from.Y)), rise = Math.Abs((double)to.Z - from.Z);
            double tilt = rise / Math.Max(1, Math.Sqrt(along * along + rise * rise)); bool up = off.Z >= (from.Z + to.Z) / 2;
            if (up != (turn is 0 or 1)) tilt += 0.08;
            if (tilt < least - 1e-9) { least = tilt; best = k; }
        }
        return best;
    }
}

/// <summary>A wall between a lower and a higher floor along one edge of the sheet, as the mesher made it: the floors, its
/// jobs, its ends seen from the lower floor (P right, Q left) and its faces.</summary>
internal sealed record WallColumn(int Low, int High, SurfaceRole Body, SurfaceRole Top, bool Natural, Vector3f LowP, Vector3f LowQ, Vector3f HighP, Vector3f HighQ, IReadOnlyList<TerrainPiece> Pieces);
