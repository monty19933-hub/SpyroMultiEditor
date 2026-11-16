using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Editing;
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
    /// ooze are the level's sinking ground (deadly where the scene's are and the level has deadly sinking ground), lava its
    /// burning ground.</summary>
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
    /// ground (true, the report says so) or are refused (false).</summary>
    public bool PlainGroundForMissingKinds { get; init; } = true;
    /// <summary>Bring the scene's own pictures into the level (new textures in texture memory the level leaves free; true)
    /// or only match them to the level's own textures by colour (false).</summary>
    public bool OwnPictures { get; init; } = true;
    /// <summary>A scene texture's picture in Spyro 2's layout (null or a null answer: matched by colour instead). Null:
    /// <see cref="Spyro2TerrainCompiler.Pictures"/> without a Spyro the Dragon disc (pictures files only).</summary>
    public Func<AuthoredMaterial, Spyro2TexturePicture?>? MaterialPicture { get; init; }
    /// <summary>What a place may draw at most (null: the release's own most).</summary>
    public Spyro2Visibility.Budget? DrawBudget { get; init; }
    /// <summary>A name for the new ground in the edits file and the report ("Random meadow 1234", "Dark Hollow").</summary>
    public string? Name { get; init; }
}

/// <summary>A level's whole ground replaced: the compiled terrain parts the export writes into the level's terrain file
/// in place of its own (the level's textures, ground kinds, sky, sounds and the rest are kept). Kept in
/// <see cref="Spyro2LevelEdits.NewGround"/> (spyro2-edits.json); made by <see cref="Spyro2TerrainCompiler"/>.</summary>
public sealed class Spyro2NewGround
{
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
}

/// <summary>The compiled ground and the object and start changes that go with it (<see cref="ApplyTo"/>).</summary>
public sealed record Spyro2TerrainCompileResult(Spyro2NewGround Ground, Vector3f Start, int Heading, IReadOnlyList<int> TakenOut,
    IReadOnlyList<(int Index, Vector3f To)> Moved, Spyro2TerrainCompileReport Report)
{
    /// <summary>Puts the new ground into the level's edits: the ground, Spyro's start, the objects taken out and moved.
    /// The level's own ground edits (moved corners, paints) name the old ground and are dropped.</summary>
    public void ApplyTo(Spyro2LevelEdits edits)
    {
        if (edits.Level != Ground.Level) throw new InvalidDataException($"This ground was made for {Spyro2Levels.All[Ground.Level].Name}, not {Spyro2Levels.All[Math.Clamp(edits.Level, 0, Spyro2Levels.Count - 1)].Name}.");
        edits.NewGround = Ground;
        edits.Terrain = null;
        edits.SetStart(Start, Heading);
        foreach (int i in TakenOut) edits.Remove(i);
        // Moved objects take their homes and paths along (a creature keeps them in its own data and would run back to the
        // old ground's otherwise).
        foreach (var (i, to) in Moved) { edits.Move(i, to); edits.Change(i).PlacesFollow = true; }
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
        return Compile(level, entry, scene, options, room, movers);
    }

    /// <summary>The compile on a level's data entry (<paramref name="memoryRoom"/>: the bytes free in memory, null: not
    /// checked; <paramref name="movingClasses"/>: classes whose code moves pieces of ground).</summary>
    public static Spyro2TerrainCompileResult Compile(Spyro2Level level, byte[] entry, SceneDocument scene, Spyro2TerrainCompileOptions? options, int? memoryRoom, IReadOnlySet<int>? movingClasses = null)
    {
        options ??= new();
        string name = level.Name;
        var subs = Spyro2LevelData.Subfile(entry, name);
        byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        var file = Spyro2TerrainFile.Parse(terrain, name);
        var data = Spyro2LevelData.Parse(level, entry);
        List<string> notes = [];

        // 1. Faces in the game's steps.
        var faces = Faces(scene, name, notes);
        if (faces.Count == 0) throw new InvalidDataException($"The ground for {name} has no faces.");

        // 2. Textures: the scene's own pictures where the level has room for them (Spyro2TerrainPictures), else the
        // level's own texture nearest in colour among those it uses the same way.
        var textures = new TextureMatch(data, file);
        var brought = new Dictionary<string, int>();
        Spyro2TerrainPictures? pictures = null;
        int sceneTextures = faces.Select(f => f.Material).OfType<AuthoredMaterial>().Where(m => m.SourceWadEntry != data.Level.DataEntry).Select(TextureMatch.Key).Distinct().Count();
        if (options.OwnPictures && sceneTextures > 0)
        {
            pictures = new Spyro2TerrainPictures(data, ModelBytes(entry, name));
            foreach (int own in faces.Select(f => f.Material).OfType<AuthoredMaterial>().Where(m => m.SourceWadEntry == data.Level.DataEntry && m.TextureId >= 0 && m.TextureId < data.Textures.Count).Select(m => m.TextureId).Distinct())
                pictures.Keep(own);
            var provider = options.MaterialPicture ?? DefaultPictures();
            List<string> noPicture = [], noRoom = [], noNumber = [];
            foreach (var group in faces.Where(f => f.Material is { } m && m.SourceWadEntry != data.Level.DataEntry).GroupBy(f => TextureMatch.Key(f.Material!)).OrderByDescending(g => g.Count()))
            {
                var material = group.First().Material!;
                Spyro2TexturePicture? picture;
                try { picture = provider(material); }
                catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException) { picture = null; }
                if (picture is null) { noPicture.Add(Describe(material)); continue; }
                if (pictures.Count >= Spyro2TerrainPictures.MaxTextures) noNumber.Add(Describe(material));
                else if (pictures.Place(picture) is int index) { brought[group.Key] = index; textures.AddOwn(index, picture.Average()); }
                else noRoom.Add(Describe(material));
            }
            notes.Add($"{brought.Count} of the new ground's {sceneTextures} textures came with their own pictures ({pictures.Halfwords * 2:N0} bytes of texture memory).");
            static string List(List<string> names) => string.Join(", ", names.Take(8)) + (names.Count > 8 ? ", …" : "");
            // Brought textures follow the level's own (things in the level may still name those by number).
            if (noNumber.Count > 0) notes.Add($"{noNumber.Count} textures did not fit: {name} has {pictures.OldCount} textures of its own and a level can have {Spyro2TerrainPictures.MaxTextures} in all, so they look like the level's own nearest in colour instead: {List(noNumber)}.");
            if (noRoom.Count > 0) notes.Add($"{noRoom.Count} textures did not fit {name}'s texture memory and look like the level's own nearest in colour instead: {List(noRoom)}.");
            if (noPicture.Count > 0) notes.Add($"{noPicture.Count} textures have no picture the editor can read and look like the level's own nearest in colour instead: {List(noPicture)}.");
        }
        var materialTexture = textures.Assign(faces, options.MaterialColour, brought, pictures?.Clobbered);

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
        foreach (var g in groups)
        {
            var (bytes, sphere) = EncodeSector(g, materialTexture, textures, cache, name);
            sectorBytes.Add(bytes); spheres.Add(sphere);
            cache += g.Count; farFaces += sphere.FarFaces;
        }
        byte[] sectorBlock = SectorBlock(file.SectorBlockHeader, sectorBytes);

        // 4. The drawing tree.
        var lo = new Vector3f(faces.Min(f => f.Points.Min(p => p.X)), faces.Min(f => f.Points.Min(p => p.Y)), faces.Min(f => f.Points.Min(p => p.Z)));
        var hi = new Vector3f(faces.Max(f => f.Points.Max(p => p.X)), faces.Max(f => f.Points.Max(p => p.Y)), faces.Max(f => f.Points.Max(p => p.Z)));
        byte[] drawing = Spyro2Visibility.Build(spheres, lo, hi, options.DrawBudget);
        int nodes = Spyro2Visibility.Decode(drawing.AsSpan(4)).Count;

        // 5. Collision.
        var kinds = new KindMatch(file, options.PlainGroundForMissingKinds, options.Water, name, notes);
        var (collision, floors) = Collision(faces, scene.CollisionFaces, groups, kinds, name, notes);

        // 6. Sky parts: every part drawn from everywhere (only where the level has the table).
        byte[]? skyParts = file.Block3.Length > 4 ? AllSkyParts() : null;

        var ground = new Spyro2NewGround
        {
            TextureBlock = pictures is { Patches.Count: > 0 } ? pictures.TextureBlock(file.TextureBlock) : null,
            Pictures = pictures is { Patches.Count: > 0 } ? [.. pictures.Patches] : null,
            Name = options.Name ?? scene.Name, Level = level.Index, Against = Convert.ToHexStringLower(SHA256.HashData(terrain)),
            Sectors = sectorBlock, Drawing = drawing, SkyParts = skyParts, Collision = collision.Build(), Faces = total, Triangles = collision.Count,
        };

        // 7. Memory.
        byte[] built = Build(file, ground);
        int growth = Spyro2Memory.Kept(built) - Spyro2Memory.Kept(terrain);

        // 8. Start and objects.
        var start = options.Start ?? scene.Spawn;
        int heading = options.Heading ?? scene.Heading;
        if (heading is < 0 or > 255) throw new ArgumentOutOfRangeException(nameof(options), "A heading is 0-255.");
        var startFloor = floors.Below(start.X, start.Y, start.Z + 64) ?? floors.Nearest(start.X, start.Y)
            ?? throw new InvalidDataException($"The ground for {name} has no floor for Spyro to start on.");
        var startAt = new Vector3f(startFloor.X, startFloor.Y, startFloor.Z + SpyroHeight);
        List<int> takenOut = [];
        List<(int, Vector3f)> moved = [];
        int kept = 0;
        movingClasses ??= new HashSet<int>();
        var used = new List<Vector3f>();
        // Objects taken out are parked in the world's corner cell farthest from the ground (the object grid's 8,192-unit
        // cells; the writer then marks them removed, under the ground): some kinds come back to life (fodder), and the
        // game files a revived object in its grid cell again; parked far away, that cell is never walked.
        var park = Park(lo, hi);
        foreach (var o in data.Objects)
        {
            if (o.Removed) continue;
            if (Helpers.Contains(o.Class)) { kept++; continue; }
            if (options.Objects == Spyro2ObjectsOnNewGround.ClearAll || movingClasses.Contains(o.Class)) { takenOut.Add(o.Index); moved.Add((o.Index, park)); continue; }
            var p = o.Position;
            if (floors.Standing(p) is not null) { kept++; used.Add(p); continue; }
            // Anything that no longer stands on ground goes onto the nearest open floor (gems a little above it).
            if (floors.Open(p.X, p.Y, used, startAt) is { } s) { var to = new Vector3f(s.X, s.Y, s.Z + (o.Class == 1 ? 16 : 0)); moved.Add((o.Index, to)); used.Add(to); continue; }
            takenOut.Add(o.Index); moved.Add((o.Index, park));
        }
        int placed = moved.Count(m => !takenOut.Contains(m.Item1));
        if (placed > 0) notes.Add($"{placed} objects that no longer stood on ground (gems, what holds them, creatures, people) were moved onto the nearest open floor of the new ground, so {name} keeps its gems.");
        if (movingClasses.Count > 0 && data.Objects.Any(o => movingClasses.Contains(o.Class)))
            notes.Add($"{name}'s objects that move pieces of its old ground (lifts, bridges) were taken out.");
        notes.Add(level.IsHomeworld
            ? $"{name}'s doorways were part of its old ground (each doorway's floor tells the game where it leads); the new ground has none, so its levels are not reached from it."
            : $"Spyro leaves {name} as he leaves the original level: its exit and the level's own end come with the objects that stay.");

        var report = new Spyro2TerrainCompileReport
        {
            Level = name, SceneFaces = scene.Surfaces.Count, Faces = total, Sectors = groups.Count, FarFaces = farFaces, Triangles = collision.Count,
            TreeNodes = nodes, Textures = textures.Report(materialTexture), ObjectsKept = kept, ObjectsMoved = placed, ObjectsTakenOut = takenOut.Count,
            MemoryGrowth = growth, MemoryRoom = memoryRoom ?? 0, Notes = [.. notes.Distinct()],
        };
        if (memoryRoom is { } room && growth > room - Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{name} has no memory for this ground: it needs {growth:N0} bytes more than {Spyro2LookWriter.Possessive(name)} own and the level leaves {Math.Max(0, room - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Use a smaller or simpler level.");
        return new(ground, startAt, heading, takenOut, moved, report);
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
        byte[] kinds = file.KindBlock.Length > 0 ? file.KindBlock : KindBlock(file.Kinds);
        return [.. ground.TextureBlock ?? file.TextureBlock, .. ground.Sectors, .. ground.Drawing, .. ground.SkyParts ?? file.Block3, .. kinds, .. EmptyBlock5(file.Block5), .. file.Words, .. ground.Collision, .. file.Rest];
    }

    /// <summary>Where objects taken out are parked: the middle of a corner cell of the object grid (8,192 world units,
    /// 512 editor units) away from the ground's box, at height 0 (the writer drops them under it).</summary>
    internal static Vector3f Park(Vector3f lo, Vector3f hi)
    {
        foreach (var (x, y) in new[] { (256f, 256f), (16128f, 16128f), (256f, 16128f), (16128f, 256f) })
            if (x + 256 < lo.X || x - 256 > hi.X || y + 256 < lo.Y || y - 256 > hi.Y) return new(x, y, 0);
        return new(256, 256, 0);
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

    private static byte[] KindBlock(IReadOnlyList<Spyro2GroundKindRecord> kinds)
    {
        var records = kinds.Select(k => k.Bytes()).ToList();
        byte[] r = new byte[8 + 4 * kinds.Count + records.Sum(x => x.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), kinds.Count);
        int at = 8 + 4 * kinds.Count;
        for (int i = 0; i < records.Count; i++) { BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8 + 4 * i), at - 4); records[i].CopyTo(r, at); at += records[i].Length; }
        return r;
    }

    private static byte[] SectorBlock(byte[] header, List<byte[]> sectors)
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
            var face = new Face(i, pts, near, far, s.Material, s.Color, s.Kind, s.TwoSided, s.FrontReversed, s.NoCollision, s.Sector);
            if (face.Normal == default) { dropped++; continue; }
            faces.Add(face);
        }
        if (dropped > 0) notes.Add($"{dropped} faces too small for the game's steps (2 units) were left out.");
        return faces;
    }

    private static Vector3f Snap(Vector3f v) => new(MathF.Round(v.X), MathF.Round(v.Y), 2 * MathF.Round(v.Z / 2));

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
        if (g.SelectMany(f => f.Near.Zip(f.Far)).Distinct().Count() > 255) return false;
        var (_, radius) = Sphere(points);
        return radius <= MaxRadius;
    }

    private static (Vector3f Centre, int Radius) Sphere(List<Vector3f> points)
    {
        var c = new Vector3f(MathF.Round((points.Min(p => p.X) + points.Max(p => p.X)) / 2), MathF.Round((points.Min(p => p.Y) + points.Max(p => p.Y)) / 2), MathF.Round((points.Min(p => p.Z) + points.Max(p => p.Z)) / 2));
        int r = (int)MathF.Ceiling(points.Max(p => MathF.Sqrt(Spyro2TerrainWriter.Distance2(p, c))));
        return (c, r);
    }

    /// <summary>One sector's bytes (header, far mesh, near mesh) and its sphere for the drawing tree.</summary>
    private static (byte[] Bytes, Spyro2Visibility.Sector Sphere) EncodeSector(List<Face> g, Dictionary<Face, int> textureOf, TextureMatch textures, int cache, string name)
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
        // Distant colours: per corner, the texture's average times the face colour, averaged over the faces meeting there.
        var farSum = new (float R, float G, float B, int N)[points.Count];
        List<(int[] Corners, bool Triangle)> farFaces = [];
        foreach (var f in g)
        {
            int[] v = [.. f.Points.Select(p => index[p])];
            int[] c = [.. f.Near.Zip(f.Far).Select(x => Slot(x.First, x.Second))];
            byte[] face = new byte[16];
            if (v.Length == 3) { face[0] = (byte)v[0]; face[1] = (byte)v[0]; face[2] = (byte)v[1]; face[3] = (byte)v[2]; face[4] = (byte)c[0]; face[5] = (byte)c[0]; face[6] = (byte)c[1]; face[7] = (byte)c[2]; }
            else for (int k = 0; k < 4; k++) { face[k] = (byte)v[k]; face[4 + k] = (byte)c[k]; }
            int texture = textureOf[f];
            face[12] = (byte)texture;
            face[13] = (byte)((f.FrontReversed ? 0x04 : 0) | (f.TwoSided ? 0x08 : 0));
            near.Add(face);
            var avg = textures.Average(texture);
            for (int k = 0; k < v.Length; k++)
            {
                var col = f.Near[k];
                var s = farSum[v[k]];
                farSum[v[k]] = (s.R + avg.R * col.R / 128f, s.G + avg.G * col.G / 128f, s.B + avg.B * col.B / 128f, s.N + 1);
            }
            farFaces.Add((v, v.Length == 3));
        }
        // Far mesh: the near faces untextured, one colour per corner, made coarser (corners near each other merged)
        // until it fits the header's byte for the near data's start (far vertices + colours + 2 x faces <= 255 words).
        var farColour = farSum.Select(s => s.N == 0 ? (R: 0f, G: 0f, B: 0f) : (R: s.R / s.N, G: s.G / s.N, B: s.B / s.N)).ToArray();
        var (farPoints, farCols, farList) = FarMesh(points, farColour, farFaces);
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
        public Vector3f? Open(float x, float y, List<Vector3f> used, Vector3f start)
        {
            foreach (var s in _spots.OrderBy(s => (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y)).Take(4000))
            {
                if (used.Any(u => Spyro2TerrainWriter.Distance2(u, s) < 40 * 40) || Spyro2TerrainWriter.Distance2(start, s) < 80 * 80) continue;
                // Open: the floor is the highest thing here (no roof right above it).
                if (Heights(s.X, s.Y).Any(h => h > s.Z + 2 && h < s.Z + 200)) continue;
                return new(MathF.Round(s.X), MathF.Round(s.Y), MathF.Round(s.Z));
            }
            return null;
        }
    }

    private static (Spyro2Collision Collision, Floors Floors) Collision(List<Face> faces, IReadOnlyList<AuthoredCollisionFace>? extra, List<List<Face>> groups, KindMatch kinds, string name, List<string> notes)
    {
        var sectorOf = new Dictionary<Face, int>();
        for (int s = 0; s < groups.Count; s++) foreach (var f in groups[s]) sectorOf[f] = s;
        List<(Vector3f A, Vector3f B, Vector3f C, int Kind, bool Water, int Sector)> tris = [];
        var floors = new Floors();
        int slivers = 0;
        void Add(Vector3f a, Vector3f b, Vector3f c, AuthoredSurfaceKind? kind, bool reversed, int sector)
        {
            var (k, water) = kinds.For(kind);
            var (p, q, r) = reversed ? NativeWinding(a, c, b) : NativeWinding(a, b, c);
            foreach (var piece in Spyro2TerrainWriter.Pieces(p, q, r, 0))
            {
                // A sliver (less than MinAltitude units across at its narrowest) has a normal the game's collision code
                // cannot work out: its arithmetic overflows and the game stops (seen in the emulator). Left out.
                if (Altitude(piece.A, piece.B, piece.C) < MinAltitude) { slivers++; continue; }
                tris.Add((piece.A, piece.B, piece.C, k, water, sector));
                floors.Add(piece.A, piece.B, piece.C);
            }
        }
        foreach (var f in faces)
        {
            if (f.NoCollision) continue;
            var p = f.Points;
            Add(p[0], p[1], p[2], f.Kind, f.FrontReversed, sectorOf[f]);
            if (p.Length == 4) Add(p[0], p[2], p[3], f.Kind, f.FrontReversed, sectorOf[f]);
        }
        foreach (var c in extra ?? [])
        {
            var v = c.Vertices.Select(Snap).ToArray();
            if (v.Length is not (3 or 4)) continue;
            Add(v[0], v[1], v[2], c.Kind, false, Spyro2Collision.NoSector);
            if (v.Length == 4) Add(v[0], v[2], v[3], c.Kind, false, Spyro2Collision.NoSector);
        }
        if (slivers > 0) notes.Add($"{slivers} collision pieces thinner than {MinAltitude} units were left out (the game cannot work out how they face).");
        if (tris.Count > MaxTriangles) throw new InvalidDataException($"The ground for {name} needs {tris.Count:N0} collision triangles; the game holds {MaxTriangles:N0}. Use a smaller or simpler level.");
        if (tris.Count == 0) throw new InvalidDataException($"The ground for {name} has nothing for Spyro to stand on.");
        // Triangles with a ground kind first (the kind bytes cover only them).
        var ordered = tris.Where(t => t.Kind != Spyro2Collision.NoKind).Concat(tris.Where(t => t.Kind == Spyro2Collision.NoKind)).ToList();
        int withKind = tris.Count(t => t.Kind != Spyro2Collision.NoKind);
        uint[] words = new uint[3 * ordered.Count];
        for (int i = 0; i < ordered.Count; i++)
        {
            var t = ordered[i];
            var (x, y, z) = Spyro2TerrainWriter.Encode(t.A, t.B, t.C, t.Water ? 0x4000u : 0) ?? throw new InvalidOperationException("A collision piece does not fit.");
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
        return (new Spyro2Collision(words, kindBytes, sectorBytes, tree, blocks, null), floors);
    }

    /// <summary>A collision triangle's narrowest width: twice its area over its longest side.</summary>
    internal static float Altitude(Vector3f a, Vector3f b, Vector3f c)
    {
        var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
        float longest = MathF.Sqrt(MathF.Max(Spyro2TerrainWriter.Distance2(a, b), MathF.Max(Spyro2TerrainWriter.Distance2(b, c), Spyro2TerrainWriter.Distance2(c, a))));
        return longest == 0 ? 0 : MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n)) / longest;
    }

    /// <summary>A collision triangle's stored corner order (as Spyro the Dragon's, whose collision Spyro 2 shares): floors
    /// clockwise seen from above, a wall reversed from its drawn side; the lowest corner first.</summary>
    internal static (Vector3f A, Vector3f B, Vector3f C) NativeWinding(Vector3f a, Vector3f b, Vector3f c)
    {
        if ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) >= 0) (b, c) = (c, b);
        return (a, b, c);
    }

    /// <summary>Scene grounds onto the level's own. Spyro the Dragon's liquids (water, lava, ooze: type 0, first parameter 1
    /// deadly, second the liquid) keep Spyro the Dragon's rule under <see cref="Spyro2WaterRule.Sink"/>: Spyro cannot swim
    /// in them; they become the level's deadly sinking ground when deadly (else its sinking ground), lava the level's
    /// burning ground (else its sinking ground), water and ooze its sinking ground. Under <see cref="Spyro2WaterRule.Swim"/>
    /// water becomes swimmable water where the level has it (else as under Sink). A ground the level is not made with
    /// becomes plain ground (or is refused): Spyro 2 gives Spyro a ground's moves only in levels made with it (its
    /// handlers are the executable's, 0x8002AB04, but Spyro's animations for them come with the level).</summary>
    private sealed class KindMatch(Spyro2TerrainFile file, bool plain, Spyro2WaterRule rule, string name, List<string> notes)
    {
        private readonly bool _water = Spyro2TerrainWriter.SwimmableWater(file.Collision) >= Spyro2TerrainWriter.MinWaterArea;
        private readonly int _hot = file.Kinds.FindIndex(k => k.Type == 1), _sink = file.Kinds.FindIndex(k => k.Type == 0 && (k.Parameters.Count == 0 || k.Parameters[0] == 0));
        private readonly int _deadly = file.Kinds.FindIndex(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] != 0);
        public (int Kind, bool Water) For(AuthoredSurfaceKind? kind)
        {
            if (kind is null || kind.Type != 0) return (Spyro2Collision.NoKind, false);
            string what = kind.Param2 switch { 0 => "water", 1 => "lava", _ => "ooze" };
            if (rule == Spyro2WaterRule.Swim && kind.Param2 == 0 && kind.Param1 == 0 && _water) return (Spyro2Collision.NoKind, true);
            int k = kind.Param1 != 0 && _deadly >= 0 ? _deadly : kind.Param2 == 1 && _hot >= 0 ? _hot : _sink;
            if (k >= 0)
            {
                if (kind.Param1 != 0 && k != _deadly) notes.Add($"{name} has no deadly sinking ground (only Mystic Marsh has it), so the new ground's deadly {what} is {(k == _hot ? "burning" : "sinking")} ground there.");
                return (0xC0 | k, false);
            }
            if (!plain)
                throw new InvalidDataException($"{name} has no sinking or burning ground for the new ground's {what} (Spyro 2 sinks or burns Spyro only in levels made with it: sinking ground in Crystal Glacier, Scorch, Shady Oasis and Mystic Marsh; burning ground in Crush's Dungeon, Skelos Badlands, Breeze Harbor, Magma Cone, Fracture Hills, Gulp's Overlook, Canyon Speedway and Ripto's Arena). Choose one of those levels or let it become plain ground.");
            notes.Add($"{name} has no sinking{(kind.Param2 == 1 ? " or burning" : "")} ground, so the new ground's {what} is plain ground there (Spyro walks on it).");
            return (Spyro2Collision.NoKind, false);
        }
    }

    // ---- textures ----

    /// <summary>The level's textures as candidates: their average colours (the whole picture), how the level uses each
    /// (floor, wall, ceiling: counts of its own faces by their normal), see-through ones left out.</summary>
    private sealed class TextureMatch
    {
        private readonly List<(float R, float G, float B)> _average = [];
        private readonly List<int[]> _use;
        private readonly List<bool> _usable = [];
        private readonly int _entry;
        public TextureMatch(Spyro2LevelData data, Spyro2TerrainFile file)
        {
            _entry = data.Level.DataEntry;
            int n = data.Textures.Count;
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
        public (float R, float G, float B) Average(int t) => _average[t];

        /// <summary>A texture the new ground brought (its number follows the level's own).</summary>
        public void AddOwn(int index, (float R, float G, float B) average)
        {
            if (index != _average.Count) throw new InvalidOperationException("Brought textures are numbered after the level's own.");
            _average.Add(average); _usable.Add(true); _use.Add(new int[3]);
        }

        /// <summary>The key a scene texture is grouped by (its source, number and picture).</summary>
        public static string Key(AuthoredMaterial m) => $"{m.SourceWadEntry}:{m.TextureId}:{m.Image}";

        /// <summary>A texture for every face: faces are grouped by their texture (or, untextured, their colour) and the
        /// way they face; each group takes the level's texture nearest in colour among those the level uses that way
        /// (any texture when it uses none so), a texture already taken by another group counting a little farther.</summary>
        public Dictionary<Face, int> Assign(List<Face> faces, Func<AuthoredMaterial, ColorRgba?>? colour, IReadOnlyDictionary<string, int>? brought = null, IReadOnlySet<int>? unavailable = null)
        {
            var result = new Dictionary<Face, int>();
            var taken = new Dictionary<int, int>();
            var groups = faces.GroupBy(f => (Key: f.Material is { } m ? Key(m) : $"#{f.Color.R:X2}{f.Color.G:X2}{f.Color.B:X2}", f.Role))
                .OrderByDescending(g => g.Count()).ToList();
            bool Open(int t) => _usable[t] && !(unavailable?.Contains(t) ?? false);
            foreach (var g in groups)
            {
                var first = g.First();
                // A texture the new ground brought with its own picture.
                if (brought is not null && brought.TryGetValue(g.Key.Key, out int own0))
                {
                    foreach (var f in g) result[f] = own0;
                    Name(own0, g.Key.Key);
                    continue;
                }
                // The level's own textures (a scene of this very level) stay as they are.
                if (first.Material is { } own && own.SourceWadEntry == _entry && own.TextureId >= 0 && own.TextureId < _use.Count)
                {
                    foreach (var f in g) result[f] = own.TextureId;
                    Name(own.TextureId, g.Key.Key);
                    continue;
                }
                var c = first.Material is { } m && colour?.Invoke(m) is { } known ? known
                    : new ColorRgba((byte)g.Average(f => f.Color.R), (byte)g.Average(f => f.Color.G), (byte)g.Average(f => f.Color.B));
                int role = g.Key.Role;
                var candidates = Enumerable.Range(0, _use.Count).Where(t => Open(t) && _use[t][role] > 0 && _use[t][role] * 2 >= _use[t].Sum()).ToList();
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
        public IReadOnlyList<(string, int)> Report(Dictionary<Face, int> assigned) => [.. _names.SelectMany(kv => kv.Value.Distinct().Select(n => (n, kv.Key))).OrderBy(x => x.Item2)];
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

    private static Func<AuthoredMaterial, Spyro2TexturePicture?> DefaultPictures() => Pictures(null);

    private static string Describe(AuthoredMaterial m) => m.Image is { Length: > 0 } path ? Path.GetFileName(path) : $"texture {m.TextureId} of WAD entry {m.SourceWadEntry}";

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
