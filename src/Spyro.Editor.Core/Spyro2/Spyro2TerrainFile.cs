using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>One sector of a Spyro 2 level's terrain exactly as stored (block 1 of sub-file 1), split into its parts so it
/// can be changed and written back. The 0x1C-byte header (USA, read by the near-sector pass at 0x80024620 and rewritten
/// for moving sectors at 0x8003C310):
/// <list type="bullet">
/// <item>+0 centre y, +2 centre x (editor units), +4 the radius (12 bits, editor units) and flags (bits 12-15: 0x1000
/// heights in quarter units instead of 2 units; 0x2000 is set on most of Shady Oasis's and Mystic Marsh's sectors,
/// whose collision lies one unit above the drawn ground; the others are not decoded), +6 centre z;</item>
/// <item>+8 origin y, +10 origin x, +12 a halfword not decoded (kept), +14 origin z (editor units);</item>
/// <item>+0x10 far vertex, colour and face counts, a byte kept as stored, +0x14 near vertex, colour and face counts and
/// where the near data starts (in words after the header: the far data's size);</item>
/// <item>+0x18 four bytes the game fills at run time (0xFF in the file).</item>
/// </list>
/// Then the far mesh (vertices, colours, 8-byte faces) and the near mesh (vertices packed x&lt;&lt;21 | y&lt;&lt;10 | z: x and y
/// in editor units from the origin, z in steps of 2 units, or of a quarter unit with flag 0x1000; then the near and the
/// far colour of each colour slot; then 16-byte faces: four vertex indices, four colour indices, a word the near pass
/// does not read, the texture (7 bits; bit 7 and the flags' low two bits are a depth bias), the flags (bit 2: the front
/// is the clockwise side; bit 3: two-sided; bits 4-5: which corner of the texture a triangle leaves out) and a halfword
/// the near pass does not read).</summary>
public sealed class Spyro2Sector
{
    public const int HeaderBytes = 0x1C, FineHeights = 0x1000, RadiusMask = 0xFFF;
    public int Number { get; }
    public byte[] Header { get; }
    public uint[] FarVertices { get; set; }
    public uint[] FarColours { get; set; }
    /// <summary>Far faces: two packed words each (corner indices at bits 3, 10, 17, 24 of the first; colours of the second).</summary>
    public uint[] FarFaces { get; set; }
    public uint[] NearVertices { get; set; }
    /// <summary>Near colours then far colours (2 x the colour slots).</summary>
    public uint[] NearColours { get; set; }
    /// <summary>Near faces, 16 bytes each.</summary>
    public byte[][] NearFaces { get; set; }
    /// <summary>Bytes after the sector's data up to the next sector (none in the release).</summary>
    public byte[] Slack { get; set; }

    internal Spyro2Sector(int number, byte[] header, uint[] farVertices, uint[] farColours, uint[] farFaces, uint[] nearVertices, uint[] nearColours, byte[][] nearFaces, byte[] slack)
    {
        Number = number; Header = header; FarVertices = farVertices; FarColours = farColours; FarFaces = farFaces;
        NearVertices = nearVertices; NearColours = nearColours; NearFaces = nearFaces; Slack = slack;
    }

    private int U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(Header.AsSpan(at));
    private void W16(int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(Header.AsSpan(at), (ushort)v);
    public int CentreY { get => U16(0); set => W16(0, value); }
    public int CentreX { get => U16(2); set => W16(2, value); }
    public int Radius { get => U16(4) & RadiusMask; set => W16(4, (U16(4) & ~RadiusMask) | value); }
    public int Flags { get => U16(4) & ~RadiusMask; set => W16(4, (U16(4) & RadiusMask) | (value & ~RadiusMask)); }
    public int CentreZ { get => U16(6); set => W16(6, value); }
    public int OriginY { get => U16(8); set => W16(8, value); }
    public int OriginX { get => U16(10); set => W16(10, value); }
    public int OriginZ { get => U16(14); set => W16(14, value); }
    /// <summary>Height step of a packed z in editor units (2, or 0.25 with <see cref="FineHeights"/>).</summary>
    public float HeightStep => (Flags & FineHeights) != 0 ? 0.25f : 2f;
    public int NearColourSlots => NearColours.Length / 2;
    public int FarWords => FarVertices.Length + FarColours.Length + FarFaces.Length;
    public int StoredBytes => HeaderBytes + 4 * (FarWords + NearVertices.Length + NearColours.Length + 4 * NearFaces.Length) + Slack.Length;

    /// <summary>A packed vertex (near or far) in editor units.</summary>
    public Vector3f Unpack(uint p) => new(OriginX + (p >> 21), OriginY + ((p >> 10) & 0x7FF), OriginZ + (p & 0x3FF) * HeightStep);
    public Vector3f Near(int vertex) => Unpack(NearVertices[vertex]);
    public Vector3f Far(int vertex) => Unpack(FarVertices[vertex]);
    /// <summary>A near face's four vertex indices (a triangle repeats its first).</summary>
    public int[] FaceVertices(int face) => [NearFaces[face][0], NearFaces[face][1], NearFaces[face][2], NearFaces[face][3]];
    public int FaceTexture(int face) => NearFaces[face][12] & 0x7F;
    public int FaceFlags(int face) => NearFaces[face][13];
    /// <summary>A far face's corner indices (3 for a triangle, 4 in perimeter order for a quad), as the reader decodes them.</summary>
    public int[] FarFaceCorners(int face)
    {
        uint pv = FarFaces[2 * face];
        int[] vi = [(int)(pv >> 10 & 0x7F), (int)(pv >> 17 & 0x7F), (int)(pv >> 24 & 0x7F), (int)(pv >> 3 & 0x7F)];
        return vi[0] == vi[3] ? [vi[0], vi[1], vi[2]] : [vi[0], vi[3], vi[1], vi[2]];
    }

    internal void Write(Span<byte> b)
    {
        Header.CopyTo(b);
        b[0x10] = (byte)FarVertices.Length; b[0x11] = (byte)FarColours.Length; b[0x12] = (byte)(FarFaces.Length / 2);
        b[0x14] = (byte)NearVertices.Length; b[0x15] = (byte)NearColourSlots; b[0x16] = (byte)NearFaces.Length;
        if (NearFaces.Length > 0) b[0x17] = (byte)FarWords;
        int at = HeaderBytes;
        foreach (var w in FarVertices) { BinaryPrimitives.WriteUInt32LittleEndian(b[at..], w); at += 4; }
        foreach (var w in FarColours) { BinaryPrimitives.WriteUInt32LittleEndian(b[at..], w); at += 4; }
        foreach (var w in FarFaces) { BinaryPrimitives.WriteUInt32LittleEndian(b[at..], w); at += 4; }
        foreach (var w in NearVertices) { BinaryPrimitives.WriteUInt32LittleEndian(b[at..], w); at += 4; }
        foreach (var w in NearColours) { BinaryPrimitives.WriteUInt32LittleEndian(b[at..], w); at += 4; }
        foreach (var f in NearFaces) { f.CopyTo(b[at..]); at += 16; }
        Slack.CopyTo(b[at..]);
    }

    internal static Spyro2Sector Read(byte[] b, int a, int end, int number, string name)
    {
        if (a < 0 || a + HeaderBytes > end) throw new InvalidDataException($"{name}'s sector {number} lies outside its list.");
        byte[] header = b.AsSpan(a, HeaderBytes).ToArray();
        int fv = b[a + 0x10], fc = b[a + 0x11], ff = b[a + 0x12], nv = b[a + 0x14], nc = b[a + 0x15], nf = b[a + 0x16], ns = b[a + 0x17];
        int farWords = fv + fc + 2 * ff;
        if (nf > 0 && ns != farWords) throw new InvalidDataException($"{name}'s sector {number} is not laid out as the game's.");
        int size = HeaderBytes + 4 * (farWords + nv + 2 * nc + 4 * nf);
        if (a + size > end) throw new InvalidDataException($"{name}'s sector {number} overruns its list.");
        int at = a + HeaderBytes;
        uint[] Words(int n) { var w = new uint[n]; for (int i = 0; i < n; i++, at += 4) w[i] = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at)); return w; }
        var farV = Words(fv); var farC = Words(fc); var farF = Words(2 * ff);
        var nearV = Words(nv); var nearC = Words(2 * nc);
        var faces = new byte[nf][];
        for (int i = 0; i < nf; i++, at += 16) faces[i] = b.AsSpan(at, 16).ToArray();
        return new(number, header, farV, farC, farF, nearV, nearC, faces, b.AsSpan(at, end - at).ToArray());
    }
}

/// <summary>A Spyro 2 level's collision block (sub-file 1, after the three words that follow block 5) exactly as stored,
/// split into its parts. The loader turns the header's offsets into pointers (the table at 0x800673D4 keeps the block at
/// +0x28); the floor search (0x8003DB6C, USA) then reads:
/// <list type="bullet">
/// <item>+4 the triangle count, +8 how many triangles have a kind byte (a triangle numbered at or past it has 0xFF:
/// kind 0x3F, none), +0xC how many have a sector byte (past it: 254, none);</item>
/// <item>+0x10 the lookup tree (z, y, x cells of 256 editor units; 16-bit segment lengths and offsets; 0xFFFF empty),
/// +0x14 its cell lists (16-bit triangle numbers, the first of each list with bit 15, descending; a final 0x8000),
/// +0x18 the triangles (12 bytes: x, y, z words of a 14-bit corner and two deltas: 9 bits signed for x and y, 8 bits
/// unsigned for z, the corner being the lowest; z bit 14 marks swimmable water, bit 15 is set by the game at run time),
/// +0x1C the kind bytes (ground kind in the low six bits), +0x20 the sector bytes (the sector a floor triangle lies in),
/// +0x24 ranges of triangle numbers that move at run time (Aquaria Towers, Breeze Harbor, Shady Oasis, Ripto's Arena;
/// offset 0 elsewhere).</item>
/// </list></summary>
public sealed class Spyro2Collision
{
    public const int HeaderBytes = 40, NoKind = 0xFF, NoSector = 0xFE, CellUnits = 256;
    public uint[] Triangles { get; set; }
    public byte[] Kinds { get; set; }
    public byte[] SectorBytes { get; set; }
    public byte[] Tree { get; set; }
    public byte[] Cells { get; set; }
    /// <summary>The moving ranges' data (null: none).</summary>
    public byte[]? Ranges { get; set; }
    public int Count => Triangles.Length / 3;

    internal Spyro2Collision(uint[] triangles, byte[] kinds, byte[] sectorBytes, byte[] tree, byte[] cells, byte[]? ranges)
    { Triangles = triangles; Kinds = kinds; SectorBytes = sectorBytes; Tree = tree; Cells = cells; Ranges = ranges; }

    private static int Align4(int n) => (n + 3) & ~3;
    public int StoredBytes => HeaderBytes + Tree.Length + Cells.Length + 12 * Count + Align4(Kinds.Length) + Align4(SectorBytes.Length) + (Ranges?.Length ?? 0);

    /// <summary>A triangle's corners in editor units (the stored corner first) and its water bit.</summary>
    public (Vector3f A, Vector3f B, Vector3f C, bool Water) Triangle(int i)
    {
        uint x = Triangles[3 * i], y = Triangles[3 * i + 1], z = Triangles[3 * i + 2];
        int x0 = (int)(x & 0x3FFF), y0 = (int)(y & 0x3FFF), z0 = (int)(z & 0x3FFF);
        static int S9(uint v) => (int)(v << 23) >> 23;
        return (new(x0, y0, z0), new(x0 + S9(x >> 14), y0 + S9(y >> 14), z0 + (int)((z >> 16) & 0xFF)),
            new(x0 + S9(x >> 23), y0 + S9(y >> 23), z0 + (int)(z >> 24)), (z & 0x4000) != 0);
    }

    public int KindByte(int i) => i < Kinds.Length ? Kinds[i] : NoKind;

    internal static Spyro2Collision Read(byte[] b, int o, string name)
    {
        string bad = $"{name}'s collision is not laid out as the game's.";
        if (o + HeaderBytes > b.Length) throw new InvalidDataException(bad);
        int I(int k) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(o + 4 * k));
        int length = I(0), count = I(1), special = I(2), sectorBytes = I(3), tree = I(4), cells = I(5), tris = I(6), kinds = I(7), sectors = I(8), ranges = I(9);
        if (length < HeaderBytes || (long)o + length > b.Length || count is < 1 or > 0x8000 || special < 0 || special > count || sectorBytes < 0 || sectorBytes > count ||
            tree != HeaderBytes - 4 || cells < tree || tris < cells || kinds != tris + 12 * count || kinds + special > sectors || sectors != Align4(kinds + special) ||
            sectors + sectorBytes > length - 4 || (ranges != 0 && ranges != Align4(sectors + sectorBytes)) || (ranges == 0 && Align4(sectors + sectorBytes) > length - 4))
            throw new InvalidDataException(bad);
        int at = o + 4;
        var t = new uint[3 * count];
        for (int i = 0; i < t.Length; i++) t[i] = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at + tris + 4 * i));
        // (A random homeworld's collision ends with padding that keeps its doorway table where the game's was: Spyro2TerrainCompiler.Build.)
        return new(t, b.AsSpan(at + kinds, special).ToArray(), b.AsSpan(at + sectors, sectorBytes).ToArray(), b.AsSpan(at + tree, cells - tree).ToArray(),
            b.AsSpan(at + cells, tris - cells).ToArray(), ranges == 0 ? null : b.AsSpan(at + ranges, length - 4 - ranges).ToArray());
    }

    internal byte[] Build()
    {
        byte[] r = new byte[StoredBytes];
        void W(int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(at), v);
        int tree = HeaderBytes - 4, cells = tree + Tree.Length, tris = cells + Cells.Length, kinds = tris + 12 * Count, sectors = kinds + Align4(Kinds.Length), ranges = sectors + Align4(SectorBytes.Length);
        W(0, r.Length); W(4, Count); W(8, Kinds.Length); W(12, SectorBytes.Length); W(16, tree); W(20, cells); W(24, tris); W(28, kinds); W(32, sectors); W(36, Ranges is null ? 0 : ranges);
        Tree.CopyTo(r, 4 + tree); Cells.CopyTo(r, 4 + cells);
        for (int i = 0; i < Triangles.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(4 + tris + 4 * i), Triangles[i]);
        Kinds.CopyTo(r, 4 + kinds); SectorBytes.CopyTo(r, 4 + sectors); Ranges?.CopyTo(r, 4 + ranges);
        return r;
    }
}

/// <summary>A ground kind record of the level's kind block (block 4): its type word and parameter words.</summary>
public sealed record Spyro2GroundKindRecord(int Type, IReadOnlyList<int> Parameters)
{
    public byte[] Bytes()
    {
        byte[] r = new byte[4 * (1 + Parameters.Count)];
        BinaryPrimitives.WriteInt32LittleEndian(r, Type);
        for (int i = 0; i < Parameters.Count; i++) BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4 + 4 * i), Parameters[i]);
        return r;
    }
}

/// <summary>Sub-file 1 of a Spyro 2 level (its terrain) split into the parts the editor changes, every other byte kept as
/// stored, so that <see cref="Build"/> gives the file back byte for byte when nothing changed:
/// <list type="bullet">
/// <item>block 0, the terrain textures (kept);</item>
/// <item>block 1, the sectors (<see cref="Sectors"/>; the block's own header bytes kept);</item>
/// <item>blocks 2 and 3 (kept), block 4 the ground kinds (<see cref="Kinds"/>), block 5 (kept), three words (kept);</item>
/// <item>the collision block (<see cref="Collision"/>);</item>
/// <item>everything after it, the sky and further blocks the loader walks by their lengths, kept as stored
/// (<see cref="Rest"/>; their offsets are their own blocks').</item>
/// </list>
/// Every offset inside sub-file 1 is relative to its own block, so blocks may change size.</summary>
public sealed class Spyro2TerrainFile
{
    public byte[] TextureBlock { get; set; }
    /// <summary>Block 1's header bytes after its length word (the header length H, H - 4 more bytes) — kept.</summary>
    public byte[] SectorBlockHeader { get; set; }
    public List<Spyro2Sector> Sectors { get; }
    public byte[] Block2 { get; set; }
    public byte[] Block3 { get; set; }
    public List<Spyro2GroundKindRecord> Kinds { get; }
    /// <summary>The kind block as stored (written back when <see cref="Kinds"/> is unchanged).</summary>
    public byte[] KindBlock { get; private set; }
    public byte[] Block5 { get; set; }
    public byte[] Words { get; set; }
    public Spyro2Collision Collision { get; set; }
    public byte[] Rest { get; set; }

    private Spyro2TerrainFile(byte[] textures, byte[] sectorHeader, List<Spyro2Sector> sectors, byte[] b2, byte[] b3, List<Spyro2GroundKindRecord> kinds, byte[] kindBlock,
        byte[] b5, byte[] words, Spyro2Collision collision, byte[] rest)
    {
        TextureBlock = textures; SectorBlockHeader = sectorHeader; Sectors = sectors; Block2 = b2; Block3 = b3; Kinds = kinds; KindBlock = kindBlock;
        Block5 = b5; Words = words; Collision = collision; Rest = rest;
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    private static int Length(byte[] b, int at, string name)
    {
        if (at < 0 || at + 8 > b.Length) throw new InvalidDataException($"{name}'s terrain file ends early.");
        int length = I32(b, at);
        if (length < 4 || length % 4 != 0 || (long)at + length > b.Length) throw new InvalidDataException($"{name}'s terrain file is not laid out as the game's.");
        return length;
    }

    public static Spyro2TerrainFile Parse(byte[] terrain, string name)
    {
        int at = 0;
        int texLength = Length(terrain, at, name);
        byte[] textures = terrain.AsSpan(0, texLength).ToArray();
        at += texLength;

        int sectorBlock = at, sectorLength = Length(terrain, at, name);
        int headerBytes = I32(terrain, at + 4);
        if (headerBytes < 4 || headerBytes % 4 != 0 || headerBytes > Spyro2LevelData.MaxSectorHeaderBytes) throw new InvalidDataException($"{name}'s sector list is malformed.");
        int count = I32(terrain, at + 4 + headerBytes);
        if (count is < 1 or > 255 || headerBytes + 8 + 4 * count > sectorLength) throw new InvalidDataException($"{name}'s sector list is malformed.");
        byte[] sectorHeader = terrain.AsSpan(at + 4, headerBytes).ToArray();
        var offsets = Enumerable.Range(0, count).Select(s => sectorBlock + 4 + I32(terrain, at + 8 + headerBytes + 4 * s)).ToArray();
        // Sectors follow the offset list one after another, in order.
        if (offsets[0] != sectorBlock + 8 + headerBytes + 4 * count) throw new InvalidDataException($"{name}'s sectors do not follow their list.");
        List<Spyro2Sector> sectors = new(count);
        for (int s = 0; s < count; s++)
        {
            int end = s + 1 < count ? offsets[s + 1] : sectorBlock + sectorLength;
            if (end < offsets[s]) throw new InvalidDataException($"{name}'s sectors are not in order.");
            sectors.Add(Spyro2Sector.Read(terrain, offsets[s], end, s, name));
        }
        at += sectorLength;

        int b2Length = Length(terrain, at, name); byte[] b2 = terrain.AsSpan(at, b2Length).ToArray(); at += b2Length;
        int b3Length = Length(terrain, at, name); byte[] b3 = terrain.AsSpan(at, b3Length).ToArray(); at += b3Length;
        int kindAt = at, kindLength = Length(terrain, at, name);
        byte[] kindBlock = terrain.AsSpan(at, kindLength).ToArray();
        var kinds = YearOfTheDragon.YearOfTheDragonLevelData.ReadGroundKinds(terrain, kindAt, name, out _)
            .Select(k => new Spyro2GroundKindRecord(k.Type, [.. k.Parameters])).ToList();
        at += kindLength;
        int b5Length = Length(terrain, at, name); byte[] b5 = terrain.AsSpan(at, b5Length).ToArray(); at += b5Length;
        if (at + 12 > terrain.Length) throw new InvalidDataException($"{name}'s terrain file ends early.");
        byte[] words = terrain.AsSpan(at, 12).ToArray(); at += 12;
        var collision = Spyro2Collision.Read(terrain, at, name);
        at += I32(terrain, at);
        var file = new Spyro2TerrainFile(textures, sectorHeader, sectors, b2, b3, kinds, kindBlock, b5, words, collision, terrain.AsSpan(at).ToArray());
        if (KindBytes(kinds).AsSpan().SequenceEqual(kindBlock)) file.KindBlock = [];
        return file;
    }

    /// <summary>The kind block for these records: length, count, one offset per record (from the count word), records.</summary>
    private static byte[] KindBytes(IReadOnlyList<Spyro2GroundKindRecord> kinds)
    {
        var records = kinds.Select(k => k.Bytes()).ToList();
        byte[] r = new byte[8 + 4 * kinds.Count + records.Sum(x => x.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), kinds.Count);
        int at = 8 + 4 * kinds.Count;
        for (int i = 0; i < records.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8 + 4 * i), at - 4);
            records[i].CopyTo(r, at); at += records[i].Length;
        }
        return r;
    }

    /// <summary>The sector block: length, the kept header bytes, the count, the offsets, the sectors one after another.</summary>
    public byte[] SectorBlock()
    {
        int count = Sectors.Count, first = 4 + SectorBlockHeader.Length + 4 + 4 * count;
        byte[] r = new byte[first + Sectors.Sum(s => s.StoredBytes)];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        SectorBlockHeader.CopyTo(r, 4);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4 + SectorBlockHeader.Length), count);
        int at = first;
        for (int s = 0; s < count; s++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4 + SectorBlockHeader.Length + 4 + 4 * s), at - 4);
            Sectors[s].Write(r.AsSpan(at, Sectors[s].StoredBytes));
            at += Sectors[s].StoredBytes;
        }
        return r;
    }

    /// <summary>Sets the kind list (the block is rebuilt).</summary>
    public void SetKinds(IEnumerable<Spyro2GroundKindRecord> kinds) { var list = kinds.ToList(); Kinds.Clear(); Kinds.AddRange(list); KindBlock = []; }

    public byte[] Build()
    {
        byte[] kinds = KindBlock.Length > 0 ? KindBlock : KindBytes(Kinds);
        return [.. TextureBlock, .. SectorBlock(), .. Block2, .. Block3, .. kinds, .. Block5, .. Words, .. Collision.Build(), .. Rest];
    }
}
