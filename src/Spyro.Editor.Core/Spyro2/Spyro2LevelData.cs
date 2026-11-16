using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>An object of a Spyro 2 level's object list: its place in the list, its class (+0x36, 16 bits), its position
/// in editor units (the record's world x, y, z at +0x0C/+0x10/+0x14 divided by 16), its heading byte (+0x46; 0 = +x, 64 =
/// +y), the byte at +0x50 (a gem holder's gem value: 1 red, 2 green, 5 blue, 10 gold, 25 pink; 255 none), and its whole
/// 0x58-byte record as stored (<see cref="Record"/>, kept for writing it back). <see cref="PropertiesOffset"/> is the
/// record's first word: where its own data (paths, settings) lies in sub-file 3, from the sub-file's start.</summary>
public sealed record Spyro2Object(int Index, int Class, Vector3f Position, int Heading, byte[] Record)
{
    public const int RecordBytes = 0x58;
    public int Byte50 => Record[0x50];
    /// <summary>Taken out by the editor (<see cref="Spyro2LevelWriter"/>): state 0xFD in the file, the game's state for a
    /// placed object it has killed or collected; <see cref="Position"/> then gives the place it had.</summary>
    public bool Removed => Record[0x48] == Spyro2LevelWriter.RemovedState;
    public uint PropertiesOffset => BinaryPrimitives.ReadUInt32LittleEndian(Record);
    /// <summary>The world position as stored (editor units x 16).</summary>
    public (int X, int Y, int Z) WorldPosition => (BinaryPrimitives.ReadInt32LittleEndian(Record.AsSpan(0x0C)),
        BinaryPrimitives.ReadInt32LittleEndian(Record.AsSpan(0x10)), BinaryPrimitives.ReadInt32LittleEndian(Record.AsSpan(0x14)));
    /// <summary>The gems the object is or holds (<see cref="Spyro2Classes.IsGemHolder"/>), 0 for others.</summary>
    public int Gems => !Removed && Spyro2Classes.IsGemHolder(Class) && Byte50 is 1 or 2 or 5 or 10 or 25 ? Byte50 : 0;
}

/// <summary>A Spyro 2 level as its WAD data entry stores it (USA). The entry starts with eight (offset, size) pairs, four
/// used:
/// <list type="bullet">
/// <item>sub-file 0: the level's half of texture memory (x 512-1023, 512 rows, 0x80000 bytes), then its sounds;</item>
/// <item>sub-file 1: length-prefixed blocks laid out as Year of the Dragon's (<see cref="YearOfTheDragonLevelData"/>):
/// 0 the terrain textures (count, 48-byte records: six 8-byte pictures), 1 the sectors (near and far faces; some levels'
/// sector headers are longer than Year of the Dragon's, up to 2,216 bytes in Aquaria Towers), 2 and 3 not decoded
/// (block 2 holds lists of sector numbers, block 3 is empty in 13 levels), 4 the ground kinds, 5 not decoded; then three
/// words and the collision block (Year of the Dragon's layout), then the sky (Year of the Dragon's layout: background
/// colour, parts) and further blocks not decoded;</item>
/// <item>sub-file 2: the object models (not decoded here);</item>
/// <item>sub-file 3: a 0x2C-byte header (Spyro's start: world x, y, z words, then a byte quadruple whose third byte is
/// his heading; then camera words), then length-prefixed blocks; block 8 is the object list (length, count, 0x58-byte
/// records, then spare zeroed records), block 9 the objects' own data.</item>
/// </list>
/// Read-only. Pinned to the release through <see cref="Spyro2Levels.ReadEntry"/>.</summary>
public sealed class Spyro2LevelData
{
    public const int Subfiles = 8, VramBytes = 0x80000, ObjectBlockIndex = 8, Subfile3HeaderBytes = 0x2C, MaxSectorHeaderBytes = 0x1000;
    public Spyro2Level Level { get; }
    public byte[] Vram { get; }
    public IReadOnlyList<YotdTerrainTexture> Textures { get; }
    public IReadOnlyList<YotdSector> Sectors { get; }
    public IReadOnlyList<YotdGroundKind> GroundKinds { get; }
    public IReadOnlyList<YotdCollisionTriangle> Collision { get; }
    public IReadOnlyList<Spyro2Object> Objects { get; }
    /// <summary>The sky's background colour (what the game clears the screen to behind the sky); null: no sky block found.</summary>
    public ColorRgba? SkyBackground { get; }
    /// <summary>Spyro's start in editor units (sub-file 3's first three words / 16) and heading byte (header byte 0x0E).</summary>
    public Vector3f Start { get; }
    public int StartHeading { get; }
    /// <summary>Where sub-file 3's object block lies in it (its length word), and its length: the records, then spare room.</summary>
    public int ObjectBlockOffset { get; }
    public int ObjectBlockBytes { get; }

    private Spyro2LevelData(Spyro2Level level, byte[] vram, IReadOnlyList<YotdTerrainTexture> textures, IReadOnlyList<YotdSector> sectors,
        IReadOnlyList<YotdGroundKind> kinds, IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<Spyro2Object> objects, ColorRgba? sky,
        Vector3f start, int heading, int objectBlock, int objectBytes)
    {
        Level = level; Vram = vram; Textures = textures; Sectors = sectors; GroundKinds = kinds; Collision = collision; Objects = objects;
        SkyBackground = sky; Start = start; StartHeading = heading; ObjectBlockOffset = objectBlock; ObjectBlockBytes = objectBytes;
    }

    /// <summary>Reads the level from the user's disc (checked against the release).</summary>
    public static Spyro2LevelData Read(Spyro2Disc disc, Spyro2Level level) => Parse(level, Spyro2Levels.ReadEntry(disc, level));

    /// <summary>The sub-files of a level's data entry (offset, size).</summary>
    public static (int Offset, int Size)[] Subfile(byte[] entry, string name)
    {
        if (entry.Length < 8 * Subfiles) throw new InvalidDataException($"{name}'s level file is too short.");
        var result = new (int, int)[Subfiles];
        for (int k = 0; k < Subfiles; k++)
        {
            int offset = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(8 * k)), size = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(8 * k + 4));
            if (size != 0 && (offset < 8 * Subfiles || size < 0 || (long)offset + size > entry.Length)) throw new InvalidDataException($"{name}'s level file is not laid out as the game's.");
            result[k] = (offset, size);
        }
        return result;
    }

    /// <summary>Decodes a level's WAD data entry (no release check: for tests and research).</summary>
    public static Spyro2LevelData Parse(Spyro2Level level, byte[] entry)
    {
        string name = level.Name;
        var subs = Subfile(entry, name);
        byte[] Sub(int k) => entry.AsSpan(subs[k].Offset, subs[k].Size).ToArray();
        byte[] vramFile = Sub(0), terrain = Sub(1), logic = Sub(3);
        if (vramFile.Length < VramBytes) throw new InvalidDataException($"{name}'s texture memory is missing.");
        byte[] vram = vramFile.AsSpan(0, VramBytes).ToArray();

        // Sub-file 1: textures, sectors, blocks 2 and 3, ground kinds, block 5, three words, collision, sky.
        var textures = YearOfTheDragonLevelData.ReadTextures(terrain, 0, name, out int textureBytes);
        var sectors = YearOfTheDragonLevelData.ReadSectors(terrain, textureBytes, textures.Count, name, MaxSectorHeaderBytes, out int sectorBytes);
        int at = textureBytes + sectorBytes;
        for (int k = 0; k < 2; k++) at += Length(terrain, at, name);
        var kinds = YearOfTheDragonLevelData.ReadGroundKinds(terrain, at, name, out int kindBytes);
        at += kindBytes;
        at += Length(terrain, at, name);
        var collision = YearOfTheDragonLevelData.FindCollision(terrain, at, out int collisionAt, out int collisionBytes)
            ?? throw new InvalidDataException($"{name}'s collision is not where the game keeps it.");
        if (collisionAt != at + 12) throw new InvalidDataException($"{name}'s collision is not where the game keeps it.");
        var sky = YearOfTheDragonLevelData.FindSky(terrain, collisionAt + collisionBytes);

        // Sub-file 3: the start and the object list.
        var (objects, objectBlock, objectBytes) = ReadObjects(logic, name);
        if (logic.Length < Subfile3HeaderBytes) throw new InvalidDataException($"{name}'s object file is too short.");
        Vector3f start = new(I32(logic, 0) / 16f, I32(logic, 4) / 16f, I32(logic, 8) / 16f);
        return new(level, vram, textures, sectors, kinds, collision, objects, sky, start, logic[0x0E], objectBlock, objectBytes);
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    /// <summary>A length-prefixed block's length (4: an empty block), checked to lie inside the file.</summary>
    private static int Length(byte[] b, int at, string name)
    {
        if (at < 0 || at + 4 > b.Length) throw new InvalidDataException($"{name}'s terrain file ends early.");
        int length = I32(b, at);
        if (length < 4 || length % 4 != 0 || (long)at + length > b.Length) throw new InvalidDataException($"{name}'s terrain file is not laid out as the game's.");
        return length;
    }

    /// <summary>Sub-file 3's blocks after its header: (offset of the length word, length).</summary>
    internal static List<(int At, int Length)> Blocks(byte[] logic, string name)
    {
        List<(int, int)> list = [];
        for (int o = Subfile3HeaderBytes; o + 8 <= logic.Length;)
        {
            int length = I32(logic, o);
            if (length < 4 || (long)o + length > logic.Length) break;
            list.Add((o, length));
            o += length;
        }
        if (list.Count <= ObjectBlockIndex) throw new InvalidDataException($"{name}'s object file is not laid out as the game's.");
        return list;
    }

    /// <summary>The object list: sub-file 3's block 8 (length, count, 0x58-byte records).</summary>
    internal static (List<Spyro2Object> Objects, int At, int Length) ReadObjects(byte[] logic, string name)
    {
        var (at, length) = Blocks(logic, name)[ObjectBlockIndex];
        int count = I32(logic, at + 4);
        if (count < 0 || 8L + (long)count * Spyro2Object.RecordBytes > length) throw new InvalidDataException($"{name}'s object list is malformed.");
        List<Spyro2Object> list = new(count);
        for (int i = 0; i < count; i++)
        {
            byte[] r = logic.AsSpan(at + 8 + i * Spyro2Object.RecordBytes, Spyro2Object.RecordBytes).ToArray();
            int x = I32(r, 0x0C), y = I32(r, 0x10), z = I32(r, 0x14);
            if (r[0x48] == Spyro2LevelWriter.RemovedState) z += Spyro2LevelWriter.RemovedDrop;
            list.Add(new(i, BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)), new(x / 16f, y / 16f, z / 16f), r[0x46], r));
        }
        return (list, at, length);
    }

    /// <summary>A texture's full-detail picture (64x64; its four close-up quarters), as the Year of the Dragon reader
    /// makes it.</summary>
    public Rgba32[] Picture(int texture) => YearOfTheDragonLevelData.Picture(Vram, Textures[texture]);

    /// <summary>A see-through texture's picture (water, glass, glows: <see cref="YotdTerrainTexture.SeeThrough"/>) with each
    /// texel's alpha as Spyro 2 draws it: 0 never (0x0000), 128 blended (bit 15), 255 solid.</summary>
    public Rgba32[] SeeThroughPicture(int texture) => YearOfTheDragonLevelData.Picture(Vram, Textures[texture], seeThrough: true);

    /// <summary>One of a texture's six pictures (side x side).</summary>
    public Rgba32[] Picture(YotdTextureQuad quad, int side) => YearOfTheDragonLevelData.Picture(Vram, quad, side);

    /// <summary>The gems the level's objects are and hold (loose gems and the gem holders' values).</summary>
    public int PlacedGems => Objects.Sum(o => o.Gems);
}
