using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>An area of a Year of the Dragon level: <see cref="Number"/> 0 is the main area (the place Spyro enters
/// first), 1-4 the sub-areas the game loads in its place (a character's challenge, a skateboard park, a submarine…).
/// <see cref="TerrainSubfile"/> and <see cref="LogicSubfile"/> are the level entry's sub-files holding its ground and its
/// objects (main: 1 and 3; sub-area n: 2 + 2n and 3 + 2n).</summary>
public sealed record YearOfTheDragonArea(YearOfTheDragonLevel Level, int Number)
{
    public bool Main => Number == 0;
    public int TerrainSubfile => Main ? 1 : 2 + 2 * Number;
    public int LogicSubfile => Main ? 3 : 3 + 2 * Number;
    /// <summary>How the editor names it ("Sunny Villa", "Sunny Villa – sub-area 2"); the game names no sub-area.</summary>
    public string Name => Main ? Level.Name : $"{Level.Name} – sub-area {Number}";
    public override string ToString() => Name;
}

/// <summary>What a Year of the Dragon level is, as the editor's tab groups it: the game's own order puts each homeworld
/// first, then its levels; four of them are played as another character (Sheila, Sgt. Byrd, Bentley, Agent 9), four are
/// Sparx's top-down shooting levels, four are flying speedways, four are boss arenas, and Midnight Mountain also has the
/// Super Bonus Round.</summary>
public enum YearOfTheDragonPlay { Homeworld, Level, Character, Sparx, Speedway, Boss, Bonus }

/// <summary>The areas of the 37 levels of Spyro: Year of the Dragon (USA Rev 1), and what each level is. A level's WAD
/// entry (<see cref="YearOfTheDragonLevels"/>) holds 18 (offset, size) pairs: sub-file 0 is the level's half of texture
/// memory and its sounds, 1 the main area's ground (textures, sectors, ground kinds, collision, sky), 2 its models, 3 its
/// objects; each sub-area n (1-4) is a pair of sub-files 2 + 2n (its models with their registrations, then its sectors
/// and collision) and 3 + 2n (its objects, laid out as sub-file 3); sub-files 12-17 hold further pictures. A sub-area
/// uses the level's texture memory, terrain textures, ground kinds and sky (its faces name the main area's textures and its
/// collision the main area's kinds; no sub-area file holds a texture list or a sky).</summary>
public static class YearOfTheDragonAreas
{
    public const int MaxSubAreas = 4;
    private static readonly int[] SubAreaCounts =
        [0, 2, 2, 2, 3, 0, 0, 0, 0, 0, 2, 2, 2, 2, 0, 0, 0, 0, 0, 2, 2, 3, 2, 0, 0, 0, 0, 0, 2, 2, 2, 3, 0, 0, 0, 0, 3];
    private static readonly string[] Homeworlds = ["Sunrise Spring", "Midday Garden", "Evening Lake", "Midnight Mountain"];

    /// <summary>The release's sub-area count of a level (no disc needed; <see cref="Read"/> checks them against the disc's
    /// entry).</summary>
    public static int SubAreaCount(YearOfTheDragonLevel level) => SubAreaCounts[level.Index];

    /// <summary>The level's areas as the release has them: the main area, then its sub-areas.</summary>
    public static IReadOnlyList<YearOfTheDragonArea> Of(YearOfTheDragonLevel level) =>
        [.. Enumerable.Range(0, 1 + SubAreaCount(level)).Select(n => new YearOfTheDragonArea(level, n))];

    /// <summary>Every area of the game, in the game's order.</summary>
    public static IReadOnlyList<YearOfTheDragonArea> All { get; } = [.. YearOfTheDragonLevels.All.SelectMany(Of)];

    /// <summary>The homeworld a level belongs to, by the game's names without "Home" (the first nine levels are Sunrise
    /// Spring's, the next nine Midday Garden's, then Evening Lake's, and the last ten Midnight Mountain's).</summary>
    public static string Homeworld(YearOfTheDragonLevel level) => Homeworlds[Math.Min(3, level.Index / 9)];

    /// <summary>What the level is (who plays it).</summary>
    public static YearOfTheDragonPlay Play(YearOfTheDragonLevel level) => level.Index switch
    {
        0 or 9 or 18 or 27 => YearOfTheDragonPlay.Homeworld,
        6 or 15 or 24 or 33 => YearOfTheDragonPlay.Character,
        8 or 17 or 26 or 35 => YearOfTheDragonPlay.Sparx,
        5 or 14 or 23 or 32 => YearOfTheDragonPlay.Speedway,
        7 or 16 or 25 or 34 => YearOfTheDragonPlay.Boss,
        36 => YearOfTheDragonPlay.Bonus,
        _ => YearOfTheDragonPlay.Level,
    };

    /// <summary>Who the player is in a level (Spyro, or the character of a character or Sparx level).</summary>
    public static string Player(YearOfTheDragonLevel level) => level.Index switch
    {
        6 => "Sheila", 15 => "Sgt. Byrd", 24 => "Bentley", 33 => "Agent 9", 8 or 17 or 26 or 35 => "Sparx", _ => "Spyro",
    };

    /// <summary>The kind in words for the level list ("homeworld", "Sheila's level", "Sparx level", "speedway (flying)" …).</summary>
    public static string KindWords(YearOfTheDragonLevel level) => Play(level) switch
    {
        YearOfTheDragonPlay.Homeworld => "homeworld",
        YearOfTheDragonPlay.Character => $"{Player(level)}'s level",
        YearOfTheDragonPlay.Sparx => "Sparx level",
        YearOfTheDragonPlay.Speedway => "speedway (flying)",
        YearOfTheDragonPlay.Boss => "boss",
        YearOfTheDragonPlay.Bonus => "bonus level",
        _ => "level",
    };

    /// <summary>The areas the entry holds (a sub-area is present when both its sub-files are); throws when they differ
    /// from the release's.</summary>
    public static IReadOnlyList<YearOfTheDragonArea> Read(YearOfTheDragonLevel level, byte[] entry)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        int count = 0;
        while (count < MaxSubAreas && subs[4 + 2 * count].Size > 0 && subs[5 + 2 * count].Size > 0) count++;
        if (count != SubAreaCount(level)) throw new InvalidDataException($"This Spyro: Year of the Dragon disc's {level.Name} has {count} sub-areas, not the release's {SubAreaCount(level)}.");
        return Of(level);
    }
}

/// <summary>An object of a Year of the Dragon area's object list: its place in the list, its class (+0x36, 16 bits), its
/// position in editor units (the record's world x, y, z at +0x0C/+0x10/+0x14 divided by 16), its heading byte (+0x46; 0 =
/// +x, 64 = +y), its animation byte (+0x3C; a static model's part) and the byte at +0x50 (a gem's or gem holder's value).
/// The record is 0x58 bytes, as Spyro the Dragon's and Spyro 2's.</summary>
public sealed record YotdAreaObject(int Index, int Class, Vector3f Position, int Heading, int AnimationByte, int Byte50)
{
    public const int RecordBytes = 0x58;
    /// <summary>The game remembers it once collected (record byte +0x3B is 125: gems, gem holders, eggs and a few unseen
    /// kinds).</summary>
    public bool Remembered { get; init; }
    /// <summary>For which of the game's own difficulties the object is there (record byte +0x53: 1 easy, 2 normal, 4 hard; the game
    /// moves between them by itself as it is played): 7, always. When a level is loaded without it, its gem lies in its place.</summary>
    public int Difficulties { get; init; } = 7;
    public bool AlwaysThere => Difficulties == 7;
}

/// <summary>A model an area registers: its slot, the class it draws, where it lies in its model block, its length and its
/// first word (positive: an animated model's animation count; negative: minus a static model's part count).</summary>
public sealed record YotdModelEntry(int Slot, int Class, int Offset, int Length, int Count)
{
    public bool Animated => Count > 0;
}

/// <summary>One area of a Spyro: Year of the Dragon level decoded for viewing (USA Rev 1; read-only):
/// <list type="bullet">
/// <item>texture memory (sub-file 0, its first 0x80000 bytes), terrain textures, ground kinds and sky: always the level's
/// own (sub-file 1, as <see cref="YearOfTheDragonLevelData"/> reads them);</item>
/// <item>sectors and collision: the main area's from sub-file 1; a sub-area's from its first sub-file, which starts with
/// the offset R of its model registrations, then its models, then at R 64 model offsets (counted from after the first
/// word: the gem model a sub-area registers at 0x182F8 lies at 0x182FC; 0 ends) and 64 class ids (16 bits), and at R +
/// 0x180 its sector block (laid out as the main area's), a drawing block, an empty block, a small block, and the
/// collision block;</item>
/// <item>models: the main area's in sub-file 2, registered in the entry's header after its 18 sub-file pairs (64 entry
/// offsets at 0xA0, 64 class ids at 0x1A0, as Spyro 2's at 0x40/0x140); a sub-area's as above;</item>
/// <item>objects and start: the area's logic sub-file (sub-file 3 or 3 + 2n): a 0x30-byte header (Spyro's start: world
/// x, y, z words, then a byte quadruple whose third byte is his heading; a sub-area repeats the main area's), then
/// length-prefixed blocks, block 12 the object list (length, count, 0x58-byte records, spare room after them).</item>
/// </list></summary>
public sealed class YearOfTheDragonAreaData
{
    public const int SubfileCount = 18, VramBytes = 0x80000, LogicHeaderBytes = 0x30, ObjectBlockIndex = 12, Registrations = 64,
        RegistrationOffsets = 0xA0, RegistrationClasses = 0x1A0, SubAreaRegistrationBytes = 0x180;
    /// <summary>Models a level can list. The game reads its 64 entries until one of 0, so three are not an object's: Spyro's own
    /// pieces, the one that says where the models end, and that 0. (With one model more the last entry was taken: the game read
    /// on into the class ids and crashed on the way into the level, a new Midday Garden, 2026-12-23. Spyro 2's is the same.)</summary>
    public const int MaxObjectModels = Registrations - 3;

    internal static void CheckModelRoom(string name, int existing, int added)
    {
        if (existing + added <= MaxObjectModels) return;
        throw new InvalidDataException($"{name} has no room for more kinds of objects: the game lists at most {MaxObjectModels} models in an area and {name} already has {existing} (these need {added} more).");
    }
    /// <summary>The class of the object marking where Spyro begins a level (one per area where Spyro plays).</summary>
    public const int StartClass = 1002;

    public YearOfTheDragonArea Area { get; }
    public YearOfTheDragonLevel Level => Area.Level;
    public byte[] Vram { get; }
    public IReadOnlyList<YotdTerrainTexture> Textures { get; }
    public IReadOnlyList<YotdSector> Sectors { get; }
    public IReadOnlyList<YotdGroundKind> GroundKinds { get; }
    public IReadOnlyList<YotdCollisionTriangle> Collision { get; }
    public IReadOnlyList<YotdAreaObject> Objects { get; }
    /// <summary>The level's sky block (null: none found), its background colour (what the game clears the screen to).</summary>
    public byte[]? SkyBlock { get; }
    public ColorRgba? SkyBackground { get; }
    /// <summary>Where the view starts: the logic header's start for the main area; for a sub-area its start object
    /// (<see cref="StartClass"/>) when it has one inside its ground, else the middle of its ground above its highest point
    /// there (the header repeats the main area's start, which lies elsewhere).</summary>
    public Vector3f Start { get; }
    public int StartHeading { get; }
    /// <summary>The area's model block (the main area's sub-file 2, a sub-area's first sub-file) and its registrations.</summary>
    public byte[] ModelBlock { get; }
    public IReadOnlyList<YotdModelEntry> Models { get; }

    private YearOfTheDragonAreaData(YearOfTheDragonArea area, byte[] vram, IReadOnlyList<YotdTerrainTexture> textures, IReadOnlyList<YotdSector> sectors,
        IReadOnlyList<YotdGroundKind> kinds, IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<YotdAreaObject> objects, byte[]? sky,
        Vector3f start, int heading, byte[] modelBlock, IReadOnlyList<YotdModelEntry> models)
    {
        Area = area; Vram = vram; Textures = textures; Sectors = sectors; GroundKinds = kinds; Collision = collision; Objects = objects;
        SkyBlock = sky; SkyBackground = sky is { Length: >= 8 } ? new ColorRgba(sky[4], sky[5], sky[6]) : null;
        Start = start; StartHeading = heading; ModelBlock = modelBlock; Models = models;
    }

    /// <summary>Reads an area from the user's disc (the level's entry checked against the release).</summary>
    public static YearOfTheDragonAreaData Read(YearOfTheDragonDisc disc, YearOfTheDragonArea area) => Parse(area, YearOfTheDragonLevels.ReadEntry(disc, area.Level));

    /// <summary>The level entry's 18 sub-files (offset, size), checked to lie inside it.</summary>
    public static (int Offset, int Size)[] Subfiles(byte[] entry, string name)
    {
        if (entry.Length < RegistrationClasses + 2 * Registrations) throw new InvalidDataException($"{name}'s level file is too short.");
        var result = new (int, int)[SubfileCount];
        for (int k = 0; k < SubfileCount; k++)
        {
            int offset = I32(entry, 8 * k), size = I32(entry, 8 * k + 4);
            if (size != 0 && (offset < 8 * SubfileCount || size < 0 || (long)offset + size > entry.Length)) throw new InvalidDataException($"{name}'s level file is not laid out as the game's.");
            result[k] = (offset, size);
        }
        return result;
    }

    /// <summary>Decodes an area of a level's WAD entry (no release check: for tests and research).</summary>
    public static YearOfTheDragonAreaData Parse(YearOfTheDragonArea area, byte[] entry)
    {
        string name = area.Name;
        var subs = Subfiles(entry, area.Level.Name);
        byte[] Sub(int k) => entry.AsSpan(subs[k].Offset, subs[k].Size).ToArray();
        byte[] vramFile = Sub(0), terrain = Sub(1);
        if (vramFile.Length < VramBytes) throw new InvalidDataException($"{area.Level.Name}'s texture memory is missing.");
        byte[] vram = vramFile.AsSpan(0, VramBytes).ToArray();

        // The level's own: textures, (main) sectors, ground kinds, sky.
        var textures = YearOfTheDragonLevelData.ReadTextures(terrain, 0, name, out int textureBytes);
        int kindBlock = textureBytes + YearOfTheDragonLevelData.Block(terrain, textureBytes, name);
        var kinds = YearOfTheDragonLevelData.ReadGroundKinds(terrain, kindBlock, name, out int kindBytes);
        byte[]? sky = FindSkyBlock(terrain, kindBlock + kindBytes);

        IReadOnlyList<YotdSector> sectors;
        IReadOnlyList<YotdCollisionTriangle> collision;
        byte[] modelBlock;
        List<(int Slot, int Class, int Offset)> registered;
        if (area.Main)
        {
            sectors = YearOfTheDragonLevelData.ReadSectors(terrain, textureBytes, textures.Count, name, 0x100, out _);
            collision = YearOfTheDragonLevelData.FindCollision(terrain) ?? YearOfTheDragonLevelData.FindCollision(Sub(2))
                ?? throw new InvalidDataException($"{name}'s collision is not where the game keeps it.");
            modelBlock = Sub(2);
            registered = [.. Registered(entry, RegistrationOffsets, RegistrationClasses).Select(r => (r.Slot, r.Class, r.Offset - subs[2].Offset))];
        }
        else
        {
            byte[] file = Sub(area.TerrainSubfile);
            if (file.Length < 8) throw new InvalidDataException($"{name}'s ground is missing.");
            int at = I32(file, 0);
            if (at < 4 || at % 4 != 0 || at + SubAreaRegistrationBytes + 8 > file.Length) throw new InvalidDataException($"{name}'s ground is not laid out as the game's.");
            sectors = YearOfTheDragonLevelData.ReadSectors(file, at + SubAreaRegistrationBytes, textures.Count, name, 0x100, out int areaSectorBytes);
            collision = YearOfTheDragonLevelData.FindCollision(file, at + SubAreaRegistrationBytes + areaSectorBytes, out _, out _)
                ?? throw new InvalidDataException($"{name}'s collision is not where the game keeps it.");
            // The models lie between the first word and the registrations; their offsets count from after the first word.
            modelBlock = file.AsSpan(4, at - 4).ToArray();
            registered = Registered(file, at, at + 4 * Registrations);
        }

        // Models: each registration up to the next one's start (or the block's end).
        List<YotdModelEntry> models = [];
        var starts = registered.Select(r => r.Offset).ToList();
        for (int i = 0; i < registered.Count; i++)
        {
            var (slot, cls, offset) = registered[i];
            if (slot > 0 && cls == 0) break;     // after slot 0, a class-0 slot ends the models
            if (offset < 0 || offset + 4 > modelBlock.Length) continue;
            int next = starts.Where(o => o > offset).DefaultIfEmpty(modelBlock.Length).Min();
            models.Add(new(slot, cls, offset, next - offset, I32(modelBlock, offset)));
        }

        // Objects and start.
        byte[] logic = Sub(area.LogicSubfile);
        var objects = ReadObjects(logic, name);
        if (logic.Length < LogicHeaderBytes) throw new InvalidDataException($"{name}'s object file is too short.");
        Vector3f start = new(I32(logic, 0) / 16f, I32(logic, 4) / 16f, I32(logic, 8) / 16f);
        int heading = logic[0x0E];
        if (!area.Main) (start, heading) = SubAreaStart(sectors, objects, start, heading);
        return new(area, vram, textures, sectors, kinds, collision, objects, sky, start, heading, modelBlock, models);
    }

    /// <summary>A registration table: 64 offsets at <paramref name="offsets"/> (0 ends the list; slot 0 may be 0) and 64 class
    /// ids at <paramref name="classes"/>.</summary>
    internal static List<(int Slot, int Class, int Offset)> Registered(byte[] b, int offsets, int classes)
    {
        if (classes + 2 * Registrations > b.Length) throw new InvalidDataException("The model registrations lie outside the file.");
        List<(int, int, int)> list = [];
        for (int i = 0; i < Registrations; i++)
        {
            int at = I32(b, offsets + 4 * i);
            if (at == 0 && i > 0) break;
            list.Add((i, BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(classes + 2 * i)), at));
        }
        return list;
    }

    /// <summary>Where a sub-area's view starts: its start object inside its ground, else the middle of its ground.</summary>
    private static (Vector3f, int) SubAreaStart(IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdAreaObject> objects, Vector3f header, int heading)
    {
        var points = sectors.SelectMany(s => s.NearFaces).SelectMany(f => f.Corners).ToList();
        if (points.Count == 0) return (header, heading);
        float minX = points.Min(p => p.X), maxX = points.Max(p => p.X), minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
        bool Inside(Vector3f p) => p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY;
        if (objects.FirstOrDefault(o => o.Class == StartClass && Inside(o.Position)) is { } mark) return (mark.Position, mark.Heading);
        if (Inside(header)) return (header, heading);
        float cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
        var near = points.OrderBy(p => (p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy)).First();
        return (new Vector3f(near.X, near.Y, near.Z + 64), 0);
    }

    /// <summary>The logic sub-file's blocks after its header: (offset of the length word, length).</summary>
    internal static List<(int At, int Length)> Blocks(byte[] logic, string name)
    {
        List<(int, int)> list = [];
        for (int o = LogicHeaderBytes; o + 8 <= logic.Length;)
        {
            int length = I32(logic, o);
            if (length < 4 || length % 4 != 0 || (long)o + length > logic.Length) break;
            list.Add((o, length));
            o += length;
        }
        if (list.Count <= ObjectBlockIndex) throw new InvalidDataException($"{name}'s object file is not laid out as the game's.");
        return list;
    }

    /// <summary>The object list: the logic sub-file's block 12 (length, count, 0x58-byte records).</summary>
    internal static List<YotdAreaObject> ReadObjects(byte[] logic, string name)
    {
        var (at, length) = Blocks(logic, name)[ObjectBlockIndex];
        int count = I32(logic, at + 4);
        if (count < 0 || 8L + (long)count * YotdAreaObject.RecordBytes > length) throw new InvalidDataException($"{name}'s object list is malformed.");
        List<YotdAreaObject> list = new(count);
        for (int i = 0; i < count; i++)
        {
            int r = at + 8 + i * YotdAreaObject.RecordBytes;
            list.Add(new(i, BinaryPrimitives.ReadUInt16LittleEndian(logic.AsSpan(r + 0x36)),
                new(I32(logic, r + 0x0C) / 16f, I32(logic, r + 0x10) / 16f, I32(logic, r + 0x14) / 16f), logic[r + 0x46], logic[r + 0x3C], logic[r + 0x50]) { Remembered = logic[r + 0x3B] == 125, Difficulties = logic[r + 0x53] & 7 });
        }
        return list;
    }

    /// <summary>The sky block after the ground kinds (see <see cref="YearOfTheDragonLevelData.FindSky"/>): its bytes from its
    /// length word, as <see cref="Spyro.Editor.Core.Spyro2.Spyro2Sky.Decode"/> reads Spyro 2's (the same layout).</summary>
    internal static byte[]? FindSkyBlock(byte[] b, int from)
    {
        for (int o = Math.Max(0, from); o + 16 <= b.Length; o += 4)
        {
            int size = I32(b, o), n = I32(b, o + 8), first = I32(b, o + 12);
            uint background = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o + 4));
            if (n is < 1 or > 255 || first != 8 + 4 * n || size is < 32 or > 0x20000 || size % 4 != 0 || (long)o + size > b.Length || background >> 24 != 0) continue;
            bool ok = true;
            for (int i = 0; i < n && ok; i++)
            {
                int offset = I32(b, o + 12 + 4 * i), next = i + 1 < n ? I32(b, o + 16 + 4 * i) : size - 4;
                int a = o + 4 + offset;
                if (offset < first || next <= offset || offset + 0x14 > size - 4) { ok = false; break; }
                int vertices = b[a + 12], colours = b[a + 13], stream = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(a + 16)), heads = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(a + 18));
                ok = vertices > 0 && colours > 0 && heads % 4 == 0 && offset + 0x14 + 4 * (vertices + colours) + heads + stream <= next;
            }
            if (ok) return b.AsSpan(o, size).ToArray();
        }
        return null;
    }

    /// <summary>A texture's full-detail picture (64x64), as <see cref="YearOfTheDragonLevelData.Picture(int)"/>.</summary>
    public Rgba32[] Picture(int texture) => YearOfTheDragonLevelData.Picture(Vram, Textures[texture]);

    /// <summary>A see-through texture's picture with each texel's alpha (0 never drawn, 128 blended, 255 solid).</summary>
    public Rgba32[] SeeThroughPicture(int texture) => YearOfTheDragonLevelData.Picture(Vram, Textures[texture], seeThrough: true);

    /// <summary>The registration of a class (null: the area has no model for it).</summary>
    public YotdModelEntry? FindModel(int cls) => Models.FirstOrDefault(m => m.Class == cls && m.Slot > 0 && m.Length >= 0x18);

    /// <summary>A registered model's bytes (its offsets count from its own start).</summary>
    public byte[] ModelBytes(YotdModelEntry model) => ModelBlock.AsSpan(model.Offset, model.Length).ToArray();

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
}
