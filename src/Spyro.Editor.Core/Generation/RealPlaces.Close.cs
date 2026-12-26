using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Makes a cut place whole: walls up the gateways and tunnel ends its level led on through and the new one does not, in
/// the place's own wall, and draws from both sides what would show its missing back to Spyro standing in it.</summary>
internal static class PlaceClose
{
    /// <summary>Tests only: the rule before, a wall also where the land is no higher than the floor.</summary>
    [ThreadStatic] internal static bool LowWalls;

    /// <summary>The walls that close a place's edge where nothing stands between its floor and the land that joins above it.</summary>
    /// <param name="rim">The place's edge, counter-clockwise from above.</param>
    /// <param name="role">What a picture is for.</param>
    public static List<SceneryFace> Walls(IReadOnlyList<SceneryFace> faces, PlaceRim[] rim, Func<int, TextureRole> role)
    {
        var made = new List<SceneryFace>();
        var tri = new List<(Vector3f A, Vector3f B, Vector3f C)>();
        foreach (var f in faces) for (int t = 2; t < f.Corners.Length; t++) tri.Add((f.Corners[0], f.Corners[t - 1], f.Corners[t]));
        // The place's own walls to take the picture from: upright, of a wall's or a rock's texture, one that repeats.
        var walls = faces.Where(f => f.Picture >= 0 && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) < 0.5 && f.Corners.Length == 4 && role(f.Picture) is TextureRole.Wall or TextureRole.Rock or TextureRole.Unknown or TextureRole.Wood)
            .GroupBy(f => f.Picture).Where(g => g.Count() >= 2 || role(g.Key) is TextureRole.Wall or TextureRole.Rock).SelectMany(g => g).ToList();
        if (walls.Count == 0) walls = [.. faces.Where(f => f.Picture >= 0 && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) < 0.5 && f.Corners.Length == 4)];
        if (walls.Count == 0) return made;
        var round = rim.Select(r => ((double)r.At.X, (double)r.At.Y)).ToArray(); int n = rim.Length;
        (double X, double Y, double Long) Way(int k) { var (a, b) = (rim[k % n].At, rim[(k + 1) % n].At); double x = b.X - a.X, y = b.Y - a.Y, l = Math.Sqrt(x * x + y * y); return l < 0.5 ? (0, 0, 0) : (x / l, y / l, l); }
        // One straight stretch of the edge is often many short sides (an arch's stones): taken together.
        bool Same(int k) { if (rim[k % n].Floor || rim[(k + 1) % n].Floor) return false; var (p, q) = (Way(k), Way(k + 1)); return p.Long == 0 || q.Long == 0 || p.X * q.X + p.Y * q.Y > 0.985; }
        int first = Enumerable.Range(0, n).FirstOrDefault(k => !Same(k + n - 1), 0);
        for (int from = first; from < first + n;)
        {
            int to = from; while (to + 1 < first + n && Same(to)) to++;
            int start = from; from = to + 1;
            if (rim[start % n].Floor) continue;
            var (a, b) = (rim[start % n], rim[(to + 1) % n]);
            double ex = b.At.X - a.At.X, ey = b.At.Y - a.At.Y, len = Math.Sqrt(ex * ex + ey * ey);
            if (len < 24) continue;
            ex /= len; ey /= len;
            // Its corners along it: how far, the land's height, the floor's.
            var line = new List<(double S, double Top, double Floor)>();
            for (int k = start; k <= to + 1; k++)
            {
                var r = rim[k % n]; double s = Math.Clamp((r.At.X - a.At.X) * ex + (r.At.Y - a.At.Y) * ey, 0, len);
                if (line.Count == 0 || s > line[^1].S) line.Add((s, r.At.Z, r.FloorZ));
            }
            if (line.Count < 2) continue;
            (double Top, double Floor) On(double s)
            {
                int k = 1; while (k < line.Count - 1 && line[k].S < s) k++;
                double t = Math.Clamp((s - line[k - 1].S) / (line[k].S - line[k - 1].S), 0, 1);
                return (line[k - 1].Top + (line[k].Top - line[k - 1].Top) * t, Math.Min(line[k - 1].Floor, line[k].Floor));
            }
            // (Counter-clockwise: the inside is on the left.)
            double ix = -ey, iy = ex; int across = Math.Max(2, (int)Math.Ceiling(len / 14)); double step = len / across;
            var gap = new bool[across];
            for (int i = 0; i < across; i++)
            {
                double s = (i + 0.5) * step, x = a.At.X + ex * s, y = a.At.Y + ey * s; var (top, floor) = On(s); int open = 0, all = 0;
                for (double z = floor + 22; z < top - 8; z += 26)
                {
                    all++; if (!Stopped(tri, x + 90 * ix, y + 90 * iy, z, -140 * ix, -140 * iy)) open++;
                }
                gap[i] = open > 0 && open * 5 >= all;
            }
            for (int i = 0; i < across; i++)
            {
                if (!gap[i]) continue;
                int last = i; while (last + 1 < across && (gap[last + 1] || last + 2 < across && gap[last + 2])) last++;
                // (A little past both its sides; out under the land where the edge ends.)
                double s0 = Math.Max(0, (i - 1) * step), s1 = Math.Min(len, (last + 2) * step); i = last;
                double Aside(double s, int way)
                {
                    double got = 0;
                    for (double d = 20; d <= 120; d += 20) { if (TerrainHull.Distance(round, a.At.X + ex * (s + way * d), a.At.Y + ey * (s + way * d)) < 2) break; got = d; }
                    return got;
                }
                if (s0 == 0) s0 -= Aside(0, -1);
                if (s1 == len) s1 += Aside(len, 1);
                Panel(s0, s1);
            }

            void Panel(double s0, double s1)
            {
                double at = (s0 + s1) / 2, foot0 = line.Min(l => l.Floor); var middle = new Vector3f((float)(a.At.X + ex * at), (float)(a.At.Y + ey * at), (float)(On(at).Floor + 80));
                // The picture most of the wall near it is of (not a trim that happens to be nearest), of a face's usual size.
                int picture = walls.GroupBy(f => f.Picture).MaxBy(g => g.Sum(f => SceneryCutter.Area(f.Corners) / Math.Pow(1 + Away(f, middle) / 150, 2)))!.Key;
                var same = walls.Where(f => f.Picture == picture).OrderBy(f => Away(f, middle)).Take(6).ToList(); var like = same[0];
                double size = Math.Clamp(Math.Sqrt(same.Average(f => SceneryCutter.Area(f.Corners))), 90, 240);
                var ordered = same.SelectMany(f => f.Corners.Zip(f.Paint)).OrderBy(c => c.First.Z).Select(c => c.Second).ToList();
                var foot = TextureCoherence.Mean(ordered.Take(ordered.Count / 2)); var head = TextureCoherence.Mean(ordered.Skip(ordered.Count / 2));
                // Its columns: at the edge's own corners where they are far enough apart, and no wider than a face.
                var cols = new List<double> { s0 };
                foreach (var l in line) if (l.S > cols[^1] + 24 && l.S < s1 - 24) cols.Add(l.S);
                cols.Add(s1);
                for (int k = cols.Count - 1; k > 0; k--) { int parts = (int)Math.Round((cols[k] - cols[k - 1]) / size); double p = cols[k - 1], w = cols[k] - p; for (int q = parts - 1; q >= 1; q--) cols.Insert(k, p + w * q / parts); }
                double height = cols.Max(s => On(s).Top) + 6 - (foot0 - 10); int rows = Math.Max(1, (int)Math.Round(height / size));
                Vector3f At(int i, int j)
                {
                    double top = On(cols[i]).Top + 6, z = foot0 - 10 + Math.Max(0, top - foot0 + 10) * j / rows;
                    return new((float)Math.Round(a.At.X + ex * cols[i]), (float)Math.Round(a.At.Y + ey * cols[i]), (float)Math.Round(z));
                }
                ColorRgba Tone(int j) { double t = j / (double)rows; byte M(byte p, byte q) => (byte)Math.Round(p + (q - p) * t); return new(M(foot.R, head.R), M(foot.G, head.G), M(foot.B, head.B)); }
                int turn = Turn(like);
                // (Where the land is no higher than the floor there is nothing to stand a wall against: it would show as a low strip of stone.)
                bool Low(double s) { var (top, floor) = On(s); return !LowWalls && top - floor < 12; }
                for (int i = 0; i + 1 < cols.Count; i++)
                {
                    if (Low(cols[i]) && Low(cols[i + 1])) continue;
                    for (int j = 0; j < rows; j++)
                    {
                        // (As the like face has them: its picture's top corners at the top.)
                        Vector3f[] c = [At(i, j + 1), At(i + 1, j + 1), At(i + 1, j), At(i, j)]; ColorRgba[] p = [Tone(j + 1), Tone(j + 1), Tone(j), Tone(j)];
                        c = [.. Enumerable.Range(0, 4).Select(q => c[(q + turn) & 3])]; p = [.. Enumerable.Range(0, 4).Select(q => p[(q + turn) & 3])];
                        if (c.Distinct().Count() < 4) continue;
                        made.Add(new(c, like.Picture, p, true, false, true));
                    }
                }
            }
        }
        return made;
    }

    /// <summary>How far round a face's corners start from its top left (its picture's way up).</summary>
    private static int Turn(SceneryFace f)
    {
        int best = 0; double most = double.MinValue;
        for (int k = 0; k < 4; k++) { double z = f.Corners[(4 - k) & 3].Z + f.Corners[(5 - k) & 3].Z; if (z > most + 1) { most = z; best = k; } }
        return best;
    }

    private static double Away(SceneryFace f, Vector3f p) => Math.Sqrt(f.Corners.Min(c => (c.X - p.X) * (c.X - p.X) + (c.Y - p.Y) * (c.Y - p.Y) + 0.25f * (c.Z - p.Z) * (c.Z - p.Z)));

    private static bool Stopped(List<(Vector3f A, Vector3f B, Vector3f C)> tri, double x, double y, double z, double dx, double dy)
    {
        foreach (var (a, b, c) in tri)
        {
            if (Math.Min(a.Z, Math.Min(b.Z, c.Z)) > z || Math.Max(a.Z, Math.Max(b.Z, c.Z)) < z) continue;
            double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
            double px = dy * vz, py = -dx * vz, pz = dx * vy - dy * vx, det = ux * px + uy * py + uz * pz;
            if (Math.Abs(det) < 1e-6) continue;
            double tx = x - a.X, ty = y - a.Y, tz = z - a.Z, u = (tx * px + ty * py + tz * pz) / det;
            if (u < 0 || u > 1) continue;
            double qx = ty * uz - tz * uy, qy = tz * ux - tx * uz, qz = tx * uy - ty * ux, v = (dx * qx + dy * qy) / det;
            if (v < 0 || u + v > 1) continue;
            double t = (vx * qx + vy * qy + vz * qz) / det;
            if (t >= 0 && t <= 1) return true;
        }
        return false;
    }

    private const int W = 72, H = 54, Turns = 6;

    /// <summary>Faces as a level shows them from an eye looking level: a small picture of which face is at each point (its number and
    /// one; seen from behind, less than nothing; 0: none).</summary>
    private sealed class Sights
    {
        private readonly (Vector3f[] Corners, bool TwoSided, double X, double Y, double Z)[] _faces;
        private readonly float[] _depth = new float[W * H]; private readonly List<(double X, double Y, double D)> _kept = [];
        public readonly int[] Shown = new int[W * H];
        public float Far(int k) => _depth[k];
        private static readonly double Focal = W / 2.0 / Math.Tan(Math.PI / Turns);

        public Sights(IEnumerable<(Vector3f[] Corners, bool TwoSided, bool Reversed)> faces) => _faces = [.. faces.Select(f =>
        {
            double nx = 0, ny = 0, nz = 0; var c = f.Corners;
            for (int k = 0; k < c.Length; k++) { var a = c[k]; var b = c[(k + 1) % c.Length]; nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y); }
            double s = f.Reversed ? -1 : 1; return (c, f.TwoSided, nx * s, ny * s, nz * s);
        })];

        public void Look(Vector3f eye, double fx, double fy, bool backs, Func<int, double, double, bool>? drawn = null)
        {
            Array.Fill(_depth, float.MaxValue); Array.Fill(Shown, 0);
            (double X, double Y, double D) View(Vector3f v) { double dx = v.X - eye.X, dy = v.Y - eye.Y; return (dx * fy - dy * fx, v.Z - eye.Z, dx * fx + dy * fy); }
            for (int f = 0; f < _faces.Length; f++)
            {
                var (c, both, nx, ny, nz) = _faces[f];
                bool back = !both && nx * (eye.X - c[0].X) + ny * (eye.Y - c[0].Y) + nz * (eye.Z - c[0].Z) <= 0;
                if (back && !backs) continue;
                if (drawn != null)
                {
                    double sum = 0, deepest = 0;
                    foreach (var v in c) { double d = Math.Max(0, View(v).D); sum += d; deepest = Math.Max(deepest, d); }
                    if (!drawn(f, sum / c.Length, deepest)) continue;
                }
                _kept.Clear();
                for (int k = 0; k < c.Length; k++)
                {
                    var (a, b) = (View(c[k]), View(c[(k + 1) % c.Length]));
                    if (a.D >= 8) _kept.Add(a);
                    if (a.D >= 8 != b.D >= 8) { double t = (8 - a.D) / (b.D - a.D); _kept.Add((a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, 8)); }
                }
                for (int k = 0; k < _kept.Count; k++) _kept[k] = (W / 2.0 + _kept[k].X / _kept[k].D * Focal, H / 2.0 - _kept[k].Y / _kept[k].D * Focal, _kept[k].D);
                for (int k = 1; k + 1 < _kept.Count; k++) Fill(_kept[0], _kept[k], _kept[k + 1], back ? -f - 1 : f + 1);
            }
        }

        private void Fill((double X, double Y, double D) a, (double X, double Y, double D) b, (double X, double Y, double D) c, int mark)
        {
            double det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(det) < 1e-9) return;
            int y0 = (int)Math.Max(0, Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = (int)Math.Min(H - 1, Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            int x0 = (int)Math.Max(0, Math.Min(a.X, Math.Min(b.X, c.X))), x1 = (int)Math.Min(W - 1, Math.Max(a.X, Math.Max(b.X, c.X)));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double px = x + 0.5, py = y + 0.5;
                    double l1 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / det, l2 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / det, l3 = 1 - l1 - l2;
                    if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                    double d = 1 / (l1 / a.D + l2 / b.D + l3 / c.D); int at = y * W + x;
                    if (d < _depth[at]) { _depth[at] = (float)d; Shown[at] = mark; }
                }
        }
    }

    /// <summary>Where the sky shows below the horizon with something above it, from where Spyro stands: the lines of sight that end in
    /// nothing (the eye, the way across and the fall for each unit out, how far out to look).</summary>
    public static List<(Vector3f Eye, (double X, double Y) Across, double Fall, double Far)> Through(IReadOnlyList<(Vector3f[] Corners, bool TwoSided, bool Reversed)> faces, IReadOnlyList<Vector3f> stands)
    {
        var found = new System.Collections.Concurrent.ConcurrentBag<(int, (Vector3f, (double, double), double, double))>(); double focal = W / 2.0 / Math.Tan(Math.PI / Turns);
        Parallel.For(0, stands.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, () => new Sights(faces), (n, _, sights) =>
        {
            var eye = stands[n] with { Z = stands[n].Z + 120 }; var over = new bool[W];
            for (int turn = 0; turn < Turns; turn++)
            {
                var (fx, fy) = Turned(turn); sights.Look(eye, fx, fy, true); Array.Fill(over, false);
                for (int k = 0; k < W * H; k++)
                {
                    int x = k % W, y = k / W; if (sights.Shown[k] != 0) { over[x] = true; continue; }
                    if (y < H / 2 + 1 || !over[x]) continue;
                    double side = (x + 0.5 - W / 2.0) / focal, fall = -(y + 0.5 - H / 2.0) / focal;
                    found.Add((((n * Turns) + turn) * W * H + k, (eye, (fx + side * fy, fy - side * fx), fall, 2200)));
                }
            }
            return sights;
        }, _ => { });
        return [.. found.OrderBy(f => f.Item1).Select(f => f.Item2)];
    }

    /// <summary>Which of a level's faces show at all, from the height of the game's camera and from that of a jump, over every place Spyro stands.</summary>
    internal static bool[] Seen(IReadOnlyList<(Vector3f[] Corners, bool TwoSided, bool Reversed)> faces, IReadOnlyList<Vector3f> stands)
    {
        var seen = new bool[faces.Count];
        Parallel.For(0, stands.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, () => new Sights(faces), (n, _, sights) =>
        {
            var eye = stands[n] with { Z = stands[n].Z + (n % 2 == 0 ? 45 : 170) };
            for (int turn = 0; turn < Turns; turn++) { var (fx, fy) = Turned(turn); sights.Look(eye, fx, fy, false); foreach (int f in sights.Shown) if (f > 0) Volatile.Write(ref seen[f - 1], true); }
            return sights;
        }, _ => { });
        return seen;
    }

    /// <summary>What the game draws of a level from these eyes (each near face up to <paramref name="nearest"/> units deep, the distant ones
    /// from 256 nearer: <see cref="Exporting.NativeDrawLoad"/>) beside the same level with every near face drawn, of what stands farther
    /// than <paramref name="from"/>: the share it leaves open to the sky, the share of sky it covers (both of what is seen that far), and
    /// how many steps of 5 in a hundred nearer or farther what both show lies, on average.</summary>
    /// <param name="covers">How many points of sky each face covers (the near ones, then the distant ones).</param>
    internal static (double Open, double Over, double Moved) Unlike(IReadOnlyList<(Vector3f[] Corners, bool TwoSided, bool Reversed)> near, IReadOnlyList<(Vector3f[] Corners, bool TwoSided, bool Reversed)> far,
        IReadOnlyList<Vector3f> eyes, double nearest = Exporting.NativeDrawLoad.NearDistance, double from = 1500, int[]? covers = null)
    {
        int seen = 0, open = 0, over = 0, both = 0; double moved = 0; var a = new Sights(near); var b = new Sights(near.Concat(far)); double distant = nearest - 256;
        bool Drawn(int f, double mean, double deepest) => f < near.Count ? mean < nearest : mean < Exporting.NativeDrawLoad.FarLimit && (mean >= distant || mean > distant - 256 && deepest >= distant);
        foreach (var eye in eyes)
            for (int turn = 0; turn < Turns; turn++)
            {
                var (fx, fy) = Turned(turn); a.Look(eye, fx, fy, false, (_, mean, _) => mean < Exporting.NativeDrawLoad.FarLimit); b.Look(eye, fx, fy, false, Drawn);
                for (int k = 0; k < W * H; k++)
                {
                    if (a.Shown[k] == 0) { if (b.Shown[k] != 0 && b.Far(k) >= from) { over++; if (covers != null) covers[b.Shown[k] - 1]++; } continue; }
                    if (a.Far(k) < from) continue;
                    seen++; if (b.Shown[k] == 0) { open++; continue; }
                    both++; moved += Math.Min(4, Math.Abs(b.Far(k) / a.Far(k) - 1) / 0.05);
                }
            }
        return (open / (double)Math.Max(1, seen), over / (double)Math.Max(1, seen), moved / Math.Max(1, both));
    }

    /// <summary>A place's faces looked at from a point, level: what share of the picture they fill over the horizon and under it, and
    /// how much of it shows a face's back.</summary>
    public sealed class View(IReadOnlyList<SceneryFace> faces)
    {
        private readonly Sights _sights = new(faces.Select(f => (f.Corners, f.TwoSided, f.FrontReversed)));
        /// <summary>How much there is to look at above the floor: how many different pictures stand there, some of each to be seen (1: ten or more).</summary>
        public double Rich(Vector3f eye, double fx, double fy)
        {
            _sights.Look(eye, fx, fy, true); var seen = new Dictionary<int, int>();
            for (int k = 0; k < W * (H / 2 + 1); k++) if (_sights.Shown[k] > 0 && _sights.Far(k) >= 400) { int p = faces[_sights.Shown[k] - 1].Picture; seen[p] = seen.GetValueOrDefault(p) + 1; }
            return Math.Min(1, seen.Values.Count(n => n >= 6) / 10.0);
        }
        /// <returns>And <c>Near</c>: how much of it is a wall right before the eye.</returns>
        public (double Up, double Down, double Back, double Near) Share(Vector3f eye, double fx, double fy)
        {
            _sights.Look(eye, fx, fy, true);
            int up = 0, down = 0, back = 0, near = 0;
            for (int k = 0; k < W * H; k++) { int f = _sights.Shown[k]; if (f < 0) back++; else if (f > 0) { if (k >= W * H / 2) down++; else if (_sights.Far(k) < 520) near++; else up++; } }
            return (up / (double)(W * H), down / (double)(W * H), back / (double)(W * H), near / (double)(W * H));
        }
    }

    private static (double X, double Y) Turned(int turn) => (Math.Cos(turn * 2 * Math.PI / Turns), Math.Sin(turn * 2 * Math.PI / Turns));

    /// <summary>Which faces show their backs to Spyro from somewhere he stands among them.</summary>
    public static bool[] Backs(IReadOnlyList<SceneryFace> faces, IReadOnlyList<Vector3f> eyes)
    {
        var seen = new int[faces.Count]; var sights = new Sights(faces.Select(f => (f.Corners, f.TwoSided, f.FrontReversed)));
        foreach (var eye in eyes)
            for (int turn = 0; turn < Turns; turn++)
            {
                var (fx, fy) = Turned(turn); sights.Look(eye, fx, fy, true);
                foreach (int f in sights.Shown) if (f < 0) seen[-f - 1]++;
            }
        return [.. seen.Select(s => s >= 5)];
    }

    /// <summary>Which of a level's faces left behind stand where a cut place shows nothing below the horizon: the riser under a raised
    /// floor, a wall's foot, the bed of a trench.</summary>
    public static HashSet<int> Behind(IEnumerable<(Vector3f[] Corners, bool TwoSided, bool Reversed)> kept, IReadOnlyList<(int Face, Vector3f[] Corners, bool TwoSided, bool Reversed)> left, IReadOnlyList<Vector3f> eyes)
    {
        var found = new Dictionary<int, int>(); if (left.Count == 0) return [];
        var mine = new Sights(kept); var others = new Sights(left.Select(f => (f.Corners, f.TwoSided, f.Reversed)));
        foreach (var eye in eyes)
            for (int turn = 0; turn < Turns; turn++)
            {
                var (fx, fy) = Turned(turn); mine.Look(eye, fx, fy, false);
                bool open = false; for (int k = W * (H / 2 + 1); k < W * H && !open; k++) open = mine.Shown[k] == 0;
                if (!open) continue;
                others.Look(eye, fx, fy, false);
                for (int k = W * (H / 2 + 1); k < W * H; k++) if (mine.Shown[k] == 0 && others.Shown[k] > 0) { int f = left[others.Shown[k] - 1].Face; found[f] = found.GetValueOrDefault(f) + 1; }
            }
        return [.. found.Where(f => f.Value >= 3).Select(f => f.Key)];
    }

    /// <summary>The rock a place was cut out of whose lower part stayed behind: above the height the new land joins at, cut off from what
    /// it stood on, and not seen from the place's own floor. It would hang over the place's ways in.</summary>
    /// <param name="level">All its level's faces.</param>
    /// <param name="kept">Those the cut took.</param>
    /// <param name="rock">Whether a face is natural rock or ground (a roof or a wall stays, whole or not).</param>
    /// <param name="over">How far a face's lowest corner is above the land that joins there.</param>
    public static HashSet<int> Stray(IReadOnlyList<Vector3f[]> level, IReadOnlyList<int> kept, IReadOnlyList<bool> twoSided, IReadOnlyList<bool> reversed, IReadOnlyList<Vector3f> eyes, Func<int, bool> rock, Func<int, double> over)
    {
        static (int, int, int) Key(Vector3f v) => ((int)Math.Round(v.X), (int)Math.Round(v.Y), (int)Math.Round(v.Z));
        static ((int, int, int), (int, int, int)) Side(Vector3f a, Vector3f b) { var (p, q) = (Key(a), Key(b)); return p.CompareTo(q) < 0 ? (p, q) : (q, p); }
        var sides = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        for (int f = 0; f < level.Count; f++) for (int k = 0; k < level[f].Length; k++) { var s = Side(level[f][k], level[f][(k + 1) % level[f].Length]); if (!sides.TryGetValue(s, out var l)) sides[s] = l = []; l.Add(f); }
        var sights = new Sights(kept.Select(f => (level[f], twoSided[f], reversed[f]))); var seen = new int[kept.Count];
        foreach (var eye in eyes)
            for (int turn = 0; turn < Turns; turn++) { var (fx, fy) = Turned(turn); sights.Look(eye, fx, fy, false); foreach (int f in sights.Shown) if (f > 0) seen[f - 1]++; }
        var may = kept.Where((f, i) => seen[i] < 3 && rock(f) && over(f) > -30).ToHashSet(); var have = kept.ToHashSet(); var gone = new HashSet<int>();
        bool Cut(int f) { for (int k = 0; k < level[f].Length; k++) if (sides[Side(level[f][k], level[f][(k + 1) % level[f].Length])].Any(o => !have.Contains(o) || gone.Contains(o))) return true; return false; }
        for (bool more = true; more;) { more = false; foreach (int f in may.Order().ToList()) if (Cut(f)) { gone.Add(f); may.Remove(f); more = true; } }
        // What is left of it joined to nothing below, seen or not: it would hang in the air.
        var up = kept.Where(f => !gone.Contains(f)).ToDictionary(f => f, f => f);
        int Root(int f) { while (up[f] != f) f = up[f] = up[up[f]]; return f; }
        var corner = new Dictionary<(int, int, int), int>();
        foreach (int f in up.Keys.Order().ToList()) foreach (var c in level[f]) if (corner.TryGetValue(Key(c), out int o)) up[Root(f)] = Root(o); else corner[Key(c)] = f;
        foreach (var g in up.Keys.ToList().GroupBy(Root)) if (g.All(f => rock(f) && over(f) > -30)) gone.UnionWith(g);
        return gone;
    }

    /// <summary>A thing seen from round it: which of its faces show their backs, and how much of what shows is backs.</summary>
    private static (bool[] Both, double Share) Round(IReadOnlyList<(Vector3f[] Corners, bool TwoSided, bool Reversed)> faces)
    {
        var sights = new Sights(faces); var seen = new int[faces.Count]; int shown = 0, back = 0;
        double r = 0, low = double.MaxValue, high = double.MinValue, mx = faces.Average(f => f.Corners.Average(c => (double)c.X)), my = faces.Average(f => f.Corners.Average(c => (double)c.Y));
        foreach (var f in faces) foreach (var c in f.Corners) { r = Math.Max(r, Math.Sqrt((c.X - mx) * (c.X - mx) + (c.Y - my) * (c.Y - my))); low = Math.Min(low, c.Z); high = Math.Max(high, c.Z); }
        for (int t = 0; t < 8; t++)
        {
            double dx = Math.Cos(t * Math.PI / 4 + 0.2), dy = Math.Sin(t * Math.PI / 4 + 0.2), d = r + Math.Max(260, 0.9 * (high - low));
            sights.Look(new((float)(mx + d * dx), (float)(my + d * dy), (float)(low + 150)), -dx, -dy, true);
            foreach (int f in sights.Shown) if (f != 0) { shown++; if (f < 0) { back++; seen[-f - 1]++; } }
        }
        return ([.. seen.Select(s => s >= 2)], back / (double)Math.Max(1, shown));
    }

    /// <summary>More of what shows of a piece than this is backs: it is a wall or a tower seen from inside, and is left out.</summary>
    private const double InsideOut = 0.45;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneryLibrary, SceneryLibrary> Wholes = [];
    /// <summary>The library with every piece whole from all round (its levels show many from one side only).</summary>
    public static SceneryLibrary Whole(SceneryLibrary library) => Wholes.GetValue(library, l => l.WithPieces([.. l.Pieces.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(p =>
    {
        if (p.Kind is SceneryKind.Tree or SceneryKind.Pine or SceneryKind.Bush || p.Faces.Count == 0) return p;
        var (both, share) = Round([.. p.Faces.Select(f => (f.Corners, f.TwoSided, f.FrontReversed))]);
        return share > InsideOut ? p with { Reviewed = false } : both.Contains(true) ? p with { Faces = [.. p.Faces.Select((f, k) => both[k] ? f with { TwoSided = true } : f)] } : p;
    })]));

    /// <summary>The look's own things, whole likewise.</summary>
    public static List<LevelProp> Whole(IEnumerable<LevelProp> props)
    {
        var to = new List<LevelProp>();
        foreach (var p in props)
        {
            var (both, share) = Round([.. p.Faces.Select(f => (f.Corners, f.TwoSided, f.Flip))]);
            if (share <= InsideOut) to.Add(both.Contains(true) ? p with { Faces = [.. p.Faces.Select((f, k) => both[k] ? f with { TwoSided = true } : f)] } : p);
        }
        return to;
    }
}
