using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>What <see cref="NativeSwimming.Install"/> did to one level: the level's new overlay, the bytes the swimming
/// code takes, and the memory left.</summary>
public sealed record NativeSwimmingInstall(byte[] Overlay, uint Controller, uint CopyBuffer, int CodeBytes, long BytesLeft);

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
/// <item>A controller (<see cref="ControllerCode"/>, under 1 KB) goes after the level's own code and runs in the level
/// update, before the player update, every frame of play (<see cref="Install"/>). On the swim floor: Spyro 2's surface
/// swimming speed, no charge, no flame; ✕ jumps out (as in Spyro 2); □ dives where the water is deep enough (as in Spyro 2,
/// whose Moneybags lesson is not needed here). Under water Spyro is in the glide (states 15/23: the game's own glide
/// physics move him along his facing with the level's collision, ←→ turn him, and its resident animations show): ✕ swims,
/// □ swims fast, neither lets him slow to a stop, ↑ takes him deeper, ↓ up; reaching the surface puts him back on the swim
/// floor. The camera is carried across the swim floor with him (it collides with it as with any floor).</item>
/// </list>
/// The executable changes only in the level's own two callback bindings, so a game without such a level is byte for byte
/// the game without this feature. Not done: Spyro 2's swimming animations (Spyro the Dragon's player animations are a
/// different format and model; he shows his own walk and glide), the underwater tint and bubbles, and splash sounds.</summary>
public static class NativeSwimming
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
    /// <summary>Under water (the flight's glide physics adds 128 a step): ✕ swims at Spyro 2's 3,584, □ at its 7,168.</summary>
    public const int DiveSpeed = 3584 - 128, DashSpeed = 7168 - 128;
    /// <summary>The glide physics' vertical speed (0x80078B6C, 1/32 world unit a step of two frames) loses this a step:
    /// the controller adds it back so Spyro stays at his depth, and adds or takes <see cref="DiveVertical"/> for ↓ or ↑.</summary>
    public const int FlightFall = 128, DiveVertical = 1600;
    /// <summary>↓ under water raises Spyro this much a frame (world units).</summary>
    public const int RiseStep = 24;
    /// <summary>The camera collides with the swim floor like any floor, so on a dive and on surfacing it is put this far
    /// above Spyro, on his side of it (0x80076DF8 is its position); it follows him from there.</summary>
    public const int CameraAbove = 200;
    /// <summary>A dive starts this far under the swim floor, only where the bottom is at least <see cref="DiveMinDepth"/>
    /// under it (looked for down to <see cref="DeepSearch"/>; no bottom found: no dive, so Spyro never dives out of the level).</summary>
    public const int DiveStart = 400, DiveMinDepth = 800, DeepSearch = 0x2000;
    /// <summary>Under water, Spyro comes up onto the swim floor once his position is this close under it.</summary>
    public const int SurfaceReach = 240;
    /// <summary>Spyro counts as on the swim floor while his position is less than this above it (he stands 352 above).</summary>
    public const int OnFloorHeight = 0x200;
    /// <summary>The button that dives (pressed this frame, 0x80077378): Spyro 2's own (<see cref="Spyro2DiveButtonName"/>).</summary>
    public const int DiveButton = 0x80;
    public const string Spyro2DiveButtonName = "Square";
    private const int ButtonSquare = 0x80, ButtonCross = 0x40, ButtonCircle = 0x20, ButtonTriangle = 0x10, ButtonUp = 0x1000, ButtonDown = 0x4000;

    // ---- USA game addresses ----
    internal const uint GameState = 0x800757D8, SpyroZ = 0x80078A60, MovementState = 0x80078AD0, FloorZ = 0x80078AF8,
        FloorFlag = 0x80075718, SpecialTable = 0x800785B8, Speed = 0x80078B70, VerticalSpeed = 0x80078B48,
        Pressed = 0x80077378, Held = 0x80077380, SetState = 0x8003EA68, FlightVertical = 0x80078B6C,
        SpyroX = 0x80078A58, FloorSearch = 0x8004D5EC, GlideAirTime = 0x80078B80, StateTimer = 0x80078AD8, CameraZ = 0x80076DF8 + 8;
    /// <summary>Movement states: 6 falling, 29-31 losing a life; 15 the glide and 23 its slow part (both run the glide
    /// physics, 0x80045230, as the flight states 32-34 do, and show the resident airborne clips 16 and 24); in the air 5, 6,
    /// 15, 16, 23.</summary>
    internal const int StandState = 0, GlideState = 15, SlowGlideState = 23, FirstDyingState = 29;
    /// <summary>Spyro's position above the floor he stands on (world units).</summary>
    internal const int StandHeight = 352;
    private static readonly int[] AirStates = [5, 6, 15, 16, 23];
    /// <summary>The swim-water record's native type (the executable ignores it).</summary>
    public const int SwimRecordType = 3;

    // Controller data (in the overlay, after the code; zero when the level loads): mode, swim floor height, the last place
    // under water (x, y).
    internal const int ModeOffset = 0, FloorOffset = 4, LastXOffset = 8, DataBytes = 16;
    internal const int ModeDry = 0, ModeSurface = 1, ModeDive = 2;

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

    /// <summary>Whether Create BIN gives this level swimming: it was made for a game where Spyro swims and has water to swim in.</summary>
    public static bool Applies(SceneDocument doc) => MadeForSwimming(doc.SourceGame) && HasSwimWater(doc);

    /// <summary>Why this level cannot swim in the game Create BIN makes, in the owner's words (null: it can, or it has no
    /// swimming).</summary>
    public static string? WhyNot(SceneDocument doc, LevelDefinition? target = null)
    {
        if (!Applies(doc)) return null;
        if (doc.TargetBinding == null && doc.WorldLevelId is not (>= 70 and <= 74))
            return $"{doc.Name} was made for {doc.SourceGame}, where Spyro swims, but swimming works only in a level that takes a Spyro the Dragon level's place; the new level slot cannot have it.";
        int id = target?.LevelId ?? doc.TargetBinding?.LevelId ?? doc.WorldLevelId ?? 0;
        if (id is >= 10 and <= 64 && id % 10 == 5)
            return $"{doc.Name} was made for {doc.SourceGame}, where Spyro swims, but it replaces a flight level, where Spyro flies all the time. Give it a ground level's place.";
        return null;
    }

    /// <summary>The scene Create BIN compiles. In a level made for swimming (<see cref="Applies"/>) every swim-water face is
    /// drawn only and gets a swim floor <see cref="SwimDepth"/> under it (steep water: drawn only; untextured water keeps its
    /// own collision as the swim floor); swim-water collision faces go down by the same depth. Anywhere else swim water is
    /// <see cref="AuthoredSurfaceKind.Water"/>, which costs a life. A scene without swim water is returned as it is.</summary>
    public static SceneDocument Prepare(SceneDocument doc)
    {
        if (!HasSwimWater(doc)) return doc;
        var swim = AuthoredSurfaceKind.SwimWater;
        if (!MadeForSwimming(doc.SourceGame))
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
        return doc with { Surfaces = surfaces, CollisionFaces = floors.Count > 0 ? floors : null };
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
    private const int Zero = 0, At = 1, V0 = 2, A0 = 4, T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13, T6 = 14, S0 = 16, S1 = 17,
        S2 = 18, Sp = 29, Ra = 31;

    private sealed class Asm
    {
        public readonly UniversalAsmPart Part = new();
        public void I(int op, int rs, int rt, int imm) => Part.Emit(UniversalMips.EncodeI(op, rs, rt, imm));
        public void R(int rs, int rt, int rd, int sh, int fn) => Part.Emit(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | ((uint)sh << 6) | (uint)fn);
        public void L(string name) => Part.Label(name);
        public void Nop() => Part.Emit(0);
        public void Li(int r, int v)
        {
            if (v is >= short.MinValue and <= short.MaxValue) I(9, Zero, r, v);
            else { I(15, 0, r, (int)((uint)v >> 16)); I(13, r, r, v & 0xFFFF); }
        }
        public void La(int r, uint address) { I(15, 0, r, UniversalMips.Hi(address)); I(9, r, r, UniversalMips.Lo(address)); }
        public void Lw(int rt, int rs, int off) { I(35, rs, rt, off); Nop(); }
        public void Lbu(int rt, int rs, int off) { I(36, rs, rt, off); Nop(); }
        /// <summary>lw from an absolute address (through at).</summary>
        public void LwAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(35, At, rt, UniversalMips.Lo(address)); Nop(); }
        public void SwAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(43, At, rt, UniversalMips.Lo(address)); }
        public void Sw(int rt, int rs, int off) => I(43, rs, rt, off);
        public void Br(int op, int rs, int rt, string label) { Part.Emit(UniversalMips.EncodeI(op, rs, rt, 0), new(UniversalFixKind.BranchLabel, Label: label)); Nop(); }
        public void Beq(int rs, int rt, string l) => Br(4, rs, rt, l);
        public void Bne(int rs, int rt, string l) => Br(5, rs, rt, l);
        public void J(string label) { Part.Emit(UniversalMips.EncodeJ(2, 0), new(UniversalFixKind.JumpLabel, Label: label)); Nop(); }
        public void Jal(string label) { Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label)); Nop(); }
        public void Call(uint target, int a0) { Part.Emit(UniversalMips.EncodeJ(3, target)); Li(A0, a0); }
        public void Slt(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x2A);
        public void Subu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x23);
        public void Addu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x21);
        public void And(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x24);
        public void Sll(int rd, int rt, int sh) => R(0, rt, rd, sh, 0);
        public void Ret() { Part.Emit(UniversalMips.JrRa); Nop(); }
    }

    /// <summary>The controller and its data, placed at <paramref name="at"/>: an entry that runs the controller and then
    /// jumps on to the level's own update <paramref name="levelUpdate"/> (the level's arguments kept), the controller, and
    /// <see cref="DataBytes"/> of data. Returns the code and the entry's and data's addresses.</summary>
    public static (byte[] Code, uint Entry, uint Data) ControllerCode(uint at, uint levelUpdate)
    {
        var a = new Asm();
        // Entry: keep the level update's arguments, run the controller, go on to the level's update.
        a.L("entry");
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x24); a.Sw(A0, Sp, 0x10); a.Sw(A0 + 1, Sp, 0x14); a.Sw(A0 + 2, Sp, 0x18); a.Sw(A0 + 3, Sp, 0x1C);
        a.Jal("swim");
        a.Lw(Ra, Sp, 0x24); a.I(35, Sp, A0, 0x10); a.I(35, Sp, A0 + 1, 0x14); a.I(35, Sp, A0 + 2, 0x18); a.I(35, Sp, A0 + 3, 0x1C);
        a.Part.Emit(UniversalMips.EncodeJ(2, levelUpdate)); a.I(9, Sp, Sp, 0x28);

        // The controller (s0 the data, s1 the movement state, s2 Spyro's height).
        a.L("swim");
        a.I(9, Sp, Sp, -0x30); a.Sw(Ra, Sp, 0x1C); a.Sw(S0, Sp, 0x10); a.Sw(S1, Sp, 0x14); a.Sw(S2, Sp, 0x18);
        a.Part.Emit(UniversalMips.EncodeI(15, 0, S0, 0), new(UniversalFixKind.LabelAddrHi, Label: "data"));
        a.Part.Emit(UniversalMips.EncodeI(9, S0, S0, 0), new(UniversalFixKind.LabelAddrLo, Label: "data"));
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "done");                 // play only
        a.LwAbs(S1, MovementState);
        a.LwAbs(S2, SpyroZ);
        a.Lw(T0, S0, ModeOffset); a.Li(T1, ModeDive); a.Bne(T0, T1, "notdive");

        // Diving.
        a.I(9, S1, T0, -FirstDyingState); a.I(11, T0, T0, 3); a.Bne(T0, Zero, "done");     // losing a life: leave him be
        // Still under the water? The swim floor must be right above him (the game's floor search from just over it finds
        // it); where it is not (under the shore, or out of the water's reach), he goes back to where he was last frame:
        // the water's edges are walls for a swimmer, as in Spyro 2.
        a.LwAbs(T0, SpyroX); a.Sw(T0, Sp, 0x20); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, Sp, 0x24);
        a.Lw(T3, S0, FloorOffset); a.I(9, T3, T0, 64); a.Sw(T0, Sp, 0x28);
        a.I(9, Sp, A0, 0x20); a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch)); a.Li(A0 + 1, 128);
        a.Lw(T3, S0, FloorOffset); a.Subu(T4, V0, T3); a.I(9, T4, T4, 8); a.I(11, T4, T4, 17); a.Beq(T4, Zero, "outside");
        a.LwAbs(T0, FloorFlag); a.I(12, T0, T0, 0x3F); a.Li(T1, 0x3F); a.Beq(T0, T1, "outside");
        a.LwAbs(T1, SpecialTable); a.Sll(T0, T0, 2); a.Addu(T1, T1, T0); a.Lw(T1, T1, 0); a.Lbu(T1, T1, 0);
        a.Li(T2, SwimRecordType); a.Bne(T1, T2, "outside");
        a.LwAbs(T0, SpyroX); a.Sw(T0, S0, LastXOffset); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, S0, LastXOffset + 4);
        a.J("inside");
        a.L("outside");
        a.Lw(T0, S0, LastXOffset); a.SwAbs(T0, SpyroX); a.Lw(T0, S0, LastXOffset + 4); a.SwAbs(T0, SpyroX + 4);
        a.SwAbs(Zero, Speed);
        a.L("inside");
        a.Lw(T2, S0, FloorOffset);
        a.I(9, T2, T3, -SurfaceReach); a.Slt(T4, S2, T3);                 // t4: still under water
        a.Li(T0, GlideState); a.Beq(S1, T0, "flying");
        a.Li(T0, SlowGlideState); a.Beq(S1, T0, "flying");
        a.Beq(T4, Zero, "notunder");                                                               // not under water any more (a new start)
        // Knocked out of the glide under water (a wall, the bottom, a hurt): back into it, and the swim goes on this frame
        // (a fall would otherwise pull him down for a frame each time).
        a.Call(SetState, GlideState);
        a.J("under");
        a.L("notunder");
        // Out of the glide and not under water: just under the swim floor he is coming up (surface him); above it, a new
        // start (a life lost, a respawn on the shore): he is no longer diving.
        a.I(9, T2, T3, SurfaceReach); a.Slt(T3, S2, T3); a.Beq(T3, Zero, "out");
        a.J("surface");
        a.L("flying");
        a.Bne(T4, Zero, "under");
        a.L("surface");
        // Up at the surface: standing on the swim floor (a fall from just above it can throw him up at the shore).
        a.I(9, T2, T3, StandHeight); a.SwAbs(T3, SpyroZ);
        a.I(9, T3, T3, CameraAbove); a.SwAbs(T3, CameraZ);                 // the camera comes up with him
        a.SwAbs(Zero, VerticalSpeed); a.SwAbs(Zero, VerticalSpeed + 0xC); a.SwAbs(Zero, VerticalSpeed + 0x24);
        a.Call(SetState, StandState);
        a.L("out");
        a.Li(T0, ModeSurface); a.Sw(T0, S0, ModeOffset);
        a.J("done");
        a.L("under");
        // The flight's own steering turns him (left/right); its glide physics moves him forward along his facing, with
        // the level's collision. The controller sets how fast (✕ swims, □ swims fast, neither: he slows to a stop) and
        // up or down (the vertical speed the glide physics adds, 0x80078B6C, less its fall per step): ↑ deeper, ↓ up.
        a.LwAbs(T5, Pressed); a.LwAbs(T6, Held);
        a.LwAbs(T0, Speed);
        a.I(12, T6, T1, ButtonCross); a.Li(T2, DiveSpeed); a.Bne(T1, Zero, "cap");
        a.I(12, T6, T1, ButtonSquare); a.Li(T2, DashSpeed); a.Bne(T1, Zero, "cap");
        a.R(0, T0, T2, 3, 3); a.Subu(T2, T0, T2);                         // neither: 7/8 of the speed
        a.L("cap");
        a.Slt(T1, T2, T0); a.Beq(T1, Zero, "fast");
        a.SwAbs(T2, Speed);
        a.L("fast");
        // Deeper: the glide physics' own descent (it stops at the bottom). Up: Spyro is raised a step (the glide falls
        // out of itself when its vertical speed points up); the surface check above catches him at the top.
        a.Li(T0, FlightFall);
        a.I(12, T6, T1, ButtonUp); a.Beq(T1, Zero, "noup");
        a.Li(T0, FlightFall - DiveVertical);
        a.L("noup");
        a.SwAbs(T0, FlightVertical);
        a.I(12, T6, T1, ButtonDown); a.Beq(T1, Zero, "nodown");
        a.I(9, S2, T0, RiseStep); a.SwAbs(T0, SpyroZ);
        a.L("nodown");
        // The glide's own moves out of it (□ held: its charge; △ after its first frames: the drop) wait for these to grow.
        a.SwAbs(Zero, GlideAirTime); a.SwAbs(Zero, StateTimer);
        // The flight's own buttons (✕ flaps up, □ and △ leave the flight, ↑↓ brake) are the swim's.
        a.Li(T1, ~(ButtonSquare | ButtonCircle | ButtonCross | ButtonTriangle | ButtonUp | ButtonDown)); a.And(T5, T5, T1); a.And(T6, T6, T1);
        a.SwAbs(T5, Pressed); a.SwAbs(T6, Held);
        a.J("done");

        // Not diving: on the swim floor? (the floor under him has the swim-water record and he stands on it, not in the air)
        a.L("notdive");
        a.LwAbs(T0, FloorFlag); a.I(12, T0, T0, 0x3F); a.Li(T1, 0x3F); a.Beq(T0, T1, "dry");
        a.LwAbs(T1, SpecialTable); a.Sll(T0, T0, 2); a.Addu(T1, T1, T0); a.Lw(T1, T1, 0); a.Lbu(T1, T1, 0);
        a.Li(T2, SwimRecordType); a.Bne(T1, T2, "dry");
        a.LwAbs(T3, FloorZ); a.Subu(T4, S2, T3); a.I(10, T4, T4, OnFloorHeight); a.Beq(T4, Zero, "dry");
        foreach (int air in AirStates) { a.Li(T0, air); a.Beq(S1, T0, "done"); }
        a.Sw(T3, S0, FloorOffset);
        a.Li(T0, ModeSurface); a.Sw(T0, S0, ModeOffset);
        // Swimming speed.
        a.LwAbs(T0, Speed); a.Li(T1, SwimSpeed); a.Slt(T2, T1, T0); a.Beq(T2, Zero, "slow");
        a.SwAbs(T1, Speed);
        a.L("slow");
        // No charge, no flame; the dive button dives.
        a.LwAbs(T5, Pressed); a.LwAbs(T6, Held);
        a.I(12, T5, T0, DiveButton);
        a.Li(T1, ~(ButtonSquare | ButtonCircle | DiveButton)); a.And(T5, T5, T1); a.And(T6, T6, T1);
        a.SwAbs(T5, Pressed); a.SwAbs(T6, Held);
        a.Beq(T0, Zero, "done");
        // Only where the water is deep enough (as in Spyro 2): the first floor under the swim floor is found with the
        // game's own floor search (0x8004D5EC: a0 a point, a1 how far down; v0 the floor's height, 0 none).
        a.LwAbs(T0, SpyroX); a.Sw(T0, Sp, 0x20); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, Sp, 0x24);
        a.Lw(T3, S0, FloorOffset); a.I(9, T3, T0, -32); a.Sw(T0, Sp, 0x28);
        a.I(9, Sp, A0, 0x20); a.Part.Emit(UniversalMips.EncodeJ(3, FloorSearch)); a.Li(A0 + 1, DeepSearch);
        a.Beq(V0, Zero, "done");
        a.Lw(T3, S0, FloorOffset); a.Subu(T4, T3, V0); a.I(10, T4, T4, DiveMinDepth); a.Bne(T4, Zero, "done");
        a.Li(T0, ModeDive); a.Sw(T0, S0, ModeOffset);
        a.LwAbs(T0, SpyroX); a.Sw(T0, S0, LastXOffset); a.LwAbs(T0, SpyroX + 4); a.Sw(T0, S0, LastXOffset + 4);
        a.Lw(T3, S0, FloorOffset); a.I(9, T3, T3, -DiveStart); a.SwAbs(T3, SpyroZ);
        a.I(9, T3, T3, CameraAbove); a.SwAbs(T3, CameraZ);                 // and the camera with him (it never crosses the swim floor)
        a.Call(SetState, GlideState);
        a.J("done");
        a.L("dry");
        a.Sw(Zero, S0, ModeOffset);
        a.L("done");
        a.Lw(Ra, Sp, 0x1C); a.I(35, Sp, S0, 0x10); a.I(35, Sp, S1, 0x14); a.I(35, Sp, S2, 0x18);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x30);

        a.L("data");
        for (int i = 0; i < DataBytes / 4; i++) a.Part.Emit(0);
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([a.Part], at);
        return (code, labels["entry"], labels["data"]);
    }

    /// <summary>The swim controller a level carries (its update binding is the controller's entry, laid out as
    /// <see cref="ControllerCode"/> makes it): its mode and swim-floor words in memory; null when the level does not swim.</summary>
    public static (uint Mode, uint Floor)? InstalledController(byte[] exe, int levelId, byte[] overlay)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        if (!bindings.TryGetValue(UniversalExeBindings.UpdateGlobal, out var update)) return null;
        uint entry = update.Value;
        if (entry < UniversalOverlay.Base || (entry & 3) != 0) return null;
        var (probeA, _, _) = ControllerCode(entry, 0x80010000);
        var (probeB, _, _) = ControllerCode(entry, 0x80010004);
        long at = entry - UniversalOverlay.Base;
        if (at + probeA.Length > overlay.Length) return null;
        int jump = -1;
        for (int i = 0; i < probeA.Length; i += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(probeA.AsSpan(i)) != BinaryPrimitives.ReadUInt32LittleEndian(probeB.AsSpan(i))) { jump = i; break; }
        if (jump < 0) return null;
        uint word = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)at + jump));
        if (word >> 26 != 2) return null;
        uint levelUpdate = (entry & 0xF0000000) | ((word & 0x3FFFFFF) << 2);
        var (code, _, data) = ControllerCode(entry, levelUpdate);
        if (!overlay.AsSpan((int)at, code.Length).SequenceEqual(code)) return null;
        return (data + ModeOffset, data + FloorOffset);
    }

    /// <summary>Adds swimming to a level of the game Create BIN makes: the controller goes after the level's own code (at
    /// its copy buffer, which moves past it), and the level's update binding in <paramref name="exe"/> points at the
    /// controller's entry, which goes on to the level's own update. A level whose update carries the sign marker keeps it
    /// (the sign hook finds it 12 bytes before the update). Refuses, in the owner's words, a level that would no longer fit
    /// the PlayStation's memory (or the 8 MB layout, in that mode).</summary>
    public static NativeSwimmingInstall Install(byte[] exe, int levelId, byte[] overlay, byte[] levelData, string levelName)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        var ov = new UniversalOverlay(overlay, bindings);
        uint copy = ov.CopyBuffer, update = ov.Update;
        if (update < UniversalOverlay.Base || update >= copy || copy - UniversalOverlay.Base > overlay.Length)
            throw new InvalidDataException($"{levelName}'s own code is not laid out as Create BIN makes it, so swimming can't be added.");
        int oldUpdate = checked((int)(update - UniversalOverlay.Base));
        bool signs = oldUpdate >= 12 && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(oldUpdate - 12)) == UniversalSpecialBehaviors.SignHookMarker;
        uint prefix = (copy + 7) & ~7u, start = signs ? prefix + 12 : prefix;
        var (code, entry, _) = ControllerCode(start, update);
        uint newCopy = (uint)((start + code.Length + 15) & ~15);
        byte[] bytes = new byte[UniversalLevelData.Align(checked((int)(newCopy - UniversalOverlay.Base)), 0x800)];
        overlay.AsSpan(0, checked((int)(copy - UniversalOverlay.Base))).CopyTo(bytes);
        if (signs) overlay.AsSpan(oldUpdate - 12, 12).CopyTo(bytes.AsSpan(checked((int)(prefix - UniversalOverlay.Base))));
        code.CopyTo(bytes, checked((int)(start - UniversalOverlay.Base)));
        var data = new UniversalLevelData(levelData);
        if (!GameRam.Fits(data, newCopy))
            throw new InvalidDataException($"{levelName} has no room for swimming: its code needs {code.Length:N0} bytes and the level would then be " +
                $"{GameRam.Shortfall(data, newCopy):N0} bytes over the {(GameRam.Extended ? "8 MB layout's" : "PlayStation's")} memory. " +
                "Take some objects out of the level, or drain its water.");
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.UpdateGlobal], entry);
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.CopyBufferGlobal], newCopy);
        long left = -GameRam.Shortfall(data, newCopy);
        return new(bytes, entry, newCopy, code.Length, left);
    }
}
