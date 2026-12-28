using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A Year of the Dragon level's main-area ground file (sub-file 1, USA Rev 1) split into the parts a new ground
/// replaces, every other byte kept as stored, so <see cref="Build"/> gives the file back byte for byte (measured on the 30
/// levels whose collision lies in it):
/// <list type="bullet">
/// <item>block 0, the terrain textures (shared by the level's sub-areas: kept);</item>
/// <item>block 1, the sectors, laid out as Spyro 2's (a header whose first word is its length, the count, one offset per
/// sector, the sectors one after another; each sector as <see cref="Spyro2Sector"/>);</item>
/// <item>block 2, the ground kinds (shared by the sub-areas' collision: kept);</item>
/// <item>block 3, the sectors whose colours the game animates, laid out as Spyro 2's block 5 ([length][0x10][0x14][count]
/// [colour word]...: the empty form is 28 bytes in 16 levels);</item>
/// <item>three words (draw distances, kept), then the collision block, laid out as Spyro 2's (<see cref="Spyro2Collision"/>);</item>
/// <item>everything after it (the sky and further blocks) kept as stored.</item>
/// </list>
/// Unlike Spyro 2's it has no drawing tree and no sky-part table: the game draws the sectors in view. Seven levels keep
/// their collision in the main area's model file (sub-file 2) instead, the ground file holding an empty 4-byte block in its
/// place (Seashell Shore, Enchanted Towers, Lost Fleet, Fireworks Factory, Desert Ruins, Dino Mines, Super Bonus Round):
/// the model file starts [offset of its picture][block A, the sectors' visibility][block B] and, in those levels, a word -2
/// and the collision block, then the models. The game reads it there (0x8002B480: after blocks A and B a -2 means "the
/// collision follows", which sets the collision pointer 0x8006D150). Why those levels: their model file is the part a
/// sub-area's files load over (the ground file stays), so the main area's collision is not kept while Spyro is in a
/// sub-area, leaving the sub-areas more memory. <see cref="Parse"/> reads it from the model file given with the ground
/// file, and a new ground's collision goes back where the level keeps it (<see cref="BuildModels"/>).</summary>
public sealed class YearOfTheDragonTerrainFile
{
    /// <summary>The word that follows the model file's first two blocks when the collision follows it.</summary>
    public const int ModelCollisionMarker = -2;
    public byte[] TextureBlock { get; }
    /// <summary>Block 1's header bytes after its length word (the header length H, H - 4 more bytes).</summary>
    public byte[] SectorBlockHeader { get; }
    public IReadOnlyList<Spyro2Sector> Sectors { get; }
    public byte[] SectorBlock { get; }
    public byte[] KindBlock { get; }
    public IReadOnlyList<Spyro2GroundKindRecord> Kinds { get; }
    /// <summary>Block 3: the sectors whose colours the game animates.</summary>
    public byte[] AnimationBlock { get; }
    public byte[] Words { get; }
    public byte[] CollisionBlock { get; }
    public Spyro2Collision Collision { get; }
    public byte[] Rest { get; }
    /// <summary>The main area's model file as given to <see cref="Parse"/> (null: none), where in it the collision block
    /// starts when the level keeps its collision there (after the -2 word; 0: in the ground file), and the length of its
    /// block A, the sectors' visibility (0: none read).</summary>
    public byte[]? ModelFile { get; }
    public int ModelCollisionAt { get; }
    public bool CollisionInModels => ModelCollisionAt > 0;
    /// <summary>Block A of the main area's model file: for each part of the level (an octree of 2,048-unit cells round the
    /// camera) the sectors the game draws from there (0x8002D0FC marks them in a byte per sector at 0x1F800000; the draw
    /// loop 0x80022484 skips every sector not marked). It names the level's own sectors, so on a new ground it would hide
    /// new pieces wherever the old ones were out of sight: a new ground gets an empty block A, with which the game marks
    /// every sector drawn (as seven of its own sub-areas have it: Molten Crater's second, Crystal Islands' two…).</summary>
    public int VisibilityBytes { get; }

    private static readonly byte[] EmptySlot = [4, 0, 0, 0];

    private YearOfTheDragonTerrainFile(byte[] textures, byte[] sectorHeader, List<Spyro2Sector> sectors, byte[] sectorBlock, byte[] kindBlock,
        List<Spyro2GroundKindRecord> kinds, byte[] animation, byte[] words, byte[] collisionBlock, Spyro2Collision collision, byte[] rest,
        byte[]? modelFile = null, int modelCollisionAt = 0)
    {
        TextureBlock = textures; SectorBlockHeader = sectorHeader; Sectors = sectors; SectorBlock = sectorBlock; KindBlock = kindBlock; Kinds = kinds;
        AnimationBlock = animation; Words = words; CollisionBlock = collisionBlock; Collision = collision; Rest = rest;
        ModelFile = modelFile; ModelCollisionAt = modelCollisionAt;
        VisibilityBytes = modelFile is { } m && Blocks(m) is { } b ? b.A : 0;
    }

    /// <summary>The lengths of a main-area model file's block A and block B ([picture offset][A][B]...), or null.</summary>
    private static (int A, int B)? Blocks(byte[] models)
    {
        if (models.Length < 12) return null;
        int a = I32(models, 4);
        if (a < 4 || a % 4 != 0 || 4L + a + 4 > models.Length) return null;
        int b = I32(models, 4 + a);
        if (b < 4 || b % 4 != 0 || 4L + a + b > models.Length) return null;
        return (a, b);
    }

    /// <summary>Where the collision block starts in a main-area model file that keeps one (after [picture offset][block A]
    /// [block B] and the -2 word), or -1.</summary>
    public static int ModelCollision(byte[] models)
    {
        int at = 4;
        for (int k = 0; k < 2; k++)
        {
            if (at + 4 > models.Length) return -1;
            int length = I32(models, at);
            if (length < 4 || length % 4 != 0 || (long)at + length > models.Length) return -1;
            at += length;
        }
        return at + 8 <= models.Length && I32(models, at) == ModelCollisionMarker ? at + 4 : -1;
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    private static int Length(byte[] b, int at, string name)
    {
        if (at < 0 || at + 8 > b.Length) throw new InvalidDataException($"{name}'s ground file ends early.");
        int length = I32(b, at);
        if (length < 4 || length % 4 != 0 || (long)at + length > b.Length) throw new InvalidDataException($"{name}'s ground file is not laid out as the game's.");
        return length;
    }

    /// <summary>The ground file split; <paramref name="models"/>, the main area's model file, is where the seven levels that
    /// keep their collision there have it (without it those are refused in words).</summary>
    public static YearOfTheDragonTerrainFile Parse(byte[] terrain, string name, byte[]? models = null)
    {
        int at = 0;
        int texLength = Length(terrain, at, name);
        byte[] textures = terrain.AsSpan(0, texLength).ToArray();
        at += texLength;
        int sectorBlock = at, sectorLength = Length(terrain, at, name);
        int headerBytes = I32(terrain, at + 4);
        if (headerBytes < 4 || headerBytes % 4 != 0 || headerBytes > Spyro2LevelData.MaxSectorHeaderBytes) throw new InvalidDataException($"{name}'s sector list is malformed.");
        int count = I32(terrain, at + 4 + headerBytes);
        if (count is < 1 or > 1024 || headerBytes + 8 + 4 * count > sectorLength) throw new InvalidDataException($"{name}'s sector list is malformed.");
        byte[] sectorHeader = terrain.AsSpan(at + 4, headerBytes).ToArray();
        var offsets = Enumerable.Range(0, count).Select(s => sectorBlock + 4 + I32(terrain, at + 8 + headerBytes + 4 * s)).ToArray();
        if (offsets[0] != sectorBlock + 8 + headerBytes + 4 * count) throw new InvalidDataException($"{name}'s sectors do not follow their list.");
        List<Spyro2Sector> sectors = new(count);
        for (int s = 0; s < count; s++)
        {
            int end = s + 1 < count ? offsets[s + 1] : sectorBlock + sectorLength;
            if (end < offsets[s]) throw new InvalidDataException($"{name}'s sectors are not in order.");
            sectors.Add(Spyro2Sector.Read(terrain, offsets[s], end, s, name));
        }
        byte[] sectorBytes = terrain.AsSpan(sectorBlock, sectorLength).ToArray();
        at += sectorLength;
        int kindAt = at, kindLength = Length(terrain, at, name);
        byte[] kindBlock = terrain.AsSpan(at, kindLength).ToArray();
        var kinds = YearOfTheDragonLevelData.ReadGroundKinds(terrain, kindAt, name, out _).Select(k => new Spyro2GroundKindRecord(k.Type, [.. k.Parameters])).ToList();
        at += kindLength;
        int animationLength = Length(terrain, at, name);
        byte[] animation = terrain.AsSpan(at, animationLength).ToArray();
        at += animationLength;
        if (at + 16 > terrain.Length) throw new InvalidDataException($"{name}'s ground file ends early.");
        byte[] words = terrain.AsSpan(at, 12).ToArray();
        at += 12;
        if (I32(terrain, at) == 4)
        {
            int inModels = models is null ? -1 : ModelCollision(models);
            if (models is null || inModels < 0)
                throw new InvalidDataException($"{name} keeps its collision in its model file, not with its ground, and its model file is not laid out as the game's; the editor can't give it a new ground.");
            var inside = Spyro2Collision.Read(models, inModels, name);
            byte[] block = models.AsSpan(inModels, I32(models, inModels)).ToArray();
            return new(textures, sectorHeader, sectors, sectorBytes, kindBlock, kinds, animation, words, block, inside, terrain.AsSpan(at + 4).ToArray(), models, inModels);
        }
        var collision = Spyro2Collision.Read(terrain, at, name);
        int collisionLength = I32(terrain, at);
        byte[] collisionBlock = terrain.AsSpan(at, collisionLength).ToArray();
        at += collisionLength;
        return new(textures, sectorHeader, sectors, sectorBytes, kindBlock, kinds, animation, words, collisionBlock, collision, terrain.AsSpan(at).ToArray(), models);
    }

    /// <summary>A homeworld's doorway table: the block after the sky (the first block after the collision), [length][count]
    /// then a 68-byte record per doorway: five outline points (x, y, z words, world units: bottom, up, apex, down, bottom,
    /// the last-to-first edge on the floor, the outward side the way Spyro comes back out), the offset of the destination's
    /// sky picture drawn inside the outline, and the destination level's id in the high half of the last word. The game
    /// draws the destination's sky through the outline and brings Spyro back out of the level in front of it. Where it
    /// lies in <see cref="Rest"/> and its count, or null.</summary>
    public (int At, int Count)? PortalTable()
    {
        if (Rest.Length < 8) return null;
        int sky = I32(Rest, 0);
        if (sky < 4 || sky % 4 != 0 || (long)sky + 8 > Rest.Length) return null;
        int length = I32(Rest, sky), count = I32(Rest, sky + 4);
        if (count is < 1 or > 10 || length < 8 + PortalRecordBytes * count || (long)sky + length > Rest.Length) return null;
        return (sky, count);
    }

    public const int PortalRecordBytes = 68;

    /// <summary>The id of the level a doorway record leads to (the high half of its last word: 11-16, 21-26, ...).</summary>
    public int PortalLevel(int record)
    {
        var (at, count) = PortalTable() ?? throw new InvalidDataException("The level has no doorway table.");
        if (record < 0 || record >= count) throw new ArgumentOutOfRangeException(nameof(record));
        return I32(Rest, at + 8 + PortalRecordBytes * record + 64) >> 16;
    }

    /// <summary>A doorway record's five outline points (editor units).</summary>
    public IReadOnlyList<Vector3f> PortalOutline(int record)
    {
        var (at, count) = PortalTable() ?? throw new InvalidDataException("The level has no doorway table.");
        if (record < 0 || record >= count) throw new ArgumentOutOfRangeException(nameof(record));
        int r = at + 8 + PortalRecordBytes * record;
        return [.. Enumerable.Range(0, 5).Select(k => new Vector3f(I32(Rest, r + 12 * k) / 16f, I32(Rest, r + 12 * k + 4) / 16f, I32(Rest, r + 12 * k + 8) / 16f))];
    }

    /// <summary><see cref="Rest"/> with a new ground's doorway outlines written into the doorway table (as stored when it
    /// has none).</summary>
    private byte[] RestFor(YotdNewGround ground)
    {
        if (ground.Portals is not { Count: > 0 } portals || PortalTable() is not var (at, count)) return Rest;
        byte[] r = (byte[])Rest.Clone();
        foreach (var p in portals)
        {
            if (p.Length != 16 || p[0] < 0 || p[0] >= count) throw new InvalidDataException("A new ground's doorway is not laid out as the game's.");
            for (int k = 0; k < 15; k++) BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(at + 8 + PortalRecordBytes * p[0] + 4 * k), p[1 + k]);
        }
        return r;
    }

    /// <summary>The file as stored (byte for byte when nothing changed).</summary>
    public byte[] Build() => [.. TextureBlock, .. SectorBlock, .. KindBlock, .. AnimationBlock, .. Words, .. (CollisionInModels ? EmptySlot : CollisionBlock), .. Rest];

    /// <summary>The file with a new ground: the new sectors and collision (in a level that keeps its collision in the model
    /// file, the empty block stays and the collision goes there, <see cref="BuildModels"/>), no animated sectors (block 3
    /// emptied, its colour word kept), every other part as stored.</summary>
    public byte[] Build(YotdNewGround ground)
    {
        byte[] kinds = ground.Kinds is { } brought ? Spyro2TerrainCompiler.KindBlock([.. brought.Select(k => new Spyro2GroundKindRecord(k[0], [.. k.Skip(1)]))]) : KindBlock;
        byte[] textures = ground.TextureBlock ?? TextureBlock;
        byte[] head = [.. textures, .. Exporting.NativeFaceNeighbours.Numbered(ground.Sectors), .. kinds, .. Spyro2TerrainCompiler.EmptyBlock5(AnimationBlock), .. Words];
        byte[] collision = CollisionInModels ? EmptySlot : ground.Collision;
        // A homeworld's doorway table (in the rest, after the sky) stays at least as far into the file as the game's own: walking
        // into a doorway the game goes on drawing the destination's sky from that table while the level loads over the
        // homeworld from the bottom of memory up, and a smaller new ground brought the table down into the loading level's
        // way (the game stopped in its drawing code entering a random Sunny Villa from a random Sunrise Spring, emulator,
        // 2026-11-22). The collision block takes the difference at its end (its length word says so; nothing points there).
        int own = TextureBlock.Length + SectorBlock.Length + kinds.Length + AnimationBlock.Length + Words.Length + (CollisionInModels ? EmptySlot.Length : CollisionBlock.Length);
        if (ground.Portals is { Count: > 0 } && !CollisionInModels && head.Length + collision.Length < own)
        {
            int pad = (own - head.Length - collision.Length + 3) & ~3;
            collision = [.. collision, .. new byte[pad]];
            BinaryPrimitives.WriteInt32LittleEndian(collision, collision.Length);
        }
        return [.. head, .. collision, .. RestFor(ground)];
    }

    /// <summary>The main area's model file for a new ground (null: no model file given, or nothing in it changes): block A
    /// (the old sectors' visibility, <see cref="VisibilityBytes"/>) emptied, so the game draws every new sector in view;
    /// the new ground's collision where the level keeps its own in this file; its first word (the offset of the picture
    /// at its end) moved with what follows, every other byte as stored. The models move by as much
    /// (<see cref="NewModelOffset"/>; the registrations that name them are moved by
    /// <see cref="YearOfTheDragonTerrainCompiler.Write"/>).</summary>
    public byte[]? BuildModels(YotdNewGround ground)
    {
        if (ModelFile is not { } models || (!CollisionInModels && VisibilityBytes <= 4)) return null;
        bool empty = VisibilityBytes > 4;
        int afterA = 4 + VisibilityBytes;
        List<byte> r = [.. models.AsSpan(0, 4)];
        r.AddRange(empty ? EmptySlot : models.AsSpan(4, VisibilityBytes).ToArray());
        if (CollisionInModels)
        {
            r.AddRange(models.AsSpan(afterA, ModelCollisionAt - afterA).ToArray());
            r.AddRange(ground.Collision);
            r.AddRange(models.AsSpan(ModelCollisionEnd).ToArray());
        }
        else r.AddRange(models.AsSpan(afterA).ToArray());
        byte[] built = [.. r];
        int picture = I32(models, 0), moved = NewModelOffset(picture, ground);
        if (picture > 0 && moved >= 0) BinaryPrimitives.WriteInt32LittleEndian(built, moved);
        return built;
    }

    /// <summary>Where a place in the main area's model file as stored lies in <see cref="BuildModels"/>'s (-1: inside a block
    /// that was replaced).</summary>
    public int NewModelOffset(int offset, YotdNewGround ground)
    {
        int shiftA = VisibilityBytes > 4 ? 4 - VisibilityBytes : 0;
        if (offset < 4) return offset;
        if (offset < 4 + VisibilityBytes) return shiftA == 0 ? offset : -1;
        if (!CollisionInModels || offset < ModelCollisionAt) return offset + shiftA;
        if (offset < ModelCollisionEnd) return -1;
        return offset + shiftA + ground.Collision.Length - CollisionBlock.Length;
    }

    /// <summary>How much the main area's model file grows with a new ground (block A emptied, the collision where the level
    /// keeps it there); 0 when it does not change.</summary>
    public int ModelShift(YotdNewGround ground) => BuildModels(ground) is { } m ? m.Length - ModelFile!.Length : 0;

    /// <summary>The model file's end of its collision block (where the models start), as stored.</summary>
    public int ModelCollisionEnd => ModelCollisionAt + CollisionBlock.Length;
}

/// <summary>A Year of the Dragon level's main-area ground replaced (a random level built in its place): the compiled sector
/// block and collision block the export writes into the level's ground file in place of its own. The level keeps its
/// textures, ground kinds, sky, sounds, models, sub-areas and the code of its objects. Kept in
/// <see cref="YotdAreaEdits.NewGround"/> (yotd-edits.json, main area only).</summary>
public sealed class YotdNewGround
{
    /// <summary>What the ground is ("a random level (QUIET FOLD, seed 1234)").</summary>
    public string Name { get; set; } = "";
    /// <summary>The level it was compiled for (game order) and the SHA-256 of that level's release ground file, whose
    /// textures and ground kinds the compiled faces use.</summary>
    public int Level { get; set; }
    public string Against { get; set; } = "";
    /// <summary>The sector block and the collision block, each whole with its length word.</summary>
    public byte[] Sectors { get; set; } = [];
    public byte[] Collision { get; set; } = [];
    public int Faces { get; set; }
    public int Triangles { get; set; }
    /// <summary>A homeworld's doorway records' new outlines: per record [its number, then five points' x, y, z in world
    /// units] (null: none change).</summary>
    public List<int[]>? Portals { get; set; }
    /// <summary>A homeworld's return places that move with its doorways (<see cref="YearOfTheDragonHomeworlds.Write"/>: per
    /// level [its index, x, y, z in world units, heading 0-255]; for the boss, [the homeworld's index, x, y, z, the heading
    /// word]; null: none).</summary>
    public List<int[]>? Returns { get; set; }
    /// <summary>The level's sub-area doorways where the new ground has them (<see cref="YearOfTheDragonSubDoorways.Rows"/>:
    /// per doorway [its sub-area, Spyro's place coming back out x, y, z and heading, the trigger box and the second box, the
    /// reach, the condition]; null: none move).</summary>
    public List<int[]>? SubDoors { get; set; }
    /// <summary>Original object indices used by scripted encounters, chases and doorways. Keep the
    /// game script's targets in place when using Random Objects again or swapping guest creatures.</summary>
    public List<int>? LinkedObjects { get; set; }
    /// <summary>Verify the playable random layout again after the editor has fitted all objects.</summary>
    public bool CheckCompletion { get; set; }
    /// <summary>"Everything new" (<see cref="YearOfTheDragonEverythingNew"/>): the eggs whose task needed the old ground, put
    /// on the new ground to pick up, per egg [its number in the level, x, y, z in world units, heading] (written after the
    /// main area's objects as the game's own placed eggs; null: none).</summary>
    public List<int[]>? TaskEggs { get; set; }
    /// <summary>New objectives: people of the level who give an egg for something this ground has (<see cref="YearOfTheDragonTasks"/>; the
    /// egg's number is the task's <see cref="Spyro2.Spyro2LevelTask.Orb"/>). Such an egg lies nowhere.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Spyro2.Spyro2LevelTask>? Tasks { get; set; }
    /// <summary>The original thieves with their carried eggs and routes on this ground.</summary>
    public List<YotdThiefChase>? ThiefChases { get; set; }

    internal bool OnThiefChase(int index) => ThiefChases?.Any(c => c.Contains(index)) == true;
    /// <summary>Every egg of the main area that lies on the new ground to pick up (its own placed eggs and
    /// <see cref="TaskEggs"/>; null: a ground made before "everything new", whose tasks the map judges one by one).</summary>
    public List<int>? Eggs { get; set; }
    /// <summary>Moneybags' price-table rows no longer sold on this ground (he sold a piece of the old ground: left out).</summary>
    public List<int>? OpenedRows { get; set; }
    /// <summary>Own-data words changed on this ground, per change [object, word, value] (a homeworld doorway that no longer
    /// waits for a piece of the old ground).</summary>
    public List<int[]>? OwnWords { get; set; }
    /// <summary>What the level's own chests beside baskets, vases and bottles are worth (<see cref="YearOfTheDragonHolders"/>: each opens here by
    /// the player's own moves or its key, its gems lie round it, and the finished level is checked for that; the sum it is held to is read from
    /// the player's disc, so a kind named later never makes this one stale); null: a ground made
    /// before 2026-12-23, whose chests are made to open but whose gems lie where they were put.</summary>
    public int? HolderGems { get; set; }
    /// <summary>What became of the level's tasks, in words (for the Random Game's window).</summary>
    public List<string>? TaskWords { get; set; }
    /// <summary>A homeworld's pieces kept whole on the new ground ("vehicle", "portal": the way to the Sorceress, "chase":
    /// Moneybags' chase run over the new ground; <see cref="YearOfTheDragonEverythingNew.Groups"/>; null: none).</summary>
    public List<string>? Together { get; set; }
    /// <summary>The main area's fall height (world units) the new ground needs: just under its deadly liquids that have no
    /// collision (<see cref="Spyro2.HurtWater"/>; Create BIN writes it into the executable's table,
    /// <see cref="YearOfTheDragonTerrainCompiler.FallHeightTable"/>, after the code the game checks); null: the level's own.</summary>
    public int? FallHeight { get; set; }
    /// <summary>The main area's ground kinds when the new ground brought one (deadly sinking ground for Spyro the Dragon's
    /// liquids, after the level's own: [type, parameters...]; <see cref="YearOfTheDragonSinkDeath"/>); null: the level's own.</summary>
    public List<int[]>? Kinds { get; set; }
    /// <summary>The level's texture block with the textures the new ground brought appended (2026-11-30: a liquid of a kind the
    /// level has none of, from another Year of the Dragon level; null: the level's own block).</summary>
    public byte[]? TextureBlock { get; set; }
    /// <summary>The brought textures' pictures and palettes, written into the level's half of texture memory (sub-file 0;
    /// null: none).</summary>
    public List<Spyro2VramPatch>? Pictures { get; set; }
    /// <summary>The splash's spray sprite the new ground placed in texture memory (2026-11-30: a level that drowns Spyro; its
    /// two sprite-entry words, <see cref="SinkProgram.SprayWords"/>; null: none).</summary>
    public int[]? Spray { get; set; }

    /// <summary>Reward landmarks on the compiled ground, used when arranging collectibles in the editor.</summary>
    public List<DesignSpot>? RewardSites { get; set; }

    /// <summary>Automatic tint underneath generated terrain. Absent for an open void.</summary>
    public ColorRgba? FloorTint { get; set; }

    /// <summary>The open water's colour as the level draws it from afar, for the sky from the horizon down to where that water ends
    /// (<see cref="Sky.NativeSkyBelow"/>). Null: none, or a ground made before 2026-12-22.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ColorRgba? SeaTint { get; set; }

    /// <summary>The ground's tint goes on under the level to straight below, and may grow the ground's file by a sector
    /// (<see cref="Sky.NativeSkyBelow"/>). Null: a ground made before 2026-12-23, whose tint stays as it was.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? TintWhole { get; set; }

    [JsonIgnore] public bool IsEmpty => Sectors.Length == 0;
}

/// <summary>Choices for <see cref="YearOfTheDragonTerrainCompiler.Compile(YearOfTheDragonDisc, YearOfTheDragonLevel, SceneDocument, YotdTerrainCompileOptions?)"/>.</summary>
public sealed record YotdTerrainCompileOptions
{
    /// <summary>Spyro's start (editor units; null: the scene's spawn) and heading (0-255; null: the scene's).</summary>
    public Vector3f? Start { get; init; }
    public int? Heading { get; init; }
    /// <summary>The average colour of a scene texture (for matching it to one of the level's own textures); null or a null
    /// answer: the faces' own colours.</summary>
    public Func<AuthoredMaterial, ColorRgba?>? MaterialColour { get; init; }
    /// <summary>Water Spyro swims in (Year of the Dragon's rule, where the level has swimming water of its own) or Spyro the
    /// Dragon's rule (water is the level's sinking ground).</summary>
    public Spyro2WaterRule Water { get; init; } = Spyro2WaterRule.Swim;
    /// <summary>The seed the level's objects are placed afresh with (the same seed, the same places).</summary>
    public long Seed { get; init; } = 1;
    public string? Name { get; init; }
    /// <summary>A homeworld's doorway places the random level kept (<see cref="RandomLevelResult.Doorways"/>, made with
    /// <see cref="RandomLevelOptions.Doorways"/> = <see cref="YearOfTheDragonTerrainCompiler.DoorwayCount"/>): each of
    /// the homeworld's doorways stands at one, in the order of the doorways' numbers.</summary>
    public IReadOnlyList<DoorwaySpot>? Doorways { get; init; }
    /// <summary>"Everything new" (<see cref="YearOfTheDragonEverythingNew"/>): each task that needed the level's own ground
    /// has its egg put on the new ground to pick up, its thief and the Moneybags who sold a piece of the old ground left out.</summary>
    public bool EverythingNew { get; init; }
    /// <summary>Deadly water, ooze and lava (Spyro the Dragon's always are) cost Spyro a life (<see cref="Spyro2.HurtWater"/>):
    /// the level's deadly sinking ground where it has it, else no collision there and the main area's fall height just
    /// under them (<see cref="YotdNewGround.FallHeight"/>). False: as before 2026-11-29 (the level's nearest ground, else
    /// plain ground).</summary>
    public bool KeepDeadly { get; init; } = true;
    /// <summary>Deadly liquids sink Spyro in every level (2026-11-29, <see cref="YearOfTheDragonSinkDeath"/>): a level without
    /// sinking ground of its own is given the deadly sinking kind, and Create BIN gives it Spyro's sinking (the code and his
    /// sinking piece). False: as before (elsewhere he falls into the liquid).</summary>
    public bool SinkEverywhere { get; init; } = true;
    /// <summary>A liquid of the kind from another Year of the Dragon level (2026-11-30), brought into the level's texture
    /// memory for the new ground's liquids when the level has none of that kind (Cloud Spires and Icy Peak have no water).
    /// Null or a null answer: none (as before: the level's nearest texture). The disc's compile gives
    /// <see cref="YearOfTheDragonTerrainCompiler.LiquidStandIns"/> when this is null.</summary>
    public Func<SurfaceRole, Spyro2TexturePicture?>? LiquidStandIn { get; init; }
    /// <summary>The splash's spray sprite (Sunny Villa's, <see cref="YearOfTheDragonSinkDeath.SpraySprite"/>), placed in the
    /// level's texture memory for a level that drowns Spyro (null: Create BIN looks for room then). The disc's compile reads
    /// it when this is null.</summary>
    public (ushort[] Pixels, ushort[] Clut)? Spray { get; init; }
    /// <summary>Bring the scene's own pictures into the level (2026-12-21), in the place of the pictures only its old main
    /// ground drew; false: as before, the level's own textures nearest in colour.</summary>
    public bool OwnPictures { get; init; } = true;
    /// <summary>A scene texture's picture (<see cref="Spyro2TerrainCompileOptions.MaterialPicture"/>); null: picture files only.</summary>
    public Func<AuthoredMaterial, Spyro2TexturePicture?>? MaterialPicture { get; init; }
}

/// <summary>One of a homeworld's doorways to its levels as the game has it: its number (the ground kind's parameter: the
/// doorway's place in the homeworld's list), the ground kind that is it (type 6), the middle of its collision (vertical
/// triangles across the opening), its bottom and top, and its record in the homeworld's doorway table
/// (<see cref="YearOfTheDragonTerrainFile.PortalTable"/>: -1 none) with the record's five outline points (editor units).</summary>
public sealed record YotdDoorway(int Param, int Kind, Vector3f Centre, float Bottom, float Top, int Record, IReadOnlyList<Vector3f> Outline);

/// <summary>What compiling a scene into a Year of the Dragon level came to.</summary>
public sealed record YotdTerrainCompileReport
{
    public required string Level { get; init; }
    public int SceneFaces { get; init; }
    public int Faces { get; init; }
    public int Sectors { get; init; }
    public int Triangles { get; init; }
    public float Lifted { get; init; }
    /// <summary>How far the scene was moved to lie where the level's own ground lay (editor units; z: <see cref="Lifted"/>).</summary>
    public Vector3f Shifted { get; init; }
    /// <summary>Quarter turns (anticlockwise seen from above, about the origin) before the shift.</summary>
    public int Turns { get; init; }
    public IReadOnlyList<(string Material, int Texture)> Textures { get; init; } = [];
    public int ObjectsPlaced { get; init; }
    public int ObjectsKept { get; init; }
    public int Gems { get; init; }
    public int Eggs { get; init; }
    public int MemoryGrowth { get; init; }
    public int MemoryRoom { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = [];
    /// <summary>The new ground's liquid faces (scene face, its liquid) and the liquid the level's texture each took is
    /// (null: none).</summary>
    internal IReadOnlyList<(int Face, SurfaceRole Wanted, SurfaceRole? Shown, bool Brought)> Liquids { get; init; } = [];
    /// <summary>Every face (by the scene's surface), the level's texture it took and that texture's role
    /// (<see cref="Generation.TextureRoles"/>; unknown: brought with its own picture, or not known), and whether it was brought.</summary>
    internal IReadOnlyList<(int Face, int Texture, TextureRole Shown, bool Brought)> Roles { get; init; } = [];
    /// <summary>For study: some of the new ground's deadly liquids Spyro falls into, each with flat ground beside it
    /// (<see cref="Spyro2.HurtWater"/>; editor units, where the ground lies in the level).</summary>
    public IReadOnlyList<(Vector3f Wet, Vector3f Shore)> HoleSpots { get; init; } = [];
}

/// <summary>An object of the main area placed afresh over the new ground: its index (release numbering), where, which way
/// it faces, and whether the places its own data keeps (its home, its path) move with it.</summary>
public sealed record YotdPlacement(int Index, int Class, string Role, Vector3f Position, int Heading, bool PlacesFollow);

/// <summary>The compiled ground, Spyro's start and the main area's objects placed over it (<see cref="ApplyTo"/>).</summary>
public sealed record YotdTerrainCompileResult(YotdNewGround Ground, Vector3f Start, int Heading, IReadOnlyList<YotdPlacement> Placed, YotdTerrainCompileReport Report)
{
    /// <summary>Objects the ground leaves out ("everything new": thieves whose egg lies on the ground, Moneybags selling a
    /// piece of the old ground).</summary>
    public IReadOnlyList<YotdTakenOut> TakenOut { get; init; } = [];

    /// <summary>Puts the new ground into the main area's edits: the ground, Spyro's start, the objects placed afresh (their
    /// earlier changes replaced; copies added before stay where they were put).</summary>
    public void ApplyTo(YotdAreaEdits edits)
    {
        if (edits.Level != Ground.Level || edits.Area != 0) throw new InvalidDataException($"This ground was made for {YearOfTheDragonLevels.All[Ground.Level].Name}'s main area.");
        edits.NewGround = Ground;
        edits.SetStart(Start, Heading);
        foreach (var p in Placed)
        {
            var change = edits.Change(p.Index);
            change.Removed = false;
            change.Position = p.Position;
            change.Heading = p.Heading;
            change.PlacesFollow = p.PlacesFollow ? true : null;
        }
        foreach (var t in TakenOut)
        {
            var change = edits.Change(t.Index);
            change.Position = null; change.Heading = null; change.PlacesFollow = null;
            change.Removed = true;
        }
    }
}

/// <summary>Replaces a Year of the Dragon level's main-area ground with a <see cref="SceneDocument"/>'s faces (a random
/// level), sharing <see cref="Spyro2TerrainCompiler"/>'s pieces (the two games store sectors and collision alike): the
/// faces in the game's steps, cut into sectors (at most <see cref="MaxSectors"/>, as many as the release's most; at most
/// <see cref="MaxFaces"/> faces, as many as its largest main area, Midnight Mountain), each textured with the level's own
/// texture nearest in colour among those it uses the same way (floor, wall or ceiling); the collision with the level's own
/// ground kinds (water Spyro swims in only where the level has swimming water: his swimming moves come with the level);
/// the level's sub-areas, which share its textures and ground kinds, are kept as they are. The level's main-area objects
/// are placed afresh over the new ground (<see cref="YearOfTheDragonNewGroundObjects"/>): the same gems (so the level's
/// gem total still adds up), the same eggs (the game counts them in its code), its baskets, vases, creatures and people;
/// its unseen helpers stay where they were. Refusals are <see cref="InvalidDataException"/>s in words for the user.</summary>
public static class YearOfTheDragonTerrainCompiler
{
    /// <summary>The release's most sectors in a main area (Agent 9's Lab) and most near faces (Midnight Mountain).</summary>
    public const int MaxSectors = 215, MaxFaces = 7464;
    /// <summary>The executable's fall heights (RAM 0x800677C8, file 0x57FC8): four words per level (its main area and
    /// sub-areas 1-3, world units); every frame (0x8003EB1C) Spyro lower than his area's falls to his death (state 127, the
    /// camera looking down at him, 0x8003EC44), and so does Spyro within 2,048 world units (128 editor units) of the
    /// world's x or y origin (0x8003EC9C). Sunny Villa's is 672.8 editor units: a new ground below it killed Spyro on
    /// arrival over and over (seen in the emulator, 2026-11-22: he never moved, the camera looked down at him).</summary>
    public const uint FallHeightTable = 0x800677C8;
    public const float NearOrigin = 128;
    /// <summary>The new ground's lowest point stays this far over the fall height (a dive to a lake's bed included).</summary>
    public const float FallMargin = 48;

    /// <summary>An area's fall height in editor units (0: none) from the executable.</summary>
    public static float FallHeight(byte[] executable, YearOfTheDragonLevel level, int area = 0)
    {
        int at = (int)(FallHeightTable - 0x80010000 + 0x800) + 16 * level.Index + 4 * Math.Clamp(area, 0, 3);
        if (at + 4 > executable.Length) throw new InvalidDataException("The Year of the Dragon executable is too short.");
        return BinaryPrimitives.ReadInt32LittleEndian(executable.AsSpan(at)) / 16f;
    }

    /// <summary>The executable with the main-area fall height of every level whose new ground needs its own (deadly liquids
    /// Spyro falls into: <see cref="YotdNewGround.FallHeight"/>, <see cref="Spyro2.HurtWater"/>); the same array when none
    /// does. The table lies after the code the game checks (<see cref="YearOfTheDragonSongs.ChecksummedCodeEnd"/>).</summary>
    public static byte[] FallHeights(byte[] exe, YotdEdits edits)
    {
        if (FallHeightTable <= YearOfTheDragonSongs.ChecksummedCodeEnd) throw new InvalidOperationException("The fall heights must lie after the code the game checks.");
        byte[]? result = null;
        foreach (var a in edits.Areas.Where(a => a.Area == 0 && a.NewGround is { FallHeight: int } && a.Level is >= 0 and < YearOfTheDragonLevels.Count))
        {
            int at = (int)(FallHeightTable - 0x80010000 + 0x800) + 16 * a.Level;
            if (at + 4 > exe.Length) throw new InvalidDataException("The Year of the Dragon executable is too short.");
            int h = Math.Max(0, a.NewGround!.FallHeight!.Value);
            if (BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at)) == h) continue;
            result ??= (byte[])exe.Clone();
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), h);
        }
        return result ?? exe;
    }

    /// <summary>Why a level can't take a new ground (null: it can).</summary>
    public static string? Refusal(YearOfTheDragonLevel level, byte[]? entry = null)
    {
        string name = level.Name;
        string? why = YearOfTheDragonAreas.Play(level) switch
        {
            YearOfTheDragonPlay.Speedway => $"{name} is a speedway, flown through rings: a random level is built for Spyro on foot. Choose one of the homeworld's other levels.",
            YearOfTheDragonPlay.Boss => $"{name} is a boss's arena: the fight is made for its own ground. Choose one of the homeworld's levels.",
            YearOfTheDragonPlay.Sparx => $"{name} is played as Sparx from above: a random level is built for Spyro on foot. Choose one of the homeworld's other levels.",
            YearOfTheDragonPlay.Bonus => $"{name} is the bonus level, made for its own ground. Choose one of the homeworlds' levels.",
            _ => null,
        };
        if (why != null) return why;
        if (level.Index == AgentNineLab)
            return $"{name} could not be tested with a new ground: started from a New Game in the emulator it stops as it loads, its own level too, so a new ground there is not offered yet. Choose one of the homeworld's other levels.";
        if (entry == null) return null;
        try { _ = Terrain(level, entry); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>Agent 9's Lab: refused (2026-11-22: started from a New Game in the emulator the game stops as it loads,
    /// its release level too (a loop at 0x800597A8 called from 0x800596E0), so no new ground there could be played).</summary>
    public const int AgentNineLab = 33;

    /// <summary>The object that marks a homeworld's doorway (one in each opening: its own data names the level it leads to
    /// and the eggs it needs; Spyro comes back out of that level in front of it).</summary>
    public const int DoorwayMarker = 0x3DC;

    /// <summary>The release's doorways to levels (ground kinds of type 6) per homeworld: Sunrise Spring, Midday Garden and
    /// Evening Lake six, Midnight Mountain seven (its last to the Super Bonus Round); 0 elsewhere.</summary>
    public static int DoorwayCount(YearOfTheDragonLevel level) => level.Index switch { 0 or 9 or 18 => 6, 27 => 7, _ => 0 };

    /// <summary>A homeworld's doorways as its main area has them, by number.</summary>
    public static IReadOnlyList<YotdDoorway> Doorways(YearOfTheDragonAreaData data, YearOfTheDragonTerrainFile file)
    {
        var table = file.PortalTable();
        var records = table is { } t ? Enumerable.Range(0, t.Count).Select(file.PortalOutline).ToList() : [];
        List<YotdDoorway> list = [];
        for (int k = 0; k < data.GroundKinds.Count; k++)
        {
            var kind = data.GroundKinds[k];
            if (kind.Type != 6 || kind.Parameters.Count == 0) continue;
            var tris = data.Collision.Where(t => t.Kind == k).ToList();
            if (tris.Count == 0) continue;
            var c = tris.SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
            var centre = new Vector3f(c.Average(v => v.X), c.Average(v => v.Y), c.Average(v => v.Z));
            // Its record: the one its number names (the game's way: 0x80040250 passes the kind's parameter to 0x80053FD0, which
            // reads that record; Evening Lake's Bentley's Outpost record lies 800 units over its doorway's triangles), else the
            // one whose outline's middle lies nearest.
            int record = kind.Parameters[0] >= 0 && kind.Parameters[0] < records.Count ? kind.Parameters[0] : records.Count == 0 ? -1 : Enumerable.Range(0, records.Count).MinBy(r =>
            {
                var o = records[r];
                float x = o.Average(v => v.X) - centre.X, y = o.Average(v => v.Y) - centre.Y, z = o.Average(v => v.Z) - centre.Z;
                return x * x + y * y + z * z;
            });
            list.Add(new(kind.Parameters[0], k, centre, c.Min(v => v.Z), c.Max(v => v.Z), record, record >= 0 ? records[record] : []));
        }
        return [.. list.OrderBy(d => d.Param)];
    }

    /// <summary>The doorway (its number) each doorway marker belongs to: the one that leads to the level the marker's own first
    /// word (<paramref name="own"/>) names, else the nearest. (By nearness alone, as until 2026-12-23, Evening Lake's Honey
    /// Speedway marker, its name and the eggs it needs, went to Bentley's Outpost's doorway and its own had none.)</summary>
    internal static Dictionary<int, int> MarkerDoorways(IReadOnlyList<YotdAreaObject> objects, IReadOnlyList<YotdDoorway> doors, YearOfTheDragonTerrainFile file, IReadOnlyDictionary<int, int[]> own)
    {
        Dictionary<int, int> of = [];
        foreach (var o in objects.Where(o => o.Class == DoorwayMarker))
            of[o.Index] = ((own.TryGetValue(o.Index, out var w) && w.Length > 0 ? doors.FirstOrDefault(d => d.Record >= 0 && file.PortalLevel(d.Record) == w[0]) : null)
                ?? doors.MinBy(d => (d.Centre.X - o.Position.X) * (d.Centre.X - o.Position.X) + (d.Centre.Y - o.Position.Y) * (d.Centre.Y - o.Position.Y) + (d.Centre.Z - o.Position.Z) * (d.Centre.Z - o.Position.Z))!).Param;
        return of;
    }

    /// <summary>A doorway's opening the size of its own (its record's outline: width, height at the sides, height of the
    /// apex), as a five-point gable like the game's (<see cref="DoorwayShapes.GableGate"/>'s order: bottom right, up,
    /// apex, down, bottom left); a gable gate's when the record is unknown.</summary>
    internal static DoorwayShape OpeningShape(YotdDoorway door)
    {
        if (door.Outline.Count != 5) return DoorwayShapes.GableGate;
        var o = door.Outline;
        double w = Math.Clamp(Math.Sqrt((o[0].X - o[4].X) * (o[0].X - o[4].X) + (o[0].Y - o[4].Y) * (o[0].Y - o[4].Y)), 64, 256) / 2;
        double side = Math.Clamp(Math.Max(o[1].Z - o[0].Z, o[3].Z - o[4].Z), 48, 320), apex = Math.Clamp(o[2].Z - Math.Min(o[0].Z, o[4].Z), side + 8, 400);
        return DoorwayShapes.GableGate with { Id = "yotd-doorway", Name = "Year of the Dragon doorway", Opening = [(w, 0), (w, side), (0, apex), (-w, side), (-w, 0)] };
    }

    /// <summary>The scene with a homeworld's doorways at the random level's doorway places (in order): each a frame of the
    /// place's shape (<see cref="DoorwayShapes.Frame"/>, the random level's stonework) round an opening whose faces are
    /// the doorway (<see cref="AuthoredSurfaceKind.Portal"/>: the doorway's number in the second parameter); and where each
    /// opening's middle is, with the way Spyro faces coming back out of it.</summary>
    internal static (SceneDocument Scene, Dictionary<int, (Vector3f At, int Heading, IReadOnlyList<Vector3f> Outline)> Openings) WithDoorways(SceneDocument scene, IReadOnlyList<YotdDoorway> doors, IReadOnlyList<DoorwaySpot> spots)
    {
        List<AuthoredSurface> added = [];
        List<AuthoredCollisionFace> walls = [];
        Dictionary<int, (Vector3f, int, IReadOnlyList<Vector3f>)> openings = [];
        for (int i = 0; i < doors.Count; i++)
        {
            var spot = spots[i];
            var shape = ShapeAt(doors[i], spot);
            var material = spot.Face ?? scene.Surfaces.FirstOrDefault(f => f.Material != null)?.Material;
            int k = 0;
            foreach (var f in spot.Arch != null ? [] : DoorwayShapes.Frame(shape, 1, spot.Position, spot.Heading))
                added.Add(new AuthoredSurface($"yotd-door{doors[i].Param}-frame{k++}", f.Corners, (f.Part == DoorwayFramePart.Face ? spot.Tint : spot.TintSide ?? spot.Tint) is { } tint ? DoorwayStyles.Under(f.Shade, tint) : f.Shade, f.Part == DoorwayFramePart.Face ? material : spot.Side ?? material));
            var outline = DoorwayShapes.OutlineInLevel(shape, 1, spot.Position, spot.Heading).Select(p => new Vector3f(MathF.Round((float)p.X), MathF.Round((float)p.Y), MathF.Round((float)p.Z))).ToList();
            // The opening is the doorway (unseen: the game draws the destination's sky through it from the doorway table), its
            // triangles in both turns: one turn meets Spyro only from one side. With the other turn missing he was taken 23 units
            // past the opening, and the game, which sends him away from the side he is on, turned him right round.
            foreach (var (a, b, c) in Exporting.NativeHubPortals.EntryTriangles(outline))
                walls.Add(new AuthoredCollisionFace([a, b, c], AuthoredSurfaceKind.Portal(0, doors[i].Param)));
            float top = outline.Max(p => p.Z);
            openings[doors[i].Param] = (new Vector3f(spot.Position.X, spot.Position.Y, MathF.Round((spot.Position.Z + top) / 2)), (spot.Heading + 128) & 0xFF, outline);
        }
        return (scene with { Surfaces = [.. scene.Surfaces, .. added], CollisionFaces = [.. scene.CollisionFaces ?? [], .. walls] }, openings);
    }

    /// <summary>The shape a doorway stands in at a place of a new ground.</summary>
    private static DoorwayShape ShapeAt(YotdDoorway door, DoorwaySpot spot)
    {
        // (Since 2026-12-22 each in a shape and colour of the look behind it, as wide to walk into and as high as the release's
        // doorway; or in one of the games' own arches, which stands in the level already: DoorwayStyles.)
        var shape = OpeningShape(door);
        return !DoorwayStyles.On ? shape : spot.Opening ?? (DoorwayShapes.FindFive(spot.Shape) is { } styled ? DoorwayShapes.Sized(styled, shape) : shape);
    }

    /// <summary>The outline as the game's doorway table has it, in its place: on the far edge of the made frame's inner sides
    /// (<see cref="DoorwayShapes.SkyEdge"/>), or of the innermost stone of the games' own arch it stands in
    /// (<see cref="ArchSky"/>; where that can't be measured, past the arch and a little larger there). What Spyro walks into stays in
    /// the middle, where everything round a doorway is measured from.</summary>
    internal static IReadOnlyList<Vector3f> Drawn(IReadOnlyList<Vector3f> outline, YotdDoorway door, DoorwaySpot spot, SceneDocument scene)
    {
        if (!DoorCourt.On) return outline;
        if (spot.Arch != null)
        {
            var (gx, gy) = DoorwayShapes.Facing(spot.Heading); var at = spot.Position;
            (double U, double D, double V) Local(Vector3f p) => (-(p.X - at.X) * gy + (p.Y - at.Y) * gx, (p.X - at.X) * gx + (p.Y - at.Y) * gy, p.Z - at.Z);
            if (ArchSky.Measure(scene.Surfaces.Select(s => s.Vertices.Select(Local).ToArray()), [.. outline.Select(p => (Local(p).U, Local(p).V))], outline.Count, exactly: true) is { } arch)
                return [.. arch.Outline.Select(p => DoorwayShapes.Place(at, spot.Heading, p.U, p.V, arch.Back)).Select(p => new Vector3f((float)p.X, (float)p.Y, (float)p.Z))];
        }
        var (back, wide, high) = (spot.Back, spot.Larger.Wide, spot.Larger.High);
        if (spot.Arch == null)
        {
            var shape = ShapeAt(door, spot);
            back = (float)shape.FrameDepth;
            wide = high = DoorwayShapes.SkyEdge;
        }
        var (fx, fy) = DoorwayShapes.Facing(spot.Heading);
        float foot = outline.Min(p => p.Z), mx = (outline[0].X + outline[^1].X) / 2, my = (outline[0].Y + outline[^1].Y) / 2;
        return [.. outline.Select(p =>
        {
            float across = (p.X - mx) * (float)-fy + (p.Y - my) * (float)fx, aside = MathF.Abs(across) < 4 ? 0 : MathF.Sign(across) * wide;
            return new Vector3f(MathF.Round(p.X + back * (float)fx - aside * (float)fy), MathF.Round(p.Y + back * (float)fy + aside * (float)fx), p.Z > foot + 4 ? MathF.Round(p.Z + high) : p.Z);
        })];
    }

    /// <summary>Where a doorway's name is written: over the middle of the opening at the height it had, as far out in front of it as
    /// it was, or clear of the front of whatever frames the opening here (a made frame, a games' own arch). The games write a level's
    /// name across its doorway, wider than the opening when it is long ("CRYSTAL GLACIER"), so it must hang in front of the posts.</summary>
    internal static Vector3f NamePlace(SceneDocument scene, (Vector3f At, int Heading, IReadOnlyList<Vector3f> Outline) opening, Vector3f name)
    {
        const float half = 112, low = 20, high = 140, most = 80, clear = 8;
        var o = opening.Outline;
        float bx = (o[0].X + o[^1].X) / 2, by = (o[0].Y + o[^1].Y) / 2, bz = MathF.Min(o[0].Z, o[^1].Z);
        double way = opening.Heading / 128.0 * Math.PI;
        float fx = (float)Math.Cos(way), fy = (float)Math.Sin(way), front = Math.Max(0, (name.X - bx) * fx + (name.Y - by) * fy);
        foreach (var s in scene.Surfaces)
        {
            var v = s.Vertices;
            if (v.Length < 3 || v.All(p => MathF.Abs(p.X - bx) > 400 || MathF.Abs(p.Y - by) > 400)) continue;
            for (int t = 1; t + 1 < v.Length; t++)
                for (int i = 0; i <= 6; i++)
                    for (int j = 0; i + j <= 6; j++)
                    {
                        float a = i / 6f, b = j / 6f;
                        float x = v[0].X + a * (v[t].X - v[0].X) + b * (v[t + 1].X - v[0].X) - bx, y = v[0].Y + a * (v[t].Y - v[0].Y) + b * (v[t + 1].Y - v[0].Y) - by, z = v[0].Z + a * (v[t].Z - v[0].Z) + b * (v[t + 1].Z - v[0].Z) - bz;
                        float ahead = x * fx + y * fy;
                        if (z >= low && z <= high && ahead > front - clear && ahead <= most && MathF.Abs(x * fy - y * fx) <= half) front = ahead + clear;
                    }
        }
        return new(MathF.Round(bx + front * fx), MathF.Round(by + front * fy), name.Z);
    }

    /// <summary>The stone arch of the way home: one in every ordinary level of the game, none in its homeworlds.</summary>
    public const int HomeArch = 0x0B6;

    /// <summary>An open, flat clearing toward the end of the way for a level's way home, where no room has a stage for it.</summary>
    private static Vector3f? LateClearing(Spyro2ScatterSurvey survey, IReadOnlyList<Vector3f> taken, Func<Vector3f, bool> allowed)
    {
        foreach (int open in new[] { 4, 3, 2 })
        {
            var spot = survey.Order.Where(c => survey.Depth(c) >= 0.55 && survey.Openness(c) >= open && survey.Floor.IsPlain(c) && survey.Floor.IsLevel(c))
                .OrderByDescending(survey.Depth).Select(survey.Floor.Point)
                .Where(p => allowed(p) && !survey.Floor.NearDoorway(p, 200) && !survey.Floor.WallNear(p, 96) &&
                    taken.All(q => MathF.Abs(q.Z - p.Z) > 200 || (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) >= 230 * 230))
                .Select(p => (Vector3f?)p).FirstOrDefault();
            if (spot is not null) return spot;
        }
        return null;
    }

    /// <summary>The class of the friend a friend's own level is played as (Sheila 0x039, Sgt. Byrd 0x059, Bentley 0x00F,
    /// Agent 9 0x063: each stands 104 units ahead of the start), or null.</summary>
    public static int? FriendClass(YearOfTheDragonLevel level) => level.Index switch { 6 => 0x039, 15 => 0x059, 24 => 0x00F, 33 => 0x063, _ => null };

    /// <summary>A random level's choices for the level's player: in a friend's own level no glides and no charge ramps (only
    /// Spyro glides and charges) and no swimming.</summary>
    public static RandomLevelOptions ForPlayer(RandomLevelOptions options, YearOfTheDragonLevel level) =>
        FriendClass(level) is null ? options : options with { Glides = false, ChargePaths = false, Swimming = false, SuperchargeTracks = false };

    /// <summary>The level's main-area ground file, parsed (with its model file, where seven levels keep their collision).</summary>
    public static YearOfTheDragonTerrainFile Terrain(YearOfTheDragonLevel level, byte[] entry)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        return YearOfTheDragonTerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name, entry.AsSpan(subs[2].Offset, subs[2].Size).ToArray());
    }

    /// <summary>Spyro's swimming moves among the pieces of him a level carries (as Spyro 2's: 40-44).</summary>
    public static readonly IReadOnlyList<int> SwimPieces = [40, 41, 42, 43, 44];

    /// <summary>The pieces of Spyro the level carries (the main area's model slot 0: [id][length][data]..., ended by
    /// 0xFFFFFFFF); empty when they can't be read.</summary>
    public static IReadOnlyList<int> SpyroPieces(byte[] entry)
    {
        List<int> ids = [];
        if (entry.Length < 0xA4) return ids;
        int at = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(YearOfTheDragonAreaData.RegistrationOffsets));
        for (int k = 0; k < 128 && at > 0 && at + 8 <= entry.Length; k++)
        {
            int id = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at)), length = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at + 4));
            if (id == -1 || length <= 0 || length > 0x40000) break;
            ids.Add(id);
            at += 8 + length;
        }
        return ids;
    }

    /// <summary>Whether Spyro swims in the level: it has swimming water and carries his swimming moves (Spooky Swamp and
    /// Haunted Tomb have water but only two of the five pieces).</summary>
    public static bool Swims(byte[] entry, YearOfTheDragonTerrainFile file) =>
        Spyro2TerrainWriter.SwimmableWater(file.Collision) >= Spyro2TerrainWriter.MinWaterArea && SwimPieces.All(SpyroPieces(entry).Contains);

    /// <summary>The kinds of liquid ground the level has (water Spyro swims in, sinking, deadly sinking, burning).</summary>
    public static IReadOnlyList<Spyro2Ground> Grounds(YearOfTheDragonLevel level, byte[] entry, YearOfTheDragonTerrainFile file)
    {
        List<Spyro2Ground> list = [Spyro2Ground.Solid];
        if (Swims(entry, file)) list.Add(Spyro2Ground.Water);
        if (file.Kinds.Any(k => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0))) list.Add(Spyro2Ground.Sink);
        if (file.Kinds.Any(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0)) list.Add(Spyro2Ground.DeadlySink);
        if (file.Kinds.Any(k => k.Type == 1)) list.Add(Spyro2Ground.Hot);
        return list;
    }

    /// <summary>Compiles <paramref name="scene"/> into <paramref name="level"/> of the user's disc.</summary>
    public static YotdTerrainCompileResult Compile(YearOfTheDragonDisc disc, YearOfTheDragonLevel level, SceneDocument scene, YotdTerrainCompileOptions? options = null)
    {
        byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
        byte[] exe = disc.Executable();
        int room = YearOfTheDragonMemory.Room(exe, disc.WadEntry(0), disc.WadEntry(level.WadEntry + 1).Length, level, entry);
        options ??= new();
        scene = NoneWalkedOn(scene, entry, Terrain(level, entry), options);
        if (options.LiquidStandIn is null) options = options with { LiquidStandIn = LiquidStandIns(disc) };
        if (options.Spray is null && options.KeepDeadly && options.SinkEverywhere && Spyro2.HurtWater.Deadly(scene))
        {
            try { options = options with { Spray = YearOfTheDragonSinkDeath.SpraySprite(YearOfTheDragonLevels.ReadEntry(disc, YearOfTheDragonLevels.All[YearOfTheDragonSinkDeath.SpraySource])) }; }
            catch (InvalidDataException) { }
        }
        return Compile(level, entry, scene, options, room, FallHeight(exe, level), exe);
    }

    private static SceneDocument NoneWalkedOn(SceneDocument scene, byte[] entry, YearOfTheDragonTerrainFile file, YotdTerrainCompileOptions options) => options.KeepDeadly
        ? Spyro2.HurtWater.NoneWalkedOn(scene, file.Kinds, options.Water == Spyro2WaterRule.Swim && Swims(entry, file)) : scene;

    /// <summary>Where a liquid brought into a Year of the Dragon level without one of the kind comes from: Sunny Villa's
    /// see-through water (texture 0), Molten Crater's lava (67), Charmed Ridge's ooze (50).</summary>
    public static readonly IReadOnlyDictionary<SurfaceRole, (int Level, int Texture)> StandInSources = new Dictionary<SurfaceRole, (int, int)>
    {
        [SurfaceRole.Water] = (1, 0), [SurfaceRole.Lava] = (3, 67), [SurfaceRole.Goo] = (22, 50),
    };

    /// <summary>The liquids brought into a level without one of the kind (<see cref="StandInSources"/>), read from the disc
    /// once each.</summary>
    public static Func<SurfaceRole, Spyro2TexturePicture?> LiquidStandIns(YearOfTheDragonDisc disc)
    {
        var cache = new Dictionary<SurfaceRole, Spyro2TexturePicture?>();
        return kind =>
        {
            if (cache.TryGetValue(kind, out var p)) return p;
            p = null;
            if (StandInSources.TryGetValue(kind, out var source))
            {
                try
                {
                    var level = YearOfTheDragonLevels.All[source.Level];
                    var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level));
                    if (source.Texture < data.Textures.Count) p = Spyro2TexturePicture.FromLevel(data.Vram, data.Textures[source.Texture], $"{level.Name}'s {Spyro1Liquids.Words(kind)}");
                }
                catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { p = null; }
            }
            return cache[kind] = p;
        };
    }

    /// <summary>The level's half of texture memory for textures a new ground brings: nothing of the level's is reused (every
    /// area's textures, models and own pictures stay where they are).</summary>
    /// <param name="keep">With this (2026-12-21), the pictures only the old main ground drew are given up for the new ground's own;
    /// the level's textures in it stay, as does every texture one of its sub-areas draws.</param>
    internal static Spyro2TerrainPictures TexturePictures(YearOfTheDragonLevel level, byte[] entry, YearOfTheDragonAreaData main, IEnumerable<int>? keep = null)
    {
        var reuse = keep == null ? null : Enumerable.Range(0, main.Textures.Count).Except(keep).ToHashSet();
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        List<byte[]> models = [];
        List<YotdTerrainTexture> kept = [];
        List<(int X, int Y, int W, int H)> reserved = [.. YearOfTheDragonForeignWriter.RuntimePictures];
        foreach (var a in YearOfTheDragonAreas.Read(level, entry))
        {
            YearOfTheDragonAreaData d;
            try { d = a.Main ? main : YearOfTheDragonAreaData.Parse(a, entry); }
            catch (InvalidDataException) { reuse = null; continue; }
            models.AddRange(d.Models.Where(m => m.Slot > 0 && m.Class != 0 && m.Length > 4).Select(m => d.ModelBlock.AsSpan(m.Offset, m.Length).ToArray()));
            if (!a.Main && reuse != null)
            {
                // (Every area has the level's own list of textures: those its faces draw stay.)
                bool same = d.Textures.Count == main.Textures.Count && d.Textures.Zip(main.Textures).All(t => t.First.Quads.SequenceEqual(t.Second.Quads));
                var drawn = d.Sectors.SelectMany(s => s.NearFaces).Select(f => (int)f.Texture).ToHashSet();
                if (same) reuse.ExceptWith(drawn);
                else reuse = null;
            }
            if (!a.Main) kept.AddRange(d.Textures);
            if (YearOfTheDragonForeignWriter.AreaPicture(entry, subs, a) is { } pic) reserved.Add(pic);
            reserved.AddRange(YearOfTheDragonForeignWriter.SpritePictures(entry, subs, a));
        }
        // (The areas' lists are the main area's: what is given up is not kept for them either.)
        if (reuse != null) kept.Clear();
        return new Spyro2TerrainPictures(main.Vram, main.Textures, kept, models, reserved, reuse);
    }

    /// <summary>The compile on a level's data entry (<paramref name="memoryRoom"/>: the bytes the level leaves free, null:
    /// not checked; <paramref name="fallHeight"/>: the main area's fall height, editor units, <see cref="FallHeight"/>).</summary>
    public static YotdTerrainCompileResult Compile(YearOfTheDragonLevel level, byte[] entry, SceneDocument scene, YotdTerrainCompileOptions? options, int? memoryRoom, float fallHeight = 0, byte[]? executable = null)
    {
        options ??= new();
        string name = level.Name;
        if (Refusal(level) is { } refused) throw new InvalidDataException(refused);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var file = Terrain(level, entry);
        scene = NoneWalkedOn(scene, entry, file, options);
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
        List<string> notes = [];

        // A homeworld: its doorways stand where the random level kept doorway places, each a frame round an opening whose
        // collision is the doorway's own ground kind (the game loads the level when Spyro walks into it), and each
        // doorway's marker (0x3DC: the level it leads to, the eggs it needs; Spyro comes back out of the level in front of
        // it) moves into its opening.
        var doors = YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld ? Doorways(data, file) : [];
        Dictionary<int, (Vector3f At, int Heading)> pinned = [];
        Dictionary<int, IReadOnlyList<Vector3f>> outlines = [];
        HashSet<int> attachedObjects = [];
        List<(int Level, Vector3f At, int Heading, float Above, Vector3f Front)>? homeReturns = null;
        if (doors.Count > 0)
        {
            var spots = options.Doorways ?? [];
            if (spots.Count < doors.Count)
                throw new InvalidDataException($"{name} has {doors.Count} doorways to its levels and the random level has room for {spots.Count}: make it again (another seed or a larger size) with its doorways.");
            (scene, var openings) = WithDoorways(scene, doors, spots);
            foreach (var (marker, door) in MarkerDoorways(data.Objects, doors, file, YearOfTheDragonEverythingNew.OwnWords(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), name, 1)))
                pinned[marker] = (Generation.DoorCourt.On ? NamePlace(scene, openings[door], openings[door].At) : openings[door].At, openings[door].Heading);
            for (int i = 0; i < doors.Count; i++) if (doors[i].Record >= 0) outlines[doors[i].Record] = Drawn(openings[doors[i].Param].Outline, doors[i], spots[i], scene);
            // Where Spyro comes back out of each level (and from the boss), and the people and gates at the doorways, move
            // with them (YearOfTheDragonHomeworlds: the game keeps the return places in its executable).
            if (executable is null) throw new InvalidDataException($"{name}'s doorways need the game's executable (where Spyro comes back out of its levels).");
            var (attached, returnPlaces, anchorNotes) = YearOfTheDragonHomeworlds.Anchors(level, data, file, executable, doors, openings, spots.Count > doors.Count ? spots[doors.Count] : null, (scene.Spawn, scene.Heading));
            foreach (var (i, place) in attached) if (pinned.TryAdd(i, place)) attachedObjects.Add(i);
            homeReturns = returnPlaces;
            notes.AddRange(anchorNotes);
            notes.Add($"{name}'s {doors.Count} doorways stand in the random level, each leading to its own level as before, with its marker (the eggs it needs) in its opening.");
        }

        // A level with sub-areas: a doorway frame for each at the places the random level keeps, its portal (the unseen trigger,
        // and where Spyro comes back out of the sub-area) moved into the opening, and the people and things at the old doorway
        // (its sign, Moneybags, its look) with it (YearOfTheDragonSubDoorways).
        List<YearOfTheDragonSubDoorways.Plan> subPlans = [];
        Dictionary<int, int> subDoorPeople = [];
        var subDoors = doors.Count == 0 && YearOfTheDragonAreas.SubAreaCount(level) > 0
            ? YearOfTheDragonSubDoorways.Doors(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), name) : [];
        if (subDoors.Count > 0)
        {
            var spots = options.Doorways ?? [];
            if (spots.Count < subDoors.Count)
                throw new InvalidDataException($"{name} has {subDoors.Count} doorways into its sub-areas and the random level has room for {spots.Count}: make it again (another seed or a larger size).");
            (scene, subPlans) = YearOfTheDragonSubDoorways.WithFrames(scene, level, data, subDoors, spots);
            foreach (var (i, place) in YearOfTheDragonSubDoorways.Attached(data, subPlans))
            {
                if (!pinned.TryAdd(i, (place.At, place.Heading))) continue;
                attachedObjects.Add(i);
                // Sunny Villa's Sheila notice is a proximity conversation too.
                if (YearOfTheDragonNewGroundObjects.Role(data.Objects[i]) == "character" ||
                    (level.Index == 1 && data.Objects[i].Class == 0x2AB)) subDoorPeople.Add(i, place.Area);
            }
            notes.Add($"{name}'s {subDoors.Count} doorways into its sub-areas stand in the random level, each leading to its sub-area as before; Spyro comes back out in front of each.");
        }

        // 0. Spyro's start and where the new ground lies: the start on open, level floor near the scene's spawn (with room
        // for the game's camera behind him); the new ground turned (a quarter turn at a time) and moved so that start lies
        // at the level's own start as near as the game's space allows (it stays where the level was); all of it over the
        // level's fall height (Spyro lower than it falls to his death: FallHeight) and the level's own lowest ground, and
        // clear of the world's origin (NearOrigin).
        float ownLow = data.Collision.Count == 0 ? 0 : data.Collision.Min(t => MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)));
        if (!scene.Surfaces.Any(s => s.Vertices.Length > 0)) throw new InvalidDataException($"The ground for {name} has no faces.");
        float lowest = scene.Surfaces.SelectMany(s => s.Vertices).Concat(scene.CollisionFaces?.SelectMany(c => c.Vertices) ?? []).Min(v => v.Z);
        // (A ground with deadly liquids lies high enough for a fall height under them: Spyro2.HurtWater.)
        float least = MathF.Max(ownLow, fallHeight > 0 ? fallHeight + FallMargin : 0);
        if (options.KeepDeadly && Spyro2.HurtWater.Deadly(scene)) least = MathF.Max(least, Spyro2.HurtWater.LowestGround);
        float lift = MathF.Max(0, 2 * MathF.Ceiling((least - lowest) / 2));
        int heading = options.Heading ?? scene.Heading;
        if (heading is < 0 or > 255) throw new ArgumentOutOfRangeException(nameof(options), "A heading is 0-255.");
        var kindsFor = new KindMatch(file, Swims(entry, file), options.Water, name, [], options.KeepDeadly, options.SinkEverywhere);
        var lifted = lift > 0 ? Move(scene, 0, 0, lift) : scene;
        var spawn = options.Start is { } asked ? asked with { Z = asked.Z + lift } : lifted.Spawn;
        var (open, openHeading) = OpenStart(lifted, spawn, heading, kindsFor, name);
        var (turns, dx, dy) = Placement(lifted, open, data.Start);
        scene = Turn(lifted, turns, dx, dy);
        if (scene.Surfaces.SelectMany(s => s.Vertices).Any(v => v.X < NearOrigin || v.Y < NearOrigin))
            throw new InvalidDataException($"The ground for {name} is too wide for the game's space (Spyro falls to his death near its edges). Use a smaller level.");
        var openAt = TurnPoint(open, turns, dx, dy);
        heading = (openHeading + 64 * turns) & 0xFF;
        var pins = pinned.ToDictionary(p => p.Key, p => (TurnPoint(p.Value.At with { Z = p.Value.At.Z + lift }, turns, dx, dy), (p.Value.Heading + 64 * turns) & 0xFF));
        // The doorway table's outlines where the doorways now stand (world units).
        List<int[]>? portals = outlines.Count == 0 ? null : [.. outlines.OrderBy(o => o.Key).Select(o => (int[])[o.Key, .. o.Value.SelectMany(v =>
        {
            var q = TurnPoint(v with { Z = v.Z + lift }, turns, dx, dy);
            return new[] { (int)MathF.Round(q.X * 16), (int)MathF.Round(q.Y * 16), (int)MathF.Round(q.Z * 16) };
        })])];

        // 1. Faces in the game's steps.
        var faces = Spyro2TerrainCompiler.Faces(scene, name, notes);
        if (faces.Count == 0) throw new InvalidDataException($"The ground for {name} has no faces.");

        // 2. Textures: the level's own nearest in colour among those it uses the same way (sub-areas share them).
        // Its liquids' textures (the sea, acid, lava: the faces over its liquid ground) only for the new
        // ground's liquids, so Spyro never seems to walk on the sea (Seashell Shore's grass took its sea before).
        var liquid = LiquidTextures(data);
        Spyro2TerrainCompiler.TextureMatch textures;
        Spyro2TerrainPictures? pictures = null;
        (uint UvPalette, uint UvPage)? sprayWords = null;
        Dictionary<Spyro2TerrainCompiler.Face, int> materialTexture;
        var brought = new Dictionary<string, int>();
        // Liquids are liquids (2026-11-24): the new ground's water (swum or not), lava and ooze take only the level's own
        // liquid of their kind (its see-through water too, as the level draws it), measured as the looks measure the level's
        // textures; no other face takes a liquid. (Rule off: as before, liquids the level's nearest solid texture.)
        var liquidKinds = Spyro2Looks.LiquidKinds(data.Textures.Count, data.Sectors, data.Collision, data.GroundKinds);
        textures = Textures(data, liquid, liquidKinds);
        if (TextureNature.LiquidOff)
        {
            var liquids = Textures(data, null);
            materialTexture = textures.Assign([.. faces.Where(f => f.Kind is not { Type: 0 })], options.MaterialColour);
            foreach (var (f, t) in liquids.Assign([.. faces.Where(f => f.Kind is { Type: 0 })], options.MaterialColour)) materialTexture[f] = t;
        }
        else
        {
            // (2026-11-30) A liquid of a kind the level has none of (Cloud Spires, Icy Peak: no water) is brought from another
            // Year of the Dragon level into its texture memory, see-through as it is there, so the new ground's water never
            // looks like the level's ground.
            var wanted = options.LiquidStandIn is { } standIn ? Spyro2TerrainCompiler.TextureMatch.LiquidsOf(faces).Values.OfType<SurfaceRole>().Distinct().Order().Where(k => !textures.HasLiquid(k))
                .Select(k => (Kind: k, Picture: standIn(k))).Where(s => s.Picture is not null).ToList() : [];
            // (A level that will drown Spyro: the splash's spray sprite, 1 KB, used where the level has no spray of its own.)
            bool spray = options.Spray is not null && options.KeepDeadly && options.SinkEverywhere && faces.Any(f => f.Kind is { Type: 0, Param1: not 0 });
            // (2026-12-25) The game's own water only adds a little light to the bed under it. A pond that costs a life has no bed, so
            // under it lay the lower sky, which has the colour of the grass: in Clover Downs Spyro died on what looked like lawn. The
            // new ground's own water, a solid picture, comes for such a pond.
            var bare = options.OwnPictures && LevelPaint.On
                ? Spyro2TerrainCompiler.BareLiquids(faces, k => textures.LiquidTextures(k).Any(t => !data.Textures[t].SeeThrough)) : [];
            var provider = options.MaterialPicture ?? Spyro2TerrainCompiler.DefaultPictures();
            void Start(IEnumerable<int>? keep)
            {
                pictures = TexturePictures(level, entry, data, keep);
                if (spray && options.Spray is { } sprite) sprayWords = pictures.PlaceSprite(sprite.Pixels, sprite.Clut);
                if (bare.Count > 0) Spyro2TerrainCompiler.BringPictures(pictures, textures, faces, brought, m => bare.Contains(Spyro2TerrainCompiler.TextureMatch.Key(m)), provider, name, [], sparing: true);
                var still = Spyro2TerrainCompiler.TextureMatch.LiquidsOf(faces).Where(f => f.Value != null && (f.Key.Material is not { } m || !brought.ContainsKey(Spyro2TerrainCompiler.TextureMatch.Key(m)))).Select(f => f.Value!.Value).ToHashSet();
                Spyro2TerrainCompiler.BringStandIns(pictures, textures, [.. wanted.Where(w => still.Contains(w.Kind))], name, notes);
            }
            // (2026-12-21) The ground's own pictures, as a Spyro 2 level takes them, in the place of those only the level's old main
            // ground drew. The level's own textures the scene names, its liquids and its see-through textures stay.
            bool Own(AuthoredMaterial m) => m.SourceWadEntry == level.WadEntry && m.TextureId >= 0 && m.TextureId < data.Textures.Count && !data.Textures[m.TextureId].SeeThrough &&
                (m.Image is null || Path.GetFileName(m.Image).StartsWith("s3-", StringComparison.Ordinal));
            var liquidKeys = faces.Where(f => f.Material != null && (Spyro1Liquids.IsHostLiquid(f.Material) || TextureNature.LiquidOf(f.Kind) != null)).Select(f => Spyro2TerrainCompiler.TextureMatch.Key(f.Material!)).ToHashSet();
            var scenery = faces.Select(f => f.Material).OfType<AuthoredMaterial>().Where(m => !liquidKeys.Contains(Spyro2TerrainCompiler.TextureMatch.Key(m))).DistinctBy(Spyro2TerrainCompiler.TextureMatch.Key).ToList();
            Dictionary<Spyro2TerrainCompiler.Face, int>? withPictures = null;
            if (options.OwnPictures && LevelPaint.On && scenery.Count > 0)
            {
                int before = notes.Count;
                try
                {
                    var own = scenery.Where(Own).ToList();
                    Start([.. own.Select(m => m.TextureId), .. Enumerable.Range(0, data.Textures.Count).Where(t => data.Textures[t].SeeThrough || t < liquidKinds.Length && liquidKinds[t] != null || liquid.Contains(t))]);
                    foreach (var m in own) brought[Spyro2TerrainCompiler.TextureMatch.Key(m)] = m.TextureId;
                    var bringing = scenery.Where(m => !Own(m)).Select(Spyro2TerrainCompiler.TextureMatch.Key).ToHashSet();
                    Spyro2TerrainCompiler.BringPictures(pictures!, textures, faces, brought, m => bringing.Contains(Spyro2TerrainCompiler.TextureMatch.Key(m)), provider, name, notes, sparing: true);
                    withPictures = textures.Assign(faces, options.MaterialColour, brought, pictures!.Clobbered);
                }
                catch (InvalidDataException)
                {
                    // The level had no rock or ground left for what did not come: every texture the level's own, as before.
                    notes.RemoveRange(before, notes.Count - before);
                    brought.Clear(); pictures = null; sprayWords = null;
                    textures = Textures(data, liquid, liquidKinds);
                }
            }
            if (withPictures == null && (wanted.Count > 0 || spray || bare.Count > 0)) Start(null);
            materialTexture = withPictures ?? textures.Assign(faces, options.MaterialColour, brought, pictures?.Clobbered);
        }
        faces = Spyro2TerrainCompiler.Repaint(faces, materialTexture, textures, options.MaterialColour, brought, -1);
        var liquidFaces = textures.LiquidFaces(materialTexture);
        if (!TextureNature.LiquidOff && Spyro2TerrainCompiler.TextureMatch.LiquidNote(liquidFaces, name) is { } liquidNote) notes.Add(liquidNote);

        // 3. Sectors.
        var groups = Spyro2TerrainCompiler.Sectors(faces);
        int total = groups.Sum(g => g.Count);
        if (groups.Count > MaxSectors)
            throw new InvalidDataException($"The ground for {name} needs {groups.Count} pieces; Year of the Dragon's levels have at most {MaxSectors}. Use a smaller or simpler level.");
        if (total > MaxFaces)
            throw new InvalidDataException($"The ground for {name} has {total:N0} faces; Year of the Dragon's largest level has {MaxFaces:N0}. Use a smaller or simpler level.");
        List<byte[]> sectorBytes = [];
        int cache = 1;
        var afar = Spyro2TerrainCompiler.Together(groups, materialTexture, textures);
        foreach (var g in groups)
        {
            var (bytes, _) = Spyro2TerrainCompiler.EncodeSector(g, materialTexture, textures, cache, name, afar[sectorBytes.Count]);
            sectorBytes.Add(bytes);
            cache += g.Count;
        }
        Exporting.NativeFaceNeighbours.Write(sectorBytes, later: true);
        // The common header (its length alone): no piece of the new ground is moved by the level's code. Icy Peak's header
        // names one piece of its own ground (sector 135, moved with its group-0 machinery by its code at 0x80087640, which
        // walks the list by its count): with the empty header that code moves nothing (as Spyro 2's Aquaria Towers).
        byte[] sectorBlock = Spyro2TerrainCompiler.SectorBlock([4, 0, 0, 0], sectorBytes);
        if (file.SectorBlockHeader.Length > 4)
            notes.Add($"{name}'s own machinery moved a piece of its old ground; on the new ground it moves none (the piece was the old ground's).");

        // 4. Collision with the level's own ground kinds.
        var kinds = new KindMatch(file, Swims(entry, file), options.Water, name, notes, options.KeepDeadly, options.SinkEverywhere);
        var holes = Spyro2.HurtWater.Holes(faces, scene.CollisionFaces, kinds.For, name, notes);
        var (collision, floors) = Spyro2TerrainCompiler.Collision(faces, scene.CollisionFaces, groups, kinds.For, name, notes, holes);

        // A homeworld: the floor Spyro can walk on from where he comes back out of a doorway.
        var returnFloor = homeReturns is null ? null : YearOfTheDragonNewGroundObjects.FloorOf(collision, kinds.Kinds);
        var returnWalk = returnFloor is not null && (floors.Below(openAt.X, openAt.Y, openAt.Z + 8) ?? floors.Nearest(openAt.X, openAt.Y)) is { } first
            ? returnFloor.Walk(new Vector3f(first.X, first.Y, first.Z + Spyro2TerrainCompiler.SpyroHeight), requireReturn: true) : [];

        var ground = new YotdNewGround
        {
            Name = options.Name ?? scene.Name, Level = level.Index, Against = Convert.ToHexStringLower(SHA256.HashData(terrain)),
            Sectors = sectorBlock, Collision = collision.Build(), Faces = total, Triangles = collision.Count, Portals = portals,
            RewardSites = RewardLandmarks.FromScene(scene),
            FloorTint = Spyro2TerrainCompiler.FloorTint(scene, materialTexture, textures),
            SeaTint = Spyro2TerrainCompiler.SeaTint(scene, materialTexture, textures), TintWhole = true,
            TextureBlock = pictures is { Patches.Count: > 0 } ? pictures.TextureBlock(file.TextureBlock) : null,
            Pictures = pictures is { Patches.Count: > 0 } ? [.. pictures.Patches] : null,
            Spray = sprayWords is { } sw ? [(int)sw.UvPalette, (int)sw.UvPage] : null,
            FallHeight = holes.FallHeight is float fall ? (int)MathF.Floor(fall * 16) : null,
            Kinds = kinds.Brought ? [.. kinds.Kinds.Select(k => (int[])[k.Type, .. k.Parameters])] : null,
            SubDoors = subPlans.Count == 0 ? null : YearOfTheDragonSubDoorways.Rows(subPlans, p => TurnPoint(p with { Z = p.Z + lift }, turns, dx, dy), 64 * turns,
                (x, y, z) => floors.Below(x, y, z), name),
            Returns = homeReturns is null ? null : [.. homeReturns.Select(r =>
            {
                // On the new floor there (the return place stands as high over it as the old one over its floor); where Spyro could
                // not walk on from the game's own, carried with its doorway (no floor, the doorway's own steps, a boulder), in front.
                var q = TurnPoint(r.At with { Z = r.At.Z + lift }, turns, dx, dy);
                static bool Inside(Vector3f p) => p.X > 0 && p.Y > 0 && p.X * 4 < short.MaxValue && p.Y * 4 < short.MaxValue && p.Z * 4 < short.MaxValue;
                bool Walks(Vector3f p) => Inside(p) && floors.Below(p.X, p.Y, p.Z + 48) is { } g && MathF.Abs(g.Z + r.Above - p.Z) < 96 &&
                    returnFloor!.Under(p with { Z = g.Z + r.Above }, 24, 96) is { } cell && returnWalk!.ContainsKey(cell);
                if (Spyro2.Spyro2Homeworlds.Reached(q, TurnPoint(r.Front with { Z = r.Front.Z + lift }, turns, dx, dy), ((r.Heading + 64 * turns) & 0xFF) / 128.0 * Math.PI, Walks) is var (reached, _)) q = reached;
                if (!Inside(q) || floors.Below(q.X, q.Y, q.Z + 48) is not { } f || MathF.Abs(f.Z + r.Above - q.Z) >= 96)
                {
                    q = TurnPoint(r.Front with { Z = r.Front.Z + lift }, turns, dx, dy);
                    f = floors.Below(q.X, q.Y, q.Z + 48)
                        ?? throw new InvalidDataException($"{name}: there is no floor in front of the doorway to {YearOfTheDragonLevels.All[r.Level].Name} for Spyro to come back out onto. Make it again (another seed).");
                }
                q = q with { Z = f.Z + r.Above };
                if (!Inside(q)) throw new InvalidDataException($"{name}: the doorway to {YearOfTheDragonLevels.All[r.Level].Name} stands at the edge of the game's space ({q.X:0}, {q.Y:0}, {q.Z:0}; in front {r.Front.X:0}, {r.Front.Y:0}). Make it again (another seed).");
                int h = (r.Heading & ~0xFF) | ((r.Heading + 64 * turns) & 0xFF);
                return (int[])[r.Level, (int)MathF.Round(q.X * 16), (int)MathF.Round(q.Y * 16), (int)MathF.Round(q.Z * 16), h];
            })],
        };

        // 5. Memory: the new ground file against the old (every area loads its objects after it), and the model file's
        // collision against the old where the level keeps it there (the main area loads its objects after that).
        int growth = YearOfTheDragonMemory.Kept(file.Build(ground)) - YearOfTheDragonMemory.Kept(terrain) + file.ModelShift(ground);
        if (file.CollisionInModels)
            notes.Add($"{name} keeps its collision with its models (the part of its memory its sub-areas load over): the new ground's collision is written there.");
        if (memoryRoom is { } room && growth > room - YearOfTheDragonLevelWriter.MemoryMargin)
            throw new InvalidDataException($"{name} has no memory for this ground: it needs {growth:N0} bytes more than {name}'s own ground and the level leaves {Math.Max(0, room - YearOfTheDragonLevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Use a smaller or simpler level.");

        var mainLogic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var plan = options.EverythingNew
            ? YearOfTheDragonEverythingNew.Plan(level, mainLogic, data.Objects)
            : YotdEverythingNewPlan.None;
        // When the chase cannot move, its native egg goes on the ground as a pickup.
        List<YotdTakenOut> takenOut = [.. plan.TakenOut, .. YearOfTheDragonEverythingNew.HiddenEggs(level, mainLogic, data.Objects)];
        if (!options.EverythingNew)
            takenOut.AddRange(data.Objects.Where(o => YearOfTheDragonEverythingNew.ThiefClasses.Contains(o.Class))
                .Select(YearOfTheDragonEverythingNew.ThiefWithoutRoute));
        // What only the old ground gave a reason: hung on its walls, closed its openings, worked over it, lived in its water.
        var oldThings = YearOfTheDragonOldThings.On(level, data.Objects).Where(o => takenOut.All(t => t.Index != o.Index)).ToList();
        takenOut.AddRange(oldThings);
        if (oldThings.Count > 0) notes.Add($"{oldThings.Count} things that only {name}'s own ground gave a reason are put away (hung on its walls, shut its openings, worked over it, took hold of Spyro there or lived in its water).");
        var leftOut = takenOut.Select(t => t.Index).ToHashSet();
        foreach (int i in leftOut) { pins.Remove(i); attachedObjects.Remove(i); subDoorPeople.Remove(i); }

        // 6. Spyro's start (the open floor found above) and the main area's objects.
        var startFloor = floors.Below(openAt.X, openAt.Y, openAt.Z + 8) ?? floors.Nearest(openAt.X, openAt.Y)
            ?? throw new InvalidDataException($"The ground for {name} has no floor for Spyro to start on.");
        var startAt = new Vector3f(startFloor.X, startFloor.Y, startFloor.Z + Spyro2TerrainCompiler.SpyroHeight);
        // A homeworld made "everything new": its vehicle and its way to the Sorceress stand whole on the new ground, each
        // piece at its place beside the others (YearOfTheDragonEverythingNew.Groups).
        List<string> together = [];
        var groundFloor = YearOfTheDragonNewGroundObjects.FloorOf(collision, kinds.Kinds);
        if (subDoorPeople.Count > 0)
            YearOfTheDragonSubDoorways.StandAttachedPeople(groundFloor, startAt, ground.SubDoors!, subDoorPeople, pins, name);
        if (attachedObjects.Count > 0)
            YearOfTheDragonTalkGround.StandAttached(data, entry, groundFloor, startAt, attachedObjects, pins,
                [(startAt, 344), .. (ground.SubDoors ?? []).Select(d => (new Vector3f(d[1] / 16f, d[2] / 16f, d[3] / 16f), 180f)),
                    .. (ground.Returns ?? []).Select(d => (new Vector3f(d[1] / 16f, d[2] / 16f, d[3] / 16f), 180f))]);
        Spyro2ScatterSurvey? groundSurvey = null;
        if (options.EverythingNew && doors.Count > 0)
        {
            groundSurvey = groundFloor.Survey(startAt, requireReturn: true);
            // A piece that stood by a doorway or the boss's return place (Midday Garden's whirligig pad) goes with its group.
            var kept = YearOfTheDragonEverythingNew.Groups(level, data.Objects, data.Objects.Where(o => o.Class == DoorwayMarker).Select(o => o.Index).Concat(leftOut).ToHashSet());
            foreach (var m in kept.SelectMany(g => g.Members)) { pins.Remove(m.Index); attachedObjects.Remove(m.Index); }
            var avoid = pins.Values.Select(p => p.Item1).ToList();
            foreach (var group in kept)
            {
                var at = YearOfTheDragonEverythingNew.Place(group, data, groundFloor, groundSurvey, startAt, avoid, options.Seed)
                    ?? throw new InvalidDataException($"{name}: no open floor on this ground holds its {(group.Kind == "vehicle" ? "vehicle" : "way to the Sorceress")} whole. Make it again (another seed).");
                foreach (var (i, place) in at) { pins[i] = place; attachedObjects.Add(i); avoid.Add(place.At); }
                together.Add(group.Kind);
                notes.Add(group.Words + ".");
            }
        }
        var chases = YearOfTheDragonThiefChase.Plan(mainLogic, name, data.Objects, groundFloor, startAt,
            pins.Values.Select(p => p.Item1), options.Seed);
        if (chases.Count > 0)
        {
            var keptThieves = chases.Select(c => c.Thief).ToHashSet();
            takenOut.RemoveAll(o => keptThieves.Contains(o.Index));
            leftOut.ExceptWith(keptThieves);
            if (options.EverythingNew) plan = YearOfTheDragonEverythingNew.Plan(level, mainLogic, data.Objects, keptThieves: keptThieves);
        }
        foreach (var thiefChase in chases)
        {
            pins[thiefChase.Thief] = (thiefChase.Start, thiefChase.Heading);
            pins[thiefChase.Egg] = (thiefChase.EggAt, data.Objects[thiefChase.Egg].Heading);
            notes.Add($"The egg thief runs a course on the new ground with '{YearOfTheDragonEverythingNew.EggName(level, thiefChase.EggNumber)}'.");
        }
        if (!options.EverythingNew)
            notes.AddRange(takenOut.Where(o => YearOfTheDragonEverythingNew.ThiefClasses.Contains(o.Class)).Select(o => $"The egg thief is left out ({o.Why})."));
        ground.ThiefChases = chases.Count > 0 ? [.. chases] : null;

        // The end of the level: the arch of the way home in the last room, seen from the last stretch of the way, and beside it
        // whoever stood by it on the level's own ground (they thank Spyro and hand him the level's first egg). Whoever greeted
        // Spyro near the start does so again. In the game's nineteen levels with an arch its speaker stands 90 to 310 from it on
        // the same floor, and the one at the start 170 to 380 from Spyro, ahead and to one side.
        // Sunny Villa's mayor also names the one Rhynoc he is waiting for in his own data: keep that link, his arch and the
        // final fight in the same clearing.
        Spyro2ScatterSurvey? finishSurvey = null;
        // Whoever has a place by now came with it (a doorway's people, a homeworld's machines, the egg thieves on their course).
        var carried = pins.Keys.ToHashSet();
        if (LevelFeel.On && doors.Count == 0)
        {
            bool Free(int i) => !leftOut.Contains(i) && !pins.ContainsKey(i);
            var talkers = YearOfTheDragonTalkGround.People(data, entry).Select(p => p.Person).Where(p => Free(p.Index)).ToList();
            var spots = YearOfTheDragonTalkGround.Spots(data, entry, groundFloor, startAt);
            static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            void Stage(int index, Vector3f at, Vector3f look)
            {
                pins[index] = (at, Spyro2Scatter.Facing(at, look));
                attachedObjects.Add(index);
            }
            bool Allowed(Vector3f at) => !YearOfTheDragonSubDoorways.InApproach(ground.SubDoors, at, 112);
            if (data.Objects.FirstOrDefault(o => o.Class == HomeArch && Free(o.Index)) is { } arch)
            {
                finishSurvey = groundFloor.Survey(startAt, requireReturn: true);
                var speaker = talkers.Where(o => MathF.Abs(o.Position.Z - arch.Position.Z) <= 64 && Flat(o.Position, arch.Position) <= 620)
                    .MinBy(o => Flat(o.Position, arch.Position));
                int? rhynoc = level.Index == 1 && speaker is not null && YearOfTheDragonEverythingNew.OwnWords(mainLogic, name, 11).TryGetValue(speaker.Index, out var row)
                    && data.Objects.Any(o => o.Index == row[10] && o.Class == 0xEE && Free(o.Index)) ? row[10] : null;
                if (finishSurvey.FindFinish([.. pins.Values.Select(p => p.Item1)], Allowed) is { } finish)
                {
                    Stage(arch.Index, finish.Gate, finish.Approach);
                    if (speaker is not null) Stage(speaker.Index, finish.Speaker, finish.Guard);
                    if (rhynoc is int foe) Stage(foe, finish.Guard, finish.Approach);
                    notes.Add(rhynoc is not null ? "The mayor and the Rhynoc he watches share a clearing near the end of the walk."
                        : level.Index == 3 ? "The chief stands in a clearing near the end of the walk."
                        : "The way home stands in the last room, seen from the last stretch of the way.");
                }
                else if (rhynoc is not null || level.Index == 3)
                    throw new InvalidDataException($"{name} needs a clear approach to its final egg giver. Try a different layout.");
                else if (LateClearing(finishSurvey, [.. pins.Values.Select(p => p.Item1)], Allowed) is { } late)
                {
                    // No room has a stage for both: a clearing toward the end of the way, the speaker beside it.
                    Stage(arch.Index, late, finishSurvey.Arrival(late));
                    var places = new Spyro2NewPlaces(groundFloor, startAt, heading, finishSurvey);
                    foreach (var p in pins.Values) places.Take(p.Item1, 110);
                    if (speaker is not null && places.Closer(late, p => Allowed(p) && spots(speaker, p)) is { } beside)
                    { pins[speaker.Index] = beside; attachedObjects.Add(speaker.Index); }
                    notes.Add("The way home stands in a clearing toward the end of the way.");
                }
            }
            // (A friend's own level has the friend ahead of the start, and Lost Fleet someone who walks up to Spyro.)
            if (FriendClass(level) is null && YearOfTheDragonArrivalWalk.Class(level.Index) is null &&
                talkers.Where(o => Free(o.Index) && Flat(o.Position, data.Start) <= 420 && MathF.Abs(o.Position.Z - data.Start.Z) <= 130)
                    .MinBy(o => Flat(o.Position, data.Start)) is { } greeter)
            {
                finishSurvey ??= groundFloor.Survey(startAt, requireReturn: true);
                var places = new Spyro2NewPlaces(groundFloor, startAt, heading, finishSurvey);
                foreach (var p in pins.Values) places.Take(p.Item1, 110);
                double angle = Math.Atan2(greeter.Position.Y - data.Start.Y, greeter.Position.X - data.Start.X) - data.StartHeading / 128.0 * Math.PI;
                if (places.Greeter(Math.IEEERemainder(angle, 2 * Math.PI), Math.Max(230, Flat(greeter.Position, data.Start)), p => Allowed(p) && spots(greeter, p)) is { } spot)
                { pins[greeter.Index] = spot; attachedObjects.Add(greeter.Index); }
            }
        }

        List<Vector3f> runClear = [];
        List<int[]> sceneWords = [];
        if (level.Index == 1)
        {
            finishSurvey ??= groundFloor.Survey(startAt, requireReturn: true);
            sceneWords = YearOfTheDragonVillaChase.Fit(mainLogic, name, data.Objects, finishSurvey, faces, ground.SubDoors, pins, runClear);
            if (sceneWords.Count > 0) notes.Add("The chicken chase has a clear run for both actors and its own camera.");
        }

        // In a homeworld, objects standing at one spot (a balloon's parts, an egg on its stand) are placed together.
        var stacked = doors.Count > 0 ? YearOfTheDragonHomeworlds.Stacks(data.Objects, pins.Keys.Concat(leftOut).ToHashSet()) : [];
        var linked = pins.Keys.Concat(stacked.Keys).Concat(stacked.Values).Distinct().Order().ToList();
        ground.LinkedObjects = linked.Count == 0 ? null : linked;
        // The eggs its tasks can't give any more get their places first, each in its own part of the level (before 2026-12-23 they
        // took what the others had left); gems then lead there and enemies stand before them.
        List<(int Egg, Vector3f At, int Heading)> LayEggs(IReadOnlyList<YotdPlacement> around) =>
            YearOfTheDragonNewGroundObjects.PlaceTaskEggs(YearOfTheDragonNewGroundObjects.FloorOf(collision, kinds.Kinds), startAt, [.. plan.Eggs.Select(e => e.Egg)], around,
                ground.SubDoors?.Select(r => new Vector3f(r[1] / 16f, r[2] / 16f, r[3] / 16f)).ToList() ?? [], options.Seed, name, notes, ground.RewardSites, ground.SubDoors, chases);
        int eggWords = notes.Count;
        var laidFirst = options.EverythingNew && LevelFeel.On && plan.Eggs.Count > 0
            ? LayEggs([.. pins.Select(p => new YotdPlacement(p.Key, data.Objects[p.Key].Class, YearOfTheDragonNewGroundObjects.Role(data.Objects[p.Key]), p.Value.Item1, p.Value.Item2, false)),
                .. runClear.Select(p => new YotdPlacement(-1, 0, "fixed", p, 0, false))]) : null;
        var placed = YearOfTheDragonNewGroundObjects.Place([.. data.Objects.Where(o => !stacked.ContainsKey(o.Index) && !leftOut.Contains(o.Index))], groundFloor, startAt, heading, options.Seed, name, notes,
            FriendClass(level), pins, level.Index, ground.RewardSites, reserved: runClear, survey: finishSurvey ?? groundSurvey, subDoors: ground.SubDoors, chases: chases, sourceStart: data.Start,
            canTalk: YearOfTheDragonTalkGround.Spots(data, entry, groundFloor, startAt), rewards: laidFirst?.Select(e => e.At).ToList(),
            rewardsLater: () => { laidFirst = null; notes.RemoveRange(eggWords, 1); });
        placed = [.. placed.Select(p => attachedObjects.Contains(p.Index) ? p with { PlacesFollow = true } : p)];
        foreach (var (follower, leader) in stacked)
        {
            if (placed.FirstOrDefault(p => p.Index == leader) is not { } lead) continue;
            YotdAreaObject f = data.Objects[follower], l = data.Objects[leader];
            placed.Add(new(follower, f.Class, YearOfTheDragonNewGroundObjects.Role(f), new(lead.Position.X + f.Position.X - l.Position.X, lead.Position.Y + f.Position.Y - l.Position.Y, lead.Position.Z + f.Position.Z - l.Position.Z),
                (f.Heading + lead.Heading - l.Heading) & 0xFF, true));
        }
        // What belongs to a chest: its gems round it, a locked one's key and front within reach (YearOfTheDragonHolders).
        placed = YearOfTheDragonHolders.Settle(placed, data.Objects, mainLogic, name, level.Index, () => finishSurvey ?? groundSurvey ?? groundFloor.Survey(startAt, requireReturn: true), notes);
        ground.HolderGems = YearOfTheDragonHolders.Worth(data.Objects);
        List<int[]> ownWords = [.. sceneWords, .. plan.OwnWords.Select(w => new[] { w.Index, w.Word, w.Value })];
        // Moneybags' chase (Midnight Mountain) runs over the new ground from where it now stands.
        if (options.EverythingNew && doors.Count > 0 && data.Objects.FirstOrDefault(o => o.Class == YearOfTheDragonEverythingNew.ChaseClass) is { } chase
            && placed.FirstOrDefault(p => p.Index == chase.Index) is { } chaseAt)
        {
            var run = YearOfTheDragonEverythingNew.ChasePath(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), name, chase.Index, chaseAt.Position, groundFloor, groundSurvey ?? groundFloor.Survey(startAt, requireReturn: true));
            if (run.Count > 0)
            {
                ownWords.AddRange(run.Select(w => new[] { chase.Index, w.Word, w.Value }));
                together.Add("chase");
                notes.Add($"{name}: Moneybags' chase (after the Sorceress: he gives back every payment and an egg) runs over the new ground from where he stands, out along floor Spyro walks and back.");
            }
            else notes.Add($"{name}: Moneybags' chase found no run on this ground.");
        }
        placed = YearOfTheDragonNewGroundObjects.OverFloor(placed, groundFloor, name, i => carried.Contains(i) || stacked.ContainsKey(i));
        if (options.EverythingNew)
        {
            ground.Together = together.Count > 0 ? together : null;
            if (plan.Eggs.Count > 0)
            {
                var laid = laidFirst ?? LayEggs(placed);
                ground.TaskEggs = YearOfTheDragonEverythingNew.Rows(laid, name);
            }
            ground.Eggs = [.. plan.Lying.Except(chases.Select(c => c.EggNumber)).Concat(plan.Eggs.Select(e => e.Egg)).Distinct().Order()];
            ground.OpenedRows = plan.OpenedRows.Count > 0 ? [.. plan.OpenedRows] : null;
            ground.TaskWords = plan.Words.Count > 0 ? [.. plan.Words] : null;
            notes.AddRange(plan.Words.Select(w => $"{name}: {w}"));
        }
        ground.OwnWords = ownWords.Count > 0 ? ownWords : null;
        if (FriendClass(level) is not null)
            notes.Add($"{name} is played as {YearOfTheDragonAreas.Player(level)}, who stands ahead of the start as in the level; the random level has no glides or charge ramps (only Spyro has those moves).");
        int helpers = data.Objects.Count - placed.Count;
        int gems = placed.Where(p => p.Role is "gem" or "container").Sum(p => YearOfTheDragonClasses.Gems(data.Objects[p.Index]));
        int eggs = placed.Count(p => p.Role == "egg");
        notes.Add($"{placed.Count} of {name}'s objects were placed afresh over the new ground ({gems:N0} gems' worth in gems, baskets and vases, so the level still adds up; {eggs} eggs); {helpers} of its unseen helpers stay where they were.");
        if (YearOfTheDragonAreas.SubAreaCount(level) > 0)
            notes.Add($"{name}'s {YearOfTheDragonAreas.SubAreaCount(level)} sub-areas keep their own ground (they share the level's textures and kinds).");
        // Every sub-area doorway must be reached from the start (on foot, by a held jump or a glide).
        if (ground.SubDoors is { Count: > 0 } subRows)
        {
            var survey = finishSurvey ?? groundSurvey ?? groundFloor.Survey(startAt, requireReturn: true);
            foreach (var row in subRows)
            {
                var back = new Vector3f(row[1] / 16f, row[2] / 16f, row[3] / 16f);
                if (survey.Floor.Under(back with { Z = back.Z + 24 }, 24, 96) is not { } cell || !survey.Reached(cell))
                    throw new InvalidDataException($"{name}: Spyro can't reach the doorway into sub-area {row[0]} from his start on this ground. Make it again (another seed).");
            }
        }
        if (lift > 0) notes.Add($"The new ground was raised {lift:0} units: Spyro falls to his death in {name} below {(holes.FallHeight is float deadly ? MathF.Max(0, deadly) : MathF.Max(fallHeight, ownLow)):0} units.");
        notes.Add($"It lies where {name}'s own ground lay{(turns != 0 ? $", turned {90 * turns}°" : "")}: Spyro starts on open floor {(MathF.Abs(startAt.X - data.Start.X) + MathF.Abs(startAt.Y - data.Start.Y) < 64 ? "at" : "near")} the level's own start.");
        var report = new YotdTerrainCompileReport
        {
            Level = name, SceneFaces = scene.Surfaces.Count, Faces = total, Sectors = groups.Count, Triangles = collision.Count, Lifted = lift, Shifted = new(dx, dy, lift), Turns = turns,
            Textures = [], ObjectsPlaced = placed.Count, ObjectsKept = helpers, Gems = gems, Eggs = eggs, MemoryGrowth = growth, MemoryRoom = memoryRoom ?? 0,
            Notes = [.. notes.Distinct()], Liquids = liquidFaces, Roles = textures.RoleFaces(materialTexture), HoleSpots = holes.Spots,
        };
        return new(ground, startAt, heading, placed, report) { TakenOut = takenOut };
    }

    /// <summary>The level's data entry with its main-area ground replaced (the export's call, before the object edits):
    /// the ground file is rebuilt with the compiled parts and its own others, the entry's sub-files laid out again (the main
    /// area's model registrations move with the model file), and the main area's animations of its old sectors stopped.
    /// Refused when the ground was compiled for another level or another version of it.</summary>
    public static byte[] Write(YearOfTheDragonLevel level, byte[] entry, YotdNewGround ground)
    {
        string name = level.Name;
        if (ground.Level != level.Index) throw new InvalidDataException($"The new ground in {name}'s edits was made for {YearOfTheDragonLevels.All[Math.Clamp(ground.Level, 0, YearOfTheDragonLevels.Count - 1)].Name}.");
        var subs = YearOfTheDragonAreaData.Subfiles(entry, name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(terrain)), ground.Against, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The new ground in {name}'s edits was made for another version of the level: make it again (Create › Random Level Here).");
        var file = Terrain(level, entry);
        byte[] rebuilt = file.Build(ground);
        // Stored to its last word, padded to whole sectors by the layout.
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        StopSectorAnimations(logic, name);
        var replaced = new Dictionary<int, byte[]> { [1] = rebuilt, [3] = logic };
        // Textures the new ground brought (a liquid the level had none of): their pictures into the level's half of texture
        // memory (sub-file 0's first 512 KB), which every area draws from.
        if (ground.Pictures is { Count: > 0 } pictures)
        {
            byte[] vram = entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray();
            foreach (var patch in pictures)
            {
                if (patch.X < 0 || patch.Y < 0 || patch.Width <= 0 || patch.Height <= 0 || patch.X + patch.Width > 512 || patch.Y + patch.Height > 512 ||
                    patch.Data.Length != patch.Width * patch.Height * 2 || vram.Length < YearOfTheDragonAreaData.VramBytes)
                    throw new InvalidDataException($"The new ground in {name}'s edits has a picture outside texture memory.");
                for (int r = 0; r < patch.Height; r++)
                    patch.Data.AsSpan(r * patch.Width * 2, patch.Width * 2).CopyTo(vram.AsSpan(((patch.Y + r) * 512 + patch.X) * 2));
            }
            replaced[0] = vram;
        }
        // The sub-area doorways where the new ground has them: every area's copy of each moved portal.
        if (ground.SubDoors is { Count: > 0 } rows)
        {
            if (YearOfTheDragonSubDoorways.Patch(logic, name, rows, main: true) < rows.Count)
                throw new InvalidDataException($"{name}'s new ground moves a sub-area doorway the level's objects don't have: make it again (Create › Random Level Here).");
            for (int a = 1; a <= YearOfTheDragonAreas.SubAreaCount(level); a++)
            {
                byte[] sub = entry.AsSpan(subs[3 + 2 * a].Offset, subs[3 + 2 * a].Size).ToArray();
                if (YearOfTheDragonSubDoorways.Patch(sub, name, rows, main: false) > 0) replaced[3 + 2 * a] = sub;
            }
        }
        if (file.BuildModels(ground) is not { } models) return YearOfTheDragonLevelWriter.Relayout(entry, subs, replaced, name);
        // The model file (block A emptied, the collision where the level keeps it there): the models move, and the
        // registrations that name them (entry offsets) with them.
        replaced[2] = models;
        byte[] written = YearOfTheDragonLevelWriter.Relayout(entry, subs, replaced, name);
        var placed = YearOfTheDragonAreaData.Subfiles(written, name);
        for (int i = 0; i < YearOfTheDragonAreaData.Registrations; i++)
        {
            int at = YearOfTheDragonAreaData.RegistrationOffsets + 4 * i, o = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at));
            if (o < subs[2].Offset || o >= subs[2].Offset + subs[2].Size) continue;
            int moved = file.NewModelOffset(o - subs[2].Offset, ground);
            if (moved < 0) throw new InvalidDataException($"{name}'s model file names a model inside a block a new ground replaces; the editor can't give it a new ground.");
            BinaryPrimitives.WriteInt32LittleEndian(written.AsSpan(at), placed[2].Offset + moved);
        }
        return written;
    }

    /// <summary>The main area's object file blocks 1-7 animate the old ground by its sector numbers (laid out as Spyro 2's
    /// blocks 0-6, four blocks earlier than its object list: (length, count, offsets) lists whose records name a sector at
    /// +4): on a new ground those numbers name other pieces. Each block's count is set to 0, as the Spyro 2 compiler does,
    /// so the loader turns none of its offsets into pointers; the blocks keep their size, so nothing in the file moves.</summary>
    internal static void StopSectorAnimations(byte[] logic, string name)
    {
        int at = YearOfTheDragonLogicFile.HeaderBytes, end = logic.Length;
        for (int k = 0; k <= 7; k++)
        {
            if (at + 4 > end) throw new InvalidDataException($"{name}'s object file is not laid out as the game's.");
            int length = BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(at));
            if (length < 4 || length % 4 != 0 || at + length > end) throw new InvalidDataException($"{name}'s object file is not laid out as the game's.");
            if (k >= 1 && length >= 8) BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(at + 4), 0);
            at += length;
        }
    }

    /// <summary>The open, level floor nearest <paramref name="spawn"/> (within 1,500 units across and 300 in height) where
    /// Spyro can start (<see cref="YearOfTheDragonNewGroundObjects.OpenStart"/>), on the scene's own collision compiled as
    /// the level would have it, and the way he faces there; the spawn itself when there is none.</summary>
    private static (Vector3f At, int Heading) OpenStart(SceneDocument scene, Vector3f spawn, int heading, KindMatch kinds, string name)
    {
        List<string> scratch = [];
        var faces = Spyro2TerrainCompiler.Faces(scene, name, scratch);
        if (faces.Count == 0) return (spawn, heading);
        var (collision, floors) = Spyro2TerrainCompiler.Collision(faces, scene.CollisionFaces, Spyro2TerrainCompiler.Sectors(faces), kinds.For, name, scratch);
        var floor = YearOfTheDragonNewGroundObjects.FloorOf(collision, kinds.Kinds);
        var under = floors.Below(spawn.X, spawn.Y, spawn.Z + 64) ?? floors.Nearest(spawn.X, spawn.Y) ?? spawn;
        return YearOfTheDragonNewGroundObjects.OpenStart(floor, under, heading) ?? (under, heading);
    }

    /// <summary>The quarter turns and the shift that bring <paramref name="at"/> nearest <paramref name="target"/> with the
    /// whole scene inside the game's space (no turn when that already reaches it).</summary>
    internal static (int Turns, float Dx, float Dy) Placement(SceneDocument scene, Vector3f at, Vector3f target)
    {
        var points = scene.Surfaces.SelectMany(s => s.Vertices).Concat(scene.CollisionFaces?.SelectMany(c => c.Vertices) ?? []).ToList();
        (int, float, float, float) best = (0, 0, 0, float.MaxValue);
        for (int turns = 0; turns < 4; turns++)
        {
            var turned = points.Select(p => TurnPoint(p, turns, 0, 0)).ToList();
            var a = TurnPoint(at, turns, 0, 0);
            float lx = turned.Min(p => p.X), hx = turned.Max(p => p.X), ly = turned.Min(p => p.Y), hy = turned.Max(p => p.Y);
            const float Low = NearOrigin + 64;
            if (hx - lx > Spyro2TerrainCompiler.WorldMax - Low || hy - ly > Spyro2TerrainCompiler.WorldMax - Low) continue;
            float dx = MathF.Round(Math.Clamp(target.X - a.X, Low - lx, Spyro2TerrainCompiler.WorldMax - hx)), dy = MathF.Round(Math.Clamp(target.Y - a.Y, Low - ly, Spyro2TerrainCompiler.WorldMax - hy));
            float miss = MathF.Abs(a.X + dx - target.X) + MathF.Abs(a.Y + dy - target.Y);
            if (miss + 1 < best.Item4) best = (turns, dx, dy, miss);
        }
        return (best.Item1, best.Item2, best.Item3);
    }

    /// <summary>A point turned <paramref name="turns"/> quarter turns anticlockwise about the origin, then moved.</summary>
    internal static Vector3f TurnPoint(Vector3f p, int turns, float dx, float dy) => (turns & 3) switch
    {
        1 => new(-p.Y + dx, p.X + dy, p.Z),
        2 => new(-p.X + dx, -p.Y + dy, p.Z),
        3 => new(p.Y + dx, -p.X + dy, p.Z),
        _ => new(p.X + dx, p.Y + dy, p.Z),
    };

    /// <summary>The scene turned and moved (faces, collision faces, start and its heading, ways): turning keeps every face's
    /// sides and corners in order, so it is drawn and stood on as before.</summary>
    internal static SceneDocument Turn(SceneDocument scene, int turns, float dx, float dy)
    {
        if (turns == 0) return dx == 0 && dy == 0 ? scene : Move(scene, dx, dy, 0);
        Vector3f T(Vector3f v) => TurnPoint(v, turns, dx, dy);
        return scene with
        {
            Surfaces = [.. scene.Surfaces.Select(s => s with { Vertices = [.. s.Vertices.Select(T)] })],
            CollisionFaces = scene.CollisionFaces is { } c ? [.. c.Select(f => f with { Vertices = [.. f.Vertices.Select(T)] })] : null,
            Spawn = T(scene.Spawn), Heading = (scene.Heading + 64 * turns) & 0xFF,
            Ways = scene.Ways is { } w ? [.. w.Select(p => p.Select(T).ToArray())] : null,
            Design = scene.Design is { } design ? [.. design.Select(s => s with { At = T(s.At), Toward = T(s.Toward) })] : null,
        };
    }

    /// <summary>The scene moved by (<paramref name="dx"/>, <paramref name="dy"/>, <paramref name="dz"/>) (faces, collision
    /// faces, start, ways and design landmarks).</summary>
    internal static SceneDocument Move(SceneDocument scene, float dx, float dy, float dz)
    {
        Vector3f Up(Vector3f v) => new(v.X + dx, v.Y + dy, v.Z + dz);
        return scene with
        {
            Surfaces = [.. scene.Surfaces.Select(s => s with { Vertices = [.. s.Vertices.Select(Up)] })],
            CollisionFaces = scene.CollisionFaces is { } c ? [.. c.Select(f => f with { Vertices = [.. f.Vertices.Select(Up)] })] : null,
            Spawn = Up(scene.Spawn),
            Ways = scene.Ways is { } w ? [.. w.Select(p => p.Select(Up).ToArray())] : null,
            Design = scene.Design is { } design ? [.. design.Select(s => s with { At = Up(s.At), Toward = Up(s.Toward) })] : null,
        };
    }

    /// <summary>The textures the level draws its liquids with, or the sea Spyro never reaches: those whose floor faces lie
    /// mostly (two thirds or more) on or under its liquid ground (collision triangles of water Spyro swims in, or of a
    /// sinking or burning ground kind, at most 24 units under the face's middle or 600 over it: a bed seen through water
    /// looks like the water) or over no ground at all (nothing within 48 units: Seashell Shore's open sea round the level),
    /// such as Seashell Shore's sea, Lost Fleet's acid or Molten Crater's lava. Empty when that would leave the level no
    /// other floor texture.</summary>
    internal static HashSet<int> LiquidTextures(YearOfTheDragonAreaData data)
    {
        var kinds = data.GroundKinds;
        bool Wet(YotdCollisionTriangle t) => t.Water || (t.Kind < kinds.Count && kinds[t.Kind].Type is 0 or 1);
        // The triangles by 256-unit cells of their box.
        var cells = new Dictionary<(int, int), List<YotdCollisionTriangle>>();
        foreach (var t in data.Collision)
        {
            float lx = MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)), hx = MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X));
            float ly = MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y)), hy = MathF.Max(t.A.Y, MathF.Max(t.B.Y, t.C.Y));
            for (int x = (int)lx / 256; x <= (int)hx / 256; x++)
                for (int y = (int)ly / 256; y <= (int)hy / 256; y++)
                {
                    if (!cells.TryGetValue((x, y), out var list)) cells[(x, y)] = list = [];
                    list.Add(t);
                }
        }
        // Whether a floor's middle lies on or under liquid, or over nothing.
        bool LooksLiquid(Vector3f p)
        {
            bool ground = false;
            if (!cells.TryGetValue(((int)p.X / 256, (int)p.Y / 256), out var list)) return true;
            foreach (var t in list)
            {
                float d = (t.B.Y - t.C.Y) * (t.A.X - t.C.X) + (t.C.X - t.B.X) * (t.A.Y - t.C.Y);
                if (MathF.Abs(d) < 1e-3f) continue;
                float a = ((t.B.Y - t.C.Y) * (p.X - t.C.X) + (t.C.X - t.B.X) * (p.Y - t.C.Y)) / d;
                float b = ((t.C.Y - t.A.Y) * (p.X - t.C.X) + (t.A.X - t.C.X) * (p.Y - t.C.Y)) / d;
                float c = 1 - a - b;
                if (a < -0.01f || b < -0.01f || c < -0.01f) continue;
                float z = a * t.A.Z + b * t.B.Z + c * t.C.Z;
                if (Wet(t) && p.Z <= z + 24 && p.Z >= z - 600) return true;
                if (MathF.Abs(z - p.Z) <= 48) ground = true;
            }
            return !ground;
        }
        int n = data.Textures.Count;
        var all = new int[n]; var wet = new int[n];
        foreach (var face in data.Sectors.SelectMany(x => x.NearFaces))
        {
            if (face.Texture >= n || !IsFloor(face)) continue;
            all[face.Texture]++;
            int[] k = face.DrawnCorners();
            if (LooksLiquid(new(k.Average(i => face.Corners[i].X), k.Average(i => face.Corners[i].Y), k.Average(i => face.Corners[i].Z)))) wet[face.Texture]++;
        }
        HashSet<int> liquid = [.. Enumerable.Range(0, n).Where(t => wet[t] > 0 && 3 * wet[t] >= 2 * all[t])];
        return Enumerable.Range(0, n).Any(t => all[t] > 0 && !liquid.Contains(t) && !data.Textures[t].SeeThrough) ? liquid : [];
    }

    private static bool IsFloor(YotdNearFace face)
    {
        int[] k = face.DrawnCorners();
        if (k.Length < 3) return false;
        var p = k.Select(i => face.Corners[i]).ToArray();
        var nrm = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(p[1], p[0]), Spyro2TerrainWriter.Sub(p[2], p[0]));
        float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(nrm, nrm));
        return l > 0 && nrm.Z / l * (face.FrontReversed ? -1 : 1) > 0.6f;
    }

    /// <summary>The level's textures as candidates for the new faces: each picture's average colour, see-through ones and
    /// <paramref name="leftOut"/> (its liquids', for solid ground) left out, and how the main area's own faces use each
    /// (floor, wall, ceiling).</summary>
    private static Spyro2TerrainCompiler.TextureMatch Textures(YearOfTheDragonAreaData data, IReadOnlySet<int>? leftOut, IReadOnlyList<SurfaceRole?>? liquids = null)
    {
        int n = data.Textures.Count;
        var averages = new List<(float, float, float)>(n);
        for (int t = 0; t < n; t++)
        {
            var pic = data.Picture(t);
            averages.Add(pic.Length == 0 ? (128, 128, 128) : ((float)pic.Average(c => c.R), (float)pic.Average(c => c.G), (float)pic.Average(c => c.B)));
        }
        var use = Enumerable.Range(0, n).Select(_ => new int[3]).ToList();
        foreach (var face in data.Sectors.SelectMany(s => s.NearFaces))
        {
            int[] k = face.DrawnCorners();
            if (k.Length < 3 || face.Texture >= n) continue;
            var p = k.Select(i => face.Corners[i]).ToArray();
            var nrm = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(p[1], p[0]), Spyro2TerrainWriter.Sub(p[2], p[0]));
            float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(nrm, nrm));
            if (l == 0) continue;
            float z = nrm.Z / l * (face.FrontReversed ? -1 : 1);
            use[face.Texture][z > 0.6f ? 0 : z < -0.6f ? 2 : 1]++;
        }
        string key = RandomLevelLooks.YotdKeyFor(data.Area.Level.Name);
        return new(-1, averages, data.Textures.Select((t, i) => !t.SeeThrough && !(leftOut?.Contains(i) ?? false)), use, liquids,
            Enumerable.Range(0, n).Select(t => TextureRoles.RoleOf(key, t)));
    }

    /// <summary>Scene grounds onto the level's own kinds: water Spyro swims in where the level has swimming water (under
    /// <see cref="Spyro2WaterRule.Swim"/>), else water and ooze the level's sinking ground; lava its burning ground. Deadly
    /// liquids (Spyro the Dragon's always are) cost a life (<see cref="Spyro2.HurtWater"/>): the level's deadly sinking
    /// ground, else none (no collision: Spyro falls into them, the area's fall height under them). Another kind the level
    /// lacks becomes plain ground (the report says so): the game gives Spyro a ground's moves only in levels made with it.</summary>
    private sealed class KindMatch
    {
        private readonly bool _water, _keepDeadly, _sinkAnywhere;
        private readonly int _hot, _sink, _own;
        private int _deadly;
        private readonly List<Spyro2GroundKindRecord> _kinds;
        public IReadOnlyList<Spyro2GroundKindRecord> Kinds => _kinds;
        /// <summary>Whether a kind was added after the level's own (the deadly sinking ground).</summary>
        public bool Brought => _kinds.Count > _own;
        private readonly Spyro2WaterRule _rule;
        private readonly string _name;
        private readonly List<string> _notes;
        public KindMatch(YearOfTheDragonTerrainFile file, bool swims, Spyro2WaterRule rule, string name, List<string> notes, bool keepDeadly = true, bool sinkAnywhere = false)
        {
            _water = swims; _keepDeadly = keepDeadly; _sinkAnywhere = sinkAnywhere;
            var kinds = file.Kinds.ToList();
            _kinds = kinds; _own = kinds.Count;
            _hot = kinds.FindIndex(k => k.Type == 1);
            _sink = kinds.FindIndex(k => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0));
            _deadly = kinds.FindIndex(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0);
            _rule = rule; _name = name; _notes = notes;
        }
        public (int Kind, bool Water) For(AuthoredSurfaceKind? kind)
        {
            // A homeworld's doorway: the homeworld's own kind for that doorway's number (as its own doorways, sound 3).
            if (kind is { Type: 6 })
            {
                int door = Kinds.ToList().FindIndex(k => k.Type == 6 && k.Parameters.Count > 0 && k.Parameters[0] == kind.Param2);
                return door >= 0 ? (0xC0 | door, false) : (Spyro2Collision.NoKind, false);
            }
            if (kind == AuthoredSurfaceKind.SwimWater) kind = AuthoredSurfaceKind.Water;
            // Supercharge ground (a random level's supercharge track): Year of the Dragon's own (type 2, as Molten Crater's and
            // Icy Peak's), added to the list when the level has none; Create BIN brings the supercharge's code and moves
            // where the level's own code has none (YearOfTheDragonSupercharge).
            if (kind == AuthoredSurfaceKind.Supercharge)
            {
                int charge = _kinds.FindIndex(k => k.Type == Spyro2.SuperchargeGround.KindType);
                if (charge < 0 && _kinds.Count < 63)
                {
                    _kinds.Add(Spyro2.SuperchargeGround.Kind);
                    charge = _kinds.Count - 1;
                    _notes.Add($"{_name} is given supercharge ground (as Molten Crater's) for the new ground's supercharge track: charging down it supercharges Spyro.");
                }
                return charge >= 0 ? (0xC0 | charge, false) : (Spyro2Collision.NoKind, false);
            }
            if (kind is null || kind.Type != 0) return (Spyro2Collision.NoKind, false);
            string what = kind.Param2 switch { 0 => "water", 1 => "lava", _ => "ooze" };
            if (_rule == Spyro2WaterRule.Swim && kind.Param2 == 0 && kind.Param1 == 0 && _water) return (Spyro2Collision.NoKind, true);
            if (kind.Param2 == 1 && _hot >= 0) return (0xC0 | _hot, false);
            if (kind.Param1 != 0 && _keepDeadly)
            {
                // (2026-11-29) A level without deadly sinking ground is given it, and Create BIN gives it Spyro's sinking
                // (YearOfTheDragonSinkDeath) unless it sinks him with its own code.
                if (_deadly < 0 && _sinkAnywhere && _kinds.Count < 63)
                {
                    _kinds.Add(new Spyro2GroundKindRecord(0, [1, 0]));
                    _deadly = _kinds.Count - 1;
                    _notes.Add($"{_name} is given deadly sinking ground (as Charmed Ridge's) for the new ground's deadly liquids, and Create BIN gives it Spyro's sinking where it has none of its own: Spyro goes in, sinks under the surface and loses a life, as he drowns in Spyro the Dragon.");
                }
                return _deadly >= 0 ? (0xC0 | _deadly, false) : (Spyro2TerrainCompiler.Hole, false);
            }
            int k = kind.Param1 != 0 && _deadly >= 0 ? _deadly : kind.Param2 == 1 && _hot >= 0 ? _hot : _sink;
            if (k >= 0)
            {
                if (kind.Param1 != 0 && k != _deadly) _notes.Add($"{_name} has no deadly sinking ground, so the new ground's deadly {what} is {(k == _hot ? "burning" : "sinking")} ground there.");
                return (0xC0 | k, false);
            }
            _notes.Add($"{_name} has no sinking or burning ground of its own, so the new ground's {what} is plain ground there (Spyro walks on it).");
            return (Spyro2Collision.NoKind, false);
        }
    }
}
