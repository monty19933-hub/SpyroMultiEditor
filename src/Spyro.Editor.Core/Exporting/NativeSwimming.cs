using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>What <see cref="NativeSwimming.Install"/> did to one level: the level's new overlay, the bytes the swimming
/// code takes, and the memory left. <see cref="Update"/> is what the level's update binding points at now: the controller's
/// entry, or the save map's head in front of it (<see cref="NativeMobySaveMap.Head"/>) when the level's rows are saved
/// through a map.</summary>
public sealed record NativeSwimmingInstall(byte[] Overlay, uint Controller, uint CopyBuffer, int CodeBytes, long BytesLeft)
{
    public uint Update { get; init; } = Controller;
    /// <summary>The controller's late part (<see cref="NativeSwimming.ControllerParts"/>) that the level's particle update binding
    /// points at now; 0 when the level has none (his pitch and bob are then not drawn).</summary>
    public uint Late { get; init; }
}

/// <summary>Swimming in Spyro the Dragon for levels made for Spyro 2 or Year of the Dragon (the owner's rule: a level keeps
/// the swimming rule of the game it was made for; Spyro the Dragon's own levels never swim).
/// <list type="bullet">
/// <item>The importers mark the water their game lets Spyro swim in (the collision's water bit) with
/// <see cref="AuthoredSurfaceKind.SwimWater"/> (<see cref="MarkSwimWater"/>) and record the game in
/// <see cref="SceneDocument.SourceGame"/>.</item>
/// <item>At Create BIN (<see cref="Prepare"/>), in a level made for swimming, each swim-water face is drawn only (Spyro
/// passes through it; cut up close like the editor's own faces, so the water in front of Spyro is drawn over him) and a
/// swim floor lies <see cref="SwimDepth"/> units under it (an undrawn collision face with the swim-water record, native
/// type 3: the executable's ground handler, 0x80056F64, does nothing for type 3, so to the game it is plain ground). Spyro
/// on it is sunk to his shoulders in the drawn water; where the water is shallower than that he wades on the bottom. In
/// any other level swim water is <see cref="AuthoredSurfaceKind.Water"/> again: it costs a life, byte for byte as
/// before.</item>
/// <item>A controller (<see cref="ControllerCode"/>, about 2 KB) goes after the level's own code and runs in the level
/// update, before the player update, every frame of play (<see cref="Install"/>). On the swim floor: Spyro 2's surface
/// swimming speed, no charge, no flame, his stroke for his walk and run and a slow paddle floating still
/// (<see cref="StrokeAnimation"/>), the camera kept over the water; ✕ jumps out with a full jump (as in Spyro 2, so a tap reaches a bank); □ dives where the water is deep
/// enough (as in Spyro 2, whose Moneybags lesson is not needed here): under the water at once, then a plunge that eases to
/// his depth. Under water Spyro is in the glide (states 15/23: the game's own glide physics move him along his facing with
/// the level's collision, ←→ turn him, never banking like a glider): ✕ swims and □ swims fast with his stroke, neither lets
/// him drift slowly to a near stop, paddling, and gently up, ↑ takes him deeper, ↓ up; he keeps clear of the bed (rising with it up a shore), slides along the water's
/// edges, and the camera stays under the swim floor with him. Reaching the surface puts him back on the swim floor with the
/// camera over the water, and ✕ held from the swim jumps only once it is let go.</item>
/// </list>
/// The level's controller selects the surface motion before the player's collision steps and draws the appropriate
/// pose afterwards. The native movement entry uses its original routine when a level has no active swimmer.
/// The water is clear (<see cref="ClearWater"/>: see-through, the bed under it tinted), splashes, takes a fall in softly, and
/// Spyro treads water, pitches and bobs as Spyro 2's swimmer (2026-11-29). With Spyro 2's own swims moved onto his body
/// (<see cref="NativeSwimAnimations"/>, added at Create BIN with a Spyro 2 disc) the controller chooses which (<see cref="WantOffset"/>)
/// and its late part plays it; without them his own stroke and fall stand in. Since 2026-11-30 the camera follows him as Spyro 2's
/// (<see cref="CameraFollow"/>), his splashes and strokes are heard (<see cref="SplashSound"/>), bubbles rise and the screen is
/// tinted under the water (<see cref="Bubbles"/>), the world's levels hook the late part in at play (<see cref="RuntimeChain"/>),
/// and a random level's lava and ooze move as the water does (<see cref="LiquidsMove"/>).</summary>
public static partial class NativeSwimming
{
    /// <summary>The games whose levels swim (<see cref="SceneDocument.SourceGame"/>).</summary>
    public const string Spyro2 = "Spyro 2", YearOfTheDragon = "Year of the Dragon";

    /// <summary>How far (editor units) the swim floor lies under the drawn water: Spyro's position, 22 units above his feet,
    /// is then 2 above the water, as Spyro 2 keeps it (measured: 266-426 world units above the water, bobbing, while he swims
    /// on it; 360 above the ground when he stands); Spyro 2's swim animation lowers his body, Spyro the Dragon's walk does
    /// not, so his legs are under the water and his back and head above it.</summary>
    public const float SwimDepth = 20;
    /// <summary>Water faces steeper than this (the cosine of their slope) are no swim floor (falls and splashes): drawn only.</summary>
    public const float FlatWater = 0.9f;

    // ---- What the controller does (world units; speeds in the game's own speed units, 0x80078B70) ----
    /// <summary>The speed the surface swim is held to before the player update adds its step (640 a step while running):
    /// Spyro 2's surface swimming speed, 2,394, about half the run's 4,608 (both games' run measured the same: 4,608, 72
    /// world units a frame).</summary>
    public const int SwimSpeed = 2394 - 640;
    private const int SurfaceCruiseSpeed = 2394, SurfaceAcceleration = 192, SurfaceDrag = 64, SurfaceThrustAngle = 512,
        SurfaceStickSpeedPerUnit = 19;
    private const uint CurrentPhysicsPad = 0x800757E0, GroundSteeringHeading = 0x80078B24, SpyroYaw = 0x80078A66,
        NativeSquareRoot = 0x80017A38;
    /// <summary>Under water (the flight's glide physics adds 128 a step): ✕ swims at Spyro 2's 3,584, □ at its 7,168.</summary>
    public const int DiveSpeed = 3584 - 128, DashSpeed = 7168 - 128;
    /// <summary>The glide physics' vertical speed (0x80078B6C, 1/32 world unit a step of two frames) loses this a step:
    /// the controller adds it back so Spyro stays at his depth, and takes <see cref="DiveVertical"/> for ↑ (deeper, about 4
    /// units a step: at 2.9 a swimmer passed over treasure in a small lake's deep middle before he was down to it).</summary>
    public const int FlightFall = 128, DiveVertical = 2400;
    /// <summary>↓ under water raises Spyro this much a frame (world units); so does the bed coming up under him.</summary>
    public const int RiseStep = 24;
    /// <summary>Under water without ✕ or □ his step is cut to 1/2^<see cref="DriftShift"/>: the glide's least speed (about
    /// 2 units a frame) kept him moving, so he could not stop over treasure and passed over a small lake's deep middle
    /// before he was down to it.</summary>
    public const int DriftShift = 2;
    /// <summary>The camera collides with the swim floor from above like any floor (from below it passes up through it), and it
    /// places itself round Spyro by its own angles (0x80076E28 its mode; wanted and current pitch 0x80076E34 and 0x80076E4C, 4,096
    /// a turn; 0x80076DF8 its position, 0x80076E04 where it goes). Under water it is held as Spyro 2's (<see cref="CameraFollow"/>):
    /// behind him, its pitch from his, down through the swim floor where it wants to be; <see cref="CameraPitchHigh"/> is the
    /// surface's own pitch (looking down about 14 degrees). (Until 2026-11-30 a dive put it right under him and it swung round
    /// him looking up, and coming up right over him looking down: the owner's "over his back".)</summary>
    public const int CameraPitchHigh = 160;
    /// <summary>A dive takes Spyro this far under the swim floor at once (from standing on it, 26 units: his body goes under
    /// the water it was half in), then plunges for <see cref="PlungeFrames"/> frames, fast at first and easing, to about
    /// 17 units under it, as Spyro 2's dive lunges down. Only where the bottom is at least <see cref="DiveMinDepth"/> under the
    /// swim floor (looked for down to <see cref="DeepSearch"/>; no bottom found: no dive, so Spyro never dives out of the
    /// level).</summary>
    public const int DiveCross = 96, PlungeFrames = 10, PlungeShift = 8, DiveMinDepth = 800, DeepSearch = 0x2000;
    /// <summary>Under water, Spyro comes up onto the swim floor once his position is this close under it (26 units up: his
    /// head was at the water already).</summary>
    public const int SurfaceReach = 64;
    /// <summary>The most the rendered swimmer rises per update as his collision position moves onto the swim floor.</summary>
    internal const int SurfaceRiseStep = 64;
    /// <summary>Under water Spyro keeps this far over the bed under him, rising with it (up to <see cref="BedRise"/> a step)
    /// where it comes up to a shore: the glide ends on its own about 31 units over the ground (measured), which dropped him
    /// out of the swim into a fall or a walk along the bottom, and the camera with it into the fall's, from straight above.
    /// (A dive's plunge stops there too where the water is not much deeper than <see cref="DiveMinDepth"/>.)</summary>
    public const int BedClearance = 640, BedRise = 128;
    /// <summary>Treasure under the water floats this far (editor units) over the bed (Random objects' gems on a lake's or
    /// the sea's deep floor): a swimmer keeps <see cref="BedClearance"/> (40 units) over the bed, and a gem on it was out of
    /// his reach (measured: collected 20 units under him, not 40).</summary>
    public const float TreasureOverBed = 24;
    /// <summary>Spyro counts as on the swim floor while his position is less than this above it (he stands 352 above).</summary>
    public const int OnFloorHeight = 0x200;
    /// <summary>While Spyro stays within this height of the swimming stance, check for water directly beneath him
    /// when the movement floor resolves to the bank.</summary>
    public const int EdgeHold = 64;
    /// <summary>The button that dives (pressed this frame, 0x80077378): Spyro 2's own (<see cref="Spyro2DiveButtonName"/>).</summary>
    public const int DiveButton = 0x80;
    public const string Spyro2DiveButtonName = "Square";
    // Digital steering ramps to the rates measured under water in Spyro 2, in 4,096 units per turn.
    internal const int SwimTurnLeft = 38, SwimTurnRight = -40, SwimTurnAcceleration = 10;
    private const uint GlideStickX = 0x800758A0, PhysicsPadRecords = 0x800773BC;
    private const uint PadType = 0x80077384, LeftStick = 0x8007738E, AngleSin = 0x80016C58, AngleCos = 0x80016CB0;
    private const int StickAxisStep = 16, StickReleaseStep = 32, StickPitchLimit = 800;
    private const int SwimStickPitch = 1, SwimButtonPitch = 2;
    private const int SwimAcceleration = 2 * 576, SwimDeceleration = 2 * 48, GlideMinimumSpeed = 1920;
    private const int GlideMaximumFall = 1920;
    private const int GlideRatioShift = 8, FullGlideRatio = 1 << GlideRatioShift;
    private const int PhysicsPadStride = 24, PadDirectionByte = 5, PadDirectionMask = 0xF0, PadLeftStick = 22;
    private const int AnalogPadType = 3, StickCenter = 127, NeutralStick = StickCenter | (StickCenter << 8);
    private const int ButtonSquare = 0x80, ButtonCross = 0x40, ButtonCircle = 0x20, ButtonTriangle = 0x10, ButtonUp = 0x1000, ButtonRight = 0x2000,
        ButtonDown = 0x4000, ButtonLeft = 0x8000;

    // ---- How he looks: Spyro the Dragon's own animations (no new pieces; the state table is never changed) ----
    /// <summary>The stroke: the charge's stretched run (animation 12, in every level), body flat and head forward with his
    /// legs kicking, is all he shows in the water: swimming on the surface, floating still on it (a slow paddle), and under
    /// it for ✕, □ and drifting. The owner: "when spyro is swimming in the first game he is like flying" (under water he
    /// showed the glide, 16 and 24, wings spread, and banked into turns like a glider).</summary>
    public const int StrokeAnimation = 12, GlideAnimation = 16, SlowGlideAnimation = 24;
    /// <summary>The animations the surface stroke stands in for: walk start, run, stop, walk (frames 0-20, within the
    /// stroke's 22) while he moves; standing and its two waiting fidgets while he floats (their frames start the stroke over).</summary>
    internal static readonly int[] SurfaceMoves = [1, 2, 4, 22], SurfaceStill = [0, 19, 40];
    /// <summary>The stroke's playing speeds (0x80078AB0; the charge plays at 4): swimming on the surface, floating, ✕ and □
    /// under water, drifting under water.</summary>
    public const int SurfaceStrokeSpeed = 5, FloatStrokeSpeed = 1, SwimStrokeSpeed = 6, DashStrokeSpeed = 11, DriftStrokeSpeed = 2;
    /// <summary>The early-only controller's upward drift per step, in world units.</summary>
    public const int DriftRise = 6;
    /// <summary>Treading water: the fall's kicking legs (animation 6, in every level), floating still on the surface and drifting
    /// under it, his body upright as Spyro 2's treads (the owner: "He seems still" with the stroke at a crawl), at
    /// <see cref="TreadSpeed"/>; the stroke (<see cref="StrokeAnimation"/>) is his swimming, on the surface and under it.</summary>
    public const int TreadAnimation = 6, TreadSpeed = 3;
    /// <summary>A fall or jump into deep water (the owner: landing in it "stops Spyro dead") goes under with the dive's plunge and
    /// comes up again by itself this much a step (world units), unless ✕, □, ↑ or ↓ take over the swim.</summary>
    public const int EntryRise = 40;
    /// <summary>The water's splash: Spyro the Dragon's own (class 0x1DD, the one he makes falling into water; its models come with
    /// the level, <see cref="Universal.UniversalLiquidSplashes"/>), made where Spyro is through the level's own spawn routine
    /// (its address at <see cref="SpawnRoutine"/>; a0 the class, a1 0, as the executable does at 0x8003FB04) when he falls or
    /// jumps into the water from outside. Without the late renderer it also supplies the other swim splashes.</summary>
    public const int SplashClass = 0x1DD;
    internal const uint SpawnRoutine = 0x800758CC;
    /// <summary>His body's pitch (0x80078A65, 256 a turn; the game draws him with it, and the glide sets it level every step):
    /// set after the game has moved him (the level's particle update, 0x800756BC, which the main loop calls after the player
    /// update, chained to the controller's <c>late</c> part) and put back before the game moves him again, so it changes only how
    /// he looks. A dive pitches him nose down (<see cref="DivePitch"/>); under water he points the way he climbs or sinks
    /// (<see cref="PitchPerRise"/> a world unit a step, at most <see cref="PitchMost"/>), and he rocks with his stroke
    /// (<see cref="Rock"/>, a step of the rhythm's 32); on the surface he bobs (<see cref="BobHeight"/>) and rocks. A positive
    /// pitch lifts his nose.</summary>
    public const int DivePitch = -50, PitchPerRise = 1, PitchMost = 36, Rock = 1, BobHeight = 3, SurfacePitch = 10;
    // 4,096 units per turn, recorded on every physics update of a deliberate dive in Summer Forest.
    internal static readonly int[] DivePitchFrames = [0, -61, -126, -195, -268, -347, -431, -521, -619, -725, -800];
    // World-space descent from an idle surface dive in Summer Forest, one sample per 30 Hz update.
    internal static readonly int[] DiveDepthFrames =
        [0, 0, 2, 8, 22, 45, 80, 129, 196, 281, 382, 485, 585, 680, 772, 860, 943, 1022, 1098, 1170, 1238, 1303, 1364, 1397];
    private const int DiveDepthRelease = 4;
    internal const int UnderwaterPitchDecay = 29, UnderwaterPitchShift = 10;
    // The fallback clock includes the dash's opening poses and time to blend into them.
    // A held dash repeats the six two-update power poses.
    internal const int DashCycleUpdates = 12, FirstDashUpdates = 18 + 8;
    /// <summary>Delay before treading when the controller is using the fallback movement path.</summary>
    public const int DriftToIdle = 24;
    internal const uint SpyroPitch = 0x80078A65, ParticleUpdateGlobal = 0x800756BC, LookHideFlag = 0x80075814;

    // ---- What he hears and sees in the water (2026-11-30) ----
    /// <summary>Spyro the Dragon's own water splash (global sound 0x1D, the one the game plays when he falls into water; every
    /// level's sound bank has it, the same in all 35), played with the game's sound call (<see cref="PlaySound"/>: its descriptor
    /// read from the level's sound map <see cref="SoundMap"/> as the game reads it, a one-off at Spyro, the volume and pitch set
    /// through the call's own overrides <see cref="SoundOverride"/>) with each splash (<see cref="SplashClass"/>): a deeper one as
    /// he dives (<see cref="DiveVolume"/>, <see cref="DiveSoundPitch"/>), a lighter one as he comes up; and quieter for his strokes:
    /// on the surface a light paddle (<see cref="StrokeVolume"/>, <see cref="StrokePitch"/>), under the water a muffled one, once a
    /// stroke of Spyro 2's swims (or every <see cref="StrokeTicks"/> steps with his own moves), as Spyro 2's swimmer is heard about
    /// once a stroke (measured in its film: a stroke sound every 1.4 s on the surface).</summary>
    public const int SplashSound = 0x1D, StrokeVolume = 0x0A00, StrokePitch = 0x0B00, UnderStrokeVolume = 0x0900, UnderStrokePitch = 0x0500,
        DiveVolume = 0x2C00, DiveSoundPitch = 0x0680, SurfaceSoundPitch = 0x0900, StrokeTicks = 40;
    internal const uint PlaySound = 0x80055A78, SoundMap = 0x800761D4, SoundOverride = 0x800761DC, SoundVolume = 0x800761E8, SoundPitch = 0x800761F4;
    internal const uint StopSound = 0x80056200, SoundVoices = 0x80075F30;
    private const int LegacySwimSoundMode = 4, PreserveCueVolume = 16;
    internal const int Ripples = 2, RippleSides = 8, RipplePacketWords = 4, RippleFrames = 28, IdleRippleInterval = 40, RippleStart = 112, RippleSpread = 12;
    internal const int DiveSprayTicks = 12, DiveSprayCount = 12, SprayPacketWords = 4;
    internal const int JumpSprayCount = 10, LandingSprayCount = 16, JumpSprayTicks = 11, LandingSprayTicks = 17;
    internal const int JumpSpray = 1, LandingSpray = 2;
    // Summer Forest's deliberate dive throws two low fans close to the surface.
    internal static readonly (int Side, int Forward, int Height, int Size)[] DiveSpray =
    [
        (-100, 14, 22, 4), (-128, -26, 36, 3), (-142, 35, 24, 3),
        (-165, -14, 16, 4), (-116, -72, 43, 2), (-178, 48, 31, 2),
        (99, 24, 20, 4), (124, -33, 34, 3), (145, 38, 26, 3),
        (156, -8, 18, 4), (120, -66, 40, 2), (182, 54, 29, 2),
    ];
    // Summer Forest emits six close foam specks and four outward drops on takeoff.
    // Summer Forest uses the same six foam specks and ten outward drops on landing or resurfacing.
    internal static readonly (int Side, int Forward, int Height, int Size)[] JumpSprayPoints =
    [
        (-51, 20, 18, 5), (-28, -48, 4, 6), (-64, -12, 23, 4),
        (30, 44, 14, 5), (55, -34, 7, 6), (64, 8, 28, 4),
        (-122, 39, 13, 3), (-96, -68, 33, 4), (113, -59, 22, 4), (101, 70, 32, 3),
    ];
    internal static readonly (int Side, int Forward, int Height, int Size)[] LandingSprayPoints =
    [
        (-61, 21, 17, 6), (-31, -52, 4, 7), (-58, -14, 32, 5),
        (27, 50, 14, 6), (58, -24, 3, 7), (64, 7, 27, 5),
        (-117, 41, 14, 4), (-90, -60, 34, 4), (123, -59, 20, 4), (114, 63, 29, 3),
        (-165, 62, 29, 3), (-139, -89, 43, 3), (-76, 84, 39, 4),
        (158, -80, 46, 4), (145, 75, 39, 3), (71, -101, 32, 4),
    ];
    /// <summary>When Spyro treads underwater he occasionally exhales a bubble. This pool also holds the
    /// rising bubbles in older exports. While the
    /// camera is under the water the whole screen is tinted as water: red taken away (<see cref="TintTaken"/>) and a quarter of a
    /// light blue added (<see cref="TintAdded"/>), as Spyro 2's screen is tinted under its water (Spyro the Dragon has neither).
    /// Bubbles go into the scene's depth buckets with its ordinary particles. The tint and waterline effects use the
    /// next frame's overlay list (at <see cref="FrameList"/> in its <see cref="FrameBuffers"/> entry), before the HUD.</summary>
    public const int Bubbles = 8, BubbleBytes = 16, BubbleBurst = 5, BubbleEvery = 7, BubbleRise = 12, BubbleLife = 54, BubbleFromBody = 60;
    public static readonly (int R, int G, int B) TintTaken = (28, 14, 0), TintAdded = (40, 88, 136);
    internal const uint Project = 0x80017AA4, Random = 0x8006272C, FrameBuffer = 0x80075888;
    internal const uint SparxMoby = 0x80075898;
    internal const int SparxClass = 0x78, SparxBubbleRimWords = 28, SparxBubbleGlintWords = 6;
    internal const int SparxBubbleDiveDepth = 300, SparxBubbleGrowTicks = 8;
    internal const int UnderwaterTintClearance = 16;
    private const uint ShadedPolyline = 0x5A000000, TranslucentPolyline = 0x4A000000, PolylineEnd = 0x50005000;
    // Screen-facing positions in 32nds of the radius, with light strongest across the top of the bubble.
    private static readonly (int X, int Y, uint Rgb)[] SparxRim =
    [
        (0, -32, 0xF3DCA5), (16, -28, 0xBA9970), (28, -16, 0x866346), (32, 0, 0x6F5034),
        (28, 16, 0x65452E), (16, 28, 0x82663E), (0, 32, 0xA58759), (-16, 28, 0x9E8058),
        (-28, 16, 0x775D3D), (-32, 0, 0x94714A), (-28, -16, 0xC6A67B), (-16, -28, 0xF5E8C1),
        (0, -32, 0xF3DCA5),
    ];
    internal static readonly uint[] FrameBuffers = [0x80076EE0, 0x80076F64];
    internal const int FrameList = 0x78;
    /// <summary>The camera under the water as Spyro 2's (measured in its pool, 2026-11-30): it stays behind him and looks down on him
    /// as he dives nose down, up at him as he climbs nose up: its pitch (0x80076E4C, 4,096 a turn) eases (1/2^<see cref="CameraEase"/>
    /// of the way a step) toward the surface's own (<see cref="CameraPitchHigh"/>) less <see cref="CameraFollow"/> for each step of
    /// his pitch (Spyro 2: nose down 49 degrees, it looks down 44; nose up 67, up 35), between <see cref="CameraPitchBottom"/> and
    /// <see cref="CameraPitchTop"/>; it passes down through the swim floor where it wants to go (from above it would rest on it; it
    /// passes up by itself), so as he dives it stays over the water a moment and follows him under. Before, a dive put it right under
    /// him and it swung round him looking up. Coming up it is put at the surface behind him (toward where it was, at most
    /// <see cref="CameraBehind"/> away, over open water; before: right over him, looking down), from where it rises to its place.</summary>
    public const int CameraFollow = 10, CameraEase = 3, CameraPitchTop = 560, CameraPitchBottom = -300, CameraBehind = 700, CameraOverWater = 160;
    /// <summary>Going down through the swim floor the camera is kept <see cref="CameraThrough"/> clear of the floor's plane.</summary>
    public const int CameraThrough = 40;
    /// <summary><see cref="ControllerParts"/>' particle update for a level whose particle update can't be bound to the late part (the
    /// world's levels, 70-74: the level window keeps only their copy buffer, initializer and update): the controller hooks the late
    /// part into it at play, keeping the level's own to go on to (<see cref="ChainOffset"/>); every level's initializer sets it again
    /// as the next level loads.</summary>
    public const uint RuntimeChain = 1;

    // ---- USA game addresses ----
    internal const uint SpyroRoll = 0x80078A64, GameState = 0x800757D8, SpyroZ = 0x80078A60, MovementState = 0x80078AD0, FloorZ = 0x80078AF8,
        FloorFlag = 0x80075718, SpecialTable = 0x800785B8, Speed = 0x80078B70, VerticalSpeed = 0x80078B48,
        Pressed = 0x80077378, Held = 0x80077380, SetState = 0x8003EA68, FlightVertical = 0x80078B6C,
        SpyroX = 0x80078A58, FloorSearch = 0x8004D5EC, GlideAirTime = 0x80078B80, StateTimer = 0x80078AD8, CameraZ = 0x80076DF8 + 8,
        CameraWorkZ = 0x80076E04 + 8, CameraPitchWanted = 0x80076E34, CameraPitchNow = 0x80076E4C, AnimationNow = 0x80078A70, AnimationNext = 0x80078A71, FrameNow = 0x80078A76, FrameNext = 0x80078A77,
        AnimationSpeed = 0x80078AB0, Heading = 0x80078B74, PlayerPackage = 0x80076378, StateAnimations = 0x8006C470, AnimationRecords = 0x8006C4A0,
        AnimationPhase = 0x80078A7C, PoseChange = 0x80078AAC, PoseShown = 0x80078AB4;
    /// <summary>Spyro 2's swims' ids lie in 39-44 (<see cref="NativeSwimAnimations.Ids"/>).</summary>
    private const int SwimIdsFirst = 39, SwimIdsLast = 44;
    /// <summary>A swim for the late part to play: its id and its speed.</summary>
    /// <summary>Movement states: 6 falling, 29-31 losing a life; 15 the glide and 23 its slow part (both run the glide
    /// physics, 0x80045230, as the flight states 32-34 do, and show the resident airborne clips 16 and 24); in the air 5, 6,
    /// 15, 16, 23; 1, 2 and 21 start to walk, run and walk.</summary>
    internal const int StandState = 0, JumpState = 5, HurtState = 14, GlideState = 15, SlowGlideState = 23, FirstDyingState = 29;
    internal static readonly int[] MovingStates = [1, 2, 4, 21], StillStates = [0, 18, 39];
    /// <summary>Spyro's position above the floor he stands on (world units).</summary>
    internal const int StandHeight = 352;
    /// <summary>The drawn water over the swim floor (world units).</summary>
    internal const int WaterOverFloor = (int)(SwimDepth * 16);
    private static readonly int[] AirStates = [5, 6, 15, 16, 23];
    /// <summary>The swim-water record's native type (the executable ignores it).</summary>
    public const int SwimRecordType = 3;

    // Controller data (in the overlay, after the code; zero when the level loads): mode, swim floor height, the last place
    // under water (x, y), ✕ held from the swim (no jump until it is let go), frames since the dive, fallen in (coming up by
    // himself), and the late part's: his pitch, the game's own pitch it replaced (bit 8: replaced), the bob added to his height,
    // the rhythm's frame, his height at the last frame.
    internal const int ModeOffset = 0, FloorOffset = 4, LastXOffset = 8, LockOffset = 16, TimerOffset = 20, EntryOffset = 24, PitchOffset = 28,
        SavedPitchOffset = 32, BobOffset = 36, PhaseOffset = 40, LastZOffset = 44, WantOffset = 48, PlayOffset = 52, DriftOffset = 60,
        LastFrameOffset = 64, StrokeTimerOffset = 68, BubbleTimerOffset = 72, ChainOffset = 76, PrimCursorOffset = 80, PrimFirstOffset = 84, PrimLastOffset = 88,
        NextListOffset = 92, PrimAreaOffset = 96, BubblesOffset = 100,
        ScratchOffset = BubblesOffset + Bubbles * BubbleBytes, ScratchBytes = 32,
        AnimationPlanOffset = ScratchOffset + ScratchBytes, SplashDescriptorOffset = AnimationPlanOffset + 4, PaddleDescriptorOffset = SplashDescriptorOffset + 4,
        DashDescriptorOffset = PaddleDescriptorOffset + 4, WaterJumpDescriptorOffset = DashDescriptorOffset + 4, DiveDescriptorOffset = WaterJumpDescriptorOffset + 4,
        DashTicksOffset = DiveDescriptorOffset + 4, UnderThrustOffset = DashTicksOffset + 4,
        SplashPitchOffset = UnderThrustOffset + 4, RippleTimerOffset = SplashPitchOffset + 4, RipplesOffset = RippleTimerOffset + 4,
        ShoreKindOffset = RipplesOffset + Ripples * 16, ShoreStepOffset = ShoreKindOffset + 4, ShorePendingOffset = ShoreStepOffset + 4,
        ShoreLastOffset = ShorePendingOffset + 4, ShoreFromOffset = ShoreLastOffset + 16, ShoreRestoreOffset = ShoreFromOffset + 16,
        SwimLoopWantedOffset = ShoreRestoreOffset + 16, SwimLoopWasWantedOffset = SwimLoopWantedOffset + 4,
        DiveVoiceOffset = SwimLoopWasWantedOffset + 4, TurnRateOffset = DiveVoiceOffset + 4,
        TurnHeldOffset = TurnRateOffset + 4, BankOffset = TurnHeldOffset + 4, BankVelocityOffset = BankOffset + 4,
        TurnPadOffset = BankVelocityOffset + 4, SavedStickOffset = TurnPadOffset + 4,
        AnalogSwimOffset = SavedStickOffset + 4, StickPitchAxisOffset = AnalogSwimOffset + 4,
        AnalogSwimSpeedOffset = StickPitchAxisOffset + 4, AnalogGlideRatioOffset = AnalogSwimSpeedOffset + 4,
        DiveOriginOffset = AnalogGlideRatioOffset + 4, DiveBubblesOffset = DiveOriginOffset + 4,
        DiveSprayOrigin = DiveBubblesOffset + 4, DiveSprayAge = DiveSprayOrigin + 12,
        DiveSpraySin = DiveSprayAge + 4, DiveSprayCos = DiveSpraySin + 4,
        SprayTexturePaletteOffset = DiveSprayCos + 4, SprayTexturePageOffset = SprayTexturePaletteOffset + 4,
        SprayKindOffset = SprayTexturePageOffset + 4,
        PitchFineOffset = SprayKindOffset + 4, SurfaceRiseOffset = PitchFineOffset + 4, SurfaceSplashOffset = SurfaceRiseOffset + 4,
        SwimDrawHeightOffset = SurfaceSplashOffset + 4, WaterJumpPendingOffset = SwimDrawHeightOffset + 4,
        WaterReentryDescriptorOffset = WaterJumpPendingOffset + 4, DataBytes = WaterReentryDescriptorOffset + 4;
    private const int EntryFromAir = 1, EntryAfterJump = 2, ReentryDepth = SurfaceReach + 8, ReentryPlungeStart = PlungeFrames - 2;
    // Summer Forest's passive entry after a high drop. One sample per world update, measured from the waterline.
    internal static readonly short[] AirLandingHeights =
    [
        -48, -8, -12, -20, -24, -24, -11, 9, 31, 61, 93, 125, 158,
        188, 217, 247, 269, 292, 307, 322, 333, 341, 346, 348, 352, 349,
    ];
    /// <summary>The swim the controller wants played (<see cref="WantOffset"/>: its animation id, or 0), and how the late
    /// part plays it (<see cref="PlayOffset"/>: bytes of the animation and frame drawn and
    /// the next ones, and the blend between them, as the game's own fields 0x80078A70-0x80078A7E).</summary>
    internal const int PlayCur = PlayOffset, PlayNext = PlayOffset + 1, PlayCurFrame = PlayOffset + 2, PlayNextFrame = PlayOffset + 3,
        PlayPhase = PlayOffset + 4, SurfacePaddleOffset = PlayOffset + 6, SparxBubbleAge = PlayOffset + 7;
    private const int AirLandingTickOffset = AnimationPlanOffset + 1, PreviousMovementOffset = AnimationPlanOffset + 3;
    internal const int PlayElapsed = AnimationPlanOffset + 2;
    internal const int SwimBlendTicks = 4;
    // The surface and the dive use these words in separate modes. Each transition resets its motion.
    private const int SurfaceSpeedOffset = LastXOffset, SurfaceInputOffset = LastXOffset + 4, SurfaceHeadingOffset = TurnRateOffset;
    /// <summary>With the late part, after <see cref="DataBytes"/>: the water's light (<see cref="MaxShimmer"/>), then the kind of liquid each
    /// of the level's materials draws (<see cref="LiquidKinds"/>, written at Create BIN).</summary>
    internal const int ShimmerScanned = 0, ShimmerCount = 4, ShimmerFrame = 8, ShimmerTable = 12, ShimmerKinds = ShimmerTable + MaxShimmer * 8,
        ShimmerBytes = ShimmerKinds + Materials;
    internal const int ShimmerScannedOffset = DataBytes + ShimmerScanned, ShimmerCountOffset = DataBytes + ShimmerCount, ShimmerFrameOffset = DataBytes + ShimmerFrame,
        ShimmerTableOffset = DataBytes + ShimmerTable, KindsOffset = DataBytes + ShimmerKinds;
    // Frame packets are only allocated with the late renderer. Physics-only controllers
    // keep the same offsets without taking memory for GPU packets they cannot write.
    internal const int PrimAreasOffset = DataBytes + ShimmerBytes;
    private const int LegacyPrimAreaBytes = 1152;
    private const int TintPacketWords = 14, DrawModePacketWords = 2;
    private const int RippleRingPacketWords = 1 + RippleSides * (RipplePacketWords - 1);
    // Only the tint, two wakes and one splash use this list. Breath and Sparx draw with the scene.
    internal const int PrimAreaBytes = 4 * (TintPacketWords + 3 * DrawModePacketWords
        + Ripples * RippleRingPacketWords + LandingSprayCount * NativeSwimSpray.PacketWords);
    private const uint ScheduledLayoutMagic = 0x31574D53; // SMW1
    private const uint CompactLayoutMagic = 0x32574D53; // SMW2
    private const uint InterruptionLayoutMagic = 0x33574D53; // SMW3
    private const uint PauseAudioLayoutMagic = 0x34574D53; // SMW4
    private const uint ShoreContactLayoutMagic = 0x35574D53; // SMW5
    private const uint CachedGlobalsLayoutMagic = 0x36574D53; // SMW6
    private const uint ShoreFootprintLayoutMagic = 0x37574D53; // SMW7
    // Controller features stored with the shimmer slot count.
    private const uint CrossPressFilterFlag = 1u << 16;
    private const uint TrackDiveFloorFlag = 1u << 17;
    private const uint SwimViewFlag = 1u << 18, OwnPoseFlag = 1u << 19;
    private const int DiveFloorStep = 64; // Four editor units per movement update.
    private const int ControllerLayoutAt = 0x40;
    private static int ShimmerKindsAt(int at, int slots) => at + ShimmerTable + slots * 8;
    internal static int FramePacketsAt(int slots) => ShimmerKindsAt(DataBytes, slots) + Materials;
    /// <summary>The 7-bit material indexes. Index 127 is usable for opaque faces only (adding transparency gives the untextured sentinel).</summary>
    public const int Materials = 128;
    /// <summary>The water's moving light (the owner: "the water doesnt have any animation in spyro 1 either"; Spyro the Dragon's
    /// own water doesn't change from frame to frame either, measured in Artisans: no texture, palette or terrain changes): the
    /// late part moves light across the level's liquid faces. On the first frame of play it finds them in the level's sectors (the
    /// sector list at <see cref="SectorList"/>, each sector's near colour tables and faces as NativeAuthoredMeshRenderer lays
    /// them out) and keeps up to <see cref="MaxShimmer"/> colours (where each lies, its own colour and its place in the wave);
    /// each frame it scales each colour. On swimmable water, intersecting waves also brighten the crests.</summary>
    public const int MaxShimmer = 512, ShimmerDepth = 32;
    internal const byte SwimLight = 4;
    internal const uint SectorList = 0x800785A8;
    internal const int ModeDry = 0, ModeSurface = 1, ModeDive = 2;

    /// <summary>The most memory the swim controller takes after a level's code (its code with the late part and data, the save
    /// map's head and the sign marker in front of it, alignment): what a level that swims needs over its composition.</summary>
    public static int RoomNeeded { get; } = ControllerRoom(MaxShimmer);

    /// <summary>The controller allowance for a composed level and its prepared material table.</summary>
    public static int RoomNeededFor(byte[] levelData, byte[]? kinds)
    {
        int slots = SwimShimmerSlots(levelData, kinds);
        return slots == MaxShimmer ? RoomNeeded : ControllerRoom(slots);
    }

    private static int ControllerRoom(int shimmerSlots)
    {
        int Size(uint chain) => ControllerParts(0x80080000, 0x80010000, chain, schedule: true, shimmerSlots: shimmerSlots, cacheGlobals: true).Code.Length;
        return Math.Max(Size(0x80010004), Size(RuntimeChain)) + NativeMobySaveMap.HeadBytes + 12 + 32;
    }

    /// <summary>Whether a level made for <paramref name="game"/> swims.</summary>
    public static bool MadeForSwimming(string? game) => game is Spyro2 or YearOfTheDragon;

    public static bool HasSwimWater(SceneDocument doc) =>
        doc.Surfaces.Any(s => s.Kind == AuthoredSurfaceKind.SwimWater) || (doc.CollisionFaces?.Any(f => f.Kind == AuthoredSurfaceKind.SwimWater) ?? false);

    /// <summary>The level with its swim water drained (the owner's choice for a level made for a game where Spyro swims):
    /// the swim-water faces and swim-water collision go, so Spyro walks on the floors under them (pools become dips; their
    /// sides may be too steep to climb out of in places). Water that sinks Spyro or kills him stays.</summary>
    public static SceneDocument Drain(SceneDocument doc)
    {
        if (!HasSwimWater(doc)) return doc;
        var swim = AuthoredSurfaceKind.SwimWater;
        return doc with
        {
            Surfaces = [.. doc.Surfaces.Where(s => s.Kind != swim)],
            CollisionFaces = doc.CollisionFaces is { } faces ? [.. faces.Where(f => f.Kind != swim)] : null,
        };
    }

    /// <summary>Whether the level keeps a swimming rule: it was made for a game where Spyro swims, or it is a random level
    /// made with swimming (<see cref="SceneDocument.Swimming"/>).</summary>
    public static bool Swims(SceneDocument doc) => doc.Swimming || MadeForSwimming(doc.SourceGame);

    /// <summary>Whether Create BIN gives this level swimming: it swims (<see cref="Swims"/>) and has water to swim in.</summary>
    public static bool Applies(SceneDocument doc) => Swims(doc) && HasSwimWater(doc);

    /// <summary>Where the level's swimming comes from, in the owner's words ("was made for Spyro 2", "was made with swimming").</summary>
    private static string MadeFor(SceneDocument doc) => MadeForSwimming(doc.SourceGame) ? $"was made for {doc.SourceGame}, where Spyro swims," : "was made with swimming,";

    /// <summary>Why this level cannot swim in the game Create BIN makes, in the owner's words (null: it can, or it has no
    /// swimming).</summary>
    public static string? WhyNot(SceneDocument doc, LevelDefinition? target = null)
    {
        if (!Applies(doc)) return null;
        if (doc.TargetBinding == null && doc.WorldLevelId is not (>= 70 and <= 74))
            return $"{doc.Name} {MadeFor(doc)} but swimming works only in a level that takes a Spyro the Dragon level's place or a level of your new world; the new level slot cannot have it.";
        int id = target?.LevelId ?? doc.TargetBinding?.LevelId ?? doc.WorldLevelId ?? 0;
        if (id is >= 10 and <= 64 && id % 10 == 5)
            return $"{doc.Name} {MadeFor(doc)} but it replaces a flight level, where Spyro flies all the time. Give it a ground level's place.";
        return null;
    }

    /// <summary>The scene Create BIN compiles. In a level made for swimming (<see cref="Applies"/>) every swim-water face is
    /// drawn only and gets a swim floor <see cref="SwimDepth"/> under it (steep water: drawn only; untextured water keeps its
    /// own collision as the swim floor); swim-water collision faces go down by the same depth. Anywhere else swim water is
    /// <see cref="AuthoredSurfaceKind.Water"/>, which costs a life. A scene without swim water is returned as it is.</summary>
    public static SceneDocument Prepare(SceneDocument doc) => Prepare(doc, null);

    /// <summary><see cref="Prepare(SceneDocument)"/> with each texture's average colour (<paramref name="average"/>, Create BIN's
    /// <see cref="NativeAuthoredFarColors.Average"/>; null: unknown), so the bed under clear water is tinted by what its texture shows
    /// (<see cref="TintedOver"/>). A random level's liquids (water, lava, ooze) get corners of their own colours
    /// (<see cref="Rippled"/>), so their light can move across them (<see cref="LiquidsMove"/>).</summary>
    public static SceneDocument Prepare(SceneDocument doc, Func<AuthoredMaterial, ColorRgba?>? average)
    {
        doc = RippleLiquids(doc);
        if (!HasSwimWater(doc)) return doc;
        // ClearWater tints the bed and turns swim surfaces into ordinary drawable faces.
        // Recognize older automatic ground colours while the saved geometry still matches.
        var ground = Generation.RandomLevelGenerator.ExportGroundColour(doc);
        if (ground != doc.SkyBelow) doc = doc with { SkyBelow = ground };
        var swim = AuthoredSurfaceKind.SwimWater;
        if (!Swims(doc))
            return doc with
            {
                Surfaces = [.. doc.Surfaces.Select(s => s.Kind == swim ? s with { Kind = AuthoredSurfaceKind.Water } : s)],
                CollisionFaces = doc.CollisionFaces is { } c ? [.. c.Select(f => f.Kind == swim ? f with { Kind = AuthoredSurfaceKind.Water } : f)] : null,
            };
        List<AuthoredSurface> surfaces = [];
        List<AuthoredCollisionFace> floors = [.. (doc.CollisionFaces ?? []).Select(f => f.Kind == swim ? f with { Vertices = Lower(f.Vertices) } : f)];
        foreach (var s in doc.Surfaces)
        {
            if (s.Kind != swim) { surfaces.Add(s); continue; }
            if (s.Material == null) { surfaces.Add(s); continue; }       // its drawing comes from its collision: it stays the swim floor
            surfaces.Add(s with { Kind = null, NoCollision = true, CloseDetail = true });
            if (Flat(s.Vertices)) floors.Add(new AuthoredCollisionFace(Lower(s.Vertices), swim));
        }
        return doc with { Surfaces = ClearWater(doc.Surfaces, surfaces, average), CollisionFaces = floors.Count > 0 ? floors : null };
    }

    /// <summary>A random level (its design spots, or its faces' jobs, show it): Spyro the Dragon's own levels and imported or hand-made
    /// levels are not.</summary>
    public static bool IsRandomLevel(SceneDocument doc) => doc.Design is { Count: > 0 } || doc.Surfaces.Any(s => s.Job != null);

    /// <summary>The kind of liquid a face's ground is (1 water, 2 lava, 3 ooze; 0 none): the hazard floors (water, lava, ooze, hurting or
    /// deadly) and swim water.</summary>
    public static int LiquidKind(AuthoredSurfaceKind? kind) =>
        kind == AuthoredSurfaceKind.SwimWater ? 1 : kind is { Type: 0 } k ? k.Param2 switch { 0 => 1, 1 => 2, 2 => 3, _ => 0 } : 0;

    /// <summary>Whether a level's lava, ooze and water move (the owner, 2026-11-30: "Lava and ooze don't move", as the swimming water's
    /// light now does): a random level with any of them. A level that swims moves them with its swim controller; any other gets the
    /// liquids' light alone (<see cref="LiquidLightParts"/>). In a level's place or the world's (the new level slot keeps its own as it is:
    /// Create BIN adds nothing there).</summary>
    public static bool LiquidsMove(SceneDocument doc) => !ClearOff && IsRandomLevel(doc) && (doc.TargetBinding != null || doc.WorldLevelId != null) &&
        doc.Surfaces.Any(s => s.Material != null && LiquidKind(s.Kind) > 0);

    /// <summary>A random level's liquid faces (water, lava, ooze) with their corners' colours set apart by their place
    /// (<see cref="Rippled"/>); any other level as it is.</summary>
    public static SceneDocument RippleLiquids(SceneDocument doc)
    {
        if (!LiquidsMove(doc)) return doc;
        return doc with
        {
            Surfaces = [.. doc.Surfaces.Select(s => s.Material == null || LiquidKind(s.Kind) == 0 || s.Kind == AuthoredSurfaceKind.SwimWater ? s : s with
            {
                LiquidLight = (byte)LiquidKind(s.Kind),
                NearColors = [.. (s.NearColors ?? Enumerable.Repeat(s.Color, s.Vertices.Length)).Select((c, k) => Rippled(c, s.Vertices[k]))],
                FarColors = [.. (s.FarColors ?? Enumerable.Repeat(s.Color, s.Vertices.Length)).Select((c, k) => Rippled(c, s.Vertices[k]))],
            })],
        };
    }

    /// <summary>The kind of liquid each material of a level Create BIN compiles draws (<see cref="LiquidKind"/>), by its number in the
    /// level (the order of first use in its faces, as Create BIN numbers them): the table the liquids' light reads; null when nothing
    /// in it moves. <paramref name="prepared"/>: the scene as <see cref="Prepare(SceneDocument)"/> made it.</summary>
    public static byte[]? LiquidKinds(SceneDocument prepared)
    {
        var materials = prepared.Surfaces.Where(s => s.Material != null).GroupBy(s => s.Material).Take(Materials);
        var kinds = new byte[Materials];
        int index = 0;
        foreach (var group in materials)
        {
            byte kind = group.First().LiquidLight;
            if (kind != 0 && group.All(s => s.LiquidLight == kind)) kinds[index] = kind;
            index++;
        }
        return kinds.Any(k => k != 0) ? kinds : null;
    }

    // Colour slots with different wave phases must stay separate even when their three colour bytes are the same.
    internal static int LightPhase(byte kind, int x, int y) => kind == SwimLight
        ? (((x + y) >> 7) & 7) | ((((x - 2 * y) >> 8) & 7) << 3)
        : ((x + y) >> 3) & 63;

    /// <summary>The blend clear swim water is drawn with (<see cref="AuthoredMaterial.SeeThroughBlends"/>): half of the water's
    /// picture and half of what lies under it, so the lake's bed and Spyro under the surface show through it as much as the
    /// water's own colour does, whatever their brightness. (Spyro 2's, Year of the Dragon's and Spyro the Dragon's own water
    /// add a dark picture instead; Spyro the Dragon's water pictures are painted bright blue, and added they turned a sandy
    /// bed white.)</summary>
    public const int ClearBlend = 0;
    /// <summary>Tests and labs only: swim water drawn solid and nothing tinted, as Create BIN made it before clear water.</summary>
    internal static bool ClearOff;
    /// <summary>Tests only: clear water far away in its own colour alone, as before 2026-12-22.</summary>
    internal static bool SolidFar;

    /// <summary>A level made for swimming with its swim water see-through (the owner, 2026-11-29: "make the water semi-clear
    /// like the other games"): each water face (swim water, and the water beside it that costs a life) whose material is drawn
    /// solid (Spyro the Dragon's own water, or a picture brought solid) is drawn with <see cref="ClearBlend"/>, every texel
    /// blended (<see cref="AuthoredMaterial.BlendAll"/>); water already see-through (Spyro 2's and Year of the Dragon's own)
    /// stays as it is, and so does every other face (a face that shares the water's texture keeps it solid). What lies under
    /// the cleared swim water is tinted as water colours it (<see cref="Tinted"/>), so the bed and anything on it, seen through
    /// the surface or from under it, read as under water. <paramref name="source"/>: the scene's faces as they were (their swim
    /// water marked); <paramref name="prepared"/>: the faces Create BIN draws, one for each of them, in their order.</summary>
    public static List<AuthoredSurface> ClearWater(IReadOnlyList<AuthoredSurface> source, List<AuthoredSurface> prepared,
        Func<AuthoredMaterial, ColorRgba?>? average = null)
    {
        if (ClearOff || source.Count != prepared.Count) return prepared;
        var swim = AuthoredSurfaceKind.SwimWater;
        static bool Water(AuthoredSurfaceKind? k) => k == AuthoredSurfaceKind.SwimWater || k is { Type: 0, Param2: 0 };
        Dictionary<AuthoredMaterial, AuthoredMaterial> clear = [];
        foreach (var s in source)
            if (s.Kind == swim && s.Material is { SeeThrough: null } m && !clear.ContainsKey(m))
                clear[m] = m with { SeeThrough = ClearBlend, BlendAll = true };
        var swimMaterials = source.Where(s => s.Kind == swim && s.Material != null).Select(s => s.Material!).ToHashSet();
        var waters = source.Where(s => s.Kind == swim && s.Material is { } m && clear.ContainsKey(m) && Flat(s.Vertices)).Select(s => s.Vertices).ToList();
        var lakes = new WaterMap(waters);
        Dictionary<AuthoredMaterial, ColorRgba?> averages = [];
        ColorRgba? Average(AuthoredMaterial m) => average == null ? null : averages.TryGetValue(m, out var known) ? known : averages[m] = average(m);
        // What the water's surface shows (its texture times its colour): the shallow bed near the shore takes it (WaterLook).
        ColorRgba? look = null;
        foreach (var w in source)
            if (w.Kind == swim && w.Material is { } wm && clear.ContainsKey(wm) && Average(wm) is { } wt)
            { look = new((byte)Math.Min(255, wt.R * w.Color.R / 128), (byte)Math.Min(255, wt.G * w.Color.G / 128), (byte)Math.Min(255, wt.B * w.Color.B / 128), 255); break; }
        List<AuthoredSurface> result = new(prepared.Count); var clearedFaces = new List<int>(); double bedR = 0, bedG = 0, bedB = 0, bedOf = 0;
        for (int i = 0; i < prepared.Count; i++)
        {
            var s = prepared[i];
            if (Water(source[i].Kind) && s.Material is { } m && swimMaterials.Contains(m))
            {
                if (clear.ContainsKey(m)) clearedFaces.Add(result.Count);
                result.Add(s with { Material = clear.GetValueOrDefault(m, m), LiquidLight = SwimLight });
                continue;
            }
            if (Water(source[i].Kind) || s.Material is { SeeThrough: not null }) { result.Add(s); continue; }
            float[] depth = [.. s.Vertices.Select(lakes.Depth)];
            if (depth.All(x => x < TintStart)) { result.Add(s); continue; }
            // By what its texture shows where that is known (every look's bed reads as under water), else by its colour alone.
            ColorRgba? texture = s.Material is { } own ? Average(own) : null;
            ColorRgba Tint(ColorRgba c, float d) => texture is { } t ? TintedOver(c, t, d, look) : Tinted(c, d);
            ColorRgba[] Lane(ColorRgba[]? lane) => [.. (lane ?? Enumerable.Repeat(s.Color, s.Vertices.Length)).Select((c, i) => Tint(c, depth[i]))];
            result.Add(s with
            {
                Color = Tint(s.Color, depth.Max()), NearColors = Lane(s.NearColors), FarColors = Lane(s.FarColors),
                // (the untextured distant copy shows its colour alone)
                DistantColors = s.DistantColors == null ? null : [.. s.DistantColors.Select((c, i) => Tinted(c, depth[i]))],
            });
            if (texture is { } bed && depth.Min() >= ShoreDepth && result[^1].NearColors is { } seen)
                foreach (var c in seen) { bedR += c.R * bed.R / 128.0; bedG += c.G * bed.G / 128.0; bedB += c.B * bed.B / 128.0; bedOf++; }
        }
        // Far away the game draws water solid, without its texture: in what the water up close shows there, half its own colour and half
        // the bed's. (Since 2026-12-22; it was the water's colour alone, and a lake turned bright cyan along a hard edge.)
        if (bedOf > 0 && !SolidFar)
            foreach (int k in clearedFaces)
                if (result[k].DistantColors is { } far)
                    result[k] = result[k] with { DistantColors = [.. far.Select(c => new ColorRgba((byte)((c.R + Math.Min(255, bedR / bedOf)) / 2), (byte)((c.G + Math.Min(255, bedG / bedOf)) / 2), (byte)((c.B + Math.Min(255, bedB / bedOf)) / 2), c.A))] };
        return result;
    }

    /// <summary>A water corner's colour with the lowest three bits of its red set from its place across the water (eight steps
    /// of 128 units along x + y): invisible, but it keeps neighbouring corners' colours apart in a sector's colour tables, so
    /// the water's light (<see cref="MaxShimmer"/>) moves across the water rather than flashing all of it at once.</summary>
    public static ColorRgba Rippled(ColorRgba c, Vector3f at) =>
        c with { R = (byte)(c.R & ~7 | (((int)MathF.Floor(at.X / 128) + (int)MathF.Floor(at.Y / 128)) & 7)) };

    /// <summary>Depth (editor units) under cleared water from which what lies there is tinted (<see cref="Tinted"/>), and the
    /// depths where each next step of the tint starts: a few steps, so a sector's colour table (64 colours at most) still
    /// holds its faces' colours.</summary>
    public const float TintStart = 1;
    internal static readonly float[] TintSteps = [TintStart, 16, 48, 96, 160];
    /// <summary>Per step: how far toward the water's blue-green (red falls most, green some, blue rises: a vertex colour only
    /// scales its texture, so blue comes from the picture's own), and how much darker.</summary>
    private static readonly float[] TintStrength = [0.35f, 0.6f, 0.8f, 0.9f, 1f], TintDark = [0f, 0.03f, 0.06f, 0.1f, 0.14f];

    /// <summary>The colour a lake bed is seen through clear water: blue-green (as Spyro 2's and Year of the Dragon's lake beds), as a
    /// colour of the same brightness.</summary>
    public static readonly (float R, float G, float B) UnderWaterHue = (0.62f, 1.07f, 1.62f);

    /// <summary>A corner colour <paramref name="c"/> of a face <paramref name="depth"/> units under clear water whose texture averages
    /// <paramref name="texture"/>: the corner colour that makes what the face shows (texture times colour, 128 = as it is) read as
    /// under water, toward the brightness of what it showed in <see cref="UnderWaterHue"/>, by the tint's steps (<see cref="TintSteps"/>).
    /// A vertex colour can only double a texture's channel, so on a texture with little blue (Stone Hill's look: sand and grass) the
    /// hue is kept by dimming its red and green with it, rather than leaving it dark green (<see cref="Tinted"/> alone did).</summary>
    public static ColorRgba TintedOver(ColorRgba c, ColorRgba texture, float depth, ColorRgba? water = null)
    {
        int step = Array.FindLastIndex(TintSteps, d => depth >= d);
        if (step < 0) return c;
        float k = TintStrength[step], keep = 1 - TintDark[step];
        float tr = Math.Max((int)texture.R, 8), tg = Math.Max((int)texture.G, 8), tb = Math.Max((int)texture.B, 8);
        // What it shows now (0..255), and its brightness.
        float sr = tr * c.R / 128f, sg = tg * c.G / 128f, sb = tb * c.B / 128f, luma = 0.3f * sr + 0.59f * sg + 0.11f * sb;
        // The under-water colour of that brightness, scaled down as a whole where the texture can't show its blue.
        float wr = luma * UnderWaterHue.R, wg = luma * UnderWaterHue.G, wb = luma * UnderWaterHue.B;
        float room = Math.Min(1, Math.Min(tr * 2 / Math.Max(wr, 1), Math.Min(tg * 2 / Math.Max(wg, 1), tb * 2 / Math.Max(wb, 1))));
        float fit = Math.Max(room, 0.55f);
        wr *= fit; wg *= fit; wb *= fit;
        static byte B(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
        float fr = (sr + k * (wr - sr)) * keep, fg = (sg + k * (wg - sg)) * keep, fb = (sb + k * (wb - sb)) * keep;
        // Near the shore (shallower than ShoreDepth) toward what the water's surface itself shows: where the game draws a piece of
        // the shallow bed over the water (it sorts its faces by depth, and there the bed lies just under the surface) it is not seen
        // as a seam of bare sand along the beach.
        if (water is { } w && depth < ShoreDepth)
        {
            float s = depth / ShoreDepth;
            fr = w.R + s * (fr - w.R); fg = w.G + s * (fg - w.G); fb = w.B + s * (fb - w.B);
        }
        return new(B(fr * 128 / tr), B(fg * 128 / tg), B(fb * 128 / tb), c.A);
    }

    /// <summary>Under water shallower than this (editor units) the bed takes the water's own look (<see cref="TintedOver"/>).</summary>
    public const float ShoreDepth = 24;

    /// <summary>A colour of something <paramref name="depth"/> units under clear water, as Spyro 2 and Year of the Dragon colour
    /// their lake beds: blue-green, deeper bluer and darker (in steps, <see cref="TintSteps"/>).</summary>
    public static ColorRgba Tinted(ColorRgba c, float depth)
    {
        int step = Array.FindLastIndex(TintSteps, d => depth >= d);
        if (step < 0) return c;
        float k = TintStrength[step], keep = 1 - TintDark[step];
        static byte B(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
        return new(B(c.R * (1 - 0.7f * k) * keep), B(c.G * (1 - 0.3f * k) * keep), B(c.B * (1 + 0.5f * k) * keep), c.A);
    }

    /// <summary>Where cleared swim water lies: its flat faces by their outline across the ground (a grid of
    /// <see cref="Cell"/>-unit cells), and how deep a point is under it.</summary>
    private sealed class WaterMap
    {
        private const float Cell = 256;
        private readonly Dictionary<(int, int), List<Vector3f[]>> _cells = [];
        public WaterMap(IEnumerable<Vector3f[]> faces)
        {
            foreach (var f in faces)
                for (int x = Key(f.Min(p => p.X)); x <= Key(f.Max(p => p.X)); x++)
                    for (int y = Key(f.Min(p => p.Y)); y <= Key(f.Max(p => p.Y)); y++)
                        (_cells.TryGetValue((x, y), out var list) ? list : _cells[(x, y)] = []).Add(f);
        }
        private static int Key(float v) => (int)MathF.Floor(v / Cell);
        /// <summary>How far under the water's top <paramref name="p"/> lies where the water's outline covers it (0: not under it).</summary>
        public float Depth(Vector3f p)
        {
            if (!_cells.TryGetValue((Key(p.X), Key(p.Y)), out var faces)) return 0;
            float best = 0;
            foreach (var f in faces)
            {
                float top = f.Average(v => v.Z);
                if (top - p.Z > best && Inside(f, p.X, p.Y)) best = top - p.Z;
            }
            return best;
        }
        private static bool Inside(Vector3f[] f, float x, float y)
        {
            bool pos = false, neg = false;
            for (int i = 0; i < f.Length; i++)
            {
                var (a, b) = (f[i], f[(i + 1) % f.Length]);
                float cross = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
                if (cross > 0.5f) pos = true; else if (cross < -0.5f) neg = true;
                if (pos && neg) return false;
            }
            return true;
        }
    }

    private static Vector3f[] Lower(Vector3f[] v) => [.. v.Select(p => p with { Z = p.Z - SwimDepth })];

    internal static bool Flat(Vector3f[] v)
    {
        var (a, b, c) = (v[0], v[1], v[2]);
        double nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z),
            nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        return len > 0 && Math.Abs(nz) / len >= FlatWater;
    }

    /// <summary>An imported level's swimmable water: its water faces (<see cref="AuthoredSurfaceKind.Water"/>) whose
    /// corners all lie on corners of its game's water collision (<paramref name="water"/>, the collision triangles with the
    /// water bit, editor units before the import's <paramref name="lift"/>) become <see cref="AuthoredSurfaceKind.SwimWater"/>;
    /// other water (the game's sinking ground) keeps costing a life. The scene records <paramref name="game"/>.</summary>
    public static SceneDocument MarkSwimWater(SceneDocument scene, IEnumerable<(Vector3f A, Vector3f B, Vector3f C)> water, float lift, string game)
    {
        HashSet<(int, int, int)> corners = [];
        foreach (var (a, b, c) in water)
            foreach (var v in new[] { a, b, c })
                for (int dz = -1; dz <= 1; dz++) corners.Add(((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z + lift) + dz));
        bool Swim(Vector3f[] v, AuthoredSurfaceKind? k) => k == AuthoredSurfaceKind.Water &&
            v.All(p => corners.Contains(((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z))));
        return scene with
        {
            SourceGame = game,
            Surfaces = [.. scene.Surfaces.Select(s => Swim(s.Vertices, s.Kind) ? s with { Kind = AuthoredSurfaceKind.SwimWater } : s)],
            CollisionFaces = scene.CollisionFaces is { } faces ? [.. faces.Select(f => Swim(f.Vertices, f.Kind) ? f with { Kind = AuthoredSurfaceKind.SwimWater } : f)] : null,
        };
    }

    // ---- The controller ----
    private const int Zero = 0, At = 1, V0 = 2, A0 = 4, A1 = 5, T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13, T6 = 14, S0 = 16, S1 = 17,
        S2 = 18, Sp = 29, Ra = 31;

    private const int GlobalBase7 = 22, GlobalBase8 = 23;

    private sealed class Asm
    {
        public readonly UniversalAsmPart Part = new();
        public bool CompactPackets { get; init; }
        public bool HandlesInterruptions { get; init; }
        public bool PauseAudio { get; init; }
        public bool HasCachedGlobals { get; set; }
        private readonly HashSet<string> _data = [];
        private int _labels;
        public string Fresh() => $"_{_labels++}";
        public void I(int op, int rs, int rt, int imm) => Part.Emit(UniversalMips.EncodeI(op, rs, rt, imm));
        public void R(int rs, int rt, int rd, int sh, int fn) => Part.Emit(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | ((uint)sh << 6) | (uint)fn);
        public void L(string name) => Part.Label(name);
        public void Data(string name) { _data.Add(name); L(name); }
        public void Schedule() => ScheduleInstructions(Part.Items, _data);
        public void Nop() => Part.Emit(0);
        public void Li(int r, int v)
        {
            if (v is >= short.MinValue and <= short.MaxValue) I(9, Zero, r, v);
            else { I(15, 0, r, (int)((uint)v >> 16)); I(13, r, r, v & 0xFFFF); }
        }
        private int AddressBase(int scratch, uint address)
        {
            int high = UniversalMips.Hi(address);
            if (HasCachedGlobals)
            {
                if (high == 0x8007) return GlobalBase7;
                if (high == 0x8008) return GlobalBase8;
            }
            I(15, Zero, scratch, high);
            return scratch;
        }

        public void La(int r, uint address) => I(9, AddressBase(r, address), r, UniversalMips.Lo(address));
        public void Lw(int rt, int rs, int off) { I(35, rs, rt, off); Nop(); }
        public void Lbu(int rt, int rs, int off) { I(36, rs, rt, off); Nop(); }
        public void Lhu(int rt, int rs, int off) { I(37, rs, rt, off); Nop(); }
        public void LwAbs(int rt, uint address) => Lw(rt, AddressBase(At, address), UniversalMips.Lo(address));
        public void LbuAbs(int rt, uint address) => Lbu(rt, AddressBase(At, address), UniversalMips.Lo(address));
        public void SwAbs(int rt, uint address) => I(43, AddressBase(At, address), rt, UniversalMips.Lo(address));
        public void SbAbs(int rt, uint address) => I(40, AddressBase(At, address), rt, UniversalMips.Lo(address));
        public void Sw(int rt, int rs, int off) => I(43, rs, rt, off);
        public void Br(int op, int rs, int rt, string label) { Part.Emit(UniversalMips.EncodeI(op, rs, rt, 0), new(UniversalFixKind.BranchLabel, Label: label)); Nop(); }
        public void Beq(int rs, int rt, string l) => Br(4, rs, rt, l);
        public void Bne(int rs, int rt, string l) => Br(5, rs, rt, l);
        public void J(string label) { Part.Emit(UniversalMips.EncodeJ(2, 0), new(UniversalFixKind.JumpLabel, Label: label)); Nop(); }
        public void Jal(string label) { Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label)); Nop(); }
        public void Call(string label, int a0)
        {
            Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label));
            Li(A0, a0);
        }
        public void Call(uint target, int a0) { Part.Emit(UniversalMips.EncodeJ(3, target)); Li(A0, a0); }
        public void Slt(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x2A);
        public void Subu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x23);
        public void Addu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x21);
        public void And(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x24);
        public void Or(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x25);
        public void Sll(int rd, int rt, int sh) => R(0, rt, rd, sh, 0);
        public void Sra(int rd, int rt, int sh) => R(0, rt, rd, sh, 3);
        public void Move(int rd, int rs) => Addu(rd, rs, Zero);
        public void Ret() { Part.Emit(UniversalMips.JrRa); Nop(); }
        /// <summary>Goes to <paramref name="label"/> when <paramref name="r"/> is one of <paramref name="values"/> (t0 used).</summary>
        public void BranchIfAny(int r, IEnumerable<int> values, string label) { foreach (int v in values) { Li(T0, v); Beq(r, T0, label); } }
        /// <summary>The byte at <paramref name="address"/> becomes <paramref name="to"/> when it is one of <paramref name="from"/>
        /// (and the byte at <paramref name="frame"/>, when given, 0). t1-t3 used.</summary>
        public void SwapByte(uint address, IEnumerable<int> from, int to, uint? frame = null)
        {
            string skip = Fresh(), swap = Fresh();
            LbuAbs(T2, address);
            foreach (int v in from) { Li(T1, v); Beq(T2, T1, swap); }
            J(skip);
            L(swap);
            Li(T3, to); SbAbs(T3, address);
            if (frame is { } f) SbAbs(Zero, f);
            L(skip);
        }
    }

    /// <summary>The controller and its data, placed at <paramref name="at"/>: an entry that runs the controller and then
    /// jumps on to the level's own update <paramref name="levelUpdate"/> (the level's arguments kept), the controller, and
    /// <see cref="DataBytes"/> of data. Returns the code and the entry's and data's addresses.</summary>
    public static (byte[] Code, uint Entry, uint Data) ControllerCode(uint at, uint levelUpdate)
    {
        var (code, entry, data, _) = ControllerParts(at, levelUpdate, 0);
        return (code, entry, data);
    }

    /// <summary><see cref="ControllerCode"/> with its <c>late</c> part when <paramref name="particleUpdate"/> is not 0: run in
    /// place of the level's particle update (after the game has moved Spyro), it pitches and bobs him (<see cref="DivePitch"/>)
    /// and goes on to <paramref name="particleUpdate"/>. <c>Late</c> is its address (0 without it).</summary>
    public static (byte[] Code, uint Entry, uint Data, uint Late) ControllerParts(uint at, uint levelUpdate, uint particleUpdate) =>
        ControllerParts(at, levelUpdate, particleUpdate, schedule: particleUpdate != 0);

    internal static (byte[] Code, uint Entry, uint Data, uint Late) ControllerParts(uint at, uint levelUpdate, uint particleUpdate,
        bool schedule, Dictionary<string, uint>? symbols = null, int shimmerSlots = MaxShimmer, bool cacheGlobals = false,
        bool shoreFootprint = true, bool filterCrossPress = true, bool trackDiveFloor = true, bool swimView = true, bool ownPose = true) =>
        ControllerParts(at, levelUpdate, particleUpdate, surfaceBob: true, airborneContact: true, matchSwimRelease: true,
            surfacePoseAtWaterline: true, surfaceMotion: particleUpdate != 0, immediateSwimStart: particleUpdate != 0,
            depthBubbles: particleUpdate != 0, breathBubbles: particleUpdate != 0, cameraClearance: particleUpdate != 0,
            nativeDashAudio: true, surfaceButtonLatch: true, schedule: schedule, symbols: symbols, shimmerSlots: shimmerSlots,
            compactPackets: schedule && particleUpdate != 0, handleInterruptions: schedule && particleUpdate != 0,
            pauseAudio: schedule && particleUpdate != 0, shoreContact: schedule && particleUpdate != 0, cacheGlobals: cacheGlobals,
            shoreFootprint: cacheGlobals && shoreFootprint, filterCrossPress: schedule && filterCrossPress,
            trackDiveFloor: schedule && trackDiveFloor, swimView: schedule && trackDiveFloor && swimView,
            ownPose: schedule && trackDiveFloor && swimView && ownPose);

    private static (byte[] Code, uint Entry, uint Data, uint Late) ControllerParts(uint at, uint levelUpdate, uint particleUpdate,
        bool surfaceBob, bool airborneContact, bool matchSwimRelease, bool surfacePoseAtWaterline = false,
        bool surfaceMotion = false, bool immediateSwimStart = false, bool depthBubbles = false, bool breathBubbles = false,
        bool cameraClearance = false, bool nativeDashAudio = false, bool surfaceButtonLatch = false, bool schedule = false,
        Dictionary<string, uint>? symbols = null, int shimmerSlots = MaxShimmer, bool compactPackets = false, bool handleInterruptions = false,
        bool pauseAudio = false, bool shoreContact = false, bool cacheGlobals = false, bool shoreFootprint = false,
        bool filterCrossPress = false, bool trackDiveFloor = false, bool swimView = false, bool ownPose = false)
    {
        var a = new Asm { CompactPackets = compactPackets, HandlesInterruptions = handleInterruptions, PauseAudio = pauseAudio };
        int packetBytes = compactPackets ? PrimAreaBytes : LegacyPrimAreaBytes;
        // Entry: keep the level update's arguments, run the controller, go on to the level's update.
        a.L("entry");
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x24); a.Sw(A0, Sp, 0x10); a.Sw(A0 + 1, Sp, 0x14); a.Sw(A0 + 2, Sp, 0x18); a.Sw(A0 + 3, Sp, 0x1C);
        a.Jal("swim");
        a.Lw(Ra, Sp, 0x24); a.I(35, Sp, A0, 0x10); a.I(35, Sp, A0 + 1, 0x14); a.I(35, Sp, A0 + 2, 0x18); a.I(35, Sp, A0 + 3, 0x1C);
        a.Part.Emit(UniversalMips.EncodeJ(2, levelUpdate)); a.I(9, Sp, Sp, 0x28);
        if (schedule)
        {
            a.Data("swim_layout");
            uint layout = shoreFootprint ? ShoreFootprintLayoutMagic : cacheGlobals ? CachedGlobalsLayoutMagic :
                shoreContact ? ShoreContactLayoutMagic : pauseAudio ? PauseAudioLayoutMagic :
                handleInterruptions ? InterruptionLayoutMagic :
                compactPackets ? CompactLayoutMagic : ScheduledLayoutMagic;
            a.Part.Emit(layout);
            a.Part.Emit((uint)shimmerSlots | (filterCrossPress ? CrossPressFilterFlag : 0) |
                (trackDiveFloor ? TrackDiveFloorFlag : 0) | (swimView ? SwimViewFlag : 0) | (ownPose ? OwnPoseFlag : 0));
        }

        // The controller (s0 the data, s1 the movement state, s2 Spyro's height).
        a.L("swim");
        a.I(9, Sp, Sp, -0x30); a.Sw(Ra, Sp, 0x1C); a.Sw(S0, Sp, 0x10); a.Sw(S1, Sp, 0x14); a.Sw(S2, Sp, 0x18);
        if (cacheGlobals)
        {
            // The main movement routine repeatedly accesses these two pages of game globals.
            // Its callees preserve s6/s7. The independent particle and sound callbacks use their usual addresses.
            a.Sw(GlobalBase7, Sp, 0x24); a.Sw(GlobalBase8, Sp, 0x28);
            a.I(15, Zero, GlobalBase7, 0x8007); a.I(15, Zero, GlobalBase8, 0x8008);
            a.HasCachedGlobals = true;
        }
        a.Part.Emit(UniversalMips.EncodeI(15, 0, S0, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, S0, S0, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Sw(Zero, S0, SwimLoopWantedOffset);
        if (surfaceMotion) a.SwAbs(Zero, NativeSwimSurfaceMotion.Callback);
        if (particleUpdate != 0)
        {
            a.Lw(T0, S0, ShorePendingOffset); a.Beq(T0, Zero, "shore_restored");
            a.La(T1, AnimationNow);
            CopyPose(a, S0, ShoreRestoreOffset, T1, 0, drawingFields: true);
            a.Sw(Zero, S0, ShorePendingOffset);
            a.L("shore_restored");
            a.LwAbs(T0, GameState); a.Beq(T0, Zero, "swim_live");
            a.Sw(Zero, S0, ShoreKindOffset); a.Sw(Zero, S0, ShoreStepOffset);
            a.J("done");
            a.L("swim_live");
        }
        else { a.LwAbs(T0, GameState); a.Bne(T0, Zero, "done"); }
        if (particleUpdate == RuntimeChain)
        {
            // (a level of the world) the late part hooked into the level's particle update, the level's own kept to go on to
            a.Part.Emit(UniversalMips.EncodeI(15, 0, T1, 0), new(UniversalFixKind.LabelAddrHi, Label: "late"));
            a.Part.Emit(UniversalMips.EncodeI(9, T1, T1, 0), new(UniversalFixKind.LabelAddrLo, Label: "late"));
            a.LwAbs(T0, ParticleUpdateGlobal); a.Beq(T0, T1, "hooked");
            a.Sw(T0, S0, ChainOffset); a.SwAbs(T1, ParticleUpdateGlobal);
            a.L("hooked");
        }
        // How the late part last drew him (his pitch, the bob) is put back before the game moves him.
        a.Lw(T0, S0, SavedPitchOffset); a.I(12, T0, T1, 0x100); a.Beq(T1, Zero, "norestore");
        a.SbAbs(T0, SpyroPitch); a.Sw(Zero, S0, SavedPitchOffset);
        a.I(12, T0, T1, 0x200); a.Beq(T1, Zero, "norestore"); a.Sra(T0, T0, 16); a.SbAbs(T0, SpyroRoll);
        a.L("norestore");
        a.Lw(T0, S0, BobOffset); a.Beq(T0, Zero, "nobob");
        a.LwAbs(T1, SpyroZ); a.Subu(T1, T1, T0); a.SwAbs(T1, SpyroZ); a.Sw(Zero, S0, BobOffset);
        a.L("nobob");
        a.Sw(Zero, S0, WantOffset);                                       // no swim of Spyro 2's unless one is chosen below
        a.LwAbs(S1, MovementState);
        a.LwAbs(S2, SpyroZ);
        if (airborneContact)
        {
            a.Lbu(T0, S0, PreviousMovementOffset); a.Sw(T0, Sp, 0x20);
            a.I(40, S0, S1, PreviousMovementOffset);
        }
        a.Lw(T0, S0, ModeOffset); a.Li(T1, ModeDive); a.Bne(T0, T1, "notdive");

        // ---- Diving ----
        a.I(9, S1, T0, -FirstDyingState); a.I(11, T0, T0, 3); a.Bne(T0, Zero, "done");     // losing a life: leave him be
        if (handleInterruptions)
        {
            // Keep the wall constraint during a hit without damping the knockback into a glide.
            a.Li(T0, HurtState); a.Beq(S1, T0, "nodrift");
        }
        if (particleUpdate != 0)
        {
            a.Lw(T0, S0, AnalogSwimOffset); a.Beq(T0, Zero, "drift_dpad");
            a.Jal("correct_stick_glide"); a.J("nodrift");
            a.L("drift_dpad");
        }
        // Neither ✕ nor □ (after the plunge): his step this frame is cut to a part (the glide never goes slower than its
        // own least speed), so he drifts to a near stop, and ↑ or ↓ take him nearly straight down or up.
        a.Lw(T0, S0, UnderThrustOffset); a.Bne(T0, Zero, "nodrift");
        a.Lw(T0, S0, TimerOffset); a.I(10, T0, T0, PlungeFrames + 1); a.Bne(T0, Zero, "nodrift");
        a.Lw(T0, S0, EntryOffset); a.Bne(T0, Zero, "nodrift");                  // fallen in: he keeps going
        foreach (int axis in new[] { 0, 4 })
        {
            a.LwAbs(T0, SpyroX + (uint)axis); a.Lw(T1, S0, LastXOffset + axis); a.Subu(T2, T0, T1); a.Sra(T2, T2, DriftShift); a.Addu(T0, T1, T2);
            a.SwAbs(T0, SpyroX + (uint)axis);
        }
        a.L("nodrift");
        // Follow the local swim floor across gradual height changes. At a bank or a separate
        // layer, slide along one axis inside the water, or keep the last valid position.
        string stepFloor = trackDiveFloor ? "swim_step_floor" : "inwater";
        a.LwAbs(A0, SpyroX); a.LwAbs(A1, SpyroX + 4); a.Jal(stepFloor);
        a.Bne(V0, Zero, "keep");
        a.LwAbs(A0, SpyroX); a.Lw(A1, S0, LastXOffset + 4); a.Jal(stepFloor);
        a.Beq(V0, Zero, "slide_x");
        a.Lw(T0, S0, LastXOffset + 4); a.SwAbs(T0, SpyroX + 4); a.J("keep");
        a.L("slide_x");
        a.Lw(A0, S0, LastXOffset); a.LwAbs(A1, SpyroX + 4); a.Jal(stepFloor);
        a.Beq(V0, Zero, "blocked");
        a.Lw(T0, S0, LastXOffset); a.SwAbs(T0, SpyroX); a.J("keep");
        a.L("blocked");
        a.Lw(T0, S0, LastXOffset); a.SwAbs(T0, SpyroX); a.Lw(T0, S0, LastXOffset + 4); a.SwAbs(T0, SpyroX + 4);
        a.SwAbs(Zero, Speed);
        a.J("kept");
        a.L("keep");
        if (trackDiveFloor) a.Sw(V0, S0, FloorOffset);
        a.LwAbs(T0, SpyroX); a.Sw(T0, S0, LastXOffset); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, S0, LastXOffset + 4);
        a.L("kept");
        if (handleInterruptions)
        {
            a.Li(T0, HurtState); a.Beq(S1, T0, "hurt_underwater");
        }
        a.Lw(T2, S0, FloorOffset);
        a.I(9, T2, T3, -SurfaceReach); a.Slt(T4, S2, T3);                 // t4: still under water
        a.Li(T0, GlideState); a.Beq(S1, T0, "flying");
        a.Li(T0, SlowGlideState); a.Beq(S1, T0, "flying");
        a.Beq(T4, Zero, "notunder");                                                               // not under water any more (a new start)
        // Knocked out of the glide under water (a wall, a hurt): back into it, and the swim goes on this frame.
        a.Call(SetState, GlideState);
        a.J("under");
        a.L("notunder");
        // Out of the glide and not under water: just under the swim floor he is coming up (surface him); above it, a new
        // start (a life lost, a respawn on the shore): he is no longer diving.
        a.Lw(T2, S0, FloorOffset);
        a.I(9, T2, T3, StandHeight + SurfaceReach); a.Slt(T3, S2, T3); a.Beq(T3, Zero, "out");
        a.J("surface");
        a.L("flying");
        a.Bne(T4, Zero, "under");
        a.L("surface");
        // Up at the surface: standing on the swim floor (a fall from just above it can throw him up at the shore), the camera
        // carried up with him to over the water, still, and ✕ held from the swim jumps only once it is let go. A splash.
        if (particleUpdate != 0)
        {
            // Keep the visible height before the native movement code takes its standing position.
            a.LwAbs(T0, LookHideFlag); a.Bne(T0, Zero, "surface_height");
            a.Lw(T3, S0, SwimDrawHeightOffset); a.Bne(T3, Zero, "surface_save_height");
            SwimSurfaceMount(a, S0);
            a.Addu(T3, S2, T3);
            a.L("surface_save_height");
            a.Sw(T3, S0, SurfaceRiseOffset);
            a.Lw(T2, S0, FloorOffset); a.I(9, T2, T2, WaterOverFloor);
            a.Slt(T2, T3, T2); a.Sw(T2, S0, SurfaceSplashOffset);
            a.L("surface_height");
        }
        a.Lw(T2, S0, FloorOffset);
        a.I(9, T2, T3, StandHeight); a.SwAbs(T3, SpyroZ);
        a.Li(T1, WaterOverFloor + (swimView ? 480 : CameraOverWater)); a.Jal("camup");
        // Move the eye above the swim plane, then let the native camera ease into its surface pitch.
        a.Li(T1, CameraPitchHigh); a.SwAbs(T1, CameraPitchWanted);
        a.SwAbs(Zero, VerticalSpeed); a.SwAbs(Zero, VerticalSpeed + 0xC); a.SwAbs(Zero, VerticalSpeed + 0x24);
        a.LwAbs(T0, Held);
        a.I(12, T0, T0, surfaceButtonLatch ? ButtonCross | ButtonSquare : ButtonCross); a.Sw(T0, S0, LockOffset);
        a.Call(SetState, StandState);
        a.Lw(T0, S0, EntryOffset); a.Sw(Zero, S0, EntryOffset);
        // A passive rise after an airborne entry has already splashed at contact.
        // Swimming inputs clear EntryOffset so a player-driven ascent can still splash.
        if (airborneContact) a.Beq(T0, Zero, "surface_regular_splash");
        else { a.Li(T1, EntryAfterJump); a.Bne(T0, T1, "surface_regular_splash"); }
        if (particleUpdate != 0) a.Sw(Zero, S0, SurfaceSplashOffset);
        a.J("surface_after_splash");
        a.L("surface_regular_splash");
        if (particleUpdate != 0)
        {
            a.Lw(T0, S0, SurfaceSplashOffset); a.Bne(T0, Zero, "surface_after_splash");
        }
        a.Jal("water_contact");
        a.L("surface_after_splash");
        if (surfaceButtonLatch)
        {
            // The stock ground update runs after this transition. It must already see the surface controls.
            a.LwAbs(T5, Pressed); a.LwAbs(T6, Held);
            MaskSurfaceActions(a, filterCrossPress);
        }
        a.L("surface_idle_pose");
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * NativeSwimAnimations.SurfaceIdle); a.Beq(T0, Zero, "out");
        a.Li(T0, NativeSwimAnimations.SurfaceIdle); a.Sw(T0, S0, WantOffset);
        a.L("out");
        if (surfaceMotion)
        {
            a.Sw(Zero, S0, SurfaceSpeedOffset);
            a.Sw(Zero, S0, SurfaceInputOffset);
        }
        a.I(40, S0, Zero, SparxBubbleAge);
        a.Li(T0, ModeSurface); a.Sw(T0, S0, ModeOffset);
        a.J("done");

        a.L("under");
        a.Lw(T0, S0, TimerOffset); a.I(9, T0, T0, 1); a.Sw(T0, S0, TimerOffset);
        // The glide physics moves him along his heading and resolves collisions with the level. The swim controller
        // sets his heading, speed (✕ swims, □ dashes, neither slows him down) and vertical motion.
        // Finish the plunge before using Square as thrust. Once a dash starts, release ends it at
        // the last pose of that stroke, with a bounded clock for levels without the imported animation.
        a.LwAbs(T6, Held); a.I(12, T6, T1, ButtonSquare);
        a.Lw(T5, S0, TimerOffset); a.I(10, T5, T5, PlungeFrames + 1); a.Bne(T5, Zero, "dash_inactive");
        a.Lw(T2, S0, DashTicksOffset); a.Beq(T2, Zero, "dash_start");
        a.I(9, T2, T2, -1); a.Bne(T1, Zero, "dash_held");
        a.Lbu(T0, S0, PlayCur); a.Li(T3, NativeSwimAnimations.Dash); a.Bne(T0, T3, "dash_set");
        a.Lbu(T0, S0, PlayNextFrame); a.Lbu(T3, S0, AnimationPlanOffset);
        a.Li(T5, NativeSwimAnimations.DashLoopFrame); a.R(T3, T5, T5, 0, 6); // srlv
        a.Beq(T0, T5, "dash_inactive"); a.J("dash_set");
        a.L("dash_held");
        a.Bne(T2, Zero, "dash_set"); a.Li(T2, DashCycleUpdates); a.J("dash_set");
        a.L("dash_start");
        a.Beq(T1, Zero, "dash_inactive");
        a.Li(T2, FirstDashUpdates); a.Sw(T2, S0, DashTicksOffset);
        a.Li(T0, DashSpeed); a.SwAbs(T0, Speed);
        a.J("under_pad");
        a.L("dash_inactive");
        a.Move(T2, Zero);
        a.L("dash_set");
        a.Sw(T2, S0, DashTicksOffset);
        a.L("under_pad");
        a.LwAbs(T5, Pressed); a.LwAbs(T6, Held);
        if (nativeDashAudio || particleUpdate != 0 && matchSwimRelease)
            a.I(12, T6, T3, ButtonSquare);
        a.Li(T1, ~ButtonSquare); a.And(T6, T6, T1);
        a.Lw(T0, S0, DashTicksOffset);
        if (nativeDashAudio)
        {
            // The swim bed stays on throughout the dive. The dash follows the actual
            // button while the motion controller finishes any committed stroke.
            a.Lw(T1, S0, DiveVoiceOffset); a.Beq(T0, Zero, "under_loop_wanted");
            a.I(13, T6, T6, ButtonSquare); a.Or(T1, T1, T3);
            a.L("under_loop_wanted"); a.Sw(T1, S0, SwimLoopWantedOffset);
        }
        else
        {
            a.Beq(T0, Zero, "under_dive_voice");
            a.I(13, T6, T6, ButtonSquare);
            // The thrust and poses finish the stroke. The donor releases its loop with the physical button.
            if (particleUpdate != 0 && matchSwimRelease)
                a.Beq(T3, Zero, "under_thrust");
            a.Li(T0, NativeSwimAnimations.Dash); a.Sw(T0, S0, SwimLoopWantedOffset);
            a.J("under_thrust");
            a.L("under_dive_voice");
            a.Lw(T0, S0, TimerOffset); a.I(10, T0, T0, PlungeFrames + 1); a.Beq(T0, Zero, "under_thrust");
            a.Lw(T0, S0, DiveVoiceOffset); a.Sw(T0, S0, SwimLoopWantedOffset);
        }
        a.L("under_thrust");
        a.I(12, T6, T2, ButtonCross | ButtonSquare); a.Sw(T2, S0, UnderThrustOffset);
        a.LwAbs(T0, Speed);
        a.I(12, T6, T1, ButtonSquare); a.Li(T2, DashSpeed); a.Bne(T1, Zero, "cap");
        a.I(12, T6, T1, ButtonCross); a.Li(T2, DiveSpeed); a.Bne(T1, Zero, "cap");
        a.R(0, T0, T2, 3, 3); a.Subu(T2, T0, T2);                         // neither: 7/8 of the speed
        a.L("cap");
        a.Slt(T1, T2, T0); a.Beq(T1, Zero, "fast");
        a.SwAbs(T2, Speed);
        a.L("fast");
        // Down: the dive's plunge (fast at first, easing), then ↑ deeper (the glide physics' own descent); level otherwise.
        a.Li(T0, FlightFall);
        a.Lw(T1, S0, TimerOffset); a.I(10, T1, T2, PlungeFrames + 1); a.Beq(T2, Zero, "plunged");
        a.Li(T2, PlungeFrames + 1); a.Subu(T2, T2, T1); a.Sll(T2, T2, PlungeShift); a.Subu(T0, T0, T2);
        a.J("vertical");
        a.L("plunged");
        if (particleUpdate != 0)
        {
            a.Jal("stick_depth");
            a.Bne(V0, Zero, "vertical");
        }
        a.I(12, T6, T1, ButtonUp); a.Beq(T1, Zero, "vertical");
        a.Li(T0, FlightFall - DiveVertical);
        a.L("vertical");
        // Clear of the bed: where it comes up under him he goes no deeper and rises with it (a shore's slope brings him up
        // to the surface).
        a.LwAbs(T1, FloorZ); a.Beq(T1, Zero, "bedfree");
        a.Subu(T2, S2, T1); a.I(10, T2, T3, BedClearance); a.Beq(T3, Zero, "bedfree");
        a.Li(T0, FlightFall);
        a.Li(T3, BedClearance); a.Subu(T3, T3, T2); a.I(10, T3, T1, BedRise + 1); a.Bne(T1, Zero, "bedstep"); a.Li(T3, BedRise);
        a.L("bedstep");
        a.Addu(S2, S2, T3); a.SwAbs(S2, SpyroZ);
        a.L("bedfree");
        if (particleUpdate != 0)
        {
            a.Lw(T1, S0, AnalogSwimOffset); a.Beq(T1, Zero, "rise_dpad");
            a.Jal("stick_bed_clearance");
            a.SwAbs(T0, FlightVertical);
            // Apply the part of vertical motion outside the stock glide's range.
            a.Addu(S2, S2, T4); a.SwAbs(S2, SpyroZ);
            a.Sw(Zero, S0, EntryOffset);
            a.J("nodriftup");
            a.L("rise_dpad");
        }
        a.SwAbs(T0, FlightVertical);
        // Up (↓): Spyro is raised a step (the glide falls out of itself when its vertical speed points up); the surface
        // check above catches him at the top.
        a.I(12, T6, T1, ButtonDown); a.Beq(T1, Zero, "nodown");
        a.I(9, S2, S2, RiseStep); a.SwAbs(S2, SpyroZ);
        a.L("nodown");
        // No button at all: he drifts gently up.
        a.I(12, T6, T1, ButtonCross | ButtonSquare | ButtonUp | ButtonDown); a.Beq(T1, Zero, "drifting");
        a.Sw(Zero, S0, EntryOffset); a.J("nodriftup");
        a.L("drifting");
        a.Lw(T1, S0, TimerOffset); a.I(10, T1, T1, PlungeFrames + 1); a.Bne(T1, Zero, "nodriftup");
        // (fallen in: he comes up by himself, faster)
        a.Lw(T1, S0, EntryOffset); a.Li(T2, DriftRise); a.Beq(T1, Zero, "driftstep"); a.Li(T2, EntryRise); a.L("driftstep");
        a.Addu(S2, S2, T2); a.SwAbs(S2, SpyroZ);
        a.L("nodriftup");
        if (particleUpdate != 0) a.Jal("swim_steer");
        else
        {
            // The early-only controller has no callback in which to restore the flight's input.
            a.LwAbs(T2, Heading);
            a.I(12, T6, T1, ButtonLeft); a.Beq(T1, Zero, "noleft"); a.I(9, T2, T2, 30); a.L("noleft");
            a.I(12, T6, T1, ButtonRight); a.Beq(T1, Zero, "noright"); a.I(9, T2, T2, -30); a.L("noright");
            a.I(12, T2, T2, 0xFFF); a.SwAbs(T2, Heading);
            a.SbAbs(Zero, SpyroRoll);
        }
        // The camera stays under the water with him: its pitch from the height it may rise over him. Pushed over the water
        // (by the bed behind it as he comes up a shore) it is put back under the swim floor; between the swim floor and
        // the water it may stay while he is near the top, but not while he is deep (it cannot come down through the swim
        // floor to follow him).
        // As Spyro 2's camera: behind him, its pitch easing toward the surface's less his own (nose down it looks down on him,
        // nose up up at him)...
        a.Lw(T0, S0, PitchOffset);
        a.Sll(T1, T0, 3); a.Sll(T2, T0, 1); a.Addu(T1, T1, T2);                                   // CameraFollow (10) x his pitch
        a.Li(T2, CameraPitchHigh); a.Subu(T1, T2, T1);
        a.Li(T2, CameraPitchTop); a.Slt(T3, T2, T1); a.Beq(T3, Zero, "cam_nottop"); a.Move(T1, T2); a.L("cam_nottop");
        a.Li(T2, CameraPitchBottom); a.Slt(T3, T1, T2); a.Beq(T3, Zero, "cam_notbottom"); a.Move(T1, T2); a.L("cam_notbottom");
        a.LwAbs(T3, CameraPitchNow); a.I(12, T3, T3, 0xFFF); a.I(10, T3, T4, 0x800); a.Bne(T4, Zero, "cam_signed"); a.I(9, T3, T3, -0x1000); a.L("cam_signed");
        a.Subu(T4, T1, T3); a.Sra(T4, T4, CameraEase); a.Addu(T3, T3, T4); a.I(12, T3, T3, 0xFFF);
        a.SwAbs(T3, CameraPitchNow); a.SwAbs(T3, CameraPitchWanted);
        // ...and down through the swim floor where it wants to go (from above, the floor would stop it, and the game's camera,
        // left behind, jumps back to him): it moves a quarter of the way there a step, clear of the floor's plane.
        a.Lw(T2, S0, FloorOffset); a.I(9, T2, T2, -CameraThrough);
        a.LwAbs(T1, CameraWorkZ); a.Slt(T3, T1, T2); a.Beq(T3, Zero, "camunder");
        a.LwAbs(T4, CameraZ); a.Slt(T3, T4, T2); a.Bne(T3, Zero, "camunder");
        // (t5 and t6 hold the pad's buttons for below: t0, t3 and t4 only)
        for (uint axis = 0; axis < 12; axis += 4)
        {
            a.LwAbs(T0, CameraZ - 8 + axis); a.LwAbs(T3, CameraWorkZ - 8 + axis); a.Subu(T3, T3, T0); a.Sra(T3, T3, 2); a.Addu(T0, T0, T3);
            a.SwAbs(T0, CameraZ - 8 + axis);
        }
        a.LwAbs(T4, CameraZ); a.Slt(T3, T4, T2); a.Bne(T3, Zero, "camunder");
        a.Lw(T3, S0, FloorOffset); a.I(9, T3, T3, CameraThrough); a.Slt(T3, T4, T3); a.Beq(T3, Zero, "camunder");
        a.SwAbs(T2, CameraZ);
        a.L("camunder");
        // Spyro 2's swims where the level has them (the late part plays them): ✕, ↑ or ↓ swims, □ swims fast, the plunge dives,
        // drifting he slows his stroke and then stops and treads.
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * NativeSwimAnimations.Dive); a.Beq(T0, Zero, "s2under_none");
        a.I(12, T6, T1, ButtonCross | ButtonSquare | ButtonUp | ButtonDown); a.Bne(T1, Zero, "s2under_moving");
        a.Lw(T1, S0, EntryOffset); a.Li(T2, EntryAfterJump); a.Beq(T1, T2, "s2under_idle");
        a.Lw(T1, S0, TimerOffset); a.I(10, T1, T1, PlungeFrames + 1); a.Bne(T1, Zero, "s2under_moving");
        if (particleUpdate != 0 && matchSwimRelease)
        {
            a.Lw(T1, S0, AnalogSwimOffset); a.Beq(T1, Zero, "s2under_timed");
            a.Lw(T1, S0, AnalogSwimSpeedOffset); a.Bne(T1, Zero, "s2under_moving");
            a.J("s2under_idle");
            a.L("s2under_timed");
        }
        a.Lw(T1, S0, DriftOffset); a.I(9, T1, T1, 1); a.Sw(T1, S0, DriftOffset);
        a.I(10, T1, T1, DriftToIdle); a.Li(T2, NativeSwimAnimations.Dive); a.Bne(T1, Zero, "s2under_set");
        a.L("s2under_idle"); a.Li(T2, NativeSwimAnimations.UnderIdle); a.J("s2under_set");
        a.L("s2under_moving");
        a.Sw(Zero, S0, DriftOffset);
        a.Li(T2, NativeSwimAnimations.Dive);
        a.I(12, T6, T1, ButtonSquare); a.Beq(T1, Zero, "s2under_set"); a.Li(T2, NativeSwimAnimations.Dash);
        a.L("s2under_set");
        a.Sw(T2, S0, WantOffset); a.SwAbs(Zero, AnimationSpeed);
        a.J("nostroke");
        a.L("s2under_none");
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * StrokeAnimation); a.Beq(T0, Zero, "nostroke");
        // Drifting (no ✕ or □, after the plunge) he treads water, upright and kicking, as Spyro 2's swimmer does.
        a.I(12, T6, T1, ButtonCross | ButtonSquare); a.Bne(T1, Zero, "stroking");
        a.Lw(T1, S0, TimerOffset); a.I(10, T1, T1, PlungeFrames + 1); a.Bne(T1, Zero, "stroking");
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * TreadAnimation); a.Beq(T0, Zero, "stroking");
        a.SwapByte(AnimationNow, [GlideAnimation, SlowGlideAnimation, StrokeAnimation], TreadAnimation, FrameNow);
        a.SwapByte(AnimationNext, [GlideAnimation, SlowGlideAnimation, StrokeAnimation], TreadAnimation, FrameNext);
        a.Li(T2, TreadSpeed); a.SwAbs(T2, AnimationSpeed);
        a.J("nostroke");
        a.L("stroking");
        a.SwapByte(AnimationNow, [GlideAnimation, SlowGlideAnimation, TreadAnimation], StrokeAnimation, FrameNow);
        a.SwapByte(AnimationNext, [GlideAnimation, SlowGlideAnimation, TreadAnimation], StrokeAnimation, FrameNext);
        a.Li(T2, DriftStrokeSpeed);
        a.I(12, T6, T1, ButtonCross); a.Beq(T1, Zero, "notswim"); a.Li(T2, SwimStrokeSpeed); a.L("notswim");
        a.I(12, T6, T1, ButtonSquare); a.Beq(T1, Zero, "notdash"); a.Li(T2, DashStrokeSpeed); a.L("notdash");
        a.SwAbs(T2, AnimationSpeed);
        a.L("nostroke");
        // The glide's own moves out of it (□ held: its charge; △ after its first frames: the drop) wait for these to grow.
        a.SwAbs(Zero, GlideAirTime); a.SwAbs(Zero, StateTimer);
        // Use the swim controller's buttons and drop the glide's cached digital turn.
        if (particleUpdate != 0) a.SwAbs(Zero, GlideStickX);
        a.Li(T1, ~(ButtonSquare | ButtonCircle | ButtonCross | ButtonTriangle | ButtonUp | ButtonDown)); a.And(T5, T5, T1); a.And(T6, T6, T1);
        a.SwAbs(T5, Pressed); a.SwAbs(T6, Held);
        a.J("done");

        if (handleInterruptions)
        {
            a.L("hurt_underwater");
            a.Sw(Zero, S0, DashTicksOffset); a.Sw(Zero, S0, UnderThrustOffset);
            a.Lw(T0, S0, DiveVoiceOffset); a.Sw(T0, S0, SwimLoopWantedOffset);
            a.J("done");
        }

        // ---- Not diving: on the swim floor? (the floor under him has the swim-water record and he stands on it) ----
        a.L("notdive");
        a.LwAbs(T0, FloorFlag); a.I(12, T0, T0, 0x3F); a.Li(T1, 0x3F); a.Beq(T0, T1, "offfloor");
        a.LwAbs(T1, SpecialTable); a.Sll(T0, T0, 2); a.Addu(T1, T1, T0); a.Lw(T1, T1, 0); a.Lbu(T1, T1, 0);
        a.Li(T2, SwimRecordType); a.Bne(T1, T2, "offfloor");
        a.LwAbs(T3, FloorZ); a.Subu(T4, S2, T3); a.I(10, T4, T4, OnFloorHeight); a.Beq(T4, Zero, "offfloor");
        // Keep the surface mode during the jump for the player's air controls. A descending
        // jump that reaches this pool is nevertheless a new water entry, even in the same pool.
        a.Lw(T4, S0, WaterJumpPendingOffset); a.Beq(T4, Zero, "entry_mode");
        a.I(11, S1, T4, FirstDyingState); a.Beq(T4, Zero, "entry_mode");
        a.I(9, T3, T4, StandHeight + SurfaceReach); a.Slt(T4, T4, S2); a.Bne(T4, Zero, "entry_mode");
        a.LwAbs(T4, VerticalSpeed); a.Slt(T4, T4, Zero); a.Bne(T4, Zero, "fallin");
        a.L("entry_mode");
        // Falling, jumping or gliding into the water from outside it: a splash, and in deep water a plunge under it.
        a.Lw(T0, S0, ModeOffset); a.Bne(T0, Zero, "notentry");
        a.BranchIfAny(S1, AirStates, "fallin");
        if (airborneContact)
        {
            // A vertical landing can become standing in the native update before the swim controller sees contact.
            a.Bne(S1, Zero, "notentry");
            a.Lw(T4, Sp, 0x20);
            a.BranchIfAny(T4, AirStates, "fallin");
        }
        a.L("notentry");
        a.BranchIfAny(S1, AirStates, "inair");
        a.Sw(T3, S0, FloorOffset);
        a.J("onsurface");
        // At a shoreline the movement floor can see a neighboring bank. A swimmer at the
        // waterline stays in the swim only while the swim floor is beneath his center.
        a.L("offfloor");
        a.Lw(T0, S0, ModeOffset); a.Li(T1, ModeSurface); a.Bne(T0, T1, "dry");
        a.BranchIfAny(S1, AirStates, "inair");
        a.Sw(Zero, S0, WaterJumpPendingOffset);
        a.Lw(T3, S0, FloorOffset); a.I(9, T3, T3, StandHeight); a.Subu(T4, S2, T3); a.I(9, T4, T4, EdgeHold); a.I(11, T4, T4, 2 * EdgeHold + 1);
        a.Beq(T4, Zero, "dry");
        if (shoreFootprint)
        {
            a.Jal("shore_footprint");
            a.Beq(V0, Zero, "dry");
        }
        a.J("onsurface");
        // The host's native jump already matches Spyro 2's short tap and full held jump.
        a.L("inair");
        a.Lw(T0, S0, ModeOffset); a.Li(T1, ModeSurface); a.Bne(T0, T1, "done");
        a.Li(T0, JumpState); a.Bne(S1, T0, "done");
        a.LwAbs(T0, StateTimer); a.Bne(T0, Zero, "done");
        // Its first step: ✕ still held from the swim under water (it came up with it held): no jump, he floats on.
        a.Lw(T0, S0, LockOffset);
        if (surfaceButtonLatch) a.I(12, T0, T0, ButtonCross);
        a.Beq(T0, Zero, "jumpout");
        a.Lw(T2, S0, FloorOffset); a.I(9, T2, T3, StandHeight); a.SwAbs(T3, SpyroZ);
        a.SwAbs(Zero, VerticalSpeed); a.SwAbs(Zero, VerticalSpeed + 0xC); a.SwAbs(Zero, VerticalSpeed + 0x24);
        a.Call(SetState, StandState);
        // Holding Cross through the ascent can briefly select the jump state. Keep drawing the swim as it is cancelled.
        a.J("surface_idle_pose");
        a.L("jumpout");
        if (surfaceMotion)
        {
            a.Sw(Zero, S0, SurfaceSpeedOffset);
            a.Sw(Zero, S0, SurfaceInputOffset);
        }
        if (airborneContact) a.I(40, S0, Zero, AirLandingTickOffset);
        a.Li(T0, 1); a.Sw(T0, S0, WaterJumpPendingOffset);
        if (particleUpdate != 0)
        {
            a.Sw(Zero, S0, SurfaceRiseOffset); a.Sw(Zero, S0, SurfaceSplashOffset);
        }
        // Spyro 2 sprays water as he jumps, with the jump cue alone. The usual water
        // splash cue plays when he comes back down, or serves as the fallback here.
        a.Lw(A1 + 2, S0, WaterJumpDescriptorOffset); a.Bne(A1 + 2, Zero, "jumpout_effects");
        a.Lw(A1 + 2, S0, SplashDescriptorOffset);
        a.L("jumpout_effects");
        a.Li(A0, JumpSpray); a.Li(A1, 0); a.Li(A1 + 1, 0);
        a.Jal(particleUpdate != 0 ? "water_spray_sound" : "splash_cue");
        a.J("done");

        // An ordinary airborne entry settles into the surface swim. A jump from the pool briefly returns under the surface
        // where there is room. Both play the player water contact cue.
        a.L("fallin");
        a.Lw(T1, S0, WaterJumpPendingOffset);
        a.Sw(Zero, S0, WaterJumpPendingOffset);
        a.Sw(T3, S0, FloorOffset);
        a.I(9, T1, T1, EntryFromAir); a.Sw(T1, S0, EntryOffset);
        if (airborneContact)
        {
            a.Li(T2, EntryFromAir); a.Bne(T1, T2, "fall_depth_check");
            // The donor switches directly to the surface swim. The renderer carries the shallow dip.
            if (particleUpdate != 0)
            {
                a.I(40, S0, T2, AirLandingTickOffset);
                a.Sw(Zero, S0, SurfaceSplashOffset);
            }
            a.I(9, T3, T0, StandHeight); a.SwAbs(T0, SpyroZ);
            a.SwAbs(Zero, VerticalSpeed); a.SwAbs(Zero, VerticalSpeed + 0xC); a.SwAbs(Zero, VerticalSpeed + 0x24);
            a.Beq(S1, Zero, "fall_contact");
            a.Call(SetState, StandState); a.Move(S1, Zero);
            a.J("fall_contact");
            a.L("fall_depth_check");
        }
        a.Jal("deep");
        a.Bne(V0, Zero, "startdive");
        if (airborneContact) a.L("fall_contact");
        a.Jal("entry_cue");
        a.Li(A1, 0); a.Li(A1 + 1, 0);
        a.Jal(particleUpdate != 0 ? "entry_splash" : "splash_cue");
        a.Sw(Zero, S0, EntryOffset);
        a.Li(T0, ModeSurface); a.Sw(T0, S0, ModeOffset);
        a.J(airborneContact ? "onsurface" : "done");

        a.L("onsurface");
        a.Lw(T0, S0, ModeOffset); a.Bne(T0, Zero, "surf_entered");
        // Crossing the shoreline while grounded is a water contact too.
        if (shoreContact) a.Jal("water_contact");
        else
        {
            a.Lw(A1 + 2, S0, SplashDescriptorOffset); a.Beq(A1 + 2, Zero, "surf_entered");
            a.Jal("sound");
        }
        a.L("surf_entered");
        a.Li(T0, ModeSurface); a.Sw(T0, S0, ModeOffset);
        if (handleInterruptions)
        {
            a.Li(T0, HurtState); a.Bne(S1, T0, "surface_can_swim");
            a.Sw(Zero, S0, SurfaceSpeedOffset); a.Sw(Zero, S0, SurfaceInputOffset);
            a.J("done");
            a.L("surface_can_swim");
        }
        if (surfaceMotion)
        {
            a.Sw(Zero, S0, SurfaceInputOffset);
            a.LbuAbs(T0, SpyroYaw); a.Sll(T0, T0, 4); a.Sw(T0, S0, SurfaceHeadingOffset);
            a.Part.Emit(UniversalMips.EncodeI(15, 0, T0, 0), new(UniversalFixKind.LabelAddrHi, Label: "surface_motion"));
            a.Part.Emit(UniversalMips.EncodeI(9, T0, T0, 0), new(UniversalFixKind.LabelAddrLo, Label: "surface_motion"));
            a.SwAbs(T0, NativeSwimSurfaceMotion.Callback);
        }
        // Swimming speed.
        a.LwAbs(T0, Speed); a.Li(T1, SwimSpeed); a.Slt(T2, T1, T0); a.Beq(T2, Zero, "slow");
        a.SwAbs(T1, Speed);
        a.L("slow");
        // Spyro 2's swims where the level has them: his stroke moving, floating still.
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * NativeSwimAnimations.SurfaceSwim); a.Beq(T0, Zero, "s2surf_none");
        a.Li(T2, NativeSwimAnimations.SurfaceSwim); a.BranchIfAny(S1, MovingStates, "s2surf_set");
        a.Li(T2, NativeSwimAnimations.SurfaceIdle);
        a.L("s2surf_set");
        a.Sw(T2, S0, WantOffset); a.SwAbs(Zero, AnimationSpeed);
        a.J("nosurfstroke");
        a.L("s2surf_none");
        // Swimming, not walking: the stroke for his walk and run.
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * StrokeAnimation); a.Beq(T0, Zero, "nosurfstroke");
        a.BranchIfAny(S1, MovingStates, "surfstroke");
        a.BranchIfAny(S1, StillStates, "surffloat");
        a.J("nosurfstroke");
        a.L("surfstroke");
        a.SwapByte(AnimationNow, [.. SurfaceMoves, TreadAnimation], StrokeAnimation, FrameNow);
        a.SwapByte(AnimationNext, [.. SurfaceMoves, TreadAnimation], StrokeAnimation, FrameNext);
        a.Li(T2, SurfaceStrokeSpeed); a.SwAbs(T2, AnimationSpeed);
        a.J("nosurfstroke");
        // Still: he treads water, upright and kicking (his standing and waiting would stand him up in it); the stroke where
        // the level has no fall.
        a.L("surffloat");
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * TreadAnimation); a.Beq(T0, Zero, "surffloatstroke");
        a.SwapByte(AnimationNow, [.. SurfaceStill, StrokeAnimation], TreadAnimation, FrameNow);
        a.SwapByte(AnimationNext, [.. SurfaceStill, StrokeAnimation], TreadAnimation, FrameNext);
        a.Li(T2, TreadSpeed); a.SwAbs(T2, AnimationSpeed);
        a.J("nosurfstroke");
        a.L("surffloatstroke");
        a.SwapByte(AnimationNow, SurfaceStill, StrokeAnimation, FrameNow);
        a.SwapByte(AnimationNext, SurfaceStill, StrokeAnimation, FrameNext);
        a.Li(T2, FloatStrokeSpeed); a.SwAbs(T2, AnimationSpeed);
        a.L("nosurfstroke");
        a.LwAbs(T5, Pressed); a.LwAbs(T6, Held);
        // Hold the Cross latch through the ascent until the physical button is released.
        // Mask the press before the ground update, and preserve Held for the host's next pad transition.
        if (surfaceButtonLatch)
        {
            // The stock pad code can report a new press after the swim masks Held.
            // Remember the physical Square input while floating, including the update that surfaces him.
            a.Lw(T1, S0, LockOffset); a.And(T2, T1, T6); a.I(12, T2, T2, ButtonCross);
            a.I(12, T6, T3, ButtonSquare); a.Or(T2, T2, T3); a.Sw(T2, S0, LockOffset);

            a.And(T0, T5, T6); a.I(12, T0, T0, DiveButton);
            a.I(12, T1, T3, ButtonSquare); a.Beq(T3, Zero, "surface_press");
            a.Move(T0, Zero);
            a.L("surface_press");
        }
        else
        {
            a.Lw(T0, S0, LockOffset); a.Beq(T0, Zero, "unlocked");
            a.I(12, T6, T1, ButtonCross); a.Bne(T1, Zero, "unlocked");
            a.Sw(Zero, S0, LockOffset);
            a.L("unlocked");
            a.I(12, T5, T0, DiveButton);
        }
        MaskSurfaceActions(a, filterCrossPress);
        a.Beq(T0, Zero, "done");
        // Only where the water is deep enough (as in Spyro 2): the first floor under the swim floor is found with the
        // game's own floor search (0x8004D5EC: a0 a point, a1 how far down; v0 the floor's height, 0 none).
        a.Jal("deep");
        a.Beq(V0, Zero, "done");
        a.L("startdive");
        if (surfaceMotion) a.SwAbs(Zero, NativeSwimSurfaceMotion.Callback);
        if (airborneContact) a.I(40, S0, Zero, AirLandingTickOffset);
        a.I(40, S0, Zero, SparxBubbleAge);
        a.Sw(Zero, S0, DashTicksOffset); a.Sw(Zero, S0, UnderThrustOffset);
        a.Sw(Zero, S0, TurnRateOffset); a.Sw(Zero, S0, TurnHeldOffset);
        a.Sw(Zero, S0, BankOffset); a.Sw(Zero, S0, BankVelocityOffset);
        if (particleUpdate != 0)
        {
            EmitClearAnalogSwim(a);
            a.Sw(Zero, S0, DiveOriginOffset);
            a.Sw(Zero, S0, DiveSprayAge);
            a.Li(T1, 1); a.Sw(T1, S0, DiveBubblesOffset);
            a.Lw(T0, S0, EntryOffset); a.Bne(T0, Zero, "dive_origin_set");
            if (surfaceBob)
            {
                // Start the descent from the last rendered position, including the waterline motion.
                a.Lw(T0, S0, SwimDrawHeightOffset); a.Bne(T0, Zero, "dive_origin_store");
            }
            SwimSurfaceMount(a, S0);
            a.LwAbs(T0, SpyroZ); a.Addu(T0, T0, T3);
            if (surfaceBob) a.L("dive_origin_store");
            a.Sw(T0, S0, DiveOriginOffset);
            a.Move(A0, Zero); a.Jal("spray_start");
            a.L("dive_origin_set");
        }
        // Square from the surface uses the original dive cue. A fall uses the water contact cue.
        a.Sw(Zero, S0, DiveVoiceOffset);
        a.Jal("entry_cue"); a.Bne(T0, Zero, "dive_splash");
        a.Lw(T0, S0, DiveDescriptorOffset); a.Beq(T0, Zero, "dive_splash");
        a.Move(A1 + 2, T0); a.Li(T0, nativeDashAudio ? PlungeLoopBit : NativeSwimAnimations.Dive);
        a.Sw(T0, S0, DiveVoiceOffset); a.Sw(T0, S0, SwimLoopWantedOffset);
        a.L("dive_splash");
        a.Li(A1, DiveVolume); a.Li(A1 + 1, DiveSoundPitch);
        if (particleUpdate != 0)
        {
            a.Lw(T0, S0, EntryOffset); a.Bne(T0, Zero, "dive_fall_splash");
            a.Li(A0, SplashSound); a.Jal("sound"); a.J("dive_under");
            a.L("dive_fall_splash");
        }
        a.Jal(particleUpdate != 0 ? "entry_splash" : "splash_cue");
        if (particleUpdate != 0) a.L("dive_under");
        a.Li(T0, ModeDive); a.Sw(T0, S0, ModeOffset);
        // A water jump dips briefly on return. Skip the strong early part of a deliberate plunge.
        a.Lw(T2, S0, EntryOffset); a.Li(T3, EntryAfterJump);
        a.Li(T0, 0); a.Li(T1, DiveCross); a.Bne(T2, T3, "dive_start_depth");
        a.Li(T0, ReentryPlungeStart); a.Li(T1, ReentryDepth);
        a.L("dive_start_depth");
        a.Sw(T0, S0, TimerOffset);
        a.LwAbs(T0, SpyroX); a.Sw(T0, S0, LastXOffset); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, S0, LastXOffset + 4);
        // Give the native glide a collision position below the swim floor. The late pose draws the surface dive
        // along its own continuous descent until the visible model reaches the collision position.
        a.Lw(T3, S0, FloorOffset); a.Subu(T1, T3, T1); a.SwAbs(T1, SpyroZ);
        a.Call(SetState, GlideState);
        a.LwAbs(T0, PlayerPackage); a.Lw(T0, T0, 0x38 + 4 * NativeSwimAnimations.Dive); a.Beq(T0, Zero, "done");
        a.Lw(T1, S0, EntryOffset); a.Li(T2, EntryAfterJump); a.Li(T0, NativeSwimAnimations.Dive);
        a.Bne(T1, T2, "dive_start_pose");
        a.Li(T0, NativeSwimAnimations.UnderIdle);
        a.L("dive_start_pose"); a.Sw(T0, S0, WantOffset);
        a.J("done");

        a.L("dry");
        if (surfaceButtonLatch) a.Sw(Zero, S0, LockOffset);
        if (surfaceMotion)
        {
            a.Sw(Zero, S0, SurfaceSpeedOffset);
            a.Sw(Zero, S0, SurfaceInputOffset);
        }
        if (airborneContact) a.I(40, S0, Zero, AirLandingTickOffset);
        // Just out of the water (walking or running out): his own moves again in place of the stroke, from their start.
        a.I(40, S0, Zero, SparxBubbleAge);
        a.Sw(Zero, S0, WaterJumpPendingOffset);
        a.Lw(T0, S0, ModeOffset); a.Sw(Zero, S0, ModeOffset); a.Li(T1, ModeSurface); a.Bne(T0, T1, "done");
        a.BranchIfAny(S1, MovingStates, "ownmoves");
        a.BranchIfAny(S1, StillStates, "ownmoves");
        a.J("done");
        a.L("ownmoves");
        a.La(T0, StateAnimations); a.Addu(T0, T0, S1); a.Lbu(T4, T0, 0);
        // (his body's, head's and tail's animations and frames, 0x80078A70-75 and 0x80078A76-7B: the stroke, the fall, Spyro 2's
        // swims, ids 39-44)
        a.La(T5, AnimationNow); a.Li(T6, 6);
        a.L("own_part");
        a.Lbu(T2, T5, 0);
        a.I(9, T2, T1, -SwimIdsFirst); a.I(11, T1, T1, SwimIdsLast - SwimIdsFirst + 1); a.Bne(T1, Zero, "own_swim");
        a.Li(T1, StrokeAnimation); a.Beq(T2, T1, "own_swim");
        a.Li(T1, TreadAnimation); a.Bne(T2, T1, "own_next");
        a.L("own_swim");
        a.I(40, T5, T4, 0); a.I(40, T5, Zero, 6);
        a.L("own_next");
        a.I(9, T5, T5, 1); a.I(9, T6, T6, -1); a.Bne(T6, Zero, "own_part");
        // and its playing speed (the late part held it at 0 while Spyro 2's swims played)
        a.Sll(T1, T4, 2); a.La(T0, AnimationRecords + 3); a.Addu(T0, T0, T1); a.Lbu(T1, T0, 0); a.SwAbs(T1, AnimationSpeed);
        if (ownPose) a.Jal("own_shown");
        a.L("done");
        // No swim of Spyro 2's chosen this frame (a jump, a fall, a life lost, out of the water): none may stay in his animation
        // fields, or the game plays it on with its own frame counts (past its last frame: a bad frame, the game stops).
        a.Lw(T0, S0, WantOffset); a.Bne(T0, Zero, "done_swims"); a.Jal("ownswim");
        a.L("done_swims");
        a.Jal("swim_loop");
        if (cacheGlobals)
        {
            a.HasCachedGlobals = false;
            a.I(35, Sp, GlobalBase7, 0x24); a.I(35, Sp, GlobalBase8, 0x28);
        }
        a.Lw(Ra, Sp, 0x1C); a.I(35, Sp, S0, 0x10); a.I(35, Sp, S1, 0x14); a.I(35, Sp, S2, 0x18);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x30);

        // ownswim: every animation field (body, head, tail; now and next) holding one of Spyro 2's swims (39, 41-44; 40 is a level's
        // own) goes to the animation of his state, from its first frame, at its own speed.
        a.L("ownswim");
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "os_ret");
        a.LwAbs(T0, MovementState); a.La(T1, StateAnimations); a.Addu(T1, T1, T0); a.Lbu(T4, T1, 0);
        a.La(T5, AnimationNow); a.Li(T6, 6); a.Li(T3, 0);
        a.L("os_part");
        a.Lbu(T2, T5, 0);
        a.I(9, T2, T1, -SwimIdsFirst); a.I(11, T1, T1, SwimIdsLast - SwimIdsFirst + 1); a.Beq(T1, Zero, "os_next");
        a.Li(T1, 40); a.Beq(T2, T1, "os_next");
        a.I(40, T5, T4, 0); a.I(40, T5, Zero, 6); a.Li(T3, 1);
        a.L("os_next");
        a.I(9, T5, T5, 1); a.I(9, T6, T6, -1); a.Bne(T6, Zero, "os_part");
        a.Beq(T3, Zero, "os_ret");
        a.SbAbs(Zero, AnimationPhase); a.SbAbs(Zero, AnimationPhase + 1); a.SbAbs(Zero, AnimationPhase + 2);
        a.Sll(T1, T4, 2); a.La(T0, AnimationRecords + 3); a.Addu(T0, T0, T1); a.Lbu(T1, T0, 0); a.SwAbs(T1, AnimationSpeed);
        if (ownPose)
        {
            // own_shown: the game keeps which state's pose it shows and how it is changing it (0x80078AB4, 0x80078AAC). With his own
            // animation (t4) put back they must say so too: a pose shown as the fall's would end with the fall's landing, on another
            // animation's last frame and the one after it, which isn't there (a bad frame, the game stops).
            a.L("own_shown");
            a.La(T5, AnimationNow); a.Lbu(T1, T5, 1); a.Bne(T1, T4, "os_ret");
            a.LwAbs(T0, MovementState); a.Sw(T0, T5, (int)(PoseShown - AnimationNow)); a.Sw(Zero, T5, (int)(PoseChange - AnimationNow));
        }
        a.L("os_ret");
        a.Ret();

        // Keep the normal follow distance at the surface when the path is wet.
        // Older controllers used a short tether even in an open bay.
        int surfaceReach = swimView ? 2496 : CameraBehind;
        a.L("camup");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x18); a.Sw(T1, Sp, 0x14);
        a.LwAbs(T2, CameraZ - 8); a.LwAbs(T0, SpyroX); a.Subu(T2, T2, T0);
        a.LwAbs(T3, CameraZ - 4); a.LwAbs(T0, SpyroX + 4); a.Subu(T3, T3, T0);
        a.L("cu_halve");
        a.Li(T4, surfaceReach); a.Slt(T5, T4, T2); a.Bne(T5, Zero, "cu_far"); a.Slt(T5, T4, T3); a.Bne(T5, Zero, "cu_far");
        a.Li(T4, -surfaceReach); a.Slt(T5, T2, T4); a.Bne(T5, Zero, "cu_far"); a.Slt(T5, T3, T4); a.Bne(T5, Zero, "cu_far");
        a.J("cu_near");
        a.L("cu_far");
        a.Sra(T2, T2, 1); a.Sra(T3, T3, 1); a.J("cu_halve");
        a.L("cu_near");
        a.LwAbs(A0, SpyroX); a.Addu(A0, A0, T2); a.LwAbs(A1, SpyroX + 4); a.Addu(A1, A1, T3);
        a.Sw(A0, Sp, 0x10); a.Sw(A1, Sp, 0x1C);
        a.Jal(trackDiveFloor ? "swim_camera_floor" : "inwater");
        a.Lw(T0, Sp, 0x10); a.Lw(T2, Sp, 0x1C); a.Bne(V0, Zero, "cu_put");
        a.LwAbs(T0, SpyroX); a.LwAbs(T2, SpyroX + 4);
        if (trackDiveFloor) a.Lw(V0, S0, FloorOffset);
        a.L("cu_put");
        a.SwAbs(T0, CameraZ - 8); a.SwAbs(T0, CameraWorkZ - 8); a.SwAbs(T2, CameraZ - 4); a.SwAbs(T2, CameraWorkZ - 4);
        a.Lw(T1, Sp, 0x14);
        if (trackDiveFloor) a.Addu(T1, T1, V0);
        else { a.Lw(T0, S0, FloorOffset); a.Addu(T1, T1, T0); }
        a.SwAbs(T1, CameraZ); a.SwAbs(T1, CameraWorkZ);
        a.Lw(Ra, Sp, 0x18);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);

        // A point query for the camera, effects and shoreline stays on the current layer.
        // A movement step can follow more of the terrain's grade. Both probes return zero
        // at a dry bank or a different layer, and the new controller returns the floor height on success.
        a.L("inwater");
        if (trackDiveFloor)
        {
            a.Li(T1, DiveFloorStep); a.Li(T2, 8); a.J("swim_floor_query");
            a.L("swim_step_floor");
            a.Li(T1, DiveFloorStep); a.Move(T2, T1); a.J("swim_floor_query");
            a.L("swim_camera_point");
            a.Li(T1, CameraWaterReach); a.Move(T2, T1);
            a.L("swim_floor_query");
        }
        const int queryRange = 0x1C, queryResults = 0x20;
        int floorFrame = trackDiveFloor ? 0x40 : 0x28;
        int floorLink = trackDiveFloor ? 0x3C : 0x20;
        a.I(9, Sp, Sp, -floorFrame); a.Sw(Ra, Sp, floorLink);
        a.Sw(A0, Sp, 0x10); a.Sw(A1, Sp, 0x14);
        if (trackDiveFloor)
        {
            a.Sw(T2, Sp, queryRange);
            EmitFloorResultTransfer(a, queryResults, restore: false);
        }
        a.Lw(T0, S0, FloorOffset);
        if (trackDiveFloor) a.Addu(T0, T0, T1);
        else a.I(9, T0, T0, DiveFloorStep);
        a.Sw(T0, Sp, 0x18);
        a.I(9, Sp, A0, 0x10); a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch));
        if (trackDiveFloor) a.Sll(A1, T1, 1);
        else a.Li(A1, 2 * DiveFloorStep);
        a.Lw(T3, S0, FloorOffset); a.Subu(T4, V0, T3);
        if (trackDiveFloor)
        {
            a.Beq(V0, Zero, "in_no");
            a.Lw(T2, Sp, queryRange); a.Addu(T4, T4, T2);
            a.Sll(T2, T2, 1); a.I(9, T2, T2, 1);
            a.R(T4, T2, T4, 0, 0x2B); // Unsigned comparison also rejects a negative adjusted difference.
        }
        else
        {
            a.I(9, T4, T4, 8); a.I(11, T4, T4, 17);
        }
        a.Beq(T4, Zero, "in_no");
        a.LwAbs(T0, FloorFlag); a.I(12, T0, T0, 0x3F); a.Li(T1, 0x3F); a.Beq(T0, T1, "in_no");
        a.LwAbs(T1, SpecialTable); a.Sll(T0, T0, 2); a.Addu(T1, T1, T0); a.Lw(T1, T1, 0); a.Lbu(T1, T1, 0);
        a.Li(T2, SwimRecordType); a.Bne(T1, T2, "in_no");
        if (!trackDiveFloor) a.Li(V0, 1);
        a.J("in_ret");
        a.L("in_no");
        a.Li(V0, 0);
        a.L("in_ret");
        if (trackDiveFloor) EmitFloorResultTransfer(a, queryResults, restore: true);
        a.Lw(Ra, Sp, floorLink);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, floorFrame);
        if (trackDiveFloor) EmitSwimCameraFloor(a, swimView);

        if (shoreFootprint)
        {
            a.L("shore_footprint");
            if (trackDiveFloor)
            {
                a.LwAbs(A0, SpyroX); a.LwAbs(A1, SpyroX + 4); a.J("inwater");
            }
            else
            {
                // The older probe needs a wrapper to leave the game's collision results intact.
                const int query = 0x10, savedLink = 0x2C;
                a.I(9, Sp, Sp, -0x30); a.Sw(Ra, Sp, savedLink);
                EmitFloorResultTransfer(a, query, restore: false);
                a.LwAbs(A0, SpyroX); a.LwAbs(A1, SpyroX + 4); a.Jal("inwater");
                EmitFloorResultTransfer(a, query, restore: true);
                a.Lw(Ra, Sp, savedLink);
                a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x30);
            }
        }

        // t0 is the kind of entry and a3 is its authored sound, if available.
        // An airborne entry plays the player contact cue, with the regular splash as a fallback.
        a.L("entry_cue");
        a.Lw(T0, S0, EntryOffset); a.Lw(A1 + 2, S0, SplashDescriptorOffset);
        if (airborneContact) a.Beq(T0, Zero, "entry_cue_done");
        else { a.Li(T1, EntryAfterJump); a.Bne(T0, T1, "entry_cue_done"); }
        a.Lw(T1, S0, WaterReentryDescriptorOffset); a.Beq(T1, Zero, "entry_cue_done");
        a.Move(A1 + 2, T1);
        a.L("entry_cue_done"); a.Ret();

        // deep -> v0 1 when the water under Spyro is deep enough to dive (as in Spyro 2): the first floor under the swim floor,
        // found with the game's own floor search (0x8004D5EC: a0 a point, a1 how far down; v0 the floor's height, 0 none), is
        // at least DiveMinDepth under it.
        a.L("deep");
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x20);
        a.LwAbs(T0, SpyroX); a.Sw(T0, Sp, 0x10); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, Sp, 0x14);
        a.Lw(T3, S0, FloorOffset); a.I(9, T3, T0, -32); a.Sw(T0, Sp, 0x18);
        a.I(9, Sp, A0, 0x10); a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch)); a.Li(A0 + 1, DeepSearch);
        a.Beq(V0, Zero, "deep_no");
        a.Lw(T3, S0, FloorOffset); a.Subu(T4, T3, V0); a.I(10, T4, T4, DiveMinDepth); a.Bne(T4, Zero, "deep_no");
        a.Li(V0, 1); a.J("deep_ret");
        a.L("deep_no");
        a.Li(V0, 0);
        a.L("deep_ret");
        a.Lw(Ra, Sp, 0x20);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x28);

        // Crossing the bank or surfacing uses the landing burst and player water contact cue.
        a.L("water_contact");
        a.Li(A1, 0); a.Li(A1 + 1, SurfaceSoundPitch);
        a.Lw(A1 + 2, S0, WaterReentryDescriptorOffset);
        a.Bne(A1 + 2, Zero, "water_contact_cue");
        a.Lw(A1 + 2, S0, SplashDescriptorOffset);
        a.L("water_contact_cue");
        if (particleUpdate != 0)
        {
            a.Li(A0, LandingSpray); a.J("water_spray_sound");
            a.L("entry_splash");
            if (!airborneContact)
            {
                a.Lw(T0, S0, EntryOffset); a.Li(T1, EntryAfterJump); a.Bne(T0, T1, "splash_cue");
            }
            a.Li(A0, LandingSpray); a.J("water_spray_sound");
        }
        // The physics-only controller uses the level's own splash through its spawn routine.
        a.L("splash_cue");
        a.Move(A0, Zero);
        if (particleUpdate != 0) a.L("water_spray_sound");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x10); a.Sw(A1, Sp, 0x14); a.Sw(A1 + 1, Sp, 0x18);
        a.Sw(A1 + 2, Sp, 0x1C);
        if (particleUpdate != 0)
        {
            a.Beq(A0, Zero, "splash_stock");
            a.Jal("spray_start"); a.J("splash_sound");
            a.L("splash_stock");
        }
        a.LwAbs(T0, SpawnRoutine); a.Beq(T0, Zero, "splash_sound");
        a.Li(A0, SplashClass);
        a.R(T0, 0, Ra, 0, 9); a.Move(A0 + 1, Zero);                                                // jalr t0 (a1 = 0)
        a.L("splash_sound");
        a.Li(A0, SplashSound); a.Lw(A1, Sp, 0x14); a.Lw(A1 + 1, Sp, 0x18);
        a.Lw(A1 + 2, Sp, 0x1C); a.Jal("sound");
        a.Lw(Ra, Sp, 0x10);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);

        // sound (a0 fallback selector, a1 volume, a2 pitch; a3: imported level and descriptor plus one).
        // Apply the original mix level. Clear overrides after the call even if the host found no free voice.
        a.L("sound");
        a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x14);
        if (nativeDashAudio) a.La(T3, SpyroX);
        a.Beq(A1 + 2, Zero, "snd_fallback");
        a.Move(A1 + 1, Zero);
        if (!nativeDashAudio)
        {
            // Older exports used a variable-pitch background splash.
            a.Lw(T0, S0, SplashDescriptorOffset); a.Bne(A1 + 2, T0, "snd_import");
            a.Lw(T1, S0, SplashPitchOffset); a.Beq(T1, Zero, "snd_import");
            a.Sw(A1 + 2, Sp, 0x10);
            a.Part.Emit(UniversalMips.EncodeJ(3, Random)); a.Nop();
            a.Lw(T1, S0, SplashPitchOffset);
            a.R(Zero, T1, T2, 16, 2); a.I(12, T1, T1, 0xFFFF);
            a.Subu(T2, T2, T1); a.I(9, T2, T2, 1);
            a.R(V0, T2, Zero, 0, 0x1B);                        // divu
            a.R(Zero, Zero, A1 + 1, 0, 0x10);                 // mfhi
            a.Addu(A1 + 1, A1 + 1, T1);
            a.Lw(A1 + 2, Sp, 0x10);
            a.L("snd_import");
        }
        a.I(12, A1 + 2, A0, 0xFFFF); a.I(9, A0, A0, -1);
        a.R(Zero, A1 + 2, A1, 16, 2);
        a.J("snd_level");
        a.L("snd_fallback");
        a.LwAbs(T0, SoundMap); a.Beq(T0, Zero, "snd_ret");
        a.Addu(T0, T0, A0); a.Lbu(A0, T0, 0);
        a.L("snd_level");
        a.LwAbs(T1, SoundOverride);
        a.Beq(A1, Zero, "snd_vol"); a.I(13, T1, T1, 1);
        a.I(15, 0, At, UniversalMips.Hi(SoundVolume)); a.I(41, At, A1, UniversalMips.Lo(SoundVolume)); a.I(41, At, A1, UniversalMips.Lo(SoundVolume + 2));
        a.L("snd_vol");
        a.Beq(A1 + 1, Zero, "snd_pitch"); a.I(13, T1, T1, 2);
        a.I(15, 0, At, UniversalMips.Hi(SoundPitch)); a.I(41, At, A1 + 1, UniversalMips.Lo(SoundPitch));
        a.L("snd_pitch");
        a.SwAbs(T1, SoundOverride);
        // Mode 4 forces both channels to 0x2000 on the next mixer update. Mode 16
        // keeps the cue's levels and still tags the voice with Spyro for loop ownership.
        if (nativeDashAudio) a.Move(A1, T3); else a.La(A1, SpyroX);
        a.Li(A1 + 1, PreserveCueVolume);
        a.Part.Emit(UniversalMips.EncodeJ(3, PlaySound)); a.Move(A1 + 2, Zero);
        a.LwAbs(T1, SoundOverride); a.Li(T2, ~3); a.And(T1, T1, T2); a.SwAbs(T1, SoundOverride);
        a.L("snd_ret");
        a.Lw(Ra, Sp, 0x14);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x18);

        if (nativeDashAudio) EmitNativeSwimLoops(a); else EmitSwimLoop(a);

        if (particleUpdate != 0)
        {
            EmitUnderwaterSteering(a);
            EmitStickDepth(a, matchSwimRelease);
            if (surfaceMotion) EmitSurfaceMotion(a);
            EmitLate(a, particleUpdate, surfaceBob, airborneContact, matchSwimRelease, surfacePoseAtWaterline,
                surfaceMotion, immediateSwimStart, depthBubbles, breathBubbles, cameraClearance, trackDiveFloor, swimView, shimmerSlots, packetBytes);
            if (compactPackets) EmitFramePacketAllocator(a);
        }

        a.Data("data");
        int stateBytes = particleUpdate == 0 ? DataBytes : FramePacketsAt(shimmerSlots) + 2 * packetBytes;
        for (int i = 0; i < stateBytes / 4; i++) a.Part.Emit(0);
        if (particleUpdate != 0)
        {
            a.Data("play_ticks");
            var ticks = NativeSwimAnimations.PlaybackTicks();
            for (int i = 0; i < ticks.Length; i += 4) a.Part.Emit(BinaryPrimitives.ReadUInt32LittleEndian(ticks.AsSpan(i)));
            if (surfaceBob)
            {
                a.Data("surface_bob_samples");
                var samples = NativeSwimAnimations.SurfaceBobSamples;
                Span<byte> packed = stackalloc byte[(samples.Length + 3) & ~3];
                packed.Clear();
                System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples).CopyTo(packed);
                for (int i = 0; i < packed.Length; i += 4) a.Part.Emit(BinaryPrimitives.ReadUInt32LittleEndian(packed[i..]));
            }
        }
        if (schedule) a.Schedule();
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([a.Part], at);
        if (symbols != null)
            foreach (var (name, address) in labels) symbols.Add(name, address);
        return (code, labels["entry"], labels["data"], particleUpdate != 0 ? labels["late"] : 0);
    }

    private static void EmitSwimLoop(Asm a)
    {
        a.L("swim_loop");
        a.Lw(A1 + 2, S0, DashDescriptorOffset); a.Beq(A1 + 2, Zero, "swim_loop_return");
        a.Lw(T0, S0, SwimLoopWantedOffset); a.Lw(T1, S0, SwimLoopWasWantedOffset);
        a.Beq(T0, Zero, "swim_loop_request");
        // Start when the dive or dash reaches the rendered blend. A held Square can continue
        // from the plunge into the dash on the same voice.
        a.Bne(T1, Zero, "swim_loop_request");
        a.Lw(T2, S0, WantOffset); a.Beq(T2, Zero, "swim_loop_request");
        a.Lbu(T2, S0, PlayNext); a.Beq(T2, T0, "swim_loop_request");
        a.Lbu(T2, S0, PlayCur); a.Beq(T2, T0, "swim_loop_request");
        a.Move(T0, Zero);
        a.L("swim_loop_request");
        a.Sw(T0, S0, SwimLoopWasWantedOffset);
        a.Or(T1, T1, T0); a.Beq(T1, Zero, "swim_loop_return");

        // Find only the active dash voice for Spyro's position and descriptor. A stolen voice
        // cannot be stopped by its former owner, and no SPU voice keeps a pointer into the overlay.
        a.I(12, A1 + 2, T2, 0xFFFF); a.I(9, T2, T2, -1);
        a.La(T3, SoundVoices); a.La(T4, SpyroX); a.Li(A0, 0);
        a.L("swim_loop_find");
        a.Lw(T5, T3, 0); a.Bne(T5, T4, "swim_loop_next");
        a.Lbu(T5, T3, 13); a.Bne(T5, T2, "swim_loop_next");
        a.I(37, T3, T5, 14); a.Nop(); a.I(12, T5, T5, 1); a.Bne(T5, Zero, "swim_loop_found");
        a.L("swim_loop_next");
        a.I(9, T3, T3, 28); a.I(9, A0, A0, 1); a.I(10, A0, T5, 24); a.Bne(T5, Zero, "swim_loop_find");
        a.Beq(T0, Zero, "swim_loop_return");
        // Tail calls preserve the controller's return address.
        a.J("sound");
        a.L("swim_loop_found");
        a.Bne(T0, Zero, "swim_loop_return");
        a.Part.Emit(UniversalMips.EncodeJ(2, StopSound)); a.Li(A1, 4);
        a.L("swim_loop_return");
        a.Ret();
    }

    /// <summary>The liquids' moving light alone (<see cref="LiquidsMove"/>: a random level's lava, ooze and water that Spyro doesn't
    /// swim in): an entry that goes on to the level's own update <paramref name="levelUpdate"/> (with <see cref="RuntimeChain"/> it first
    /// hooks the late part into the level's particle update), and the late part (the shimmer, then the level's particle update
    /// <paramref name="particleUpdate"/>), its data laid out as the swim controller's (the light's table and the materials' kinds at
    /// the same places).</summary>
    public static (byte[] Code, uint Entry, uint Data, uint Late) LiquidLightParts(uint at, uint levelUpdate, uint particleUpdate)
    {
        if (particleUpdate == 0) throw new ArgumentException("The liquids' light needs the level's particle update.", nameof(particleUpdate));
        var a = new Asm();
        a.L("entry");
        if (particleUpdate == RuntimeChain)
        {
            a.Part.Emit(UniversalMips.EncodeI(15, 0, T1, 0), new(UniversalFixKind.LabelAddrHi, Label: "late"));
            a.Part.Emit(UniversalMips.EncodeI(9, T1, T1, 0), new(UniversalFixKind.LabelAddrLo, Label: "late"));
            a.Part.Emit(UniversalMips.EncodeI(15, 0, T2, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
            a.Part.Emit(UniversalMips.EncodeI(9, T2, T2, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
            a.LwAbs(T0, ParticleUpdateGlobal); a.Beq(T0, T1, "lq_hooked");
            a.Sw(T0, T2, ChainOffset); a.SwAbs(T1, ParticleUpdateGlobal);
            a.L("lq_hooked");
        }
        a.Part.Emit(UniversalMips.EncodeJ(2, levelUpdate)); a.Nop();
        a.L("late");
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x10); a.Sw(A0, Sp, 0x14); a.Sw(A1, Sp, 0x18); a.Sw(A1 + 1, Sp, 0x1C); a.Sw(A1 + 2, Sp, 0x20);
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "lq_done");
        a.Jal("shimmer");
        a.L("lq_done");
        a.Lw(Ra, Sp, 0x10); a.Lw(A0, Sp, 0x14); a.Lw(A1, Sp, 0x18); a.Lw(A1 + 1, Sp, 0x1C); a.Lw(A1 + 2, Sp, 0x20); a.I(9, Sp, Sp, 0x28);
        EmitChain(a, particleUpdate);
        EmitShimmer(a, LiquidShimmerAt);
        a.L("data");
        for (int i = 0; i < (LiquidShimmerAt + ShimmerBytes) / 4; i++) a.Part.Emit(0);
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([a.Part], at);
        return (code, labels["entry"], labels["data"], labels["late"]);
    }

    /// <summary>The liquids' light alone keeps only the chain word of the swim controller's data (<see cref="ChainOffset"/>); its light's
    /// table follows it, and the materials' kinds at <see cref="LiquidKindsOffset"/>.</summary>
    internal const int LiquidShimmerAt = ChainOffset + 4, LiquidKindsOffset = LiquidShimmerAt + ShimmerKinds;

    /// <summary>The most memory the liquids' light takes after a level's code (as <see cref="RoomNeeded"/>).</summary>
    public static int LiquidRoomNeeded { get; } = LiquidLightParts(0x80080000, 0x80010000, 0x80010004).Code.Length + NativeMobySaveMap.HeadBytes + 12 + 32;

    private static void MaskSurfaceActions(Asm a, bool filterCrossPress)
    {
        a.Li(T1, ~(ButtonSquare | ButtonCircle | DiveButton)); a.And(T5, T5, T1); a.And(T6, T6, T1);
        if (filterCrossPress)
        {
            a.Lw(T3, S0, LockOffset);
            a.I(12, T3, T3, ButtonCross);
            a.R(T3, Zero, T3, 0, 0x27); // nor: clear only the latched Cross press.
            a.And(T5, T5, T3);
        }
        a.SwAbs(T5, Pressed); a.SwAbs(T6, Held);
    }

    /// <summary>The late part (in place of the level's particle update, after the game has moved Spyro this frame): while he
    /// swims, and the game's Spyro is drawn (not the look's, which leans by itself), his pitch and the surface's bob, kept in the
    /// data and put back by the controller before the game moves him again; then the level's own particle update.</summary>
    private static void EmitLate(Asm a, uint particleUpdate, bool surfaceBob, bool airborneContact, bool matchSwimRelease,
        bool surfacePoseAtWaterline, bool surfaceMotion, bool immediateSwimStart, bool depthBubbles, bool breathBubbles,
        bool cameraClearance, bool trackDiveFloor, bool swimView, int shimmerSlots, int packetBytes)
    {
        const int T7 = 15, T8 = 24;
        a.L("late");
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x10); a.Sw(A0, Sp, 0x14); a.Sw(A1, Sp, 0x18); a.Sw(A1 + 1, Sp, 0x1C); a.Sw(A1 + 2, Sp, 0x20);
        if (surfaceMotion) a.SwAbs(Zero, NativeSwimSurfaceMotion.Callback);
        a.Jal("swim_restore_pad");
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "late_done");
        bool movesLiquidLight = !a.CompactPackets || shimmerSlots > 0;
        if (movesLiquidLight) a.Jal("shimmer");                 // move the level's liquid colours before drawing
        a.Jal("pose");                                        // his pitch, bob and Spyro 2's swims
        a.Jal("shore_pose");
        a.Jal("fx");                                          // strokes heard, the screen under water, bubbles
        a.L("late_done");
        a.Lw(Ra, Sp, 0x10); a.Lw(A0, Sp, 0x14); a.Lw(A1, Sp, 0x18); a.Lw(A1 + 1, Sp, 0x1C); a.Lw(A1 + 2, Sp, 0x20); a.I(9, Sp, Sp, 0x28);
        EmitChain(a, particleUpdate);
        if (movesLiquidLight) EmitShimmer(a, DataBytes, shimmerSlots);
        EmitEffects(a, surfacePoseAtWaterline, surfaceMotion, depthBubbles, breathBubbles, cameraClearance, trackDiveFloor, swimView,
            FramePacketsAt(shimmerSlots), packetBytes);

        // pose: while he swims, and the game's Spyro is drawn (not the look's, which leans by itself), his pitch and the surface's
        // bob, and Spyro 2's swims.
        a.L("pose");
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T7, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, T7, T7, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.LwAbs(T0, LookHideFlag); a.Bne(T0, Zero, "pose_ret");
        if (a.HandlesInterruptions)
        {
            // Damage can arrive between the early controller and this draw callback.
            a.LwAbs(T0, MovementState); a.Li(T1, HurtState); a.Bne(T0, T1, "pose_can_swim");
            a.Sw(Zero, T7, WantOffset); a.Sw(Zero, T7, PlayOffset);
            a.Sw(Zero, T7, SwimDrawHeightOffset); a.Sw(Zero, T7, UnderThrustOffset);
            a.J("ownswim");
            a.L("pose_can_swim");
        }
        a.Lw(T0, T7, ModeOffset); a.Bne(T0, Zero, "late_swim");
        a.Sw(Zero, T7, PitchOffset); a.Sw(Zero, T7, PitchFineOffset); a.Sw(Zero, T7, SwimDrawHeightOffset);
        if (surfaceBob) a.Sw(Zero, T7, PhaseOffset);
        a.I(40, T7, Zero, PlayCur); a.J("pose_ret");
        a.L("late_swim");
        // The fallback rhythm: t2 a triangle wave, -8..8, over 32 updates. The imported poses have their own rock.
        a.Lw(T1, T7, PhaseOffset); a.I(9, T1, T1, 1); a.Sw(T1, T7, PhaseOffset);
        a.I(12, T1, T2, 31); a.I(10, T2, T3, 16); a.Bne(T3, Zero, "late_up");
        a.Li(T3, 32); a.Subu(T2, T3, T2);
        a.L("late_up");
        a.I(9, T2, T2, -8);
        a.Lw(T8, T7, WantOffset);
        if (surfaceMotion) EmitSurfaceInputPose(a, T7, T8);
        if (surfacePoseAtWaterline) EmitSurfacePoseSelection(a, T7, T8);
        a.Beq(T8, Zero, "late_rhythm"); a.Li(T2, 0);
        a.L("late_rhythm");
        // t4 his height now, t3 how far it moved since the last frame.
        a.LwAbs(T4, SpyroZ); a.Lw(T3, T7, LastZOffset); a.Sw(T4, T7, LastZOffset); a.Subu(T3, T4, T3);
        a.Li(T5, ModeDive); a.Bne(T0, T5, "late_surface");
        if (surfaceBob)
        {
            a.Beq(T8, Zero, "late_underwater");
            a.Sw(Zero, T7, PhaseOffset);
            a.L("late_underwater");
        }
        EmitUnderwaterPitch(a, T7, matchSwimRelease);
        // On the surface (not in the air from it): level with his rocking, and bobbing.
        a.L("late_surface");
        a.LwAbs(T0, MovementState);
        foreach (int air in AirStates) { a.Li(T6, air); a.Beq(T0, T6, "late_level"); }
        a.Li(T5, SurfacePitch); a.Beq(T8, Zero, "late_ownpitch"); a.Li(T5, 0); a.L("late_ownpitch");
        a.Move(T6, T2); for (int k = 1; k < Rock; k++) a.Addu(T6, T6, T2); a.Addu(T5, T5, T6);
        a.Move(T6, T2); for (int k = 1; k < BobHeight; k++) a.Addu(T6, T6, T2);
        if (surfaceBob)
        {
            // The donor also moves the body's origin. Keep that vertical cycle independent of the pose clock.
            a.Beq(T8, Zero, "late_draw_bob");
            a.Lw(T0, T7, SurfaceRiseOffset); a.Bne(T0, Zero, "late_reset_bob");
            a.I(11, T1, T0, NativeSwimAnimations.SurfaceBobSamples.Length); a.Bne(T0, Zero, "late_sample_bob");
            a.Move(T1, Zero); a.Sw(T1, T7, PhaseOffset);
            a.L("late_sample_bob");
            a.Part.Emit(UniversalMips.EncodeI(15, 0, T0, 0), new(UniversalFixKind.LabelAddrHi, Label: "surface_bob_samples"));
            a.Part.Emit(UniversalMips.EncodeI(9, T0, T0, 0), new(UniversalFixKind.LabelAddrLo, Label: "surface_bob_samples"));
            a.Addu(T0, T0, T1); a.I(32, T0, T6, 0); a.Nop();
            a.J("late_draw_bob");
            a.L("late_reset_bob");
            a.Sw(Zero, T7, PhaseOffset);
            a.L("late_draw_bob");
        }
        a.Addu(T4, T4, T6); a.SwAbs(T4, SpyroZ); a.Sw(T6, T7, BobOffset);
        a.J("late_aim");
        a.L("late_level");
        if (surfaceBob)
        {
            a.Beq(T8, Zero, "late_level_pitch");
            a.Sw(Zero, T7, PhaseOffset);
            a.L("late_level_pitch");
        }
        a.Li(T5, 0);
        a.L("late_aim");
        // Ease toward the pitch for a climb, descent or surface pose in 12-bit angles.
        a.Sll(T5, T5, 4);
        a.Lw(T3, T7, PitchFineOffset); a.Subu(T0, T5, T3); a.Sra(T6, T0, 2);
        a.Bne(T6, Zero, "late_pitch_step"); a.Beq(T0, Zero, "late_pitch_write"); a.Li(T6, 1);
        a.L("late_pitch_step");
        a.Addu(T3, T3, T6);
        a.L("late_pitch_write");
        a.Sw(T3, T7, PitchFineOffset); a.Sra(T3, T3, 4); a.Sw(T3, T7, PitchOffset);
        a.LbuAbs(T6, SpyroPitch); a.I(13, T6, T6, 0x100);
        a.Lw(T0, T7, ModeOffset); a.Li(T1, ModeDive); a.Bne(T0, T1, "late_save_rotation");
        a.LbuAbs(T0, SpyroRoll); a.Sll(T0, T0, 16); a.Or(T6, T6, T0); a.I(13, T6, T6, 0x200);
        a.Lw(T0, T7, BankOffset); a.Sra(T0, T0, 4); a.SbAbs(T0, SpyroRoll);
        a.L("late_save_rotation");
        a.Sw(T6, T7, SavedPitchOffset); a.SbAbs(T3, SpyroPitch);
        EmitPlay(a, immediateSwimStart);
        EmitDiveDepth(a, T7);
        EmitSurfaceRise(a, T7, airborneContact);
        a.L("pose_ret");
        a.Ret();
        a.Data("dive_pitch_frames");
        foreach (int pitch in DivePitchFrames) a.Part.Emit(unchecked((uint)pitch));
        a.Data("dive_depth_frames");
        foreach (int depth in DiveDepthFrames) a.Part.Emit((uint)depth);
        if (airborneContact)
        {
            a.Data("air_landing_heights");
            for (int i = 0; i < AirLandingHeights.Length; i += 2)
                a.Part.Emit(unchecked((ushort)AirLandingHeights[i] | ((uint)(ushort)AirLandingHeights[i + 1] << 16)));
        }
        EmitShorePose(a);
    }

    private static void EmitSurfaceMotion(Asm a)
    {
        const int A2 = 6;
        a.L("surface_motion");
        a.LwAbs(T3, MovementState);
        a.BranchIfAny(T3, [.. MovingStates, .. StillStates], "surface_motion_step");
        a.J("surface_motion_native");
        a.L("surface_motion_step");
        a.LwAbs(T6, CurrentPhysicsPad);
        a.Lw(T3, T6, 0x10); a.Beq(T3, Zero, "surface_motion_dpad");
        // The pad driver already calibrates both axes and applies the 48-unit dead zone.
        // Summer Forest scales the length of that calibrated stick vector.
        a.Li(T5, StickCenter);
        a.Lbu(T0, T6, PadLeftStick); a.Lbu(T1, T6, PadLeftStick + 1);
        a.Subu(T0, T0, T5); a.Subu(T1, T1, T5);
        a.Or(T4, T0, T1); a.Beq(T4, Zero, "surface_motion_dpad");
        a.I(9, Sp, Sp, -0x20);
        a.Sw(A0, Sp, 0x10); a.Sw(A1, Sp, 0x14); a.Sw(A2, Sp, 0x18); a.Sw(Ra, Sp, 0x1C);
        a.R(T0, T0, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12); a.Nop(); a.Nop();
        a.R(T1, T1, Zero, 0, 0x18); a.R(Zero, Zero, T1, 0, 0x12);
        a.Part.Emit(UniversalMips.EncodeJ(3, NativeSquareRoot)); a.Addu(A0, T0, T1);
        a.Lw(A0, Sp, 0x10); a.Lw(A1, Sp, 0x14); a.Lw(A2, Sp, 0x18); a.Lw(Ra, Sp, 0x1C);
        a.I(9, Sp, Sp, 0x20);
        a.Li(T2, SurfaceStickSpeedPerUnit); a.R(T2, V0, Zero, 0, 0x18); a.R(Zero, Zero, T2, 0, 0x12);
        a.I(11, T2, T0, SurfaceCruiseSpeed + 1); a.Bne(T0, Zero, "surface_motion_target");
        a.Li(T2, SurfaceCruiseSpeed);
        a.J("surface_motion_target");
        a.L("surface_motion_dpad");
        a.Lw(T0, T6, 4); a.I(12, T0, T0, ButtonUp | ButtonRight | ButtonDown | ButtonLeft);
        a.Move(T2, Zero); a.Beq(T0, Zero, "surface_motion_target");
        a.Li(T2, SurfaceCruiseSpeed);

        a.L("surface_motion_target");
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T6, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, T6, T6, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Li(T3, NativeSwimAnimations.SurfaceSwim); a.Bne(T2, Zero, "surface_motion_input");
        // One stick or D-pad sample may still be active during the first half of the update.
        a.Lw(T3, T6, SurfaceInputOffset); a.Bne(T3, Zero, "surface_motion_heading");
        a.Li(T3, NativeSwimAnimations.SurfaceIdle);
        a.L("surface_motion_input");
        a.Sw(T3, T6, SurfaceInputOffset);
        a.L("surface_motion_heading");
        a.Lw(T1, T6, SurfaceHeadingOffset);
        // Carry momentum through a turn and resume thrust once facing within 45 degrees.
        a.LwAbs(T4, GroundSteeringHeading); a.Subu(T4, T4, T1);
        a.I(9, T4, T4, SurfaceThrustAngle); a.I(12, T4, T4, 0xFFF);
        a.I(11, T4, T4, 2 * SurfaceThrustAngle + 1); a.Bne(T4, Zero, "surface_motion_ease");
        a.Move(T2, Zero);
        a.L("surface_motion_ease");
        a.Lw(T0, T6, SurfaceSpeedOffset);
        // Summer Forest gains 192 per movement step and coasts down by 64.
        a.Slt(T3, T0, T2); a.Beq(T3, Zero, "surface_motion_drag");
        a.I(9, T0, T0, SurfaceAcceleration);
        a.Slt(T3, T0, T2); a.Bne(T3, Zero, "surface_motion_store");
        a.J("surface_motion_limit");
        a.L("surface_motion_drag");
        a.I(9, T0, T0, -SurfaceDrag);
        a.Slt(T3, T2, T0); a.Bne(T3, Zero, "surface_motion_store");
        a.L("surface_motion_limit");
        a.Move(T0, T2);
        a.L("surface_motion_store");
        a.Sw(T0, T6, SurfaceSpeedOffset); a.SwAbs(T0, Speed);

        // Project both steps along the heading at the start of the update. The original caller
        // still combines this vector with external forces, then runs the ground and wall checks.
        a.Beq(T0, Zero, "surface_motion_idle");
        a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x10); a.Sw(A0, Sp, 0x14);
        a.Part.Emit(UniversalMips.EncodeJ(3, AngleCos)); a.Move(A0, T1);
        a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T2, 0, 0x12); a.Sra(T2, T2, 12);
        a.Sw(T2, A2, 0);
        a.Part.Emit(UniversalMips.EncodeJ(3, AngleSin)); a.Move(A0, T1);
        a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T2, 0, 0x12); a.Sra(T2, T2, 12);
        a.Sw(T2, A2, 4);
        a.Lw(Ra, Sp, 0x10); a.Lw(A0, Sp, 0x14); a.I(9, Sp, Sp, 0x18);
        a.J("surface_motion_native");
        a.L("surface_motion_idle");
        a.Sw(Zero, A2, 0); a.Sw(Zero, A2, 4);
        a.L("surface_motion_native");
        a.Part.Emit(UniversalMips.EncodeJ(2, NativeSwimSurfaceMotion.AddVelocity)); a.Nop();
    }

    private static void EmitSurfaceInputPose(Asm a, int data, int wanted)
    {
        a.I(9, wanted, T4, -NativeSwimAnimations.SurfaceSwim); a.I(11, T4, T4, 2);
        a.Beq(T4, Zero, "surface_input_pose_done");
        a.Lw(T4, data, SurfaceInputOffset); a.Beq(T4, Zero, "surface_input_pose_done");
        a.Move(wanted, T4); a.Sw(wanted, data, WantOffset);

        // Begin the fade on the sampled input change, even between two surface keys.
        a.Lbu(T5, data, PlayCur); a.Lbu(T6, data, PlayNext);
        a.Bne(T5, T6, "surface_input_pose_done"); a.Beq(wanted, T5, "surface_input_pose_done");
        a.I(9, T5, T5, -NativeSwimAnimations.SurfaceSwim); a.I(11, T5, T5, 2);
        a.Beq(T5, Zero, "surface_input_pose_done");
        a.Lbu(T6, data, PlayPhase); a.I(11, T6, T6, 16); a.Bne(T6, Zero, "surface_input_pose_blend");
        a.Lbu(T6, data, PlayNextFrame); a.I(40, data, T6, PlayCurFrame);
        a.L("surface_input_pose_blend");
        a.I(40, data, wanted, PlayNext); a.I(40, data, Zero, PlayNextFrame); a.I(40, data, Zero, PlayElapsed);
        a.L("surface_input_pose_done");
    }

    private static void EmitSurfacePoseSelection(Asm a, int data, int wanted)
    {
        a.I(9, wanted, T4, -NativeSwimAnimations.SurfaceSwim); a.I(11, T4, T4, 2);
        a.Beq(T4, Zero, "surface_pose_selected");
        a.Lw(T4, data, SurfaceSplashOffset); a.Li(T5, 1); a.Bne(T4, T5, "surface_pose_selected");
        a.Lbu(T4, data, PlayCur); a.I(9, T4, T5, -NativeSwimAnimations.Dive);
        a.I(11, T5, T5, NativeSwimAnimations.SurfaceSwim - NativeSwimAnimations.Dive);
        a.Beq(T5, Zero, "surface_pose_selected");

        a.Lw(T5, data, SwimDrawHeightOffset); a.Lw(T6, data, FloorOffset);
        a.I(9, T6, T6, WaterOverFloor - SurfaceRiseStep);
        a.Slt(T5, T5, T6); a.Bne(T5, Zero, "surface_pose_hold");

        // The next rise step reaches the waterline. Blend from the closer underwater keyframe so the
        // splash lands on the first blend update, even if the underwater animation was mid-frame.
        a.Lbu(T5, data, PlayNext); a.I(9, T5, T6, -NativeSwimAnimations.Dive);
        a.I(11, T6, T6, NativeSwimAnimations.SurfaceSwim - NativeSwimAnimations.Dive);
        a.Beq(T6, Zero, "surface_pose_selected");
        a.Lbu(T6, data, PlayPhase); a.I(11, T6, T6, 16); a.Bne(T6, Zero, "surface_pose_blend");
        a.Lbu(T6, data, PlayNextFrame); a.I(40, data, T5, PlayCur); a.I(40, data, T6, PlayCurFrame);
        a.L("surface_pose_blend");
        a.I(40, data, wanted, PlayNext); a.I(40, data, Zero, PlayNextFrame); a.I(40, data, Zero, PlayElapsed);
        a.J("surface_pose_selected");
        a.L("surface_pose_hold");
        a.Move(wanted, T4); a.Sw(wanted, data, WantOffset);
        a.L("surface_pose_selected");
    }

    // A surface pose is lifted in the imported model. Count that lift in the world origin when blending underwater.
    private static void SwimSurfaceMount(Asm a, int data)
    {
        string done = a.Fresh();
        a.Move(T3, Zero);
        a.Lbu(T0, data, PlayCur); a.Beq(T0, Zero, done);
        a.Lbu(T1, data, PlayNext); a.Lbu(T2, data, PlayPhase);
        a.I(9, T0, T0, -NativeSwimAnimations.SurfaceSwim); a.I(11, T0, T0, 2);
        a.I(9, T1, T1, -NativeSwimAnimations.SurfaceSwim); a.I(11, T1, T1, 2);
        a.Subu(T1, T1, T0); a.R(T1, T2, Zero, 0, 0x18); a.Sll(T3, T0, 5);
        a.R(Zero, Zero, T1, 0, 0x12); a.Addu(T3, T3, T1);
        a.Li(T0, NativeSwimAnimations.SurfaceLift); a.R(T3, T0, Zero, 0, 0x18);
        a.R(Zero, Zero, T3, 0, 0x12); a.Sra(T3, T3, 5);
        a.L(done);
    }

    private static void EmitDiveDepth(Asm a, int data)
    {
        a.Lw(T5, data, DiveOriginOffset); a.Beq(T5, Zero, "dive_depth_return");
        a.Lw(T0, data, ModeOffset); a.Li(T1, ModeDive); a.Bne(T0, T1, "dive_depth_done");
        a.Lw(T6, data, TimerOffset); a.I(11, T6, T0, DiveDepthFrames.Length); a.Beq(T0, Zero, "dive_depth_done");
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T0, 0), new(UniversalFixKind.LabelAddrHi, Label: "dive_depth_frames"));
        a.Part.Emit(UniversalMips.EncodeI(9, T0, T0, 0), new(UniversalFixKind.LabelAddrLo, Label: "dive_depth_frames"));
        a.Sll(T1, T6, 2); a.Addu(T0, T0, T1); a.Lw(T0, T0, 0); a.Subu(T5, T5, T0);

        SwimSurfaceMount(a, data);
        a.LwAbs(T4, SpyroZ); a.Addu(T0, T4, T3); a.Subu(T5, T5, T0);
        // The glide may meet a rise in the bed. Keep that clearance and retire any remaining draw offset smoothly.
        a.Br(6, T5, Zero, "dive_depth_done");
        a.Li(T1, DiveDepthFrames.Length - 1); a.Subu(T1, T1, T6);
        a.I(11, T1, T0, DiveDepthRelease); a.Beq(T0, Zero, "dive_depth_apply");
        a.R(T5, T1, Zero, 0, 0x18); a.R(Zero, Zero, T5, 0, 0x12); a.Sra(T5, T5, 2);
        a.L("dive_depth_apply");
        a.Addu(T4, T4, T5); a.SwAbs(T4, SpyroZ); a.Sw(T5, data, BobOffset);
        a.J("dive_depth_return");
        a.L("dive_depth_done");
        a.Sw(Zero, data, DiveOriginOffset);
        a.L("dive_depth_return");
    }

    private static void EmitSurfaceRise(Asm a, int data, bool airborneContact)
    {
        SwimSurfaceMount(a, data);
        a.LwAbs(T4, SpyroZ); a.Addu(T0, T4, T3);
        a.Lw(T6, data, ModeOffset); a.Li(T1, ModeDive); a.Beq(T6, T1, "surface_rise_under");
        if (airborneContact)
        {
            a.Lbu(T1, data, AirLandingTickOffset); a.Beq(T1, Zero, "surface_rise_normal");
            a.Lw(T5, data, WantOffset); a.Beq(T5, Zero, "air_landing_done");
            a.I(9, T1, T1, -1);
            a.Part.Emit(UniversalMips.EncodeI(15, Zero, T5, 0), new(UniversalFixKind.LabelAddrHi, Label: "air_landing_heights"));
            a.Part.Emit(UniversalMips.EncodeI(9, T5, T5, 0), new(UniversalFixKind.LabelAddrLo, Label: "air_landing_heights"));
            a.Sll(T2, T1, 1); a.Addu(T5, T5, T2); a.I(33, T5, T5, 0);
            a.Lw(T2, data, FloorOffset); a.I(9, T2, T2, WaterOverFloor); a.Addu(T5, T2, T5);
            a.I(9, T1, T1, 2); a.I(11, T1, T2, AirLandingHeights.Length + 1);
            a.Bne(T2, Zero, "air_landing_store"); a.Move(T1, Zero);
            // Join the normal bob on its way down, at the height where the landing ends.
            a.Li(T2, 39); a.Sw(T2, data, PhaseOffset);
            a.L("air_landing_store"); a.I(40, data, T1, AirLandingTickOffset); a.J("surface_rise_apply");
            a.L("air_landing_done"); a.I(40, data, Zero, AirLandingTickOffset);
            a.L("surface_rise_normal");
        }
        a.Lw(T5, data, SurfaceRiseOffset); a.Bne(T5, Zero, "surface_rise_step");
        a.J("surface_rise_record");

        // Glide collision can lift Spyro up to the swim floor one update before the controller switches to surface.
        // Carry the same visible trajectory through that update while the collision position makes its own step.
        a.L("surface_rise_under");
        a.Sw(Zero, data, SurfaceRiseOffset); a.Sw(Zero, data, SurfaceSplashOffset);
        a.Lw(T1, data, DiveOriginOffset); a.Bne(T1, Zero, "surface_rise_record");
        a.Lw(T1, data, FloorOffset); a.I(9, T1, T1, -SurfaceReach); a.Slt(T1, T4, T1);
        a.Bne(T1, Zero, "surface_rise_record");
        a.Lw(T5, data, SwimDrawHeightOffset); a.Beq(T5, Zero, "surface_rise_record");

        a.L("surface_rise_step");
        a.I(9, T5, T5, SurfaceRiseStep);
        a.Slt(T1, T5, T0); a.Beq(T1, Zero, "surface_rise_arrived");
        // Lower the draw position for this update. The normal bob restore already undoes this before physics.
        a.Li(T1, ModeSurface); a.Bne(T6, T1, "surface_rise_apply");
        a.Sw(T5, data, SurfaceRiseOffset);
        a.L("surface_rise_apply");
        a.Subu(T0, T5, T0);
        a.Lw(T1, data, BobOffset); a.Addu(T4, T4, T0); a.SwAbs(T4, SpyroZ);
        a.Addu(T1, T1, T0); a.Sw(T1, data, BobOffset);
        a.J("surface_rise_splash");
        a.L("surface_rise_arrived");
        a.Move(T5, T0); a.Sw(Zero, data, SurfaceRiseOffset);
        a.L("surface_rise_splash");
        a.Sw(T5, data, SwimDrawHeightOffset);
        a.Lw(T0, data, SurfaceSplashOffset); a.Li(T1, 1); a.Bne(T0, T1, "surface_rise_done");
        a.Lw(T0, data, FloorOffset); a.I(9, T0, T0, WaterOverFloor);
        a.Slt(T1, T5, T0); a.Bne(T1, Zero, "surface_rise_done");
        a.Li(T1, 2); a.Sw(T1, data, SurfaceSplashOffset); a.J("surface_rise_done");
        a.L("surface_rise_record");
        a.Sw(T0, data, SwimDrawHeightOffset);
        a.L("surface_rise_done");
    }

    private static void EmitUnderwaterSteering(Asm a)
    {
        // Preserve the input registers t5 and t6 for the rest of the controller.
        a.L("swim_steer");
        // The glide selects a different pad record on each of its two physics steps.
        // Consume the directions and left stick in both steps. Restore each record before drawing.
        a.La(T2, PhysicsPadRecords);
        a.Li(T1, NeutralStick);
        a.Li(T3, 1); a.I(40, S0, T3, TurnPadOffset + 2);
        for (int step = 0; step < 2; step++)
        {
            int record = step * PhysicsPadStride;
            int directions = record + PadDirectionByte;
            a.Lbu(T3, T2, directions); a.I(12, T3, T4, PadDirectionMask);
            a.I(40, S0, T4, TurnPadOffset + step);
            a.Subu(T3, T3, T4); a.I(40, T2, T3, directions);
            a.Lhu(T3, T2, record + PadLeftStick);
            a.I(41, S0, T3, SavedStickOffset + step * 2);
            a.I(41, T2, T1, record + PadLeftStick);
        }
        a.Lw(T0, S0, TurnRateOffset); a.Lw(T4, S0, TurnHeldOffset);
        a.LwAbs(T1, PadType); a.Li(T3, AnalogPadType); a.Bne(T1, T3, "swim_dpad");
        a.La(T3, LeftStick); a.Lhu(T1, T3, 0); a.Li(T3, NeutralStick);
        a.Beq(T1, T3, "swim_dpad");
        // An active stick takes precedence over the D-pad bits synthesized by the host.
        // Scale its calibrated horizontal value to the donor's measured rates.
        a.I(12, T1, T1, 0xFF); a.Li(T3, StickCenter); a.Subu(T2, T3, T1);
        a.Sll(T1, T2, 2); a.Addu(T1, T1, T2); a.Sra(T2, T1, 4);
        a.I(10, T2, T1, 1); a.Bne(T1, Zero, "swim_stick_nonpositive");
        a.I(9, T2, T2, -1); a.Beq(T2, Zero, "swim_turn_release");
        a.Li(T1, 7); a.J("swim_stick_held");
        a.L("swim_stick_nonpositive");
        a.Beq(T2, Zero, "swim_turn_release"); a.Li(T1, 8);
        a.L("swim_stick_held");
        a.Li(T3, 1); a.Sw(T3, S0, TurnHeldOffset); a.Li(T3, SwimTurnAcceleration);
        a.Bne(T4, Zero, "swim_turn_approach"); a.Bne(T0, Zero, "swim_turn_approach");
        a.Move(T3, T1); a.J("swim_turn_approach");

        a.L("swim_dpad");
        a.I(12, T6, T1, ButtonLeft | ButtonRight);
        a.Li(T2, ButtonLeft); a.Beq(T1, T2, "swim_turn_left");
        a.Li(T2, ButtonRight); a.Beq(T1, T2, "swim_turn_right");
        a.L("swim_turn_release");
        a.Sw(Zero, S0, TurnHeldOffset); a.Move(T2, Zero);
        // Releasing retains the first small part of the turn, then coasts to rest across two updates.
        a.Li(T3, 20); a.Beq(T4, Zero, "swim_turn_approach"); a.Li(T3, 5); a.J("swim_turn_approach");
        a.L("swim_turn_left");
        a.Li(T2, SwimTurnLeft); a.Li(T1, 2); a.J("swim_turn_held");
        a.L("swim_turn_right");
        a.Li(T2, SwimTurnRight); a.Li(T1, -3);
        a.L("swim_turn_held");
        a.Li(T3, 1); a.Sw(T3, S0, TurnHeldOffset); a.Li(T3, SwimTurnAcceleration);
        a.Bne(T4, Zero, "swim_turn_approach"); a.Bne(T0, Zero, "swim_turn_approach");
        a.Move(T0, T1); a.J("swim_turn_apply");
        a.L("swim_turn_approach");
        a.Subu(T1, T2, T0); a.Subu(T2, Zero, T3);
        a.Slt(T4, T1, T2); a.Beq(T4, Zero, "swim_turn_high"); a.Move(T1, T2);
        a.L("swim_turn_high");
        a.Slt(T4, T3, T1); a.Beq(T4, Zero, "swim_turn_step"); a.Move(T1, T3);
        a.L("swim_turn_step");
        a.Addu(T0, T0, T1);
        a.L("swim_turn_apply");
        a.Sw(T0, S0, TurnRateOffset);
        a.LwAbs(T1, Heading); a.Addu(T1, T1, T0); a.I(12, T1, T1, 0xFFF); a.SwAbs(T1, Heading);

        // Lean against the turn rate. Damping keeps the body moving through a change of direction.
        a.Lw(T1, S0, BankOffset); a.Lw(T2, S0, BankVelocityOffset);
        a.Sll(T3, T0, 3); a.Sll(T4, T0, 2); a.Addu(T3, T3, T4);
        a.Subu(T3, Zero, T3); a.Subu(T3, T3, T1);
        a.Sll(T4, T3, 3); a.Sll(T3, T3, 1); a.Addu(T3, T3, T4); // 10 x bank error
        a.Sll(T4, T2, 7); a.Addu(T3, T3, T4); a.Sll(T4, T2, 5); a.Addu(T3, T3, T4);
        a.Sll(T4, T2, 4); a.Addu(T3, T3, T4); // 176 x previous velocity
        a.Sra(T2, T3, 8); a.Addu(T1, T1, T2);
        a.Bne(T0, Zero, "swim_bank_save");
        a.I(9, T1, T3, 16); a.I(11, T3, T3, 32); a.Beq(T3, Zero, "swim_bank_save");
        a.Move(T1, Zero); a.Move(T2, Zero);
        a.L("swim_bank_save");
        a.Sw(T1, S0, BankOffset); a.Sw(T2, S0, BankVelocityOffset);
        a.Ret();

        a.L("swim_restore_pad");
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T0, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, T0, T0, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Lw(T1, T0, TurnPadOffset); a.Beq(T1, Zero, "swim_pad_done");
        a.La(T2, PhysicsPadRecords);
        for (int step = 0; step < 2; step++)
        {
            int record = step * PhysicsPadStride;
            int directions = record + PadDirectionByte;
            a.Lbu(T1, T0, TurnPadOffset + step); a.Lbu(T3, T2, directions);
            a.Or(T3, T3, T1); a.I(40, T2, T3, directions);
            a.Lhu(T3, T0, SavedStickOffset + step * 2); a.I(41, T2, T3, record + PadLeftStick);
        }
        a.Sw(Zero, T0, TurnPadOffset);
        a.L("swim_pad_done");
        a.Ret();
    }

    private static void EmitClearAnalogSwim(Asm a)
    {
        a.Sw(Zero, S0, AnalogSwimOffset);
        a.Sw(Zero, S0, StickPitchAxisOffset);
        a.Sw(Zero, S0, AnalogSwimSpeedOffset);
    }

    private static void EmitStickDepth(Asm a, bool matchSwimRelease)
    {
        // v0 indicates projected movement, t0 is the stock glide's vertical speed, t4 is manual rise.
        a.L("stick_depth");
        a.LwAbs(T1, PadType); a.Li(T2, AnalogPadType); a.Bne(T1, T2, matchSwimRelease ? "stick_depth_center" : "stick_depth_dpad");
        a.La(T3, LeftStick); a.Lhu(T1, T3, 0); a.Li(T2, NeutralStick);
        if (matchSwimRelease)
        {
            a.Bne(T1, T2, "stick_depth_active");
            a.L("stick_depth_center");
            a.Li(T1, NeutralStick);
            // A deliberate swim coasts at its current depth. An untouched fall still floats up.
            a.Lw(T2, S0, EntryOffset); a.Beq(T2, Zero, "stick_depth_release");
            a.I(12, T6, T2, ButtonCross | ButtonSquare | ButtonUp | ButtonDown); a.Beq(T2, Zero, "stick_depth_dpad");
            a.L("stick_depth_release");
            a.Li(T4, StickReleaseStep); a.J("stick_depth_aim");
            a.L("stick_depth_active");
            a.Li(T4, StickAxisStep);
            // The host synthesizes D-pad bits at large stick deflections. An active stick owns the aim.
            a.Li(T2, ~(ButtonUp | ButtonDown)); a.And(T6, T6, T2);
            a.L("stick_depth_aim");
            a.I(12, T6, T2, ButtonUp | ButtonDown); a.Slt(T2, Zero, T2); a.I(9, T2, T2, SwimStickPitch);
            a.Sw(T2, S0, AnalogSwimOffset);
        }
        else
        {
            a.Li(T4, StickAxisStep); a.Bne(T1, T2, "stick_depth_aim");
            a.I(12, T6, T2, ButtonUp | ButtonDown); a.Bne(T2, Zero, "stick_depth_dpad");
            a.Lw(T2, S0, EntryOffset); a.Beq(T2, Zero, "stick_depth_release");
            a.I(12, T6, T2, ButtonCross | ButtonSquare); a.Beq(T2, Zero, "stick_depth_dpad");
            a.L("stick_depth_release");
            a.Li(T4, StickReleaseStep);
            a.L("stick_depth_aim");
            a.Li(T2, 1); a.Sw(T2, S0, AnalogSwimOffset);
            a.Li(T2, ~(ButtonUp | ButtonDown)); a.And(T6, T6, T2);
        }
        a.R(Zero, T1, T1, 8, 2); a.I(9, T1, T1, -StickCenter);
        a.I(10, T1, T2, 128); a.Bne(T2, Zero, "stick_depth_filter"); a.Li(T1, 127);
        a.L("stick_depth_filter");
        a.Lw(T0, S0, PitchFineOffset); a.Lw(T2, S0, StickPitchAxisOffset);
        // Two controller steps for each rendered pose. Aim at rest, then gently return towards level on release.
        for (int step = 0; step < 2; step++)
        {
            string high = a.Fresh(), apply = a.Fresh(), pitch = a.Fresh(), rate = a.Fresh();
            string upper = a.Fresh();
            a.Subu(T3, T1, T2); a.Subu(V0, Zero, T4);
            a.Slt(A0, T3, V0); a.Beq(A0, Zero, high); a.Move(T3, V0);
            a.L(high);
            a.Slt(A0, T4, T3); a.Beq(A0, Zero, apply); a.Move(T3, T4);
            a.L(apply);
            a.Addu(T2, T2, T3); a.Move(T3, T2); a.Bne(T2, Zero, pitch);
            a.Sra(T3, T0, 3); a.Subu(T3, Zero, T3);
            a.L(pitch);
            a.Sll(V0, T3, 4); a.Subu(V0, V0, T3); a.Sra(V0, V0, 7); a.Addu(T0, T0, V0);
            a.I(10, T0, V0, -StickPitchLimit); a.Beq(V0, Zero, rate); a.Li(T0, -StickPitchLimit);
            a.L(rate);
            a.I(10, T0, V0, StickPitchLimit + 1); a.Bne(V0, Zero, upper); a.Li(T0, StickPitchLimit);
            a.L(upper);
        }
        a.Sw(T2, S0, StickPitchAxisOffset); a.Sw(T0, S0, PitchFineOffset);

        // Swim and dash smoothly build forward speed. Releasing thrust coasts, even while the swimmer turns.
        a.Lw(T0, S0, AnalogSwimSpeedOffset); a.Move(T2, Zero);
        a.I(12, T6, T1, ButtonCross); a.Beq(T1, Zero, "stick_speed_dash"); a.Li(T2, DiveSpeed + FlightFall);
        a.L("stick_speed_dash");
        a.I(12, T6, T1, ButtonSquare); a.Beq(T1, Zero, "stick_speed_step"); a.Li(T2, DashSpeed + FlightFall);
        a.L("stick_speed_step");
        a.Subu(T1, T2, T0); a.I(10, T1, T3, -SwimDeceleration); a.Beq(T3, Zero, "stick_speed_up"); a.Li(T1, -SwimDeceleration);
        a.L("stick_speed_up");
        a.I(10, T1, T3, SwimAcceleration + 1); a.Bne(T3, Zero, "stick_speed_apply"); a.Li(T1, SwimAcceleration);
        a.L("stick_speed_apply");
        a.Addu(T0, T0, T1); a.Sw(T0, S0, AnalogSwimSpeedOffset);

        // Project the forward speed along the body's pitch. Keep the native glide for collision at water edges.
        a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x14);
        a.Lw(A0, S0, PitchFineOffset); a.Part.Emit(UniversalMips.EncodeJ(3, AngleSin)); a.Nop();
        a.Lw(T0, S0, AnalogSwimSpeedOffset);
        a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12); a.Sra(T0, T0, 12);
        a.Sw(T0, Sp, 0x10);
        a.Lw(A0, S0, PitchFineOffset); a.Part.Emit(UniversalMips.EncodeJ(3, AngleCos)); a.Nop();
        a.Lw(T0, S0, AnalogSwimSpeedOffset);
        a.R(T0, V0, Zero, 0, 0x18); a.R(Zero, Zero, T3, 0, 0x12); a.Sra(T3, T3, 12);
        a.Li(T1, FullGlideRatio); a.I(10, T3, T2, GlideMinimumSpeed); a.Beq(T2, Zero, "stick_glide_speed");
        a.Sll(T1, T3, GlideRatioShift); a.Li(T2, GlideMinimumSpeed);
        a.R(T1, T2, Zero, 0, 0x1b); a.R(Zero, Zero, T1, 0, 0x12);
        a.L("stick_glide_speed");
        a.Sw(T1, S0, AnalogGlideRatioOffset); a.SwAbs(T3, Speed);
        a.Lw(T1, Sp, 0x10); a.Lw(Ra, Sp, 0x14); a.I(9, Sp, Sp, 0x18);
        a.Li(V0, 1); a.Move(T4, Zero); a.Li(T0, FlightFall);
        if (matchSwimRelease)
        {
            a.I(12, T6, T2, ButtonUp | ButtonDown); a.Bne(T2, Zero, "stick_button_depth");
        }
        a.Br(6, T1, Zero, "stick_sink");
        a.Sra(T4, T1, 5); a.Ret();
        a.L("stick_sink");
        a.I(10, T1, T2, -GlideMaximumFall); a.Beq(T2, Zero, "stick_glide_fall");
        a.I(9, T1, T4, GlideMaximumFall); a.Sra(T4, T4, 5);
        a.Li(T1, -GlideMaximumFall);
        a.L("stick_glide_fall");
        a.Addu(T0, T0, T1); a.Ret();
        if (matchSwimRelease)
        {
            // The D-pad can change depth while stationary, using the same forward inertia as the stick.
            a.L("stick_button_depth");
            a.I(12, T6, T2, ButtonUp); a.Beq(T2, Zero, "stick_button_rise");
            a.Li(T0, FlightFall - DiveVertical);
            a.L("stick_button_rise");
            a.I(12, T6, T2, ButtonDown); a.Beq(T2, Zero, "stick_button_done");
            a.Li(T4, RiseStep);
            a.L("stick_button_done");
            a.Ret();
        }
        a.L("stick_depth_dpad");
        EmitClearAnalogSwim(a);
        a.Move(V0, Zero); a.Ret();

        // Keep the supplemental drop above the same bed clearance as the collision-controlled glide.
        a.L("stick_bed_clearance");
        a.I(9, T0, T1, -FlightFall); a.Br(1, T1, 1, "stick_clearance_no_fall");
        a.LwAbs(T2, FloorZ); a.Beq(T2, Zero, "stick_clearance_native_only");
        a.I(9, T2, T2, BedClearance); a.Subu(T2, T2, S2);
        a.Br(6, T2, Zero, "stick_clearance_room");
        a.Move(T2, Zero);
        a.L("stick_clearance_room");
        a.Sra(T1, T1, 5); a.Subu(T3, T2, T1);
        a.Br(6, T3, Zero, "stick_clearance_extra");
        a.Sll(T1, T2, 5); a.I(9, T1, T0, FlightFall);
        a.J("stick_clearance_native_only");
        a.L("stick_clearance_extra");
        a.Slt(T2, T4, T3); a.Beq(T2, Zero, "stick_clearance_done"); a.Move(T4, T3);
        a.J("stick_clearance_done");
        a.L("stick_clearance_no_fall");
        a.Br(7, T4, Zero, "stick_clearance_done");
        a.L("stick_clearance_native_only");
        a.Move(T4, Zero);
        a.L("stick_clearance_done");
        a.Ret();

        // Below the glide's minimum speed, retain only the fraction that the swimmer actually travelled.
        a.L("correct_stick_glide");
        a.Lw(T3, S0, AnalogGlideRatioOffset); a.Li(T4, FullGlideRatio);
        a.Beq(T3, T4, "correct_stick_done");
        foreach (int axis in new[] { 0, 4 })
        {
            a.LwAbs(T0, SpyroX + (uint)axis); a.Lw(T1, S0, LastXOffset + axis); a.Subu(T2, T0, T1);
            a.R(T2, T3, Zero, 0, 0x18); a.R(Zero, Zero, T2, 0, 0x12); a.Sra(T2, T2, GlideRatioShift);
            a.Addu(T1, T1, T2); a.SwAbs(T1, SpyroX + (uint)axis);
        }
        a.L("correct_stick_done");
        a.Ret();
    }

    private static void EmitUnderwaterPitch(Asm a, int data, bool matchSwimRelease)
    {
        // The plunge has a deliberate turn. The release eases the body toward level in the donor's angle units.
        a.Lw(T5, data, EntryOffset); a.Li(T0, EntryAfterJump); a.Beq(T5, T0, "late_level");
        a.Lw(T5, data, TimerOffset); a.I(11, T5, T0, DivePitchFrames.Length); a.Beq(T0, Zero, "late_follow");
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T6, 0), new(UniversalFixKind.LabelAddrHi, Label: "dive_pitch_frames"));
        a.Part.Emit(UniversalMips.EncodeI(9, T6, T6, 0), new(UniversalFixKind.LabelAddrLo, Label: "dive_pitch_frames"));
        a.Sll(T5, T5, 2); a.Addu(T6, T6, T5); a.Lw(T3, T6, 0); a.J("late_pitch_write");

        a.L("late_follow");
        // Stick steering already updated the pitch used to project motion in the early controller.
        a.Lw(T5, data, AnalogSwimOffset);
        if (matchSwimRelease)
        {
            a.Li(T0, SwimButtonPitch); a.Beq(T5, T0, "late_follow_dpad");
        }
        a.Beq(T5, Zero, "late_follow_dpad");
        a.Lw(T3, data, PitchFineOffset); a.J("late_pitch_write");
        a.L("late_follow_dpad");
        // A climb, descent or slope still tilts him in the direction of travel. Neutral buoyancy is too small to be a stroke.
        a.I(9, T3, T0, DriftRise); a.I(11, T0, T0, 2 * DriftRise + 1); a.Bne(T0, Zero, "late_pitch_release");
        a.Move(T5, T3);
        for (int k = 1; k < PitchPerRise; k++) a.Addu(T5, T5, T3);
        a.Li(T6, PitchMost); a.Slt(T0, T6, T5); a.Beq(T0, Zero, "late_nothigh"); a.Move(T5, T6); a.L("late_nothigh");
        a.Li(T6, -PitchMost); a.Slt(T0, T5, T6); a.Beq(T0, Zero, "late_notlow"); a.Move(T5, T6); a.L("late_notlow");
        a.Move(T6, T2); for (int k = 1; k < Rock; k++) a.Addu(T6, T6, T2);
        a.Addu(T5, T5, T6); a.J("late_aim");

        a.L("late_pitch_release");
        a.Lw(T3, data, PitchFineOffset);
        a.Sra(T0, T3, 31); a.R(T3, T0, T5, 0, 0x26); a.Subu(T5, T5, T0); // magnitude
        a.Li(T6, UnderwaterPitchDecay); a.R(T5, T6, 0, 0, 0x18); a.R(Zero, Zero, T6, 0, 0x12);
        a.Sra(T6, T6, UnderwaterPitchShift); a.I(10, T6, T1, 2); a.Beq(T1, Zero, "late_release_cap");
        a.Li(T6, 2);
        a.L("late_release_cap");
        a.Slt(T1, T5, T6); a.Beq(T1, Zero, "late_release_apply"); a.Move(T6, T5);
        a.L("late_release_apply");
        a.R(T6, T0, T6, 0, 0x26); a.Subu(T6, T6, T0); a.Subu(T3, T3, T6);
        a.J("late_pitch_write");
    }

    // The first 15 bytes are animation ids, frame numbers and weights for the three independently animated parts.
    private static void CopyPose(Asm a, int source, int sourceOffset, int target, int targetOffset, bool drawingFields = false)
    {
        for (int i = 0; i < 16; i += 4)
        {
            if (drawingFields && i == 12)
            {
                for (int j = 12; j < 15; j++)
                {
                    a.Lbu(T0, source, sourceOffset + j); a.I(40, target, T0, targetOffset + j);
                }
                break;
            }
            a.Lw(T0, source, sourceOffset + i); a.Sw(T0, target, targetOffset + i);
        }
    }

    // The renderer has two keyframes per part. Ease the last drawn pose onto one keyframe, then blend it with
    // the arriving motion. The stock pose is restored before its next update, so its animation clock and sounds continue.
    private static void EmitShorePose(Asm a)
    {
        const int T7 = 15, T8 = 24, T9 = 25;
        a.L("shore_pose");
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T7, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, T7, T7, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.LwAbs(T0, LookHideFlag); a.Bne(T0, Zero, "shore_reset");
        a.LwAbs(T0, MovementState);
        if (a.HandlesInterruptions)
        {
            a.Li(T1, HurtState); a.Beq(T0, T1, "shore_reset");
        }
        a.I(9, T0, T0, -FirstDyingState);
        a.I(11, T0, T0, 3); a.Bne(T0, Zero, "shore_reset");
        a.LwAbs(T0, PlayerPackage); a.Beq(T0, Zero, "shore_reset");
        a.Lw(T0, T0, 0x38 + 4 * NativeSwimAnimations.SurfaceSwim); a.Beq(T0, Zero, "shore_reset");
        a.La(T1, AnimationNow);
        a.Lbu(T0, T7, PlayCur); a.R(Zero, T0, T2, 0, 0x2B); a.I(9, T2, T2, 1); // 1 land, 2 swim
        a.Lw(T3, T7, ShoreKindOffset); a.Sw(T2, T7, ShoreKindOffset);
        a.Beq(T3, Zero, "shore_visible");
        a.Lw(T4, T7, ShoreStepOffset); a.Beq(T3, T2, "shore_same");
        CopyPose(a, T7, ShoreLastOffset, T7, ShoreFromOffset);
        a.Li(T4, 1); a.J("shore_draw");
        a.L("shore_same");
        a.Beq(T4, Zero, "shore_visible");
        a.I(9, T4, T4, 1);
        a.I(10, T4, T0, 5); a.Bne(T0, Zero, "shore_draw");
        a.Sw(Zero, T7, ShoreStepOffset); a.J("shore_visible");
        a.L("shore_draw");
        a.Sw(T4, T7, ShoreStepOffset);
        CopyPose(a, T1, 0, T7, ShoreRestoreOffset);
        a.Li(T0, 1); a.Sw(T0, T7, ShorePendingOffset);
        a.I(9, T4, T4, -1); a.Beq(T4, Zero, "shore_settle");
        a.Sll(T4, T4, 2);
        for (int part = 0; part < 3; part++)
        {
            // Select each part's nearer keyframe (an animation and its frame) from the two poses.
            a.Lbu(T0, T7, ShoreFromOffset + 12 + part); a.I(12, T0, T0, 8); a.R(Zero, T0, T0, 3, 2);
            a.Addu(T3, T7, T0);
            a.Lbu(T5, T3, ShoreFromOffset + 2 * part);
            a.Lbu(T6, T3, ShoreFromOffset + 6 + 2 * part);
            a.Lbu(T0, T7, ShoreRestoreOffset + 12 + part); a.I(12, T0, T0, 8); a.R(Zero, T0, T0, 3, 2);
            a.Addu(T3, T7, T0);
            a.Lbu(T8, T3, ShoreRestoreOffset + 2 * part);
            a.Lbu(T9, T3, ShoreRestoreOffset + 6 + 2 * part);
            a.I(40, T1, T5, 2 * part); a.I(40, T1, T8, 2 * part + 1);
            a.I(40, T1, T6, 6 + 2 * part); a.I(40, T1, T9, 7 + 2 * part);
            a.I(40, T1, T4, 12 + part);
        }
        a.J("shore_visible");
        a.L("shore_settle");
        CopyPose(a, T7, ShoreFromOffset, T1, 0, drawingFields: true);
        for (int part = 0; part < 3; part++)
        {
            a.Lbu(T0, T7, ShoreFromOffset + 12 + part);
            a.I(12, T0, T0, 15); a.I(12, T0, T3, 8); a.Sll(T3, T3, 1);
            a.Addu(T0, T0, T3); a.R(Zero, T0, T0, 1, 2);
            a.I(40, T1, T0, 12 + part);
        }
        a.L("shore_visible");
        CopyPose(a, T1, 0, T7, ShoreLastOffset);
        a.Ret();
        a.L("shore_reset");
        a.Sw(Zero, T7, ShoreKindOffset); a.Sw(Zero, T7, ShoreStepOffset);
        a.Ret();
    }

    /// <summary>The late part's end: on to the level's own particle update (bound at Create BIN), or (<see cref="RuntimeChain"/>) to the
    /// one the controller found in its place when it hooked the late part in (none yet: back to the game).</summary>
    private static void EmitChain(Asm a, uint particleUpdate)
    {
        if (particleUpdate != RuntimeChain) { a.Part.Emit(UniversalMips.EncodeJ(2, particleUpdate)); a.Nop(); return; }
        const int T7 = 15;
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T7, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, T7, T7, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Lw(T0, T7, ChainOffset); a.Beq(T0, Zero, "chain_none");
        a.Part.Emit(8u | (uint)T0 << 21); a.Nop();                                                      // jr t0
        a.L("chain_none");
        a.Ret();
    }

    /// <summary>fx (the late part, after the game has moved Spyro): his strokes heard (<see cref="StrokeVolume"/>), the screen under the
    /// water tinted (<see cref="TintTaken"/>), and bubbles rising from him (<see cref="Bubbles"/>).</summary>
    private static void EmitEffects(Asm a, bool surfacePoseAtWaterline, bool surfaceMotion, bool depthBubbles, bool breathBubbles,
        bool cameraClearance, bool trackDiveFloor, bool swimView, int framePackets, int packetBytes)
    {
        const int S3 = 19, S4 = 20;
        a.L("fx");
        a.I(9, Sp, Sp, -0x70); a.Sw(Ra, Sp, 0x6C);
        for (int r = 0; r < 6; r++) a.Sw(S0 + r, Sp, 0x48 + 4 * r);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, S0, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, S0, S0, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Lw(S1, S0, ModeOffset);
        if (cameraClearance) a.Jal("clear_swim_camera");
        if (depthBubbles) EmitBubbleDrawBinding(a);
        a.I(40, S0, Zero, SurfacePaddleOffset);
        // The frame the game makes next: the other of its two buffers; its list, and our packets' area for it.
        a.Sw(Zero, S0, PrimFirstOffset); a.Sw(Zero, S0, PrimLastOffset); a.Sw(Zero, S0, NextListOffset); a.Sw(Zero, S0, PrimCursorOffset);
        a.LwAbs(T0, FrameBuffer); a.Li(T1, unchecked((int)FrameBuffers[0])); a.Li(T2, unchecked((int)FrameBuffers[1]));
        a.Move(T4, T1); a.I(9, S0, T3, framePackets); a.Beq(T0, T2, "fx_next");              // in the second buffer: the first next
        a.Move(T4, T2); a.I(9, S0, T3, framePackets + packetBytes); a.Bne(T0, T1, "fx_noframe");   // in the first: the second
        a.L("fx_next");
        a.Lw(T1, T4, FrameList); a.Sw(T1, S0, NextListOffset); a.Sw(T3, S0, PrimAreaOffset); a.Sw(T3, S0, PrimCursorOffset);
        a.L("fx_noframe");
        a.Beq(S1, Zero, "fx_dry");
        a.Lw(T0, S0, SurfaceSplashOffset); a.Li(T1, 2); a.Bne(T0, T1, "fx_surface_step");
        a.Sw(Zero, S0, SurfaceSplashOffset);
        a.Jal("water_contact");
        a.L("fx_surface_step");

        if (surfacePoseAtWaterline)
        {
            // The imported underwater pose can finish a cycle during the rise. Let the waterline
            // cue play before the controller starts the surface paddle sounds.
            a.Lw(T0, S0, SurfaceSplashOffset); a.Bne(T0, Zero, "fx_strokes_done");
        }
        a.Lw(T0, S0, WantOffset); a.Beq(T0, Zero, "fx_own");
        a.Lbu(T1, S0, PlayCurFrame); a.Lbu(T2, S0, PlayCur);
        a.Bne(T0, T2, "fx_strokes_done");
        a.Li(T5, NativeSwimAnimations.SurfaceSwim); a.Beq(T2, T5, "fx_paddle_frame");
        a.Sll(T3, T2, 8); a.Or(T3, T3, T1);
        a.Lw(T4, S0, LastFrameOffset); a.Sw(T3, S0, LastFrameOffset);
        a.Beq(T3, T4, "fx_strokes_done");
        a.Bne(T1, Zero, "fx_strokes_done");
        a.BranchIfAny(T2, [NativeSwimAnimations.Dive, NativeSwimAnimations.Dash], "fx_stroke");
        a.J("fx_strokes_done");
        a.L("fx_paddle_frame");
        // Both streams keep the exact pose where the native paddle sound starts.
        a.Lbu(T5, S0, PlayNext); a.Bne(T5, T2, "fx_strokes_done");
        a.Li(T6, NativeSwimAnimations.PaddleFrame); a.Bne(T1, T6, "fx_strokes_done");
        a.Lbu(T0, S0, PlayElapsed);
        if (surfaceMotion) a.I(9, T0, T0, -1);
        a.Beq(T0, Zero, "fx_stroke"); a.J("fx_strokes_done");
        a.L("fx_own");
        a.Li(T0, ModeDive); a.Bne(S1, T0, "fx_own_surface");
        a.Lw(T1, S0, UnderThrustOffset); a.Bne(T1, Zero, "fx_own_moving"); a.J("fx_own_still");
        a.L("fx_own_surface");
        if (surfaceMotion)
        {
            a.Lw(T1, S0, SurfaceInputOffset); a.Li(T0, NativeSwimAnimations.SurfaceSwim);
            a.Beq(T1, T0, "fx_own_moving");
        }
        else { a.LwAbs(T1, MovementState); a.BranchIfAny(T1, MovingStates, "fx_own_moving"); }
        a.L("fx_own_still");
        a.Sw(Zero, S0, StrokeTimerOffset); a.J("fx_strokes_done");
        a.L("fx_own_moving");
        a.Lw(T1, S0, StrokeTimerOffset); a.I(9, T1, T1, 1); a.Sw(T1, S0, StrokeTimerOffset);
        a.I(10, T1, T1, StrokeTicks); a.Bne(T1, Zero, "fx_strokes_done");
        a.Sw(Zero, S0, StrokeTimerOffset);
        a.L("fx_stroke");
        a.Lw(A1 + 2, S0, PaddleDescriptorOffset);
        a.Li(A0, SplashSound); a.Li(A1, StrokeVolume); a.Li(A1 + 1, StrokePitch);
        a.Li(T0, ModeDive); a.Beq(S1, T0, "fx_under_stroke");
        a.LwAbs(T4, MovementState); a.BranchIfAny(T4, AirStates, "fx_strokes_done");
        a.Li(T0, 1); a.I(40, S0, T0, SurfacePaddleOffset);
        a.J("fx_stroke_play");
        a.L("fx_under_stroke");
        a.Lw(T0, S0, UnderThrustOffset); a.Beq(T0, Zero, "fx_strokes_done");
        a.I(12, T0, T1, ButtonSquare); a.Beq(T1, Zero, "fx_under_paddle");
        a.Lw(A1 + 2, S0, DashDescriptorOffset); a.Bne(A1 + 2, Zero, "fx_strokes_done"); a.J("fx_under_levels");
        a.L("fx_under_paddle");
        // With the donor bank only dash and dive have close player sounds while submerged.
        a.Lw(T0, S0, WaterJumpDescriptorOffset); a.Bne(T0, Zero, "fx_strokes_done");
        a.Move(A1 + 2, Zero);
        a.L("fx_under_levels");
        a.Li(A1, UnderStrokeVolume); a.Li(A1 + 1, UnderStrokePitch);
        a.L("fx_stroke_play");
        a.Jal("sound");
        a.L("fx_strokes_done");

        // ---- The screen under the water: red taken away, a quarter of a light blue added (the camera under the water's top) ----
        a.Li(T0, ModeDive); a.Bne(S1, T0, "fx_notint");
        a.Lw(T1, S0, FloorOffset); a.I(9, T1, T1, WaterOverFloor - UnderwaterTintClearance); a.LwAbs(T2, CameraZ); a.Slt(T3, T2, T1); a.Beq(T3, Zero, "fx_notint");
        const uint bottom = ScreenHeight << 16, corner = bottom | ScreenWidth;
        uint takeRed = 0x2A000000u | Colour(TintTaken), addBlue = 0x2A000000u | Colour(TintAdded);
        if (a.CompactPackets)
            EmitPrimitive(a, [0, TexturePage(2), takeRed, 0, ScreenWidth, bottom, corner,
                TexturePage(3), addBlue, 0, ScreenWidth, bottom, corner, TexturePage(0)]);
        else
        {
            EmitPrimitive(a, [0, TexturePage(2)]);
            EmitPrimitive(a, [0, takeRed, 0, ScreenWidth, bottom, corner]);
            EmitPrimitive(a, [0, TexturePage(3)]);
            EmitPrimitive(a, [0, addBlue, 0, ScreenWidth, bottom, corner]);
            EmitPrimitive(a, [0, TexturePage(0)]);
        }
        a.L("fx_notint");

        if (breathBubbles)
            EmitBreathChance(a);
        else
        {
            // ---- Bubbles: a burst as he dives, then one now and then; each rises, swaying, to the water's top ----
            a.Li(T0, ModeDive); a.Bne(S1, T0, "fx_nospawn");
            a.Lw(T1, S0, DiveBubblesOffset); a.Beq(T1, Zero, "fx_noburst");
            a.Lw(T1, S0, FloorOffset); a.I(9, T1, T1, WaterOverFloor - 24 - BubbleRise - BubbleFromBody - 63);
            a.LwAbs(T2, SpyroZ); a.Slt(T3, T1, T2); a.Bne(T3, Zero, "fx_nospawn");
            a.Sw(Zero, S0, DiveBubblesOffset); a.Sw(Zero, S0, BubbleTimerOffset);
            for (int k = 0; k < BubbleBurst; k++) a.Jal("bubble");
            a.L("fx_noburst");
            a.Lw(T1, S0, BubbleTimerOffset); a.I(9, T1, T1, 1); a.Sw(T1, S0, BubbleTimerOffset);
            a.I(10, T1, T1, BubbleEvery); a.Bne(T1, Zero, "fx_nospawn");
            a.Sw(Zero, S0, BubbleTimerOffset); a.Jal("bubble");
        }
        a.L("fx_nospawn");
        // (the camera's rotation and translation kept: the projection loads its own)
        for (int r = 0; r < 8; r++) { a.Part.Emit(0x48400000u | (uint)T0 << 16 | (uint)r << 11); a.Nop(); a.Sw(T0, Sp, 0x20 + 4 * r); }
        a.Jal("ripples");
        EmitPrimitive(a, [0, TexturePage(1)]);
        a.Jal("spray");
        a.Jal("sparx_bubble");
        a.I(9, S0, S2, BubblesOffset); a.Li(S3, Bubbles);
        a.Lw(S4, S0, FloorOffset); a.I(9, S4, S4, WaterOverFloor - 24);                               // the water's top
        a.L("fx_bb_loop");
        if (breathBubbles)
            EmitAdvanceBreath(a);
        else
        {
            a.Lw(T0, S2, 12); a.Beq(T0, Zero, "fx_bb_next");
            a.I(9, T0, T0, -1); a.Sw(T0, S2, 12);
            a.Lw(T1, S2, 8); a.I(9, T1, T1, BubbleRise); a.Sw(T1, S2, 8);
            a.Slt(T2, S4, T1); a.Beq(T2, Zero, "fx_bb_alive");
            a.Sw(Zero, S2, 12); a.J("fx_bb_next");
            a.L("fx_bb_alive");
            a.I(12, T0, T3, 8); a.Li(T4, -3); a.Beq(T3, Zero, "fx_bb_sway"); a.Li(T4, 3); a.L("fx_bb_sway");
            a.Lw(T1, S2, 0); a.Addu(T1, T1, T4); a.Sw(T1, S2, 0);
            if (!depthBubbles) EmitRisingBubble(a, depthBubbles: false);
        }
        a.L("fx_bb_next");
        a.I(9, S2, S2, BubbleBytes); a.I(9, S3, S3, -1); a.Bne(S3, Zero, "fx_bb_loop");
        EmitPrimitive(a, [0, TexturePage(0)]);
        for (int r = 0; r < 8; r++) { a.Lw(T0, Sp, 0x20 + 4 * r); a.Part.Emit(0x48C00000u | (uint)T0 << 16 | (uint)r << 11); }
        a.J("fx_ret");
        // Out of the water: no bubbles left.
        a.L("fx_dry");
        a.Sw(Zero, S0, LastFrameOffset); a.Sw(Zero, S0, UnderThrustOffset);
        a.Sw(Zero, S0, SurfaceRiseOffset); a.Sw(Zero, S0, SurfaceSplashOffset);
        a.Sw(Zero, S0, StrokeTimerOffset);
        a.Sw(Zero, S0, RippleTimerOffset);
        a.Sw(Zero, S0, DiveSprayAge); a.I(40, S0, Zero, SparxBubbleAge);
        for (int k = 0; k < Ripples; k++) a.Sw(Zero, S0, RipplesOffset + k * 16 + 12);
        for (int k = 0; k < Bubbles; k++) a.Sw(Zero, S0, BubblesOffset + k * BubbleBytes + 12);
        a.L("fx_ret");
        // Our packets first on the next frame's list (it is empty: the game empties a list as it draws it; or holds ours from an
        // update run twice before a frame), else none this frame; and off it when there are none.
        a.Lw(T1, S0, NextListOffset); a.Beq(T1, Zero, "fx_listed");
        a.Lw(T0, S0, PrimFirstOffset); a.Lw(T2, T1, 4); a.Lw(T3, S0, PrimAreaOffset);
        a.Beq(T2, Zero, "fx_ours"); a.Bne(T2, T3, "fx_listed");
        a.L("fx_ours");
        a.Bne(T0, Zero, "fx_put");
        a.Bne(T2, T3, "fx_listed");
        a.Sw(Zero, T1, 0); a.Sw(Zero, T1, 4); a.J("fx_listed");
        a.L("fx_put");
        a.Lw(T2, S0, PrimLastOffset); a.Sw(T0, T1, 4); a.Sw(T2, T1, 0);
        a.L("fx_listed");
        for (int r = 0; r < 6; r++) a.I(35, Sp, S0 + r, 0x48 + 4 * r);
        a.Lw(Ra, Sp, 0x6C);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x70);

        if (breathBubbles)
            EmitBreathSpawn(a);
        else
        {
            // bubble: a new bubble (in a free place, none free: none) by his body, a little apart each time (the game's random numbers).
            a.L("bubble");
            a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x10); a.Sw(S2, Sp, 0x14);
            a.I(9, S0, S2, BubblesOffset); a.Li(T1, Bubbles);
            a.L("bb_find");
            a.Lw(T0, S2, 12); a.Beq(T0, Zero, "bb_free");
            a.I(9, S2, S2, BubbleBytes); a.I(9, T1, T1, -1); a.Bne(T1, Zero, "bb_find");
            a.J("bb_ret");
            a.L("bb_free");
            a.Part.Emit(UniversalMips.EncodeJ(3, Random)); a.Nop();
            a.I(12, V0, T0, 127); a.I(9, T0, T0, -64); a.LwAbs(T1, SpyroX); a.Addu(T1, T1, T0); a.Sw(T1, S2, 0);
            a.R(0, V0, T0, 7, 2); a.I(12, T0, T0, 127); a.I(9, T0, T0, -64); a.LwAbs(T1, SpyroX + 4); a.Addu(T1, T1, T0); a.Sw(T1, S2, 4);
            a.R(0, V0, T0, 2, 2); a.I(12, T0, T0, 63); a.I(9, T0, T0, BubbleFromBody); a.LwAbs(T1, SpyroZ); a.Addu(T1, T1, T0); a.Sw(T1, S2, 8);
            a.R(0, V0, T0, 9, 2); a.I(12, T0, T0, 15); a.I(9, T0, T0, BubbleLife); a.Sw(T0, S2, 12);
            a.L("bb_ret");
            a.Lw(Ra, Sp, 0x10); a.I(35, Sp, S2, 0x14);
            a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x18);
        }
        EmitRipples(a);
        EmitSpray(a);
        EmitSparxBubble(a, depthBubbles);
        if (depthBubbles) EmitBubbleDraw(a, breathBubbles);
        if (cameraClearance) EmitCameraClearance(a, trackDiveFloor, swimView);
    }

    private static void EmitSpray(Asm a)
    {
        const int S3 = 19, S4 = 20, S5 = 21;
        const int Point = 0x10, Pixel = 0x1C, PackedPoint = 0x28, Size = 0x2C, ColourWord = 0x30, Peak = 0x34;

        a.L("spray_start");
        a.Sw(A0, S0, SprayKindOffset);
        a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x10);
        for (int axis = 0; axis < 8; axis += 4)
        {
            a.LwAbs(T0, SpyroX + (uint)axis);
            a.Sw(T0, S0, DiveSprayOrigin + axis);
        }
        a.Lw(T0, S0, FloorOffset); a.I(9, T0, T0, WaterOverFloor); a.Sw(T0, S0, DiveSprayOrigin + 8);
        a.LwAbs(A0, Heading); a.Part.Emit(UniversalMips.EncodeJ(3, AngleSin)); a.I(12, A0, A0, 0xFFF);
        a.Sw(V0, S0, DiveSpraySin);
        a.LwAbs(A0, Heading); a.Part.Emit(UniversalMips.EncodeJ(3, AngleCos)); a.I(12, A0, A0, 0xFFF);
        a.Sw(V0, S0, DiveSprayCos); a.Li(T0, 1); a.Sw(T0, S0, DiveSprayAge);
        a.Lw(Ra, Sp, 0x10);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x18);

        // One burst, anchored to the water at entry. Age it even when the camera has already gone under.
        a.L("spray");
        a.Lw(S4, S0, DiveSprayAge); a.Beq(S4, Zero, "dive_spray_out");
        a.Lw(T5, S0, SprayKindOffset);
        a.Li(T6, DiveSprayTicks); a.Li(T4, JumpSpray); a.Beq(T5, T4, "spray_launch");
        a.Bne(T5, Zero, "spray_land");
        LoadPoints("dive_spray_points"); a.Li(S3, DiveSpray.Length); a.J("spray_age");
        a.L("spray_launch");
        a.Li(T6, JumpSprayTicks); LoadPoints("jump_spray_points"); a.Li(S3, JumpSprayCount); a.J("spray_age");
        a.L("spray_land");
        a.Li(T6, LandingSprayTicks); LoadPoints("landing_spray_points"); a.Li(S3, LandingSprayCount);
        a.L("spray_age");
        a.I(9, S4, T0, 1); a.Slt(T1, T6, T0); a.Beq(T1, Zero, "spray_store_age");
        a.Move(T0, Zero);
        a.L("spray_store_age"); a.Sw(T0, S0, DiveSprayAge);
        // A textured packet is larger than the shared scratch slot, so it always needs a frame buffer.
        a.Lw(T0, S0, PrimCursorOffset); a.Beq(T0, Zero, "dive_spray_out");
        // The jump splashes span the mode change at the waterline. The deliberate dive's spray stays with its plunge.
        a.Bne(T5, Zero, "spray_above_water");
        a.Li(T0, ModeDive); a.Bne(S1, T0, "dive_spray_out");
        a.L("spray_above_water");
        a.Lw(T1, S0, DiveSprayOrigin + 8); a.LwAbs(T0, CameraZ);
        a.Slt(T2, T0, T1); a.Bne(T2, Zero, "dive_spray_out");
        a.I(9, Sp, Sp, -0x40); a.Sw(Ra, Sp, 0x3C);
        a.I(9, S4, S4, -1); a.Subu(T0, T6, S4);
        a.R(T0, S4, Zero, 0, 0x18); a.R(Zero, Zero, T1, 0, 0x12); a.Sra(T1, T1, 1); a.Sw(T1, Sp, Peak);
        a.Sll(T0, T0, 3);
        a.Beq(T5, Zero, "spray_dive_colour");
        a.I(9, T0, T1, 5); a.I(9, T0, T2, 12); a.J("spray_colour");
        a.L("spray_dive_colour");
        a.I(9, T0, T1, 14); a.I(9, T0, T2, 26);
        a.L("spray_colour");
        a.Sll(T1, T1, 8); a.Sll(T2, T2, 16); a.Or(T0, T0, T1); a.Or(T0, T0, T2);
        a.Li(T1, 0x62000000); a.Or(T0, T0, T1); a.Sw(T0, Sp, ColourWord);

        a.L("dive_spray_loop");
        // Turn the spray with Spyro. Each droplet spreads from its origin as it fades.
        a.Lw(T0, S2, 0); a.Sra(T1, T0, 16);
        a.Sll(T0, T0, 16); a.Sra(T0, T0, 16);
        a.Sll(T2, S4, 2); a.Sra(T3, T0, 31); a.R(T2, T3, T2, 0, 0x26); a.Subu(T2, T2, T3);
        a.Addu(T0, T0, T2); a.Sll(T2, S4, 1); a.Subu(T1, T1, T2);
        a.Lw(T2, S0, DiveSpraySin); a.Lw(T3, S0, DiveSprayCos);
        a.R(T1, T3, Zero, 0, 0x18); a.R(Zero, Zero, T4, 0, 0x12);
        a.R(T0, T2, Zero, 0, 0x18); a.R(Zero, Zero, T5, 0, 0x12);
        a.Subu(T4, T4, T5); a.Sra(T4, T4, 12);
        a.Lw(T5, S0, DiveSprayOrigin); a.Addu(T4, T4, T5); a.Sw(T4, Sp, Point);
        a.R(T1, T2, Zero, 0, 0x18); a.R(Zero, Zero, T4, 0, 0x12);
        a.R(T0, T3, Zero, 0, 0x18); a.R(Zero, Zero, T5, 0, 0x12);
        a.Addu(T4, T4, T5); a.Sra(T4, T4, 12);
        a.Lw(T5, S0, DiveSprayOrigin + 4); a.Addu(T4, T4, T5); a.Sw(T4, Sp, Point + 4);
        a.Lw(T4, S0, DiveSprayOrigin + 8); a.Lw(T5, Sp, Peak); a.Lbu(T0, S2, 4);
        a.Addu(T4, T4, T5); a.Addu(T4, T4, T0); a.Sw(T4, Sp, Point + 8);
        a.I(9, Sp, A1, Point); a.Part.Emit(UniversalMips.EncodeJ(3, Project)); a.I(9, Sp, A0, Pixel);
        a.Lw(T0, Sp, Pixel); a.Lw(T1, Sp, Pixel + 4); a.Lw(T2, Sp, Pixel + 8);
        a.I(10, T2, T3, 450); a.Bne(T3, Zero, "dive_spray_next");
        a.I(9, T0, T3, -4); a.I(11, T3, T3, ScreenWidth - 8); a.Beq(T3, Zero, "dive_spray_next");
        a.I(9, T1, T3, -4); a.I(11, T3, T3, ScreenHeight - 8); a.Beq(T3, Zero, "dive_spray_next");
        a.Lbu(S5, S2, 5); a.I(10, T2, T3, 2600); a.Bne(T3, Zero, "dive_spray_size"); a.I(9, S5, S5, -1);
        a.L("dive_spray_size");
        a.Lw(T2, S0, SprayTexturePaletteOffset); a.Beq(T2, Zero, "spray_flat");
        a.Sll(S5, S5, 1); // The soft sprite has transparent edges around the visible drop.
        EmitTexturedSprayPacket(a, S5, ColourWord);
        a.J("dive_spray_next");
        a.L("spray_flat");
        a.Sra(T2, S5, 1); a.Subu(T0, T0, T2); a.Subu(T1, T1, T2);
        a.Sll(T1, T1, 16); a.Or(T0, T0, T1); a.Sw(T0, Sp, PackedPoint);
        a.Sll(T1, S5, 16); a.Or(T1, T1, S5); a.Sw(T1, Sp, Size);
        EmitPacket(a, SprayPacketWords);
        a.Lw(T0, Sp, ColourWord); a.Sw(T0, A0, 4);
        a.Lw(T0, Sp, PackedPoint); a.Sw(T0, A0, 8);
        a.Lw(T0, Sp, Size); a.Sw(T0, A0, 12);
        a.L("dive_spray_next");
        a.I(9, S2, S2, 8); a.I(9, S3, S3, -1); a.Bne(S3, Zero, "dive_spray_loop");
        a.Lw(Ra, Sp, 0x3C); a.I(9, Sp, Sp, 0x40);
        a.L("dive_spray_out"); a.Ret();

        Points("dive_spray_points", DiveSpray);
        Points("jump_spray_points", JumpSprayPoints);
        Points("landing_spray_points", LandingSprayPoints);

        void LoadPoints(string label)
        {
            a.Part.Emit(UniversalMips.EncodeI(15, 0, S2, 0), new(UniversalFixKind.LabelAddrHi, Label: label));
            a.Part.Emit(UniversalMips.EncodeI(9, S2, S2, 0), new(UniversalFixKind.LabelAddrLo, Label: label));
        }

        void Points(string label, (int Side, int Forward, int Height, int Size)[] points)
        {
            a.Data(label);
            foreach (var (side, forward, height, size) in points)
            {
                a.Part.Emit(unchecked((ushort)side) | (uint)unchecked((ushort)forward) << 16);
                a.Part.Emit(checked((byte)height) | (uint)checked((byte)size) << 8);
            }
        }
    }

    // Flat textured quad, with the original additive page and CLUT. T0 and T1 hold the
    // projected center, s5 the side length. The per-frame shade fades the original sprite.
    private static void EmitTexturedSprayPacket(Asm a, int size, int shade)
    {
        const int T7 = 15, T8 = 24, T9 = 25;
        a.Sra(T3, size, 1); a.Subu(T0, T0, T3); a.Subu(T1, T1, T3);
        a.Sll(T3, T1, 16); a.I(12, T0, T0, 0xFFFF); a.Or(T5, T3, T0);
        a.Addu(T0, T0, size); a.I(12, T0, T0, 0xFFFF); a.Or(T7, T3, T0);
        a.Sll(T6, size, 16); a.Addu(T8, T5, T6); a.Addu(T9, T7, T6);

        EmitPacket(a, NativeSwimSpray.PacketWords);
        a.Sw(T5, A0, 8); a.Sw(T7, A0, 16); a.Sw(T8, A0, 24); a.Sw(T9, A0, 32);

        a.Lw(T0, S0, SprayTexturePaletteOffset); a.Lw(T1, S0, SprayTexturePageOffset);
        a.Sw(T0, A0, 12);
        a.I(12, T0, T2, 0xFF00); a.Li(T3, unchecked((int)0xFFFF00FF)); a.And(T4, T1, T3);
        a.Or(T4, T4, T2); a.Sw(T4, A0, 20);
        a.I(12, T0, T2, 0xFF); a.I(12, T1, T3, 0xFF00); a.Or(T2, T2, T3); a.Sw(T2, A0, 28);
        a.I(12, T1, T2, 0xFFFF); a.Sw(T2, A0, 36);

        a.Lw(T0, Sp, shade); a.I(12, T0, T0, 0xFF);
        a.Sll(T1, T0, 8); a.Sll(T2, T0, 16); a.Or(T0, T0, T1); a.Or(T0, T0, T2);
        a.Li(T1, 0x2E000000); a.Or(T0, T0, T1); a.Sw(T0, A0, 4);
    }

    private static void EmitSparxBubble(Asm a, bool depthBubbles)
    {
        const int S3 = 19, S4 = 20, S5 = 21, T7 = 15;
        const int Projected = 0x10;
        a.L("sparx_bubble");
        a.Li(T0, ModeDive); a.Bne(S1, T0, "sparx_bubble_clear");
        a.LwAbs(S2, SparxMoby); a.Beq(S2, Zero, "sparx_bubble_clear");
        a.Lhu(T0, S2, 0x36); a.Li(T1, SparxClass); a.Bne(T0, T1, "sparx_bubble_clear");
        a.Lbu(T0, S2, 0x48); a.I(11, T0, T1, 0x80); a.Beq(T1, Zero, "sparx_bubble_clear");

        // The bubble starts growing once Spyro is under, while Sparx is still following him into the dive.
        a.Lbu(T3, S0, SparxBubbleAge); a.Bne(T3, Zero, "sparx_bubble_grow");
        a.Lw(T1, S0, FloorOffset); a.I(9, T1, T1, WaterOverFloor - SparxBubbleDiveDepth);
        a.LwAbs(T0, SpyroZ); a.Slt(T2, T1, T0); a.Bne(T2, Zero, "sparx_bubble_out");
        a.L("sparx_bubble_grow");
        a.I(11, T3, T0, SparxBubbleGrowTicks); a.Beq(T0, Zero, "sparx_bubble_draw");
        a.I(9, T3, T3, 1); a.I(40, S0, T3, SparxBubbleAge);
        a.L("sparx_bubble_draw");
        if (depthBubbles)
        {
            // Grow with the existing simulation clock, then draw from the scene pass.
            a.Ret();
            a.L("draw_sparx_bubble");
            a.Lbu(T3, S0, SparxBubbleAge); a.Beq(T3, Zero, "sparx_bubble_out");
            a.LwAbs(S2, SparxMoby); a.Beq(S2, Zero, "sparx_bubble_out");
        }
        else
        {
            a.Lw(T0, S0, PrimCursorOffset); a.Beq(T0, Zero, "sparx_bubble_out");
        }
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x24);
        a.I(9, S2, A1, 0x0C); a.Part.Emit(UniversalMips.EncodeJ(3, Project)); a.I(9, Sp, A0, Projected);
        a.Lw(S3, Sp, Projected); a.Lw(S4, Sp, Projected + 4); a.Lw(T2, Sp, Projected + 8);
        a.I(10, T2, T3, 450); a.Bne(T3, Zero, "sparx_bubble_return");
        a.I(11, S3, T3, ScreenWidth); a.Beq(T3, Zero, "sparx_bubble_return");
        a.I(11, S4, T3, ScreenHeight); a.Beq(T3, Zero, "sparx_bubble_return");

        a.Li(T0, 22000); a.R(T0, T2, Zero, 0, 0x1B); a.R(Zero, Zero, S5, 0, 0x12);
        a.I(10, S5, T0, 24); a.Bne(T0, Zero, "sparx_bubble_min"); a.Li(S5, 24);
        a.L("sparx_bubble_min");
        a.I(10, S5, T0, 6); a.Beq(T0, Zero, "sparx_bubble_ring"); a.Li(S5, 6);
        a.L("sparx_bubble_ring");
        a.Lbu(T3, S0, SparxBubbleAge);
        a.R(T3, S5, Zero, 0, 0x18); a.R(Zero, Zero, S5, 0, 0x12); a.I(9, S5, S5, SparxBubbleGrowTicks - 1);
        a.Sra(S5, S5, 3); // The growing radius is in eighths.
        if (depthBubbles)
        {
            a.Lw(A1, Sp, Projected + 8); a.Li(A0, SparxBubbleRimWords + SparxBubbleGlintWords + 1);
            a.Jal("bubble_depth_packet"); a.Beq(A0, Zero, "sparx_bubble_return");
            a.Li(T0, unchecked((int)TexturePage(1))); a.Sw(T0, A0, 4);
            a.I(9, A0, A0, 4); a.Sw(A0, Sp, 0x1C);
        }
        else EmitPacket(a, SparxBubbleRimWords);
        a.Sra(T5, S5, 1); a.Addu(T5, T5, S5); // Account for the game's 512 by 240 drawing buffer.
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T6, 0), new(UniversalFixKind.LabelAddrHi, Label: "sparx_rim"));
        a.Part.Emit(UniversalMips.EncodeI(9, T6, T6, 0), new(UniversalFixKind.LabelAddrLo, Label: "sparx_rim"));
        a.Li(T7, SparxRim.Length); a.I(9, A0, A1, 4); a.Li(T4, unchecked((int)ShadedPolyline));
        a.L("sparx_bubble_vertex");
        a.Lw(T0, T6, 4); a.Or(T0, T0, T4); a.Sw(T0, A1, 0); a.Move(T4, Zero);
        a.I(32, T6, T0, 0); a.I(32, T6, T1, 1);
        a.R(T0, T5, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12);
        a.R(T1, S5, Zero, 0, 0x18); a.R(Zero, Zero, T1, 0, 0x12);
        PackVertex();
        a.Sw(T0, A1, 4); a.I(9, A1, A1, 8);
        a.I(9, T6, T6, 8); a.I(9, T7, T7, -1); a.Bne(T7, Zero, "sparx_bubble_vertex");
        a.Li(T0, unchecked((int)PolylineEnd)); a.Sw(T0, A1, 0);

        if (depthBubbles)
        {
            a.Lw(A0, Sp, 0x1C); a.I(9, A0, A0, (SparxBubbleRimWords - 1) * 4);
        }
        else EmitPacket(a, SparxBubbleGlintWords);
        a.Li(T0, unchecked((int)(TranslucentPolyline | 0xB99C78))); a.Sw(T0, A0, 4);
        (int X, int Y)[] glint = [(-24, -7), (-19, -16), (-11, -22)];
        for (int i = 0; i < glint.Length; i++)
        {
            a.Li(T0, glint[i].X); a.Li(T1, glint[i].Y);
            a.R(T0, T5, Zero, 0, 0x18); a.R(Zero, Zero, T0, 0, 0x12);
            a.R(T1, S5, Zero, 0, 0x18); a.R(Zero, Zero, T1, 0, 0x12);
            PackVertex();
            a.Sw(T0, A0, 8 + i * 4);
        }
        a.Li(T0, unchecked((int)PolylineEnd)); a.Sw(T0, A0, 4 * (SparxBubbleGlintWords - 1));
        if (depthBubbles)
        {
            a.Li(T0, unchecked((int)TexturePage(0))); a.Sw(T0, A0, 4 * SparxBubbleGlintWords);
        }
        a.L("sparx_bubble_return");
        a.Lw(Ra, Sp, 0x24); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x28);
        a.L("sparx_bubble_clear"); a.I(40, S0, Zero, SparxBubbleAge);
        a.L("sparx_bubble_out"); a.Ret();

        a.Data("sparx_rim");
        foreach (var (x, y, rgb) in SparxRim)
        {
            a.Part.Emit((uint)((byte)x | (byte)y << 8)); a.Part.Emit(rgb);
        }

        void PackVertex()
        {
            a.Sra(T0, T0, 5); a.Addu(T0, T0, S3); a.I(12, T0, T0, 0xFFFF);
            a.Sra(T1, T1, 5); a.Addu(T1, T1, S4); a.Sll(T1, T1, 16); a.Or(T0, T0, T1);
        }
    }

    /// <summary>Small expanding rings at the waterline. Their centers stay where Spyro disturbed the water.</summary>
    private static void EmitRipples(Asm a)
    {
        const int S3 = 19, S4 = 20;
        const int Projected = 0x10, StartPixel = 0x1C, Point = 0x20, Center = 0x30,
            AlongX = 0x38, AlongY = 0x40, Pixel = 0x48, PreviousPixel = 0x4C;
        a.L("ripples");
        a.I(9, Sp, Sp, -0x58); a.Sw(Ra, Sp, 0x50);
        a.Li(T0, ModeSurface); a.Bne(S1, T0, "ripple_render");
        a.LwAbs(T5, MovementState); a.BranchIfAny(T5, AirStates, "ripple_render");
        a.Lbu(T0, S0, SurfacePaddleOffset); a.Bne(T0, Zero, "ripple_spawn");
        a.Lw(T0, S0, RippleTimerOffset); a.Beq(T0, Zero, "ripple_spawn");
        a.I(9, T0, T0, -1); a.Sw(T0, S0, RippleTimerOffset); a.J("ripple_render");
        a.L("ripple_spawn");
        a.Li(T0, IdleRippleInterval); a.Sw(T0, S0, RippleTimerOffset);
        a.I(9, S0, S2, RipplesOffset);
        a.Lw(T0, S2, 12); a.Beq(T0, Zero, "ripple_place"); a.I(9, S2, S2, 16);
        a.L("ripple_place");
        for (int axis = 0; axis < 8; axis += 4) { a.LwAbs(T0, SpyroX + (uint)axis); a.Sw(T0, S2, axis); }
        a.Lw(T0, S0, FloorOffset); a.I(9, T0, T0, WaterOverFloor); a.Sw(T0, S2, 8);
        a.Li(T0, RippleFrames); a.Sw(T0, S2, 12);
        a.L("ripple_render");
        a.Lw(T0, S0, PrimCursorOffset); a.Beq(T0, Zero, "ripple_ret");
        EmitPrimitive(a, [0, TexturePage(3)]);
        a.I(9, S0, S2, RipplesOffset); a.Li(S3, Ripples);
        a.L("ripple_loop");
        a.Lw(S4, S2, 12); a.Beq(S4, Zero, "ripple_next");
        a.I(9, S4, T0, -1); a.Sw(T0, S2, 12);
        a.Li(T0, ModeSurface); a.Bne(S1, T0, "ripple_next");
        void Project(int point, int output)
        {
            a.I(9, Sp, A1, point); a.Part.Emit(UniversalMips.EncodeJ(3, NativeSwimming.Project)); a.I(9, Sp, A0, Projected);
            for (int axis = 0; axis < 8; axis += 4) { a.Lw(T0, Sp, Projected + axis); a.Sw(T0, Sp, output + axis); }
        }
        // Project the center and two radii, preserving the perspective of the horizontal water plane.
        for (int axis = 0; axis < 12; axis += 4) { a.Lw(T0, S2, axis); a.Sw(T0, Sp, Point + axis); }
        Project(Point, Center);
        a.Lw(T0, Sp, Projected + 8); a.I(10, T0, T1, 450); a.Bne(T1, Zero, "ripple_next");
        a.Lw(T0, Sp, Center); a.I(11, T0, T1, ScreenWidth); a.Beq(T1, Zero, "ripple_next");
        a.Lw(T0, Sp, Center + 4); a.I(11, T0, T1, ScreenHeight); a.Beq(T1, Zero, "ripple_next");
        void OffsetPoint(int axis)
        {
            a.I(9, Zero, T0, RippleFrames); a.Subu(T0, T0, S4);
            a.I(9, Zero, T1, RippleSpread); a.R(T0, T1, Zero, 0, 0x19); // multu
            a.R(Zero, Zero, T0, 0, 0x12); // mflo
            a.I(9, T0, T0, RippleStart);
            a.Lw(T1, S2, axis); a.Addu(T1, T1, T0); a.Sw(T1, Sp, Point + axis);
        }
        OffsetPoint(0); Project(Point, AlongX);
        a.Lw(T0, S2, 0); a.Sw(T0, Sp, Point);
        OffsetPoint(4); Project(Point, AlongY);
        foreach (int field in new[] { AlongX, AlongY })
            for (int axis = 0; axis < 8; axis += 4)
            {
                a.Lw(T0, Sp, field + axis); a.Lw(T1, Sp, Center + axis);
                a.Subu(T0, T0, T1); a.Sw(T0, Sp, field + axis);
                // A radius passing close behind the eye can project across the whole screen.
                a.I(9, T0, T1, 128); a.I(11, T1, T1, 257); a.Beq(T1, Zero, "ripple_next");
            }
        if (a.CompactPackets)
            EmitRippleRing(a, Center, AlongX, AlongY);
        else
        {
            var octagon = new (int X, int Y)[] { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
            for (int i = 0; i < octagon.Length; i++)
            {
                var (x, y) = octagon[i];
                for (int axis = 0; axis < 8; axis += 4)
                {
                    a.Move(T0, Zero);
                    if (x != 0) { a.Lw(T1, Sp, AlongX + axis); if (x > 0) a.Addu(T0, T0, T1); else a.Subu(T0, T0, T1); }
                    if (y != 0) { a.Lw(T1, Sp, AlongY + axis); if (y > 0) a.Addu(T0, T0, T1); else a.Subu(T0, T0, T1); }
                    if (x != 0 && y != 0) { a.Sra(T1, T0, 2); a.Subu(T0, T0, T1); }
                    a.Lw(T1, Sp, Center + axis); a.Addu(T0, T0, T1);
                    if (axis == 0) a.I(12, T0, T4, 0xFFFF); else { a.Sll(T0, T0, 16); a.Or(T0, T0, T4); }
                }
                if (i == 0) a.Sw(T0, Sp, StartPixel);
                else
                {
                    a.Sw(T0, Sp, Pixel);
                    a.Jal("ripple_segment");
                    a.Lw(T0, Sp, Pixel);
                }
                a.Sw(T0, Sp, PreviousPixel);
            }
            a.Lw(T0, Sp, StartPixel); a.Sw(T0, Sp, Pixel); a.Jal("ripple_segment");
        }
        a.L("ripple_next");
        a.I(9, S2, S2, 16); a.I(9, S3, S3, -1); a.Bne(S3, Zero, "ripple_loop");
        a.L("ripple_ret");
        a.Lw(Ra, Sp, 0x50);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x58);

        if (a.CompactPackets)
        {
            a.Data("ripple_directions");
            // Begin at projected +X. Draw the other seven vertices in order, then close the ring.
            (int X, int Y)[] directions = [(1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0)];
            foreach (var (x, y) in directions)
                a.Part.Emit((uint)((byte)x | (byte)y << 8));
        }
        else
        {
            a.L("ripple_segment");
            EmitPacket(a, RipplePacketWords);
            EmitRippleColour(a);
            a.Sw(T0, A0, 4);
            a.Lw(T1, Sp, PreviousPixel); a.Lw(T2, Sp, Pixel); a.Sw(T1, A0, 8); a.Sw(T2, A0, 12);
            a.Ret();
        }
    }

    // Keep eight independent line commands, in the same order, in a single GPU packet.
    private static void EmitRippleRing(Asm a, int center, int alongX, int alongY)
    {
        const int A2 = A1 + 1, A3 = A1 + 2, T7 = 15, T8 = 24;
        EmitPacket(a, RippleRingPacketWords);
        a.I(9, A0, A1, 4);
        EmitRippleColour(a); a.Move(V0, T0);
        a.Lw(T0, Sp, center); a.Lw(T1, Sp, alongX); a.Addu(T0, T0, T1); a.I(12, T0, T4, 0xFFFF);
        a.Lw(T0, Sp, center + 4); a.Lw(T1, Sp, alongX + 4); a.Addu(T0, T0, T1);
        a.Sll(T0, T0, 16); a.Or(T8, T0, T4);

        a.Part.Emit(UniversalMips.EncodeI(15, 0, T6, 0), new(UniversalFixKind.LabelAddrHi, Label: "ripple_directions"));
        a.Part.Emit(UniversalMips.EncodeI(9, T6, T6, 0), new(UniversalFixKind.LabelAddrLo, Label: "ripple_directions"));
        a.Li(T7, RippleSides);
        a.L("ripple_vertex");
        a.I(32, T6, A2, 0); a.I(32, T6, A3, 1); a.Sw(V0, A1, 0); a.Sw(T8, A1, 4);
        a.And(T5, A2, A3);
        for (int axis = 0; axis < 8; axis += 4)
        {
            string addCenter = a.Fresh();
            a.Lw(T0, Sp, alongX + axis); a.R(T0, A2, Zero, 0, 0x18);
            a.R(Zero, Zero, T0, 0, 0x12);
            a.Lw(T1, Sp, alongY + axis); a.Lw(T2, Sp, center + axis); a.R(T1, A3, Zero, 0, 0x18);
            a.R(Zero, Zero, T1, 0, 0x12);
            a.Addu(T0, T0, T1); a.Beq(T5, Zero, addCenter);
            a.Sra(T1, T0, 2); a.Subu(T0, T0, T1);
            a.L(addCenter);
            a.Addu(T0, T0, T2);
            if (axis == 0) a.I(12, T0, T4, 0xFFFF);
            else { a.Sll(T0, T0, 16); a.Or(T8, T0, T4); }
        }
        a.Sw(T8, A1, 8); a.I(9, A1, A1, (RipplePacketWords - 1) * 4);
        a.I(9, T6, T6, 4); a.I(9, T7, T7, -1); a.Bne(T7, Zero, "ripple_vertex");
    }

    private static void EmitRippleColour(Asm a)
    {
        const int S4 = 20;
        // A translucent blue-white line, fading to zero as this ring runs out.
        a.Sll(T0, S4, 2);
        a.Sll(T1, S4, 1); a.Addu(T1, T1, T0); a.Sll(T1, T1, 8); a.Or(T0, T0, T1);
        a.Sll(T2, S4, 19); a.Or(T0, T0, T2); a.Li(T2, 0x42000000); a.Or(T0, T0, T2);
    }

    /// <summary>The screen the game draws (its letterbox fills it so): 512 x 240.</summary>
    internal const int ScreenWidth = 512, ScreenHeight = 240;
    /// <summary>A bubble: a drop of light blue added, a brighter glint on it.</summary>
    public static readonly (int R, int G, int B) BubbleColour = (56, 80, 104), GlintColour = (96, 112, 128);
    private static uint Colour((int R, int G, int B) c) => (uint)(c.R | c.G << 8 | c.B << 16);
    /// <summary>The GPU's draw mode (its texture page word, dithered) with the blend <paramref name="blend"/> for what is drawn
    /// see-through after it (0 half and half, 1 added, 2 taken away, 3 a quarter added).</summary>
    internal static uint TexturePage(int blend) => 0xE1000200u | (uint)blend << 5;
    /// <summary>One packet of <paramref name="words"/> (the first is its tag) for the next frame's list: laid in our area, linked
    /// after the last laid (<see cref="EmitPacket"/>). s0 the data; a0, t0-t4 used.</summary>
    private static void EmitPrimitive(Asm a, uint[] words)
    {
        EmitPacket(a, words.Length);
        for (int i = 1; i < words.Length; i++)
        {
            if (words[i] == 0) { a.Sw(Zero, A0, 4 * i); continue; }
            a.Li(T0, unchecked((int)words[i])); a.Sw(T0, A0, 4 * i);
        }
    }

    /// <summary>a0: a packet of <paramref name="length"/> words (its tag written: length - 1 words follow, the end of a list) laid at our
    /// area's cursor, which moves past it, and linked after the last laid (or the first). Its other words are the caller's.
    /// s0 the data; t0-t4 used. No area (the game between frames): a0 points at a scratch place in the data, linked nowhere.</summary>
    private static void EmitPacket(Asm a, int length)
    {
        if (a.CompactPackets)
        {
            a.Call("frame_packet", length);
            return;
        }

        string first = a.Fresh(), linked = a.Fresh(), scratch = a.Fresh(), done = a.Fresh();
        a.Lw(A0, S0, PrimCursorOffset); a.Beq(A0, Zero, scratch);
        a.I(9, A0, T0, 4 * length); a.Sw(T0, S0, PrimCursorOffset);
        a.Li(T0, (length - 1) << 24); a.Sw(T0, A0, 0);
        a.Lw(T1, S0, PrimLastOffset); a.Beq(T1, Zero, first);
        a.Lw(T2, T1, 0); a.I(15, 0, T3, 0xFF00); a.And(T2, T2, T3);
        a.I(15, 0, T3, 0x00FF); a.I(13, T3, T3, 0xFFFF); a.And(T4, A0, T3); a.Or(T2, T2, T4); a.Sw(T2, T1, 0);
        a.J(linked);
        a.L(first);
        a.Sw(A0, S0, PrimFirstOffset);
        a.L(linked);
        a.Sw(A0, S0, PrimLastOffset); a.J(done);
        a.L(scratch);
        a.I(9, S0, A0, ScratchOffset);                                        // (never linked: written over)
        a.L(done);
    }

    /// <summary>Shares the next-frame allocator between the tint, wakes and spray. a0 is the word count on
    /// entry and the packet address on return. t0-t3 are scratch.</summary>
    private static void EmitFramePacketAllocator(Asm a)
    {
        a.L("frame_packet");
        a.Lw(T0, S0, PrimCursorOffset); a.Beq(T0, Zero, "frame_packet_scratch");
        a.Sll(T1, A0, 2); a.Addu(T1, T0, T1); a.Sw(T1, S0, PrimCursorOffset);
        a.I(9, A0, T2, -1); a.Sll(T2, T2, 24); a.Sw(T2, T0, 0);
        a.Lw(T1, S0, PrimLastOffset); a.Beq(T1, Zero, "frame_packet_first");
        // Change the low 24 bits of the previous tag, preserving the command word count above them.
        a.I(41, T1, T0, 0);
        a.R(0, T0, T3, 16, 2); a.I(40, T1, T3, 2);
        a.J("frame_packet_linked");
        a.L("frame_packet_first");
        a.Sw(T0, S0, PrimFirstOffset);
        a.L("frame_packet_linked");
        a.Sw(T0, S0, PrimLastOffset);
        a.Part.Emit(UniversalMips.JrRa); a.Move(A0, T0);
        a.L("frame_packet_scratch");
        a.Part.Emit(UniversalMips.JrRa); a.I(9, S0, A0, ScratchOffset);
    }

    /// <summary>Plays the measured pose lengths and keeps transitions continuous when the player changes stroke.
    /// It supplies the body, head and tail frames before drawing and holds the game's own animation clock. t7 holds the controller data.</summary>
    private static void EmitPlay(Asm a, bool immediateSwimStart)
    {
        const int V1 = 3, T7 = 15, T8 = 24, T9 = 25;
        void Sb(int rt, int off) => a.I(40, T7, rt, off);
        void Lbu(int rt, int off) => a.Lbu(rt, T7, off);

        a.J("play_swim");
        a.L("play_interval");
        a.Li(V0, SwimBlendTicks); a.Bne(T4, T5, "play_interval_return");
        a.I(9, T4, T2, -NativeSwimAnimations.Dive); a.Sll(T2, T2, 4);
        Lbu(T3, AnimationPlanOffset); a.Beq(T3, Zero, "play_interval_full");
        a.I(9, T2, T2, NativeSwimAnimations.TimingPlanBytes);
        a.L("play_interval_full");
        Lbu(T3, PlayCurFrame); a.Addu(T2, T2, T3);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, T8, 0), new(UniversalFixKind.LabelAddrHi, Label: "play_ticks"));
        a.Part.Emit(UniversalMips.EncodeI(9, T8, T8, 0), new(UniversalFixKind.LabelAddrLo, Label: "play_ticks"));
        a.Addu(T2, T2, T8); a.Lbu(V0, T2, 0);
        a.L("play_interval_return"); a.Ret();

        a.L("play_swim");
        a.Move(V1, Ra);
        a.Lw(T0, T7, WantOffset); a.Beq(T0, Zero, "play_none");
        a.LwAbs(T2, PlayerPackage); a.Sll(T3, T0, 2); a.Addu(T3, T3, T2); a.Lw(T3, T3, 0x38);
        a.Beq(T3, Zero, "play_none");
        a.I(33, T3, T6, 0); a.Nop();                                        // t6 its frames (lh)
        Lbu(T4, PlayCur); a.Bne(T4, Zero, "play_going");
        // A fresh surface stroke passes through the floating pose on water entry.
        // The entry splash has time to sound before the first paddle.
        a.Li(T5, NativeSwimAnimations.SurfaceSwim); a.Bne(T0, T5, "play_first_pose");
        a.Li(T5, NativeSwimAnimations.SurfaceIdle); Sb(T5, PlayCur); Sb(T0, PlayNext);
        Sb(Zero, PlayCurFrame); Sb(Zero, PlayNextFrame); Sb(Zero, PlayElapsed);
        a.J("play_write");
        a.L("play_first_pose");
        Sb(T0, PlayCur); Sb(T0, PlayNext); Sb(Zero, PlayCurFrame);
        a.Li(T5, 1); a.Slt(T9, T5, T6); Sb(T9, PlayNextFrame); Sb(Zero, PlayElapsed);
        a.J("play_write");
        a.L("play_going");
        Lbu(T5, PlayNext); Lbu(T9, PlayElapsed);
        if (immediateSwimStart)
        {
            // Summer Forest starts the Square dive and dash on the input update. Keep the current
            // keyframe, advancing it only if its interval ends on this update, then start the blend.
            a.Beq(T5, T0, "play_regular");
            a.Li(T3, NativeSwimAnimations.Dash); a.Bne(T0, T3, "play_dive_input");
            a.Lw(T3, T7, DashTicksOffset); a.Li(T2, FirstDashUpdates); a.Bne(T3, T2, "play_regular");
            a.J("play_input_fade");
            a.L("play_dive_input");
            a.Li(T3, NativeSwimAnimations.Dive); a.Bne(T0, T3, "play_regular");
            a.I(11, T4, T2, NativeSwimAnimations.SurfaceSwim); a.Bne(T2, Zero, "play_regular");
            a.Lw(T3, T7, TimerOffset); a.Bne(T3, Zero, "play_regular");
            a.Lw(T3, T7, EntryOffset); a.Bne(T3, Zero, "play_regular");
            a.L("play_input_fade");
            a.Jal("play_interval"); a.I(9, T9, T2, 1); a.Slt(T3, T2, V0);
            a.Bne(T3, Zero, "play_begin_fade");
            Sb(T5, PlayCur); Lbu(T2, PlayNextFrame); Sb(T2, PlayCurFrame);
            a.J("play_begin_fade");
            a.L("play_regular");
        }
        a.Bne(T4, T5, "play_fading");
        a.Bne(T5, T0, "play_change");
        a.J("play_advance");
        a.L("play_change");
        // Finish the interpolation in progress before changing either endpoint.
        a.Beq(T9, Zero, "play_begin_fade");
        a.J("play_advance");
        a.L("play_fading");
        // A queued fade can take the latest request while the source keyframe still has full weight.
        a.Bne(T9, Zero, "play_advance");
        a.Beq(T5, T0, "play_advance");
        a.Bne(T4, T0, "play_begin_fade");
        Sb(T0, PlayNext); Lbu(T4, PlayCurFrame);
        a.J("play_next_frame");
        a.L("play_advance");
        a.Jal("play_interval");
        a.I(9, T9, T9, 1); a.Slt(T3, T9, V0); a.Bne(T3, Zero, "play_phase");
        a.Move(T9, Zero);
        Sb(T5, PlayCur); Lbu(T4, PlayNextFrame); Sb(T4, PlayCurFrame);
        a.Bne(T5, T0, "play_queue_fade");
        a.L("play_next_frame");
        a.I(9, T4, T4, 1); a.Slt(T3, T4, T6); a.Bne(T3, Zero, "play_set_frame");
        a.Li(T4, 0); a.Li(T3, NativeSwimAnimations.Dash); a.Bne(T0, T3, "play_set_frame");
        Lbu(T3, AnimationPlanOffset); a.Li(T4, NativeSwimAnimations.DashLoopFrame);
        a.R(T3, T4, T4, 0, 6); // srlv
        a.L("play_set_frame");
        Sb(T4, PlayNextFrame);
        a.J("play_phase");
        a.L("play_begin_fade");
        a.Li(T9, 1);
        a.J("play_target");
        a.L("play_queue_fade");
        a.Li(T9, 0);
        a.L("play_target");
        Sb(T0, PlayNext); Sb(Zero, PlayNextFrame);
        a.L("play_phase");
        Sb(T9, PlayElapsed);
        a.L("play_write");
        // Body, head and tail: animations (0x80078A70-75), frames (76-7B), blends (7C-7E); the game's playing speed 0.
        Lbu(T4, PlayCur); Lbu(T5, PlayNext); Lbu(T6, PlayCurFrame); Lbu(T9, PlayNextFrame); Lbu(T1, PlayElapsed);
        a.Jal("play_interval");
        a.Sll(T1, T1, 5); a.R(T1, V0, Zero, 0, 0x1B); // divu
        a.R(Zero, Zero, T1, 0, 0x12); // mflo
        Sb(T1, PlayPhase);
        a.R(0, T1, T1, 1, 2);                                            // renderer blends in sixteenths
        a.La(T2, AnimationNow);
        for (int part = 0; part < 3; part++)
        {
            a.I(40, T2, T4, 2 * part); a.I(40, T2, T5, 2 * part + 1);
            a.I(40, T2, T6, 6 + 2 * part); a.I(40, T2, T9, 7 + 2 * part);
            a.I(40, T2, T1, 12 + part);
        }
        a.SwAbs(Zero, AnimationSpeed);
        a.J("play_done");
        a.L("play_none");
        Sb(Zero, PlayCur);
        a.L("play_done");
        a.Move(Ra, V1);
    }

    /// <summary>Finds the near colours for the materials listed in <see cref="LiquidKinds"/> and animates them.
    /// Swimmable water has two crossing waves with brighter crests. Other water, lava and ooze use their own single-wave tints.</summary>
    private static void EmitShimmer(Asm a, int at, int slots = MaxShimmer)
    {
        const int V1 = 3, T7 = 15, S3 = 19, S4 = 20, S5 = 21, S6 = 22, S7 = 23, T8 = 24, T9 = 25, A2 = 6, A3 = 7;
        void Srl(int rd, int rt, int sh) => a.R(0, rt, rd, sh, 2);
        void Mult(int rs, int rt) => a.R(rs, rt, 0, 0, 0x18);
        void Mflo(int rd) { a.R(0, 0, rd, 0, 0x12); a.Nop(); a.Nop(); }
        void Or(int rd, int rs, int rt) => a.R(rs, rt, rd, 0, 0x25);
        int scanned = at + ShimmerScanned, count = at + ShimmerCount, frame = at + ShimmerFrame, table = at + ShimmerTable, kinds = ShimmerKindsAt(at, slots);
        a.L("shimmer");
        a.I(9, Sp, Sp, -0x28);
        for (int r = 0; r < 8; r++) a.Sw(S0 + r, Sp, 4 * r);
        a.Sw(Ra, Sp, 0x20);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, S0, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, S0, S0, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.Lw(T0, S0, scanned); a.Bne(T0, Zero, "sh_run");
        a.Li(T0, 1); a.Sw(T0, S0, scanned); a.Sw(Zero, S0, count);
        // The level's sectors: their list and count.
        a.LwAbs(S1, SectorList); a.LwAbs(S2, SectorList + 4);
        a.Beq(S1, Zero, "sh_run");
        a.L("sh_sector");
        a.Br(6, S2, 0, "sh_run");                                          // (none left: blez)
        a.Lw(S3, S1, 0); a.I(9, S1, S1, 4); a.I(9, S2, S2, -1);
        a.Beq(S3, Zero, "sh_sector");
        // Its tables: far vertices, colours, faces; near vertices, the two near colour tables, the near faces.
        a.Lbu(T0, S3, 16); a.Lbu(T1, S3, 17); a.Lbu(T2, S3, 18); a.Lbu(T3, S3, 20); a.Lbu(T4, S3, 21); a.Lbu(T5, S3, 22);
        a.Addu(T6, T0, T1); a.Sll(T6, T6, 2); a.Sll(T2, T2, 3); a.Addu(T6, T6, T2); a.I(9, T6, T6, 28);
        a.Addu(S4, S3, T6);                                                // near vertices
        a.Sll(T3, T3, 2); a.Addu(S5, S4, T3);                              // first near colour table
        a.Sll(S6, T4, 2);                                                  // its size (the second follows)
        a.Addu(T6, S5, S6); a.Addu(T6, T6, S6);                            // near faces
        a.Move(S7, T5);
        a.Lw(T9, S3, 8);                                                   // the sector's corner (x<<16 | y)
        a.L("sh_face");
        a.Br(6, S7, 0, "sh_sector");
        // The high bit controls transparency, which glass and other scenery can use too.
        a.Lbu(T0, T6, 8); a.Li(T1, 0xFF); a.Beq(T0, T1, "sh_next");
        a.I(12, T0, T0, 0x7F);
        a.Addu(T1, S0, T0); a.Lbu(A1, T1, kinds); a.Beq(A1, Zero, "sh_next");
        for (int k = 0; k < 4; k++)
        {
            a.Lbu(T1, T6, 4 + k); a.Lbu(T2, T6, k);
            a.Sll(T2, T2, 2); a.Addu(T2, S4, T2); a.Lw(T2, T2, 0);
            Srl(T3, T2, 21); Srl(T4, T2, 10); a.I(12, T4, T4, 0x7FF);
            Srl(T5, T9, 16); a.I(12, T9, T8, 0xFFFF);
            a.Addu(T3, T3, T5); a.Addu(T4, T4, T8);
            string ordinary = a.Fresh(), phaseReady = a.Fresh();
            a.Li(T5, SwimLight); a.Bne(A1, T5, ordinary);
            // Same phase as LightPhase: three bits along each of two directions.
            a.Addu(T5, T3, T4); Srl(T5, T5, 7); a.I(12, T5, T5, 7);
            a.Sll(T4, T4, 1); a.Subu(T3, T3, T4); a.Sra(T3, T3, 8); a.I(12, T3, T3, 7);
            a.Sll(T3, T3, 3); Or(T3, T3, T5); a.J(phaseReady);
            a.L(ordinary);
            a.Addu(T3, T3, T4); Srl(T3, T3, 3); a.I(12, T3, T3, 63);
            a.L(phaseReady);
            // SwimLight is packed as kind zero, after the earlier check skipped unlisted materials.
            a.I(12, A1, T4, 3); a.Sll(T4, T4, 6); Or(T3, T3, T4);
            a.Sll(T1, T1, 2); a.Addu(T1, S5, T1);
            a.Jal("sh_add");
            a.Addu(T1, T1, S6);
            a.Jal("sh_add");
        }
        a.L("sh_next");
        a.I(9, T6, T6, 16); a.I(9, S7, S7, -1); a.J("sh_face");

        // Each frame: every kept colour, its own times its kind's wave.
        a.L("sh_run");
        a.Lw(T0, S0, frame); a.I(9, T0, T0, 1); a.Sw(T0, S0, frame);
        a.Lw(T1, S0, count); a.I(9, S0, T2, table);
        a.L("sh_loop");
        a.Br(6, T1, 0, "sh_done");
        a.Lw(T3, T2, 0); a.Lw(T4, T2, 4);
        Srl(T5, T4, 24); a.I(12, T5, T6, 63); Srl(T5, T5, 6);                    // t6 its place, t5 its kind
        a.Move(V1, Zero); a.Beq(T5, Zero, "sh_swim");
        a.Li(T8, 2); a.Bne(T5, T8, "sh_notlava");
        Srl(T8, T0, 1); a.Addu(T6, T6, T8); a.J("sh_wave");                        // lava: slowly
        a.L("sh_notlava");
        a.Li(T8, 3); a.Bne(T5, T8, "sh_water");
        a.Sll(T8, T6, 1); a.Addu(T6, T6, T8); a.Sll(T8, T0, 1); a.Addu(T6, T6, T8); a.J("sh_wave");   // ooze: scattered, quick
        a.L("sh_water");
        a.Addu(T6, T6, T0);
        a.L("sh_wave");
        a.I(12, T6, T6, 63);
        a.I(10, T6, T8, 32); a.Beq(T8, Zero, "sh_desc"); a.I(9, T6, T6, -16); a.J("sh_tri");
        a.L("sh_desc"); a.Li(T8, 48); a.Subu(T6, T8, T6);
        a.L("sh_tri");                                                             // t6: -16..16
        // Each channel's scale: 128 + the wave times its depth (water 2, 2, 2; lava 2, 1, 0; ooze 1, 2, 1).
        a.Sll(T8, T6, 1); a.I(9, T8, T8, 128); a.I(9, T6, T6, 128);               // t8: 128 + 2 x wave, t6: 128 + wave
        a.Move(A0, T8); a.Move(A2, T8); a.Move(A3, T8);
        a.Li(T7, 2); a.Bne(T5, T7, "sh_scale_ooze");
        a.Move(A2, T6); a.Li(A3, 128); a.J("sh_scaled");
        a.L("sh_scale_ooze");
        a.Li(T7, 3); a.Bne(T5, T7, "sh_scaled");
        a.Move(A0, T6); a.Move(A3, T6); a.J("sh_scaled");
        a.L("sh_swim");
        // The waves advance at different speeds in opposite directions. Only their brighter intersections add a pale crest.
        Srl(T8, T6, 3); a.Sll(T8, T8, 3); Srl(T9, T0, 1); a.Subu(T8, T8, T9);
        a.I(12, T6, T6, 7); a.Sll(T6, T6, 3); a.Addu(T6, T6, T0);
        foreach (int wave in new[] { T6, T8 })
        {
            a.I(12, wave, wave, 63); Srl(T9, wave, 5); a.Subu(T9, Zero, T9);
            a.R(wave, T9, wave, 0, 0x26); a.I(12, wave, wave, 31); a.I(9, wave, wave, -16);
        }
        a.Addu(V1, T6, T8); a.I(9, V1, V1, -6);
        a.Br(1, V1, 1, "sh_crest"); a.Move(V1, Zero);
        a.L("sh_crest");
        a.Sra(T8, T8, 1); a.Addu(T6, T6, T8); a.I(9, T6, T6, 128);
        a.Move(A0, T6); a.Move(A2, T6); a.Move(A3, T6);
        a.L("sh_scaled");
        a.Move(T7, Zero);
        for (int ch = 0; ch < 3; ch++)
        {
            string ok = a.Fresh();
            Srl(T8, T4, 8 * ch); a.I(12, T8, T8, 0xFF);
            Mult(T8, ch == 0 ? A0 : ch == 1 ? A2 : A3); Mflo(T8); Srl(T8, T8, 7);
            a.Sll(T9, V1, 2);
            if (ch == 2) a.Subu(T9, T9, V1);
            a.Addu(T8, T8, T9);
            a.I(10, T8, T9, 256); a.Bne(T9, Zero, ok); a.Li(T8, 255); a.L(ok);
            if (ch > 0) a.Sll(T8, T8, 8 * ch);
            Or(T7, T7, T8);
        }
        a.Sw(T7, T3, 0);
        a.I(9, T2, T2, 8); a.I(9, T1, T1, -1); a.J("sh_loop");
        a.L("sh_done");
        for (int r = 0; r < 8; r++) a.I(35, Sp, S0 + r, 4 * r);
        a.Lw(Ra, Sp, 0x20);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x28);

        // sh_add (t1 where a colour lies, t3 its place in the wave and kind): kept once, while there is room.
        a.L("sh_add");
        a.Lw(V0, S0, count); a.I(10, V0, V1, slots); a.Beq(V1, Zero, "sh_add_ret");
        a.I(9, S0, T0, table); a.Move(T2, V0);
        a.L("sh_dup");
        a.Beq(T2, Zero, "sh_new");
        a.Lw(T4, T0, 0); a.Beq(T4, T1, "sh_add_ret");
        a.I(9, T0, T0, 8); a.I(9, T2, T2, -1); a.J("sh_dup");
        a.L("sh_new");
        a.Sw(T1, T0, 0);
        a.Lw(T4, T1, 0); a.I(15, 0, T5, 0x00FF); a.I(13, T5, T5, 0xFFFF); a.And(T4, T4, T5);
        a.Sll(T5, T3, 24); Or(T4, T4, T5); a.Sw(T4, T0, 4);
        a.I(9, V0, V0, 1); a.Sw(V0, S0, count);
        a.L("sh_add_ret");
        a.Ret();
    }

    /// <summary>The swim controller a level carries (its update binding is the controller's entry, laid out as
    /// <see cref="ControllerCode"/> makes it): its mode and swim-floor words in memory; null when the level does not swim.</summary>
    public static (uint Mode, uint Floor)? InstalledController(byte[] exe, int levelId, byte[] overlay) =>
        Installed(exe, levelId, overlay) is { } c ? (c.Mode, c.Floor) : null;

    /// <summary><see cref="InstalledController"/>, and whether its late part hooks itself in at play (<see cref="RuntimeChain"/>).</summary>
    private static (uint Mode, uint Floor, bool Hooked, int ShimmerSlots, int PacketBytes)? Installed(byte[] exe, int levelId, byte[] overlay)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        if (!bindings.TryGetValue(UniversalExeBindings.UpdateGlobal, out var update)) return null;
        uint entry = NativeMobySaveMap.Behind(overlay, update.Value);
        if (entry < UniversalOverlay.Base || (entry & 3) != 0) return null;
        long at = entry - UniversalOverlay.Base;
        int profile = checked((int)at + ControllerLayoutAt);
        uint layout = profile + 8L <= overlay.Length ? BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(profile)) : 0;
        bool shoreFootprint = layout == ShoreFootprintLayoutMagic;
        bool cacheGlobals = shoreFootprint || layout == CachedGlobalsLayoutMagic;
        bool shoreContact = cacheGlobals || layout == ShoreContactLayoutMagic;
        bool pauseAudio = shoreContact || layout == PauseAudioLayoutMagic;
        bool handleInterruptions = pauseAudio || layout == InterruptionLayoutMagic;
        bool compactPackets = handleInterruptions || layout == CompactLayoutMagic;
        bool schedule = compactPackets || layout == ScheduledLayoutMagic;
        int packetBytes = compactPackets ? PrimAreaBytes : LegacyPrimAreaBytes;
        uint layoutOptions = schedule ? BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(profile + 4)) : MaxShimmer;
        bool filterCrossPress = (layoutOptions & CrossPressFilterFlag) != 0;
        bool trackDiveFloor = (layoutOptions & TrackDiveFloorFlag) != 0;
        bool swimView = (layoutOptions & SwimViewFlag) != 0, ownPose = (layoutOptions & OwnPoseFlag) != 0;
        int shimmerSlots = (int)(layoutOptions & ~(CrossPressFilterFlag | TrackDiveFloorFlag | SwimViewFlag | OwnPoseFlag));
        if (shimmerSlots is < 0 or > MaxShimmer) return null;
        var (probeA, _, _, _) = ControllerParts(entry, 0x80010000, 0, schedule, shimmerSlots: shimmerSlots,
            cacheGlobals: cacheGlobals, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
        var (probeB, _, _, _) = ControllerParts(entry, 0x80010004, 0, schedule, shimmerSlots: shimmerSlots,
            cacheGlobals: cacheGlobals, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
        int jump = -1;
        for (int i = 0; i < probeA.Length; i += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(probeA.AsSpan(i)) != BinaryPrimitives.ReadUInt32LittleEndian(probeB.AsSpan(i))) { jump = i; break; }
        if (jump < 0 || at + jump + 4 > overlay.Length || !overlay.AsSpan((int)at, jump).SequenceEqual(probeA.AsSpan(0, jump))) return null;
        uint word = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)at + jump));
        if (word >> 26 != 2) return null;
        uint levelUpdate = (entry & 0xF0000000) | ((word & 0x3FFFFFF) << 2);
        bool Same(byte[] laid, uint laidData)
        {
            if (at + laid.Length > overlay.Length) return false;
            int length = (int)(laidData - entry);
            var stored = overlay.AsSpan((int)at, length);
            var expected = laid.AsSpan(0, length);
            int change = stored.CommonPrefixLength(expected);
            if (change == length) return true;
            // A previous export can differ at the sound mode immediately before PlaySound.
            return (change & 3) == 0 && change + 8 <= length
                && BinaryPrimitives.ReadUInt32LittleEndian(stored[change..]) == UniversalMips.EncodeI(9, 0, 6, LegacySwimSoundMode)
                && BinaryPrimitives.ReadUInt32LittleEndian(expected[change..]) == UniversalMips.EncodeI(9, 0, 6, PreserveCueVolume)
                && BinaryPrimitives.ReadUInt32LittleEndian(expected[(change + 4)..]) == UniversalMips.EncodeJ(3, PlaySound)
                && stored[(change + 4)..].SequenceEqual(expected[(change + 4)..]);
        }
        if (cacheGlobals)
        {
            var (plain, _, state, _) = ControllerParts(entry, levelUpdate, 0, schedule: true, shimmerSlots: shimmerSlots,
                cacheGlobals: true, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
            if (Same(plain, state)) return (state + ModeOffset, state + FloorOffset, false, shimmerSlots, LegacyPrimAreaBytes);
        }
        if (schedule)
            return MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
                surfaceMotion: true, immediateSwimStart: true, depthBubbles: true, breathBubbles: true, cameraClearance: true,
                nativeDashAudio: true, surfaceButtonLatch: true);

        // Previously exported overlays still carry their original controller.
        var (physics, _, physicsData, _) = ControllerParts(entry, levelUpdate, 0);
        if (Same(physics, physicsData)) return (physicsData + ModeOffset, physicsData + FloorOffset, false, MaxShimmer, packetBytes);
        var (previousPhysics, _, previousPhysicsData, _) = ControllerParts(entry, levelUpdate, 0, surfaceBob: true,
            airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true, nativeDashAudio: true);
        if (Same(previousPhysics, previousPhysicsData)) return (previousPhysicsData + ModeOffset, previousPhysicsData + FloorOffset, false, MaxShimmer, packetBytes);
        return MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
            surfaceMotion: true, immediateSwimStart: true, depthBubbles: true, breathBubbles: true, cameraClearance: true,
            nativeDashAudio: true, surfaceButtonLatch: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
                surfaceMotion: true, immediateSwimStart: true, depthBubbles: true, breathBubbles: true, cameraClearance: true, nativeDashAudio: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
                surfaceMotion: true, immediateSwimStart: true, depthBubbles: true, breathBubbles: true, cameraClearance: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
                surfaceMotion: true, immediateSwimStart: true, depthBubbles: true, breathBubbles: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
                surfaceMotion: true, immediateSwimStart: true, depthBubbles: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true,
                surfaceMotion: true, immediateSwimStart: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true, surfaceMotion: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true, surfacePoseAtWaterline: true)
            ?? MatchLate(surfaceBob: true, airborneContact: true, matchSwimRelease: true)
            ?? Match(airborneContact: true) ?? Match(airborneContact: false);

        (uint Mode, uint Floor, bool Hooked, int ShimmerSlots, int PacketBytes)? Match(bool airborneContact)
        {
            var (code, _, data, _) = ControllerParts(entry, levelUpdate, 0, surfaceBob: true, airborneContact, matchSwimRelease: false);
            if (Same(code, data)) return (data + ModeOffset, data + FloorOffset, false, MaxShimmer, packetBytes);
            return MatchLate(surfaceBob: true, airborneContact) ?? MatchLate(surfaceBob: false, airborneContact);
        }

        (uint Mode, uint Floor, bool Hooked, int ShimmerSlots, int PacketBytes)? MatchLate(bool surfaceBob, bool airborneContact, bool matchSwimRelease = false,
            bool surfacePoseAtWaterline = false, bool surfaceMotion = false, bool immediateSwimStart = false, bool depthBubbles = false,
            bool breathBubbles = false, bool cameraClearance = false, bool nativeDashAudio = false, bool surfaceButtonLatch = false)
        {
            // Hooking its late part in at play (the world's levels; a place whose start-up is shared).
            var (hooked, _, hookedData, _) = ControllerParts(entry, levelUpdate, RuntimeChain, surfaceBob, airborneContact,
                matchSwimRelease, surfacePoseAtWaterline, surfaceMotion, immediateSwimStart, depthBubbles, breathBubbles, cameraClearance,
                nativeDashAudio, surfaceButtonLatch, schedule, shimmerSlots: shimmerSlots, compactPackets: compactPackets,
                handleInterruptions: handleInterruptions, pauseAudio: pauseAudio, shoreContact: shoreContact,
                cacheGlobals: cacheGlobals, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
            if (Same(hooked, hookedData)) return (hookedData + ModeOffset, hookedData + FloorOffset, true, shimmerSlots, packetBytes);
            // With the late part: its own jump on to the level's particle update.
            var (lateA, _, _, _) = ControllerParts(entry, levelUpdate, 0x80010000, surfaceBob, airborneContact, matchSwimRelease,
                surfacePoseAtWaterline, surfaceMotion, immediateSwimStart, depthBubbles, breathBubbles, cameraClearance,
                nativeDashAudio, surfaceButtonLatch, schedule, shimmerSlots: shimmerSlots, compactPackets: compactPackets,
                handleInterruptions: handleInterruptions, pauseAudio: pauseAudio, shoreContact: shoreContact,
                cacheGlobals: cacheGlobals, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
            var (lateB, _, _, _) = ControllerParts(entry, levelUpdate, 0x80010004, surfaceBob, airborneContact, matchSwimRelease,
                surfacePoseAtWaterline, surfaceMotion, immediateSwimStart, depthBubbles, breathBubbles, cameraClearance,
                nativeDashAudio, surfaceButtonLatch, schedule, shimmerSlots: shimmerSlots, compactPackets: compactPackets,
                handleInterruptions: handleInterruptions, pauseAudio: pauseAudio, shoreContact: shoreContact,
                cacheGlobals: cacheGlobals, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
            if (at + lateA.Length > overlay.Length) return null;
            int chain = -1;
            for (int i = 0; i < lateA.Length; i += 4)
                if (BinaryPrimitives.ReadUInt32LittleEndian(lateA.AsSpan(i)) != BinaryPrimitives.ReadUInt32LittleEndian(lateB.AsSpan(i))) { chain = i; break; }
            if (chain < 0) return null;
            uint chainWord = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)at + chain));
            if (chainWord >> 26 != 2) return null;
            uint next = (entry & 0xF0000000) | ((chainWord & 0x3FFFFFF) << 2);
            var (late, _, lateData, _) = ControllerParts(entry, levelUpdate, next, surfaceBob, airborneContact, matchSwimRelease,
                surfacePoseAtWaterline, surfaceMotion, immediateSwimStart, depthBubbles, breathBubbles, cameraClearance,
                nativeDashAudio, surfaceButtonLatch, schedule, shimmerSlots: shimmerSlots, compactPackets: compactPackets,
                handleInterruptions: handleInterruptions, pauseAudio: pauseAudio, shoreContact: shoreContact,
                cacheGlobals: cacheGlobals, shoreFootprint: shoreFootprint, filterCrossPress: filterCrossPress, trackDiveFloor: trackDiveFloor, swimView: swimView, ownPose: ownPose);
            if (!Same(late, lateData)) return null;
            return (lateData + ModeOffset, lateData + FloorOffset, false, shimmerSlots, packetBytes);
        }
    }

    /// <summary>Writes per-level sound descriptors into the installed swim controller.</summary>
    internal static byte[] ApplySounds(byte[] exe, int levelId, byte[] overlay, ReadOnlySpan<(int Descriptor, ushort Level)> cues)
    {
        if (InstalledController(exe, levelId, overlay) is not { } controller) return overlay;
        int count = (DiveDescriptorOffset - SplashDescriptorOffset) / 4 + 1;
        if (cues.Length != count)
            throw new ArgumentException("The base swim cues need descriptors and mix levels.", nameof(cues));
        byte[] updated = (byte[])overlay.Clone();
        int data = checked((int)(controller.Mode - UniversalOverlay.Base));
        // Use the same fixed-pitch waterline cue for entry and resurfacing, including on older controllers.
        updated.AsSpan(data + WaterReentryDescriptorOffset, 4).Clear();
        updated.AsSpan(data + SplashPitchOffset, 4).Clear();
        int start = data + SplashDescriptorOffset;
        for (int i = 0; i < cues.Length; i++)
        {
            var (descriptor, level) = cues[i];
            int offset = start + 4 * i;
            BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(offset), checked((ushort)(descriptor + 1)));
            BinaryPrimitives.WriteUInt16LittleEndian(updated.AsSpan(offset + 2), level);
        }
        return updated;
    }

    /// <summary>Sets the playback cadence for decimated animation streams without changing the game's overlay code.</summary>
    internal static byte[]? ApplyAnimationPlan(byte[] exe, int levelId, byte[] overlay, NativeSwimAnimations.Plan plan)
    {
        if (Installed(exe, levelId, overlay) is not { } controller) return null;
        int data = checked((int)(controller.Mode - UniversalOverlay.Base));
        int timing = data + FramePacketsAt(controller.ShimmerSlots) + 2 * controller.PacketBytes;
        // The renderer has two timing slots. Either reduced stream uses the
        // second slot and the same dash loop index, including on older controllers.
        if (plan == NativeSwimAnimations.Plan.Full)
        {
            if (overlay[data + AnimationPlanOffset] == 0) return overlay;
            byte[] full = (byte[])overlay.Clone();
            full[data + AnimationPlanOffset] = 0;
            return full;
        }
        byte[] fullTicks = NativeSwimAnimations.PlaybackTicks(NativeSwimAnimations.Plan.Full);
        if (timing + 2 * fullTicks.Length > overlay.Length ||
            !overlay.AsSpan(timing, fullTicks.Length).SequenceEqual(fullTicks)) return null;
        byte[] updated = (byte[])overlay.Clone();
        updated[data + AnimationPlanOffset] = 1;
        NativeSwimAnimations.PlaybackTicks(plan).CopyTo(updated, timing + fullTicks.Length);
        return updated;
    }

    /// <summary>Whether the level's swim controller has its late part in play (the level's particle update binding points into the
    /// controller, between its entry and its data): only then are Spyro 2's swims (<see cref="NativeSwimAnimations"/>) played.</summary>
    public static bool PlaysLate(byte[] exe, int levelId, byte[] overlay)
    {
        if (Installed(exe, levelId, overlay) is not { } c) return false;
        if (c.Hooked) return true;
        var bindings = UniversalExeBindings.Read(exe, levelId);
        if (!bindings.TryGetValue(ParticleUpdateGlobal, out var particle) || !bindings.TryGetValue(UniversalExeBindings.UpdateGlobal, out var update)) return false;
        uint entry = NativeMobySaveMap.Behind(overlay, update.Value);
        return particle.Value > entry && particle.Value < c.Mode;
    }

    /// <summary>Adds swimming to a level of the game Create BIN makes: the controller goes after the level's own code (at
    /// its copy buffer, which moves past it), and the level's update binding in <paramref name="exe"/> points at the
    /// controller's entry, which goes on to the level's own update. A level whose update carries the sign marker keeps it
    /// (the sign hook finds it 12 bytes before the update). Refuses, in the owner's words, a level that would no longer fit
    /// the PlayStation's memory (or the 8 MB layout, in that mode).</summary>
    public static NativeSwimmingInstall Install(byte[] exe, int levelId, byte[] overlay, byte[] levelData, string levelName, bool late = false,
        byte[]? kinds = null, bool hooked = false) => Install(exe, levelId, overlay, levelData, levelName, late, kinds, hooked, liquidsOnly: false);

    /// <summary>The liquids' light alone (<see cref="LiquidLightParts"/>) added to a random level that doesn't swim (<see cref="LiquidsMove"/>),
    /// as <see cref="Install(byte[], int, byte[], byte[], string, bool, byte[], bool)"/> adds swimming; <paramref name="hooked"/>: the
    /// world's levels (<see cref="RuntimeChain"/>). Null when the level's particle update can't be bound (nothing moves; noted by the
    /// caller).</summary>
    public static NativeSwimmingInstall? InstallLiquidLight(byte[] exe, int levelId, byte[] overlay, byte[] levelData, string levelName, byte[] kinds,
        bool hooked = false)
    {
        try { return Install(exe, levelId, overlay, levelData, levelName, late: true, kinds, hooked, liquidsOnly: true); }
        catch (NoParticleBinding) { return null; }
    }

    private sealed class NoParticleBinding : Exception;

    private static NativeSwimmingInstall Install(byte[] exe, int levelId, byte[] overlay, byte[] levelData, string levelName, bool late,
        byte[]? kinds, bool hooked, bool liquidsOnly)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        var ov = new UniversalOverlay(overlay, bindings);
        // His pitch and bob need the level's particle update (called after the game moves him) chained to the late part; a level
        // whose binding can't change for it alone (a short place's shared start-up) swims without them. The world's levels hook it in
        // at play (their window keeps no particle update of their own).
        var particle = late && !hooked && bindings.TryGetValue(ParticleUpdateGlobal, out var p) && p.LuiAddress != 0 && p.AddiuAddress != 0 &&
            !NativeClearedRetailBinding.InSharedTail(exe, p.LuiAddress) && !NativeClearedRetailBinding.InSharedTail(exe, p.AddiuAddress) &&
            p.Value >= UniversalOverlay.Base ? p : null;
        // A place whose start-up is shared with others (its binding can't change for it alone) hooks it in at play too: its start-up
        // still sets the level's own particle update as it loads, so the hook ends with the level.
        bool shared = late && !hooked && particle == null && bindings.TryGetValue(ParticleUpdateGlobal, out var own) && own.Value >= UniversalOverlay.Base;
        uint particleUpdate = (hooked || shared) && late ? RuntimeChain : particle?.Value ?? 0;
        if (liquidsOnly && particleUpdate == 0) throw new NoParticleBinding();
        int shimmerSlots = !liquidsOnly && particleUpdate != 0 ? SwimShimmerSlots(levelData, kinds) : MaxShimmer;
        var (bytes, entry, bound, newCopy, codeBytes, lateAt, dataAt) = LayAll(overlay, ov.Update, ov.CopyBuffer, levelName, particleUpdate,
            liquidsOnly ? LiquidLightParts : (start, update, particles) =>
                ControllerParts(start, update, particles, schedule: true, shimmerSlots: shimmerSlots, cacheGlobals: true));
        if (kinds != null && particleUpdate != 0)
            kinds.AsSpan(0, Math.Min(kinds.Length, Materials)).CopyTo(bytes.AsSpan(checked((int)(dataAt - UniversalOverlay.Base)) +
                (liquidsOnly ? LiquidKindsOffset : ShimmerKindsAt(DataBytes, shimmerSlots))));
        var data = new UniversalLevelData(levelData);
        if (!GameRam.Fits(data, newCopy))
            throw new InvalidDataException(liquidsOnly
                ? $"{levelName} has no room for its liquids' moving light: its code needs {codeBytes:N0} bytes and the level would then be " +
                  $"{GameRam.Shortfall(data, newCopy):N0} bytes over the {(GameRam.Extended ? "8 MB layout's" : "PlayStation's")} memory. Take some objects out of the level."
                : $"{levelName} has no room for swimming: its code needs {codeBytes:N0} bytes and the level would then be " +
                  $"{GameRam.Shortfall(data, newCopy):N0} bytes over the {(GameRam.Extended ? "8 MB layout's" : "PlayStation's")} memory. " +
                  "Take some objects out of the level, or drain its water.");
        if (!liquidsOnly && particleUpdate != 0)
        {
            NativeSwimSurfaceMotion.PatchExe(exe);
            NativeSwimBubbleDepth.PatchExe(exe);
            NativeSwimPauseAudio.PatchExe(exe);
            NativeIdlePoses.PatchExe(exe);
        }
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.UpdateGlobal], bound);
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.CopyBufferGlobal], newCopy);
        if (particle != null) UniversalExeBindings.Patch(exe, particle, lateAt);
        long left = -GameRam.Shortfall(data, newCopy);
        return new(bytes, entry, newCopy, codeBytes, left) { Update = bound, Late = particleUpdate != 0 ? lateAt : 0 };
    }

    /// <summary>The level's code with the controller after it (<see cref="Install"/> without the memory check and the
    /// executable): the new overlay, the controller's entry, what the update binding is to point at, the new copy buffer and
    /// the controller's size. The update keeps what the game finds through it: the sign marker 12 bytes before it, and the
    /// save map's head at it (a level whose rows are saved through a map, <see cref="NativeMobySaveMap.Head"/>: without it
    /// the level's collected bits land on their physical rows and the inventory's orb/egg column counts none of them).</summary>
    public static (byte[] Overlay, uint Entry, uint Update, uint CopyBuffer, int CodeBytes) Lay(byte[] overlay, uint update, uint copy, string levelName)
    {
        var (bytes, entry, bound, newCopy, codeBytes, _) = LayParts(overlay, update, copy, levelName, 0);
        return (bytes, entry, bound, newCopy, codeBytes);
    }

    /// <summary><see cref="Lay"/> with the controller's late part going on to <paramref name="particleUpdate"/> (0: none) and its
    /// address.</summary>
    public static (byte[] Overlay, uint Entry, uint Update, uint CopyBuffer, int CodeBytes, uint Late) LayParts(byte[] overlay, uint update, uint copy,
        string levelName, uint particleUpdate)
    {
        var (bytes, entry, bound, newCopy, codeBytes, late, _) = LayAll(overlay, update, copy, levelName, particleUpdate, ControllerParts);
        return (bytes, entry, bound, newCopy, codeBytes, late);
    }

    private static (byte[] Overlay, uint Entry, uint Update, uint CopyBuffer, int CodeBytes, uint Late, uint Data) LayAll(byte[] overlay, uint update, uint copy,
        string levelName, uint particleUpdate, Func<uint, uint, uint, (byte[] Code, uint Entry, uint Data, uint Late)> parts)
    {
        if (update < UniversalOverlay.Base || update >= copy || copy - UniversalOverlay.Base > overlay.Length)
            throw new InvalidDataException($"{levelName}'s own code is not laid out as Create BIN makes it, so swimming can't be added.");
        int oldUpdate = checked((int)(update - UniversalOverlay.Base));
        bool signs = oldUpdate >= 12 && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(oldUpdate - 12)) == UniversalSpecialBehaviors.SignHookMarker;
        uint? leaf = NativeMobySaveMap.Leaf(overlay, update);
        uint prefix = (copy + 7) & ~7u, start = signs ? prefix + 12 : prefix, at = leaf == null ? start : start + NativeMobySaveMap.HeadBytes;
        var (code, entry, dataAt, late) = parts(at, update, particleUpdate);
        uint newCopy = (uint)((at + code.Length + 15) & ~15);
        byte[] bytes = new byte[UniversalLevelData.Align(checked((int)(newCopy - UniversalOverlay.Base)), 0x800)];
        overlay.AsSpan(0, checked((int)(copy - UniversalOverlay.Base))).CopyTo(bytes);
        if (signs) overlay.AsSpan(oldUpdate - 12, 12).CopyTo(bytes.AsSpan(checked((int)(prefix - UniversalOverlay.Base))));
        code.CopyTo(bytes, checked((int)(at - UniversalOverlay.Base)));
        if (leaf is { } mapLeaf) NativeMobySaveMap.Head(start, entry, mapLeaf).CopyTo(bytes, checked((int)(start - UniversalOverlay.Base)));
        return (bytes, entry, leaf == null ? entry : start, newCopy, code.Length, late, dataAt);
    }
}
