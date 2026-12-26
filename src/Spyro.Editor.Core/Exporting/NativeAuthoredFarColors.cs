using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.Core.Exporting;

/// <summary>The game draws a textured face only near the camera; farther away it draws the face untextured in its
/// distant colours. Retail distant colours are the texture's own colour times the face's light, so the change is hard
/// to see. A face whose far colours were never chosen (missing, or the same as its near colours, which only modulate
/// the texture: 128 draws it as stored) would draw its shading values instead, and the edge where the texture starts
/// visibly travels with Spyro. Those faces get distant colours = texture average x near / 128
/// (<see cref="AuthoredSurface.DistantColors"/>), which the second near table takes too (<see cref="AtDistance"/>). Their
/// far colours stay as they are: the game modulates the textured
/// face with its first near-tier table (the far colours) when subdivided and when drawn whole up to 1,024 units short
/// of the near-detail distance, fading to the second table (the near colours) by that distance (USA
/// 0x80026DB8..0x80026FB4; the subdivision passes from 0x80027688 read the first table only), so the texture average
/// there would apply the texture twice (darker and more saturated, or washed out for bright textures).</summary>
public static class NativeAuthoredFarColors
{
    /// <summary>The colours of a face's second near table: what the game draws its textured face in at the near distance.
    /// By then the texture is plain grey (its far picture has sixteen palettes, one row each, from its own colours to 128:
    /// the game takes the last at the near distance, seen in the drawing commands of a built level), so the colour of the
    /// face has to come from this table. In the game's own levels it is the texture's colour times the light (median second
    /// / first table 0.52 to 0.64 for dark textures of 0.50 to 0.60, 0.73 to 0.92 for middle ones of 0.72 to 0.90; Twilight
    /// Harbor, Stone Hill, Town Square, Dry Canyon, 2026-12-21). With the light alone in it, a dark trim turned cream and
    /// grass paled a few steps away. A face whose far colours were chosen keeps its own near colours.</summary>
    internal static ColorRgba[] AtDistance(AuthoredSurface s, ColorRgba[] near) =>
        s.Material != null && s.DistantColors is { } distant && distant.Length == near.Length && (s.FarColors == null || s.FarColors.SequenceEqual(near)) ? distant : near;

    public static SceneDocument Derive(SceneDocument document, Func<AuthoredMaterial, ColorRgba?> average)
    {
        Dictionary<AuthoredMaterial, ColorRgba?> cache = [];
        // Sectors with their own distant mesh drawn always take their distant colours from it (AuthoredFarMesh.Always).
        var own = document.FarMeshes?.Where(m => m.Always).Select(m => m.Sector).ToHashSet() ?? [];
        var surfaces = document.Surfaces.Select(s =>
        {
            if (s.Material is not { } m || s.DistantColors != null) return s;
            if (s.Sector is int sector && own.Contains(sector)) return s;
            var near = s.NearColors ?? Enumerable.Repeat(s.Color, s.Vertices.Length).ToArray();
            if (s.FarColors != null && !s.FarColors.SequenceEqual(near)) return s;
            if (!cache.TryGetValue(m, out var avg)) cache[m] = avg = average(m);
            if (avg is not { } a) return s;
            static byte Mix(byte shade, byte texture) => (byte)Math.Clamp((shade * texture + 64) / 128, 0, 255);
            var distant = near.Select(c => new ColorRgba(Mix(c.R, a.R), Mix(c.G, a.G), Mix(c.B, a.B), c.A)).ToArray();
            return s with { DistantColors = distant };
        }).ToArray();
        return document with { Surfaces = surfaces };
    }

    /// <summary>The average opaque colour of a material: its own picture, or the retail texture's far (whole-tile) image.</summary>
    public static ColorRgba? Average(string originalUSA, AuthoredMaterial m)
    {
        long r = 0, g = 0, b = 0, n = 0;
        void Add(int cr, int cg, int cb) { r += cr; g += cg; b += cb; n++; }
        if (m.Image is { } path)
        {
            if (!File.Exists(path)) return null;
            foreach (var p in PngRgbaImage.ReadResizedRgba(path, 32, 32)) if (p.A >= 128) Add(p.R, p.G, p.B);
        }
        else
        {
            var source = NativeStaticTerrainTextureSource.Capture(originalUSA, m.SourceWadEntry, m.TextureId);
            var d = source.Layout.Descriptors[0];
            byte[] vram = source.CopySourceVram(), pixels = d.CopyPixels(vram), palette = d.BitsPerPixel < 16 ? d.CopyPalette(vram) : [];
            void Colour(int c) { if ((c & 0x7FFF) != 0) Add((c & 31) << 3, (c >> 5 & 31) << 3, (c >> 10 & 31) << 3); }
            int Entry(int i) => 2 * i + 1 < palette.Length ? palette[2 * i] | palette[2 * i + 1] << 8 : 0;
            for (int row = 0; row < d.PixelRowCount; row++)
                for (int k = 0; k < d.PixelRowByteLength; k++)
                {
                    int at = row * d.PixelRowByteLength + k, v = pixels[at];
                    switch (d.BitsPerPixel)
                    {
                        case 4: Colour(Entry(v & 15)); Colour(Entry(v >> 4)); break;
                        case 8: Colour(Entry(v)); break;
                        default: if (k % 2 == 0 && at + 1 < pixels.Length) Colour(v | pixels[at + 1] << 8); break;
                    }
                }
        }
        return n == 0 ? null : new ColorRgba((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
    }
}
