using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.Core.Grounding;

/// <summary>What ground a face is: plain floor, liquid (water Spyro swims in) or ground that hurts him (water, lava or
/// ooze he sinks or burns in, other ground that hurts).</summary>
public enum GroundSurface : byte { Plain, Liquid, Hazard }

/// <summary>A face over a point: its height there, how level it is (1 flat, 0 upright) and what ground it is.</summary>
public readonly record struct GroundHit(float Z, float Up, GroundSurface Surface)
{
    /// <summary>Level enough to stand something on (within <see cref="GroundFloor.FloorUp"/>).</summary>
    public bool Floor => Up >= GroundFloor.FloorUp;
}

/// <summary>The faces of a level, in any of the three games, as a grid of cells for asking "what is under this point":
/// a Spyro the Dragon level you built (its faces as <see cref="SceneDocument"/> keeps them), a level's terrain as the
/// editor shows it (<see cref="TerrainPolygon"/>), or a Spyro 2 or Year of the Dragon level's collision triangles. Every
/// face counts (floors, slopes, walls); a floor is one within about 40° of level (<see cref="FloorUp"/>). Editor
/// units throughout (the games' world units / 16), z up. Used by <see cref="ObjectGrounding"/>.</summary>
public sealed class GroundFloor
{
    /// <summary>Cell size of the grid.</summary>
    public const float Cell = 48;
    /// <summary>The least upward share of a face's normal for it to be a floor (cos 40°).</summary>
    public const float FloorUp = 0.766f;

    private readonly record struct Tri(float Ax, float Ay, float Az, float Ux, float Uy, float Uz, float Vx, float Vy, float Vz,
        float D, float Up, GroundSurface Surface);

    private readonly List<Tri> _tris = [];
    private readonly Dictionary<(int, int), List<int>> _cells = [];
    /// <summary>Upright faces (no area seen from above: walls, fences, the sides of steps) as lines on the ground with
    /// the heights they span.</summary>
    private readonly record struct Upright(float Ax, float Ay, float Bx, float By, float Lo, float Hi);
    private readonly List<Upright> _uprights = [];
    private readonly Dictionary<(int, int), List<int>> _uprightCells = [];

    /// <summary>Faces as triangles (editor units) with what ground each is.</summary>
    public GroundFloor(IEnumerable<(Vector3f A, Vector3f B, Vector3f C, GroundSurface Surface)> triangles)
    {
        foreach (var (a, b, c, s) in triangles) Add(a, b, c, s);
    }

    /// <summary>How many faces the grid holds.</summary>
    public int Count => _tris.Count;

    private void Add(Vector3f a, Vector3f b, Vector3f c, GroundSurface surface)
    {
        float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
        float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
        float d = ux * vy - uy * vx;
        if (len < 1e-4f || !float.IsFinite(len)) return;
        if (MathF.Abs(nz) / len < 0.17f) AddUpright(a, b, c);
        if (MathF.Abs(d) < 1e-4f) return;
        int index = _tris.Count;
        _tris.Add(new(a.X, a.Y, a.Z, ux, uy, uz, vx, vy, vz, d, MathF.Abs(nz) / len, surface));
        int x0 = (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X)) / Cell), x1 = (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X)) / Cell);
        int y0 = (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) / Cell), y1 = (int)MathF.Floor(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) / Cell);
        if ((long)(x1 - x0 + 1) * (y1 - y0 + 1) > 40000) return;
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!_cells.TryGetValue((x, y), out var list)) _cells[(x, y)] = list = [];
                list.Add(index);
            }
    }

    private void AddUpright(Vector3f a, Vector3f b, Vector3f c)
    {
        // The line on the ground: the two corners farthest apart seen from above.
        (Vector3f P, Vector3f Q) = (a, b);
        float D(Vector3f p, Vector3f q) => (p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y);
        if (D(b, c) > D(P, Q)) (P, Q) = (b, c);
        if (D(a, c) > D(P, Q)) (P, Q) = (a, c);
        if (D(P, Q) < 1) return;
        int index = _uprights.Count;
        _uprights.Add(new(P.X, P.Y, Q.X, Q.Y, MathF.Min(a.Z, MathF.Min(b.Z, c.Z)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z))));
        int x0 = (int)MathF.Floor(MathF.Min(P.X, Q.X) / Cell), x1 = (int)MathF.Floor(MathF.Max(P.X, Q.X) / Cell);
        int y0 = (int)MathF.Floor(MathF.Min(P.Y, Q.Y) / Cell), y1 = (int)MathF.Floor(MathF.Max(P.Y, Q.Y) / Cell);
        if ((long)(x1 - x0 + 1) * (y1 - y0 + 1) > 40000) return;
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!_uprightCells.TryGetValue((x, y), out var list)) _uprightCells[(x, y)] = list = [];
                list.Add(index);
            }
    }

    /// <summary>Whether an upright face (a wall, a fence, a step's side) passes within <paramref name="radius"/> of the
    /// point, somewhere between the heights <paramref name="lo"/> and <paramref name="hi"/>.</summary>
    public bool UprightNear(float x, float y, float radius, float lo, float hi)
    {
        int x0 = (int)MathF.Floor((x - radius) / Cell), x1 = (int)MathF.Floor((x + radius) / Cell);
        int y0 = (int)MathF.Floor((y - radius) / Cell), y1 = (int)MathF.Floor((y + radius) / Cell);
        for (int cx = x0; cx <= x1; cx++)
            for (int cy = y0; cy <= y1; cy++)
            {
                if (!_uprightCells.TryGetValue((cx, cy), out var list)) continue;
                foreach (int i in list)
                {
                    var u = _uprights[i];
                    if (u.Hi <= lo || u.Lo >= hi) continue;
                    float dx = u.Bx - u.Ax, dy = u.By - u.Ay, t = Math.Clamp(((x - u.Ax) * dx + (y - u.Ay) * dy) / (dx * dx + dy * dy), 0, 1);
                    float px = u.Ax + t * dx - x, py = u.Ay + t * dy - y;
                    if (px * px + py * py < radius * radius) return true;
                }
            }
        return false;
    }

    /// <summary>Every face over (or under) the point, lowest first.</summary>
    public List<GroundHit> At(float x, float y)
    {
        List<GroundHit> hits = [];
        if (!_cells.TryGetValue(((int)MathF.Floor(x / Cell), (int)MathF.Floor(y / Cell)), out var list)) return hits;
        foreach (int i in list)
        {
            var t = _tris[i];
            float px = x - t.Ax, py = y - t.Ay;
            float f = (px * t.Vy - py * t.Vx) / t.D, g = (t.Ux * py - t.Uy * px) / t.D;
            const float e = -1e-4f;
            if (f < e || g < e || f + g > 1 - e) continue;
            hits.Add(new(t.Az + f * t.Uz + g * t.Vz, t.Up, t.Surface));
        }
        hits.Sort((p, q) => p.Z.CompareTo(q.Z));
        return hits;
    }

    /// <summary>The highest floor at the point from <paramref name="below"/> under <paramref name="z"/> to
    /// <paramref name="above"/> over it (null: none).</summary>
    public GroundHit? Floor(float x, float y, float z, float above, float below)
    {
        GroundHit? best = null;
        foreach (var h in At(x, y))
            if (h.Floor && h.Z <= z + above && h.Z >= z - below) best = h;
        return best;
    }

    /// <summary>The floor nearest the height <paramref name="z"/> at the point, within <paramref name="reach"/> up or down.</summary>
    public GroundHit? Nearest(float x, float y, float z, float reach)
    {
        GroundHit? best = null;
        foreach (var h in At(x, y))
            if (h.Floor && MathF.Abs(h.Z - z) <= reach && (best == null || MathF.Abs(h.Z - z) < MathF.Abs(best.Value.Z - z))) best = h;
        return best;
    }

    /// <summary>A Spyro the Dragon level you built: its drawn faces Spyro stands on, and its undrawn collision faces.
    /// Faces Spyro falls through are left out; water, lava and ooze are liquid, other special ground (but supercharge
    /// ground and invisible walls) hazard.</summary>
    public static GroundFloor From(SceneDocument scene)
    {
        static GroundSurface Kind(AuthoredSurfaceKind? k) => SurfaceOf(k);
        IEnumerable<(Vector3f, Vector3f, Vector3f, GroundSurface)> Faces()
        {
            foreach (var s in scene.Surfaces)
            {
                if (s.NoCollision || s.Vertices.Length < 3) continue;
                for (int t = 1; t + 1 < s.Vertices.Length; t++) yield return (s.Vertices[0], s.Vertices[t], s.Vertices[t + 1], Kind(s.Kind));
            }
            foreach (var f in scene.CollisionFaces ?? [])
                for (int t = 1; t + 1 < f.Vertices.Length; t++) yield return (f.Vertices[0], f.Vertices[t], f.Vertices[t + 1], Kind(f.Kind));
        }
        return new(Faces());
    }

    /// <summary>What ground a face of a level you built is: swimming water is liquid; water, lava and ooze Spyro sinks or
    /// burns in, and other special ground, hurt; supercharge ground and invisible walls are plain.</summary>
    public static GroundSurface SurfaceOf(AuthoredSurfaceKind? kind) => kind switch
    {
        null => GroundSurface.Plain,
        // Water, lava and ooze of a level you built: Spyro can't swim in them (sinking or burning ground).
        { Type: 0 } => GroundSurface.Hazard,
        var s when s == AuthoredSurfaceKind.Supercharge || s == AuthoredSurfaceKind.InvisibleWall => GroundSurface.Plain,
        var s when s == AuthoredSurfaceKind.SwimWater => GroundSurface.Liquid,
        _ => GroundSurface.Hazard,
    };

    /// <summary>A level's terrain as the editor shows it, each face's ground given by <paramref name="kind"/> (null: a face
    /// Spyro falls through, left out).</summary>
    public static GroundFloor From(IEnumerable<TerrainPolygon> polygons, Func<TerrainPolygon, GroundSurface?> kind)
    {
        IEnumerable<(Vector3f, Vector3f, Vector3f, GroundSurface)> Faces()
        {
            foreach (var p in polygons)
            {
                if (p.IsTerrainRemoved || p.Points.Count < 3 || kind(p) is not { } k) continue;
                Vector3f V(int i) => new(p.Points[i].X, p.Points[i].Y, p.ZValues[i]);
                for (int t = 1; t + 1 < p.Points.Count; t++) yield return (V(0), V(t), V(t + 1), k);
            }
        }
        return new(Faces());
    }

    /// <summary>A level's terrain as the editor shows it (removed faces left out).</summary>
    public static GroundFloor From(IEnumerable<TerrainPolygon> polygons)
    {
        IEnumerable<(Vector3f, Vector3f, Vector3f, GroundSurface)> Faces()
        {
            foreach (var p in polygons)
            {
                if (p.IsTerrainRemoved || p.Points.Count < 3) continue;
                Vector3f V(int i) => new(p.Points[i].X, p.Points[i].Y, p.ZValues[i]);
                for (int t = 1; t + 1 < p.Points.Count; t++) yield return (V(0), V(t), V(t + 1), GroundSurface.Plain);
            }
        }
        return new(Faces());
    }

    /// <summary>A Spyro 2 or Year of the Dragon level's collision triangles (editor units), with which are water and
    /// which ground kinds hurt (types 0 and 1: burning and sinking ground).</summary>
    public static GroundFloor From(IEnumerable<Spyro.Editor.Core.YearOfTheDragon.YotdCollisionTriangle> triangles,
        IReadOnlyList<Spyro.Editor.Core.YearOfTheDragon.YotdGroundKind> kinds) =>
        new(triangles.Select(t => (t.A, t.B, t.C, t.Water ? GroundSurface.Liquid
            : t.Kind >= 0 && t.Kind < kinds.Count && kinds[t.Kind].Type is 0 or 1 ? GroundSurface.Hazard : GroundSurface.Plain)));
}
