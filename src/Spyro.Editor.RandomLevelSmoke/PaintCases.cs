using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Random levels painted, lit and dressed as the games' own are (2026-12-21, <see cref="LevelPaint"/>,
/// <see cref="WallDress"/>), checked without the discs: the light changes in hue as well as brightness and never draws a wall
/// near-black; water takes a strange sky's hue; where two textures meet their corners meet in colour; a face is drawn up close
/// in its own corners' colours; walls are built of the look's lips, bands and feet, the way up its level draws them; the floors
/// Spyro plays on are the very same as without all this; the same seed makes the same level.</summary>
internal static class PaintCases
{
    private static readonly (string Look, LevelStyle Style, long Seed)[] Levels =
        [("artisans", LevelStyle.Valley, 101), ("stonehill", LevelStyle.Castle, 103), ("drycanyon", LevelStyle.Canyon, 102), ("icecavern", LevelStyle.Mountain, 104), ("twilightharbor", LevelStyle.Coast, 105)];

    private static double Light(ColorRgba c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
    private static ColorRgba Drawn(ColorRgba shade, ColorRgba texture) => new((byte)Math.Min(255, shade.R * texture.R / 128), (byte)Math.Min(255, shade.G * texture.G / 128), (byte)Math.Min(255, shade.B * texture.B / 128));
    private static double Apart(ColorRgba a, ColorRgba b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    /// <summary>A level's three-cornered rock faces on banks and cliffs, and how many of them lay their picture another way than
    /// the most level of their edges asks (by texture: a picture's level lines run along one and the same edge of its
    /// triangles).</summary>
    internal static (int Askew, int All) Layers(RandomLevelResult r)
    {
        var by = new Dictionary<string, (int First, int Second, int Third)>();
        for (int k = 0; k < Math.Min(r.Faces.Count, r.Scene.Surfaces.Count); k++)
        {
            var s = r.Scene.Surfaces[k]; var v = s.Vertices;
            if (v.Length != 3 || s.Kind != null || s.Group != null || !TextureNature.IsRockJob(r.Faces[k].Role) || k >= r.FaceTextures.Count || r.FaceTextures[k].Texture is not { } picture) continue;
            var n = LevelPaint.Normal(v); double l = Math.Sqrt((double)n.X * n.X + (double)n.Y * n.Y + (double)n.Z * n.Z);
            if (l < 1 || Math.Abs(n.Z) / l > 0.9) continue;
            double Tilt(int i) { var a = v[i]; var b = v[(i + 1) % 3]; double x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z; return Math.Abs(z) / Math.Max(1, Math.Sqrt(x * x + y * y + z * z)); }
            double[] t = [Tilt(0), Tilt(1), Tilt(2)]; var least = t.Order().ToArray();
            if (least[1] - least[0] < 0.1) continue; // (two edges as level: either will do)
            var was = by.GetValueOrDefault(picture); int e = Array.IndexOf(t, least[0]);
            by[picture] = (was.First + (e == 0 ? 1 : 0), was.Second + (e == 1 ? 1 : 0), was.Third + (e == 2 ? 1 : 0));
        }
        return (by.Values.Sum(b => b.First + b.Second + b.Third - Math.Max(b.First, b.Second)), by.Values.Sum(b => b.First + b.Second + b.Third));
    }

    /// <summary>The upright sides of a level's walls, and how many have a corner of another wall in the middle: the console
    /// leaves a dotted line along such a side.</summary>
    internal static (int Split, int All) Joints(RandomLevelResult r)
    {
        int n = Math.Min(r.Faces.Count, Math.Min(r.PlayFloor.Count, r.Scene.Surfaces.Count)); var heights = new Dictionary<(int, int), HashSet<int>>(); var sides = new HashSet<(int, int, int, int)>();
        for (int k = 0; k < n; k++)
        {
            if (!r.Faces[k].Wall || r.Faces[k].Zone == "scenery") continue;
            var v = r.Scene.Surfaces[k].Vertices;
            for (int i = 0; i < v.Length; i++)
            {
                var (a, b) = (v[i], v[(i + 1) % v.Length]); int x = (int)Math.Round(a.X), y = (int)Math.Round(a.Y);
                if (!heights.TryGetValue((x, y), out var of)) heights[(x, y)] = of = []; of.Add((int)Math.Round(a.Z));
                if (x == (int)Math.Round(b.X) && y == (int)Math.Round(b.Y)) sides.Add((x, y, (int)Math.Round(Math.Min(a.Z, b.Z)), (int)Math.Round(Math.Max(a.Z, b.Z))));
            }
        }
        return (sides.Count(s => heights[(s.Item1, s.Item2)].Any(z => z > s.Item3 + 3 && z < s.Item4 - 3)), sides.Count);
    }

    /// <summary>Whether a place lies behind the face of a wall that leans back (the wall is above it, its front turned up).</summary>
    internal static Func<double, double, double, bool> Leaning(RandomLevelResult r)
    {
        const int Cell = 200; int n = Math.Min(r.Faces.Count, r.Scene.Surfaces.Count); var tris = new Dictionary<(int, int), List<Vector3f[]>>();
        for (int k = 0; k < n; k++)
        {
            if (!r.Faces[k].Wall || r.Faces[k].Zone == "scenery") continue;
            var v = r.Scene.Surfaces[k].Vertices;
            for (int i = 2; i < v.Length; i++)
            {
                if (((double)v[i - 1].X - v[0].X) * ((double)v[i].Y - v[0].Y) - ((double)v[i - 1].Y - v[0].Y) * ((double)v[i].X - v[0].X) < 1) continue; // (upright, or hanging over)
                for (int x = (int)Math.Floor(v.Min(q => q.X) / Cell); x <= (int)Math.Floor(v.Max(q => q.X) / Cell); x++)
                    for (int y = (int)Math.Floor(v.Min(q => q.Y) / Cell); y <= (int)Math.Floor(v.Max(q => q.Y) / Cell); y++)
                    { if (!tris.TryGetValue((x, y), out var of)) tris[(x, y)] = of = []; of.Add([v[0], v[i - 1], v[i]]); }
            }
        }
        return (x, y, z) =>
        {
            foreach (var t in tris.GetValueOrDefault(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell))) ?? [])
            {
                double d = ((double)t[1].Y - t[2].Y) * ((double)t[0].X - t[2].X) + ((double)t[2].X - t[1].X) * ((double)t[0].Y - t[2].Y); if (Math.Abs(d) < 1) continue;
                double a = ((t[1].Y - t[2].Y) * (x - t[2].X) + (t[2].X - t[1].X) * (y - t[2].Y)) / d, b = ((t[2].Y - t[0].Y) * (x - t[2].X) + (t[0].X - t[2].X) * (y - t[2].Y)) / d, c = 1 - a - b;
                if (a >= 0 && b >= 0 && c >= 0 && a * t[0].Z + b * t[1].Z + c * t[2].Z > z - 12) return true;
            }
            return false;
        };
    }

    /// <summary>The feet of a level's rock walls that stand on its floor, and how many have floor behind them as well.</summary>
    internal static (int Apart, int All) Feet(RandomLevelResult r)
    {
        static (int, int, int) K(Vector3f v) => ((int)Math.Round(v.X), (int)Math.Round(v.Y), (int)Math.Round(v.Z));
        int n = Math.Min(r.Faces.Count, Math.Min(r.PlayFloor.Count, r.Scene.Surfaces.Count)); var corners = new HashSet<(int, int, int)>(); var tris = new Dictionary<(int, int), List<Vector3f[]>>(); const int Cell = 200;
        bool Rock(int k) => r.Faces[k].Wall && r.Faces[k].Zone != "scenery" && (r.Faces[k].Role == SurfaceRole.Cliff || WallDress.IsBand(r.Faces[k].Role) && WallDress.BodyOf(r.Faces[k].Role) == SurfaceRole.Cliff);
        var above = new HashSet<((int, int, int), (int, int, int))>();
        for (int k = 0; k < n; k++)
        {
            var v = r.Scene.Surfaces[k].Vertices;
            if (Rock(k)) { for (int i = 0; i < v.Length; i++) above.Add((K(v[i]), K(v[(i + 1) % v.Length]))); continue; }
            if (!r.PlayFloor[k]) continue;
            foreach (var c in v) corners.Add(K(c));
            for (int i = 2; i < v.Length; i++)
                for (int x = (int)Math.Floor(v.Min(q => q.X) / Cell); x <= (int)Math.Floor(v.Max(q => q.X) / Cell); x++)
                    for (int y = (int)Math.Floor(v.Min(q => q.Y) / Cell); y <= (int)Math.Floor(v.Max(q => q.Y) / Cell); y++)
                    { if (!tris.TryGetValue((x, y), out var of)) tris[(x, y)] = of = []; of.Add([v[0], v[i - 1], v[i]]); }
        }
        // How far behind a foot the floor still lies (at the foot's height).
        bool Behind(double x, double y, double z)
        {
            foreach (var t in tris.GetValueOrDefault(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell))) ?? [])
            {
                double d = ((double)t[1].Y - t[2].Y) * ((double)t[0].X - t[2].X) + ((double)t[2].X - t[1].X) * ((double)t[0].Y - t[2].Y); if (Math.Abs(d) < 1) continue;
                double a = ((t[1].Y - t[2].Y) * (x - t[2].X) + (t[2].X - t[1].X) * (y - t[2].Y)) / d, b = ((t[2].Y - t[0].Y) * (x - t[2].X) + (t[0].X - t[2].X) * (y - t[2].Y)) / d, c = 1 - a - b;
                if (a >= 0 && b >= 0 && c >= 0 && Math.Abs(a * t[0].Z + b * t[1].Z + c * t[2].Z - z) < 30) return true;
            }
            return false;
        }
        int apart = 0, all = 0;
        for (int k = 0; k < n; k++)
        {
            if (!Rock(k)) continue;
            var v = r.Scene.Surfaces[k].Vertices; int low = Enumerable.Range(0, v.Length).MinBy(i => v[i].Z + v[(i + 1) % v.Length].Z); Vector3f a = v[low], b = v[(low + 1) % v.Length];
            double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy); if (l < 40 || above.Contains((K(b), K(a)))) continue;
            double mx = (a.X + b.X) / 2, my = (a.Y + b.Y) / 2, mz = (a.Z + b.Z) / 2, nx = dy / l, ny = -dx / l;
            bool left = Behind(mx + 8 * nx, my + 8 * ny, mz), right = Behind(mx - 8 * nx, my - 8 * ny, mz); if (!left && !right) continue;
            all++; if (left && right) apart++;
        }
        return (apart, all);
    }

    /// <summary>The line along which grass meets rock on a level's natural slopes: its corners, and how many turn back on
    /// themselves (under 80 degrees), as a border that goes from triangle to triangle does.</summary>
    internal static (int Sharp, int All) Teeth(RandomLevelResult r)
    {
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        var edges = new Dictionary<((int, int, int), (int, int, int)), List<bool>>();
        for (int k = 0; k < r.Faces.Count; k++)
        {
            var p = r.Faces[k]; if (k >= r.Scene.Surfaces.Count || k >= r.FaceTextures.Count) break;
            var corners = r.Scene.Surfaces[k].Vertices;
            if (p.Wall || !r.FaceTextures[k].Natural || p.Group != null || k < r.PlayFloor.Count && r.PlayFloor[k] || p.Role is not (SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Cliff or SurfaceRole.CliffTop)) continue;
            for (int c = 0; c < corners.Length; c++)
            {
                var a = Key(corners[c]); var b = Key(corners[(c + 1) % corners.Length]); var edge = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                (edges.TryGetValue(edge, out var l) ? l : edges[edge] = []).Add(p.Role is SurfaceRole.Ground or SurfaceRole.GroundAlt);
            }
        }
        var line = new Dictionary<(int X, int Y, int Z), List<(int X, int Y, int Z)>>();
        foreach (var ((a, b), sides) in edges)
        {
            if (sides.Count != 2 || sides[0] == sides[1]) continue;
            (line.TryGetValue(a, out var la) ? la : line[a] = []).Add(b); (line.TryGetValue(b, out var lb) ? lb : line[b] = []).Add(a);
        }
        int sharp = 0, all = 0;
        foreach (var (at, to) in line)
        {
            if (to.Count != 2) continue;
            double x1 = to[0].X - at.X, y1 = to[0].Y - at.Y, z1 = to[0].Z - at.Z, x2 = to[1].X - at.X, y2 = to[1].Y - at.Y, z2 = to[1].Z - at.Z;
            double cos = (x1 * x2 + y1 * y2 + z1 * z2) / Math.Max(1, Math.Sqrt((x1 * x1 + y1 * y1 + z1 * z1) * (x2 * x2 + y2 * y2 + z2 * z2)));
            all++; if (cos > 0.174) sharp++;
        }
        return (sharp, all);
    }

    /// <summary>Whether two sectors differ in nothing but their near faces' neighbours (words 2 and 3, their upper 24 bits less a
    /// triangle's two for its picture).</summary>
    private static bool OnlyNumbers(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        int faces = 28 + 4 * a[16] + 4 * a[17] + 8 * a[18] + 4 * a[20] + 8 * a[21], end = faces + 16 * a[22];
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i] && (i < faces || i >= end || (i - faces) % 16 is < 9 or 12)) return false;
        return true;
    }

    /// <summary>The sectors of a compiled Spyro the Dragon level's ground.</summary>
    private static IReadOnlyList<byte[]> Sectors(byte[] environment)
    {
        int count = BitConverter.ToInt32(environment, 4); int[] at = [.. Enumerable.Range(0, count).Select(i => BitConverter.ToInt32(environment, 8 + 4 * i) + 4), environment.Length];
        return [.. Enumerable.Range(0, count).Select(i => environment[at[i]..at[i + 1]])];
    }

    /// <summary>How long the edges are that only one face has, in a level's ground up close and in its simpler copy for afar: where
    /// two parts' copies no longer meet, both have such an edge, and the sky shows between them.</summary>
    /// <summary>The near faces by how much farther than they are the game takes them for when it paints (<see cref="FaceOrder"/>).</summary>
    private static int[] Orders(IReadOnlyList<byte[]> sectors)
    {
        var n = new int[8];
        foreach (var b in sectors)
            for (int i = 0, faces = 28 + 4 * (b[16] + b[17] + b[20]) + 8 * (b[18] + b[21]); i < b[22]; i++) n[BitConverter.ToUInt32(b, faces + 16 * i + 12) >> 3 & 7]++;
        return n;
    }

    private static (double Near, double Far) Loose(IReadOnlyList<byte[]> sectors)
    {
        var near = new Dictionary<((int, int, int), (int, int, int)), int>(); var far = new Dictionary<((int, int, int), (int, int, int)), int>();
        foreach (var b in sectors)
        {
            uint U(int at) => BitConverter.ToUInt32(b, at);
            int fv = b[16], fc = b[17], ff = b[18], v = b[20], c = b[21], f = b[22], x = (int)(U(8) >> 16), y = (int)(U(8) & 0xFFFF), z = (int)(U(12) >> 16);
            int hp = 28 + 4 * (fv + fc) + 8 * ff, faces = hp + 4 * v + 8 * c;
            (int, int, int) Corner(int table, uint k) { uint p = U(table + 4 * (int)k); return (x + (int)(p >> 21), y + (int)(p >> 10 & 0x7FF), z + (int)(p & 0x3FF)); }
            void Add(Dictionary<((int, int, int), (int, int, int)), int> to, (int, int, int)[] ring)
            {
                ring = [.. ring.Distinct()];
                for (int i = 0; i < ring.Length; i++) { var (p, q) = (ring[i], ring[(i + 1) % ring.Length]); var key = p.CompareTo(q) < 0 ? (p, q) : (q, p); to[key] = to.GetValueOrDefault(key) + 1; }
            }
            for (int i = 0; i < f; i++) { uint w = U(faces + 16 * i); Add(near, [Corner(hp, w >> 24), Corner(hp, w >> 16 & 255), Corner(hp, w >> 8 & 255), Corner(hp, w & 255)]); }
            for (int i = 0; i < ff; i++) { uint w = U(28 + 4 * (fv + fc) + 8 * i); Add(far, [Corner(28, w >> 14 & 63), Corner(28, w >> 8 & 63), Corner(28, w >> 20 & 63), Corner(28, w >> 26 & 63)]); }
        }
        static double Length(Dictionary<((int, int, int), (int, int, int)), int> of) => of.Where(e => e.Value == 1).Sum(e => { var (p, q) = e.Key; double a = p.Item1 - q.Item1, d = p.Item2 - q.Item2, g = p.Item3 - q.Item3; return Math.Sqrt(a * a + d * d + g * g); });
        return (Length(near), Length(far));
    }

    private static void StaysWhole(Action<bool, string> check)
    {
        // 0. The simpler copy of the ground for afar: a rolling floor in four parts, each three times too big for it. Every part gets
        // small enough, from its own corners; where two of them meet, both still have the same corners. (Each alone, they do not.)
        var hills = new TerrainNoise(new LevelRandom(9)); const int Side = 12; var quarters = new List<DistantGround.Part>();
        for (int q = 0; q < 4; q++)
        {
            int left = q % 2 * Side, low = q / 2 * Side; var points = new List<Vector3f>(); var quads = new List<int[]>();
            for (int j = 0; j <= Side; j++) for (int i = 0; i <= Side; i++) points.Add(new(100 * (left + i), 100 * (low + j), (float)Math.Round(300 + 160 * hills.At((left + i) * 0.21, (low + j) * 0.21))));
            for (int j = 0; j < Side; j++) for (int i = 0; i < Side; i++) { int a = j * (Side + 1) + i; quads.Add([a, a + 1, a + Side + 2, a + Side + 1]); }
            quarters.Add(new(points, [.. points.Select(p => (p.Z / 4, 90f, 60f))], quads, true));
        }
        var made = DistantGround.Merge(quarters, 64, 255);
        bool Small(DistantGround.Copy c) => c.Points.Count <= 64 && DistantGround.Words(c.Points.Count, c.Faces.Count) <= 255 && c.Faces.Count > 20;
        int Split((DistantGround.Copy? Copy, bool Fits)[] of) => new (int, int, Func<Vector3f, bool>)[] { (0, 1, p => p.X == 100 * Side), (2, 3, p => p.X == 100 * Side), (0, 2, p => p.Y == 100 * Side), (1, 3, p => p.Y == 100 * Side) }
            .Count(x => !of[x.Item1].Copy!.Points.Where(x.Item3).ToHashSet().SetEquals(of[x.Item2].Copy!.Points.Where(x.Item3)));
        check(made.All(m => m.Fits && m.Copy is { } c && Small(c)) && Split(made) == 0,
            $"paint: ground made simpler for afar stays whole: {made.Count(m => m.Copy is { } c && Small(c))} of 4 parts small enough, {4 - Split(made)} of 4 seams with the same corners on both sides");
        // A limit for all parts together holds too, corners that must stay stay, and no corner is one the ground did not have or lies
        // outside the box of a part that has it.
        int most = made.Sum(m => m.Copy!.Faces.Count) * 2 / 3; var still = quarters[0].Points.Where((_, i) => i % 40 == 5).ToList(); var there = quarters.SelectMany(q => q.Points).ToHashSet();
        var less = DistantGround.Merge(quarters, 64, 255, still, most);
        bool boxed = Enumerable.Range(0, 4).All(q => less[q].Copy!.Points.All(p => there.Contains(p) && p.X >= quarters[q].Points.Min(v => v.X) && p.X <= quarters[q].Points.Max(v => v.X) && p.Y >= quarters[q].Points.Min(v => v.Y)
            && p.Y <= quarters[q].Points.Max(v => v.Y) && p.Z >= quarters[q].Points.Min(v => v.Z) && p.Z <= quarters[q].Points.Max(v => v.Z)));
        check(less.Sum(m => m.Copy!.Faces.Count) <= most && Split(less) == 0 && still.All(less[0].Copy!.Points.Contains) && boxed,
            $"paint: all its parts together keep to one limit ({less.Sum(m => m.Copy!.Faces.Count)} of {most} faces), the corners that must stay stay ({still.Count(less[0].Copy!.Points.Contains)} of {still.Count}) and none leaves its part's box");
        // A tree's trunk stays a trunk: its open foot is folded last, or it would stand on its tip.
        Vector3f Post(float half, float z, int k) => new(300 + (k is 1 or 2 ? half : -half), 300 + (k >= 2 ? half : -half), z);
        List<Vector3f> post = [.. Enumerable.Range(0, 4).Select(k => Post(14, 500, k)), .. Enumerable.Range(0, 4).Select(k => Post(17, 760, k))]; var sides = new List<int[]> { new[] { 4, 5, 6 }, new[] { 4, 6, 7 } };
        for (int k = 0; k < 4; k++) { sides.Add([k, (k + 1) % 4, 4 + (k + 1) % 4]); sides.Add([k, 4 + (k + 1) % 4, 4 + k]); }
        int FootOf(int faces) => DistantGround.Merge([new(post, [.. post.Select(_ => (90f, 70f, 50f))], sides, true, faces)], 64, 255)[0].Copy!.Points.Count(p => p.Z == 500);
        double held = DistantGround.Closed; int foot3 = FootOf(6), foot1; DistantGround.Closed = 1; try { foot1 = FootOf(6); } finally { DistantGround.Closed = held; }
        check(foot3 >= 2 && foot1 < foot3, $"paint: a tree's trunk drawn simpler from afar keeps a foot to stand on ({foot3} corners; folded by size alone {foot1})");
        // The game's own ground stays as it was, byte for byte: faces added to one of its levels, and a level that brings its own distant copies.
        var big = quarters[0]; var ownColour = new ColorRgba(90, 90, 90); var stone = new AuthoredMaterial(10, 3);
        IReadOnlyList<byte[]> Added() => NativeAuthoredMeshRenderer.AddedSectors([.. big.Faces.Select(f => new NativeAuthoredMeshRenderer.AddedFace([.. f.Select(i => big.Points[i])], [.. f.Select(_ => ownColour)], [.. f.Select(_ => ownColour)], 3))], 7);
        var brings = SceneDocument.New("BRINGS ITS OWN") with
        {
            Spawn = new(600, 600, 900),
            Surfaces = [.. quarters.SelectMany((q, k) => q.Faces.Select((f, i) => new AuthoredSurface($"q{k}:{i}", [.. f.Select(c => q.Points[c])], ownColour, stone) { Sector = k }))],
            FarMeshes = [new(0, [big.Points[0], big.Points[Side], big.Points[^1], big.Points[^(Side + 1)]], [ownColour, ownColour, ownColour, ownColour], [new([0, 1, 2, 3], [0, 1, 2, 3])])],
        };
        byte[] Brings() => NativeAuthoredMeshRenderer.Compile(brings, [stone], []).Environment;
        var added = Added(); var bringing = Brings(); DistantGround.Off = true;
        try
        {
            check(added.Count > 0 && added.Any(b => b[18] < b[22]) && added.Zip(Added()).All(x => x.First.AsSpan().SequenceEqual(x.Second)) && bringing.AsSpan().SequenceEqual(Brings()),
                "paint: faces added to one of the game's own levels, and a level that brings its own distant copies, are written byte for byte as before");
        }
        finally { DistantGround.Off = false; }
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        StaysWhole(check);
        // 1. The light: a step of light and of hue for a corner, the same for the same place, darker in hollows, at the foot of
        // a wall and under a roof.
        var paint = new LevelPaint(new TerrainNoise(new LevelRandom(5)), 1.1);
        var up = new Vector3f(0, 0, 1); var spots = Enumerable.Range(0, 400).Select(k => new Vector3f(k % 20 * 170, k / 20 * 170, 500)).ToList();
        var open = spots.Select(p => paint.At(p, up)).ToList();
        check(open.All(v => v.Light is >= 0 and <= 1 && v.Hue is >= 0 and <= 1) && open.Max(v => v.Light) - open.Min(v => v.Light) > 0.5 && open.Max(v => v.Hue) - open.Min(v => v.Hue) > 0.5,
            $"paint: over a level the light goes from {open.Min(v => v.Light):0.00} to {open.Max(v => v.Light):0.00} and the hue from {open.Min(v => v.Hue):0.00} to {open.Max(v => v.Hue):0.00}");
        var again = new LevelPaint(new TerrainNoise(new LevelRandom(5)), 1.1);
        check(spots.Zip(open).All(x => again.At(x.First, up) == x.Second), "paint: the same place is always lit the same");
        check(spots.All(p => paint.At(p, up, new(Foot: true)).Light < paint.At(p, up).Light && paint.At(p, up, new(Roofed: true)).Light < paint.At(p, up).Light && paint.At(p, up, new(Hollow: 1)).Light < paint.At(p, up).Light),
            "paint: the floor at the foot of a wall, under a roof and in a hollow is darker than in the open");
        // 2. A texture drawn near-black is lifted, a light one is not.
        var plain = Enumerable.Repeat(new ColorRgba(128, 128, 128), 4).ToArray(); var black = new ColorRgba(20, 26, 22); var pale = new ColorRgba(150, 140, 120);
        double lifted = LevelPaint.Lift(plain, black).Average(s => Light(Drawn(s, black)));
        check(lifted > 1.4 * Light(black) && LevelPaint.Lift(plain, pale).SequenceEqual(plain) && LevelPaint.Lift(plain, null).SequenceEqual(plain),
            $"paint: a near-black rock (light {Light(black):0}) is drawn at {lifted:0}, a pale one as it is");
        // 3. Water under its sky.
        var water = new ColorRgba(30, 150, 190); var red = new ColorRgba(200, 70, 30); var blue = new ColorRgba(90, 150, 210);
        var evening = Drawn(LevelPaint.UnderSky(plain, water, red)[0], water); var day = Drawn(LevelPaint.UnderSky(plain, water, blue)[0], water);
        check(evening.R > day.R && evening.B < 0.75 * day.B && Light(evening) < Light(day) && Apart(day, Drawn(plain[0], water)) < 40,
            $"paint: bright water under a red sky is drawn {evening.R}, {evening.G}, {evening.B}, under a blue one {day.R}, {day.G}, {day.B}");
        ColorRgba haze = new(168, 180, 160); var marshWater = Drawn(LevelPaint.UnderSky(plain, water, haze, true)[0], water); var cyan = Drawn(LevelPaint.UnderSky(plain, water, haze)[0], water);
        string dull = string.Join(", ", LevelThemes.All.Where(t => t.MurkySky).Select(t => t.Key));
        check(marshWater.B < 1.35 * marshWater.G && marshWater.R > 0.45 * marshWater.G && Light(marshWater) < 0.8 * Light(water) && cyan.B > 1.2 * cyan.G && cyan.R < 0.45 * cyan.G && dull == "mistybog, treetops",
            $"paint: water under a bog's hazy sky is a dull {marshWater.R}, {marshWater.G}, {marshWater.B}, not a bright {cyan.R}, {cyan.G}, {cyan.B} (such skies: {dull})");
        // A liquid painted past the brightest the games draw in two channels is one flat colour: its waves come back, in its hue.
        var loud = new ColorRgba(8, 232, 244); var seaBlue = new ColorRgba(60, 180, 200); var night = new ColorRgba(48, 48, 56); var deep = new ColorRgba(38, 92, 165);
        var calmed = Drawn(LevelPaint.Waves([loud], seaBlue, true)[0], seaBlue); var pond = Drawn(LevelPaint.Waves([night], deep, true)[0], deep); var tar = LevelPaint.Waves([night], deep, false)[0];
        check(calmed.G is > 160 and <= 171 && calmed.B <= 205 && calmed.B > calmed.G && calmed.R < 6 && pond.B is > 108 and <= 118 && pond.B > pond.G && tar == night && LevelPaint.Waves(plain, water, true).SequenceEqual(plain),
            $"paint: water too bright to show its waves is drawn {calmed.R}, {calmed.G}, {calmed.B}, a nearly black pond {pond.R}, {pond.G}, {pond.B}; tar and plain water as they are");
        // Clear water far away has the colour it shows up close: half its own, half that of the bed under it.
        var wetStone = new AuthoredMaterial(10, 27); var sand = new AuthoredMaterial(10, 40); var pool = new ColorRgba(40, 168, 196); var bedColour = new ColorRgba(150, 130, 90);
        AuthoredSurface Sheet(string id, float z, AuthoredMaterial m, ColorRgba c, AuthoredSurfaceKind? kind) => new(id, [new(0, 0, z), new(400, 0, z), new(400, 400, z), new(0, 400, z)], c, m, [c, c, c, c], [c, c, c, c]) { Kind = kind, DistantColors = [c, c, c, c] };
        List<AuthoredSurface> lake = [Sheet("water", 500, wetStone, pool, AuthoredSurfaceKind.SwimWater), Sheet("bed", 300, sand, bedColour, null)]; var middle = new ColorRgba(128, 128, 128);
        ColorRgba Seen(bool solid) { Spyro.Editor.Core.Exporting.NativeSwimming.SolidFar = solid; try { return Spyro.Editor.Core.Exporting.NativeSwimming.ClearWater(lake, lake, _ => middle)[0].DistantColors![0]; } finally { Spyro.Editor.Core.Exporting.NativeSwimming.SolidFar = false; } }
        var bedSeen = Spyro.Editor.Core.Exporting.NativeSwimming.TintedOver(bedColour, middle, 200); var half = new ColorRgba((byte)((pool.R + bedSeen.R) / 2), (byte)((pool.G + bedSeen.G) / 2), (byte)((pool.B + bedSeen.B) / 2));
        check(Apart(Seen(false), half) < 4 && Seen(true) == pool && Apart(pool, half) > 25, $"paint: clear water far away is drawn as it shows up close ({Seen(false).R}, {Seen(false).G}, {Seen(false).B}), not in its own colour alone ({pool.R}, {pool.G}, {pool.B})");
        // 4. Two textures side by side: their shared corners meet in colour, the others stay.
        Vector3f[] left = [new(0, 0, 0), new(100, 0, 0), new(100, 100, 0), new(0, 100, 0)], right = [new(100, 0, 0), new(200, 0, 0), new(200, 100, 0), new(100, 100, 0)];
        var grass = new ColorRgba(40, 140, 40); var earth = new ColorRgba(140, 90, 60); var meeting = new LevelPaint.Meeting();
        meeting.Add(left, plain, grass, "grass", 'g'); meeting.Add(right, plain, earth, "earth", 'g');
        var l = meeting.Blend(left, plain, grass, "grass", 'g'); var r = meeting.Blend(right, plain, earth, "earth", 'g');
        check(l[0] == plain[0] && l[3] == plain[3] && r[1] == plain[1] && r[2] == plain[2] && Apart(Drawn(l[1], grass), Drawn(r[0], earth)) < 0.35 * Apart(grass, earth),
            $"paint: grass and earth {Apart(grass, earth):0} apart are {Apart(Drawn(l[1], grass), Drawn(r[0], earth)):0} apart where they meet");
        var alone = new LevelPaint.Meeting(); alone.Add(left, plain, grass, "grass", 'g'); alone.Add(right, plain, grass, "grass", 'g'); alone.Add(left, plain, earth, "earth", 'c');
        check(alone.Blend(left, plain, grass, "grass", 'g').SequenceEqual(plain), "paint: ground of one texture keeps its light, and a cliff over it takes no part");
        // Rock of one level has one paint at a corner, whatever its pictures (as in the games). The old way, a foot of cliffs (half
        // grass) made to draw like the rock above on average, turned it pink on warm rock and teal on grey.
        var footOf = new ColorRgba(100, 85, 66); ColorRgba[] warm = [.. Enumerable.Repeat(new ColorRgba(80, 72, 78), 4)], cold = [.. Enumerable.Repeat(new ColorRgba(64, 70, 72), 4)]; var stoneOf = new ColorRgba(74, 80, 92);
        (ColorRgba[] Foot, ColorRgba[] Rock) Met(ColorRgba[] paint, string level)
        {
            var m = new LevelPaint.Meeting(); m.Add(left, paint, footOf, "foot", 'c', "one"); m.Add(right, paint, stoneOf, "rock", 'c', level);
            return (m.Blend(left, paint, footOf, "foot", 'c'), m.Blend(right, paint, stoneOf, "rock", 'c'));
        }
        var (warmFoot, warmRock) = Met(warm, "one"); var (coldFoot, coldRock) = Met(cold, "one"); var (otherFoot, otherRock) = Met(cold, "other");
        LevelPaint.Meeting.InDrawn = true; ColorRgba[] oldFoot; try { oldFoot = Met(cold, "one").Foot; } finally { LevelPaint.Meeting.InDrawn = false; }
        check(warmFoot[1] == warmRock[0] && warmFoot.SequenceEqual(warm) && coldFoot[1] == coldRock[0] && coldFoot.SequenceEqual(cold) && oldFoot[1].B > oldFoot[1].R + 14 && otherFoot[1] != otherRock[0],
            $"paint: two pictures of one level's rock have one paint where they meet ({coldFoot[1].R}, {coldFoot[1].G}, {coldFoot[1].B}; before, the foot of grey rock took {oldFoot[1].R}, {oldFoot[1].G}, {oldFoot[1].B})");
        // 5. Which way up a picture lies on a wall, and turning it.
        Vector3f[] wall = [new(100, 0, 90), new(0, 0, 90), new(0, 0, 0), new(100, 0, 0)];
        check(Enumerable.Range(0, 4).All(turn => { int by = WallDress.Shift(wall, turn); Vector3f[] q = [.. Enumerable.Range(0, 4).Select(k => wall[(k + by) & 3])]; return WallBands.Turn(q) == turn; }),
            "paint: a wall's picture is turned the way up its level draws it, from any way up");
        // (A triangle's level lines run along its second corner to its third, its first above them; on its side, along the first two.)
        Vector3f[] leaf = [new(0, 0, 80), new(10, 0, 4), new(100, 0, 0)], hung = [new(0, 0, 80), new(40, 0, 0), new(100, 0, 78)];
        Vector3f[] From(Vector3f[] c, int k) => [c[k], c[(k + 1) % 3], c[(k + 2) % 3]];
        Vector3f[] Turned(Vector3f[] c, int turn) => From(c, WallDress.Shift(c, turn));
        check(Enumerable.Range(0, 3).All(k => Turned(From(leaf, k), 0).SequenceEqual(leaf) && Turned(From(leaf, k), 1).SequenceEqual(From(leaf, 1)) && Turned(From(hung, k), 0).SequenceEqual(From(hung, 1))),
            "paint: a triangle of rock has its picture's layers along its most level edge, from any corner");
        var bands = Enum.GetValues<SurfaceRole>().Where(WallDress.IsBand).ToList();
        check(bands.Count == 6 && bands.All(b => WallDress.BodyOf(b) is SurfaceRole.Cliff or SurfaceRole.Brick) && LevelThemes.All.Count(t => WallDress.BandsOf(t.Key).Count > 0) >= 15,
            $"paint: lips, bands and feet of cliffs and of built walls; {LevelThemes.All.Count(t => WallDress.BandsOf(t.Key).Count > 0)} of Spyro the Dragon's looks have some");

        // 6. More than one ground, on every look; green hills only where the look's own level has them; no lamp's glow on a path.
        var bare = LevelThemes.All.Select(t => GroundDress.Put(t, null)).Where(t => GroundDress.Patches(t).Count == 0).Select(t => t.Key).ToList();
        check(bare.Count == 0 && LevelThemes.All.Count(t => GroundDress.Patches(t).Count == 0) >= 1, $"paint: every look of Spyro the Dragon has a second ground, its own or one painted in its ground's colours (without: {string.Join(", ", bare.DefaultIfEmpty("none"))})");
        var glow = LevelPaint.Calm([new(90, 90, 200), new(120, 120, 120), new(200, 90, 90)], new(120, 120, 120));
        check(glow[1] == new ColorRgba(120, 120, 120) && glow.All(c => Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) < 48), $"paint: a blue and a red lamp's glow is taken off a path ({string.Join("; ", glow.Select(c => $"{c.R},{c.G},{c.B}"))})");
        double[] least = [.. LevelThemes.All.Select(t => LevelPaint.LeastOn(t.Textures[SurfaceRole.Ground]))];
        check(least.All(v => v is >= LevelPaint.LeastLight and <= 84) && least.Max() > least.Min(), $"paint: rock standing on a look's ground is drawn at a light of {least.Min():0} to {least.Max():0} or more, by the ground");
        List<TerrainPiece> Hill(double rise) => [.. Enumerable.Range(0, 64).Select(k => { float x = k % 8 * 100, y = k / 8 * 100, z = (float)(rise * 100); return new TerrainPiece([new(x, y, y / 100 * z), new(x + 100, y, y / 100 * z), new(x + 100, y + 100, (y / 100 + 1) * z), new(x, y + 100, (y / 100 + 1) * z)], SurfaceRole.Cliff, [0.5, 0.5, 0.5, 0.5], null, 0, false) { Natural = true }; })];
        int Green(string look, double rise) { var hill = Hill(rise); GroundDress.Slopes(hill, GroundDress.Put(LevelThemes.Find(look)!, null), new TerrainNoise(new LevelRandom(5))); return (int)Math.Round(100.0 * hill.Count(p => p.Role is SurfaceRole.Ground or SurfaceRole.GroundAlt) / hill.Count); }
        check(Green("artisans", 0.8) == 100 && Green("artisans", 3.5) == 0 && Green("magiccrafters", 0.8) == 0,
            $"paint: Artisans' gentle hills are grass ({Green("artisans", 0.8)} % of the faces), its steep ones rock ({Green("artisans", 3.5)} %), Magic Crafters' rock ({Green("magiccrafters", 0.8)} %)");
        check(SceneryPalette.PartOf(0.25, 0.8, false, true, true, false) == SurfaceRole.Roof && SceneryPalette.PartOf(0.05, 0.4, false, false, true, false) == SurfaceRole.Brick
            && SceneryPalette.PartOf(0.05, 0.4, false, true, true, false) == SurfaceRole.Brick && SceneryPalette.PartOf(0.05, 0.4, false, true, true, true) == null && SceneryPalette.PartOf(1, 0, false, false, true, true) == null,
            "paint: a house painted in the look's textures has a roof however steep its spire, brick walls, and timber only where the look has planks");
        // A step of 56 units: from above only its rim shows, so the rim is lit and the ground at its foot shaded.
        TerrainPiece Flat(float x, float z) => new([new(x, 0, z), new(x + 100, 0, z), new(x + 100, 100, z), new(x, 100, z)], SurfaceRole.Ground, [1, 1, 1, 1], null, 0, false);
        TerrainPiece[] level = [Flat(0, 0), Flat(100, 56)]; TerrainPiece riser = new([new(100, 100, 0), new(100, 0, 0), new(100, 0, 56), new(100, 100, 56)], SurfaceRole.Cliff, [1, 1, 1, 1], null, 0, true);
        double[] Lights(params TerrainPiece[] all) { var p = new LevelPaint(new TerrainNoise(new LevelRandom(5)), 1.1); p.Read(all); return [p.At(all[0], 0, false).Light, p.At(all[0], 1, false).Light, p.At(all[1], 0, false).Light, p.At(all[1], 1, false).Light]; }
        double[] levelLit = Lights(level), stepLit = Lights([.. level, riser]);
        check(stepLit[0] == levelLit[0] && stepLit[1] < levelLit[1] - 0.03 && stepLit[2] > levelLit[2] + 0.03 && stepLit[3] == levelLit[3], $"paint: a low step's rim is lit ({levelLit[2]:0.00} to {stepLit[2]:0.00}) and the ground at its foot shaded ({levelLit[1]:0.00} to {stepLit[1]:0.00})");
        // A lone scrap of one ground in another goes; a path through it, and a patch of some size, stay.
        var lawn = Hill(0).Select((p, k) => p with { Role = k / 8 == 2 ? SurfaceRole.Path : k == 45 ? SurfaceRole.GroundAlt : k is 48 or 49 or 50 or 56 or 57 or 58 ? SurfaceRole.GroundAlt : SurfaceRole.Ground }).ToList();
        int scraps = GroundDress.Scraps(lawn);
        check(scraps == 1 && lawn[45].Role == SurfaceRole.Ground && lawn.Count(p => p.Role == SurfaceRole.Path) == 8 && lawn.Count(p => p.Role == SurfaceRole.GroundAlt) == 6,
            "paint: a lone scrap of one ground in another is drawn as what lies round it; paths and patches stay");
        // No floor or wall near black (hue kept, still in steps); a path told from the ground beside it; grass green under a lamp.
        ColorRgba[] dim = [new(20, 24, 20), new(40, 48, 40), new(128, 128, 128)]; var turf = new ColorRgba(60, 130, 50); var opened = LevelPaint.Open(dim, turf, LevelPaint.DarkestFloor).Select(s => Light(Drawn(s, turf))).ToList();
        check(opened[0] > 0.72 * LevelPaint.DarkestFloor && opened[0] < opened[1] && opened[1] < opened[2] && LevelPaint.Open(dim, turf, LevelPaint.DarkestFloor)[2] == dim[2] && Light(Drawn(dim[0], turf)) < 20,
            $"paint: ground drawn at a light of {Light(Drawn(dim[0], turf)):0} and {Light(Drawn(dim[1], turf)):0} is opened to {opened[0]:0} and {opened[1]:0}, bright ground stays");
        ColorRgba soil = new(120, 88, 60), lane = new(126, 94, 66), slab = new(200, 190, 170); double was0 = TextureCoherence.DeltaE(lane, soil), now0 = TextureCoherence.DeltaE(Drawn(LevelPaint.Apart(plain, lane, soil)[0], lane), soil);
        check(was0 < 6 && now0 > 2 * was0 && now0 > 10 && LevelPaint.Apart(plain, slab, soil).SequenceEqual(plain), $"paint: a path nearly the ground's colour ({was0:0} apart) is drawn {now0:0} apart from it, a pale one stays");
        var lamp = Drawn(new(230, 96, 60), turf); var kept = Drawn(LevelPaint.Green([new(230, 96, 60)], turf)[0], turf);
        check(lamp.R > lamp.G && kept.G > kept.R && Math.Abs(Light(kept) - Light(lamp)) < 6 && LevelPaint.Green(plain, soil).SequenceEqual(plain), $"paint: grass under an orange lamp is drawn {kept.R}, {kept.G}, {kept.B}, not {lamp.R}, {lamp.G}, {lamp.B}; bare earth keeps its light");
        // Each look has the water and the ooze of its own level or its neighbours', and all are liquids.
        var wet = LevelThemes.All.Select(t => t.Textures[SurfaceRole.Water]).ToList(); var ooze = LevelThemes.All.Select(t => t.Textures[SurfaceRole.Goo]).ToList();
        check(wet.All(t => TextureNature.IsLiquid(t, SurfaceRole.Water)) && ooze.All(t => TextureNature.IsLiquid(t, SurfaceRole.Goo)) && wet.Select(t => (t.Level, t.Id)).Distinct().Count() >= 8 && ooze.Select(t => (t.Level, t.Id)).Distinct().Count() >= 4,
            $"paint: Spyro the Dragon's looks have {wet.Select(t => (t.Level, t.Id)).Distinct().Count()} waters and {ooze.Select(t => (t.Level, t.Id)).Distinct().Count()} oozes of their own, all of them liquids (one of each before)");
        // A repainted building keeps a foot and a lip on its walls, the right way up.
        int brick = -1 - (int)SurfaceRole.Brick, roof = -1 - (int)SurfaceRole.Roof; ColorRgba[] four = [new(90, 90, 90), new(100, 100, 100), new(110, 110, 110), new(120, 120, 120)];
        SceneryFace Side(float low, float high, int picture) => new([new(0, 0, low), new(100, 0, low), new(100, 0, high), new(0, 0, high)], picture, four, false, false, true);
        List<SceneryFace> house = [Side(0, 100, brick), Side(100, 200, brick), Side(200, 300, brick), Side(300, 380, roof)]; var bare2 = house.ToList();
        SceneryPalette.Trim(house, true, true); SceneryPalette.Trim(bare2, false, false);
        check(house[0].Picture == -1 - (int)SurfaceRole.BrickFoot && house[1].Picture == brick && house[2].Picture == -1 - (int)SurfaceRole.BrickLip && house[3].Picture == roof && new[] { house[0], house[2] }.All(f => f.Corners[0].Z == f.Corners[1].Z && f.Corners[0].Z > f.Corners[2].Z && f.Paint[2] == four[(Array.IndexOf(four, f.Paint[0]) + 2) % 4])
            && bare2.SequenceEqual([Side(0, 100, brick), Side(100, 200, brick), Side(200, 300, brick), Side(300, 380, roof)], EqualityComparer<SceneryFace>.Create((x, y) => x!.Picture == y!.Picture && x.Corners.SequenceEqual(y.Corners))),
            "paint: a house painted in the look's textures has the look's foot at the ground and its lip under the eaves; without such trims its walls stay plain");
        var fountain = LevelCuts.Table.Single(c => c.Name == "the fountain square"); var ring = Enumerable.Range(0, fountain.Outline.Length / 2).Select(k => (X: fountain.Outline[2 * k], Y: fountain.Outline[2 * k + 1])).ToList();
        bool InRing(double x, double y) { bool inside = false; for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++) if (ring[i].Y > y != ring[j].Y > y && x < (ring[j].X - ring[i].X) * (y - ring[i].Y) / (ring[j].Y - ring[i].Y) + ring[i].X) inside = !inside; return inside; }
        check(fountain.Inner is { Length: >= 12 } inner && Enumerable.Range(0, inner.Length / 2).All(k => InRing(inner[2 * k], inner[2 * k + 1])), "paint: Town Square's fountain is cut inside the ring of lawn round it");
        // The floor between a cut and the made ground: a ring from a wide edge to a small one, in even triangles.
        (double X, double Y)[] Circle(int n, double r) => [.. Enumerable.Range(0, n).Select(k => (r * Math.Cos(2 * Math.PI * k / n), r * Math.Sin(2 * Math.PI * k / n)))];
        var wide = Circle(22, 700); var near = Circle(8, 330); var sewn = LevelCuts.Sew(wide, near)!; var laid = wide.Concat(near).ToList();
        var (even, halfway) = LevelCuts.Even(laid, sewn, 260);
        double Ground(IEnumerable<(int A, int B, int C)> tris) => tris.Sum(t => Twice(t) / 2);
        double Twice((int A, int B, int C) t) => (laid[t.B].X - laid[t.A].X) * (laid[t.C].Y - laid[t.A].Y) - (laid[t.B].Y - laid[t.A].Y) * (laid[t.C].X - laid[t.A].X);
        double Far(int a, int b) => (laid[a].X - laid[b].X) * (laid[a].X - laid[b].X) + (laid[a].Y - laid[b].Y) * (laid[a].Y - laid[b].Y);
        // (1: equal sides; 0: a line.)
        double Worst(IEnumerable<(int A, int B, int C)> tris) => tris.Min(t => 2 * Math.Sqrt(3) * Twice(t) / (Far(t.A, t.B) + Far(t.B, t.C) + Far(t.C, t.A)));
        check(Worst(even) > 0.45 && Worst(sewn) < 0.2 && Math.Abs(Ground(even) - Ground(sewn)) < 1 && even.All(t => Twice(t) > 0) && halfway.Count > 0 && laid.Count == 30 + halfway.Count,
            $"paint: the floor laid between a cut and the made ground has no slivers (its thinnest triangle {Worst(even):0.00} of an even one, {Worst(sewn):0.00} before), and covers the same ground");
        // The band under the horizon goes on from the look's own ground, not from a mix of all floors.
        AuthoredSurface Lawn(SurfaceRole job, float x, ColorRgba c) => new($"g{x}", [new(x, 0, 0), new(x + 100, 0, 0), new(x + 100, 100, 0), new(x, 100, 0)], c, null) { Job = job, DistantColors = [c, c, c, c] };
        AuthoredSurface[] garden = [Lawn(SurfaceRole.Ground, 0, new(80, 176, 64)), Lawn(SurfaceRole.Sand, 100, new(200, 130, 60)), Lawn(SurfaceRole.Paving, 200, new(110, 112, 100))];
        check(RandomLevelGenerator.GroundColour(garden, own: true) == garden[0].Color && RandomLevelGenerator.GroundColour(garden) is { } mixed && Apart(mixed, garden[0].Color) > 60 && RandomLevelGenerator.GroundColour(garden[1..], own: true) == RandomLevelGenerator.GroundColour(garden[1..]),
            "paint: under the horizon lies the look's own ground's colour, not a mix with its earth and paving; a level without any keeps the mix");
        // Ooze hurts: in the Artisans' looks, which have none of their own, it is drawn far from everything Spyro walks on there.
        ColorRgba Mean(ThemeTexture t) => Drawn(TextureCoherence.Mean(t.Shades ?? t.Ramp ?? [new(128, 128, 128)]), t.MeasuredAverage ?? t.Average ?? new(128, 128, 128));
        var pools = new[] { "artisans", "stonehill", "townsquare", "darkhollow", "treetops" }.Select(k => LevelThemes.Find(k)).OfType<LevelTheme>().Select(t => (t.Key, Least: new[] { SurfaceRole.Ground, SurfaceRole.GroundAlt, SurfaceRole.Path, SurfaceRole.Paving }
            .Select(r => t.Textures[r]).Min(x => Apart(Mean(t.Textures[SurfaceRole.Goo]), Mean(x))))).ToList();
        check(pools.Count >= 4 && pools.All(p => p.Least > 60), $"paint: a pool of ooze looks like no floor of the Artisans' looks ({string.Join(", ", pools.Select(p => $"{p.Key} {p.Least:0}"))} apart)");
        // A cavern's ice is, on the whole, as its own level paints it, though a made cavern has more hollows and roofs.
        ColorRgba Ice(bool unbalanced)
        {
            LevelPaint.Unbalanced = unbalanced;
            try
            {
                var cave = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 5, Style = LevelStyle.Caverns, Size = LevelSize.Small, Theme = "icecavern" }, catalog, compile: false);
                double r = 0, g = 0, b = 0, w = 0;
                foreach (var s in cave.Scene.Surfaces.Where(s => s.Job == SurfaceRole.Ground && s.Group == null && s.FarColors != null))
                { double a = SceneryCutter.Area(s.Vertices); r += a * s.FarColors!.Average(c => c.R); g += a * s.FarColors!.Average(c => c.G); b += a * s.FarColors!.Average(c => c.B); w += a; }
                return w <= 0 ? default : new((byte)(r / w), (byte)(g / w), (byte)(b / w));
            }
            finally { LevelPaint.Unbalanced = false; }
        }
        var iceOwn = TextureCoherence.Mean(LevelThemes.Find("icecavern")!.Textures[SurfaceRole.Ground].Shades!); var (iceNow, iceWas) = (Ice(false), Ice(true));
        check(Apart(iceNow, iceOwn) < 0.6 * Apart(iceWas, iceOwn) && Apart(iceNow, iceOwn) < 16, $"paint: a cavern's ice is painted {iceNow.R}, {iceNow.G}, {iceNow.B} on the whole, its own level's is {iceOwn.R}, {iceOwn.G}, {iceOwn.B} (before {iceWas.R}, {iceWas.G}, {iceWas.B})");
        // 7. Whole levels, with and without.
        RandomLevelResult Make(RandomLevelOptions o, bool off) { LevelPaint.Off = off; try { return RandomLevelGenerator.Generate(o, catalog, compile: false); } finally { LevelPaint.Off = false; } }
        static bool Floor(RandomLevelResult r, int k) => r.PlayFloor[k];
        double floors = 0, seconds = 0;
        (int Askew, int All) layers = default; (int Sharp, int All) teeth = default; (int Apart, int All) feet = default; (int Split, int All) joints = default; (int Shared, int Named) beside = default, alone0 = default; (int Now, int Moved) strays = default; (int Flat, int Ordered, int Under, int Other, int Wrong, bool Written, int Old, int Wet, int Dry) order = default; (double Near, double Far) whole = default; double apart = 0; bool onlyNumbers = false;
        int flat = 0, faces = 0, patched = 0, walked = 0; double before = 0, after = 0; bool same = true, twice = true; var dressed = new List<string>(); string moved = "";
        foreach (var (look, style, seed) in Levels)
        {
            var o = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Small, Theme = look };
            var now = Make(o, false); var old = Make(o, true); var second = Make(o, false);
            twice &= now.Scene.Surfaces.Count == second.Scene.Surfaces.Count && now.Scene.Surfaces.Zip(second.Scene.Surfaces).All(x => x.First.Vertices.SequenceEqual(x.Second.Vertices) && x.First.NearColors!.SequenceEqual(x.Second.NearColors!));
            for (int k = 0; k < now.Faces.Count && k < now.Scene.Surfaces.Count && k < now.PlayFloor.Count; k++)
            {
                if (!Floor(now, k) || now.Faces[k].Role is not (SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Dirt or SurfaceRole.Sand)) continue;
                var v = now.Scene.Surfaces[k].Vertices; double area = 0;
                for (int c = 1; c + 1 < v.Length; c++) area += Math.Abs((v[c].X - v[0].X) * (v[c + 1].Y - v[0].Y) - (v[c].Y - v[0].Y) * (v[c + 1].X - v[0].X)) / 2;
                floors += area; if (now.Faces[k].Role != SurfaceRole.Ground) seconds += area;
            }
            foreach (var s in now.Scene.Surfaces.Where(s => s.NearColors != null)) { faces++; if (s.FarColors == null || !s.FarColors.SequenceEqual(s.NearColors!)) flat++; }
            // Where Spyro walks from his start (the floor is cut into other faces along a patch's edge, but it is the same floor).
            Dictionary<(int, int), float> Walked(RandomLevelResult r)
            {
                var scene = r.Scene with { Surfaces = [.. Enumerable.Range(0, r.Scene.Surfaces.Count).Where(k => k < r.PlayFloor.Count && Floor(r, k)).Select(k => r.Scene.Surfaces[k])] };
                var grid = new LevelFill.FloorGrid(scene); var at = new Dictionary<(int, int), float>();
                foreach (var c in grid.Walk(scene.Spawn).Keys) { var p = grid.Point(c); at[((int)Math.Round(p.X), (int)Math.Round(p.Y))] = p.Z; }
                return at;
            }
            var a = Walked(old); var b = Walked(now);
            // (Under a wall that leans back is rock: the floor that ran on there was behind the wall Spyro sees and touches.)
            var rock = Leaning(now); int behind = a.Count(x => !b.ContainsKey(x.Key) && rock(x.Key.Item1, x.Key.Item2, x.Value));
            int lost = a.Keys.Count(k => !b.ContainsKey(k)) - behind, found = b.Keys.Count(k => !a.ContainsKey(k)), other = a.Count(x => b.TryGetValue(x.Key, out float z) && Math.Abs(z - x.Value) > 24);
            walked += a.Count;
            if (lost + found + other > 0.02 * a.Count) same = false;
            moved += $" {look} {a.Count}: {lost} lost, {behind} behind leaning walls, {found} new, {other} higher or lower;";
            same &= now.Scene.Spawn == old.Scene.Spawn && now.Report.Layout == old.Report.Layout;
            before += old.Scene.Surfaces.Count; after += now.Scene.Surfaces.Count;
            var t = Teeth(now); teeth = (teeth.Sharp + t.Sharp, teeth.All + t.All); var joint = Joints(now); joints = (joints.Split + joint.Split, joints.All + joint.All); var stands = Feet(now); feet = (feet.Apart + stands.Apart, feet.All + stands.All); var askew = Layers(now); layers = (layers.Askew + askew.Askew, layers.All + askew.All);
            if (look == "artisans")
            {
                // (Compiled as Create BIN compiles it: each near face names the face across each of its edges, for the game to close
                // the hair-thin gap where one of the two is cut into smaller pieces up close.)
                IReadOnlyList<byte[]> Compiled() => Sectors(NativeAuthoredMeshRenderer.Compile(now.Scene, [.. now.Scene.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct()], []).Environment);
                var with = Compiled(); beside = NativeFaceNeighbours.Count(with);
                // (And with one bit of each number changed: it then names another face, which the check must see.)
                var astray = with.Select(s => (byte[])s.Clone()).ToList(); foreach (var s in astray) for (int k = 0, at = 28 + 4 * s[16] + 4 * s[17] + 8 * s[18] + 4 * s[20] + 8 * s[21] + 15; k < s[22]; k++, at += 16) s[at] ^= 1;
                strays = (NativeFaceNeighbours.Strays(with), NativeFaceNeighbours.Strays(astray));
                NativeFaceNeighbours.Off = true; try { var without = Compiled(); alone0 = NativeFaceNeighbours.Count(without); onlyNumbers = with.Count == without.Count && with.Zip(without).All(x => OnlyNumbers(x.First, x.Second)); } finally { NativeFaceNeighbours.Off = false; }
            }
            if (look == "artisans")
            {
                // (Which face is painted over which: ground after what stands on it, as the games' levels say it.)
                IReadOnlyList<byte[]> Painted(SceneDocument s) => Sectors(NativeAuthoredMeshRenderer.Compile(s, [.. s.Surfaces.Select(f => f.Material).OfType<AuthoredMaterial>().Distinct()], []).Environment);
                var with = Orders(Painted(now.Scene)); var without = Orders(Painted(now.Scene with { Surfaces = [.. now.Scene.Surfaces.Select(f => f with { Order = 0 })] }));
                foreach (var f in now.Scene.Surfaces)
                {
                    var n = LevelPaint.Normal(f.Vertices); double rise = n.Z / Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z) * (f.FrontReversed ? -1 : 1);
                    bool land = f.Group == null && f.Kind == null && !(f.Job is { } job && TextureNature.IsLiquidJob(job));
                    if (land && rise > 0.9) { order.Flat++; if (f.Order > 0) order.Ordered++; if (f.Order > 1) order.Under++; }
                    else if (!land && f.Group == null && rise > 0.9) { order.Wet++; if (f.Order == 0) order.Dry++; }   // (water: never nearer than its bank)
                    else if (!land || rise < 0.35) { order.Other++; if (f.Order > 0) order.Wrong++; }
                }
                order.Written = with[1] > 0 && with[2] + with[3] > 0 && with.Sum() == without.Sum() && without[0] == without.Sum() && with[0] < without[0];
                order.Old = old.Scene.Surfaces.Count(f => f.Order != 0);
            }
            if (look is "artisans" or "drycanyon")
            {
                (double Near, double Far) Afar() => Loose(Sectors(NativeAuthoredMeshRenderer.Compile(now.Scene, [.. now.Scene.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct()], []).Environment));
                var one = Afar(); DistantGround.Off = true; try { apart += Afar().Far; } finally { DistantGround.Off = false; }
                whole = (whole.Near + one.Near, whole.Far + one.Far);
            }
            int wallFaces = now.Faces.Count(f => WallDress.IsBand(f.Role)); if (wallFaces > 0) dressed.Add($"{look} {wallFaces}");
            Dictionary<string, SurfaceRole> Roles(RandomLevelResult r) => Enumerable.Range(0, Math.Min(r.Faces.Count, r.Scene.Surfaces.Count)).Where(k => k < r.PlayFloor.Count && Floor(r, k))
                .GroupBy(k => string.Join(";", r.Scene.Surfaces[k].Vertices)).ToDictionary(g => g.Key, g => r.Faces[g.First()].Role);
            var was = Roles(old); patched += Roles(now).Count(f => was.TryGetValue(f.Key, out var role) && role != f.Value);
        }
        check(faces > 0 && flat == 0, $"paint: every face is drawn up close in its corners' own colours, not one flat colour ({flat} of {faces} not)");
        check(same && walked > 1000, $"paint: Spyro walks the same floors at the same heights with and without it, from the same start in the same layout ({moved.Trim()})");
        check(twice, "paint: the same seed makes the same painted level");
        check(whole.Far <= 1.03 * whole.Near && apart > whole.Far, $"paint: the simpler ground drawn from afar has no more open edges than the ground itself ({whole.Far:N0} units beside {whole.Near:N0}; each part made simpler alone {apart:N0})");
        check(beside.Shared > 2000 && beside.Named >= 0.995 * beside.Shared && alone0.Named == 0 && onlyNumbers && strays.Now == 0 && strays.Moved > 0, $"paint: every near face names the face across each edge they share ({beside.Named} of {beside.Shared}; the old way {alone0.Named}) and none that isn't there ({strays.Now}; {strays.Moved} with the numbers changed on purpose), so no dashed lines show between them, and nothing else of the ground is written differently");
        check(order.Flat > 200 && order.Ordered == order.Flat && order.Under > 0 && order.Under < 0.5 * order.Flat && order.Wrong == 0 && order.Dry == 0 && order.Written && order.Old == 0,
            $"paint: flat ground is painted before what stands on it, as in the games' levels ({order.Ordered} of {order.Flat} flat faces, {order.Under} of them under a thing's foot; {order.Wrong} of {order.Other} walls and things; {order.Dry} of {order.Wet} faces of water not), so no floor covers a stone's or a tree's foot");
        check(teeth.All > 40 && teeth.Sharp < 0.08 * teeth.All, $"paint: grass and rock meet on the slopes in a smooth line, not in saw teeth ({teeth.Sharp} sharp corners of {teeth.All})");
        check(feet.All > 100 && feet.Apart < 0.03 * feet.All, $"paint: the floor ends at the foot of a leaning rock wall instead of running on behind it ({feet.Apart} of {feet.All} feet not), so the foot is a clean line and not stairs");
        check(joints.All > 300 && joints.Split < 0.01 * joints.All, $"paint: walls that meet in a corner have their rows at the same heights ({joints.Split} of {joints.All} sides have a neighbour's corner in the middle), so no dotted line shows between them");
        check(layers.All > 100 && layers.Askew < 0.03 * layers.All, $"paint: the layers of rock run level across its triangles, not in fans ({layers.Askew} of {layers.All} lie another way)");
        check(dressed.Count >= 4, $"paint: the levels' walls are dressed ({string.Join(", ", dressed)} faces of lips, bands and feet)");
        // Spyro the Dragon's levels hold two sets of corner colours: up close, and at the near distance with the texture's own
        // colour in it already. A look and a piece cut from a level take the first.
        ColorRgba[] close = [new(208, 186, 153), new(200, 180, 150), new(190, 170, 140), new(180, 160, 130)], distant = [new(82, 183, 85), new(80, 180, 83), new(76, 170, 80), new(72, 160, 76)];
        var geometry = new Spyro.Editor.Core.Scene.GeometryCandidate();
        geometry.Polygons.Add(new([new(0, 0), new(100, 0), new(100, 100), new(0, 100)], [0, 0, 0, 0], 40, 0, 0, "HP", new(0, 0, 0), nearColors: distant, farColors: close, nativeUntexturedSentinel: false, nativePrimitiveSemiTransparent: false, nativeTextureId: 40));
        geometry.Polygons.Add(new([new(0, 0), new(100, 0), new(100, 100)], [0, 0, 0], 40, 0, 1, "HP", new(0, 0, 0), nearColors: distant, farColors: close, cornerPointIndexes: [0, 0, 1, 2], nativeUntexturedSentinel: false, nativePrimitiveSemiTransparent: false, nativeTextureId: 40));
        var cut = LevelPropSource.FromGeometry("stonehill", geometry).Faces;
        check(cut.Count == 2 && cut[0].Near.SequenceEqual(close) && cut[1].Near.SequenceEqual(new[] { close[0], close[2], close[3] }), "paint: a face cut from one of Spyro the Dragon's levels keeps the colours it is lit with up close, not those for the near distance");
        int tinted = new[] { 16, 19, 24 }.Sum(t => LevelDna.Shades("stonehill", t)!.Count(s => s.G > 1.1 * s.R)) + LevelDna.Ramp("stonehill", 24)!.Count(s => s.G > 1.1 * s.R);
        check(tinted == 0, $"paint: Stone Hill's grey towers are lit warm and grey, not green ({tinted} green shades)");
        int bog = new[] { 7, 23, 27, 35, 38 }.SelectMany(t => LevelDna.Shades("mistybog", t)!).Distinct().Count();
        check(bog > 40, $"paint: Misty Bog's ground, rock and paving are lit in many shades, not in its one fog colour ({bog})");
        check(patched > 0 && seconds / Math.Max(1, floors) is > 0.15 and < 0.6, $"paint: the rooms' floors have patches of other grounds ({patched} faces, {100 * seconds / Math.Max(1, floors):0} % of the open ground)");
        check(after <= 1.15 * before, $"paint: the levels hold {after / before:0.00} times the faces they had");
    }
}
