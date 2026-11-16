using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>What one level got from Spyro's look: its new overlay and data, Spyro 2's animations it carries, the bytes of
/// code and of the model, and the bytes of memory left.</summary>
public sealed record NativeSpyroLookInstall(byte[] Overlay, byte[] LevelData, IReadOnlyList<int> Animations, int CodeBytes, int PackageBytes,
    long BytesLeft)
{
    /// <summary>Where its parts are in memory: the controller's entry, the puppet's draw, the data (the row at
    /// <see cref="NativeSpyroLook.RowOffset"/>), the package; and the swim controller's mode word it reads (0: none).</summary>
    public (uint Entry, uint Draw, uint Data, uint Package, uint SwimMode) Addresses { get; init; }
}

/// <summary>Spyro's look, a whole-game option (Game tab, <see cref="SpyroLookSettings"/>): Spyro 2's own Spyro drawn in Spyro
/// the Dragon in his place, with Spyro 2's animations. Stage 1: while he swims (on the surface, still or swimming; under the
/// water, still, swimming or dashing) and while he hovers up with the flap. Everywhere else, and in the dragon rescues,
/// deaths, title and films, the game's own Spyro shows.
/// <list type="bullet">
/// <item>The executable: the gameplay renderer (USA 0x800196E4) skips Spyro's drawing while the hide flag 0x80075814 is set
/// (the game never sets it; level loads clear it). Its skip (0x800196F0) becomes a nop and its call (0x800196F8) goes to a
/// small routine in libgpu's unused ClearImage (0x8005F98C, the place Play as Crash uses, so the two exclude each other):
/// while the flag is set it jumps to the level's puppet draw, whose address the level writes into the routine's last word;
/// otherwise to Spyro's own drawing (0x80023AC4). Only the gameplay renderer is hooked: the rescue, death and other scenes
/// call Spyro's drawing themselves, and the game's Spyro shows there.</item>
/// <item>Each level: after its own code (at its copy buffer, which moves past it, as swimming's controller is added), a
/// controller chained before the level's update, the puppet's draw, its data, an object row of its own (outside the level's
/// object table) and Spyro 2's Spyro as an object package with the animations the level can show (the swims only where
/// the level swims). His pictures go into free texture memory of the level (the texture ownership scan's free places).
/// The controller relocates the package once a load (the game's 0x800133E0); every frame of play it picks the animation
/// from Spyro's movement (and the swim controller's mode), hides the game's Spyro, places the row where Spyro will be this
/// frame, facing his way, and advances its animation with the game's own routine (0x800522C0). The draw runs the game's
/// object pass on a list of just that row (0x8001F158, the list's 0x900-byte clear, 0x8001F798, the close-record end put
/// back), as Play as Crash draws him in a rescue. The row carries the basket's class (0xC2) for the object tables, and the
/// model table's entry for it points at the package only while the controller and the draw run (put back after), so no
/// class of the level is touched.</item>
/// </list></summary>
public static class NativeSpyroLook
{
    // ---- What shows ----
    /// <summary>The swims, in package order where the level swims (then the hover).</summary>
    public static readonly IReadOnlyList<int> SwimAnimations =
        [Spyro2SpyroModel.SurfaceIdle, Spyro2SpyroModel.SurfaceSwim, Spyro2SpyroModel.Dive, Spyro2SpyroModel.UnderwaterIdle, Spyro2SpyroModel.Dash];
    /// <summary>The ground speed (0x80078B70) above which he swims rather than floats on the surface (under water the buttons
    /// say: □ dashes, ✕ swims, neither drifts).</summary>
    public const int SurfaceMoving = 600;
    /// <summary>Spyro counts as on the swim floor while his position is less than this above it.</summary>
    public const int OnSurfaceHeight = 0x200;
    /// <summary>Under water: the lean (256 a turn, about 56 degrees) while his height changes by more than
    /// <see cref="LeanStep"/> a frame, reached by <see cref="LeanTurn"/> a frame.</summary>
    public const int Lean = 40, LeanStep = 6, LeanTurn = 4;
    /// <summary>A step of Spyro's position larger than this (a respawn, a scene placing him) is not carried forward.</summary>
    public const int PlaceStepLimit = 1000;

    // ---- USA game addresses ----
    public const uint RendererCheck = 0x800196F0, RendererCall = 0x800196F8, SpyroDraw = 0x80023AC4, Host = 0x8005F98C;
    public const int HostWords = 39;
    public const uint HostPointer = Host + 4 * (HostWords - 1);
    private const string HostSha256 = "32024b6f678459d35b6bb04ac5f66ac4de3de53833ace02b0a503b86085d8217";
    private const uint RendererFirst = 0x800196E4;
    private static readonly uint[] RendererPreimage = [0x3C028007, 0x8C425814, 0, 0x14400005, 0, 0x0C008EB1, 0, 0x0C016692, 0];
    internal const uint HideFlag = 0x80075814, GameState = 0x800757D8, MovementState = 0x80078AD0, SpyroPosition = 0x80078A58,
        SpyroFacing = 0x80078A66, GroundSpeed = 0x80078B70, Held = 0x80077380, ModelTable = 0x80076378, Relocate = 0x800133E0,
        Animate = 0x800522C0, ObjectList = 0x8006FCF4, ObjectPass = 0x8001F158, ListClear = 0x80016914, ObjectDraw = 0x8001F798,
        CloseRecordsEnd = 0x80075F00, HoverAnimationByte = 0x8006C480;
    private const int ObjectListBytes = 0x900, ButtonSquare = 0x80, ButtonCross = 0x40, HoverState = 16, HoverFlap = 34;
    /// <summary>The class the puppet's row carries (Dark Hollow's basket): the object tables read their entries for it.</summary>
    public const int PuppetClass = UniversalCrashBoxes.BasketClass;
    /// <summary>The puppet's row: Dark Hollow's basket row (USA, row 61) with its own data, position, model and animation
    /// cleared and its +0x53 set to 0xFF, as Play as Crash's rows.</summary>
    private static readonly byte[] PuppetRow = Convert.FromHexString(
        "000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000C20000007D0000000000002000FF000000040000411000000000200010FF7F100000");

    // ---- Setting (an export scope, opened by Create BIN with the project's setting) ----
    private static Scope? s_scope;
    /// <summary>Whether the export in progress draws Spyro 2's Spyro.</summary>
    public static bool Enabled => Volatile.Read(ref s_scope) is { Spyro2Disc: not null };
    /// <summary>Opens the export scope with the project's look and the user's Spyro 2 disc (<see cref="Spyro2DiscLocator"/>).</summary>
    public static Scope Use(SpyroLook look, string? spyro2Disc) => new(look == SpyroLook.Spyro2 ? spyro2Disc : null);
    public sealed class Scope : IDisposable
    {
        private readonly Scope? _previous;
        internal string? Spyro2Disc { get; }
        internal List<string> LevelsWithout { get; } = [];
        internal List<(string Level, int Bytes)> Costs { get; } = [];
        internal List<(string Level, NativeSpyroLookInstall Install)> Installed { get; } = [];
        internal List<string> Reasons { get; } = [];
        internal List<string> Plain { get; } = [];
        internal Scope(string? disc) { Spyro2Disc = disc; _previous = Interlocked.Exchange(ref s_scope, this); }
        public void Dispose() => Interlocked.CompareExchange(ref s_scope, _previous, this);
    }
    /// <summary>Levels of the export in progress without room for the look (they keep the game's Spyro).</summary>
    public static IReadOnlyList<string> CurrentLevelsWithout => Volatile.Read(ref s_scope)?.LevelsWithout ?? [];
    /// <summary>Levels of the export in progress whose texture memory had no room for his pictures: there he has his colours
    /// painted on, without pictures.</summary>
    public static IReadOnlyList<string> CurrentPlainLevels => Volatile.Read(ref s_scope)?.Plain ?? [];
    /// <summary>Why each level of <see cref="CurrentLevelsWithout"/> went without (the owner's words).</summary>
    public static IReadOnlyList<string> CurrentReasons => Volatile.Read(ref s_scope)?.Reasons ?? [];
    /// <summary>Each level's install in the export in progress (tests and research).</summary>
    public static IReadOnlyList<(string Level, NativeSpyroLookInstall Install)> CurrentInstalls => Volatile.Read(ref s_scope)?.Installed ?? [];
    /// <summary>What the look took in each level of the export in progress (bytes of memory).</summary>
    public static IReadOnlyList<(string Level, int Bytes)> CurrentCosts => Volatile.Read(ref s_scope)?.Costs ?? [];

    /// <summary>Why a project's look can't be built, in the owner's words (null: it can).</summary>
    public static string? WhyNot(SpyroLook look, string? spyro2Disc, bool playsAsCrash)
    {
        if (look != SpyroLook.Spyro2) return null;
        if (string.IsNullOrEmpty(spyro2Disc) || !File.Exists(spyro2Disc))
            return "Spyro's look needs your Spyro 2: Ripto's Rage! (USA) disc: choose it in the Spyro 2 tab first.";
        if (playsAsCrash) return "Spyro's look and Play as Crash both draw someone else in Spyro's place: choose one of them.";
        return null;
    }

    /// <summary>What Create BIN says about levels without room (nothing when every level had room).</summary>
    public static string NoRoomNote(IReadOnlyCollection<string> levels) => levels.Count == 0 ? ""
        : $" Spyro's look: no room for Spyro 2's Spyro in {string.Join(", ", levels)}, so the game's own Spyro shows there" +
          (GameRam.Extended ? "." : " (the 8 MB memory setting gives every level room).");

    // ---- Executable ----
    private static int Off(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
    private static uint Word(byte[] exe, uint address) => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(address)));
    private static void Put(byte[] exe, uint address, uint word) => BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(address)), word);

    /// <summary>The routine at <see cref="Host"/>; its last word (<see cref="HostPointer"/>) is the level's puppet draw.</summary>
    internal static uint[] HostCode()
    {
        static uint I(int op, int rs, int rt, int imm) => UniversalMips.EncodeI(op, rs, rt, imm);
        const int T0 = 8, T1 = 9, T3 = 11;
        uint[] code =
        [
            I(15, 0, T0, UniversalMips.Hi(HideFlag)),          // 0  lui t0
            I(35, T0, T1, UniversalMips.Lo(HideFlag)),         // 1  lw t1, the hide flag
            I(15, 0, T3, UniversalMips.Hi(HostPointer)),       // 2  lui t3
            I(35, T3, T3, UniversalMips.Lo(HostPointer)),      // 3  lw t3, the level's draw
            I(4, T1, 0, 10 - 5),                               // 4  beq t1, zero, 10: the game's Spyro
            0,                                                 // 5
            I(4, T3, 0, 10 - 7),                               // 6  beq t3, zero, 10
            0,                                                 // 7
            (uint)(T3 << 21) | 8,                              // 8  jr t3: the puppet (it returns to the renderer)
            0,                                                 // 9
            UniversalMips.EncodeJ(2, SpyroDraw),               // 10 j Spyro's drawing
            0,                                                 // 11
        ];
        var w = new uint[HostWords];
        code.CopyTo(w, 0);
        return w;
    }

    public static bool IsInstalled(byte[] exe) => Word(exe, RendererCall) == UniversalMips.EncodeJ(3, Host);

    /// <summary>Installs the renderer hook (again: no change). Refuses an executable that differs from the USA game there,
    /// or carries Play as Crash's hook.</summary>
    public static void PatchExe(byte[] exe)
    {
        if (Word(exe, SpyroDraw) != 0x3C018007)
            throw new InvalidDataException("Spyro's look and Play as Crash both draw someone else in Spyro's place: choose one of them.");
        uint[] host = HostCode();
        if (IsInstalled(exe))
        {
            for (int i = 0; i < HostWords - 1; i++)
                if (Word(exe, Host + 4 * (uint)i) != host[i]) throw new InvalidDataException("The executable's Spyro's look hook differs from this editor's.");
            if (Word(exe, RendererCheck) != 0) throw new InvalidDataException("The executable's Spyro's look hook differs from this editor's.");
            return;
        }
        for (int i = 0; i < RendererPreimage.Length; i++)
            if (Word(exe, RendererFirst + 4 * (uint)i) != RendererPreimage[i])
                throw new InvalidDataException("The executable's gameplay renderer differs from the USA game's, which Spyro's look hooks.");
        if (Convert.ToHexStringLower(SHA256.HashData(exe.AsSpan(Off(Host), 4 * HostWords))) != HostSha256)
            throw new InvalidDataException("The executable differs from the USA game where Spyro's look keeps its routine.");
        for (int i = 0; i < HostWords; i++) Put(exe, Host + 4 * (uint)i, host[i]);
        Put(exe, RendererCheck, 0);
        Put(exe, RendererCall, UniversalMips.EncodeJ(3, Host));
    }

    // ---- A level's code ----
    private const int Zero = 0, At = 1, V0 = 2, A0 = 4, A1 = 5, A2 = 6, A3 = 7, T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13,
        T6 = 14, T7 = 15, S0 = 16, S1 = 17, S2 = 18, Sp = 29, Ra = 31;
    // Data (after the code): relocated?, the package, the saved model entry, the saved close-record end, Spyro's position last
    // frame, the two-entry list (the row, 0), then the row.
    /// <summary>The first word of the look's code in a level (lui zero, 0x534C: does nothing): a level that has the look.</summary>
    public const uint EntryMarker = 0x3C00534C;

    /// <summary>Whether the level (its update binding in <paramref name="exe"/>) already has the look.</summary>
    public static bool Carries(byte[] exe, int levelId, byte[] overlay)
    {
        if (!UniversalExeBindings.Read(exe, levelId).TryGetValue(UniversalExeBindings.UpdateGlobal, out var update)) return false;
        long at = (long)update.Value - UniversalOverlay.Base;
        return at >= 0 && at + 4 <= overlay.Length && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)at)) == EntryMarker;
    }

    /// <summary>The puppet's row in the look's data.</summary>
    public const int RowOffset = 40;
    internal const int DRelocated = 0, DPackage = 4, DSavedModel = 8, DSavedEnd = 12, DLast = 16, DList = 32, DRow = 40,
        DataBytes = DRow + 0x58;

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
        public void LaLabel(int r, string label)
        {
            Part.Emit(UniversalMips.EncodeI(15, 0, r, 0), new(UniversalFixKind.LabelAddrHi, Label: label));
            Part.Emit(UniversalMips.EncodeI(9, r, r, 0), new(UniversalFixKind.LabelAddrLo, Label: label));
        }
        public void Lw(int rt, int rs, int off) { I(35, rs, rt, off); Nop(); }
        public void Lbu(int rt, int rs, int off) { I(36, rs, rt, off); Nop(); }
        public void LwAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(35, At, rt, UniversalMips.Lo(address)); Nop(); }
        public void LbuAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(36, At, rt, UniversalMips.Lo(address)); Nop(); }
        public void SwAbs(int rt, uint address) { I(15, 0, At, UniversalMips.Hi(address)); I(43, At, rt, UniversalMips.Lo(address)); }
        public void Sw(int rt, int rs, int off) => I(43, rs, rt, off);
        public void Sb(int rt, int rs, int off) => I(40, rs, rt, off);
        public void Br(int op, int rs, int rt, string label) { Part.Emit(UniversalMips.EncodeI(op, rs, rt, 0), new(UniversalFixKind.BranchLabel, Label: label)); Nop(); }
        public void Beq(int rs, int rt, string l) => Br(4, rs, rt, l);
        public void Bne(int rs, int rt, string l) => Br(5, rs, rt, l);
        public void Bgez(int rs, string l) => Br(1, rs, 1, l);
        public void J(string label) { Part.Emit(UniversalMips.EncodeJ(2, 0), new(UniversalFixKind.JumpLabel, Label: label)); Nop(); }
        public void Jal(string label) { Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label)); Nop(); }
        public void Call(uint target) { Part.Emit(UniversalMips.EncodeJ(3, target)); Nop(); }
        public void Subu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x23);
        public void Addu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x21);
        public void Slt(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x2A);
        public void Move(int rd, int rs) => R(rs, Zero, rd, 0, 0x21);
        public void Ret() { Part.Emit(UniversalMips.JrRa); Nop(); }
    }

    /// <summary>The level's code at <paramref name="at"/> (8-aligned): an entry chained before the level's update
    /// <paramref name="levelUpdate"/>, the controller, the puppet's draw, the data with the row, then (8-aligned) the
    /// package. <paramref name="ids"/>: Spyro 2's animation of each package animation. <paramref name="swimMode"/> and
    /// <paramref name="swimFloor"/>: the swim controller's mode and swim-floor words (0: the level does not swim).
    /// Returns the bytes and the entry's, the draw's, the data's and the package's addresses.</summary>
    public static (byte[] Bytes, uint Entry, uint Draw, uint Data, uint Package) LevelCode(uint at, uint levelUpdate, byte[] package,
        IReadOnlyList<int> ids, uint swimMode, uint swimFloor)
    {
        if ((at & 7) != 0) throw new ArgumentException("The look's code starts 8-aligned.", nameof(at));
        var a = new Asm();
        a.L("entry");
        a.Part.Emit(EntryMarker);                                                    // lui zero, "SL": marks the look's code
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x24); a.Sw(A0, Sp, 0x10); a.Sw(A1, Sp, 0x14); a.Sw(A2, Sp, 0x18); a.Sw(A3, Sp, 0x1C);
        a.Jal("look");
        a.Lw(Ra, Sp, 0x24); a.I(35, Sp, A0, 0x10); a.I(35, Sp, A1, 0x14); a.I(35, Sp, A2, 0x18); a.I(35, Sp, A3, 0x1C);
        a.Part.Emit(UniversalMips.EncodeJ(2, levelUpdate)); a.I(9, Sp, Sp, 0x28);

        // The controller (s0 the data, s1 the animation, s2 the row).
        a.L("look");
        a.I(9, Sp, Sp, -0x28); a.Sw(Ra, Sp, 0x20); a.Sw(S0, Sp, 0x10); a.Sw(S1, Sp, 0x14); a.Sw(S2, Sp, 0x18);
        a.LaLabel(S0, "data");
        a.I(9, S0, S2, DRow);
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "look_done");                       // play only
        a.Lw(T0, S0, DRelocated); a.Bne(T0, Zero, "look_ready");
        a.L("package_ref"); a.I(15, 0, A0, 0); a.I(9, A0, A0, 0);                  // la a0, the package (filled in below)
        a.Call(Relocate);
        a.Sw(V0, S0, DPackage); a.Li(T0, 1); a.Sw(T0, S0, DRelocated);
        a.L("look_ready");
        a.Jal("pick");
        a.Bgez(V0, "look_show");
        a.SwAbs(Zero, HideFlag);                                                    // the game's own Spyro
        a.J("look_done");
        a.L("look_show");
        a.Move(S1, V0);
        a.Li(T0, 1); a.SwAbs(T0, HideFlag);
        a.LaLabel(T0, "draw"); a.SwAbs(T0, HostPointer);
        // Under water he leans into his way up or down, as Spyro 2 pitches him (it leans him up to 70 degrees as he dives):
        // nose down while he goes deeper, up while he rises, level otherwise, turning a little each frame (+0x45).
        {
            int[] under = [.. new[] { Spyro2SpyroModel.Dive, Spyro2SpyroModel.UnderwaterIdle, Spyro2SpyroModel.Dash }
                .Select(id => ids.ToList().IndexOf(id)).Where(i => i >= 0)];
            a.LwAbs(T1, SpyroPosition + 8); a.Lw(T2, S0, DLast + 8); a.Subu(T4, T1, T2);       // t4: his height's step
            a.Move(T5, Zero);                                                                    // t5: the lean to reach
            if (under.Length > 0)
            {
                string notUnder = "lean_level", isUnder = "lean_under";
                foreach (int i in under) { a.Li(T1, i); a.Beq(S1, T1, isUnder); }
                a.J(notUnder);
                a.L(isUnder);
                a.I(10, T4, T1, -LeanStep); a.Beq(T1, Zero, "lean_notdown"); a.Li(T5, -Lean); a.L("lean_notdown");
                a.Li(T6, LeanStep); a.Slt(T1, T6, T4); a.Beq(T1, Zero, "lean_notup"); a.Li(T5, Lean); a.L("lean_notup");
                a.L(notUnder);
            }
            a.I(32, S2, T6, 0x45); a.Nop();                                                     // lb t6, the lean now
            a.Subu(T1, T5, T6);
            a.I(10, T1, T2, -LeanTurn - 1 + 1); a.Beq(T2, Zero, "lean_notless"); a.I(9, T6, T6, -LeanTurn); a.J("lean_store"); a.L("lean_notless");
            a.Li(T2, LeanTurn); a.Slt(T2, T2, T1); a.Beq(T2, Zero, "lean_reach"); a.I(9, T6, T6, LeanTurn); a.J("lean_store");
            a.L("lean_reach"); a.Move(T6, T5);
            a.L("lean_store"); a.Sb(T6, S2, 0x45);
        }
        // Where Spyro will be after his update this frame (his position plus last frame's step), facing his way.
        a.La(T0, SpyroPosition);
        foreach (int axis in new[] { 0, 4, 8 })
        {
            string near = $"look_near{axis}", positive = $"look_positive{axis}";
            a.Lw(T1, T0, axis); a.Lw(T2, S0, DLast + axis); a.Sw(T1, S0, DLast + axis);
            a.Subu(T2, T1, T2);
            a.Move(T3, T2); a.Bgez(T3, positive); a.Subu(T3, Zero, T3); a.L(positive);
            a.I(10, T3, T3, PlaceStepLimit); a.Bne(T3, Zero, near); a.Move(T2, Zero); a.L(near);
            a.Addu(T1, T1, T2);
            a.Sw(T1, S2, 0xC + axis);
        }
        a.LbuAbs(T1, SpyroFacing);
        a.Sb(Zero, S2, 0x44); a.Sb(T1, S2, 0x46);
        // A new animation starts at once, at its own speed.
        a.Lbu(T0, S2, 0x3D); a.Beq(T0, S1, "look_same");
        a.Sb(S1, S2, 0x3C); a.Sb(S1, S2, 0x3D); a.Sb(Zero, S2, 0x3E); a.Li(T1, 1); a.Sb(T1, S2, 0x3F); a.Sb(Zero, S2, 0x40);
        a.LaLabel(T1, "speeds"); a.Addu(T1, T1, S1); a.Lbu(T1, T1, 0); a.Sb(T1, S2, 0x41);
        a.L("look_same");
        // The game's animation step on a list of just the row, the model entry pointing at the package meanwhile.
        a.Jal("swap");
        a.I(9, S0, A0, DList); a.Move(A1, Zero); a.Call(Animate);
        a.Jal("unswap");
        a.L("look_done");
        a.Lw(Ra, Sp, 0x20); a.Lw(S0, Sp, 0x10); a.Lw(S1, Sp, 0x14); a.Lw(S2, Sp, 0x18);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x28);

        // pick: v0 = the package animation to show, or -1.
        a.L("pick");
        EmitPick(a, ids, swimMode, swimFloor);
        a.Ret();

        // swap / unswap: the model table's entry for the row's class points at the package (s0 the data).
        a.L("swap");
        a.La(T0, ModelTable + 4 * PuppetClass); a.Lw(T1, T0, 0); a.Sw(T1, S0, DSavedModel); a.Lw(T1, S0, DPackage); a.Sw(T1, T0, 0);
        a.Ret();
        a.L("unswap");
        a.La(T0, ModelTable + 4 * PuppetClass); a.Lw(T1, S0, DSavedModel); a.Sw(T1, T0, 0);
        a.Ret();

        // The puppet's draw, from the renderer's hook (ra: back into the renderer).
        a.L("draw");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x18); a.Sw(S0, Sp, 0x10);
        a.LaLabel(S0, "data");
        a.LwAbs(T7, CloseRecordsEnd); a.Sw(T7, S0, DSavedEnd);
        a.Jal("swap");
        a.La(A1, ObjectList);
        a.I(9, S0, T0, DRow); a.Sw(T0, A1, 0);
        a.Part.Emit(UniversalMips.EncodeJ(3, ObjectPass)); a.Sw(Zero, A1, 4);      // the list: the row, then the end
        a.La(A0, ObjectList); a.Move(A1, Zero); a.Part.Emit(UniversalMips.EncodeJ(3, ListClear)); a.Li(A2, ObjectListBytes);
        a.Call(ObjectDraw);
        a.Jal("unswap");
        a.Lw(T7, S0, DSavedEnd); a.SwAbs(T7, CloseRecordsEnd);
        a.Lw(Ra, Sp, 0x18); a.Lw(S0, Sp, 0x10);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);

        // The package animations' own speeds (header +0xC).
        a.L("speeds");
        var speeds = ids.Select((_, i) => package[BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38 + 4 * i)) + 0xC]).ToList();
        while (speeds.Count % 4 != 0) speeds.Add(0);
        for (int i = 0; i < speeds.Count; i += 4) a.Part.Emit((uint)(speeds[i] | speeds[i + 1] << 8 | speeds[i + 2] << 16 | speeds[i + 3] << 24));

        a.L("data");
        byte[] data = new byte[DataBytes];
        PuppetRow.CopyTo(data, DRow);
        data[DRow + 0x41] = speeds[0];
        for (int i = 0; i < DataBytes; i += 4) a.Part.Emit(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i)));
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([a.Part], at);
        uint dataAt = labels["data"];
        BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan((int)(dataAt - at) + DList), dataAt + DRow);
        int packageOffset = (code.Length + 7) & ~7;
        uint packageAt = at + (uint)packageOffset;
        int reference = (int)(labels["package_ref"] - at);
        BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(reference), UniversalMips.EncodeI(15, 0, A0, UniversalMips.Hi(packageAt)));
        BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(reference + 4), UniversalMips.EncodeI(9, A0, A0, UniversalMips.Lo(packageAt)));
        byte[] all = new byte[packageOffset + package.Length];
        code.CopyTo(all, 0); package.CopyTo(all, packageOffset);
        return (all, labels["entry"], labels["draw"], dataAt, packageAt);
    }

    /// <summary>pick: v0 = the package animation to show now, or -1 for the game's own Spyro (t registers only).</summary>
    private static void EmitPick(Asm a, IReadOnlyList<int> ids, uint swimMode, uint swimFloor)
    {
        int Index(int id) { for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return i; return -1; }
        a.LwAbs(T0, MovementState);
        // Losing a life (sinking, struck down): the game's own Spyro.
        a.I(9, T0, T1, -29); a.I(11, T1, T1, 3); a.Bne(T1, Zero, "pick_none");
        if (swimMode != 0 && Index(Spyro2SpyroModel.Dive) >= 0)
        {
            a.LwAbs(T2, swimMode);                                             // the swim mode: 1 on the surface, 2 under water
            a.LwAbs(T3, GroundSpeed);
            a.Li(T1, 2); a.Bne(T2, T1, "pick_notunder");
            // Under the water (the glide states 15 and 23).
            a.I(9, T0, T1, -15); a.Beq(T1, Zero, "pick_under");
            a.I(9, T0, T1, -23); a.Bne(T1, Zero, "pick_hover");
            a.L("pick_under");
            // The swim controller's own buttons: □ swims fast, ✕ swims; neither, he drifts (his speed only slowly falls).
            a.LwAbs(T4, Held);
            a.I(12, T4, T1, ButtonSquare); a.Li(V0, Index(Spyro2SpyroModel.Dash)); a.Bne(T1, Zero, "pick_done");
            a.I(12, T4, T1, ButtonCross); a.Li(V0, Index(Spyro2SpyroModel.Dive)); a.Bne(T1, Zero, "pick_done");
            a.Li(V0, Index(Spyro2SpyroModel.UnderwaterIdle)); a.J("pick_done");
            a.L("pick_notunder");
            a.Li(T1, 1); a.Bne(T2, T1, "pick_hover");
            // On the surface: in a ground state (0-3, 21), close above the swim floor.
            a.I(11, T0, T1, 4); a.Bne(T1, Zero, "pick_onground");
            a.I(9, T0, T1, -21); a.Bne(T1, Zero, "pick_hover");
            a.L("pick_onground");
            a.LwAbs(T4, SpyroPosition + 8); a.LwAbs(T5, swimFloor); a.Subu(T4, T4, T5);
            a.I(10, T4, T1, OnSurfaceHeight); a.Beq(T1, Zero, "pick_hover");
            a.I(10, T3, T1, SurfaceMoving); a.Li(V0, Index(Spyro2SpyroModel.SurfaceSwim)); a.Beq(T1, Zero, "pick_done");
            a.Li(V0, Index(Spyro2SpyroModel.SurfaceIdle)); a.J("pick_done");
        }
        a.L("pick_hover");
        if (Index(Spyro2SpyroModel.Hover) >= 0)
        {
            a.Li(T1, HoverState); a.Bne(T0, T1, "pick_none");
            a.LbuAbs(T1, HoverAnimationByte); a.Li(T2, HoverFlap); a.Bne(T1, T2, "pick_none");
            a.Li(V0, Index(Spyro2SpyroModel.Hover)); a.J("pick_done");
        }
        a.L("pick_none");
        a.Li(V0, -1);
        a.L("pick_done");
    }

    /// <summary>Adds the look to one level of the game Create BIN makes: its pictures into the level's free texture memory
    /// (<paramref name="protectedVram"/>: the places the level's own things read), its code and model after the level's code,
    /// the level's update binding in <paramref name="exe"/> to its entry and the copy buffer past it. Refuses, in the owner's
    /// words, a level that would no longer fit the game's memory (or its texture memory).</summary>
    public static NativeSpyroLookInstall Install(byte[] exe, int levelId, byte[] overlay, byte[] levelData, string levelName,
        CrashSpyroModelPackage model, IEnumerable<(long Offset, int Length)> protectedVram)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        var ov = new UniversalOverlay(overlay, bindings);
        uint copy = ov.CopyBuffer, update = ov.Update;
        if (update < UniversalOverlay.Base || update >= copy || copy - UniversalOverlay.Base > overlay.Length)
            throw new InvalidDataException($"{levelName}'s own code is not laid out as Create BIN makes it, so Spyro's look can't be added.");
        int oldUpdate = checked((int)(update - UniversalOverlay.Base));
        bool signs = oldUpdate >= 12 && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(oldUpdate - 12)) == UniversalSpecialBehaviors.SignHookMarker;
        // His pictures, into the level's free texture memory.
        byte[] data = levelData.ToArray();
        byte[] package = model.Package.ToArray();
        var dest = new UniversalLevelData(data);
        bool textured = UniversalAssetImport.TextureDescriptorOffsets(package).Count > 0;
        try { if (textured) UniversalAssetImport.ImportTextures(package, model.Vram, dest.Vram(), new UniversalVramAllocator(protectedVram)); }
        catch (InvalidDataException e)
        {
            throw new NoPictureRoomException($"{levelName} has no room in its texture memory for Spyro 2's Spyro's pictures ({e.Message}).");
        }
        // The code: 8-aligned, after the sign marker when the level's update carries one.
        uint prefix = (copy + 7) & ~7u, start = signs ? prefix + 16 : prefix;
        var (bytesOfCode, entry, draw, dataAt, packageAt) = LevelCode(start, update, package, model.Animations, model.SwimMode, model.SwimFloor);
        uint newCopy = (uint)((start + bytesOfCode.Length + 15) & ~15);
        byte[] bytes = new byte[UniversalLevelData.Align(checked((int)(newCopy - UniversalOverlay.Base)), 0x800)];
        overlay.AsSpan(0, checked((int)(copy - UniversalOverlay.Base))).CopyTo(bytes);
        if (signs) overlay.AsSpan(oldUpdate - 12, 12).CopyTo(bytes.AsSpan(checked((int)(start - 12 - UniversalOverlay.Base))));
        bytesOfCode.CopyTo(bytes, checked((int)(start - UniversalOverlay.Base)));
        var after = new UniversalLevelData(data);
        if (!GameRam.Fits(after, newCopy))
            throw new InvalidDataException($"{levelName} has no room for Spyro 2's Spyro: he needs {bytesOfCode.Length:N0} bytes and the level would then be " +
                $"{GameRam.Shortfall(after, newCopy):N0} bytes over the {(GameRam.Extended ? "8 MB layout's" : "PlayStation's")} memory.");
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.UpdateGlobal], entry);
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.CopyBufferGlobal], newCopy);
        return new(bytes, data, model.Animations, bytesOfCode.Length - package.Length, package.Length, -GameRam.Shortfall(after, newCopy))
            { Addresses = (entry, draw, dataAt, packageAt, model.SwimMode) };
    }

    /// <summary>A level's texture memory has no room for his pictures (the look then paints his colours on).</summary>
    public sealed class NoPictureRoomException(string message) : Exception(message);

    /// <summary>Spyro 2's Spyro as the package a level gets, with the animations it can show, his pictures' image, and the
    /// swim controller's words to read (0 where the level does not swim).</summary>
    public sealed record CrashSpyroModelPackage(byte[] Package, byte[] Vram, IReadOnlyList<int> Animations, uint SwimMode, uint SwimFloor);

    /// <summary>His pictures' image with Spyro's colours (part key: colour, Spyro the Dragon's parts) on his Spyro 2 palettes
    /// (<see cref="Spyro2SpyroColours"/>, the same parts); his own image when there are none.</summary>
    public static byte[] Pictures(byte[] vram, IReadOnlyDictionary<string, (byte R, byte G, byte B)> colours)
    {
        if (colours.Count == 0) return vram;
        byte[] palettes = Spyro2SpyroColours.Recolour(Spyro2SpyroColours.Read(vram),
            colours.ToDictionary(c => c.Key, c => new Spyro.Editor.Core.Primitives.ColorRgba(c.Value.R, c.Value.G, c.Value.B)));
        byte[] result = vram.ToArray();
        int bytes = palettes.Length / Spyro2SpyroColours.PaletteCount;
        for (int k = 0; k < Spyro2SpyroColours.PaletteCount; k++)
            palettes.AsSpan(k * bytes, bytes).CopyTo(result.AsSpan(Spyro2SpyroColours.VramOffset(k)));
        return result;
    }

    /// <summary>The places of a level's texture memory its own things read (the texture ownership scan of the level as it
    /// is now); where the scan can't read the level (a level the original game does not have), every byte that is not zero.</summary>
    public static IReadOnlyList<(long Offset, int Length)> ProtectedVram(string originalUSA, LevelDefinition level, byte[] levelData)
    {
        try
        {
            return [.. NativeTexturePageOwnershipScanner.ScanExcludingResidentClasses(originalUSA, level, new HashSet<int>(), levelData)
                .ProtectedRanges.Select(r => ((long)r.Offset, r.Length))];
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            var vram = new UniversalLevelData(levelData).Vram();
            List<(long, int)> taken = [];
            for (int i = 0; i < vram.Length;)
            {
                if (vram[i] == 0) { i++; continue; }
                int s = i; while (i < vram.Length && vram[i] != 0) i++;
                taken.Add((s, i - s));
            }
            return taken;
        }
    }

    /// <summary>The export step: with the look on, every listed level gets it (its swims where it swims, the hover flap where
    /// Hover is on), the executable its hook. Levels without room keep the game's Spyro and are noted in the scope; a level
    /// with nothing to show (no swimming, Hover off) is left alone. Nothing happens with the look off.</summary>
    public static Task ApplyForExportAsync(string originalUSA, IDictionary<int, byte[]> replacements, Func<int, byte[]> entryBytes,
        byte[] exe, IEnumerable<LevelDefinition> levels, CancellationToken token = default) => Task.Run(() =>
    {
        if (Volatile.Read(ref s_scope) is not { Spyro2Disc: string disc } scope) return;
        var model = Spyro2SpyroModel.Read(new Spyro2Disc(disc), Spyro2SpyroModel.SwimmingLevel);
        bool hover = NativeHover.Enabled;
        Dictionary<(string, bool), Spyro.Editor.Core.Crash.CrashSpyroModel.Result> packages = [];
        bool any = false;
        foreach (var level in levels)
        {
            token.ThrowIfCancellationRequested();
            if (level.SourceWadEntry < 1) continue;
            byte[] Current(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : entryBytes(entry);
            byte[] overlay = Current(level.SourceWadEntry - 1), data = Current(level.SourceWadEntry);
            if (Carries(exe, level.LevelId, overlay)) { any = true; continue; }                // an earlier step added it
            var swim = NativeSwimming.InstalledController(exe, level.LevelId, overlay);
            List<int> ids = [];
            if (swim != null) ids.AddRange(SwimAnimations);
            if (hover) ids.Add(Spyro2SpyroModel.Hover);
            if (ids.Count == 0) continue;
            // Spyro's colours (Game Settings), the level's own when it has some: his Spyro 2 palettes take them too.
            var colours = NativeSpyroColours.Current is { } paint
                ? paint.Levels.TryGetValue(level.Key, out var own) ? own : paint.Colours
                : new Dictionary<string, (byte R, byte G, byte B)>();
            string look = string.Join(";", colours.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value.R},{c.Value.G},{c.Value.B}"));
            CrashSpyroModelPackage Package(bool textured)
            {
                var key = (string.Join(",", ids) + "|" + look, textured);
                if (!packages.TryGetValue(key, out var built))
                    packages[key] = built = model.Package([.. ids.Select(id => new Spyro2SpyroModel.Pick(id))], Pictures(model.Vram, colours), textured: textured);
                return new(built.Package, built.Vram, ids, swim?.Mode ?? 0, swim?.Floor ?? 0);
            }
            var protectedVram = ProtectedVram(originalUSA, level, data);
            byte[] tryExe = exe.ToArray();
            try
            {
                NativeSpyroLookInstall installed;
                try { installed = Install(tryExe, level.LevelId, overlay, data, level.DisplayName, Package(true), protectedVram); }
                catch (NoPictureRoomException)
                {
                    // His pictures don't fit the level's texture memory: his colours painted on, without pictures.
                    tryExe = exe.ToArray();
                    installed = Install(tryExe, level.LevelId, overlay, data, level.DisplayName, Package(false), protectedVram);
                    scope.Plain.Add(level.DisplayName);
                }
                tryExe.CopyTo(exe, 0);
                replacements[level.SourceWadEntry - 1] = installed.Overlay;
                replacements[level.SourceWadEntry] = installed.LevelData;
                scope.Costs.Add((level.DisplayName, installed.CodeBytes + installed.PackageBytes));
                scope.Installed.Add((level.DisplayName, installed));
                any = true;
            }
            catch (Exception e) when (e is InvalidDataException or NoPictureRoomException) { scope.LevelsWithout.Add(level.DisplayName); scope.Reasons.Add(e.Message); }
        }
        if (any) PatchExe(exe);
    }, token);
}
