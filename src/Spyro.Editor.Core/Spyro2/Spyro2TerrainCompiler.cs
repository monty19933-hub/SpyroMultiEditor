using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What happens to a level's own objects when its ground is replaced.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Spyro2ObjectsOnNewGround>))]
public enum Spyro2ObjectsOnNewGround
{
    /// <summary>Objects that still stand on the new ground stay; every other one (gems, what holds them, creatures, people)
    /// is moved onto the nearest open floor of the new ground, so the level keeps its gems and can be finished. Objects
    /// that move pieces of the old ground (lifts, bridges: Aquaria Towers, Breeze Harbor, Ripto's Arena) are taken out.
    /// Objects are moved rather than taken out because some kinds come back to life after being taken out (Glimmer's
    /// ladybirds), and the game then files them twice in its object grid and loops forever.</summary>
    KeepStanding,
    /// <summary>Every object is taken out but the level's invisible helpers (Spyro's marker, the level's controllers),
    /// parked in a far corner cell of the object grid (where a revived one is never walked). The level then has no gems:
    /// Create BIN asks for the level's gem total unless gem totals may change.</summary>
    ClearAll,
}

/// <summary>How a scene's water is written into a Spyro 2 level (<see cref="Spyro2TerrainCompileOptions.Water"/>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Spyro2WaterRule>))]
public enum Spyro2WaterRule
{
    /// <summary>Spyro the Dragon's rule (a level keeps the rule of the game it was made for): Spyro cannot swim; water and
    /// ooze are the level's sinking ground (deadly where the scene's are: Spyro the Dragon's always are,
    /// <see cref="Spyro1Liquids"/>), lava its burning ground; deadly liquids cost a life in every level
    /// (<see cref="Spyro2TerrainCompileOptions.KeepDeadly"/>).</summary>
    Sink,
    /// <summary>Spyro 2's rule: water (not deadly water) is swimmable water where the level has it; elsewhere as <see cref="Sink"/>.</summary>
    Swim,
}

/// <summary>Choices for <see cref="Spyro2TerrainCompiler.Compile(Spyro2Disc, Spyro2Level, SceneDocument, Spyro2TerrainCompileOptions?)"/>.</summary>
public sealed record Spyro2TerrainCompileOptions
{
    public Spyro2ObjectsOnNewGround Objects { get; init; } = Spyro2ObjectsOnNewGround.KeepStanding;
    /// <summary>Spyro's start (editor units; null: the scene's spawn) and heading (0-255; null: the scene's).</summary>
    public Vector3f? Start { get; init; }
    public int? Heading { get; init; }
    /// <summary>The average colour of a scene texture (for matching it to one of the level's own textures); null or a
    /// null answer: the faces' own colours are used. <see cref="Spyro2TerrainCompiler.PictureColours"/> reads a
    /// texture's picture when it has one.</summary>
    public Func<AuthoredMaterial, ColorRgba?>? MaterialColour { get; init; }
    /// <summary>How the scene's water is written: Spyro the Dragon's rule (default: water, lava and ooze are sinking or
    /// deadly ground; Spyro cannot swim) or Spyro 2's (water is swimmable water where the level has it).</summary>
    public Spyro2WaterRule Water { get; init; } = Spyro2WaterRule.Sink;
    /// <summary>Faces of a ground the level is not made with (water, lava... in a level without them) become plain
    /// ground (true, the report says so) or are refused (false). Deadly liquids still cost a life (<see cref="KeepDeadly"/>).</summary>
    public bool PlainGroundForMissingKinds { get; init; } = true;
    /// <summary>Deadly water, ooze and lava (Spyro the Dragon's always are, <see cref="Spyro1Liquids"/>; a random level's
    /// deadly pools) cost Spyro a life in every level (<see cref="HurtWater"/>): the level's deadly sinking ground where it
    /// has it or can sink Spyro (its own sinking ground: the deadly kind is added to its list), else no collision there, so
    /// Spyro falls into the liquid and the level's fall height, just under it, takes the life. False: as before 2026-11-29
    /// (the level's nearest ground, else plain ground Spyro walks on).</summary>
    public bool KeepDeadly { get; init; } = true;
    /// <summary>Deadly liquids sink Spyro in every level (2026-11-29, <see cref="Spyro2SinkDeath"/>): a level without sinking
    /// ground of its own is given the deadly sinking kind too, and Create BIN gives it Spyro's sinking (the code and his
    /// sinking piece). False: as before (only levels made with sinking ground sink him; elsewhere he falls into the liquid).</summary>
    public bool SinkEverywhere { get; init; } = true;
    /// <summary>Bring the scene's own pictures into the level (new textures in texture memory the level leaves free; true)
    /// or only match them to the level's own textures by colour (false).</summary>
    public bool OwnPictures { get; init; } = true;
    /// <summary>A scene texture's picture in Spyro 2's layout (null or a null answer: matched by colour instead). Null:
    /// <see cref="Spyro2TerrainCompiler.Pictures"/> without a Spyro the Dragon disc (pictures files only).</summary>
    public Func<AuthoredMaterial, Spyro2TexturePicture?>? MaterialPicture { get; init; }
    /// <summary>A liquid of the kind from another of Spyro 2's levels (2026-11-30), brought for the new ground's liquids drawn
    /// as the level's own (<see cref="Spyro1Liquids.HostLiquid"/>: Spyro the Dragon's) when the level has none of that kind
    /// (Glimmer has no liquid at all). Null or a null answer: none brought (as before: the level's nearest). The disc's
    /// compile gives <see cref="LiquidStandIns"/> when this is null.</summary>
    public Func<SurfaceRole, Spyro2TexturePicture?>? LiquidStandIn { get; init; }
    /// <summary>The splash's spray sprite (Mystic Marsh's, <see cref="Spyro2SinkDeath.SpraySprite"/>), placed among the new
    /// ground's pictures for a level that drowns Spyro and has no spray of its own (null: Create BIN looks for room then).
    /// The disc's compile reads it when this is null.</summary>
    public (ushort[] Pixels, ushort[] Clut)? Spray { get; init; }
    /// <summary>What a place may draw at most (null: the release's own most).</summary>
    public Spyro2Visibility.Budget? DrawBudget { get; init; }
    /// <summary>A name for the new ground in the edits file and the report ("Random meadow 1234", "Dark Hollow").</summary>
    public string? Name { get; init; }
    /// <summary>A homeworld's doorway places (the random level's <see cref="Generation.RandomLevelResult.Doorways"/>: one per
    /// doorway in their order, then the boss's door; <see cref="Spyro2Homeworlds.Places"/>). Null: a homeworld's new ground
    /// has no doorways.</summary>
    public IReadOnlyList<Generation.DoorwaySpot>? Doorways { get; init; }
}

/// <summary>A level's whole ground replaced: the compiled terrain parts the export writes into the level's terrain file
/// in place of its own (the level's textures, ground kinds, sky, sounds and the rest are kept). Kept in
/// <see cref="Spyro2LevelEdits.NewGround"/> (spyro2-edits.json); made by <see cref="Spyro2TerrainCompiler"/>.</summary>
public sealed class Spyro2NewGround
{
    /// <summary>Check the final playable random layout after all swaps and grounding. Blank canvases and manual imports stay editable.</summary>
    public bool CheckCompletion { get; set; }
    /// <summary>The list of lost tasks a made level's rewards were laid out by (<see cref="CurrentTaskRules"/>). 0: a level made
    /// before 2026-12-23, which left seven orbs with people whose task waits for something of the old ground; it still builds
    /// as it was made (<see cref="Spyro2Rewards.AsMadeBefore"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int TaskRules { get; set; }
    /// <summary>1 (2026-12-23): a task that waits for something put away is lost, its reward laid out. 2 (the same day): so is
    /// one whose creatures need the way they went on the old ground (<see cref="Spyro2OldThings.OldWays"/>).</summary>
    public const int CurrentTaskRules = 2;
    /// <summary>What the ground is ("Random meadow (seed 1234)", "Spyro the Dragon's Dark Hollow").</summary>
    public string Name { get; set; } = "";
    /// <summary>The level it was compiled for (game order) and the SHA-256 of that level's release terrain file, whose
    /// textures and ground kinds the compiled faces use.</summary>
    public int Level { get; set; }
    public string Against { get; set; } = "";
    /// <summary>Block 1 (sectors), block 2 (drawing tree), block 3 (when the level has one: sky parts, all drawn) and
    /// the collision block, each whole with its length word.</summary>
    public byte[] Sectors { get; set; } = [];
    public byte[] Drawing { get; set; } = [];
    public byte[]? SkyParts { get; set; }
    public byte[] Collision { get; set; } = [];
    public int Faces { get; set; }
    public int Triangles { get; set; }
    /// <summary>The level's texture block with the new ground's own textures appended (null: the level's own block).</summary>
    public byte[]? TextureBlock { get; set; }
    /// <summary>The new ground's pictures and palettes, written into the level's half of texture memory (null: none).</summary>
    public List<Spyro2VramPatch>? Pictures { get; set; }
    /// <summary>The splash's spray sprite the new ground placed among its pictures (2026-11-30, a level without a spray of its
    /// own that drowns Spyro: its two sprite-entry words, <see cref="SinkProgram.SprayWords"/>; null: none).</summary>
    public int[]? Spray { get; set; }
    /// <summary>A homeworld's doorway records' new outlines: per record [its number, then five points' x, y, z in world
    /// units] (null: none change; <see cref="Spyro2Homeworlds.RestFor"/>).</summary>
    public List<int[]>? Portals { get; set; }
    /// <summary>A homeworld's places in the executable that move with its doorways (<see cref="Spyro2Homeworlds.Write"/>:
    /// [0 return place / 1 load place, the level index / load place, x, y, z world units, heading 0-4095]; null: none).</summary>
    public List<int[]>? Returns { get; set; }
    /// <summary>The level's ground kinds with the deadly sinking ground the new ground's deadly liquids brought (a level
    /// made with sinking ground only), each [type, parameters...]; null: the level's own (<see cref="HurtWater"/>).</summary>
    public List<int[]>? Kinds { get; set; }
    /// <summary>The level's fall height (world units) the new ground needs: just under its deadly liquids that have no
    /// collision (<see cref="HurtWater"/>), under all its other ground; null: the level's own, lowered under the new
    /// ground's lowest point (<see cref="Spyro2FallHeights"/>).</summary>
    public int? FallHeight { get; set; }
    /// <summary>Glimmer's original hunt fitted to this ground, when there is room for Bounsa and all six targets.</summary>
    public Spyro2GlimmerHuntRoute? GlimmerHunt { get; set; }
    /// <summary>Bruno and all three thieves, only for a complete native lamp chase.</summary>
    public Spyro2LampHunt? LampHunt { get; set; }

    /// <summary>Reward landmarks on the compiled ground, used when arranging collectibles in the editor.</summary>
    public List<DesignSpot>? RewardSites { get; set; }

    /// <summary>The places the arrangement kept free for the level's orbs and talisman (<see cref="Spyro2Scatter"/>), each in its
    /// own part of the level, before anything else was put down. Null: a ground made before 2026-12-23, or not arranged.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Vector3f>? RewardSpots { get; set; }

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

/// <summary>What compiling a scene into a Spyro 2 level came to.</summary>
public sealed record Spyro2TerrainCompileReport
{
    public required string Level { get; init; }
    public int SceneFaces { get; init; }
    public int Faces { get; init; }
    public int Sectors { get; init; }
    public int FarFaces { get; init; }
    public int Triangles { get; init; }
    public int TreeNodes { get; init; }
    /// <summary>The scene's textures and the level's texture each became (by number).</summary>
    public IReadOnlyList<(string Material, int Texture)> Textures { get; init; } = [];
    public int ObjectsKept { get; init; }
    public int ObjectsMoved { get; init; }
    public int ObjectsTakenOut { get; init; }
    public int MemoryGrowth { get; init; }
    public int MemoryRoom { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = [];
    /// <summary>The new ground's liquid faces (scene face, its liquid) and what each became: the liquid the level's texture
    /// is (null: none, or a picture brought with the scene) and whether the texture was brought.</summary>
    internal IReadOnlyList<(int Face, SurfaceRole Wanted, SurfaceRole? Shown, bool Brought)> Liquids { get; init; } = [];
    /// <summary>Every face (by the scene's surface), the level's texture it took and that texture's role
    /// (<see cref="Generation.TextureRoles"/>; unknown: brought with its own picture, or not known), and whether it was brought.</summary>
    internal IReadOnlyList<(int Face, int Texture, TextureRole Shown, bool Brought)> Roles { get; init; } = [];
    /// <summary>For study: some of the new ground's deadly liquids Spyro falls into, each with flat ground beside it
    /// (<see cref="HurtWater"/>; editor units).</summary>
    public IReadOnlyList<(Vector3f Wet, Vector3f Shore)> HoleSpots { get; init; } = [];
}

/// <summary>The compiled ground and the object and start changes that go with it (<see cref="ApplyTo"/>).</summary>
public sealed record Spyro2TerrainCompileResult(Spyro2NewGround Ground, Vector3f Start, int Heading, IReadOnlyList<int> TakenOut,
    IReadOnlyList<(int Index, Vector3f To)> Moved, Spyro2TerrainCompileReport Report)
{
    /// <summary>Objects turned with what they stand by (a homeworld's doorways: <see cref="Spyro2Homeworlds.Anchors"/>).</summary>
    public IReadOnlyList<(int Index, int Heading)> Turned { get; init; } = [];

    /// <summary>Puts the new ground into the level's edits: the ground, Spyro's start, the objects taken out and moved.
    /// The level's own ground edits (moved corners, paints) name the old ground and are dropped.</summary>
    public void ApplyTo(Spyro2LevelEdits edits)
    {
        if (edits.Level != Ground.Level) throw new InvalidDataException($"This ground was made for {Spyro2Levels.All[Math.Clamp(Ground.Level, 0, Spyro2Levels.Count - 1)].Name}, not {Spyro2Levels.All[Math.Clamp(edits.Level, 0, Spyro2Levels.Count - 1)].Name}.");
        edits.NewGround = Ground;
        edits.Terrain = null;
        edits.SetStart(Start, Heading);
        foreach (int i in TakenOut) edits.Remove(i);
        // Moved objects take their homes and paths along (a creature keeps them in its own data and would run back to the
        // old ground's otherwise).
        foreach (var (i, to) in Moved) { edits.Move(i, to); edits.Change(i).PlacesFollow = true; }
        foreach (var (i, heading) in Turned) edits.Turn(i, heading);
    }
}

/// <summary>Replaces a Spyro 2 level's whole ground with a <see cref="SceneDocument"/>'s faces: a random level, a level of
/// Spyro the Dragon or Year of the Dragon, another Spyro 2 level. The level keeps its textures (each scene texture
/// becomes the level's texture nearest to it in colour among those the level uses the same way: floors, walls or
/// ceilings), its ground kinds (scene grounds the level is made with map onto them; others become plain ground), its
/// sky, sounds, objects' code and models. What is built (USA format; see ground-facts.md and compiler-facts.md):
/// <list type="bullet">
/// <item>sectors (block 1): the faces cut into pieces of at most 128 corners, 255 faces and 2,047 units across (the
/// game's packing: whole units across, heights in 2-unit steps, corners within 2,047 units of the piece's origin and
/// 2,046 above it), each with its bounding sphere (radius at most 4,095), its near mesh (16-byte faces: corners, colour
/// slots, the level's texture, sides) and its distant mesh (the same corners and faces, untextured, in the texture's
/// average colour times the face colours; at most 128 corners and colours as its 7-bit indices allow); face numbers for
/// the close-up pass running from 1 (at most 8,160 faces in all, as many as the release's largest);</item>
/// <item>the drawing tree (block 2, <see cref="Spyro2Visibility"/>): from every 512-unit cell the nearest pieces up to the
/// most the release draws from one place;</item>
/// <item>collision: every face Spyro can touch as triangles of at most 255 units each way, floors clockwise from above,
/// walls solid from their drawn side; ground kinds first (the kind bytes cover only them), the water bit, each triangle's
/// sector; the 256-unit lookup;</item>
/// <item>block 3 (sky parts drawn from where, in 16 levels): every part drawn from everywhere; block 5 (sectors whose
/// colours the game animates): none.</item>
/// </list>
/// Refusals are <see cref="InvalidDataException"/>s in words for the user.</summary>
public static class Spyro2TerrainCompiler
{
    public const int MaxCorners = 128, MaxFaces = 255, MaxSpan = 2047, MaxRise = 2046, MaxRadius = 4095, MaxLevelFaces = 8160,
        MaxTriangles = 0x7FFF, WorldMax = 16383, MaxFarWords = 255;
    /// <summary>Collision pieces narrower than this (editor units) are left out (the release's narrowest outside moving
    /// pieces: 3.6 units, Scorch).</summary>
    public const float MinAltitude = 2;
    /// <summary>Spyro's position word stands this far above the ground under him (measured in Glimmer).</summary>
    public const float SpyroHeight = 25.6f;
    /// <summary>The kind <see cref="KindMatch"/> gives a deadly liquid the level can't sink Spyro in (<see cref="HurtWater"/>):
    /// no collision there.</summary>
    internal const int Hole = -2;
    /// <summary>Classes the compiler never takes out: Spyro's marker, the level controllers (no model, no ground).</summary>
    public static readonly IReadOnlySet<int> Helpers = new HashSet<int> { 3, 1024, 1026, 1031, 1035, 1036 };
    /// <summary>The executable's routine that moves a piece of ground with an object (0x8003C310): objects whose code calls
    /// it would move a piece of the new ground.</summary>
    public const uint MoveSectorRoutine = 0x8003C310;

    /// <summary>Compiles <paramref name="scene"/> into <paramref name="level"/> of the user's disc.</summary>
    public static Spyro2TerrainCompileResult Compile(Spyro2Disc disc, Spyro2Level level, SceneDocument scene, Spyro2TerrainCompileOptions? options = null)
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
        var movers = MovingClasses(level, Spyro2Levels.ReadOverlay(disc, level));
        options ??= new();
        scene = NoneWalkedOn(scene, Spyro2TerrainFile.Parse(Terrain(entry, level.Name), level.Name), options);
        if (options.LiquidStandIn is null) options = options with { LiquidStandIn = LiquidStandIns(disc) };
        if (options.Spray is null && options.KeepDeadly && options.SinkEverywhere && Spyro2SinkDeath.Supported(level.Index) && !Spyro2SinkDeath.OwnSpray.Contains(level.Index) && HurtWater.Deadly(scene))
        {
            try { options = options with { Spray = Spyro2SinkDeath.SpraySprite(Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[Spyro2SinkDeath.PieceSource])) }; }
            catch (InvalidDataException) { }
        }
        return Compile(level, entry, scene, options, room, movers, Spyro2Homeworlds.Takes(level) ? disc.Executable() : null);
    }

    private static byte[] Terrain(byte[] entry, string name) { var subs = Spyro2LevelData.Subfile(entry, name); return entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(); }
    private static SceneDocument NoneWalkedOn(SceneDocument scene, Spyro2TerrainFile file, Spyro2TerrainCompileOptions options) => options is { KeepDeadly: true, PlainGroundForMissingKinds: true }
        ? HurtWater.NoneWalkedOn(scene, file.Kinds, options.Water == Spyro2WaterRule.Swim && Spyro2TerrainWriter.SwimmableWater(file.Collision) >= Spyro2TerrainWriter.MinWaterArea) : scene;

    /// <summary>Where a liquid brought into a Spyro 2 level without one of the kind comes from: Summer Forest's see-through
    /// water (texture 87), Magma Cone's lava (2), Crystal Glacier's ooze (46).</summary>
    public static readonly IReadOnlyDictionary<SurfaceRole, (int Level, int Texture)> StandInSources = new Dictionary<SurfaceRole, (int, int)>
    {
        [SurfaceRole.Water] = (0, 87), [SurfaceRole.Lava] = (17, 2), [SurfaceRole.Goo] = (11, 46),
    };

    /// <summary>The liquids brought into a level without one of the kind (<see cref="StandInSources"/>), read from the disc
    /// once each.</summary>
    public static Func<SurfaceRole, Spyro2TexturePicture?> LiquidStandIns(Spyro2Disc disc)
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
                    var level = Spyro2Levels.All[source.Level];
                    var data = Spyro2LevelData.Parse(level, Spyro2Levels.ReadEntry(disc, level));
                    if (source.Texture < data.Textures.Count) p = Spyro2TexturePicture.FromLevel(data.Vram, data.Textures[source.Texture], $"{level.Name}'s {Spyro1Liquids.Words(kind)}");
                }
                catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { p = null; }
            }
            return cache[kind] = p;
        };
    }

    /// <summary>The compile on a level's data entry (<paramref name="memoryRoom"/>: the bytes free in memory, null: not
    /// checked; <paramref name="movingClasses"/>: classes whose code moves pieces of ground; <paramref name="executable"/>:
    /// the game's, for a homeworld's doorways: where Spyro comes back out of its levels).</summary>
    public static Spyro2TerrainCompileResult Compile(Spyro2Level level, byte[] entry, SceneDocument scene, Spyro2TerrainCompileOptions? options, int? memoryRoom, IReadOnlySet<int>? movingClasses = null, byte[]? executable = null)
    {
        options ??= new();
        string name = level.Name;
        var subs = Spyro2LevelData.Subfile(entry, name);
        byte[] terrain = Terrain(entry, name);
        var file = Spyro2TerrainFile.Parse(terrain, name);
        scene = NoneWalkedOn(scene, file, options);
        var data = Spyro2LevelData.Parse(level, entry);
        List<string> notes = [];

        // 0. A homeworld: its doorways stand where the random level kept doorway places, each a frame round an opening whose
        // collision is the doorway's own ground kind (the game loads the level when Spyro walks into it); the doorway table's
        // records take the new openings; its doorway objects and the people and gates at each doorway, and the boss's door,
        // move with them; and where Spyro comes back out of each level (the executable's places) with them (Spyro2Homeworlds).
        // A ground with deadly liquids Spyro falls into lies high enough for the fall height under them (HurtWater).
        if (options.KeepDeadly && HurtWater.Lift(scene) is float raise and > 0)
        {
            scene = YearOfTheDragon.YearOfTheDragonTerrainCompiler.Move(scene, 0, 0, raise);
            options = options with
            {
                Start = options.Start is { } s0 ? s0 with { Z = s0.Z + raise } : null,
                Doorways = options.Doorways is { } spots ? [.. spots.Select(d => d with { Position = d.Position with { Z = d.Position.Z + raise } })] : null,
            };
            notes.Add($"The new ground was raised {raise:0} units, so Spyro falls to his death under its deadly liquids.");
        }
        var start0 = options.Start ?? scene.Spawn;
        int heading0 = options.Heading ?? scene.Heading;
        var doors = Spyro2Homeworlds.Takes(level) && options.Doorways is not null ? Spyro2Homeworlds.Doorways(data, file) : [];
        Dictionary<int, (Vector3f At, int Heading)> pinned = [];
        List<int[]>? portals = null;
        List<Spyro2Homeworlds.ExePlace>? exePlaces = null;
        if (doors.Count > 0)
        {
            var spots = options.Doorways!;
            if (spots.Count < doors.Count)
                throw new InvalidDataException($"{name} has {doors.Count} doorways to its levels and the random level has room for {spots.Count}: make it again (another seed or a larger size) with its doorways.");
            if (executable is null) throw new InvalidDataException($"{name}'s doorways need the game's executable (where Spyro comes back out of its levels).");
            (scene, var openings) = YearOfTheDragon.YearOfTheDragonTerrainCompiler.WithDoorways(scene, doors, spots);
            portals = [.. doors.Select((d, i) => (Door: d, Spot: spots[i])).Where(d => d.Door.Record >= 0).OrderBy(d => d.Door.Record).Select(d => (int[])[d.Door.Record, .. YearOfTheDragon.YearOfTheDragonTerrainCompiler.Drawn(openings[d.Door.Param].Outline, d.Door, d.Spot, scene).SelectMany(v => new[] { (int)MathF.Round(v.X * 16), (int)MathF.Round(v.Y * 16), (int)MathF.Round(v.Z * 16) })])];
            byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
            var (attached, places, anchorNotes) = Spyro2Homeworlds.Anchors(level, data, logic, executable, doors, openings, spots.Count > doors.Count ? spots[doors.Count] : null, start0, heading0, file);
            pinned = attached; exePlaces = places;
            if (Generation.DoorCourt.On)
                foreach (var (index, o) in Spyro2Homeworlds.DoorwayObjects(data, logic))
                    if (pinned.TryGetValue(o.Index, out var there) && doors.FirstOrDefault(d => d.Record >= 0 && Spyro2Homeworlds.IndexOfId(Spyro2Homeworlds.PortalLevel(file.Rest, d.Record)) == index) is { } door && openings.TryGetValue(door.Param, out var opening))
                        pinned[o.Index] = (YearOfTheDragon.YearOfTheDragonTerrainCompiler.NamePlace(scene, opening, there.At), there.Heading);
            notes.AddRange(anchorNotes);
            notes.Add($"{name}'s {doors.Count} doorways stand in the random level, each leading to its own level as before; Spyro comes back out of each in front of it.");
        }

        // 1. Faces in the game's steps.
        var faces = Faces(scene, name, notes);
        if (faces.Count == 0) throw new InvalidDataException($"The ground for {name} has no faces.");

        // 2. Textures: the scene's own pictures where the level has room for them (Spyro2TerrainPictures), else the
        // level's own texture nearest in colour among those it uses the same way.
        var textures = new TextureMatch(data, file);
        var brought = new Dictionary<string, int>();
        Spyro2TerrainPictures? pictures = null;
        int sceneTextures = faces.Select(f => f.Material).OfType<AuthoredMaterial>().Where(m => m.SourceWadEntry != data.Level.DataEntry && !Spyro1Liquids.IsHostLiquid(m)).Select(TextureMatch.Key).Distinct().Count();
        // (2026-11-30) Liquids drawn as the level's own (Spyro the Dragon's: Spyro1Liquids.HostLiquid): the level's own liquid
        // textures of those kinds keep their pictures; a kind the level has none of is brought from another level of the game.
        var hostKinds = HostLiquidKinds(faces);
        var standIns = hostKinds.Where(k => !textures.HasLiquid(k)).Select(k => (Kind: k, Picture: options.LiquidStandIn?.Invoke(k))).Where(s => s.Picture is not null).ToList();
        // (A level that will drown Spyro with no spray of its own: the splash's sprite first, 1 KB, before the pictures fill it.)
        bool spray = options.Spray is not null && options.KeepDeadly && options.SinkEverywhere && Spyro2SinkDeath.Supported(level.Index) && !Spyro2SinkDeath.OwnSpray.Contains(level.Index)
            && faces.Any(f => f.Kind is { Type: 0, Param1: not 0 });
        (uint UvPalette, uint UvPage)? sprayWords = null;
        if (options.OwnPictures && (sceneTextures > 0 || standIns.Count > 0 || spray))
        {
            var (objects, objectsSize) = Spyro2LevelData.Subfile(entry, name)[3];
            pictures = new Spyro2TerrainPictures(data, ModelBytes(entry, name), entry.AsSpan(objects, objectsSize), terrain);
            foreach (int own in faces.Select(f => f.Material).OfType<AuthoredMaterial>().Where(m => m.SourceWadEntry == data.Level.DataEntry && m.TextureId >= 0 && m.TextureId < data.Textures.Count).Select(m => m.TextureId).Distinct())
                pictures.Keep(own);
            foreach (int own in hostKinds.SelectMany(textures.LiquidTextures).Distinct()) pictures.Keep(own);
            if (spray && options.Spray is { } sprite) sprayWords = pictures.PlaceSprite(sprite.Pixels, sprite.Clut);
            BringStandIns(pictures, textures, standIns, name, notes);
            BringPictures(pictures, textures, faces, brought, m => m.SourceWadEntry != data.Level.DataEntry && !Spyro1Liquids.IsHostLiquid(m), options.MaterialPicture ?? DefaultPictures(), name, notes);
        }
        var materialTexture = textures.Assign(faces, options.MaterialColour, brought, pictures?.Clobbered);
        faces = Repaint(faces, materialTexture, textures, options.MaterialColour, brought, data.Level.DataEntry);
        var liquids = textures.LiquidFaces(materialTexture);
        if (!TextureNature.LiquidOff && TextureMatch.LiquidNote(liquids, name) is { } liquidNote) notes.Add(liquidNote);

        // 3. Sectors.
        var groups = Sectors(faces);
        if (groups.Count > Spyro2Visibility.MaxSectors)
            throw new InvalidDataException($"The ground for {name} needs {groups.Count} pieces; Spyro 2 draws at most {Spyro2Visibility.MaxSectors} per level. Use a smaller or simpler level.");
        int total = groups.Sum(g => g.Count);
        if (total > MaxLevelFaces)
            throw new InvalidDataException($"The ground for {name} has {total:N0} faces; the game holds at most {MaxLevelFaces:N0} in a level (as many as its largest, Summer Forest). Use a smaller or simpler level.");
        List<Spyro2Visibility.Sector> spheres = [];
        List<byte[]> sectorBytes = [];
        int cache = 1, farFaces = 0;
        var together = Together(groups, materialTexture, textures);
        foreach (var g in groups)
        {
            var (bytes, sphere) = EncodeSector(g, materialTexture, textures, cache, name, together[sectorBytes.Count]);
            sectorBytes.Add(bytes); spheres.Add(sphere);
            cache += g.Count; farFaces += sphere.FarFaces;
        }
        Exporting.NativeFaceNeighbours.Write(sectorBytes, later: true);
        // The block's header lists the sectors the level's machinery moves (Aquaria Towers 79, Breeze Harbor 15, Ripto's
        // Arena 34: a sector number and a group each; 0x8003C310 moves a group's sectors with the object that owns it). Those
        // numbers name the old ground's sectors: on a new ground they lie past its last one, and the game stopped as the
        // level started (a bus error at 0x8003C394, seen in the emulator, 2026-11-22). A new ground moves none: an empty
        // header (its length word only), as the other 26 levels have.
        byte[] sectorBlock = SectorBlock([4, 0, 0, 0], sectorBytes);

        // 4. The drawing tree.
        var lo = new Vector3f(faces.Min(f => f.Points.Min(p => p.X)), faces.Min(f => f.Points.Min(p => p.Y)), faces.Min(f => f.Points.Min(p => p.Z)));
        var hi = new Vector3f(faces.Max(f => f.Points.Max(p => p.X)), faces.Max(f => f.Points.Max(p => p.Y)), faces.Max(f => f.Points.Max(p => p.Z)));
        byte[] drawing = Spyro2Visibility.Build(spheres, lo, hi, options.DrawBudget);
        int nodes = Spyro2Visibility.Decode(drawing.AsSpan(4)).Count;

        // 5. Collision.
        var kinds = new KindMatch(file, options.PlainGroundForMissingKinds, options.Water, name, notes, options.KeepDeadly,
            options.SinkEverywhere && Spyro2SinkDeath.Supported(level.TemplateIndex));
        var holes = HurtWater.Holes(faces, scene.CollisionFaces, kinds.For, name, notes);
        var (collision, floors) = Collision(faces, scene.CollisionFaces, groups, kinds.For, name, notes, holes);

        // 6. Sky parts: every part drawn from everywhere (only where the level has the table).
        byte[]? skyParts = file.Block3.Length > 4 ? AllSkyParts() : null;

        var ground = new Spyro2NewGround
        {
            TextureBlock = pictures is { Patches.Count: > 0 } ? pictures.TextureBlock(file.TextureBlock) : null,
            Pictures = pictures is { Patches.Count: > 0 } ? [.. pictures.Patches] : null,
            Spray = sprayWords is { } sw ? [(int)sw.UvPalette, (int)sw.UvPage] : null,
            TaskRules = Spyro2NewGround.CurrentTaskRules,
            Name = options.Name ?? scene.Name, Level = level.Index, Against = Convert.ToHexStringLower(SHA256.HashData(terrain)),
            Sectors = sectorBlock, Drawing = drawing, SkyParts = skyParts, Collision = collision.Build(), Faces = total, Triangles = collision.Count,
            Portals = portals, Kinds = kinds.Brought ? [.. kinds.Kinds.Select(k => (int[])[k.Type, .. k.Parameters])] : null,
            RewardSites = RewardLandmarks.FromScene(scene),
            FloorTint = Spyro2TerrainCompiler.FloorTint(scene, materialTexture, textures),
            SeaTint = Spyro2TerrainCompiler.SeaTint(scene, materialTexture, textures), TintWhole = true,
            FallHeight = holes.FallHeight is float fall ? (int)MathF.Floor(fall * 16) : null,
        };
        // A homeworld's places in the executable: on the new floor there (as high over it as the game's own over its floor);
        // where Spyro could not walk on from there (no floor, a doorway's own steps, a boulder), in front of the doorway (a load
        // place: at the start), where he can.
        if (exePlaces is not null)
        {
            static bool Inside(Vector3f p) => p.X > 0 && p.Y > 0 && p.X * 4 <= ushort.MaxValue && p.Y * 4 <= ushort.MaxValue && p.Z > 0 && p.Z * 4 <= ushort.MaxValue;
            var walked = Spyro2ScatterFloor.From(collision, kinds.Kinds);
            var walk = (floors.Below(start0.X, start0.Y, start0.Z + 64) ?? floors.Nearest(start0.X, start0.Y)) is { } from
                ? walked.Walk(new Vector3f(from.X, from.Y, from.Z + SpyroHeight), requireReturn: true) : [];
            ground.Returns = [.. exePlaces.Select(r =>
            {
                bool Walks(Vector3f p) => Inside(p) && floors.Below(p.X, p.Y, p.Z + 48) is { } g && MathF.Abs(g.Z + r.Above - p.Z) < 96 &&
                    walked.Under(p with { Z = g.Z + r.Above }, 24, 96) is { } cell && walk.ContainsKey(cell);
                var (q, h) = Spyro2Homeworlds.Reached(r.At, r.Front, (r.FrontHeading & 0xFFF) / 2048.0 * Math.PI, Walks) is var (reached, own)
                    ? (reached, own ? r.Heading : r.FrontHeading) : (r.At, r.Heading);
                if (!Inside(q) || floors.Below(q.X, q.Y, q.Z + 48) is not { } f || MathF.Abs(f.Z + r.Above - q.Z) >= 96)
                {
                    q = r.Front; h = r.FrontHeading;
                    f = floors.Below(q.X, q.Y, q.Z + 48) ?? floors.Below(q.X, q.Y, q.Z + 400)
                        ?? throw new InvalidDataException($"{name}: there is no floor in front of the doorway to {(r.IsLoad ? "the place a saved game starts at" : Spyro2Levels.All[r.Number].Name)} for Spyro to come back out onto. Make it again (another seed).");
                }
                q = q with { Z = f.Z + r.Above };
                if (!Inside(q)) throw new InvalidDataException($"{name}: the doorway to {(r.IsLoad ? "the place a saved game starts at" : Spyro2Levels.All[r.Number].Name)} stands at the edge of the game's space. Make it again (another seed).");
                return (int[])[r.IsLoad ? 1 : 0, r.Number, (int)MathF.Round(q.X * 16), (int)MathF.Round(q.Y * 16), (int)MathF.Round(q.Z * 16), h & 0xFFF];
            })];
        }

        // 7. Memory.
        byte[] built = Build(file, ground);
        int growth = Spyro2Memory.Kept(built) - Spyro2Memory.Kept(terrain);

        // 8. Start and objects.
        var start = start0;
        int heading = heading0;
        if (heading is < 0 or > 255) throw new ArgumentOutOfRangeException(nameof(options), "A heading is 0-255.");
        var startFloor = floors.Below(start.X, start.Y, start.Z + 64) ?? floors.Nearest(start.X, start.Y)
            ?? throw new InvalidDataException($"The ground for {name} has no floor for Spyro to start on.");
        var startAt = new Vector3f(startFloor.X, startFloor.Y, startFloor.Z + SpyroHeight);
        List<int> takenOut = [];
        List<(int, Vector3f)> moved = [];
        int kept = 0;
        movingClasses ??= new HashSet<int>();
        var used = new List<Vector3f>();
        // Objects taken out are parked beside the ground (the writer then drops them far under it): some kinds come back to
        // life (fodder), and the game files a revived object in its grid cell again; four cells away, that cell is never walked.
        var park = Park(lo, hi);
        // In a homeworld, what stands at its doorways goes with them (pinned), and what stands on a star pad with the pad.
        List<(int, int)> turned = [];
        var stacked = pinned.Count > 0 ? Spyro2Homeworlds.Stacks(data.Objects, pinned.Keys.ToHashSet()) : [];
        // People who stand at a doorway (Moneybags at the doorway he opens, Elora, Hunter) stand on the new floor, nearer the
        // doorway's front where the floor ends, facing it when there is no floor in front of them (they talk to Spyro when he
        // comes up in front of them); else they go as the others do.
        var fronts = (portals ?? []).Select(p =>
        {
            var o = Enumerable.Range(0, 5).Select(k => new Vector3f(p[1 + 3 * k] / 16f, p[2 + 3 * k] / 16f, p[3 + 3 * k] / 16f)).ToList();
            var b = Spyro2Homeworlds.BottomOf(o); double way = Spyro2Homeworlds.OutOf(o) / 128.0 * Math.PI;
            return new Vector3f(b.X + 200 * (float)Math.Cos(way), b.Y + 200 * (float)Math.Sin(way), b.Z);
        }).ToList();
        // Moneybags who sells a gate of the old ground (a bridge, the wall, the submarine, the elevator) is taken out: the new
        // ground has no such piece, so he would take the gems for nothing; what lay behind it is open (Spyro2GroundGates).
        var sellers = Spyro2GroundGates.Sellers(data, entry.AsSpan(subs[3].Offset, subs[3].Size));
        var gone = sellers.Select(s => s.Seller.Index).ToHashSet();
        foreach (var (_, gate) in sellers) notes.Add(Spyro2GroundGates.Note(gate));
        foreach (int i in gone) pinned.Remove(i);
        foreach (var (i, place) in pinned.ToList())
        {
            if (Spyro2Classes.Find(data.Objects[i].Class).Category != Spyro2ClassCategory.Npc) continue;
            var front = fronts.Count == 0 ? startAt : fronts.MinBy(f => (f.X - place.At.X) * (f.X - place.At.X) + (f.Y - place.At.Y) * (f.Y - place.At.Y));
            if (Spyro2Homeworlds.Settle(place.At, place.Heading, front, (x, y, z) => floors.Below(x, y, z)?.Z) is { } settled) pinned[i] = settled;
            else pinned.Remove(i);
        }
        foreach (var (i, place) in pinned) { moved.Add((i, place.At)); turned.Add((i, place.Heading)); used.Add(place.At); }
        // What becomes of each of the level's own things (Spyro2OldThings): the people, fairies and chests go onto floor Spyro
        // reaches, as far along the way as they stood; what was built for the old ground is put away with it.
        bool keep = options.Objects == Spyro2ObjectsOnNewGround.KeepStanding;
        var speakers = keep ? Spyro2OldThings.Speakers(data, entry) : new HashSet<int>();
        var games = keep ? Spyro2OldThings.OldGames(data, entry) : new HashSet<int>();
        var goneGames = games.Where(i => !Spyro2OldThings.MayCome(level, i)).ToHashSet();
        var newFloor = Spyro2ScatterFloor.From(collision, kinds.Kinds);
        var sites = new Spyro2NewPlaces(newFloor, startAt, heading);
        var old = keep && sites.Any ? new Spyro2OldGround(data) : null;
        Dictionary<int, List<(int X, int Y, int Z)>> routes = old is null ? [] : Spyro2ScatterPlaces.Of(level, entry);
        Spyro2OldThings.Fate FateOf(Spyro2Object o) => old is null ? Spyro2OldThings.Fate.Leave : Spyro2OldThings.Of(level, o, speakers, goneGames);
        // The level's own ground, edited outside and brought back: what still stands on it as it did stays.
        bool sameGround = false;
        if (old is not null)
        {
            var judged = data.Objects.Where(o => !o.Removed && FateOf(o) is Spyro2OldThings.Fate.Stand or Spyro2OldThings.Fate.Hover or Spyro2OldThings.Fate.Gone or Spyro2OldThings.Fate.Banner).ToList();
            sameGround = judged.Count > 0 && judged.Count(o => sites.Stands(o.Position, old.Height(o))) * 2 > judged.Count;
        }
        void PutAway(Spyro2Object o) { takenOut.Add(o.Index); moved.Add((o.Index, park)); }
        // Someone who walks about (Glimmer's miner on his round, the natives, the guards) has floor all along his way. A long way
        // through the old level fits nowhere: he keeps his place, not his walk.
        bool Walks(Spyro2Object o, Vector3f floorAt)
        {
            if (!routes.TryGetValue(o.Index, out var way) || way.Count < 2) return true;
            var steps = way.Select(q => new Vector3f(q.X / 16f - o.Position.X, q.Y / 16f - o.Position.Y, q.Z / 16f - o.Position.Z)).ToList();
            if (steps.Any(q => q.X * q.X + q.Y * q.Y > 800 * 800)) return true;
            float over = old!.Height(o);
            return steps.All(q => newFloor.Under(new(floorAt.X + q.X, floorAt.Y + q.Y, floorAt.Z + over + q.Z), 48, over + 64) is { } c && sites.Survey.Reached(c));
        }
        void Put(Spyro2Object o, Vector3f floorAt, int? way = null)
        {
            var to = floorAt with { Z = MathF.Round(floorAt.Z + old!.Height(o)) };
            moved.Add((o.Index, to)); used.Add(to);
            if (way is int h) turned.Add((o.Index, h & 0xFF));
        }
        int away = 0, dry = 0;
        List<Spyro2Object> people = [], fairies = [], finds = [], banners = [], enemies = [];
        foreach (var (_, place) in pinned) sites.Take(place.At, 200);
        foreach (var r in Spyro2Homeworlds.Arrivals(ground.Returns)) sites.Take(r, 160);
        foreach (var o in data.Objects)
        {
            if (o.Removed || pinned.ContainsKey(o.Index) || stacked.ContainsKey(o.Index)) continue;
            if (Spyro2OldThings.Zones.Contains(o.Class)) { if (sameGround) kept++; else { PutAway(o); away++; } continue; }
            if (Helpers.Contains(o.Class)) { kept++; continue; }
            if (!keep || movingClasses.Contains(o.Class) || gone.Contains(o.Index)) { PutAway(o); continue; }
            if (o.Class == Spyro2RewardGround.ExitClass && !level.IsHomeworld) continue;
            var p = o.Position;
            var fate = FateOf(o);
            if (fate != Spyro2OldThings.Fate.Leave)
            {
                if (sameGround && sites.Stands(p, old!.Height(o))) { kept++; used.Add(p); sites.Take(p, 100); continue; }
                switch (fate)
                {
                    case Spyro2OldThings.Fate.Gone when !sameGround: PutAway(o); away++; break;
                    case Spyro2OldThings.Fate.Swim:
                        // (A fish swims between its places, up to just under the surface.)
                        List<Vector3f>? round = routes.TryGetValue(o.Index, out var way) && way.Count > 1
                            ? [.. way.Select(q => new Vector3f(q.X / 16f - p.X, q.Y / 16f - p.Y, q.Z / 16f - p.Z))] : null;
                        if (sites.Pool(Spyro2OldThings.WaterFor(o.Class), o.Index, round) is { } pool)
                        {
                            float over = Math.Clamp(p.Z - (Spyro2Homeworlds.FloorBelow(data, p) ?? p.Z), 0, Math.Max(0, pool.Top - pool.Bed.Z - 70));
                            var to = pool.Bed with { Z = MathF.Round(round is null ? pool.Bed.Z + over : Spyro2NewPlaces.Swims(pool.Bed, pool.Top, round)) };
                            moved.Add((o.Index, to)); used.Add(to);
                        }
                        else { PutAway(o); dry++; }
                        break;
                    case Spyro2OldThings.Fate.Banner: banners.Add(o); break;
                    case Spyro2OldThings.Fate.Hover: fairies.Add(o); break;
                    // (A second Hunter waits in the rock under Summer Forest's castle, over no floor at all: nobody meets him.)
                    case Spyro2OldThings.Fate.Stand when Spyro2OldThings.IsPerson(o, speakers) && old!.Nowhere(p): PutAway(o); away++; break;
                    default: (Spyro2OldThings.IsPerson(o, speakers) ? people : finds).Add(o); break;
                }
                continue;
            }
            // An enemy that no longer stands anywhere, or would stand over Spyro as he arrives, goes as far along the way as it
            // stood on the old ground (Random objects then finds the final places; one whose patrol fits nowhere stays here).
            if (old is not null && !sameGround && Spyro2Scatter.Role(o.Class) == Spyro2ScatterRole.Enemy
                && (Spyro2Scatter.ArrivalConflict(startAt, [o]) is not null || !sites.Stands(p, old.Height(o))))
            { enemies.Add(o); continue; }
            // In a homeworld the people who talk to Spyro when he comes near (Moneybags, Elora, Hunter) stand well away
            // from where he arrives and comes back out of its doorways, so none starts talking as he appears.
            bool talker = exePlaces is not null && Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc;
            if (talker && floors.Standing(p) is not null && Spyro2Homeworlds.ClearOfArrivals(p, startAt, ground.Returns)) { kept++; used.Add(p); continue; }
            if (!talker && floors.Standing(p) is not null) { kept++; used.Add(p); continue; }
            // Anything that no longer stands on ground goes onto the nearest open floor (gems a little above it), as high over it
            // as the game has its kind: the record of many a thing is its middle (Sunny Beach's workers with a rake, Glimmer's
            // little red creatures were a third in the ground).
            if ((talker ? floors.Open(p.X, p.Y, used, startAt, Spyro2Homeworlds.TalkClear, Spyro2Homeworlds.Arrivals(ground.Returns)) ?? floors.Open(p.X, p.Y, used, startAt) : floors.Open(p.X, p.Y, used, startAt)) is { } s)
            { var to = new Vector3f(s.X, s.Y, s.Z + (o.Class == 1 ? 16 : Grounding.ObjectRest.OverFloor(Grounding.RestGame.Spyro2, o.Class, name))); moved.Add((o.Index, to)); used.Add(to); continue; }
            PutAway(o);
        }
        foreach (var (follower, leader) in stacked)
        {
            var lead = data.Objects[leader];
            var to = moved.Where(m => m.Item1 == leader).Select(m => (Vector3f?)m.Item2).FirstOrDefault() ?? lead.Position;
            var f = data.Objects[follower];
            if (takenOut.Contains(leader)) { takenOut.Add(follower); moved.Add((follower, park)); continue; }
            moved.Add((follower, new(to.X + f.Position.X - lead.Position.X, to.Y + f.Position.Y - lead.Position.Y, to.Z + f.Position.Z - lead.Position.Z)));
        }
        if (level.TemplateIndex == Spyro2GlimmerHunt.Level && options.Objects == Spyro2ObjectsOnNewGround.KeepStanding
            && Spyro2GlimmerHunt.Fit(data, entry, collision, kinds.Kinds, startAt, moved, takenOut) is { } hunt)
        {
            int alreadyMoved = moved.RemoveAll(m => hunt.Actors.ContainsKey(m.Item1));
            kept -= hunt.Actors.Count(a => !people.Concat(finds).Any(o => o.Index == a.Key)) - alreadyMoved;
            people.RemoveAll(o => hunt.Actors.ContainsKey(o.Index));
            finds.RemoveAll(o => hunt.Actors.ContainsKey(o.Index));
            moved.AddRange(hunt.Actors.Select(pair => (pair.Key, pair.Value)));
            foreach (var at in hunt.Actors.Values) { used.Add(at); sites.Take(at, 150); }
            ground.GlimmerHunt = hunt.Escort;
            notes.Add(hunt.Escort is null
                ? "Glimmer's six lizards and their burrows were set on reachable ground with room for their original running paths."
                : "Bounsa's route and all six lizards were fitted to the new ground for Glimmer's original orb challenge.");
        }
        // Whose game could have come along and did not (Bounsa's lizards, Bruno's lamps) goes with it as the others do.
        void NoGame(int giver)
        {
            if (old is null || sameGround || !games.Contains(giver) || takenOut.Contains(giver)) return;
            moved.RemoveAll(m => m.Item1 == giver); turned.RemoveAll(t => t.Item1 == giver); people.RemoveAll(o => o.Index == giver);
            PutAway(data.Objects[giver]); away++;
        }
        if (level.TemplateIndex == Spyro2GlimmerHunt.Level && ground.GlimmerHunt is null) NoGame(Spyro2GlimmerHunt.Guide);
        // The end of the level: the way out in the last room, seen from the last stretch of the way, and beside it whoever
        // stood by it on the old ground (he thanks Spyro and gives the talisman).
        Spyro2Object? wayOut = level.IsHomeworld || !keep ? null : data.Objects.FirstOrDefault(o => o.Class == Spyro2RewardGround.ExitClass && !o.Removed);
        Vector3f? exitAt = null; int exitHeading = wayOut?.Heading ?? 0;
        if (wayOut is not null)
        {
            var closer = people.Where(o => Spyro2OldGround.Beside(o.Position, wayOut.Position, 820)).MinBy(o => Spyro2TerrainWriter.Distance2(o.Position, wayOut.Position));
            if (sameGround && sites.Stands(wayOut.Position, 0)) { exitAt = wayOut.Position; kept++; sites.Take(wayOut.Position, 200); }
            else
            {
                Vector3f to;
                if (sites.Survey.FindFinish(sites.Taken) is { } end)
                {
                    to = end.Gate;
                    exitHeading = Spyro2Scatter.Facing(to, end.Approach);
                    sites.Take(to, 230);
                    if (closer is not null)
                    {
                        Put(closer, end.Speaker, sites.Looks(end.Speaker, end.Guard));
                        sites.Take(end.Speaker, 200);
                        people.Remove(closer); closer = null;
                    }
                    notes.Add("The way out stands in the last room, seen from the last stretch of the way.");
                }
                else
                {
                    to = LateExit(newFloor, sites.Survey.Walk, wayOut.Position, name);
                    exitHeading = Spyro2Scatter.Facing(to, sites.Survey.Arrival(to));
                    sites.Take(to, 100);
                    notes.Add("The exit was placed on a clear floor connected to Spyro's start.");
                }
                exitAt = to;
                moved.Add((wayOut.Index, to)); used.Add(to); turned.Add((wayOut.Index, exitHeading & 0xFF));
            }
            if (closer is not null && sites.Closer(exitAt.Value) is { } beside) { Put(closer, beside.At, beside.Heading); people.Remove(closer); }
        }
        if (old is not null)
        {
            // Whoever stood before Spyro at the start of the old ground greets him on this one.
            if (!level.IsHomeworld && people.Where(o => old.AtStart(o.Position)).MinBy(o => Spyro2TerrainWriter.Distance2(o.Position, data.Start)) is { } greeter)
            {
                double angle = Math.Atan2(greeter.Position.Y - data.Start.Y, greeter.Position.X - data.Start.X) - data.StartHeading / 128.0 * Math.PI;
                float distance = MathF.Sqrt((greeter.Position.X - data.Start.X) * (greeter.Position.X - data.Start.X) + (greeter.Position.Y - data.Start.Y) * (greeter.Position.Y - data.Start.Y));
                if (sites.Greeter(Math.IEEERemainder(angle, 2 * Math.PI), distance, p => Spyro2TalkGround.Facing(newFloor, p, 0) is not null && Walks(greeter, p)) is { } spot) { Put(greeter, spot.At, spot.Heading); people.Remove(greeter); }
            }
            foreach (var o in banners)
            {
                bool byStart = Spyro2OldGround.Beside(o.Position, data.Start, 660), byExit = wayOut is not null && exitAt is not null && Spyro2OldGround.Beside(o.Position, wayOut.Position, 860);
                var (anchor, way, from, oldWay) = byStart ? (startAt with { Z = startFloor.Z }, heading, data.Start, data.StartHeading) : (exitAt ?? startAt, exitHeading, wayOut?.Position ?? data.Start, wayOut?.Heading ?? 0);
                double angle = Math.Atan2(o.Position.Y - from.Y, o.Position.X - from.X) - oldWay / 128.0 * Math.PI;
                float distance = MathF.Sqrt((o.Position.X - from.X) * (o.Position.X - from.X) + (o.Position.Y - from.Y) * (o.Position.Y - from.Y));
                if ((byStart || byExit) && sites.Flank(anchor, way, Math.IEEERemainder(angle, 2 * Math.PI), Math.Min(distance, 420)) is { } at) Put(o, at, o.Heading + way - oldWay);
                else { PutAway(o); away++; }
            }
            Func<Vector3f, bool>? clear = level.IsHomeworld ? p => Spyro2Homeworlds.ClearOfArrivals(p, startAt, ground.Returns) : null;
            void Settle(List<Spyro2Object> things, Spyro2NewPlaces.For what, float room)
            {
                foreach (var o in things.OrderBy(o => old.Along(o.Position)).ThenBy(o => o.Index))
                    if (sites.Along(old.Along(o.Position), what, room, o.Index, what == Spyro2NewPlaces.For.Person ? p => clear?.Invoke(p) != false && Walks(o, p) : null) is { } at)
                        Put(o, at, what is Spyro2NewPlaces.For.Person or Spyro2NewPlaces.For.Fairy ? sites.Looks(at) : null);
                    else PutAway(o);
            }
            Settle(people, Spyro2NewPlaces.For.Person, 260);
            Settle(fairies, Spyro2NewPlaces.For.Fairy, 220);
            Settle(finds, Spyro2NewPlaces.For.Find, 170);
            foreach (var o in enemies)
                if (sites.Along(old.Along(o.Position), Spyro2NewPlaces.For.Thing, 150, o.Index, q => Spyro2Scatter.ArrivalConflict(startAt, [o with { Position = q }]) is null) is { } post) Put(o, post);
                else PutAway(o);
        }
        if (away > 0) notes.Add($"{away} pieces of {name}'s old scenery (lamps, banners, doors, buttons, parts of tasks that needed the old ground) were put away with it.");
        if (dry > 0) notes.Add($"{dry} fish, sea plants and other things of the water were put away: the new ground has no deep water for them.");
        if (level.TemplateIndex == Spyro2LampChase.Level && options.Objects == Spyro2ObjectsOnNewGround.KeepStanding &&
            Spyro2LampChase.Fit(data, entry, Spyro2ScatterFloor.From(collision, kinds.Kinds), startAt, moved, takenOut) is { } lamps)
        {
            int replaced = moved.RemoveAll(m => lamps.Includes(m.Item1));
            turned.RemoveAll(t => lamps.Includes(t.Item1));
            kept -= 1 + lamps.Thieves.Length - replaced;
            moved.Add((Spyro2LampChase.Bruno, lamps.Bruno));
            moved.AddRange(lamps.Thieves.Select(t => (t.Index, t.At)));
            ground.LampHunt = lamps;
            notes.Add("Help Bruno recover all three brass lamps. Each thief has a route on the new ground.");
        }
        else if (level.TemplateIndex == Spyro2LampChase.Level) NoGame(Spyro2LampChase.Bruno);
        int placed = moved.Count(m => !takenOut.Contains(m.Item1));
        if (placed > 0) notes.Add($"{placed} objects that no longer stood on ground (gems, what holds them, creatures, people) were moved onto the nearest open floor of the new ground, so {name} keeps its gems.");
        if (movingClasses.Count > 0 && data.Objects.Any(o => movingClasses.Contains(o.Class)))
            notes.Add($"{name}'s objects that move pieces of its old ground (lifts, bridges) were taken out.");
        notes.Add(level.IsHomeworld
            ? doors.Count > 0 ? $"Spyro comes back out of each of {name}'s levels in front of its doorway, and a saved game starts by the doorway it was saved by (Create BIN writes those places into the game)."
            : $"{name}'s doorways were part of its old ground (each doorway's floor tells the game where it leads); the new ground has none, so its levels are not reached from it."
            : $"Spyro leaves {name} as he leaves the original level: its exit and the level's own end come with the objects that stay.");

        var report = new Spyro2TerrainCompileReport
        {
            Level = name, SceneFaces = scene.Surfaces.Count, Faces = total, Sectors = groups.Count, FarFaces = farFaces, Triangles = collision.Count,
            TreeNodes = nodes, Textures = textures.Report(materialTexture), ObjectsKept = kept, ObjectsMoved = placed, ObjectsTakenOut = takenOut.Count,
            MemoryGrowth = growth, MemoryRoom = memoryRoom ?? 0, Notes = [.. notes.Distinct()], Liquids = liquids, Roles = textures.RoleFaces(materialTexture), HoleSpots = holes.Spots,
        };
        if (memoryRoom is { } room && growth > room - Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{name} has no memory for this ground: it needs {growth:N0} bytes more than {Spyro2LookWriter.Possessive(name)} own and the level leaves {Math.Max(0, room - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Use a smaller or simpler level.");
        return new(ground, startAt, heading, takenOut, moved, report) { Turned = turned };
    }

    /// <summary>Keep a reachable exit, or stand it in the last room (<see cref="Spyro2ScatterSurvey.FindFinish"/>), or in a dry
    /// clearing toward the end of the walk.</summary>
    internal static Vector3f FitExitPosition(Spyro2ScatterFloor floor, Vector3f start, Vector3f at, string name)
    {
        var walk = floor.Walk(start, requireReturn: true);
        if (floor.Under(at, 24, 40) is { } old && walk.ContainsKey(old) && floor.IsPlain(old) && floor.Openness(old, 1) >= 1) return at;
        return floor.Survey(start, requireReturn: true).FindFinish([]) is { } end ? end.Gate : LateExit(floor, walk, at, name);
    }

    /// <summary>A dry clearing toward the end of the walk for a level's way out, where no room has a stage for it.</summary>
    private static Vector3f LateExit(Spyro2ScatterFloor floor, IReadOnlyDictionary<Spyro2ScatterFloor.Place, int> walk, Vector3f at, string name)
    {
        // End the route on a late, open floor near the old exit. The wider site gives room for the arch and
        // the approach. Narrow levels can use a smaller clearing as long as it has floor on each side.
        int far = walk.Values.DefaultIfEmpty().Max();
        var candidates = walk.Keys.Where(p => floor.IsPlain(p) && floor.IsLevel(p))
            .Select(p => (Place: p, Position: floor.Point(p), Open: floor.Openness(p, 4)))
            .Where(p => p.Open >= 2)
            .OrderByDescending(p => walk[p.Place] * 5 >= far * 3)
            .ThenByDescending(p => p.Open)
            .ThenBy(p => (p.Position.X - at.X) * (p.Position.X - at.X) + (p.Position.Y - at.Y) * (p.Position.Y - at.Y))
            .ThenBy(p => p.Place.X).ThenBy(p => p.Place.Y).ThenBy(p => p.Place.Layer)
            .Select(p => (Vector3f?)p.Position).FirstOrDefault();
        if (candidates is not { } to)
            throw new InvalidDataException($"{name}'s exit needs a clear floor connected to Spyro's start.");
        return to;
    }

    /// <summary>The level's data entry with its ground replaced (the export's call, before the level's object edits):
    /// the terrain file is rebuilt with the compiled parts and the level's own others; when it outgrows its stored size
    /// it grows by whole sectors and sub-files 2 and 3 move, with the model registrations (entry offsets into sub-file 2).
    /// Refused when the ground was compiled for another level or another version of it, or does not fit the memory.</summary>
    public static Spyro2TerrainWriteResult Write(Spyro2Level level, byte[] entry, Spyro2NewGround ground, int? memoryRoom)
    {
        string name = level.Name;
        if (ground.Level != level.Index) throw new InvalidDataException($"The new ground in {name}'s edits was made for {Spyro2Levels.All[Math.Clamp(ground.Level, 0, Spyro2Levels.Count - 1)].Name}.");
        var subs = Spyro2LevelData.Subfile(entry, name);
        if (subs[1].Size == 0 || subs[2].Size == 0 || subs[3].Size == 0 || subs.Skip(4).Any(s => s.Size != 0) ||
            subs[2].Offset != subs[1].Offset + subs[1].Size || subs[3].Offset != subs[2].Offset + subs[2].Size || subs[3].Offset + subs[3].Size != entry.Length)
            throw new InvalidDataException($"{name}'s level file is not laid out as the game's.");
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var file = Spyro2TerrainFile.Parse(terrain, name);
        byte[] rebuilt = Build(file, ground);
        int growth = Spyro2Memory.Kept(rebuilt) - Spyro2Memory.Kept(terrain);
        if (memoryRoom is { } room && growth > room - Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{name} has no memory for its new ground: it needs {growth:N0} more bytes and the level leaves {Math.Max(0, room - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Use a smaller or simpler level, or fewer other changes.");
        int kept = Spyro2Memory.Kept(rebuilt);
        int size1 = Math.Max(subs[1].Size, (kept + 0x7FF) / 0x800 * 0x800);
        int shift = size1 - subs[1].Size;
        byte[] result = new byte[entry.Length + shift];
        entry.AsSpan(0, subs[1].Offset).CopyTo(result);
        rebuilt.AsSpan(0, Math.Min(rebuilt.Length, size1)).CopyTo(result.AsSpan(subs[1].Offset));
        entry.AsSpan(subs[2].Offset).CopyTo(result.AsSpan(subs[2].Offset + shift));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 1 + 4), size1);
        for (int k = 2; k <= 3; k++) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * k), subs[k].Offset + shift);
        for (int k = 0; k < Spyro2Models.Registrations && shift != 0; k++)
        {
            int at = Spyro2Models.RegistrationOffsets + 4 * k, offset = BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(at));
            if (offset == 0) break;
            if (offset >= subs[2].Offset) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), offset + shift);
        }
        StopSectorAnimations(result, name);
        // The new ground's pictures into the level's half of texture memory (sub-file 0's first 512 KB).
        foreach (var patch in ground.Pictures ?? [])
        {
            if (patch.X < 0 || patch.Y < 0 || patch.Width <= 0 || patch.Height <= 0 || patch.X + patch.Width > 512 || patch.Y + patch.Height > 512 ||
                patch.Data.Length != patch.Width * patch.Height * 2 || subs[0].Size < Spyro2LevelData.VramBytes)
                throw new InvalidDataException($"The new ground in {name}'s edits has a picture outside texture memory.");
            for (int r = 0; r < patch.Height; r++)
                patch.Data.AsSpan(r * patch.Width * 2, patch.Width * 2).CopyTo(result.AsSpan(subs[0].Offset + ((patch.Y + r) * 512 + patch.X) * 2));
        }
        return new(result, growth, 0, 0, 0, 0, 0, 0, 0, 0, true);
    }

    /// <summary>Sub-file 3's blocks 0-6 animate the old ground by its sector and triangle numbers (texture, vertex and
    /// colour animations: the records name a sector at +4 and the game files each record's number in that sector's header,
    /// +0x18-0x1B, then copies frames into its near data, 0x80023314 and 0x80024168; block 6 moves collision triangles,
    /// 0x80023434). On a new ground those numbers name other pieces: Glimmer's animations of its sectors 11, 26 and 76
    /// wrote into the new ground's sectors and the game stopped (seen in the emulator). Each block's count is set to 0, so
    /// the loader turns none of its offsets into pointers and the game animates nothing; the blocks keep their size, so
    /// nothing in the file moves.</summary>
    internal static void StopSectorAnimations(byte[] entry, string name)
    {
        var subs = Spyro2LevelData.Subfile(entry, name);
        int at = subs[3].Offset + Spyro2LevelData.Subfile3HeaderBytes, end = subs[3].Offset + subs[3].Size;
        for (int k = 0; k < 7; k++)
        {
            if (at + 8 > end) throw new InvalidDataException($"{name}'s object file is not laid out as the game's.");
            int length = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at));
            if (length < 8 || length % 4 != 0 || at + length > end) throw new InvalidDataException($"{name}'s object file is not laid out as the game's.");
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(at + 4), 0);
            at += length;
        }
    }

    /// <summary>The terrain file with the compiled parts: the level's textures, the new sectors and drawing tree, block 3
    /// (all sky parts drawn, when the level has the table; else as stored), the level's ground kinds, block 5 with no
    /// animated sectors (its colour word kept), the level's three words, the new collision and everything after it (sky,
    /// sounds) as stored.</summary>
    public static byte[] Build(Spyro2TerrainFile file, Spyro2NewGround ground)
    {
        byte[] kinds = ground.Kinds is { } brought ? KindBlock([.. brought.Select(k => new Spyro2GroundKindRecord(k[0], [.. k.Skip(1)]))])
            : file.KindBlock.Length > 0 ? file.KindBlock : KindBlock(file.Kinds);
        byte[] head = [.. ground.TextureBlock ?? file.TextureBlock, .. Exporting.NativeFaceNeighbours.Numbered(WithoutMovingSectors(ground.Sectors)), .. ground.Drawing, .. ground.SkyParts ?? file.Block3, .. kinds, .. EmptyBlock5(file.Block5), .. file.Words];
        byte[] collision = WithMovingRanges(ground.Collision, file);
        if (ground.Portals is { Count: > 0 })
        {
            // A homeworld's doorway table (after the sky) stays at least as far into the file as the game's own: walking into
            // a doorway the game draws the destination's sky from that table while the level loads over the homeworld from
            // the bottom of memory up (Year of the Dragon stopped in its drawing code with a smaller ground, seen in the
            // emulator). The collision block takes the difference at its end (its length word says so; nothing points there).
            int own = file.Build().Length - file.Rest.Length;
            if (head.Length + collision.Length < own)
            {
                int pad = (own - head.Length - collision.Length + 3) & ~3;
                collision = [.. collision, .. new byte[pad]];
                BinaryPrimitives.WriteInt32LittleEndian(collision, collision.Length);
            }
        }
        return [.. head, .. collision, .. Spyro2Homeworlds.RestFor(file.Rest, ground.Portals)];
    }

    /// <summary>The new ground's collision with an empty list of moving triangles ([count 0][x][y][z]: none move) when the
    /// level's own collision has one (Aquaria Towers, Breeze Harbor, Shady Oasis, Ripto's Arena). Their machinery moves
    /// its triangles through that list (0x8004BE20 reads the collision's +0x24, whatever it holds): without one it read the
    /// collision's own header as the list and the game stopped as Breeze Harbor started (an overflow at 0x8004BF28, seen
    /// in the emulator, 2026-11-22). The same collision otherwise.</summary>
    public static byte[] WithMovingRanges(byte[] collision, Spyro2TerrainFile file)
    {
        if (file.Collision.Ranges is null || collision.Length < Spyro2Collision.HeaderBytes || BinaryPrimitives.ReadInt32LittleEndian(collision.AsSpan(36)) != 0) return collision;
        var c = Spyro2Collision.Read(collision, 0, "The new ground");
        c.Ranges = new byte[16];
        return c.Build();
    }

    /// <summary>A new ground's sector block with an empty header (no sectors moved by the level's machinery, see
    /// <see cref="Compile(Spyro2Level, byte[], SceneDocument, Spyro2TerrainCompileOptions?, int?, IReadOnlySet{int}?)"/>):
    /// grounds compiled before 2026-11-22 kept Aquaria Towers' and Breeze Harbor's lists, which name the old ground's
    /// sectors. The same block when its header is already empty.</summary>
    public static byte[] WithoutMovingSectors(byte[] block)
    {
        static int I(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
        if (block.Length < 12 || I(block, 4) == 4) return block;
        int header = I(block, 4);
        if (header < 4 || header % 4 != 0 || 4 + header + 4 > block.Length) throw new InvalidDataException("A new ground's sectors are not laid out as the game's.");
        int count = I(block, 4 + header), cut = header - 4, first = 4 + header + 4 + 4 * count;
        if (count < 0 || first > block.Length) throw new InvalidDataException("A new ground's sectors are not laid out as the game's.");
        byte[] r = new byte[block.Length - cut];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8), count);
        for (int k = 0; k < count; k++) BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(12 + 4 * k), I(block, 4 + header + 4 + 4 * k) - cut);
        block.AsSpan(first).CopyTo(r.AsSpan(12 + 4 * count));
        return r;
    }

    /// <summary>How far beside the ground objects taken out are parked (four cells of the object grid), and how far from the
    /// grid's border at least.</summary>
    internal const float ParkBeside = 2048, ParkInside = 1280;
    /// <summary>Two things farther apart than this both across and along (131,072 world units) break the game's own direction
    /// routine: its division runs over, it reads beyond its table and the game stops (a bus error).</summary>
    internal const float DirectionReach = 8192;

    /// <summary>Where objects taken out are parked (the writer drops them far under the ground), given the box the level's things
    /// stand in. Their code runs on, and three things of the game bound the place:
    /// <list type="bullet">
    /// <item>it turns towards Spyro (Hurricos's lightning orbs): beside the middle of a side of the ground, never off a corner,
    /// so that along one axis at least it is within <see cref="DirectionReach"/> of him wherever he stands;</item>
    /// <item>it looks for its neighbours in the object grid's cells (512 editor units) about it (Aquaria Towers' submarine):
    /// well inside the grid, for beyond its last row and column the search never ends;</item>
    /// <item>one brought back to life is filed twice in its cell, whose list then loops: not near the ground, where that cell
    /// would be searched for Spyro.</item>
    /// </list></summary>
    internal static Vector3f Park(Vector3f lo, Vector3f hi)
    {
        const float last = 16384 - ParkInside;
        float x = Math.Clamp((lo.X + hi.X) / 2, ParkInside, last), y = Math.Clamp((lo.Y + hi.Y) / 2, ParkInside, last);
        // Each side: the place, how far it is from the ground, and how far from the ground's farthest corner.
        var sides = new[] { (X: lo.X - ParkBeside, Y: y), (X: hi.X + ParkBeside, Y: y), (X: x, Y: lo.Y - ParkBeside), (X: x, Y: hi.Y + ParkBeside) }
            .Select(p => (X: Math.Clamp(p.X, ParkInside, last), Y: Math.Clamp(p.Y, ParkInside, last)))
            .Select(p => (p.X, p.Y, Gap: Math.Max(Math.Max(lo.X - p.X, p.X - hi.X), Math.Max(lo.Y - p.Y, p.Y - hi.Y)),
                Far: MathF.Sqrt(MathF.Pow(Math.Max(p.X - lo.X, hi.X - p.X), 2) + MathF.Pow(Math.Max(p.Y - lo.Y, hi.Y - p.Y), 2)))).ToList();
        var best = sides.OrderByDescending(s => Math.Min(s.Gap, ParkBeside)).ThenBy(s => s.Far).First();
        return new(MathF.Round(best.X), MathF.Round(best.Y), 0);
    }

    /// <summary>The box of the places a level's things stand at (those far under the ground left out).</summary>
    internal static (Vector3f Lo, Vector3f Hi) Box(IEnumerable<Vector3f> places)
    {
        float lx = float.MaxValue, ly = float.MaxValue, hx = float.MinValue, hy = float.MinValue;
        foreach (var p in places)
        {
            if (p.Z < -1000) continue;
            lx = Math.Min(lx, p.X); ly = Math.Min(ly, p.Y); hx = Math.Max(hx, p.X); hy = Math.Max(hy, p.Y);
        }
        return lx > hx ? (new(8192, 8192, 0), new(8192, 8192, 0)) : (new(lx, ly, 0), new(hx, hy, 0));
    }

    /// <summary>Block 5 with no animated sectors: [length 0x1C][0x10][0x14][count 0][the level's colour word][0][0] (the two
    /// offsets lead to the two further lists' counts, 0), as Glimmer's.</summary>
    internal static byte[] EmptyBlock5(byte[] block5)
    {
        byte[] r = new byte[0x1C];
        BinaryPrimitives.WriteInt32LittleEndian(r, 0x1C);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), 0x10);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8), 0x14);
        if (block5.Length >= 20) block5.AsSpan(16, 4).CopyTo(r.AsSpan(16));
        return r;
    }

    /// <summary>Block 3 drawing all 64 sky parts from everywhere: one root node with no children.</summary>
    internal static byte[] AllSkyParts()
    {
        List<byte> node = [0, 0, 0xFF, .. Enumerable.Range(0, 64).Select(i => (byte)i)];
        node[0] = (byte)node.Count;
        byte[] r = new byte[4 + ((node.Count + 3) & ~3)];
        node.CopyTo(r, 4);
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        return r;
    }

    internal static byte[] KindBlock(IReadOnlyList<Spyro2GroundKindRecord> kinds)
    {
        var records = kinds.Select(k => k.Bytes()).ToList();
        byte[] r = new byte[8 + 4 * kinds.Count + records.Sum(x => x.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), kinds.Count);
        int at = 8 + 4 * kinds.Count;
        for (int i = 0; i < records.Count; i++) { BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8 + 4 * i), at - 4); records[i].CopyTo(r, at); at += records[i].Length; }
        return r;
    }

    internal static byte[] SectorBlock(byte[] header, List<byte[]> sectors)
    {
        int first = 4 + header.Length + 4 + 4 * sectors.Count;
        byte[] r = new byte[first + sectors.Sum(s => s.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        header.CopyTo(r, 4);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4 + header.Length), sectors.Count);
        int at = first;
        for (int s = 0; s < sectors.Count; s++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4 + header.Length + 4 + 4 * s), at - 4);
            sectors[s].CopyTo(r, at); at += sectors[s].Length;
        }
        return r;
    }

    // ---- faces ----

    /// <summary>The other games can substitute different textures when fitting a scene
    /// to their texture pages. Sample the largest playable ground texture after that
    /// substitution, using the same vertex lighting as the distant mesh.</summary>
    internal static ColorRgba? FloorTint(SceneDocument scene, Dictionary<Face, int> assigned, TextureMatch textures)
    {
        if (scene.Design is not { Count: > 0 } || scene.SkyBelow is not { } fallback) return null;
        var floors = new Dictionary<int, (double Weight, double R, double G, double B)>();
        foreach (var (face, texture) in assigned)
        {
            if (face.NoCollision || face.Kind != null || face.Role != 0 ||
                face.Job is not (SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.NaturalGround or
                    SurfaceRole.Dirt or SurfaceRole.Sand or SurfaceRole.Paving or SurfaceRole.Path)) continue;
            var p = face.Points;
            double area = 0;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length];
                area += (double)a.X * b.Y - (double)a.Y * b.X;
            }
            area = Math.Abs(area);
            if (area <= 0) continue;
            var f = floors.GetValueOrDefault(texture);
            floors[texture] = (f.Weight + area, f.R + area * face.Near.Average(c => c.R),
                f.G + area * face.Near.Average(c => c.G), f.B + area * face.Near.Average(c => c.B));
        }
        return floors.Count == 0 ? fallback : Lit(floors, textures);
    }

    /// <summary>The open water's colour (<see cref="SceneDocument.SeaBelow"/>) in the texture this level draws it with.</summary>
    internal static ColorRgba? SeaTint(SceneDocument scene, Dictionary<Face, int> assigned, TextureMatch textures)
    {
        if (scene.SeaBelow is not { } fallback) return null;
        var sea = new Dictionary<int, (double Weight, double R, double G, double B)>();
        foreach (var (face, texture) in assigned)
        {
            if (!FarSea.IsOpen(face.NoCollision, face.Kind, face.Job, null, face.Points)) continue;
            double area = SceneryCutter.Area(face.Points); var f = sea.GetValueOrDefault(texture);
            sea[texture] = (f.Weight + area, f.R + area * face.Near.Average(c => c.R), f.G + area * face.Near.Average(c => c.G), f.B + area * face.Near.Average(c => c.B));
        }
        return sea.Count == 0 ? fallback : Lit(sea, textures);
    }

    /// <summary>The average colour of the texture that covers the most, as its faces are lit.</summary>
    private static ColorRgba Lit(Dictionary<int, (double Weight, double R, double G, double B)> covered, TextureMatch textures)
    {
        var (id, lit) = covered.OrderByDescending(row => row.Value.Weight).ThenBy(row => row.Key).First();
        var tex = textures.Average(id);
        byte Channel(float mean, double light) => (byte)Math.Clamp(Math.Round(mean * light / (128 * lit.Weight)), 0, 255);
        return new ColorRgba(Channel(tex.R, lit.R), Channel(tex.G, lit.G), Channel(tex.B, lit.B));
    }

    /// <summary>A scene face in the game's steps: corners (3 or 4, perimeter order; x and y whole units, z in 2-unit steps),
    /// its near and far corner colours, texture, ground and sides.</summary>
    internal sealed record Face(int Index, Vector3f[] Points, ColorRgba[] Near, ColorRgba[] Far, AuthoredMaterial? Material, ColorRgba Color,
        AuthoredSurfaceKind? Kind, bool TwoSided, bool FrontReversed, bool NoCollision, int? Sector)
    {
        public Vector3f Centre => new(Points.Average(p => p.X), Points.Average(p => p.Y), Points.Average(p => p.Z));
        public Vector3f Normal
        {
            get
            {
                var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(Points[1], Points[0]), Spyro2TerrainWriter.Sub(Points[2], Points[0]));
                if (Points.Length == 4) { var m = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(Points[2], Points[0]), Spyro2TerrainWriter.Sub(Points[3], Points[0])); n = new(n.X + m.X, n.Y + m.Y, n.Z + m.Z); }
                float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
                return l > 0 ? new(n.X / l, n.Y / l, n.Z / l) : default;
            }
        }
        /// <summary>A random level's face: its texture's job and whether it is a natural landform's
        /// (<see cref="AuthoredSurface.Job"/>; null: none known).</summary>
        public SurfaceRole? Job { get; init; }
        public bool NaturalJob { get; init; }
        /// <summary><see cref="AuthoredSurface.Order"/>.</summary>
        public int Order { get; init; }
        /// <summary>Whether the scene gave the face far colours of its own (a game's own ground); else they come from its
        /// texture (<see cref="EncodeSector"/>).</summary>
        public bool FarChosen { get; init; }
        /// <summary>floor, wall or ceiling, as the face shows itself.</summary>
        public int Role { get { float z = FrontReversed ? -Normal.Z : Normal.Z; return z > 0.6f ? 0 : z < -0.6f ? 2 : 1; } }
    }

    internal static List<Face> Faces(SceneDocument scene, string name, List<string> notes)
    {
        List<Face> faces = [];
        int dropped = 0;
        foreach (var (s, i) in scene.Surfaces.Select((s, i) => (s, i)))
        {
            if (s.Vertices is not { Length: 3 or 4 }) { dropped++; continue; }
            var p = s.Vertices.Select(Snap).ToArray();
            foreach (var q in p)
                if (q.X < 0 || q.Y < 0 || q.Z < 0 || q.X > WorldMax || q.Y > WorldMax || q.Z > WorldMax)
                    throw new InvalidDataException($"The ground for {name} reaches outside the game's space: Spyro 2 keeps ground from 0 to {WorldMax:N0} units across and in height (a corner is at {q.X:0}, {q.Y:0}, {q.Z:0}).");
            // Corners that fell together leave a triangle or nothing.
            List<int> keep = [];
            for (int k = 0; k < p.Length; k++) if (keep.Count == 0 || p[keep[^1]] != p[k]) keep.Add(k);
            if (keep.Count > 1 && p[keep[0]] == p[keep[^1]]) keep.RemoveAt(keep.Count - 1);
            if (keep.Count < 3) { dropped++; continue; }
            var pts = keep.Select(k => p[k]).ToArray();
            var near = keep.Select(k => s.NearColors is { } n && k < n.Length ? n[k] : s.Color).ToArray();
            var far = keep.Select(k => s.FarColors is { } f && k < f.Length ? f[k] : near[keep.IndexOf(k)]).ToArray();
            var face = new Face(i, pts, near, far, s.Material, s.Color, s.Kind, s.TwoSided, s.FrontReversed, s.NoCollision, s.Sector) { Job = s.Job, NaturalJob = s.NaturalJob, Order = s.Order & 7, FarChosen = !far.SequenceEqual(near) };
            if (face.Normal == default) { dropped++; continue; }
            faces.Add(face);
        }
        if (dropped > 0) notes.Add($"{dropped} faces too small for the game's steps (2 units) were left out.");
        return faces;
    }

    internal static Vector3f Snap(Vector3f v) => new(MathF.Round(v.X), MathF.Round(v.Y), 2 * MathF.Round(v.Z / 2));

    // ---- sectors ----

    /// <summary>Faces grouped into pieces the game can store: by the scene's own sector numbers when it has them, cut
    /// further (along the longer side, at the middle face) while a piece breaks a limit.</summary>
    internal static List<List<Face>> Sectors(List<Face> faces)
    {
        List<List<Face>> start = faces.Any(f => f.Sector is not null)
            ? [.. faces.GroupBy(f => f.Sector ?? -1).OrderBy(g => g.Key).Select(g => g.ToList())]
            : [faces];
        List<List<Face>> done = [];
        var work = new Stack<List<Face>>(Enumerable.Reverse(start));
        while (work.Count > 0)
        {
            var g = work.Pop();
            if (Fits(g)) { done.Add(g); continue; }
            if (g.Count == 1) throw new InvalidDataException("A face of the ground is too large for one of the game's pieces of ground (2,047 units across).");
            var c = g.Select(f => f.Centre).ToList();
            float sx = c.Max(p => p.X) - c.Min(p => p.X), sy = c.Max(p => p.Y) - c.Min(p => p.Y), sz = c.Max(p => p.Z) - c.Min(p => p.Z);
            Func<Face, float> key = sx >= sy && sx >= sz ? f => f.Centre.X : sy >= sz ? f => f.Centre.Y : f => f.Centre.Z;
            var sorted = g.OrderBy(key).ThenBy(f => f.Index).ToList();
            int half = sorted.Count / 2;
            work.Push(sorted.Skip(half).ToList());
            work.Push(sorted.Take(half).ToList());
        }
        return done;
    }

    private static bool Fits(List<Face> g)
    {
        if (g.Count > MaxFaces) return false;
        var points = g.SelectMany(f => f.Points).Distinct().ToList();
        if (points.Count > MaxCorners) return false;
        float minX = points.Min(p => p.X), minY = points.Min(p => p.Y), minZ = points.Min(p => p.Z);
        if (points.Max(p => p.X) - minX > MaxSpan || points.Max(p => p.Y) - minY > MaxSpan || points.Max(p => p.Z) - minZ > MaxRise) return false;
        // (Far colours nobody chose come from the face's texture, EncodeSector: one slot for each colour on each texture.)
        if (g.SelectMany(f => f.Near.Zip(f.Far, (n, a) => (n, f.FarChosen ? a : default, f.FarChosen ? null : f.Material))).Distinct().Count() > 255) return false;
        var (_, radius) = Sphere(points);
        return radius <= MaxRadius;
    }

    private static (Vector3f Centre, int Radius) Sphere(List<Vector3f> points)
    {
        var c = new Vector3f(MathF.Round((points.Min(p => p.X) + points.Max(p => p.X)) / 2), MathF.Round((points.Min(p => p.Y) + points.Max(p => p.Y)) / 2), MathF.Round((points.Min(p => p.Z) + points.Max(p => p.Z)) / 2));
        int r = (int)MathF.Ceiling(points.Max(p => MathF.Sqrt(Spyro2TerrainWriter.Distance2(p, c))));
        return (c, r);
    }

    /// <summary>What a sector's distant mesh is made from: its corners, their distant colours (per corner, the texture's average
    /// times the face colour, averaged over the faces meeting there) and its faces, turned as the game sees them from afar.</summary>
    private static (List<Vector3f> Points, (float R, float G, float B)[] Colours, List<(int[] Corners, bool Triangle)> Faces) Distant(List<Face> g, Dictionary<Face, int> textureOf, TextureMatch textures)
    {
        var points = g.SelectMany(f => f.Points).Distinct().ToList();
        var index = points.Select((p, i) => (p, i)).ToDictionary(x => x.p, x => x.i);
        var sum = new (float R, float G, float B, int N)[points.Count];
        List<(int[] Corners, bool Triangle)> faces = [];
        foreach (var f in g)
        {
            int[] v = [.. f.Points.Select(p => index[p])];
            var avg = textures.Average(textureOf[f]);
            for (int k = 0; k < v.Length; k++)
            {
                var col = f.Near[k];
                var s = sum[v[k]];
                sum[v[k]] = (s.R + avg.R * col.R / 128f, s.G + avg.G * col.G / 128f, s.B + avg.B * col.B / 128f, s.N + 1);
            }
            // Distant faces have no near face direction bit. Keep corner zero and the quad
            // diagonal fixed while matching the front used by close detail and collision.
            if (f.FrontReversed) Array.Reverse(v, 1, v.Length - 1);
            faces.Add((v, v.Length == 3));
        }
        return (points, [.. sum.Select(s => s.N == 0 ? (R: 0f, G: 0f, B: 0f) : (R: s.R / s.N, G: s.G / s.N, B: s.B / s.N))], faces);
    }

    /// <summary>For each sector its distant mesh, made simpler together with the others so that they still meet
    /// (<see cref="Exporting.DistantGround"/>), with no more faces and words in all than each alone on its grid would leave; null for one
    /// that stays as it is, or that can only be made small enough alone.</summary>
    internal static Exporting.DistantGround.Copy?[] Together(List<List<Face>> groups, Dictionary<Face, int> textureOf, TextureMatch textures)
    {
        if (Exporting.DistantGround.Off) return new Exporting.DistantGround.Copy?[groups.Count];
        List<Exporting.DistantGround.Part> parts = []; int most = 0, words = 0;
        foreach (var g in groups)
        {
            var (points, colours, faces) = Distant(g, textureOf, textures);
            int drawn = faces.Select(f => string.Join(",", f.Corners.Order())).Distinct().Count();
            parts.Add(new(points, colours, [.. faces.Select(f => f.Corners)], points.Count > MaxCorners || 2 * points.Count + 2 * drawn > MaxFarWords));
            var grid = FarMesh(points, colours, faces); most += grid.Faces.Count; words += Exporting.DistantGround.Words(grid.Points.Count, grid.Faces.Count);
        }
        return [.. Exporting.DistantGround.Merge(parts, MaxCorners, MaxFarWords, null, most, words).Select(m => m.Copy)];
    }

    /// <summary>One sector's bytes (header, far mesh, near mesh) and its sphere for the drawing tree. <paramref name="afar"/>: its
    /// distant mesh, where it was made with the others (<see cref="Together"/>).</summary>
    internal static (byte[] Bytes, Spyro2Visibility.Sector Sphere) EncodeSector(List<Face> g, Dictionary<Face, int> textureOf, TextureMatch textures, int cache, string name, Exporting.DistantGround.Copy? afar = null)
    {
        var points = g.SelectMany(f => f.Points).Distinct().ToList();
        var index = points.Select((p, i) => (p, i)).ToDictionary(x => x.p, x => x.i);
        int ox = (int)points.Min(p => p.X), oy = (int)points.Min(p => p.Y), oz = (int)points.Min(p => p.Z);
        uint Pack(Vector3f p) => (uint)(((int)p.X - ox) << 21 | ((int)p.Y - oy) << 10 | ((int)p.Z - oz) / 2);
        var (centre, radius) = Sphere(points);

        // Near colour slots: (near, far) pairs.
        var slots = new List<(ColorRgba Near, ColorRgba Far)>();
        var slotOf = new Dictionary<(ColorRgba, ColorRgba), int>();
        int Slot(ColorRgba n, ColorRgba f) { if (!slotOf.TryGetValue((n, f), out int s)) { s = slots.Count; slots.Add((n, f)); slotOf[(n, f)] = s; } return s; }

        List<byte[]> near = [];
        foreach (var f in g)
        {
            int[] v = [.. f.Points.Select(p => index[p])];
            var avg = textures.Average(textureOf[f]);
            // The far colours are what the game draws the textured face in where its near ground ends: by then the texture has
            // faded to plain grey, so the colour is the texture's own times the light, as in the games' levels (median far /
            // near colour beside texture / 128, seven levels of both games, 2026-12-21: 0.41 beside 0.45, 0.76 beside 0.77, 1.17 beside 1.28).
            // With the light alone, dark ground paled and bright ground dulled a few steps away.
            static byte Mix(float texture, byte shade) => (byte)Math.Clamp(MathF.Round(texture * shade / 128f), 0, 255);
            int[] c = [.. f.Near.Zip(f.Far).Select(x => Slot(x.First, f.FarChosen ? x.Second : new ColorRgba(Mix(avg.R, x.First.R), Mix(avg.G, x.First.G), Mix(avg.B, x.First.B), x.First.A)))];
            byte[] face = new byte[16];
            if (v.Length == 3) { face[0] = (byte)v[0]; face[1] = (byte)v[0]; face[2] = (byte)v[1]; face[3] = (byte)v[2]; face[4] = (byte)c[0]; face[5] = (byte)c[0]; face[6] = (byte)c[1]; face[7] = (byte)c[2]; }
            else for (int k = 0; k < 4; k++) { face[k] = (byte)v[k]; face[4 + k] = (byte)c[k]; }
            int texture = textureOf[f];
            face[12] = (byte)(texture | (f.Order & 1) << 7);
            face[13] = (byte)(f.Order >> 1 | (f.FrontReversed ? 0x04 : 0) | (f.TwoSided ? 0x08 : 0));
            near.Add(face);
        }
        // Far mesh: the near faces untextured, one colour per corner, made coarser (corners near each other merged)
        // until it fits the header's byte for the near data's start (far vertices + colours + 2 x faces <= 255 words).
        var (_, farColour, farFaces) = Distant(g, textureOf, textures);
        var (farPoints, farCols, farList) = afar is null ? FarMesh(points, farColour, farFaces) : (afar.Points, afar.Colours, afar.Faces);
        uint[] farVertices = [.. farPoints.Select(Pack)];
        uint[] farColours = [.. farCols.Select(c => Rgb((byte)Math.Clamp(c.R, 0, 255), (byte)Math.Clamp(c.G, 0, 255), (byte)Math.Clamp(c.B, 0, 255)))];
        List<uint> farFaceWords = [];
        foreach (var v in farList)
        {
            // The reader's order: a triangle (a, b, c) is a<<10 | b<<17 | c<<24 | a<<3; a quad's perimeter (a, b, c, d) is
            // a<<10 | c<<17 | d<<24 | b<<3. Colours sit in the same places of the second word (shifted one more).
            int[] slot = v.Length == 3 ? [v[0], v[1], v[2], v[0]] : [v[0], v[2], v[3], v[1]];
            uint pv = (uint)(slot[0] << 10 | slot[1] << 17 | slot[2] << 24 | slot[3] << 3);
            uint pc = (uint)(slot[0] << 11 | slot[1] << 18 | slot[2] << 25 | slot[3] << 4);
            farFaceWords.Add(pv); farFaceWords.Add(pc);
        }
        if (farVertices.Length > MaxCorners || farColours.Length > MaxCorners || farVertices.Length + farColours.Length + farFaceWords.Count > MaxFarWords ||
            near.Count > 255 || points.Count > 255 || slots.Count > 255)
            throw new InvalidOperationException("A piece of ground was not cut small enough.");

        byte[] header = new byte[Spyro2Sector.HeaderBytes];
        void H16(int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at), (ushort)v);
        H16(0, (int)centre.Y); H16(2, (int)centre.X); H16(4, radius); H16(6, (int)centre.Z);
        H16(8, oy); H16(10, ox); H16(12, cache); H16(14, oz);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(0x18), uint.MaxValue);
        var sector = new Spyro2Sector(0, header, farVertices, farColours, [.. farFaceWords], [.. points.Select(Pack)],
            [.. slots.Select(s => Rgb(s.Near.R, s.Near.G, s.Near.B)), .. slots.Select(s => Rgb(s.Far.R, s.Far.G, s.Far.B))], [.. near], []);
        byte[] bytes = new byte[sector.StoredBytes];
        sector.Write(bytes);
        return (bytes, new Spyro2Visibility.Sector(centre, radius, farList.Count, near.Count));
    }

    /// <summary>A sector's distant mesh: its near faces with corners merged on a grid that grows (from none) until the
    /// mesh fits the sector header's far budget: vertices + colours + 2 x faces at most 255 words (the near data's start
    /// is a byte, in words), vertex and colour indices 7 bits. A face whose corners merge into fewer than three goes; a
    /// merged corner stands at its members' middle (whole units, heights in 2-unit steps) with their average colour.</summary>
    public static (List<Vector3f> Points, List<(float R, float G, float B)> Colours, List<int[]> Faces) FarMesh(List<Vector3f> points,
        (float R, float G, float B)[] colours, List<(int[] Corners, bool Triangle)> faces)
    {
        float span = MathF.Max(1, MathF.Max(points.Max(p => p.X) - points.Min(p => p.X), MathF.Max(points.Max(p => p.Y) - points.Min(p => p.Y), points.Max(p => p.Z) - points.Min(p => p.Z))));
        foreach (float divisions in new[] { 0f, 24, 16, 12, 10, 8, 6, 5, 4, 3, 2, 1 })
        {
            float cell = divisions == 0 ? 0 : span / divisions;
            var cluster = new int[points.Count];
            var keys = new Dictionary<(int, int, int), int>();
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                var key = cell == 0 ? (i, 0, 0) : ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell), (int)MathF.Floor(p.Z / cell));
                if (!keys.TryGetValue(key, out int c)) keys[key] = c = keys.Count;
                cluster[i] = c;
            }
            var list = new List<int[]>();
            var seen = new HashSet<string>();
            foreach (var (corners, _) in faces)
            {
                List<int> f = [];
                foreach (int v in corners) { int c = cluster[v]; if (f.Count == 0 || f[^1] != c) f.Add(c); }
                if (f.Count > 1 && f[0] == f[^1]) f.RemoveAt(f.Count - 1);
                if (f.Count < 3 || f.Distinct().Count() != f.Count) continue;
                if (!seen.Add(string.Join(",", f.Order()))) continue;
                list.Add([.. f]);
            }
            var used = list.SelectMany(f => f).Distinct().Order().ToList();
            if (used.Count > MaxCorners || 2 * used.Count + 2 * list.Count > MaxFarWords) continue;
            var renumber = used.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
            var outPoints = new List<Vector3f>(); var outColours = new List<(float, float, float)>();
            foreach (int c in used)
            {
                var members = Enumerable.Range(0, points.Count).Where(i => cluster[i] == c).ToList();
                var m = new Vector3f(MathF.Round(members.Average(i => points[i].X)), MathF.Round(members.Average(i => points[i].Y)), 2 * MathF.Round(members.Average(i => points[i].Z) / 2));
                outPoints.Add(m);
                outColours.Add((members.Average(i => colours[i].R), members.Average(i => colours[i].G), members.Average(i => colours[i].B)));
            }
            return (outPoints, outColours, [.. list.Select(f => f.Select(c => renumber[c]).ToArray())]);
        }
        return ([], [], []);
    }

    private static uint Rgb(byte r, byte g, byte b) => (uint)(r | g << 8 | b << 16);

    // ---- collision ----

    /// <summary>Floors of the compiled collision, to stand Spyro and objects on.</summary>
    internal sealed class Floors
    {
        private readonly Dictionary<(int, int), List<(Vector3f A, Vector3f B, Vector3f C)>> _grid = [];
        private readonly List<Vector3f> _spots = [];
        private const int Cell = 64;
        public void Add(Vector3f a, Vector3f b, Vector3f c)
        {
            var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
            float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
            if (l == 0 || MathF.Abs(n.Z) / l < 0.75f) return;
            for (int x = (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X)) / Cell); x <= (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X)) / Cell); x++)
                for (int y = (int)MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) / Cell); y <= (int)MathF.Floor(MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) / Cell); y++)
                {
                    if (!_grid.TryGetValue((x, y), out var list)) _grid[(x, y)] = list = [];
                    list.Add((a, b, c));
                }
            _spots.Add(new((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3));
        }
        /// <summary>Heights of the floors at (x, y).</summary>
        public IEnumerable<float> Heights(float x, float y)
        {
            if (!_grid.TryGetValue(((int)MathF.Floor(x / Cell), (int)MathF.Floor(y / Cell)), out var list)) yield break;
            foreach (var (a, b, c) in list)
            {
                float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                if (d == 0) continue;
                float u = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / d, v = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / d, w = 1 - u - v;
                if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue;
                yield return u * a.Z + v * b.Z + w * c.Z;
            }
        }
        /// <summary>The highest floor at (x, y) at or below <paramref name="z"/>.</summary>
        public Vector3f? Below(float x, float y, float z)
        {
            float best = float.MinValue;
            foreach (float h in Heights(x, y)) if (h <= z && h > best) best = h;
            return best == float.MinValue ? null : new(x, y, best);
        }
        /// <summary>The floor an object at <paramref name="p"/> stands on (from 64 units below it to 16 above).</summary>
        public Vector3f? Standing(Vector3f p) => Heights(p.X, p.Y).Any(h => h <= p.Z + 16 && h >= p.Z - 64) ? p : null;
        public Vector3f? Nearest(float x, float y) => _spots.Count == 0 ? null : _spots.MinBy(s => (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y));
        /// <summary>A floor spot near (x, y) at least 40 units from the spots already used and from Spyro's start.</summary>
        public Vector3f? Open(float x, float y, List<Vector3f> used, Vector3f start, float clear = 80, IReadOnlyList<Vector3f>? away = null)
        {
            foreach (var s in _spots.OrderBy(s => (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y)).Take(4000))
            {
                if (used.Any(u => Spyro2TerrainWriter.Distance2(u, s) < 40 * 40) || Spyro2TerrainWriter.Distance2(start, s) < clear * clear) continue;
                if (away is not null && away.Any(a => (a.X - s.X) * (a.X - s.X) + (a.Y - s.Y) * (a.Y - s.Y) < clear * clear)) continue;
                // Open: the floor is the highest thing here (no roof right above it).
                if (Heights(s.X, s.Y).Any(h => h > s.Z + 2 && h < s.Z + 200)) continue;
                return new(MathF.Round(s.X), MathF.Round(s.Y), MathF.Round(s.Z));
            }
            return null;
        }
    }

    /// <summary>The collision of the faces (and the scene's extra collision faces), each scene ground through <paramref name="kinds"/>
    /// (the host's kind byte, or <see cref="Spyro2Collision.NoKind"/>, and the water bit). Year of the Dragon's compiler shares it.</summary>
    internal static (Spyro2Collision Collision, Floors Floors) Collision(List<Face> faces, IReadOnlyList<AuthoredCollisionFace>? extra, List<List<Face>> groups, Func<AuthoredSurfaceKind?, (int Kind, bool Water)> kinds, string name, List<string> notes, HurtWater.Plan? holes = null)
    {
        var sectorOf = new Dictionary<Face, int>();
        for (int s = 0; s < groups.Count; s++) foreach (var f in groups[s]) sectorOf[f] = s;
        List<(Vector3f A, Vector3f B, Vector3f C, int Kind, bool Water, int Sector)> tris = [];
        var floors = new Floors();
        int slivers = 0;
        void Add(Vector3f a, Vector3f b, Vector3f c, AuthoredSurfaceKind? kind, bool reversed, bool turned, int sector)
        {
            var (k, water) = kinds(kind);
            // A deadly liquid the level can't sink Spyro in: no collision (HurtWater), nothing to stand on.
            if (k == Hole) return;
            // Sinking and burning ground is no floor to stand Spyro or an object on (a liquid that became plain ground is).
            bool hazard = kind is { Type: 0 } && k != Spyro2Collision.NoKind && !water;
            var (p, q, r) = reversed ? NativeWinding(a, c, b, turned) : NativeWinding(a, b, c);
            foreach (var piece in Spyro2TerrainWriter.Pieces(p, q, r, 0))
            {
                // A sliver (less than MinAltitude units across at its narrowest) has a normal the game's collision code
                // cannot work out: its arithmetic overflows and the game stops (seen in the emulator). Left out.
                if (Altitude(piece.A, piece.B, piece.C) < MinAltitude) { slivers++; continue; }
                tris.Add((piece.A, piece.B, piece.C, k, water, sector));
                if (!hazard) floors.Add(piece.A, piece.B, piece.C);
            }
        }
        foreach (var f in faces)
        {
            if (f.NoCollision) continue;
            var p = f.Points;
            // (A deadly liquid over a floor that would catch Spyro stays plain ground: HurtWater.Holes.)
            var kind = holes is not null && holes.Solid.Contains(f) ? null : f.Kind;
            Add(p[0], p[1], p[2], kind, f.FrontReversed, f.TwoSided && f.FrontReversed, sectorOf[f]);
            if (p.Length == 4) Add(p[0], p[2], p[3], kind, f.FrontReversed, f.TwoSided && f.FrontReversed, sectorOf[f]);
        }
        foreach (var c in extra ?? [])
        {
            var v = c.Vertices.Select(Snap).ToArray();
            if (v.Length is not (3 or 4)) continue;
            var kind = holes is not null && holes.SolidExtra.Contains(c) ? null : c.Kind;
            Add(v[0], v[1], v[2], kind, false, false, Spyro2Collision.NoSector);
            if (v.Length == 4) Add(v[0], v[2], v[3], kind, false, false, Spyro2Collision.NoSector);
        }
        if (slivers > 0) notes.Add($"{slivers} collision pieces thinner than {MinAltitude} units were left out (the game cannot work out how they face).");
        return (Pack([.. tris.Select(t => (t.A, t.B, t.C, t.Kind, t.Water, t.Sector, (uint[]?)null))], name), floors);
    }

    /// <summary>A collision block of triangles (corners in editor units, the kind byte, the water bit, the sector byte;
    /// stored words where a triangle is copied as stored, null: encoded): the kinded ones first, the lookup over them.</summary>
    internal static Spyro2Collision Pack(List<(Vector3f A, Vector3f B, Vector3f C, int Kind, bool Water, int Sector, uint[]? Stored)> tris, string name)
    {
        if (tris.Count > MaxTriangles) throw new InvalidDataException($"The ground for {name} needs {tris.Count:N0} collision triangles; the game holds {MaxTriangles:N0}. Use a smaller or simpler level.");
        if (tris.Count == 0) throw new InvalidDataException($"The ground for {name} has nothing for Spyro to stand on.");
        // Triangles with a ground kind first (the kind bytes cover only them).
        var ordered = tris.Where(t => t.Kind != Spyro2Collision.NoKind).Concat(tris.Where(t => t.Kind == Spyro2Collision.NoKind)).ToList();
        int withKind = tris.Count(t => t.Kind != Spyro2Collision.NoKind);
        uint[] words = new uint[3 * ordered.Count];
        for (int i = 0; i < ordered.Count; i++)
        {
            var t = ordered[i];
            var (x, y, z) = t.Stored is [var sx, var sy, var sz] ? (sx, sy, sz)
                : Spyro2TerrainWriter.Encode(t.A, t.B, t.C, t.Water ? 0x4000u : 0) ?? throw new InvalidOperationException("A collision piece does not fit.");
            words[3 * i] = x; words[3 * i + 1] = y; words[3 * i + 2] = z;
        }
        byte[] kindBytes = [.. ordered.Take(withKind).Select(t => (byte)t.Kind)];
        byte[] sectorBytes = [.. ordered.Select(t => (byte)t.Sector)];
        // The lookup: every 256-unit cell a triangle's box (a unit wider each way, as the release files them) touches,
        // triangles descending; when that is more than the lookup's 16-bit offsets reach, the boxes as they are.
        (byte[] Tree, byte[] Blocks)? Index(int margin)
        {
            var cells = new Dictionary<NativeCollisionCell, List<int>>();
            for (int i = ordered.Count - 1; i >= 0; i--)
            {
                var t = ordered[i];
                var lo = new Vector3f(MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)), MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y)), MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)));
                var hi = new Vector3f(MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)), MathF.Max(t.A.Y, MathF.Max(t.B.Y, t.C.Y)), MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)));
                static int C(float v) => Math.Max(0, (int)MathF.Floor(v) / Spyro2Collision.CellUnits);
                for (int z = C(lo.Z - margin); z <= C(hi.Z + margin); z++)
                    for (int y = C(lo.Y - margin); y <= C(hi.Y + margin); y++)
                        for (int x = C(lo.X - margin); x <= C(hi.X + margin); x++)
                        {
                            var cell = new NativeCollisionCell(x, y, z);
                            if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = [];
                            list.Add(i);
                        }
            }
            try
            {
                var index = NativeCollisionIndexCodec.Create(cells.Select(p => new KeyValuePair<NativeCollisionCell, IReadOnlyList<int>>(p.Key, p.Value)), ordered.Count);
                byte[] t = index.CopyTree(), b = index.CopyBlocks();
                return t.Length > 0xFFFF || b.Length / 2 >= 0xFFFF ? null : (t, b);
            }
            catch (InvalidDataException) { return null; }
        }
        var (tree, blocks) = Index(1) ?? Index(0) ??
            throw new InvalidDataException($"The ground for {name} has more collision than the game's lookup can hold (its lists are found by 16-bit numbers). Use a smaller or simpler level.");
        return new Spyro2Collision(words, kindBytes, sectorBytes, tree, blocks, null);
    }

    /// <summary>A collision triangle's narrowest width: twice its area over its longest side.</summary>
    internal static float Altitude(Vector3f a, Vector3f b, Vector3f c)
    {
        var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
        float longest = MathF.Sqrt(MathF.Max(Spyro2TerrainWriter.Distance2(a, b), MathF.Max(Spyro2TerrainWriter.Distance2(b, c), Spyro2TerrainWriter.Distance2(c, a))));
        return longest == 0 ? 0 : MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n)) / longest;
    }

    /// <summary>A collision triangle's stored corner order (as Spyro the Dragon's, whose collision Spyro 2 shares): floors
    /// clockwise seen from above, a wall reversed from its drawn side (one that leans over it too: NativeAuthoredMesh.LeansOver); the lowest corner first.</summary>
    internal static (Vector3f A, Vector3f B, Vector3f C) NativeWinding(Vector3f a, Vector3f b, Vector3f c, bool turned = false)
    {
        if ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) >= 0 || Exporting.NativeAuthoredMesh.LeansOver(a, b, c, turned)) (b, c) = (c, b);
        return (a, b, c);
    }

    /// <summary>Scene grounds onto the level's own. Liquids (water, lava, ooze: type 0, first parameter 1 deadly, second
    /// the liquid) under <see cref="Spyro2WaterRule.Sink"/> keep Spyro the Dragon's rule: Spyro cannot swim in them. Lava
    /// becomes the level's burning ground, water and ooze its sinking ground. Under <see cref="Spyro2WaterRule.Swim"/>
    /// water that is not deadly becomes swimmable water where the level has it (else as under Sink). Spyro 2 gives Spyro a
    /// ground's moves only in levels made with it: the kinds are the executable's (0x8002AB04), but Spyro's states on
    /// sinking and burning ground (28-30, as swimming's 40-44) are the level's own code (the executable's state switches
    /// call the level's hooks 0x80067078/74/10 for them) and pieces of him. So a deadly liquid (Spyro the Dragon's always
    /// are) costs a life as <see cref="HurtWater"/> says: the level's deadly sinking ground; in a level made with sinking
    /// ground only, that ground's deadly kind added to its list (Spyro sinks and loses a life, as in Mystic Marsh: seen in
    /// Shady Oasis); elsewhere a hole (<see cref="Hole"/>). Other grounds the level lacks become plain ground (or are
    /// refused).</summary>
    private sealed class KindMatch
    {
        private readonly Spyro2TerrainFile _file;
        private readonly bool _plain, _water, _keepDeadly, _sinkAnywhere;
        private readonly Spyro2WaterRule _rule;
        private readonly string _name;
        private readonly List<string> _notes;
        private readonly int _hot, _sink;
        private int _deadly;
        /// <summary>The level's kinds and the deadly sinking ground added after them.</summary>
        public List<Spyro2GroundKindRecord> Kinds { get; }
        public bool Brought => Kinds.Count > _file.Kinds.Count;

        public KindMatch(Spyro2TerrainFile file, bool plain, Spyro2WaterRule rule, string name, List<string> notes, bool keepDeadly = true, bool sinkAnywhere = false)
        {
            _file = file; _plain = plain; _rule = rule; _name = name; _notes = notes; _keepDeadly = keepDeadly; _sinkAnywhere = sinkAnywhere;
            _water = Spyro2TerrainWriter.SwimmableWater(file.Collision) >= Spyro2TerrainWriter.MinWaterArea;
            Kinds = [.. file.Kinds];
            _hot = Kinds.FindIndex(k => k.Type == 1);
            _sink = Kinds.FindIndex(k => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0));
            _deadly = Kinds.FindIndex(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0);
        }

        /// <summary>Spyro 2's deadly sinking ground (Mystic Marsh's: type 0, deadly, water).</summary>
        public static readonly Spyro2GroundKindRecord DeadlySink = new(0, [1, 0]);

        public (int Kind, bool Water) For(AuthoredSurfaceKind? kind)
        {
            // A homeworld's doorway: the homeworld's own kind for that doorway's number (Spyro2Homeworlds).
            if (kind is { Type: 6 })
            {
                int door = _file.Kinds.FindIndex(k => k.Type == 6 && k.Parameters.Count > 0 && k.Parameters[0] == kind.Param2);
                return door >= 0 ? (0xC0 | door, false) : (Spyro2Collision.NoKind, false);
            }
            // Swim water (a random level's lakes): Spyro 2's swimming water where the level has it, else as water.
            if (kind == AuthoredSurfaceKind.SwimWater) kind = AuthoredSurfaceKind.Water;
            // Supercharge ground (a random level's supercharge track): the kind Spyro 2's executable knows as supercharge
            // ground (type 2; on foot it does nothing by itself), added to the list; Create BIN gives the level the code that
            // supercharges a charging Spyro on it (Spyro2Supercharge).
            if (kind == AuthoredSurfaceKind.Supercharge)
            {
                int charge = Kinds.FindIndex(k => k.Type == SuperchargeGround.KindType);
                if (charge < 0 && Kinds.Count < 63) { Kinds.Add(SuperchargeGround.Kind); charge = Kinds.Count - 1; }
                return charge >= 0 ? (0xC0 | charge, false) : (Spyro2Collision.NoKind, false);
            }
            if (kind is null || kind.Type != 0) return (Spyro2Collision.NoKind, false);
            string what = kind.Param2 switch { 0 => "water", 1 => "lava", _ => "ooze" };
            if (_rule == Spyro2WaterRule.Swim && kind.Param2 == 0 && kind.Param1 == 0 && _water) return (Spyro2Collision.NoKind, true);
            if (kind.Param2 == 1 && _hot >= 0) return (0xC0 | _hot, false);
            if (kind.Param1 != 0 && _keepDeadly)
            {
                // A deadly liquid costs a life: the level's deadly sinking ground, added where the level sinks Spyro, and
                // (2026-11-29) where it does not: Create BIN then gives the level Spyro's sinking (Spyro2SinkDeath).
                if (_deadly < 0 && (_sink >= 0 || _sinkAnywhere) && Kinds.Count < 63)
                {
                    Kinds.Add(DeadlySink);
                    _deadly = Kinds.Count - 1;
                    _notes.Add(_sink >= 0
                        ? $"{_name} is given deadly sinking ground (as Mystic Marsh's) for the new ground's deadly liquids: Spyro sinks in them and loses a life, as in Spyro the Dragon."
                        : $"{_name} is given deadly sinking ground (as Mystic Marsh's) for the new ground's deadly liquids, and Create BIN gives it Mystic Marsh's sinking: Spyro goes in, sinks under the surface and loses a life, as he drowns in Spyro the Dragon.");
                }
                return _deadly >= 0 ? (0xC0 | _deadly, false) : (Hole, false);
            }
            int k = kind.Param1 != 0 && _deadly >= 0 ? _deadly : _sink;
            if (k >= 0)
            {
                if (kind.Param1 != 0 && k != _deadly) _notes.Add($"{_name} has no deadly sinking ground (only Mystic Marsh has it), so the new ground's deadly {what} is sinking ground there.");
                return (0xC0 | k, false);
            }
            if (!_plain)
                throw new InvalidDataException($"{_name} has no sinking or burning ground for the new ground's {what} (Spyro 2 sinks or burns Spyro only in levels made with it: sinking ground in Crystal Glacier, Scorch, Shady Oasis and Mystic Marsh; burning ground in Crush's Dungeon, Skelos Badlands, Breeze Harbor, Magma Cone, Fracture Hills, Gulp's Overlook, Canyon Speedway and Ripto's Arena). Choose one of those levels or let it become plain ground.");
            _notes.Add($"{_name} has no sinking{(kind.Param2 == 1 ? " or burning" : "")} ground, so the new ground's {what} is plain ground there (Spyro walks on it).");
            return (Spyro2Collision.NoKind, false);
        }
    }

    // ---- textures ----

    /// <summary>The level's textures as candidates: their average colours (the whole picture), how the level uses each
    /// (floor, wall, ceiling: counts of its own faces by their normal), see-through ones left out.</summary>
    internal sealed class TextureMatch
    {
        private readonly List<(float R, float G, float B)> _average = [];
        private readonly List<int[]> _use;
        private readonly List<bool> _usable = [];
        private readonly int _entry;
        /// <summary>The liquid each texture is by the level's own ground (water, lava, ooze; null: none), brought textures
        /// none; null: not measured (every texture a candidate for any face, as before the liquid rule).</summary>
        private readonly List<SurfaceRole?>? _liquid;
        /// <summary>What each of the level's textures is for in it (<see cref="TextureRoles"/>; brought ones unknown); null:
        /// not known (every texture a candidate for any job, as before the role rule).</summary>
        private readonly List<TextureRole>? _roles;
        /// <summary>The level's own textures (brought ones are numbered after them).</summary>
        public int Own { get; }
        public TextureMatch(Spyro2LevelData data, Spyro2TerrainFile file)
        {
            _entry = data.Level.DataEntry;
            int n = data.Textures.Count;
            Own = n;
            try { _liquid = [.. Spyro2Looks.LiquidKinds(n, data.Sectors, data.Collision, data.GroundKinds)]; }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { _liquid = null; }
            string key = RandomLevelLooks.KeyFor(data.Level.Name);
            _roles = [.. Enumerable.Range(0, n).Select(t => TextureRoles.RoleOf(key, t))];
            if (_roles.All(r => r == TextureRole.Unknown)) _roles = null;
            _use = [.. Enumerable.Range(0, n).Select(_ => new int[3])];
            for (int t = 0; t < n; t++)
            {
                var pic = data.Picture(t);
                _average.Add(pic.Length == 0 ? (128, 128, 128) : ((float)pic.Average(c => c.R), (float)pic.Average(c => c.G), (float)pic.Average(c => c.B)));
                _usable.Add(!data.Textures[t].SeeThrough);
            }
            foreach (var sector in file.Sectors)
                for (int f = 0; f < sector.NearFaces.Length; f++)
                {
                    int[] v = sector.FaceVertices(f);
                    if (v.Any(k => k >= sector.NearVertices.Length)) continue;
                    var p = (v[0] == v[1] ? v.Skip(1) : v).Select(sector.Near).ToArray();
                    var nrm = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(p[1], p[0]), Spyro2TerrainWriter.Sub(p[2], p[0]));
                    float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(nrm, nrm));
                    if (l == 0) continue;
                    float z = nrm.Z / l * ((sector.FaceFlags(f) & 4) != 0 ? -1 : 1);
                    int t = sector.FaceTexture(f);
                    if (t < n) _use[t][z > 0.6f ? 0 : z < -0.6f ? 2 : 1]++;
                }
        }
        /// <summary>Another game's level as candidates (Year of the Dragon's): its textures' average colours, which are usable
        /// (not see-through) and how its own faces use each (floor, wall, ceiling counts); <paramref name="entry"/> the WAD
        /// entry whose textures a scene names as the level's own (-1: none).</summary>
        /// <remarks><paramref name="liquids"/>: the liquid each texture is (null: not measured).</remarks>
        internal TextureMatch(int entry, IEnumerable<(float R, float G, float B)> averages, IEnumerable<bool> usable, IEnumerable<int[]> use, IEnumerable<SurfaceRole?>? liquids = null,
            IEnumerable<TextureRole>? roles = null)
        {
            _entry = entry; _average = [.. averages]; _usable = [.. usable]; _use = [.. use];
            _liquid = liquids == null ? null : [.. liquids];
            _roles = roles == null ? null : [.. roles];
            if (_roles != null && (_roles.Count != _average.Count || _roles.All(r => r == TextureRole.Unknown))) _roles = null;
            Own = _average.Count;
            if (_average.Count != _usable.Count || _average.Count != _use.Count || _liquid != null && _liquid.Count != _average.Count) throw new ArgumentException("One average, use and usable flag per texture.");
        }
        public (float R, float G, float B) Average(int t) => _average[t];
        /// <summary>The liquid the level's texture <paramref name="t"/> is (null: none, brought, or not measured).</summary>
        public SurfaceRole? Liquid(int t) => _liquid != null && t >= 0 && t < _liquid.Count ? _liquid[t] : null;
        /// <summary>What the level's texture <paramref name="t"/> is for (unknown: brought, or not known).</summary>
        public TextureRole RoleOf(int t) => _roles != null && t >= 0 && t < _roles.Count ? _roles[t] : TextureRole.Unknown;
        /// <summary>Whether the role rule matches this level's textures (they are known and the rule is on).</summary>
        private bool Roles => _roles != null && !TextureRoles.Off;
        /// <summary>Whether the liquid rule matches this level's textures (they were measured and the rule is on).</summary>
        private bool Liquids => _liquid != null && !TextureNature.LiquidOff;

        /// <summary>A texture the new ground brought (its number follows the level's own); <paramref name="liquid"/>: the liquid
        /// it is (a liquid brought from another of the game's levels for the new ground's liquids of that kind), null: none.</summary>
        public void AddOwn(int index, (float R, float G, float B) average, SurfaceRole? liquid = null)
        {
            if (index != _average.Count) throw new InvalidOperationException("Brought textures are numbered after the level's own.");
            _average.Add(average); _usable.Add(true); _use.Add(new int[3]); _liquid?.Add(liquid); _roles?.Add(TextureRole.Unknown);
        }

        /// <summary>Whether the level has a liquid texture of the kind of its own (or brought), as the liquid rule matches
        /// them; true when the rule does not apply (nothing to bring).</summary>
        public bool HasLiquid(SurfaceRole kind) => !Liquids || _liquid!.Contains(kind);

        /// <summary>The level's own textures that are the liquid (to keep their pictures when others are brought).</summary>
        public IEnumerable<int> LiquidTextures(SurfaceRole kind) => _liquid is null ? [] : Enumerable.Range(0, Math.Min(Own, _liquid.Count)).Where(t => _liquid[t] == kind);

        /// <summary>The key a scene texture is grouped by (its source, number and picture).</summary>
        public static string Key(AuthoredMaterial m) => $"{m.SourceWadEntry}:{m.TextureId}:{m.Image}";

        /// <summary>A texture for every face: faces are grouped by their texture (or, untextured, their colour) and the
        /// way they face; each group takes the level's texture nearest in colour among those the level uses that way
        /// (any texture when it uses none so), a texture already taken by another group counting a little farther.</summary>
        public Dictionary<Face, int> Assign(List<Face> faces, Func<AuthoredMaterial, ColorRgba?>? colour, IReadOnlyDictionary<string, int>? brought = null, IReadOnlySet<int>? unavailable = null)
        {
            var result = new Dictionary<Face, int>();
            var taken = new Dictionary<int, int>();
            bool liquids = Liquids;
            // (With the liquid rule, a face's liquid goes with its texture and way: water, lava and ooze take only the level's
            // own liquid of their kind, and no other face takes a liquid.)
            var liquidOf = liquids ? LiquidsOf(faces) : null;
            // (With the role rule, a face's job goes with its texture and way: ground takes the level's natural ground, rock its
            // natural rock, a path its paving, a wall its walls; never a trim, a door, a window, an emblem or a piece of a
            // picture.)
            bool roles = Roles;
            var groups = faces.GroupBy(f => (Key: f.Material is { } m ? Key(m) : $"#{f.Color.R:X2}{f.Color.G:X2}{f.Color.B:X2}", f.Role, Liquid: liquidOf?[f],
                    Job: roles ? f.Job : null, Natural: roles && f.NaturalJob))
                .OrderBy(g => g.Key.Job is { } j && WallDress.IsBand(j) ? 1 : 0).ThenByDescending(g => g.Count()).ToList();
            var bodies = new Dictionary<SurfaceRole, int>();
            bool Open(int t) => _usable[t] && !(unavailable?.Contains(t) ?? false) && !(liquids && _liquid![t] != null);
            foreach (var g in groups)
            {
                var first = g.First();
                void Along(int t) { if (g.Key.Job is SurfaceRole.Cliff or SurfaceRole.Brick or SurfaceRole.CaveWall) bodies.TryAdd(g.Key.Job.Value, t); }
                bool land = g.Key.Natural && g.Key.Job is { } j && TextureNature.IsNaturalJob(j) && g.Key.Liquid == null;
                bool Natural(int t) => RoleOf(t) is TextureRole.Rock or TextureRole.Ground ||
                    g.Key.Job == SurfaceRole.CliffTop && RoleOf(t) == TextureRole.Edge;
                // A texture the new ground brought with its own picture.
                if (brought is not null && brought.TryGetValue(g.Key.Key, out int own0))
                {
                    Along(own0);
                    foreach (var f in g) result[f] = own0;
                    Name(own0, g.Key.Key);
                    continue;
                }
                // The level's own textures (a scene of this very level) stay as they are.
                if (first.Material is { } own && own.SourceWadEntry == _entry && own.TextureId >= 0 && own.TextureId < _use.Count
                    && (!land || Natural(own.TextureId) && Open(own.TextureId)))
                {
                    Along(own.TextureId);
                    foreach (var f in g) result[f] = own.TextureId;
                    Name(own.TextureId, g.Key.Key);
                    continue;
                }
                var c = first.Material is { } m && colour?.Invoke(m) is { } known ? known
                    : new ColorRgba((byte)g.Average(f => f.Color.R), (byte)g.Average(f => f.Color.G), (byte)g.Average(f => f.Color.B));
                int role = g.Key.Role;
                // A wall's band whose picture the level has no room for is drawn as the wall it runs along (never with a trim
                // of the host's own that has nothing to do with it).
                if (g.Key.Job is { } band && WallDress.IsBand(band) && (bodies.TryGetValue(WallDress.BodyOf(band), out int along) || bodies.TryGetValue(SurfaceRole.Cliff, out along) || bodies.TryGetValue(SurfaceRole.CaveWall, out along)))
                {
                    foreach (var f in g) result[f] = along;
                    Name(along, g.Key.Key);
                    continue;
                }
                List<int> candidates = [];
                if (g.Key.Liquid is { } kind)
                {
                    // The level's own liquid of the kind (its see-through water too: the level draws its water so); water
                    // in a level without, its sinking ooze (what the water becomes there); else another of its liquids.
                    bool Free(int t) => !(unavailable?.Contains(t) ?? false);
                    candidates = [.. Enumerable.Range(0, _liquid!.Count).Where(t => _liquid[t] == kind && Free(t))];
                    if (candidates.Count == 0 && kind == SurfaceRole.Water) candidates = [.. Enumerable.Range(0, _liquid.Count).Where(t => _liquid[t] == SurfaceRole.Goo && Free(t))];
                    if (candidates.Count == 0) candidates = [.. Enumerable.Range(0, _liquid.Count).Where(t => _liquid[t] != null && Free(t))];
                }
                if (candidates.Count == 0 && roles && g.Key.Job is { } job && TextureRoles.IsTerrainJob(job))
                    // The level's own textures for the job, the best role it has first (those it uses that way first).
                    foreach (var wanted in TextureRoles.For(job, g.Key.Natural).Concat(land ? [] : TextureRoles.HostedLast(job)))
                    {
                        var of = Enumerable.Range(0, _roles!.Count).Where(t => Open(t) && _roles[t] == wanted && _use[t].Sum() > 0).ToList();
                        if (of.Count == 0) continue;
                        candidates = [.. of.Where(t => _use[t][role] > 0 && _use[t][role] * 2 >= _use[t].Sum())];
                        if (candidates.Count == 0) candidates = of;
                        break;
                    }
                // (A random level's face never a trim, a one-purpose picture or a piece of one, should the level have no
                // texture for its job; other faces, an imported level's and the games' buildings', as before.)
                if (land && candidates.Count == 0)
                {
                    // Even an unused opaque rock is preferable to a wall, a window or part of a roof.
                    candidates = [.. Enumerable.Range(0, Own).Where(t => Open(t) && Natural(t))];
                    if (candidates.Count == 0)
                        throw new InvalidDataException("This level has no free rock or ground texture for the natural landscape. Try another look.");
                }
                bool Fill(int t) => !roles || g.Key.Job == null || !TextureRoles.IsOnePurpose(_roles![t]) && _roles[t] != TextureRole.Edge;
                if (candidates.Count == 0) candidates = [.. Enumerable.Range(0, _use.Count).Where(t => Open(t) && Fill(t) && _use[t][role] > 0 && _use[t][role] * 2 >= _use[t].Sum())];
                if (candidates.Count == 0) candidates = [.. Enumerable.Range(0, _use.Count).Where(t => Open(t) && _use[t][role] > 0 && _use[t][role] * 2 >= _use[t].Sum())];
                if (candidates.Count == 0) candidates = [.. Enumerable.Range(0, _use.Count).Where(t => Open(t) && _use[t].Sum() > 0)];
                if (candidates.Count == 0) candidates = [.. Enumerable.Range(0, _average.Count).Where(Open)];
                if (candidates.Count == 0) candidates = [.. Enumerable.Range(0, _average.Count)];
                int best = candidates.MinBy(t =>
                {
                    var a = _average[t];
                    float d = (a.R - c.R) * (a.R - c.R) * 0.30f + (a.G - c.G) * (a.G - c.G) * 0.59f + (a.B - c.B) * (a.B - c.B) * 0.11f;
                    return MathF.Sqrt(d) + 12 * taken.GetValueOrDefault(t);
                });
                taken[best] = taken.GetValueOrDefault(best) + 1;
                Along(best);
                foreach (var f in g) result[f] = best;
                Name(best, g.Key.Key);
            }
            return result;
        }
        private void Name(int texture, string key)
        {
            if (!_names.TryGetValue(texture, out var list)) _names[texture] = list = [];
            // A picture's file name is enough to tell it.
            int at = key.LastIndexOfAny(['/', '\\']);
            list.Add(at >= 0 ? key[(at + 1)..] : key);
        }
        private readonly Dictionary<int, List<string>> _names = [];
        /// <summary>Every face and the role of the texture it took (unknown: brought with its own picture, or not known) and
        /// whether that texture was brought.</summary>
        public IReadOnlyList<(int Face, int Texture, TextureRole Shown, bool Brought)> RoleFaces(Dictionary<Face, int> assigned) =>
            [.. assigned.OrderBy(a => a.Key.Index).Select(a => (a.Key.Index, a.Value, RoleOf(a.Value), a.Value >= Own))];
        public IReadOnlyList<(string, int)> Report(Dictionary<Face, int> assigned) => [.. _names.SelectMany(kv => kv.Value.Distinct().Select(n => (n, kv.Key))).OrderBy(x => x.Item2)];

        /// <summary>Every liquid face (water, lava, ooze by its ground) and what it became: the liquid its texture is (null:
        /// none, or a brought picture, <paramref name="assigned"/>), and whether the texture was brought with the scene.</summary>
        public IReadOnlyList<(int Face, SurfaceRole Wanted, SurfaceRole? Shown, bool Brought)> LiquidFaces(Dictionary<Face, int> assigned)
        {
            var of = LiquidsOf(assigned.Keys);
            return [.. assigned.Where(a => of[a.Key] != null).OrderBy(a => a.Key.Index).Select(a => (a.Key.Index, of[a.Key]!.Value, Liquid(a.Value), a.Value >= Own))];
        }

        /// <summary>The liquid each face is: its ground's (water, swum water, lava, ooze), else its texture's where the scene's
        /// faces of that texture on a liquid ground are that liquid (a sea far out, which Spyro never touches and which has
        /// no ground, takes the shore water's texture).</summary>
        internal static Dictionary<Face, SurfaceRole?> LiquidsOf(IEnumerable<Face> faces)
        {
            var list = faces.ToList();
            var byMaterial = list.Where(f => f.Material != null && TextureNature.LiquidOf(f.Kind) != null).GroupBy(f => Key(f.Material!))
                .ToDictionary(g => g.Key, g => g.GroupBy(f => TextureNature.LiquidOf(f.Kind)!.Value).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).First().Key);
            return list.ToDictionary(f => f, f => TextureNature.LiquidOf(f.Kind) ?? (f.Material is { } m && byMaterial.TryGetValue(Key(m), out var k) ? k : null));
        }

        /// <summary>A sentence for the report when some of the new ground's liquids could not take a liquid of their own kind
        /// from the level (null: all did, or were brought with their own pictures).</summary>
        public static string? LiquidNote(IReadOnlyList<(int Face, SurfaceRole Wanted, SurfaceRole? Shown, bool Brought)> liquids, string name)
        {
            var off = liquids.Where(l => !l.Brought && l.Shown != l.Wanted).ToList();
            if (off.Count == 0) return null;
            static string Words(SurfaceRole r) => r switch { SurfaceRole.Lava => "lava", SurfaceRole.Goo => "ooze", _ => "water" };
            var parts = off.GroupBy(l => (l.Wanted, l.Shown)).Select(g => $"{g.Count()} faces of {Words(g.Key.Wanted)} look like its {(g.Key.Shown is { } s ? Words(s) : "ground")}");
            return $"{name} has no {string.Join(" or ", off.Select(l => Words(l.Wanted)).Distinct())} of its own for the new ground's to take (and its own pictures did not come with it): {string.Join("; ", parts)}.";
        }
    }

    /// <summary>The pictures of scene textures for <see cref="Spyro2TerrainCompileOptions.MaterialPicture"/>: a texture
    /// carrying a picture file (<see cref="AuthoredMaterial.Image"/>: painted pictures, other Spyro 2 levels' textures as
    /// the editor shows them) is made from that picture; a Spyro the Dragon texture (its level's WAD entry and number:
    /// random levels in the game's textures, Ground from Spyro the Dragon) is copied from <paramref name="spyro1Image"/>
    /// (the original USA disc image) as the game stores it. Each picture is read once.</summary>
    public static Func<AuthoredMaterial, Spyro2TexturePicture?> Pictures(string? spyro1Image)
    {
        var cache = new Dictionary<string, Spyro2TexturePicture?>();
        var disc = spyro1Image is null ? null : new Spyro1Textures(spyro1Image);
        return m =>
        {
            string key = TextureMatch.Key(m);
            if (cache.TryGetValue(key, out var p)) return p;
            p = m.Image is { Length: > 0 } path ? Spyro2TexturePicture.FromImage(path)
                : disc is not null ? Spyro2TexturePicture.FromSpyro1(disc, m.SourceWadEntry, m.TextureId)
                : null;
            return cache[key] = p;
        };
    }

    /// <summary>Brings the scene's textures (<paramref name="takes"/>) into the level with their own pictures while its texture memory and
    /// numbers have room, the most used first; <paramref name="brought"/> their new numbers by <see cref="TextureMatch.Key"/>. Notes say
    /// what did not come.</summary>
    internal static void BringPictures(Spyro2TerrainPictures pictures, TextureMatch textures, List<Face> faces, Dictionary<string, int> brought, Func<AuthoredMaterial, bool> takes,
        Func<AuthoredMaterial, Spyro2TexturePicture?> provider, string name, List<string> notes, bool sparing = false)
    {
        // The whole picture where it fits; else one in 64 colours that shares its palette row, else one in 16 (sparing: a level that
        // gives up few palette rows shares them from the first).
        int? place(Spyro2TexturePicture p) => !LevelPaint.On ? pictures.Place(p) : (!sparing && pictures.Fits(p) ? pictures.Place(p) : null) ?? pictures.PlaceShared(p) ?? pictures.PlaceLight(p);
        List<string> noPicture = [], noRoom = [], noNumber = [];
        // (Liquids' pictures first: water, lava and ooze keep their own pictures before the texture memory fills, so
        // they never fall back to a texture of the level's that is no liquid of their kind.)
        bool liquidsFirst = !TextureNature.LiquidOff;
        var groups = faces.Where(f => f.Material is { } m && takes(m)).GroupBy(f => TextureMatch.Key(f.Material!))
            .OrderBy(g => liquidsFirst && g.Any(f => TextureNature.LiquidOf(f.Kind) != null) ? 0 : 1).ThenByDescending(g => g.Count()).ToList();
        foreach (var group in groups)
        {
            var material = group.First().Material!;
            Spyro2TexturePicture? picture;
            try { picture = provider(material); }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException) { picture = null; }
            if (picture is null) { noPicture.Add(Describe(material)); continue; }
            if (pictures.Count >= Spyro2TerrainPictures.MaxTextures) noNumber.Add(Describe(material));
            else if (place(picture) is int index) { brought[group.Key] = index; textures.AddOwn(index, picture.Average()); }
            else noRoom.Add(Describe(material));
        }
        if (groups.Count > 0) notes.Add($"{groups.Count - noPicture.Count - noRoom.Count - noNumber.Count} of the new ground's {groups.Count} textures came with their own pictures ({pictures.Halfwords * 2:N0} bytes of texture memory).");
        static string List(List<string> names) => string.Join(", ", names.Take(8)) + (names.Count > 8 ? ", …" : "");
        // Brought textures follow the level's own (things in the level may still name those by number).
        if (noNumber.Count > 0) notes.Add($"{noNumber.Count} textures did not fit: {name} has {pictures.OldCount} textures of its own and a level can have {Spyro2TerrainPictures.MaxTextures} in all, so they look like the level's own nearest in colour instead: {List(noNumber)}.");
        if (noRoom.Count > 0) notes.Add($"{noRoom.Count} textures did not fit {name}'s texture memory and look like the level's own nearest in colour instead: {List(noRoom)}.");
        if (noPicture.Count > 0) notes.Add($"{noPicture.Count} textures have no picture the editor can read and look like the level's own nearest in colour instead: {List(noPicture)}.");
    }

    /// <summary>Paint made for the scene's texture, put right for the level's own texture that took its place (2026-12-21): each
    /// channel by how much the two pictures' average colours differ, so the face is drawn in the colour the look meant (a pale cliff
    /// over Sunrise Spring's blue rock came out indigo). Faces of liquids, of textures that came with their own pictures and of the
    /// level's own stay as they are.</summary>
    internal static List<Face> Repaint(List<Face> faces, Dictionary<Face, int> textureOf, TextureMatch textures, Func<AuthoredMaterial, ColorRgba?>? colour, IReadOnlyDictionary<string, int> brought, int entry)
    {
        if (!LevelPaint.On || colour is null) return faces;
        var gains = new Dictionary<(string, int), (float R, float G, float B)?>();
        for (int i = 0; i < faces.Count; i++)
        {
            var f = faces[i];
            if (f.Job is null || f.Material is not { } m || m.SourceWadEntry == entry || TextureNature.LiquidOf(f.Kind) != null || !textureOf.TryGetValue(f, out int t)) continue;
            string key = TextureMatch.Key(m);
            if (brought.ContainsKey(key) || textures.Liquid(t) != null) continue;
            if (!gains.TryGetValue((key, t), out var gain))
            {
                var host = textures.Average(t);
                static float G(float want, float has) => Math.Clamp((want + 6) / (has + 6), 0.55f, 1.9f);
                gains[(key, t)] = gain = colour(m) is { } c ? (G(c.R, host.R), G(c.G, host.G), G(c.B, host.B)) : null;
            }
            if (gain is not { } g) continue;
            static byte By(byte v, float k) => (byte)Math.Clamp((int)MathF.Round(v * k / 4) * 4, 8, 252);
            var painted = f with { Near = [.. f.Near.Select(c => new ColorRgba(By(c.R, g.R), By(c.G, g.G), By(c.B, g.B), c.A))] };
            textureOf.Remove(f); textureOf[painted] = t; faces[i] = painted;
        }
        return faces;
    }

    internal static Func<AuthoredMaterial, Spyro2TexturePicture?> DefaultPictures() => Pictures(null);

    private static string Describe(AuthoredMaterial m) => m.Image is { Length: > 0 } path ? Path.GetFileName(path) : $"texture {m.TextureId} of WAD entry {m.SourceWadEntry}";

    /// <summary>The kinds of liquid the scene draws as the level's own (<see cref="Spyro1Liquids.HostLiquid"/>), by their faces' grounds.</summary>
    internal static List<SurfaceRole> HostLiquidKinds(IEnumerable<Face> faces) =>
        [.. faces.Where(f => Spyro1Liquids.IsHostLiquid(f.Material)).Select(f => TextureNature.LiquidOf(f.Kind)).OfType<SurfaceRole>().Distinct().Order()];

    /// <summary>The scene's liquids (by <see cref="TextureMatch.Key"/>) that cost a life and mostly have nothing drawn under them,
    /// in a level that would draw them see-through (<paramref name="solid"/>: whether it has a solid liquid of the kind).</summary>
    internal static HashSet<string> BareLiquids(IReadOnlyList<Face> faces, Func<SurfaceRole, bool> solid)
    {
        var found = new HashSet<string>();
        var beds = faces.Where(f => f.Role == 0 && TextureNature.LiquidOf(f.Kind) == null && !(f.Job is { } j && TextureNature.IsLiquidJob(j)))
            .Select(f => (Face: f, Left: f.Points.Min(p => p.X), Right: f.Points.Max(p => p.X), Low: f.Points.Min(p => p.Y), High: f.Points.Max(p => p.Y))).ToList();
        foreach (var group in faces.Where(f => f.Material != null && f.Kind is { Type: 0, Param1: not 0 }).GroupBy(f => TextureMatch.Key(f.Material!)))
        {
            if (group.GroupBy(f => TextureNature.LiquidOf(f.Kind)).MaxBy(k => k.Count())!.Key is not { } kind || solid(kind)) continue;
            double all = 0, over = 0;
            foreach (var f in group)
            {
                var c = f.Centre; double area = SceneryCutter.Area(f.Points); all += area;
                if (beds.Any(b => c.X >= b.Left && c.X <= b.Right && c.Y >= b.Low && c.Y <= b.High && b.Face.Centre.Z < c.Z - 8 && Holds(b.Face.Points, c.X, c.Y))) over += area;
            }
            if (over < all / 2) found.Add(group.Key);
        }
        return found;
        static bool Holds(Vector3f[] p, float x, float y)
        {
            bool left = false, right = false;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length]; float side = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
                left |= side > 0; right |= side < 0;
            }
            return !(left && right);
        }
    }

    /// <summary>Brings each stand-in liquid (its kind the level has none of) into the level's texture memory as a texture of
    /// that liquid, see-through as its own level draws it; a note says which came and which had no room.</summary>
    internal static void BringStandIns(Spyro2TerrainPictures pictures, TextureMatch textures, IReadOnlyList<(SurfaceRole Kind, Spyro2TexturePicture? Picture)> standIns, string name, List<string> notes)
    {
        foreach (var (kind, picture) in standIns)
        {
            if (picture is null) continue;
            // (The whole picture where it fits; else its distant picture alone, 1 KB, which the close-up pictures draw too.)
            bool whole = pictures.Fits(picture);
            if ((whole ? pictures.Place(picture) : pictures.PlaceSmall(picture)) is int index)
            {
                textures.AddOwn(index, picture.Average(), kind);
                notes.Add($"{name} has no {Spyro1Liquids.Words(kind)} of its own, so {picture.Source} came into it for the new ground's {Spyro1Liquids.Words(kind)}{(picture.SeeThrough ? " (see-through, as it is there)" : "")}{(whole ? "" : $" in its distant picture only ({name}'s texture memory is nearly full)")}.");
            }
            else notes.Add($"{name} has no {Spyro1Liquids.Words(kind)} of its own and no room in its texture memory for one, so the new ground's {Spyro1Liquids.Words(kind)} looks like its nearest liquid or ground.");
        }
    }

    /// <summary>Each registered model's bytes (from its registration to the next one's), for keeping its pictures.</summary>
    internal static IEnumerable<byte[]> ModelBytes(byte[] entry, string name)
    {
        var regs = Spyro2Models.Registered(entry).OrderBy(r => r.EntryOffset).ToList();
        for (int i = 0; i < regs.Count; i++)
        {
            if (regs[i].Slot == 0 || regs[i].Class == 0) continue;
            int start = regs[i].EntryOffset, end = regs.Where(r => r.EntryOffset > start).Select(r => r.EntryOffset).DefaultIfEmpty(start).Min();
            if (end > start && end <= entry.Length) yield return entry.AsSpan(start, end - start).ToArray();
        }
    }

    /// <summary>A material colour reader for scenes whose textures carry a picture (<see cref="AuthoredMaterial.Image"/>):
    /// the picture's average colour (null when it has none or cannot be read).</summary>
    public static Func<AuthoredMaterial, ColorRgba?> PictureColours()
    {
        var cache = new Dictionary<string, ColorRgba?>();
        return m =>
        {
            if (m.Image is not { Length: > 0 } path) return null;
            if (cache.TryGetValue(path, out var c)) return c;
            try
            {
                var px = PngRgbaImage.ReadRgba(path, out _, out _);
                c = px.Length == 0 ? null : new ColorRgba((byte)px.Average(p => p.R), (byte)px.Average(p => p.G), (byte)px.Average(p => p.B));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { c = null; }
            return cache[path] = c;
        };
    }

    // ---- objects that move ground ----

    /// <summary>Classes of a level whose update code calls the routine that moves a piece of ground (0x8003C310).</summary>
    public static IReadOnlySet<int> MovingClasses(Spyro2Level level, byte[] overlay)
    {
        HashSet<int> result = [];
        Spyro2Overlay o;
        try { o = Spyro2Overlay.Parse(level, overlay); } catch (InvalidDataException) { return result; }
        uint jal = 0x0C000000u | ((MoveSectorRoutine & 0x0FFFFFFF) >> 2);
        foreach (int cls in o.Update.Cases.Keys)
        {
            Spyro2ClassCode code;
            try { code = Spyro2CodeReach.Analyse(o, cls, withSpawn: false); } catch (InvalidDataException) { continue; }
            if (code.Code.Any(pc => o.Word(pc) == jal)) result.Add(cls);
        }
        return result;
    }
}
