using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Imports Summer Forest's water spray sprite from the Spyro 2 disc selected for Create BIN.</summary>
internal static class NativeSwimSpray
{
    internal const int Width = 32, Height = 32, PixelRowBytes = Width / 2, PaletteBytes = 32;
    internal const int PacketWords = 10;
    internal sealed record Art(ushort[] Pixels, ushort[] Palette);

    // Both of Summer Forest's waterline particles use sprite 46. These are its texel and palette
    // coordinates in the level's right-half upload, read from its descriptor (0x80126684).
    private static readonly (int X, int Y, int ClutX, int ClutY) SummerForestSpray = (152, 64, 480, 91);

    internal static Art Source(string spyro2Image)
    {
        var forest = Spyro2Levels.Find("Summer Forest");
        byte[] entry = Spyro2Levels.ReadEntry(new Spyro2Disc(spyro2Image), forest);
        var (offset, length) = Spyro2LevelData.Subfile(entry, forest.Name)[0];
        if (length < UniversalVramAllocator.ImageBytes)
            throw new InvalidDataException("Summer Forest's texture upload is incomplete.");
        var (pixels, palette) = SinkProgram.Sprite(entry.AsSpan(offset, UniversalVramAllocator.ImageBytes), SummerForestSpray);
        if (pixels.All(word => word == 0) || palette[0] != 0 || palette.Skip(1).All(colour => (colour & 0x8000) == 0))
            throw new InvalidDataException("Summer Forest's translucent water spray sprite is missing.");
        return new(pixels, palette);
    }

    internal static (byte[] Overlay, byte[] Data)? Install(Art art, string originalUsa, LevelDefinition level, byte[] exe,
        byte[] overlay, byte[] data)
    {
        if (NativeSwimming.InstalledController(exe, level.LevelId, overlay) is not { } controller)
            return null;
        int mode = checked((int)(controller.Mode - UniversalOverlay.Base));
        if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(mode + NativeSwimming.SprayTexturePaletteOffset)) != 0)
            return (overlay, data);

        var ownership = NativeTexturePageOwnershipScanner.ScanExcludingResidentClasses(originalUsa, level, new HashSet<int>(), data);
        if (!ownership.AllConsumerClosureComplete)
            return null;
        var allocator = new UniversalVramAllocator(ownership.ProtectedRanges.Select(range => ((long)range.Offset, range.Length)));
        if (allocator.Rectangle(PixelRowBytes, Height) is not { } pixels || allocator.Clut(PaletteBytes) is not { } palette)
            return null;

        byte[] levelBytes = (byte[])data.Clone();
        var vram = new UniversalLevelData(levelBytes).Vram();
        const int RowBytes = UniversalVramAllocator.RowBytes;
        for (int row = 0; row < Height; row++)
        {
            var target = vram.Slice((pixels.Y + row) * RowBytes + pixels.X, PixelRowBytes);
            for (int word = 0; word < PixelRowBytes / 2; word++)
                BinaryPrimitives.WriteUInt16LittleEndian(target[(2 * word)..], art.Pixels[row * (PixelRowBytes / 2) + word]);
        }
        var clut = vram.Slice(palette.Y * RowBytes + palette.X, PaletteBytes);
        for (int word = 0; word < PaletteBytes / 2; word++)
            BinaryPrimitives.WriteUInt16LittleEndian(clut[(2 * word)..], art.Palette[word]);

        var (uvPalette, uvPage) = SinkProgram.SprayWords((pixels.X / 2, pixels.Y), (palette.X / 2, palette.Y));
        byte[] program = (byte[])overlay.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(program.AsSpan(mode + NativeSwimming.SprayTexturePaletteOffset), uvPalette);
        BinaryPrimitives.WriteUInt32LittleEndian(program.AsSpan(mode + NativeSwimming.SprayTexturePageOffset), uvPage);
        return (program, levelBytes);
    }
}
