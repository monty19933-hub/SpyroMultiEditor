using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Where a level's sea ends (owner, 2026-12-22: "it would be nice to have the water extend so you cant just see emptiness"):
/// a coast's open water goes on behind the ends of its land (it stopped in steps on the shore's own line), and from under the
/// horizon down to where the furthest water lies the sky takes that water's colour (<see cref="SceneDocument.SeaBelow"/>), so the sea runs to the
/// horizon from everywhere Spyro stands. The games' own levels end their water at land.</summary>
internal static class FarSea
{
    /// <summary>The levels as they were made before 2026-12-22 (for the tests' pinned levels).</summary>
    [ThreadStatic] internal static bool Off;
    internal static bool On => !Off && TrueSpyro.On;

    /// <summary>The open water's colour as it is drawn from afar, by its area; null: the level has none.</summary>
    internal static ColorRgba? Colour(IReadOnlyList<AuthoredSurface> surfaces)
    {
        double r = 0, g = 0, b = 0, w = 0;
        foreach (var s in surfaces)
        {
            if (!IsOpen(s.NoCollision, s.Kind, s.Job, s.Group, s.Vertices)) continue;
            double area = SceneryCutter.Area(s.Vertices);
            var c = s.DistantColors ?? s.NearColors ?? [s.Color];
            r += area * c.Average(x => x.R); g += area * c.Average(x => x.G); b += area * c.Average(x => x.B); w += area;
        }
        return w <= 0 ? null : new ColorRgba((byte)Math.Round(r / w), (byte)Math.Round(g / w), (byte)Math.Round(b / w));
    }

    /// <summary>The faces as they look from afar: those that show one of the level's <paramref name="pictures"/> in that picture's
    /// colour under their own light (as Create BIN works it out, <see cref="Exporting.NativeAuthoredFarColors"/>), the others as they are.</summary>
    internal static IReadOnlyList<AuthoredSurface> Afar(IReadOnlyList<AuthoredSurface> surfaces, IReadOnlyList<RandomLevelPicture> pictures)
    {
        Dictionary<string, ColorRgba> average = new(StringComparer.Ordinal);
        foreach (var p in pictures)
            if (p.Pixels.Where(x => x.A >= 128).ToList() is { Count: > 0 } seen)
                average[p.Path] = new((byte)seen.Average(x => x.R), (byte)seen.Average(x => x.G), (byte)seen.Average(x => x.B));
        static byte Mix(byte shade, byte texture) => (byte)Math.Clamp((shade * texture + 64) / 128, 0, 255);
        return [.. surfaces.Select(s => s.DistantColors == null && s.Material?.Image is { } image && average.TryGetValue(image, out var a)
            ? s with { DistantColors = [.. (s.NearColors ?? [s.Color]).Select(c => new ColorRgba(Mix(c.R, a.R), Mix(c.G, a.G), Mix(c.B, a.B), c.A))] } : s)];
    }

    /// <summary>Whether a face is of the open water no one reaches (<see cref="TerrainMesher"/>'s apron): flat, a liquid's, not solid.</summary>
    internal static bool IsOpen(bool noCollision, AuthoredSurfaceKind? kind, SurfaceRole? job, string? group, Vector3f[] corners) =>
        noCollision && kind == null && group == null && corners.Length == 4 && job is SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava
        && corners.All(c => c.Z == corners[0].Z);
}
