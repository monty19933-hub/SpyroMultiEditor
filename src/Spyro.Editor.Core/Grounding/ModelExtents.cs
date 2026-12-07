using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Grounding;

/// <summary>How far an object's model reaches from its position, as the game draws it: its lowest and highest point
/// (editor units, z up: the bottom is negative when the model reaches below its position) and how far it spreads
/// sideways (the footprint's radius).</summary>
public readonly record struct ModelExtent(float Bottom, float Top, float Radius)
{
    public float Height => Top - Bottom;
}

/// <summary>Model extents from the three games' model formats (first frame of the first animation for an animated model;
/// the drawn part for a still one). Spyro 2 and Year of the Dragon draw their still models at twice their stored size
/// (<see cref="Spyro2IntoSpyro1.Spyro2DrawScale"/>); their model axes are x forward, y right, z down.</summary>
public static class ModelExtents
{
    private static ModelExtent? Of(IEnumerable<(float X, float Y, float Z)> points)
    {
        float lo = float.MaxValue, hi = float.MinValue, r = 0;
        bool any = false;
        foreach (var (x, y, z) in points)
        {
            any = true;
            lo = MathF.Min(lo, z); hi = MathF.Max(hi, z); r = MathF.Max(r, x * x + y * y);
        }
        return any ? new ModelExtent(lo, hi, MathF.Sqrt(r)) : null;
    }

    /// <summary>A Spyro 2 level's model of the class (<paramref name="part"/>: a still model's drawn part, the object's
    /// +0x3C byte). Null when the level has none or it does not decode.</summary>
    public static ModelExtent? Spyro2(Spyro2Models models, int cls, int part = 0)
    {
        if (models.Find(cls) is not { } entry) return null;
        try
        {
            if (entry.Animated) return models.Mesh(cls) is { } mesh ? Of(mesh.Vertices.Select(v => (v.X, v.Y, v.Z))) : null;
            return Still(Spyro2StaticModels.Read(models.ModelBytes(entry)), part);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or ArgumentException) { return null; }
    }

    /// <summary>A Year of the Dragon area's model of the class (<paramref name="shift"/>: the executable's step table,
    /// <see cref="YearOfTheDragonModelPictures.ShiftTable(byte[])"/>).</summary>
    public static ModelExtent? Yotd(YearOfTheDragonAreaData area, uint[] shift, int cls, int part = 0)
    {
        if (area.FindModel(cls) is not { } entry) return null;
        try
        {
            if (entry.Animated)
            {
                var animations = YearOfTheDragonModels.FromBlock(area.ModelBlock, area.Vram, shift).Animated(entry.Offset);
                if (animations.Count == 0 || animations[0].Frames.Count == 0) return null;
                return Of(animations[0].Frames[0].Select(p => (p.X / 16f, -p.Y / 16f, -p.Z / 16f)));
            }
            return Still(Spyro2StaticModels.Read(area.ModelBytes(entry)), part);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or ArgumentException) { return null; }
    }

    private static ModelExtent? Still(IReadOnlyList<Spyro2StaticPart> parts, int part)
    {
        if (parts.Count == 0) return null;
        var chosen = parts[part >= 0 && part < parts.Count ? part : 0];
        float k = (float)Spyro2IntoSpyro1.Spyro2DrawScale / 16f;
        return Of(chosen.Vertices.Select(v => (v.X * k, -v.Y * k, -v.Z * k)));
    }

    /// <summary>A Spyro the Dragon model package (a level's registered model or a shared one), world units / 16.</summary>
    public static ModelExtent? Spyro1(ReadOnlySpan<byte> package)
    {
        try
        {
            var model = Spyro1Models.Read(package);
            if (model.Animations.Count == 0 || model.Animations[0].Frames.Count == 0) return null;
            // Spyro the Dragon's model axes have z down (an object's model rises to negative z from its feet at 0).
            return Of(model.Animations[0].Frames[0].Select(p => (p.X / 16f, -p.Y / 16f, -p.Z / 16f)));
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or ArgumentException) { return null; }
    }
}
