using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Finds where Spyro can leave the ground: from every point he walks to, a step (or a hop over what is lower than he jumps)
/// to where nothing solid is under him at any depth.</summary>
internal static class PlacePits
{
    public readonly record struct Pit(double X, double Y, double Z, bool Hop);

    /// <param name="faces">Everything there is; only what is solid counts.</param>
    /// <param name="start">Where Spyro starts from.</param>
    /// <param name="walked">How many points he walks to.</param>
    public static List<Pit> Find(IEnumerable<CutFace> faces, Vector3f start, out int walked) => Find(faces, start, out walked, null);

    /// <param name="bare">Gets the points he walks to where no face is seen from above within a step of the floor: the sky shows through what he stands on.</param>
    public static List<Pit> Find(IEnumerable<CutFace> faces, Vector3f start, out int walked, List<Vector3f>? bare, List<Vector3f>? stands = null, List<Vector3f>? floor = null)
    {
        var every = faces as IReadOnlyList<CutFace> ?? [.. faces]; faces = every;
        walked = 0; var solid = faces.Where(f => f.Solid).ToList(); var pits = new List<Pit>(); if (solid.Count == 0) return pits;
        var find = new PlaceFinder(new() { Game = SceneryGame.SpyroTheDragon, Level = "", Name = "", Index = 0, Entry = 0, Faces = solid, UpSign = 1, Usable = _ => true, Pixels = _ => null }, rooms: false, floors: false);
        find.Floors(); var on = find.Walk(n => SceneryCutter.Up(solid[find.Nodes[n].Face].Corners, solid[find.Nodes[n].Face].FrontReversed) < PlaceWalk.WalkUp);
        int from = -1; double best = 300;
        for (int n = 0; n < on.Length; n++) if (on[n] != null) { var p = find.Pos(n); double d = Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y) + Math.Abs(p.Z - start.Z); if (d < best) { best = d; from = n; } }
        if (from < 0) return pits;
        var there = new bool[on.Length]; there[from] = true; var queue = new Queue<int>([from]);
        while (queue.TryDequeue(out int q)) foreach (int m in on[q]!) if (!there[m]) { there[m] = true; queue.Enqueue(m); }
        if (stands != null)
            for (int n = 0; n < on.Length; n++) if (there[n]) { var p = find.Pos(n); if (stands.All(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) + Math.Abs(q.Z - p.Z) > 300)) stands.Add(new((float)p.X, (float)p.Y, (float)p.Z)); }
        if (floor != null)
            for (int n = 0; n < on.Length; n++) if (there[n]) { var p = find.Pos(n); floor.Add(new((float)p.X, (float)p.Y, (float)p.Z)); }
        const int G = 256; var cells = new Dictionary<(int, int), List<(Vector3f A, Vector3f B, Vector3f C)>>();
        foreach (var f in solid) for (int t = 2; t < f.Corners.Length; t++)
        {
            var (a, b, c) = (f.Corners[0], f.Corners[t - 1], f.Corners[t]);
            for (int i = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / G); i <= (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / G); i++)
                for (int j = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / G); j <= (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / G); j++)
                { if (!cells.TryGetValue((i, j), out var l)) cells[(i, j)] = l = []; l.Add((a, b, c)); }
        }
        if (bare != null)
        {
            var tops = new Dictionary<(int, int), List<(Vector3f A, Vector3f B, Vector3f C)>>();
            foreach (var f in every) if (f.TwoSided || SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.02) for (int t = 2; t < f.Corners.Length; t++)
            {
                var (a, b, c) = (f.Corners[0], f.Corners[t - 1], f.Corners[t]);
                for (int i = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / G); i <= (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / G); i++)
                    for (int j = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / G); j <= (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / G); j++)
                    { if (!tops.TryGetValue((i, j), out var l)) tops[(i, j)] = l = []; l.Add((a, b, c)); }
            }
            for (int n = 0; n < on.Length; n++) if (there[n])
            {
                var p = find.Pos(n); double x = p.X + 0.37, y = p.Y + 0.29;
                if (!(tops.GetValueOrDefault(((int)Math.Floor(x / G), (int)Math.Floor(y / G))) ?? []).Any(t => Hits(t.A, t.B, t.C, x, y, p.Z + 40, 0, 0, -80))) bare.Add(new((float)p.X, (float)p.Y, (float)p.Z));
            }
        }
        List<(Vector3f A, Vector3f B, Vector3f C)> Of(double x, double y) => cells.GetValueOrDefault(((int)Math.Floor(x / G), (int)Math.Floor(y / G))) ?? [];
        bool Under(double x, double y, double z) { foreach (var (a, b, c) in Of(x, y)) if (Hits(a, b, c, x, y, z, 0, 0, -20000)) return true; return false; }
        bool Wall(double x, double y, double z, double dx, double dy)
        {
            foreach (var (a, b, c) in Of(x, y)) if (Hits(a, b, c, x, y, z, dx, dy, 0)) return true;
            foreach (var (a, b, c) in Of(x + dx, y + dy)) if (Hits(a, b, c, x, y, z, dx, dy, 0)) return true;
            return false;
        }
        for (int n = 0; n < on.Length; n++)
        {
            if (!there[n]) continue; walked++; var p = find.Pos(n);
            for (int k = 0; k < 8; k++)
            {
                double dx = 52 * Math.Cos(k * Math.PI / 4), dy = 52 * Math.Sin(k * Math.PI / 4);
                if (Under(p.X + dx, p.Y + dy, p.Z + 100)) continue;
                // (No wall at his body's height; or none from as high as he jumps.)
                bool step = !Wall(p.X, p.Y, p.Z + 30, dx, dy) && !Wall(p.X, p.Y, p.Z + 70, dx, dy);
                if (step || !Wall(p.X, p.Y, p.Z + 95, dx, dy) && !Wall(p.X, p.Y, p.Z + 140, dx, dy)) pits.Add(new(p.X + dx, p.Y + dy, p.Z, !step));
            }
        }
        return pits;
    }

    /// <summary>The spots, one within 130 of another being the same; the ones with the most ways off first.</summary>
    public static List<(Pit At, int Ways)> Spots(List<Pit> pits)
    {
        var told = new List<(Pit At, int Ways)>();
        foreach (var q in pits)
        {
            int k = told.FindIndex(t => Math.Abs(t.At.X - q.X) + Math.Abs(t.At.Y - q.Y) < 130);
            if (k < 0) told.Add((q, 1)); else told[k] = (told[k].At with { Hop = told[k].At.Hop && q.Hop }, told[k].Ways + 1);
        }
        return [.. told.OrderByDescending(t => t.Ways)];
    }

    /// <summary>Ground under every spot of a finished level Spyro can still leave its floor to: small pieces, a little under the floor
    /// beside them.</summary>
    /// <returns>How many pieces were laid, and the spots left beside a place.</returns>
    /// <param name="beside">Whether a point is near enough to a real place for the gap to be of its joining (a level's outer rim is not paved out into nothing).</param>
    public static (int Laid, List<Pit> Left) Mend(List<TerrainPiece> pieces, Vector3f start, Func<int, double, double, double> light, Func<double, double, bool> beside)
    {
        const int Cell = 32; int laid = 0; var have = new HashSet<(int, int)>();
        List<Pit> Now() => Find(pieces.Where(p => p.Collides && p.Kind == null).Select(p => new CutFace(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true)), start, out _);
        for (int round = 0; round < 10; round++)
        {
            var bare = new Dictionary<(int I, int J), double>();
            foreach (var p in Now()) { if (!beside(p.X, p.Y)) continue; var key = ((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell)); if (!have.Contains(key)) bare[key] = bare.TryGetValue(key, out double z) ? Math.Min(z, p.Z) : p.Z; }
            if (bare.Count == 0) break;
            foreach (var ((i, j), z) in bare.OrderBy(b => b.Key))
            {
                have.Add((i, j)); float l = i * Cell - 12, r = (i + 1) * Cell + 12, b = j * Cell - 12, t = (j + 1) * Cell + 12, h = (float)Math.Round(z - 3);
                Vector3f[] c = [new(l, b, h), new(r, b, h), new(r, t, h), new(l, t, h)];
                var (role, layer) = PlaceGaps.Like(pieces, (l + r) / 2, (b + t) / 2, h);
                if (TerrainMesher.Clean(c, role, [.. c.Select(v => light(layer, v.X, v.Y))], null, layer, false) is { } piece) { pieces.Add(piece with { Natural = role == SurfaceRole.Ground, Patch = true }); laid++; }
            }
        }
        // (Only what is by a place: a swamp ends at its water, which is no hole of the places' making.)
        return (laid, [.. Spots([.. Now().Where(p => beside(p.X, p.Y))]).Select(s => s.At)]);
    }

    /// <summary>Ground under every spot inside a place's edge Spyro can leave its floor to, until there is none.</summary>
    /// <returns>How many cells it was laid under.</returns>
    public static int Lay(List<SceneryFace> faces, (double X, double Y)[] outline, IReadOnlyList<Vector3f> starts, ColorRgba tone)
    {
        const int Cell = 32; int laid = 0; var have = new HashSet<(int, int)>();
        for (int round = 0; round < 14; round++)
        {
            var bare = new Dictionary<(int I, int J), double>(); var all = faces.Select(f => new CutFace(f.Corners, f.Picture, f.Paint, f.TwoSided, f.FrontReversed, f.Solid)).ToList();
            foreach (var s in starts)
                foreach (var p in Find(all, s, out _))
                {
                    if (TerrainHull.Distance(outline, p.X, p.Y) > 0) continue;
                    var key = ((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell)); if (have.Contains(key)) continue;
                    bare[key] = bare.TryGetValue(key, out double z) ? Math.Min(z, p.Z) : p.Z;
                }
            if (bare.Count == 0) break;
            laid += bare.Count; have.UnionWith(bare.Keys);
            foreach (var first in bare.Keys.Order().ToList())
            {
                if (!bare.Remove(first, out double z)) continue;
                var (i, j) = first; int wide = 1, high = 1;
                while (wide < 6 && bare.TryGetValue((i + wide, j), out double o) && Math.Abs(o - z) < 6) bare.Remove((i + wide++, j));
                while (high < 6 && Enumerable.Range(0, wide).All(k => bare.TryGetValue((i + k, j + high), out double o) && Math.Abs(o - z) < 6)) { for (int k = 0; k < wide; k++) bare.Remove((i + k, j + high)); high++; }
                float l = i * Cell - 12, r = (i + wide) * Cell + 12, b = j * Cell - 12, t = (j + high) * Cell + 12, h = (float)Math.Round(z - 3);
                Vector3f[] c = [new(l, b, h), new(r, b, h), new(r, t, h), new(l, t, h)];
                faces.Add(new(c, -1 - (int)SurfaceRole.Ground, [tone, tone, tone, tone], false, SceneryCutter.Up(c, false) < 0, true));
            }
        }
        return laid;
    }

    internal static bool Hits(Vector3f a, Vector3f b, Vector3f c, double x, double y, double z, double dx, double dy, double dz)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        double px = dy * vz - dz * vy, py = dz * vx - dx * vz, pz = dx * vy - dy * vx, det = ux * px + uy * py + uz * pz; if (Math.Abs(det) < 1e-6) return false;
        double tx = x - a.X, ty = y - a.Y, tz = z - a.Z, u = (tx * px + ty * py + tz * pz) / det; if (u < -0.001 || u > 1.001) return false;
        double qx = ty * uz - tz * uy, qy = tz * ux - tx * uz, qz = tx * uy - ty * ux, v = (dx * qx + dy * qy + dz * qz) / det; if (v < -0.001 || u + v > 1.001) return false;
        double t = (vx * qx + vy * qy + vz * qz) / det; return t >= 0 && t <= 1;
    }
}
