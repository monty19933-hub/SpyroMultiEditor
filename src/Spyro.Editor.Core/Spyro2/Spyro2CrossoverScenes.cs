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
    /// <paramref name="spawn"/> or, when null, on the open floor nearest the middle of the level's floors.</summary>
    public static SceneDocument FromSpyro1(GeometryCandidate geometry, string name, int sourceWadEntry, Vector3f? spawn = null, int heading = 0)
    {
        List<AuthoredSurface> surfaces = [];
        foreach (var p in geometry.Polygons)
        {
            if (p.IsTerrainRemoved || p.IsNativeUntexturedSentinel || p.NativePrimitiveSemiTransparent || p.Points.Count is < 3 or > 4 || p.ZValues.Length != p.Points.Count) continue;
            ColorRgba[] Colours(IReadOnlyList<ColorRgba> c)
            {
                if (c.Count == p.Points.Count) return [.. c];
                if (p.Points.Count == 3 && c.Count == 4 && p.CornerPointIndexes.Count == 4 && Enumerable.Range(0, 3).All(k => p.CornerPointIndexes.Contains(k)))
                    return [.. Enumerable.Range(0, 3).Select(k => c[p.CornerPointIndexes.ToList().IndexOf(k)])];
                return [.. Enumerable.Repeat(p.FaceColor, p.Points.Count)];
            }
            var corners = Enumerable.Range(0, p.Points.Count).Select(k => new Vector3f(p.Points[k].X, p.Points[k].Y, p.ZValues[k])).ToArray();
            int texture = p.NativeTextureId >= 0 ? p.NativeTextureId : p.TextureId;
            surfaces.Add(new AuthoredSurface($"s1:{sourceWadEntry}:{p.SectorIndex}:{p.FaceIndex}", corners, p.FaceColor,
                texture >= 0 ? new AuthoredMaterial(sourceWadEntry, texture) : null, Colours(p.NearColors), Colours(p.FarColors))
            { FrontReversed = p.FaceFlip, TwoSided = (p.NativeFaceWord3 & 0x04) != 0 });
        }
        if (surfaces.Count == 0) throw new InvalidDataException($"{name} has no faces the compiler can use.");
        return SceneDocument.New(name) with { Surfaces = surfaces, Spawn = spawn ?? SpawnOn(surfaces), Heading = heading & 0xFF };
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
