using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro the Dragon's liquid ground in one of its levels, as the game keeps it: collision triangles of the hazard
/// floor kind (special surface type 0; first parameter 0 or 1, second 0-2), in editor units. Spyro the Dragon's rule for
/// it (played, MainWindow.TileType): Spyro cannot swim; he sinks and loses a life either way (first parameter 1 at once;
/// 0 a Sparx level at the first touch and the life about three seconds later). The game keeps it on the collision, not
/// on the drawn tiles (Beast Makers' swamp is drawn floor over it), so a scene of the level's drawn faces
/// (<see cref="Spyro2CrossoverScenes.FromSpyro1"/>) takes it from here.</summary>
public sealed class Spyro1Liquids
{
    public sealed record Triangle(Vector3f A, Vector3f B, Vector3f C, int Param1, int Param2)
    {
        internal float X0 => MathF.Min(A.X, MathF.Min(B.X, C.X));
        internal float X1 => MathF.Max(A.X, MathF.Max(B.X, C.X));
        internal float Y0 => MathF.Min(A.Y, MathF.Min(B.Y, C.Y));
        internal float Y1 => MathF.Max(A.Y, MathF.Max(B.Y, C.Y));
    }

    /// <summary>A face over liquid this close to its height (editor units) is that liquid: up to <see cref="Tolerance"/>
    /// over the liquid, or up to <see cref="Depth"/> under it (a swamp drawn a little over its liquid: Beast Makers').</summary>
    public const float Tolerance = 24, Depth = 64;

    public IReadOnlyList<Triangle> Triangles { get; }
    public static Spyro1Liquids None { get; } = new([]);

    /// <summary>The triangles by 128-unit cell of their boxes (for <see cref="At"/>).</summary>
    private readonly Dictionary<(int, int), List<Triangle>> _cells = [];
    private const int Cell = 128;

    public Spyro1Liquids(IReadOnlyList<Triangle> triangles)
    {
        Triangles = triangles;
        foreach (var t in triangles)
            for (int y = (int)MathF.Floor(t.Y0 / Cell); y <= (int)MathF.Floor(t.Y1 / Cell); y++)
                for (int x = (int)MathF.Floor(t.X0 / Cell); x <= (int)MathF.Floor(t.X1 / Cell); x++)
                {
                    if (!_cells.TryGetValue((x, y), out var list)) _cells[(x, y)] = list = [];
                    list.Add(t);
                }
    }

    /// <summary>The level's liquid ground from its data (UniversalDiscImage.EntryBytes of its WAD entry).</summary>
    public static Spyro1Liquids From(UniversalLevelData data, string name)
    {
        var (offset, length) = data.Subfiles()[1];
        var surfaces = PortalSourceDataLocator.ParseTerrainSurfaces(data.Bytes.AsSpan(offset, length).ToArray(), offset, "", name);
        static Vector3f P(PortalSourcePoint p) => new(p.X, p.Y, p.Z);
        return new([.. surfaces.CollisionSurfaceTriangles.Where(t => t.HasSpecialSurface && t.SurfaceType == 0).Select(t => new Triangle(P(t.P1), P(t.P2), P(t.P3), t.Param1, t.Param2))]);
    }

    /// <summary>The level's liquid ground read from a Spyro the Dragon disc image (null when the disc or level can't be read).</summary>
    public static Spyro1Liquids? FromDisc(string? image, int wadEntry, string name)
    {
        if (string.IsNullOrEmpty(image) || !File.Exists(image) || wadEntry < 0) return null;
        try { return From(new UniversalLevelData(UniversalDiscImage.Read(image).EntryBytes(wadEntry)), name); }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException or InvalidOperationException) { return null; }
    }

    /// <summary>The liquid triangle under (x, y) from <see cref="Depth"/> under height z to <see cref="Tolerance"/> over it
    /// (null: none), the nearest.</summary>
    public Triangle? At(float x, float y, float z)
    {
        Triangle? best = null; float near = float.MaxValue;
        if (!_cells.TryGetValue(((int)MathF.Floor(x / Cell), (int)MathF.Floor(y / Cell)), out var here)) return null;
        foreach (var t in here)
        {
            if (x < t.X0 - 0.5f || x > t.X1 + 0.5f || y < t.Y0 - 0.5f || y > t.Y1 + 0.5f) continue;
            if (Height(t.A, t.B, t.C, x, y) is not float at) continue;
            if (at > z + Tolerance || at < z - Depth) continue;
            float h = MathF.Abs(at - z);
            if (h <= near) { near = h; best = t; }
        }
        return best;
    }

    /// <summary>The height of triangle abc at (x, y) seen from above (null: outside it).</summary>
    private static float? Height(Vector3f a, Vector3f b, Vector3f c, float x, float y)
    {
        float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (MathF.Abs(d) < 1e-6f) return null;
        float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, w = 1 - u - v;
        if (u < -0.001f || v < -0.001f || w < -0.001f) return null;
        return u * a.Z + v * b.Z + w * c.Z;
    }

    /// <summary>The liquid triangles whose middles lie on a face (inside its outline seen from above, from <see cref="Depth"/>
    /// under its height to <see cref="Tolerance"/> over it): the liquid ground that face covers.</summary>
    public IEnumerable<Triangle> Under(IReadOnlyList<Vector3f> face)
    {
        if (face.Count < 3) yield break;
        float x0 = face.Min(p => p.X), x1 = face.Max(p => p.X), y0 = face.Min(p => p.Y), y1 = face.Max(p => p.Y);
        var seen = new HashSet<Triangle>();
        for (int cy = (int)MathF.Floor(y0 / Cell); cy <= (int)MathF.Floor(y1 / Cell); cy++)
            for (int cx = (int)MathF.Floor(x0 / Cell); cx <= (int)MathF.Floor(x1 / Cell); cx++)
            {
                if (!_cells.TryGetValue((cx, cy), out var here)) continue;
                foreach (var t in here)
                {
                    if (!seen.Add(t)) continue;
                    var m = new Vector3f((t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3);
                    if (m.X < x0 - 0.5f || m.X > x1 + 0.5f || m.Y < y0 - 0.5f || m.Y > y1 + 0.5f) continue;
                    for (int k = 1; k + 1 < face.Count; k++)
                        if (Height(face[0], face[k], face[k + 1], m.X, m.Y) is float h && m.Z <= h + Tolerance && m.Z >= h - Depth) { yield return t; break; }
                }
            }
    }

    /// <summary>The kind a Spyro the Dragon liquid takes in a scene for another game: always the deadly hazard floor (it costs
    /// a life in Spyro the Dragon whatever its first parameter), lava when its face is drawn with Spyro the Dragon's lava
    /// (<paramref name="lava"/>: Gnasty Gnorc's; the second parameter is not the liquid there: Ice Cavern's and Cliff Town's
    /// water have 1), ooze when the game says so (2), else water.</summary>
    public static AuthoredSurfaceKind KindOf(Triangle t, bool lava) =>
        lava ? AuthoredSurfaceKind.DeadlyLava : t.Param2 == 2 ? AuthoredSurfaceKind.DeadlyOoze : AuthoredSurfaceKind.DeadlyWater;

    /// <summary>The WAD entry of <see cref="HostLiquid"/>'s materials (no level's: the host's own liquid of the kind).</summary>
    public const int HostLiquidEntry = -1729;

    /// <summary>The material Spyro the Dragon's liquids take in a scene for another game (2026-11-30): "the level's own water,
    /// lava or ooze of this kind" (texture 0 water, 1 lava, 2 ooze, as the kind's second parameter), so the compilers draw it
    /// with the host level's own liquid of the kind (see-through where the host draws its own so), or a liquid of that kind
    /// brought from another of the host game's levels when the host has none (<see cref="Spyro2TerrainCompileOptions.LiquidStandIn"/>);
    /// never a Spyro the Dragon picture (its see-through water was not drawn at all on these tabs before).</summary>
    public static AuthoredMaterial HostLiquid(AuthoredSurfaceKind kind) => new(HostLiquidEntry, Math.Clamp(kind.Param2, 0, 2));

    /// <summary>A liquid's name in words.</summary>
    public static string Words(SurfaceRole kind) => kind switch { SurfaceRole.Lava => "lava", SurfaceRole.Goo => "ooze", _ => "water" };

    /// <summary>Whether a material is <see cref="HostLiquid"/>'s.</summary>
    public static bool IsHostLiquid(AuthoredMaterial? m) => m is { SourceWadEntry: HostLiquidEntry, Image: null };

    /// <summary>Whether a Spyro the Dragon texture is its lava (by the reviewed liquids table).</summary>
    public static bool IsLava(string levelKey, int texture) => TextureNature.LiquidOf($"{levelKey}:{texture}") == SurfaceRole.Lava;
}
