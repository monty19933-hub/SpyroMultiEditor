using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Scenes of other games' ground for <see cref="Spyro2TerrainCompiler"/>: a Spyro the Dragon level's terrain as
/// the editor reads it (<see cref="GeometryOverlayLoader"/>, the level cache), and the colours of Spyro the Dragon's
/// textures for matching them to a Spyro 2 level's own.</summary>
public static class Spyro2CrossoverScenes
{
    /// <summary>A Spyro the Dragon level's detailed faces as a scene: corners, texture (the level's WAD entry and texture
    /// id), corner colours, sides; faces the game draws see-through or untextured (water surfaces, glows) are left out,
    /// as the random level generator leaves them out of the levels it borrows from. Spyro starts at
    /// <paramref name="spawn"/> or, when null, on the open floor nearest the middle of the level's floors.
    /// <para><paramref name="liquids"/> (the level's liquid collision, <see cref="Spyro1Liquids"/>; null: none read) keeps
    /// Spyro the Dragon's rule with its level: every face over its liquid ground is that liquid, deadly as it is there
    /// (<see cref="Spyro1Liquids.KindOf"/>; <paramref name="levelKey"/> names its textures, for its lava), and liquid ground
    /// no face covers stays as ground of that kind. Safe water (drawn water over plain ground) stays plain ground.</para>
    /// <para>(2026-11-30) Every liquid face is drawn as the host's own liquid of its kind (<see cref="Spyro1Liquids.HostLiquid"/>):
    /// Spyro the Dragon's see-through water (Twilight Harbor's sea, the flight levels'), left out before, comes in over its
    /// liquid ground, and open liquid ground no face covers or overhangs (the sea out to the horizon, which Spyro the Dragon
    /// draws only from afar, a flight level's water) is drawn too, as a coarse surface over it (<see cref="OpenLiquid"/>), so
    /// no deadly liquid is ever unseen.
    /// <paramref name="hostLiquids"/> false: as before (see-through faces left out, liquids in their own pictures, uncovered
    /// liquid ground unseen collision).</para></summary>
    public static SceneDocument FromSpyro1(GeometryCandidate geometry, string name, int sourceWadEntry, Vector3f? spawn = null, int heading = 0,
        Spyro1Liquids? liquids = null, string? levelKey = null, bool hostLiquids = true)
    {
        List<AuthoredSurface> surfaces = [];
        HashSet<Spyro1Liquids.Triangle> covered = [];
        bool wetLevel = hostLiquids && liquids is { Triangles.Count: > 0 };
        foreach (var p in geometry.Polygons)
        {
            if (p.IsTerrainRemoved || p.IsNativeUntexturedSentinel || p.Points.Count is < 3 or > 4 || p.ZValues.Length != p.Points.Count) continue;
            // (A see-through face comes in only as a liquid's surface: Twilight Harbor's sea, the flight levels' water.)
            if (p.NativePrimitiveSemiTransparent && !wetLevel) continue;
            ColorRgba[] Colours(IReadOnlyList<ColorRgba> c)
            {
                if (c.Count == p.Points.Count) return [.. c];
                if (p.Points.Count == 3 && c.Count == 4 && p.CornerPointIndexes.Count == 4 && Enumerable.Range(0, 3).All(k => p.CornerPointIndexes.Contains(k)))
                    return [.. Enumerable.Range(0, 3).Select(k => c[p.CornerPointIndexes.ToList().IndexOf(k)])];
                return [.. Enumerable.Repeat(p.FaceColor, p.Points.Count)];
            }
            var corners = Enumerable.Range(0, p.Points.Count).Select(k => new Vector3f(p.Points[k].X, p.Points[k].Y, p.ZValues[k])).ToArray();
            int texture = p.NativeTextureId >= 0 ? p.NativeTextureId : p.TextureId;
            AuthoredSurfaceKind? kind = null;
            if (liquids is { Triangles.Count: > 0 })
            {
                var mid = new Vector3f(corners.Average(c => c.X), corners.Average(c => c.Y), corners.Average(c => c.Z));
                if (liquids.At(mid.X, mid.Y, mid.Z) is { } wet)
                {
                    kind = Spyro1Liquids.KindOf(wet, levelKey != null && texture >= 0 && Spyro1Liquids.IsLava(levelKey, texture));
                    // (the liquid triangles this face lies on: covered)
                    covered.Add(wet);
                    foreach (var t in liquids.Under(corners)) covered.Add(t);
                }
            }
            if (p.NativePrimitiveSemiTransparent && kind == null) continue;
            var material = kind != null && wetLevel ? Spyro1Liquids.HostLiquid(kind) : texture >= 0 ? new AuthoredMaterial(sourceWadEntry, texture) : null;
            // (2026-12-21: a Spyro the Dragon face's first colours, which light it up close, are read as FarColors; its second,
            // for the near distance with the picture's own colour in them, as NearColors. The host's near colours are the first.
            // Until then every such level stood in its host with its pictures' colours put on twice.)
            surfaces.Add(new AuthoredSurface($"s1:{sourceWadEntry}:{p.SectorIndex}:{p.FaceIndex}", corners, p.FaceColor,
                material, Colours(p.FarColors), Colours(p.NearColors))
            { FrontReversed = p.FaceFlip, TwoSided = (p.NativeFaceWord3 & 0x04) != 0, Kind = kind });
        }
        if (surfaces.Count == 0) throw new InvalidDataException($"{name} has no faces the compiler can use.");
        // Liquid ground no drawn face lies on: kept as collision of its kind, so Spyro sinks there as in Spyro the Dragon
        // instead of falling through a hole. (Lava only by its face: none here.) Where nothing is drawn over it either, it is
        // drawn as the host's liquid of the kind (hostLiquids: OpenLiquid).
        List<AuthoredCollisionFace>? wetFloor = null;
        if (liquids is { Triangles.Count: > 0 })
        {
            List<Spyro1Liquids.Triangle> open = [];
            foreach (var t in liquids.Triangles)
            {
                if (covered.Contains(t)) continue;
                (wetFloor ??= []).Add(new AuthoredCollisionFace([t.A, t.B, t.C], Spyro1Liquids.KindOf(t, false)));
                open.Add(t);
            }
            if (wetLevel && open.Count > 0) surfaces.AddRange(OpenLiquid(open, surfaces, sourceWadEntry));
        }
        // (Spyro starts on dry floor: a start in deadly water would cost a life every time he arrives.)
        var dry = surfaces.Where(f => f.Kind == null).ToList();
        return SceneDocument.New(name) with { Surfaces = surfaces, Spawn = spawn ?? SpawnOn(dry.Count > 0 ? dry : surfaces), Heading = heading & 0xFF, CollisionFaces = wetFloor };
    }

    /// <summary>The cells of the coarse surface over open liquid (editor units).</summary>
    public const int OpenCell = 256;

    /// <summary>A drawn surface for liquid ground nothing is drawn on or over (<paramref name="open"/>, beside the scene's
    /// <paramref name="drawn"/> faces): every <see cref="OpenCell"/>-unit cell whose middle lies on such liquid with no face
    /// over it (within 2,048 units up) gets the liquid's height there, and each row's cells at one height (within 2 units)
    /// join into quads of up to seven cells; the quads are drawn only (no collision: the liquid's own triangles are its
    /// collision), from both sides, as the host's liquid of the kind.</summary>
    internal static List<AuthoredSurface> OpenLiquid(IReadOnlyList<Spyro1Liquids.Triangle> open, IReadOnlyList<AuthoredSurface> drawn, int sourceWadEntry)
    {
        // Every drawn face's box by 256-unit cell (for "is anything drawn over this point").
        var boxes = new Dictionary<(int, int), List<AuthoredSurface>>();
        foreach (var s in drawn)
        {
            if (s.Vertices.Length < 3) continue;
            float x0 = s.Vertices.Min(v => v.X), x1 = s.Vertices.Max(v => v.X), y0 = s.Vertices.Min(v => v.Y), y1 = s.Vertices.Max(v => v.Y);
            for (int cx = (int)MathF.Floor(x0 / OpenCell); cx <= (int)MathF.Floor(x1 / OpenCell); cx++)
                for (int cy = (int)MathF.Floor(y0 / OpenCell); cy <= (int)MathF.Floor(y1 / OpenCell); cy++)
                {
                    if (!boxes.TryGetValue((cx, cy), out var list)) boxes[(cx, cy)] = list = [];
                    list.Add(s);
                }
        }
        static float? HeightIn(IReadOnlyList<Vector3f> p, float x, float y)
        {
            for (int k = 1; k + 1 < p.Count; k++)
            {
                Vector3f a = p[0], b = p[k], c = p[k + 1];
                float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                if (MathF.Abs(d) < 1e-6f) continue;
                float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, w = 1 - u - v;
                if (u < -0.001f || v < -0.001f || w < -0.001f) continue;
                return u * a.Z + v * b.Z + w * c.Z;
            }
            return null;
        }
        bool Over(float x, float y, float z)
        {
            if (!boxes.TryGetValue(((int)MathF.Floor(x / OpenCell), (int)MathF.Floor(y / OpenCell)), out var list)) return false;
            foreach (var s in list)
                if (HeightIn(s.Vertices, x, y) is float h && h > z + 8 && h < z + 2048) return true;
            return false;
        }
        var cells = new Dictionary<(int X, int Y), (float Z, AuthoredSurfaceKind Kind)>();
        foreach (var t in open)
        {
            for (int cx = (int)MathF.Floor(t.X0 / OpenCell); cx <= (int)MathF.Floor(t.X1 / OpenCell); cx++)
                for (int cy = (int)MathF.Floor(t.Y0 / OpenCell); cy <= (int)MathF.Floor(t.Y1 / OpenCell); cy++)
                {
                    float x = (cx + 0.5f) * OpenCell, y = (cy + 0.5f) * OpenCell;
                    if (HeightIn([t.A, t.B, t.C], x, y) is not float z || Over(x, y, z)) continue;
                    if (!cells.TryGetValue((cx, cy), out var had) || z > had.Z) cells[(cx, cy)] = (2 * MathF.Round(z / 2), Spyro1Liquids.KindOf(t, false));
                }
        }
        List<AuthoredSurface> result = [];
        var grey = new ColorRgba(128, 128, 128);
        foreach (var row in cells.GroupBy(c => c.Key.Y).OrderBy(g => g.Key))
        {
            var line = row.OrderBy(c => c.Key.X).ToList();
            for (int i = 0; i < line.Count;)
            {
                int j = i;
                while (j + 1 < line.Count && j + 1 - i < 7 && line[j + 1].Key.X == line[j].Key.X + 1 && MathF.Abs(line[j + 1].Value.Z - line[i].Value.Z) <= 2
                       && line[j + 1].Value.Kind == line[i].Value.Kind) j++;
                float x0 = line[i].Key.X * OpenCell, x1 = (line[j].Key.X + 1) * OpenCell, y0 = row.Key * OpenCell, y1 = y0 + OpenCell, z = line[i].Value.Z;
                var kind = line[i].Value.Kind;
                result.Add(new AuthoredSurface($"s1:{sourceWadEntry}:liquid:{result.Count}", [new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z)], grey,
                    Spyro1Liquids.HostLiquid(kind), [grey, grey, grey, grey], [grey, grey, grey, grey]) { TwoSided = true, NoCollision = true, Kind = kind });
                i = j + 1;
            }
        }
        return result;
    }

    /// <summary>A start on the floor (a face facing up within 25°) nearest the middle of all the level's floors.</summary>
    public static Vector3f SpawnOn(IReadOnlyList<AuthoredSurface> surfaces)
    {
        var floors = surfaces.Select(s => (C: new Vector3f(s.Vertices.Average(v => v.X), s.Vertices.Average(v => v.Y), s.Vertices.Average(v => v.Z)), N: Normal(s)))
            .Where(f => f.N.Z > 0.9f).Select(f => f.C).ToList();
        if (floors.Count == 0) floors = [.. surfaces.Select(s => new Vector3f(s.Vertices.Average(v => v.X), s.Vertices.Average(v => v.Y), s.Vertices.Average(v => v.Z)))];
        var xs = floors.Select(f => f.X).Order().ToList(); var ys = floors.Select(f => f.Y).Order().ToList();
        float mx = xs[xs.Count / 2], my = ys[ys.Count / 2];
        return floors.MinBy(f => (f.X - mx) * (f.X - mx) + (f.Y - my) * (f.Y - my));
    }

    private static Vector3f Normal(AuthoredSurface s)
    {
        var a = s.Vertices[0]; var b = s.Vertices[1]; var c = s.Vertices[2];
        var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
        float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
        if (l == 0) return default;
        n = new(n.X / l, n.Y / l, n.Z / l);
        return s.FrontReversed ? new(-n.X, -n.Y, -n.Z) : n;
    }

    /// <summary>The average colours of Spyro the Dragon's textures (from the editor's own table of them, no disc needed),
    /// for <see cref="Spyro2TerrainCompileOptions.MaterialColour"/>: a material names its level by WAD entry. Pictures a
    /// material carries (<see cref="AuthoredMaterial.Image"/>) are read first.</summary>
    public static Func<AuthoredMaterial, ColorRgba?> Spyro1Colours(LevelCatalog catalog)
    {
        var pictures = Spyro2TerrainCompiler.PictureColours();
        return m =>
        {
            if (pictures(m) is { } c) return c;
            var level = catalog.Levels.FirstOrDefault(l => l.SourceWadEntry == m.SourceWadEntry);
            return level is null ? null : LevelDna.Average(level.Key, m.TextureId);
        };
    }
}
