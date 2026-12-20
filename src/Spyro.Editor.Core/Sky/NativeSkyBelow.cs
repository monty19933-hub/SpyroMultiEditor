using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Sky;

/// <summary>Paints a native sky below the horizon in one colour (a level's ground colour).
/// <para>Why: the game cuts the tiles nearest the camera into sixteen pieces and the next ones into four (USA face pass
/// 0x80026D00..0x80026D30: a corner nearer than 0x140 depth, or the four depths adding up to less than 0x2000), and where
/// a sixteen-piece tile meets a four-piece one the extra corners of the finer tile do not land exactly on the coarser
/// tile's edge on screen. The hairline gaps that leaves (measured in the emulator: a generated level of 128-unit tiles,
/// 23-28 a frame; 256-unit tiles, 5; Artisans' own ground, 3) show whatever is behind the ground. Below the horizon that
/// is the sky block's background colour (bytes 4-6, the colour the screen is cleared to: the game's skies reach only a
/// little below the horizon), e.g. Artisans' light green (80,184,64), Dry Canyon's orange. Painted the ground's colour,
/// a gap no longer shows the sky.</para>
/// <para>Colour entries are shared by corners. Only entries used entirely below the skyline
/// are eligible for the ground tint. Open skies keep their original background and receive
/// a separate lower layer when exported for generated terrain.</para></summary>
public static class NativeSkyBelow
{
    /// <summary>Elevation (degrees) from which the sky starts to take the ground's colour, and where it is all ground.</summary>
    public const double FromDegrees = -2, FullDegrees = -8;

    /// <summary>The sky block with every colour below the horizon moved to <paramref name="ground"/>; how many colour
    /// entries changed and how many were left because corners above and below the horizon share them.</summary>
    public static (byte[] Block, int Painted, int Shared) Paint(byte[] block, ColorRgba ground, double fromDegrees = FromDegrees, double fullDegrees = FullDegrees)
    {
        if (!Exporting.Spyro1SkyBlockAnalyzer.IsValidStandaloneSkyBlock(block))
            throw new InvalidDataException("This is not a native sky block.");
        byte[] result = (byte[])block.Clone();
        int parts = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(8));
        int painted = 0, shared = 0;
        for (int p = 0; p < parts; p++)
        {
            int at = 4 + BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(12 + 4 * p));
            short S(int o) => BinaryPrimitives.ReadInt16LittleEndian(block.AsSpan(at + o));
            ushort U(int o) => BinaryPrimitives.ReadUInt16LittleEndian(block.AsSpan(at + o));
            int ox = S(8), oy = S(10), oz = S(14), vertices = U(12), triangles = U(16), colors = U(18);
            int vt = at + 24, ct = vt + 4 * vertices, pt = ct + 4 * colors;
            if (pt + 8 * triangles > block.Length) throw new InvalidDataException("A sky part runs past its block.");
            double Elevation(int index)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(vt + 4 * index));
                int vx = ox - (int)((w >> 10) & 0x7FF), vy = oy - (int)(w & 0x3FF), vz = oz + (int)(w >> 21);
                // World axes: X = vz, Y = -vx, Z = -vy (see NativeSkyPreview).
                return Math.Atan2(-vy, Math.Sqrt((double)vz * vz + (double)vx * vx)) * 180 / Math.PI;
            }
            // A lower corner also shades the upper portion of its triangle. Preserve all
            // three entries if any of its corners reaches the visible skyline.
            var highest = new double[colors];
            Array.Fill(highest, double.NegativeInfinity);
            for (int t = 0; t < triangles; t++)
            {
                uint v = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(pt + 8 * t));
                uint c = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(pt + 8 * t + 4));
                int[] vs = [(int)(v & 0x3FC) / 4, (int)((v >> 10) & 0x3FC) / 4, (int)(v >> 20) / 4];
                int[] cs = [(int)(c & 0x3FC) / 4, (int)((c >> 10) & 0x3FC) / 4, (int)(c >> 20) / 4];
                for (int k = 0; k < 3; k++)
                    if (vs[k] >= vertices || cs[k] >= colors) throw new InvalidDataException("A sky triangle names a corner or colour its part does not have.");
                double top = vs.Max(Elevation);
                for (int k = 0; k < 3; k++)
                    highest[cs[k]] = Math.Max(highest[cs[k]], top >= fromDegrees ? top : Elevation(vs[k]));
            }
            for (int i = 0; i < colors; i++)
            {
                if (double.IsNegativeInfinity(highest[i]) || highest[i] >= fromDegrees)
                {
                    if (!double.IsNegativeInfinity(highest[i]) && highest[i] >= fromDegrees && LowestUse(i) < fromDegrees) shared++;
                    continue;
                }
                double share = Math.Clamp((fromDegrees - highest[i]) / (fromDegrees - fullDegrees), 0, 1);
                int o = ct + 4 * i;
                result[o] = Mix(block[o], ground.R, share); result[o + 1] = Mix(block[o + 1], ground.G, share); result[o + 2] = Mix(block[o + 2], ground.B, share);
                painted++;
            }
            double LowestUse(int colour)
            {
                double low = double.PositiveInfinity;
                for (int t = 0; t < triangles; t++)
                {
                    uint v = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(pt + 8 * t));
                    uint c = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(pt + 8 * t + 4));
                    int[] vs = [(int)(v & 0x3FC) / 4, (int)((v >> 10) & 0x3FC) / 4, (int)(v >> 20) / 4];
                    int[] cs = [(int)(c & 0x3FC) / 4, (int)((c >> 10) & 0x3FC) / 4, (int)(c >> 20) / 4];
                    for (int k = 0; k < 3; k++) if (cs[k] == colour) low = Math.Min(low, Elevation(vs[k]));
                }
                return low;
            }
        }
        // The background: what the screen shows where no sky triangle reaches, which is most of the sky below the horizon.
        result[4] = ground.R; result[5] = ground.G; result[6] = ground.B;
        return (result, painted, shared);
    }

    /// <summary>Keep the original clearing colour where an open sky uses it above the
    /// horizon. In that case draw the ground colour below the skyline as a separate layer.</summary>
    internal static byte[] ForTerrain(byte[] block, ColorRgba ground)
    {
        var painted = Paint(block, ground).Block;
        if (painted.AsSpan(4, 3).SequenceEqual(block.AsSpan(4, 3))) return painted;
        // Full skies already hide the clear colour. Avoid extra parts in those levels.
        var view = new SkyCanvas(144, 72);
        foreach (var t in NativeSkyPreview.Triangles(block))
            view.Draw(t.A, t.B, t.C, (_, _, _) => (0f, 0f, 0f), inOrder: true);
        if (Enumerable.Range(0, view.Width * view.Height / 2).All(view.Covered)) return painted;

        // An open skyline depends on the original clear colour, including when a custom
        // sky has too many parts for a backing layer. Keep an existing lower sky if full.
        block.AsSpan(4, 4).CopyTo(painted.AsSpan(4));
        int lower = (view.Height / 2 + 4) * view.Width;
        if (Enumerable.Range(lower, view.Width * view.Height - lower).All(view.Covered)) return painted;
        var under = NativeSkyBuilder.LowerHemisphere((block[4], block[5], block[6]), (ground.R, ground.G, ground.B));
        var result = Backed(painted, under, 254);
        return Exporting.Spyro1SkyBlockAnalyzer.IsValidStandaloneSkyBlock(result) ? result : painted;
    }

    /// <summary>An optional final export pass. A level with no replaceable sky, a full
    /// part table or too little padding or free memory keeps its completed entry.</summary>
    internal static (byte[] Entry, int Growth) BackSequel(byte[] entry, ColorRgba ground, int padding, int spare,
        Func<byte[]> read, Func<byte[], byte[]> replace)
    {
        int budget = Math.Min(padding, spare);
        if (budget < SequelBand.Value.Length - 12) return (entry, 0);
        try
        {
            var sky = read();
            var adapted = ForSequel(sky, ground, budget);
            if (adapted != sky)
            {
                var backed = replace(adapted);
                if (backed.Length == entry.Length) return (backed, adapted.Length - sky.Length);
            }
        }
        catch (InvalidDataException) { /* This optional sky must never displace an existing layout. */ }
        return (entry, 0);
    }

    // The sequels also use the clear colour for distance fog. Leave it unchanged.
    // Only cover the below-horizon band seen through the ground at walking height.
    // Store this layer in spare space in the terrain file without moving any subfile.
    internal static byte[] ForSequel(byte[] sky, ColorRgba ground, int budget)
    {
        if (budget < 1) return sky;
        var strip = SequelBand.Value;
        if (strip.Length - 12 > budget) return sky;
        var under = (byte[])strip.Clone();
        // In a sequel sky the colour table follows the 20-byte part header and vertices.
        for (int i = 0; i < Read(under, 8); i++)
        {
            int part = 4 + Read(under, 12 + i * 4);
            int colors = part + 20 + 4 * under[part + 12];
            for (int j = 0; j < under[part + 13]; j++)
            {
                int at = colors + j * 4;
                if (under[at] == 0) sky.AsSpan(4, 3).CopyTo(under.AsSpan(at));
                else { under[at] = ground.R; under[at + 1] = ground.G; under[at + 2] = ground.B; }
            }
        }
        return Backed(sky, under, Spyro1SkyConvert.MaxParts);
    }

    // Convert this geometry only once. Black denotes the horizon, white the floor.
    private static readonly Lazy<byte[]> SequelBand = new(() => Spyro1SkyConvert.ToSpyro2(
        NativeSkyBuilder.LowerHemisphere((0, 0, 0), (255, 255, 255), bandOnly: true)).Block);

    private static int Read(byte[] bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));

    private static byte[] Backed(byte[] painted, byte[] under, int limit)
    {
        int original = Read(painted, 8), added = Read(under, 8);
        if (original + added > limit) return painted;
        // Part offsets are relative to the background word. Keep all original parts in
        // their original order after the backing layer, including any alignment padding.
        byte[] result = new byte[under.Length + painted.Length - 12];
        void Write(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), value);
        Write(0, result.Length);
        painted.AsSpan(4, 4).CopyTo(result.AsSpan(4));
        Write(8, original + added);
        int header = 12 + 4 * (original + added);
        under.AsSpan(12 + 4 * added).CopyTo(result.AsSpan(header));
        painted.AsSpan(12 + 4 * original).CopyTo(result.AsSpan(under.Length + 4 * original));
        for (int i = 0; i < added; i++) Write(12 + 4 * i, Read(under, 12 + 4 * i) + 4 * original);
        for (int i = 0; i < original; i++) Write(12 + 4 * (added + i), Read(painted, 12 + 4 * i) + under.Length - 12);
        return result;
    }

    private static byte Mix(byte from, byte to, double share) => (byte)Math.Round(from + (to - from) * share);
}
