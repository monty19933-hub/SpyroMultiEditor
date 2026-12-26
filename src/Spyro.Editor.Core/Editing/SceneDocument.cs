using System.Security.Cryptography;
using System.Text.Json;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.Text;

namespace Spyro.Editor.Core.Editing;

/// <summary>A retail terrain texture (WAD entry, texture id) copied into the built level. With <see cref="Image"/>
/// (a PNG file, absolute path like the editor's custom terrain textures) the copy carries that picture instead,
/// written in every detail tier; the retail texture then only lends its layout and distance fade.</summary>
public sealed record AuthoredMaterial(int SourceWadEntry, int TextureId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Image { get; init; }
    /// <summary>The picture is drawn see-through, as water, glass and glows are in the game it came from: the PlayStation's
    /// blend of the picture with what lies behind it (<see cref="SeeThroughBlends"/>: 0 half of each, 1 added, 2 taken
    /// away, 3 a quarter added; Spyro 2's and Year of the Dragon's water adds). Which texels blend is in the
    /// <see cref="Image"/>'s alpha: 0 never drawn, 1-254 blended, 255 solid. Null: solid (every level made before this).
    /// The built level's faces with it carry the see-through bit (high-detail material byte bit 7), its texture slot the
    /// blend and its palettes the PlayStation's semi-transparency bit, as Spyro the Dragon's own water (Twilight Harbor).
    /// Needs an <see cref="Image"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SeeThrough { get; init; }
    /// <summary>The blends <see cref="SeeThrough"/> takes (the GPU's ABR field): half background + half picture, background +
    /// picture, background − picture, background + a quarter of the picture.</summary>
    public static IReadOnlyList<string> SeeThroughBlends { get; } = ["half and half", "added", "taken away", "a quarter added"];
    /// <summary>Every texel the picture draws blends with what lies behind it, whatever its alpha (0x0000 stays never drawn):
    /// the swim water Create BIN draws see-through (<see cref="Exporting.NativeSwimming.ClearWater"/>), a game texture or a
    /// solid picture, so a lake's bed and Spyro show through it. Its palettes' colours get the PlayStation's
    /// semi-transparency bit. With <see cref="SeeThrough"/> (its blend), with or without an <see cref="Image"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool BlendAll { get; init; }
}
public sealed record AuthoredSurface(string Id, Vector3f[] Vertices, ColorRgba Color, AuthoredMaterial? Material,
    ColorRgba[]? NearColors = null, ColorRgba[]? FarColors = null)
{
    /// <summary>What Spyro finds on this face (water, lava, supercharge…); null is solid ground.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AuthoredSurfaceKind? Kind { get; init; }
    /// <summary>Liquid lighting assigned during export, independently of this face's collision.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    internal byte LiquidLight { get; init; }
    /// <summary>Faces sharing a number are drawn as one sector, as in the level they were imported from (null: the
    /// compiler groups the face itself).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Sector { get; init; }
    /// <summary>A face with a <see cref="Sector"/> that is still cut into small pieces when the camera is close, as the
    /// editor's own faces are (generated levels: their faces are grouped into sectors so they keep four corners, but
    /// they are the floor under Spyro's feet). Without it a sector's faces are cut up only at the very last moment
    /// (imported levels, made for a game with deeper queues), and a face the camera stands on can leave a hole at the
    /// bottom of the screen.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CloseDetail { get; init; }
    /// <summary>Drawn from both sides (thin walls, sails, planks). One-sided faces show only their front, the side
    /// their corners turn anticlockwise from.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool TwoSided { get; init; }
    /// <summary>The face shows its other side: the front is the side its corners turn clockwise from (as Year of the
    /// Dragon's faces with its flip bit). Compiled as the native face flag 0x02, with the far copy and collision
    /// reversed to match, so the texture keeps its orientation.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FrontReversed { get; init; }
    /// <summary>How much farther than it is the game takes the face for when it decides which face is painted over which, in
    /// steps of 32 units (0-7; bits 3-5 of a near face's last word in Spyro the Dragon, 7-9 in the other two). The games give flat
    /// ground 1 and the ground under a thing 2 or 3, or it is painted over the thing's foot (<see cref="Generation.FaceOrder"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Order { get; init; }
    /// <summary>Drawn only: Spyro passes through it (scenery out of his reach, such as an imported level's backdrop beyond
    /// its invisible walls). Saves the level's collision triangles and data. Textured faces only (an untextured face's
    /// drawing comes from its collision pieces, so it always keeps them).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoCollision { get; init; }
    /// <summary>The piece of scenery this face belongs to ("tree 3", "rock 7" in a random level): the editor selects,
    /// moves and removes it whole. Null: an ordinary face. Not written into the game.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Group { get; init; }
    /// <summary>The colours of the face's untextured distant copy (the far tier, beyond the near-detail distance), when
    /// they differ from <see cref="FarColors"/> (null: the far colours). <see cref="FarColors"/> also fill the first
    /// near-tier table, which modulates the textured face up close, so colours meant for the untextured copy belong here.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ColorRgba[]? DistantColors { get; init; }
    /// <summary>A random level's face: the job its texture does (ground, path, rock, wall, roof, planks…), so a level of
    /// another game that matches the texture with one of its own takes one for that job (<see cref="Generation.TextureRoles"/>).
    /// Null: any face else (an imported level's, a piece of scenery's). Not written into the game.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Generation.SurfaceRole? Job { get; init; }
    /// <summary>With <see cref="Job"/>: the face is a natural landform's (a bank, a cliff, a hill, a hollow), which takes
    /// natural ground or rock only.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NaturalJob { get; init; }
}

/// <summary>A sector's own distant (low-detail) mesh, drawn in place of the compiler's simplified copy when the sector's
/// faces need one (more than 64 corners or colours): untextured faces over <paramref name="Vertices"/> in
/// <paramref name="Colors"/>, as the level it was imported from draws that sector far away.</summary>
public sealed record AuthoredFarMesh(int Sector, Vector3f[] Vertices, ColorRgba[] Colors, IReadOnlyList<AuthoredFarFace> Faces)
{
    /// <summary>Drawn far away even when the sector's near tables could serve as its distant mesh, and the sector's faces
    /// get no <see cref="AuthoredSurface.DistantColors"/> (the distant mesh has its own colours). Without it a sector small
    /// enough draws its near faces untextured far away, in their distant colours: for far colours equal to the near ones,
    /// the texture's average times them.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Always { get; init; }
    /// <summary>Every distant face is drawn from both sides (LP face flag 0x80), as the sector's two-sided near faces are.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool TwoSided { get; init; }
}
/// <summary>A distant face: 3 or 4 corners (indices into the mesh's vertices) in perimeter order, anticlockwise seen
/// from the side it shows, and each corner's colour (indices into the mesh's colours).</summary>
public sealed record AuthoredFarFace(int[] Corners, int[] Colors);

/// <summary>A native special-surface record (type and two parameters, as retail levels store them): type 0 is a
/// hazard floor (Param1 0 hurts, 1 deadly; Param2 0 water, 1 lava, 2 ooze), 4 a supercharge ramp, 5 an invisible
/// wall. These kinds are handled by the game's executable, so any level can use them.</summary>
/// <summary>A place in a generated level's design: <paramref name="Kind"/> mouth (a way comes into a room here,
/// <paramref name="Toward"/> the room's meeting place), hub (the meeting place), door (a homeworld doorway's floor), start,
/// top (the top of a climb), nook; <paramref name="Room"/> the planner's room number (-1: none).</summary>
public sealed record DesignSpot(string Kind, Vector3f At, Vector3f Toward, int Room);

public sealed record AuthoredSurfaceKind(int Type, int Param1, int Param2)
{
    public static readonly AuthoredSurfaceKind Water = new(0, 0, 0), DeadlyWater = new(0, 1, 0), Lava = new(0, 0, 1),
        DeadlyLava = new(0, 1, 1), Ooze = new(0, 0, 2), DeadlyOoze = new(0, 1, 2), Supercharge = new(4, 0, 0), InvisibleWall = new(5, 0, 0);
    public static IReadOnlyList<AuthoredSurfaceKind> All { get; } = [Water, DeadlyWater, Lava, DeadlyLava, Ooze, DeadlyOoze, Supercharge, InvisibleWall];
    /// <summary>Water Spyro swims in, in a level made for Spyro 2 or Year of the Dragon (native type 3, which the executable
    /// ignores; <see cref="Spyro.Editor.Core.Exporting.NativeSwimming"/>); elsewhere Create BIN makes it <see cref="Water"/>.</summary>
    public static readonly AuthoredSurfaceKind SwimWater = new(3, 0, 0);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsSupported => All.Contains(this) || this == SwimWater;
    /// <summary>A homeworld doorway's entry (type 6): the destination level and the doorway's index in the level's
    /// portal table. Built from <see cref="SceneDocument.Portals"/>, never chosen as a tile type.</summary>
    public static AuthoredSurfaceKind Portal(int destinationLevelId, int portalIndex) => new(6, destinationLevelId, portalIndex);
    /// <summary>The native record: type word, then for hazard floors and doorways the two parameter words.</summary>
    public byte[] NativeRecord()
    {
        byte[] r = new byte[Type is 0 or 6 ? 12 : 4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(r, Type);
        if (Type is 0 or 6) { System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), Param1); System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(8), Param2); }
        return r;
    }
}
public sealed record AuthoredObject(string Identity, Moby Value);

/// <summary>A face Spyro collides with that is not drawn: an invisible wall or floor (3 or 4 corners, editor units), with
/// an optional ground kind (a deadly floor at the bottom of a pit). Solid like a drawn face's collision: a floor from above,
/// a wall from the side its corners turn anticlockwise from (NativeAuthoredMesh.CollisionWinding). Compiled into the level's
/// collision only (split like a textured face's collision, at most 255 units per piece and axis; keep a wall's pieces
/// within that so they stay exactly upright).</summary>
public sealed record AuthoredCollisionFace(Vector3f[] Vertices,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AuthoredSurfaceKind? Kind = null)
{
    /// <summary>A wall at a made level's outer edge: 1 where Spyro would walk out, 2 where he would jump, 3 where he would glide
    /// (<see cref="Generation.RimWalls"/>: when a level is too big, those of the highest number go first). Null: any other face.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Edge { get; init; }
}

/// <summary>A doorway of a rebuilt homeworld: the original homeworld's portal to <see cref="DestinationLevelId"/>
/// (its walk-in path, name lettering, return point and the destination's sky seen through it), moved so the bottom
/// middle of its opening stands at <see cref="Position"/> and Spyro walks in towards <see cref="Heading"/>
/// (0-255, 0 = +X, 64 = +Y).
/// <para>A doorway with a <see cref="Shape"/> (Terrain › Doorways) has that shape's opening instead of the original one,
/// and its frame is made of the scene faces listed in <see cref="FrameFaces"/>. Doorways saved without one (Lost Fleet's,
/// made before the Doorways tool) read and export exactly as before.</para></summary>
public sealed record AuthoredPortal(int DestinationLevelId, Vector3f Position, int Heading)
{
    /// <summary>The opening and frame (<see cref="DoorwayShapes"/> id); null: the original homeworld doorway's opening.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Shape { get; init; }
    /// <summary>The shape's size (<see cref="DoorwayShapes.MinScale"/>..<see cref="DoorwayShapes.MaxScale"/>); null: 1.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public float? Scale { get; init; }
    /// <summary>An opening of its own, cut to the arch that stands round it (<see cref="Generation.RealArches"/>), in editor units as it
    /// is, in the order of <see cref="DoorwayShape.Opening"/>; null: its shape's. Another shape or size takes its place.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DoorwayPoint>? Opening { get; init; }
    /// <summary>The texture of the frame's front and back, and of its sides; the frame's faces carry their own once built
    /// (repainting them repaints the frame), these are the frame's own choice when it is rebuilt.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AuthoredMaterial? FaceMaterial { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AuthoredMaterial? SideMaterial { get; init; }
    /// <summary>The scene faces (<see cref="AuthoredSurface.Id"/>) that make the doorway's frame, in the order the frame
    /// builder makes them; null: none known. Moving the doorway moves them, removing it removes them.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? FrameFaces { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public double SizeScale => Scale ?? 1;
}

/// <summary>A point of a doorway's opening in its own plane (editor units): along it from its bottom middle, and up.</summary>
public readonly record struct DoorwayPoint(float U, float V);

/// <summary>The main editor's neutral authored scene. Native ID65 is its actual compilation target,
/// never a cache donor. Geometry and actors originate only in this document.</summary>
public sealed record SceneDocument(int SchemaVersion, string Id, string Name, Vector3f Spawn, int Heading,
    ColorRgba SkyColor, int MusicTrack, IReadOnlyList<AuthoredSurface> Surfaces,
    IReadOnlyList<AuthoredObject> Objects, UniversalPlacementLedger Ledger)
{
    public const string FileName = "fresh-level.scene.json";
    public SceneTargetBinding? TargetBinding { get; init; }
    /// <summary>A level of the project's new world (70 its homeworld, 71-74 its levels; see <see cref="NewWorldDocument"/>);
    /// null: the level in a retail slot (<see cref="TargetBinding"/>) or File ▾ › New Level's.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? WorldLevelId { get; init; }
    /// <summary>The key the scene is saved and listed under: the retail level it replaces, worldNN, or authored65.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string TargetKey => TargetBinding?.LevelKey ?? (WorldLevelId is int world ? NewWorldDocument.KeyFor(world) : "authored65");
    /// <summary>A rebuilt homeworld's doorways (null: none).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AuthoredPortal>? Portals { get; init; }
    /// <summary>WAD entry of the retail level whose sky this scene borrows; null keeps the plain sky color.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SkySourceWadEntry { get; init; }
    /// <summary>A sky of the level's own (a native sky block, made by Import Sky from a panorama or sky model); used in
    /// place of <see cref="SkySourceWadEntry"/>. Null: none.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? CustomSky { get; init; }
    /// <summary>The colour the sky (borrowed or the level's own) is painted below the horizon, the level's ground colour
    /// (<see cref="Sky.NativeSkyBelow"/>): the hairline gaps the game leaves between finely cut and whole tiles near the
    /// camera then show ground, not sky. Null: the sky as it is. Generated levels set it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ColorRgba? SkyBelow { get; init; }
    /// <summary>The colour of the level's open water from afar: the sky takes it from just under the horizon down to where that water ends
    /// (<see cref="Sky.NativeSkyBelow"/>), so the sea runs to the horizon. Null: the level has no open water. Generated levels set it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ColorRgba? SeaBelow { get; init; }
    /// <summary>The level's ways (generated levels): each a line of points along a path between rooms or a trodden path
    /// across a room, on the floor. Random objects lines them with lamps and torches, as the game lights its ways.
    /// Null: none known.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Vector3f[]>? Ways { get; init; }
    /// <summary>The level's design (generated levels): where ways come into rooms, the rooms' meeting places, the tops
    /// of climbs, nooks, doorways' floors (<see cref="DesignSpot"/>). Random objects sets up guards, treasure and
    /// rewards by them. Null: none known.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DesignSpot>? Design { get; init; }
    /// <summary>Distant meshes of imported sectors (by <see cref="AuthoredSurface.Sector"/>); null: every sector that
    /// needs one gets the compiler's simplified copy.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AuthoredFarMesh>? FarMeshes { get; init; }
    /// <summary>The objects Randomize placed last (their <see cref="Moby.UniversalPlacementId"/>): the next Randomize
    /// takes them away and places anew. Null: none.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? RandomObjects { get; init; }
    /// <summary>Save rows of objects an earlier Randomize placed and took away again, for the next ones to take (so
    /// pressing Randomize over and over does not use the level's 256 rows up). Null: none.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? RandomObjectRows { get; init; }
    /// <summary>Where the level's own game kept its gems (a level imported from another game), for Fill In What the Level
    /// Needs (<see cref="LevelFill"/>); null: gems are spread along the walkable floor.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Vector3f>? GemSpots { get; init; }
    /// <summary>Faces Spyro collides with that are not drawn (invisible walls, deadly pit floors); null: none.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AuthoredCollisionFace>? CollisionFaces { get; init; }
    /// <summary>The game whose level this scene shows read-only ("Spyro 2: Ripto's Rage!"); null for a level of this
    /// editor. Such a view keeps its game's own faces (up to <see cref="MaxViewSurfaces"/>, more than a built level holds)
    /// and is never compiled: Create BIN refuses it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ViewOnlyGame { get; init; }
    /// <summary>The game this level's ground was imported from ("Spyro 2"), whose own rules the level keeps (a level keeps
    /// its game's swimming rule: Spyro swims in its swim water, <see cref="Exporting.NativeSwimming"/>, unless the owner
    /// drains it); null: Spyro the Dragon's own level or one made in the editor
    /// (and levels imported before this was kept). Fill In treats floors under such a level's water as out of reach
    /// (<see cref="LevelFill.FloorGrid"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SourceGame { get; init; }
    /// <summary>Spyro swims in this level's swim water (<see cref="AuthoredSurfaceKind.SwimWater"/>) although it is a level of
    /// this game: a random level made with swimming (the owner's choice, 2026-11-16: random levels may swim in Spyro the
    /// Dragon too; the game's own levels never do). False: the level keeps <see cref="SourceGame"/>'s rule.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Swimming { get; init; }
    /// <summary>The ground kinds the level's drawn and collision-only faces use (null: solid ground).</summary>
    public IEnumerable<AuthoredSurfaceKind?> GroundKinds() => Surfaces.Select(s => s.Kind).Concat(CollisionFaces?.Select(c => c.Kind) ?? []);
    public LevelDefinition ResolveTarget(LevelCatalog catalog) => TargetBinding == null
        ? WorldLevelId is int world ? NewWorldDocument.Target(world, Name) : NativeTarget(Name)
        : TargetBinding.Resolve(catalog) with { DisplayName = Name, SourceRecordCount = 0 };
    public static string PathForTarget(string workspace, string key) => SceneDocumentStore.PathForTarget(workspace, key);
    public SceneDocument StartBlank() => New(Name) with { TargetBinding = TargetBinding, Ledger = Ledger };

    public static LevelDefinition NativeTarget(string name) => new()
    {
        Key = "authored65", ScriptKey = "Authored65", DisplayName = name,
        LevelId = 65, SourceWadEntry = 80, SourceRecordCount = 0,
        Confidence = "authored neutral document; native ID65 replacement"
    };

    public static SceneDocument New(string name = "Untitled Level")
    {
        // The native portal arrival moves before Spyro settles onto the floor.
        // Only new scenes use this larger starter; saved terrain is read verbatim.
        Vector3f a = new(368, 368, 544), b = new(752, 368, 544), c = new(368, 752, 544), d = new(752, 752, 544);
        return new(1, Guid.NewGuid().ToString("N"), name, new(560, 560, 576), 64,
            new(80, 128, 112), 19,
            [new(Guid.NewGuid().ToString("N"), [a,b,c], new(128,96,64), null),
             new(Guid.NewGuid().ToString("N"), [b,d,c], new(128,96,64), null)], [], UniversalPlacementLedger.Empty);
    }

    public GeometryCandidate ProjectGeometry()
    {
        Validate();
        GeometryCandidate geometry = new() { Name = Name, MinZ = Surfaces.Count == 0 ? Spawn.Z : Surfaces.Min(s => s.Vertices.Min(v => v.Z)), MaxZ = Surfaces.Count == 0 ? Spawn.Z : Surfaces.Max(s => s.Vertices.Max(v => v.Z)) };
        for (int i = 0; i < Surfaces.Count; i++)
        {
            var s = Surfaces[i];
            int[] slots=s.Vertices.Length==3?[0,0,1,2]:[0,1,2,3];
            uint slotWord=(uint)(slots[0]|slots[1]<<8|slots[2]<<16|slots[3]<<24);
            geometry.Polygons.Add(new(s.Vertices.Select(v => new Vector2f(v.X,v.Y)).ToArray(), s.Vertices.Select(v => v.Z).ToArray(),
                s.Material?.TextureId ?? -1, i, 0, "hp", s.Color,
                vertexIndexes:slots,colourIndexes:slots,cornerPointIndexes:slots,
                word3:(s.Material?.TextureId??255).ToString("X8"),word4:"00000080",faceDepth:16,
                nearColors:slots.Select(p=>s.NearColors?[p]??s.Color).ToArray(),farColors:slots.Select(p=>s.FarColors?[p]??s.Color).ToArray(),
                nativeFaceWord0:slotWord,nativeFaceWord1:slotWord,nativeFaceWord2:(uint)(s.Material?.TextureId??255),nativeFaceWord3:0x80,
                nativeMaterialByte:s.Material?.TextureId??255,nativeUntexturedSentinel:s.Material==null,
                nativePrimitiveSemiTransparent:false,nativeTextureId:s.Material?.TextureId??-1) { NearColorsLightCloseUp = ViewOnlyGame != null });
            // A face's ground kind shows in the editor as a staged tile type and comes back through Capture.
            if (s.Kind is { } kind)
                geometry.Polygons[^1].ApplySurfaceBehaviorEdit(new(kind.Type, kind.Param1, kind.Param2, "built", s.Id,
                    new Spyro.Editor.Core.Analysis.NativeTerrainSurfaceSignature(kind.Type, kind.Param1, kind.Param2).Label));
        }
        geometry.Bounds = Surfaces.Count == 0 ? Rect2f.FromBounds(Spawn.X-64, Spawn.Y-64, Spawn.X+64, Spawn.Y+64) : Rect2f.FromBounds(Surfaces.Min(s => s.Vertices.Min(v => v.X)), Surfaces.Min(s => s.Vertices.Min(v => v.Y)),
            Surfaces.Max(s => s.Vertices.Max(v => v.X)), Surfaces.Max(s => s.Vertices.Max(v => v.Y)));
        return geometry;
    }

    public List<Moby> ProjectObjects() => Objects.Select(o => { o.Value.UniversalPlacementId = o.Identity; return o.Value; }).ToList();

    public SceneDocument Capture(GeometryCandidate geometry, IReadOnlyList<Moby> mobys)
    {
        List<AuthoredSurface> surfaces = [];
        foreach (var p in geometry.Polygons.Where(p => !p.IsTerrainRemoved))
        {
            var old = p.SectorIndex >= 0 && p.SectorIndex < Surfaces.Count ? Surfaces[p.SectorIndex] : null;
            AuthoredMaterial? material = old?.Material;
            if (p.HasTextureVisualEdit && p.TextureVisualEdit is { } visual)
                material = new(LevelSourceEntry(visual.SourceLevelKey), p.TextureId);
            else if (p.TextureId >= 0 && p.TextureId != old?.Material?.TextureId)
                material = material == null ? throw new InvalidDataException("Choose a terrain material with an explicit source level before saving this face.") : material with { TextureId = p.TextureId };
            AuthoredSurfaceKind? kind = p.SurfaceBehaviorEdit is { } behavior ? new(behavior.SurfaceType, behavior.Param1, behavior.Param2) : null;
            if (kind is { IsSupported: false })
                throw new InvalidDataException("This ground kind cannot be used in a level you build. Choose water, lava, ooze, a supercharge ramp, an invisible wall or solid ground.");
            if (p.IsTerrainAddClone && old != null)
                surfaces.Add((OriginalSurfaces is { } originals && p.SectorIndex < originals.Count ? originals[p.SectorIndex] : old) with { Vertices = p.OriginalPoints.Select((v,i) => new Vector3f(v.X,v.Y,p.OriginalZValues[i])).ToArray() });
            // A later export can remap this scene to another game's palette. Keep the
            // generator's terrain role through ordinary edits, but never use an old
            // role to second-guess a newly painted surface or changed ground kind.
            bool sameSurface = old != null && !p.HasTextureVisualEdit && Equals(old.Material, material) && Equals(old.Kind, kind);
            string identity = old?.Id ?? Guid.NewGuid().ToString("N");
            if (p.IsTerrainAddClone) identity = new Guid(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Id + ":copy:" + identity)).AsSpan(0,16)).ToString("N");
            surfaces.Add(new(identity,
                p.Points.Select((v,i) => new Vector3f(v.X,v.Y,p.ZValues[i])).ToArray(), p.TextureVisualEdit?.AverageNearColor ?? p.FaceColor, material,
                Enumerable.Range(0,p.Points.Count).Select(i => { int slot=Enumerable.Range(0,p.CornerPointIndexes.Count).FirstOrDefault(k=>p.CornerPointIndexes[k]==i); return p.TextureVisualEdit?.Corners.ElementAtOrDefault(slot)?.NearColor ?? p.NearColors.ElementAtOrDefault(slot); }).ToArray(),
                Enumerable.Range(0,p.Points.Count).Select(i => { int slot=Enumerable.Range(0,p.CornerPointIndexes.Count).FirstOrDefault(k=>p.CornerPointIndexes[k]==i); return p.TextureVisualEdit?.Corners.ElementAtOrDefault(slot)?.FarColor ?? p.FarColors.ElementAtOrDefault(slot); }).ToArray()) {
                    Kind = kind, Sector = old?.Sector, TwoSided = old?.TwoSided ?? false, FrontReversed = old?.FrontReversed ?? false, NoCollision = old?.NoCollision ?? false,
                    // Kept as made: the close-up cutting of a sector's faces, the scenery piece (not for a copy: it is a tile of
                    // its own), and the distant copy's colours while the face keeps its picture (a new picture: the
                    // compiler's own from the far colours).
                    CloseDetail = old?.CloseDetail ?? false, Order = p.IsTerrainAddClone ? 0 : old?.Order ?? 0, Group = p.IsTerrainAddClone ? null : old?.Group,
                    Job = sameSurface ? old!.Job : null, NaturalJob = sameSurface && old!.NaturalJob,
                    DistantColors = old?.DistantColors is { } distant && distant.Length == p.Points.Count && Equals(material, old.Material) && !p.HasTextureVisualEdit ? distant : null,
                });
        }
        var ledger = ReconcileLedger(mobys);
        var captured = this with { Surfaces = surfaces, Objects = mobys.Select(m => new AuthoredObject(m.UniversalPlacementId,m)).ToArray(), Ledger = ledger };
        captured.Validate();
        return captured;
    }

    // Exact source descriptors are injected by the editor; there is no guessed retail default.
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<AuthoredSurface>? OriginalSurfaces { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Func<string,int> LevelSourceEntry { get; init; } = _ => throw new InvalidDataException("No terrain material source resolver is bound.");

    /// <summary>The scene with the save rows of deleted objects given back: deleted objects are dropped and the
    /// remaining ones renumbered in their existing order. A card that played the level with the old numbering can
    /// then show some of the new objects as already collected, so this is for a new game.</summary>
    public (SceneDocument Scene, int Freed) FreeRetiredSaveRows()
    {
        var live = Objects.Where(o => !o.Value.IsRemoved).ToArray();
        var order = Ledger.Entries.Select((e, i) => (e.Id, i)).ToDictionary(x => x.Id, x => x.i, StringComparer.Ordinal);
        // An object's identity is its save row's (a scene read from its file has it only there).
        var ids = live.Select(o => o.Identity).Distinct(StringComparer.Ordinal)
            .OrderBy(id => order.TryGetValue(id, out int slot) ? slot : int.MaxValue).ToArray();
        var ledger = Ledger with { Entries = ids.Select((id, i) => new UniversalPlacementIdentity(id, i)).ToArray() };
        ledger.Validate();
        // The rows Randomize kept for its next objects go back too (they are no longer the level's).
        var scene = this with { Objects = live, Ledger = ledger, RandomObjectRows = null };
        scene.Validate();
        return (scene, Ledger.Entries.Count - ledger.Entries.Count);
    }

    /// <summary>What <see cref="FitSaveRows"/> did: the rows given back by deleted objects, the loose gems taken out and
    /// their worth, and how many objects are still too many (0: the scene fits).</summary>
    public sealed record SaveRowFit(SceneDocument Scene, int FreedRows, int RemovedGems, int RemovedTreasure, int StillOver);

    /// <summary>The scene made to fit <paramref name="room"/> save rows (the Fix It For Me repair of a level with more
    /// objects than its place in the game remembers): first the rows held by deleted objects are given back
    /// (<see cref="FreeRetiredSaveRows"/>); then, as far as still needed, loose gems are taken out, the least valuable
    /// first. A loose gem stands alone (nothing is linked to it); chests and what is in them, enemies, animals and
    /// everything else stay, so a level with too few loose gems still has objects over.</summary>
    public SaveRowFit FitSaveRows(int room)
    {
        var scene = this; int freed = 0;
        if (Ledger.Entries.Count > room && Ledger.Entries.Count > Objects.Count(o => !o.Value.IsRemoved)) (scene, freed) = FreeRetiredSaveRows();
        int over = scene.Ledger.Entries.Count - room;
        if (over <= 0) return new(scene, freed, 0, 0, 0);
        var gems = scene.Objects.Select((o, i) => (Object: o, Index: i))
            .Where(x => !x.Object.Value.IsRemoved && x.Object.Value.IsVisibleGem && !x.Object.Value.IsChestContent && !x.Object.Value.IsKey)
            .OrderBy(x => x.Object.Value.TreasureValue).ThenBy(x => x.Index).Take(over).Select(x => x.Object).ToList();
        if (gems.Count == 0) return new(scene, freed, 0, 0, over);
        var gone = gems.Select(g => g.Identity).ToHashSet(StringComparer.Ordinal);
        var ledger = scene.Ledger with { Entries = scene.Ledger.Entries.Where(e => !gone.Contains(e.Id)).Select((e, i) => new UniversalPlacementIdentity(e.Id, i)).ToArray() };
        ledger.Validate();
        var placed = scene.RandomObjects?.Where(id => !gone.Contains(id)).ToArray();
        var fitted = scene with { Objects = [.. scene.Objects.Where(o => !gone.Contains(o.Identity))], Ledger = ledger,
            RandomObjects = placed is { Length: > 0 } ? placed : null };
        fitted.Validate();
        return new(fitted, freed, gems.Count, gems.Sum(g => g.Value.TreasureValue), fitted.Ledger.Entries.Count - room);
    }

    public UniversalPlacementLedger ReconcileLedger(IReadOnlyList<Moby> mobys)
    {
        List<UniversalPlacementIdentity> rows = [.. Ledger.Entries];
        foreach (var m in mobys)
        {
            if (!m.IsAdded || m.CrossLevelRequiredExporterFeature != UniversalMobyExport.RequiredExporterFeature)
                throw new InvalidDataException("Fresh scene objects must carry an exact game-wide source template.");
            if (!rows.Any(r => r.Id == m.UniversalPlacementId)) rows.Add(new(m.UniversalPlacementId, rows.Count));
        }
        var ledger = Ledger with { Entries = rows }; ledger.Validate(); return ledger;
    }

    /// <summary>Authored faces in one scene (the compiled level holds at most 5,000 drawn faces).</summary>
    /// <summary>The game keeps one cache byte per drawn face in a 0x1C00-byte table (index 0 unused); its own
    /// levels use up to 7,167 faces (Dark Passage).</summary>
    public const int MaxSurfaces = 7167;
    /// <summary>The most faces a read-only view of another game's level holds (<see cref="ViewOnlyGame"/>).</summary>
    public const int MaxViewSurfaces = 16384;
    public void Validate()
    {
        if (SchemaVersion != 1 || !Guid.TryParseExact(Id,"N",out _) || string.IsNullOrWhiteSpace(Name) ||
            Surfaces.Count > (ViewOnlyGame == null ? MaxSurfaces : MaxViewSurfaces) || Objects.Count > 256 || Heading is < 0 or > 255 ||
            !TextTargetCatalog.IsSafeReplacement(Name,19))
            throw new InvalidDataException("Fresh scene document identity, surfaces or settings are invalid.");
        Ledger.Validate();
        TargetBinding?.Validate();
        // Create BIN compiles the world's homeworld on its template homeworld's slot (scratch images only); no other world
        // level takes a retail slot.
        bool templateHome = WorldLevelId == NewWorldDocument.Homeworld &&
            string.Equals(TargetBinding?.LevelKey, Spyro.Editor.Core.Exporting.NativeNewWorldExport.TemplateKey, StringComparison.OrdinalIgnoreCase);
        if (WorldLevelId is int world && (TargetBinding != null && !templateHome || !NewWorldDocument.IsWorldKey(NewWorldDocument.KeyFor(world), out _)))
            throw new InvalidDataException("A new world level is levels 70-74 and replaces no retail level.");
        if (SkySourceWadEntry is int sky && (sky is < 10 or > 78 || sky % 2 != 0))
            throw new InvalidDataException("The scene's sky source is not a retail level.");
        int saveCapacity = Ledger.SaveCapacity(TargetBinding?.NativePrefixRows ?? 0);
        if (Ledger.Entries.Count > saveCapacity)
            throw new InvalidDataException($"{Name} has {Ledger.Entries.Count} objects (deleted ones still count until ☰ › Free Deleted Objects' Save Rows…), " +
                $"but its place in the game remembers {saveCapacity}. Take {Ledger.Entries.Count - saveCapacity} out.");
        if (Surfaces.Select(s => s.Id).Distinct().Count() != Surfaces.Count || Objects.Select(o => o.Identity).Distinct().Count() != Objects.Count)
            throw new InvalidDataException("Fresh surfaces and objects require unique identities.");
        foreach (var s in Surfaces)
        {
            if (!Guid.TryParseExact(s.Id,"N",out _) || s.Vertices.Length is < 3 or > 4 || s.Color.A != 255)
                throw new InvalidDataException("An authored face has an invalid identity, vertex count or color.");
            foreach (var colors in new[] {s.NearColors,s.FarColors,s.DistantColors})
                if(colors != null && (colors.Length!=s.Vertices.Length || colors.Any(c=>c.A!=255)))
                    throw new InvalidDataException("Authored Gouraud color lanes must match their opaque vertices.");
            foreach (var v in s.Vertices) RequireCoordinate(v);
            if (s.Kind is { IsSupported: false })
                throw new InvalidDataException("An authored face has a ground kind the editor does not support.");
            if (s.Material is { SeeThrough: int blend } seeThrough && (blend is < 0 or > 3 || string.IsNullOrEmpty(seeThrough.Image) && !seeThrough.BlendAll))
                throw new InvalidDataException("A see-through face needs a picture of its own and a blend from 0 to 3.");
        }
        if (CustomSky is { } custom && (!Spyro.Editor.Core.Exporting.Spyro1SkyBlockAnalyzer.IsValidStandaloneSkyBlock(custom) ||
            System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(custom.AsSpan(8)) > 254))
            throw new InvalidDataException("The level's own sky is not a native sky block the game can draw.");
        RequireCoordinate(Spawn);
        foreach (var o in Objects) if (!Guid.TryParseExact(o.Identity,"N",out _)) throw new InvalidDataException("An authored object has no stable identity.");
        if (FarMeshes is { } farMeshes)
        {
            if (farMeshes.Select(m => m.Sector).Distinct().Count() != farMeshes.Count)
                throw new InvalidDataException("A sector has more than one distant mesh.");
            foreach (var m in farMeshes)
            {
                if (m.Vertices.Length == 0 || m.Colors.Length == 0 || m.Faces.Count == 0 || m.Colors.Any(c => c.A != 255))
                    throw new InvalidDataException("A distant mesh has no faces or an invalid colour.");
                foreach (var v in m.Vertices) RequireCoordinate(v);
                foreach (var f in m.Faces)
                    if (f.Corners.Length is < 3 or > 4 || f.Colors.Length != f.Corners.Length || f.Corners.Distinct().Count() != f.Corners.Length ||
                        f.Corners.Any(i => i < 0 || i >= m.Vertices.Length) || f.Colors.Any(i => i < 0 || i >= m.Colors.Length))
                        throw new InvalidDataException("A distant face has invalid corners or colours.");
            }
        }
        if (CollisionFaces is { } collisionFaces)
            foreach (var c in collisionFaces)
            {
                if (c.Vertices is not { Length: 3 or 4 } || c.Kind is { IsSupported: false })
                    throw new InvalidDataException("A collision-only face has an invalid vertex count or ground kind.");
                foreach (var v in c.Vertices) RequireCoordinate(v);
            }
        if (Portals is { } portals)
        {
            // A rebuilt homeworld's doorways lead where its original ones did; the new world's homeworld (70) leads to its
            // own levels (71-74) and back to a homeworld of the game (Create BIN checks it is the one the world is entered from).
            bool worldHome = WorldLevelId == NewWorldDocument.Homeworld && (TargetBinding == null || templateHome);
            if (!worldHome && (TargetBinding is not { LevelId: var home } || home % 10 != 0) ||
                portals.Select(p => p.DestinationLevelId).Distinct().Count() != portals.Count ||
                portals.Any(p => p.Heading is < 0 or > 255 || (worldHome
                    ? !NewWorldDocument.LevelSlots.Contains(p.DestinationLevelId) && p.DestinationLevelId is not (10 or 20 or 30 or 40 or 50 or 60)
                    : HomeworldPortalControlCatalog.All.All(d => d.DestinationLevelId != p.DestinationLevelId || d.HomeworldKey != TargetBinding!.LevelKey))))
                throw new InvalidDataException("Doorways belong to a rebuilt homeworld, one per level that homeworld's original portals lead to.");
            List<string> frameFaces = [];
            foreach (var p in portals)
            {
                RequireCoordinate(p.Position);
                if (p.Shape != null && DoorwayShapes.Find(p.Shape) == null)
                    throw new InvalidDataException($"A doorway has a shape this editor does not know ({p.Shape}).");
                if (p.Scale is float scale && (!float.IsFinite(scale) || scale < DoorwayShapes.MinScale || scale > DoorwayShapes.MaxScale))
                    throw new InvalidDataException("A doorway's size is outside what the editor allows.");
                if (p.Opening != null && (p.Shape == null || p.Opening.Any(o => !float.IsFinite(o.U) || !float.IsFinite(o.V) || Math.Abs(o.U) > 1024 || Math.Abs(o.V) > 1024)
                    || DoorwayShapes.Check([.. p.Opening.Select(o => ((double)o.U, (double)o.V))]) != null))
                    throw new InvalidDataException("A doorway's own opening is not one the game can draw.");
                frameFaces.AddRange(p.FrameFaces ?? []);
            }
            if (frameFaces.Distinct(StringComparer.Ordinal).Count() != frameFaces.Count || frameFaces.Any(id => !Guid.TryParseExact(id, "N", out _)))
                throw new InvalidDataException("A doorway's frame lists a face twice or a face of another doorway.");
        }
    }
    private static void RequireCoordinate(Vector3f v)
    {
        if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) || v.X < 0 || v.Y < 0 || v.Z < 0 || v.X > 16383 || v.Y > 16383 || v.Z > 16383)
            throw new InvalidDataException("Authored coordinates are outside the native level coordinate domain.");
    }
    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this, new JsonSerializerOptions { WriteIndented = true });
    public string Fingerprint() => Convert.ToHexStringLower(SHA256.HashData(Serialize()));
    public static SceneDocument Read(string path)
    {
        var d = JsonSerializer.Deserialize<SceneDocument>(File.ReadAllBytes(path)) ?? throw new InvalidDataException("Empty fresh scene."); d.Validate(); return d;
    }
    public async Task SaveAsync(string path)
    {
        Validate(); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".pending-" + Guid.NewGuid().ToString("N");
        try { await File.WriteAllBytesAsync(temporary,Serialize()); File.Move(temporary,path,true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
