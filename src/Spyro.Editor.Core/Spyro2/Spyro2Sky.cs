using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A Spyro 2 sky as the level file stores it: the block's bytes, its background colour (what the screen is
/// cleared to; the game also fades distant ground towards it), its parts and its triangles in the game's axes (X east,
/// Y north, Z up, each corner 1,024 units from the viewer), with their corner colours.</summary>
public sealed record Spyro2SkyData(byte[] Block, ColorRgba Background, int Parts, IReadOnlyList<NativeSkyTriangle> Triangles)
{
    public int Bytes => Block.Length;
}

/// <summary>Spyro 2: Ripto's Rage! (USA) skies. Each level's terrain file (sub-file 1 of its data entry) holds its sky
/// after the collision block, laid out as Year of the Dragon's:
/// <list type="bullet">
/// <item>[length][background RGB0][part count n][n offsets from the background word]; at load the game copies the
/// background colour to 0x800681C0, the count to 0x800681B8 and turns the offsets into pointers (0x8001C5EC; the array
/// at 0x800681BC);</item>
/// <item>a part: a 0x14-byte header (+0 s16 centre y, +2 s16 centre z, +4 s16 the cosine limit for culling, +6 s16
/// centre x; +8 s16 offset y, +10 s16 offset z, +12 vertex count, +13 colour count, +14 s16 offset x, +16 strip-stream
/// bytes, +18 strip-head bytes), then the vertices (32-bit: x in bits 21-31, y in 10-20, z in 0-9), the colours
/// (R, G, B, 0x30), the strip heads (32-bit: bits 0-2 extra triangles, 3-9, 10-16, 17-23 colour indices, 24-31 the first
/// vertex) and the strip stream (16-bit: the first entry gives the second and third vertices, each extra one a vertex,
/// a colour and in bit 15 a fan flag);</item>
/// <item>a corner's direction is (offset x + x, y - offset y, z - offset z), Z up; every release sky lies on a sphere
/// of radius 1,024 around the viewer.</item>
/// </list>
/// The sky has no textures. All 29 release skies decode exactly (2.9-25.7 KB, 21-55 parts). A level is given another
/// level's sky by replacing its sky block with the other's (<see cref="Replace"/>): the blocks after it move with it,
/// and so do the level's later sub-files in memory, so a larger sky costs the level free memory.</summary>
public static class Spyro2Sky
{
    public const int PartHeaderBytes = 0x14;

    /// <summary>The sky block in a level's terrain file: where its length word lies and its length.</summary>
    public static (int At, int Length) Locate(byte[] terrain, string name)
    {
        var textures = YearOfTheDragonLevelData.ReadTextures(terrain, 0, name, out int textureBytes);
        _ = YearOfTheDragonLevelData.ReadSectors(terrain, textureBytes, textures.Count, name, Spyro2LevelData.MaxSectorHeaderBytes, out int sectorBytes);
        int at = textureBytes + sectorBytes;
        for (int k = 0; k < 2; k++) at += Length(terrain, at, name);
        _ = YearOfTheDragonLevelData.ReadGroundKinds(terrain, at, name, out int kindBytes);
        at += kindBytes;
        at += Length(terrain, at, name);
        if (YearOfTheDragonLevelData.FindCollision(terrain, at, out int collisionAt, out int collisionBytes) is null)
            throw new InvalidDataException($"{name}'s collision is not where the game keeps it.");
        for (int o = collisionAt + collisionBytes; o + 16 <= terrain.Length; o += 4)
        {
            int size = BinaryPrimitives.ReadInt32LittleEndian(terrain.AsSpan(o)), n = BinaryPrimitives.ReadInt32LittleEndian(terrain.AsSpan(o + 8));
            if (n is < 1 or > 255 || BinaryPrimitives.ReadInt32LittleEndian(terrain.AsSpan(o + 12)) != 8 + 4 * n || size is < 32 or > 0x20000 || size % 4 != 0 || (long)o + size > terrain.Length || terrain[o + 7] != 0) continue;
            if (TryDecode(terrain.AsSpan(o, size).ToArray(), out _)) return (o, size);
        }
        throw new InvalidDataException($"{name}'s sky is not where the game keeps it.");
    }

    /// <summary>The sky of a level's data entry.</summary>
    public static Spyro2SkyData Read(Spyro2Level level, byte[] entry)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var (at, length) = Locate(terrain, level.Name);
        return Decode(terrain.AsSpan(at, length).ToArray());
    }

    /// <summary>The sky of a level of the user's disc (checked against the release).</summary>
    public static Spyro2SkyData Read(Spyro2Disc disc, Spyro2Level level) => Read(level, Spyro2Levels.ReadEntry(disc, level));

    /// <summary>Decodes a sky block (throws <see cref="InvalidDataException"/> when it is not one).</summary>
    public static Spyro2SkyData Decode(byte[] block) =>
        TryDecode(block, out var sky) ? sky! : throw new InvalidDataException("This is not a Spyro 2 sky.");

    private static bool TryDecode(byte[] b, out Spyro2SkyData? sky)
    {
        sky = null;
        if (b.Length < 16) return false;
        int size = I32(b, 0), n = I32(b, 8);
        if (size != b.Length || n is < 1 or > 255 || 12 + 4 * n > size || b[7] != 0) return false;
        List<NativeSkyTriangle> triangles = [];
        for (int p = 0; p < n; p++)
        {
            int offset = I32(b, 12 + 4 * p), next = p + 1 < n ? I32(b, 16 + 4 * p) : size - 4;
            int a = 4 + offset;
            if (offset < 8 + 4 * n || next <= offset || a + PartHeaderBytes > size) return false;
            int oy = I16(b, a + 8), oz = I16(b, a + 10), vertices = b[a + 12], colours = b[a + 13], ox = I16(b, a + 14);
            int stream = U16(b, a + 16), heads = U16(b, a + 18);
            int vertexAt = a + PartHeaderBytes, colourAt = vertexAt + 4 * vertices, head = colourAt + 4 * colours, s = head + heads, end = s + stream;
            if (vertices == 0 || colours == 0 || heads % 4 != 0 || end > size || ((end + 3) & ~3) != 4 + next) return false;
            SkyVector Corner(int v)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(vertexAt + 4 * v));
                return new(ox + (int)(w >> 21), (int)((w >> 10) & 0x7FF) - oy, (int)(w & 0x3FF) - oz);
            }
            Rgba32 Colour(int c) => new(b[colourAt + 4 * c], b[colourAt + 4 * c + 1], b[colourAt + 4 * c + 2], 255);
            void Add(int[] vi, int[] ci)
            {
                if (vi[0] == vi[1] || vi[1] == vi[2] || vi[0] == vi[2]) return;
                triangles.Add(new(Corner(vi[0]), Corner(vi[1]), Corner(vi[2]), Colour(ci[0]), Colour(ci[1]), Colour(ci[2]), p));
            }
            while (s < end)
            {
                if (head + 4 > colourAt + 4 * colours + heads) return false;
                uint init = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(head)); head += 4;
                int ext = U16(b, s), extra = (int)(init & 7);
                int[] vi = [(int)(init >> 24), ext & 0xFF, ext >> 8], ci = [(int)(init >> 3) & 0x7F, (int)(init >> 10) & 0x7F, (int)(init >> 17) & 0x7F];
                if (vi.Any(v => v >= vertices) || ci.Any(c => c >= colours)) return false;
                Add(vi, ci);
                for (int k = 0; k < extra; k++)
                {
                    s += 2;
                    if (s + 2 > end) return false;
                    ext = U16(b, s);
                    vi[2] = ext & 0xFF; ci[2] = (ext >> 8) & 0x7F;
                    if (vi[2] >= vertices || ci[2] >= colours) return false;
                    Add(vi, ci);
                    if ((ext >> 15) != 0) { vi[1] = vi[0]; ci[1] = ci[0]; }
                    vi[0] = vi[2]; ci[0] = ci[2];
                }
                s += 2;
            }
            if (s != end || head != colourAt + 4 * colours + heads) return false;
        }
        sky = new(b, new ColorRgba(b[4], b[5], b[6]), n, triangles);
        return true;
    }

    /// <summary>The sky as a 360° panorama <paramref name="width"/> pixels wide (middle facing +X, top straight up),
    /// drawn in the game's order, with the background colour where no triangle reaches: what the editor's view shows
    /// behind the level.</summary>
    public static SkyImage Render(Spyro2SkyData sky, int width = 1024)
    {
        var canvas = new SkyCanvas(width, width / 2);
        foreach (var t in sky.Triangles)
            canvas.Draw(t.A, t.B, t.C, (wa, wb, wc) => (
                (float)(t.ColorA.R * wa + t.ColorB.R * wb + t.ColorC.R * wc),
                (float)(t.ColorA.G * wa + t.ColorB.G * wb + t.ColorC.G * wc),
                (float)(t.ColorA.B * wa + t.ColorB.B * wb + t.ColorC.B * wc)), inOrder: true);
        var pixels = new Rgba32[canvas.Width * canvas.Height];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = canvas.Covered(i)
                ? new(SkyPanorama.Byte(canvas.Color[i * 3]), SkyPanorama.Byte(canvas.Color[i * 3 + 1]), SkyPanorama.Byte(canvas.Color[i * 3 + 2]), 255)
                : new(sky.Background.R, sky.Background.G, sky.Background.B, 255);
        return new SkyImage(canvas.Width, canvas.Height, pixels);
    }

    /// <summary>Where block 3 of a level's terrain file lies (its length word) and its length: which sky parts the game draws
    /// from where (a tree of 2,048-unit cells, 0x80048D18; the visibility bytes at 0x1F8003C0, one a part; 16 levels have one,
    /// the others draw every part).</summary>
    public static (int At, int Length) SkyPartsBlock(byte[] terrain, string name)
    {
        var textures = YearOfTheDragonLevelData.ReadTextures(terrain, 0, name, out int textureBytes);
        _ = YearOfTheDragonLevelData.ReadSectors(terrain, textureBytes, textures.Count, name, Spyro2LevelData.MaxSectorHeaderBytes, out int sectorBytes);
        int at = textureBytes + sectorBytes;
        at += Length(terrain, at, name);
        return (at, Length(terrain, at, name));
    }

    /// <summary>A terrain file whose block 3 draws every sky part from everywhere (the level's own lists name its own sky's
    /// parts: another sky's would be left out from places), at the block's own length (the blocks after it stay where they
    /// were: a homeworld's doorway table must not move down). The same file when the level has no such block.</summary>
    internal static void DrawEveryPart(byte[] terrain, string name)
    {
        var (at, length) = SkyPartsBlock(terrain, name);
        if (length <= 4) return;
        byte[] all = Spyro2TerrainCompiler.AllSkyParts();
        if (all.Length > length) throw new InvalidDataException($"{name}'s list of the sky parts it draws is too short to draw them all.");
        terrain.AsSpan(at + 4, length - 4).Clear();
        all.AsSpan(4).CopyTo(terrain.AsSpan(at + 4));
    }

    /// <summary>A level's data entry with its sky replaced by <paramref name="block"/> (a Spyro 2 sky block): sub-file 1
    /// keeps everything before and after its sky, moved by the difference in size; it keeps its stored size when the
    /// result fits (zeros after it, as the release's), else grows by whole 2,048-byte sectors and the later sub-files
    /// move, with the model registrations at 0x40 (entry offsets into sub-file 2). The entry is never smaller than
    /// before. Where the level lists which sky parts it draws from where (block 3), every part of the new sky is drawn from
    /// everywhere (<see cref="DrawEveryPart"/>).</summary>
    public static byte[] Replace(Spyro2Level level, byte[] entry, byte[] block)
    {
        _ = Decode(block);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var (at1, size1) = subs[1];
        byte[] terrain = entry.AsSpan(at1, size1).ToArray();
        var (skyAt, skyLength) = Locate(terrain, level.Name);
        if (terrain.AsSpan(skyAt, skyLength).SequenceEqual(block)) return entry;
        int kept = Spyro2Memory.Kept(terrain);
        if (kept < skyAt + skyLength) throw new InvalidDataException($"{level.Name}'s terrain file ends inside its sky.");
        int newKept = kept - skyLength + block.Length;
        int newSize = Math.Max(size1, (newKept + 2047) / 2048 * 2048);
        byte[] newTerrain = new byte[newSize];
        terrain.AsSpan(0, skyAt).CopyTo(newTerrain);
        block.CopyTo(newTerrain, skyAt);
        terrain.AsSpan(skyAt + skyLength, kept - skyAt - skyLength).CopyTo(newTerrain.AsSpan(skyAt + block.Length));
        DrawEveryPart(newTerrain, level.Name);
        int growth = newSize - size1;
        byte[] result = new byte[entry.Length + growth];
        entry.AsSpan(0, at1).CopyTo(result);
        newTerrain.CopyTo(result, at1);
        entry.AsSpan(at1 + size1).CopyTo(result.AsSpan(at1 + newSize));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 1 + 4), newSize);
        if (growth == 0) return result;
        for (int k = 0; k < Spyro2LevelData.Subfiles; k++)
            if (k != 1 && subs[k].Size != 0 && subs[k].Offset > at1)
                BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * k), subs[k].Offset + growth);
        // The model registrations (0x40: entry offsets into sub-file 2, 0 ends) move with sub-file 2.
        foreach (var (slot, _, offset) in Spyro2Models.Registered(entry))
        {
            if (offset < at1 + size1) throw new InvalidDataException($"{level.Name}'s models are not where the game keeps them.");
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(Spyro2Models.RegistrationOffsets + 4 * slot), offset + growth);
        }
        return result;
    }

    /// <summary>A length-prefixed block's length (4: an empty block), checked to lie inside the file.</summary>
    private static int Length(byte[] b, int at, string name)
    {
        if (at < 0 || at + 4 > b.Length) throw new InvalidDataException($"{name}'s terrain file ends early.");
        int length = I32(b, at);
        if (length < 4 || length % 4 != 0 || (long)at + length > b.Length) throw new InvalidDataException($"{name}'s terrain file is not laid out as the game's.");
        return length;
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static int I16(byte[] b, int at) => BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(at));
    private static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
}
