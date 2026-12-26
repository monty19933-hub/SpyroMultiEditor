using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;

/// <summary>A picture is the same picture at every distance: the far tile is drawn whole, and the four quarters and the sixteen
/// close tiles, put back in the order of the game's own textures (row by row), must show what it shows.</summary>
static class PictureOrder
{
    public static void Check(Action<bool, string> check)
    {
        // One texture in the game's own layout: far tile with sixteen distance palettes, four quarters, sixteen close tiles.
        byte[] list = new byte[8 + 184];
        BinaryPrimitives.WriteInt32LittleEndian(list, list.Length);
        BinaryPrimitives.WriteInt32LittleEndian(list.AsSpan(4), 1);
        void Descriptor(int i, int u, int v, int clut, int side, byte page)
        {
            int at = 8 + i * 8;
            list[at] = (byte)u; list[at + 1] = (byte)v; BinaryPrimitives.WriteUInt16LittleEndian(list.AsSpan(at + 2), (ushort)clut);
            list[at + 4] = (byte)(u + side - 1); list[at + 5] = (byte)v; list[at + 6] = page; list[at + 7] = 0x80;
        }
        const int clut = 200 << 6 | 48;
        for (int i = 0; i < 3; i++) Descriptor(i, 0, 0, 40, 32, 0x08);
        for (int q = 0; q < 4; q++) Descriptor(3 + q, 32 + 32 * q, 32, clut, 32, 0x88);
        for (int k = 0; k < 16; k++) Descriptor(7 + k, 32 * (k % 8), 100 + 32 * (k / 8), clut, 32, 0x88);
        byte[] vram = new byte[0x80000];
        for (int i = 0; i < vram.Length; i++) vram[i] = (byte)(i * 7 + (i >> 10) * 13);
        // Sixteen plain patches, each its own colour.
        Rgba32 Patch(int x, int y) => new((byte)(24 + 64 * x), (byte)(24 + 64 * y), (byte)((x + y) % 2 * 160 + 40), 255);
        Rgba32[] Picture(int side) => [.. Enumerable.Range(0, side * side).Select(i => Patch(i % side * 4 / side, i / side * 4 / side))];
        byte[] written = NativeTerrainTextureImageWriter.Write(vram, list,
            new Dictionary<int, NativeTerrainTextureImageWriter.Image> { [0] = new(Picture(64), Picture(128)) });
        var d = NativeTerrainTextureImageWriter.Records(list)[0]!.Descriptors;
        (int, int, int) Colour(int at) { ushort c = BinaryPrimitives.ReadUInt16LittleEndian(written.AsSpan(at)); return ((c & 31) << 3, (c >> 5 & 31) << 3, (c >> 10 & 31) << 3); }
        (int, int, int) Texel(int tile, int x, int y)
        {
            var t = d[tile];
            if (tile > 2) return Colour(t.PaletteByteOffset + 2 * written[t.PixelByteOffset + y * 1024 + x]);
            byte pair = written[t.PixelByteOffset + y * 1024 + x / 2];
            return Colour(t.PaletteByteOffset + 2 * ((x & 1) == 0 ? pair & 15 : pair >> 4));
        }
        bool Near((int R, int G, int B) a, (int R, int G, int B) b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= 48;
        int quarters = 0, tiles = 0;
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                var far = Texel(0, x * 8 + 4, y * 8 + 4);
                if (Near(far, Texel(3 + y / 2 * 2 + x / 2, x % 2 * 16 + 8, y % 2 * 16 + 8))) quarters++;
                if (Near(far, Texel(7 + y * 4 + x, 16, 16))) tiles++;
            }
        check(quarters == 16, $"a picture's four quarters show near what its far tile shows ({quarters} of 16 patches in place)");
        check(tiles == 16, $"and so do its sixteen close tiles ({tiles} of 16)");
    }
}
