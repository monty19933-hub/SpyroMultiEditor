using System.Buffers.Binary;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Sparx points to treasure in Spyro the Dragon (Game Settings, the whole game), as he does in Year of the Dragon: while the
/// player holds both camera buttons (L2 and R2; all four shoulder buttons do too) or clicks the left stick, he flies to Spyro's side
/// nearest the closest treasure still in the level, turns to it (up and down as well) and darts toward it again and again. With none
/// left he hovers in front of Spyro, facing him, and shakes his head.
/// <list type="bullet">
/// <item>Treasure: a gem lying in the level, or anything that still holds one (chests, vases, enemies: the gem's class in its row's
/// byte +0x53, which the game changes to 0xFF or an orb's once it is found). An object put away has state 0x80 or more.</item>
/// <item>Each level gets a small program after its own code that runs the level's update (<see cref="NativeLevelProgram"/>) and then,
/// while the buttons are held, places Sparx (0x80075898) from where he was before it. While he fetches a gem or a butterfly
/// (his target, his data +0x10), or waits in a scene (substate 99), he is left alone; Spyro without Sparx gets no help.</item>
/// <item>The camera stays still while both of its buttons are held (<see cref="CameraTurnStill"/>).</item>
/// <item>It looks for the nearest again every <see cref="SearchEvery"/> frames, or when the one he points at is gone.</item>
/// </list>
/// Levels without the <see cref="ProgramBytes"/> bytes of memory to spare go without, and Create BIN says which.</summary>
public static class NativeSparxFinder
{
    /// <summary>The buttons (USA, held word 0x80077380): L2 and R2 together, or the left stick's click (L3, analog mode).</summary>
    public const int CameraButtons = 3, StickClick = 0x200;
    /// <summary>How far from Spyro he hovers, the length of a dart and his height over Spyro's middle (world units).</summary>
    public const int Reach = 560, DartStep = 44, Above = 140;
    /// <summary>Frames of play between two searches (a power of two).</summary>
    public const int SearchEvery = 8;
    /// <summary>The first word of the program (lui zero, 0x5350: does nothing); the word at <see cref="NextOffset"/> is what it runs.</summary>
    public const uint EntryMarker = 0x3C005350;
    internal const int NextOffset = 12;

    internal const uint SparxMoby = 0x80075898, GameState = 0x800757D8, Held = 0x80077380, Mobys = 0x80075828, SpyroPosition = 0x80078A58,
        SpyroFacing = 0x80078A66, SpyroMatrix = 0x80078A8C, CollisionPoint = 0x80076B80;
    // The game's own routines (USA): |v| (z too when a1), v scaled from one length to another, a vector turned by a matrix, the
    // angle of (x, y) (256 a turn), an angle kept within a distance of another, a row turned toward an angle, a sphere against the
    // ground, a vector copied, a row's matrix made again (4), a row's own sound.
    internal const uint Magnitude = 0x800171FC, ScaleTo = 0x800175B8, RotateBy = 0x80017048, Atan2 = 0x80016AB4, ClampAngle = 0x80038098,
        TurnTo = 0x80038EE0, SphereHit = 0x8004BE4C, Copy = 0x80017700, UpdateRow = 0x800529E4, RowSound = 0x8003851C;
    private static readonly (uint Address, uint Word)[] Expected =
        [(Magnitude, 0xC8890000), (ScaleTo, 0x00063300), (TurnTo, 0x27BDFFD8), (ClampAngle, 0x27BDFFE0), (UpdateRow, 0x30A10001)];

    /// <summary>Where the camera's turn is taken from L2 (+0x400) and R2 (-0x400): the game's six words, in which R2 wins when both are
    /// held, so the view would spin while Sparx points.</summary>
    internal const uint CameraTurn = 0x80035F90;
    internal static readonly uint[] CameraTurnGame = [0x30620002, 0x14400004, 0x2402FC00, 0x30620001, 0x10400002, 0x24020400];
    /// <summary>v0 = (L2 held - R2 held) * 0x400: each button alone as before, both together leave the camera still.</summary>
    internal static readonly uint[] CameraTurnStill = [0x30620001, 0x00031842, 0x30630001, 0x00431023, 0x00021280, 0];

    private const int FirstGem = 0x53, GemKinds = 5, FlyingToSpyro = 3, PutAway = 0x80, ListEnd = 0xFF, SceneSubstate = 99, SparxClass = 0x78;

    // ---- Setting (an export scope, opened by Create BIN with the project's setting) ----
    private static Scope? s_scope;
    public static bool Enabled => Volatile.Read(ref s_scope) is { On: true };
    public static Scope Use(bool on) => new(on);
    public sealed class Scope : IDisposable
    {
        private readonly Scope? _previous;
        internal bool On { get; }
        internal List<string> LevelsWithout { get; } = [];
        internal Scope(bool on) { On = on; _previous = Interlocked.Exchange(ref s_scope, this); }
        public void Dispose() => Interlocked.CompareExchange(ref s_scope, _previous, this);
    }
    /// <summary>Levels of the export in progress without room for it.</summary>
    public static IReadOnlyList<string> CurrentLevelsWithout => Volatile.Read(ref s_scope)?.LevelsWithout ?? [];
    /// <summary>What Create BIN says about levels without room (nothing when every level had room).</summary>
    public static string NoRoomNote(IReadOnlyCollection<string> levels) => levels.Count == 0 ? ""
        : $" Sparx can't point to treasure in {string.Join(", ", levels)} (no memory to spare there).";

    // ---- The program ----
    private const int Zero = 0, At = 1, V0 = 2, A0 = 4, A1 = 5, A2 = 6, A3 = 7, T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13, T8 = 24,
        T9 = 25, S0 = 16, S1 = 17, S2 = 18, S3 = 19, Sp = 29, Ra = 31;
    // Its data: frames pointed so far (0: not pointing), the treasure he points at (0: none left), where he was, his turn and tilt.
    internal const int DCount = 0, DTarget = 4, DPlace = 8, DYaw = 20, DPitch = 21, DataBytes = 24;
    private const int Frame = 0x60, Vector = 0x20, SavedArguments = 0x30;

    private sealed class Asm
    {
        public readonly UniversalAsmPart Part = new();
        public void I(int op, int rs, int rt, int imm) => Part.Emit(UniversalMips.EncodeI(op, rs, rt, imm));
        public void R(int rs, int rt, int rd, int sh, int fn) => Part.Emit((uint)(rs << 21 | rt << 16 | rd << 11 | sh << 6 | fn));
        public void L(string name) => Part.Label(name);
        public void Nop() => Part.Emit(0);
        public void Li(int r, int v) => I(9, Zero, r, v);
        public void Move(int rd, int rs) => R(rs, Zero, rd, 0, 0x21);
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
        public void Sw(int rt, int rs, int off) => I(43, rs, rt, off);
        public void Sb(int rt, int rs, int off) => I(40, rs, rt, off);
        public void Beq(int rs, int rt, string l) { Part.Emit(UniversalMips.EncodeI(4, rs, rt, 0), new(UniversalFixKind.BranchLabel, Label: l)); Nop(); }
        public void Bne(int rs, int rt, string l) { Part.Emit(UniversalMips.EncodeI(5, rs, rt, 0), new(UniversalFixKind.BranchLabel, Label: l)); Nop(); }
        public void J(string label) { Part.Emit(UniversalMips.EncodeJ(2, 0), new(UniversalFixKind.JumpLabel, Label: label)); Nop(); }
        public void Jal(string label) { Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label)); Nop(); }
        public void Call(uint target) { Part.Emit(UniversalMips.EncodeJ(3, target)); Nop(); }
        public void Ret() { Part.Emit(UniversalMips.JrRa); Nop(); }
        public void Subu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x23);
        public void Addu(int rd, int rs, int rt) => R(rs, rt, rd, 0, 0x21);
        public void Sra(int rd, int rt, int sh) => R(0, rt, rd, sh, 3);
        public void Sll(int rd, int rt, int sh) => R(0, rt, rd, sh, 0);
    }

    /// <summary>The program at <paramref name="at"/>, in front of <paramref name="levelUpdate"/>.</summary>
    public static (byte[] Bytes, uint Entry) Program(uint at, uint levelUpdate)
    {
        var a = new Asm();
        a.L("entry");
        a.Part.Emit(EntryMarker);
        a.Beq(Zero, Zero, "start");                                             // over the next word (read by NextUpdate)
        a.Part.Emit(levelUpdate);
        a.L("start");
        a.I(9, Sp, Sp, -Frame);
        a.Sw(Ra, Sp, 0x5C); a.Sw(S0, Sp, 0x58); a.Sw(S1, Sp, 0x54); a.Sw(S2, Sp, 0x50); a.Sw(S3, Sp, 0x4C);
        for (int i = 0; i < 4; i++) a.Sw(A0 + i, Sp, SavedArguments + 4 * i);
        a.LaLabel(S0, "data");
        a.Jal("ready");
        a.Move(S2, V0);
        a.Bne(V0, Zero, "keep");
        a.Sw(Zero, S0, DCount);
        a.J("update");
        a.L("keep");                                                            // where he is before the game moves him
        for (int i = 0; i < 3; i++) { a.Lw(T0, S1, 0xC + 4 * i); a.Sw(T0, S0, DPlace + 4 * i); }
        a.L("update");
        for (int i = 0; i < 4; i++) a.I(35, Sp, A0 + i, SavedArguments + 4 * i);
        a.Call(levelUpdate);
        a.Beq(S2, Zero, "out");
        a.Jal("ready");                                                         // still his own master? (he may have seen a gem to fetch)
        a.Bne(V0, Zero, "point");
        a.Sw(Zero, S0, DCount);
        a.J("out");

        a.L("point");
        a.Lw(T0, S0, DCount); a.I(9, T0, T1, 1); a.Sw(T1, S0, DCount);
        a.Bne(T0, Zero, "called");
        a.Sw(Zero, S0, DTarget);
        a.Move(A0, S1); a.Move(A1, Zero); a.Move(A2, Zero); a.Call(RowSound);   // he buzzes as he sets off
        a.J("search");
        a.L("called");
        a.I(12, T0, T1, SearchEvery - 1); a.Beq(T1, Zero, "search");
        a.Lw(T0, S0, DTarget); a.Beq(T0, Zero, "none");
        a.Lbu(T1, T0, 0x48); a.I(11, T1, T1, PutAway); a.Bne(T1, Zero, "found");

        // The nearest treasure: t0 the row, s2 the best so far, t9 its distance (squared, in 64ths).
        a.L("search");
        a.LwAbs(T0, Mobys); a.Move(S2, Zero); a.I(15, 0, T9, 0x7FFF);
        a.La(T8, SpyroPosition);
        a.L("row");
        a.Lbu(T1, T0, 0x48); a.Li(T2, ListEnd); a.Beq(T1, T2, "searched");
        a.I(11, T1, T2, PutAway); a.Beq(T2, Zero, "next");
        a.I(37, T0, T1, 0x36); a.Nop(); a.I(9, T1, T1, -FirstGem); a.I(11, T1, T2, GemKinds); a.Bne(T2, Zero, "gem");
        a.Lbu(T1, T0, 0x53); a.I(9, T1, T1, -FirstGem); a.I(11, T1, T2, GemKinds); a.Bne(T2, Zero, "measure");
        a.J("next");
        a.L("gem");
        a.Lbu(T1, T0, 0x49); a.Li(T2, FlyingToSpyro); a.Beq(T1, T2, "next");    // already Spyro's
        a.L("measure");
        a.Move(T4, Zero);
        for (int i = 0; i < 3; i++)
        {
            a.I(35, T0, T1, 0xC + 4 * i); a.I(35, T8, T2, 4 * i); a.Nop(); a.Subu(T1, T1, T2); a.Sra(T1, T1, 6);
            a.R(T1, T1, 0, 0, 0x18); a.R(0, 0, T2, 0, 0x12); a.Nop(); a.Addu(T4, T4, T2);   // mult, mflo
        }
        a.R(T4, T9, T5, 0, 0x2B); a.Beq(T5, Zero, "next");                      // sltu
        a.Move(T9, T4); a.Move(S2, T0);
        a.L("next");
        a.I(9, T0, T0, 0x58); a.J("row");
        a.L("searched");
        a.Sw(S2, S0, DTarget);
        a.Move(T0, S2);
        a.Beq(T0, Zero, "none");

        // The way to it (in 16ths: the game's own length overflows over a level's whole width), its turn and its tilt.
        a.L("found");
        a.La(T8, SpyroPosition);
        for (int i = 0; i < 3; i++)
        {
            a.I(35, T0, T1, 0xC + 4 * i); a.I(35, T8, T2, 4 * i); a.Nop(); a.Subu(T1, T1, T2); a.Sra(T1, T1, 4); a.Sw(T1, Sp, Vector + 4 * i);
        }
        a.I(9, Sp, A0, Vector); a.Li(A1, 1); a.Call(Magnitude);
        a.Move(S3, V0); a.Bne(V0, Zero, "far"); a.Li(S3, 1);
        a.L("far");
        a.I(35, Sp, A0, Vector); a.I(35, Sp, A1, Vector + 4); a.Move(A2, Zero); a.Call(Atan2); a.Sb(V0, S0, DYaw);
        a.I(9, Sp, A0, Vector); a.Move(A1, Zero); a.Call(Magnitude);
        a.Move(A0, V0); a.I(35, Sp, A1, Vector + 8); a.Move(A2, Zero); a.Call(Atan2);
        a.I(12, V0, A0, 0xFF); a.Move(A1, Zero); a.Li(A2, 48); a.Call(ClampAngle); a.Sb(V0, S0, DPitch);
        // Out along it, and in again: a dart every 16 frames.
        a.Lw(T0, S0, DCount); a.I(12, T0, T0, 15); a.I(11, T0, T1, 8); a.Bne(T1, Zero, "out_or_in"); a.Li(T1, 15); a.Subu(T0, T1, T0);
        a.L("out_or_in");
        a.Li(T1, DartStep); a.R(T0, T1, 0, 0, 0x18); a.R(0, 0, A2, 0, 0x12); a.Nop(); a.I(9, A2, A2, Reach);
        a.I(9, Sp, A0, Vector); a.Move(A1, S3); a.Call(ScaleTo);
        a.J("place");

        // None left: in front of Spyro, facing him, his head going from side to side.
        a.L("none");
        a.Li(T0, Reach); a.Sw(T0, Sp, Vector); a.Sw(Zero, Sp, Vector + 4); a.Sw(Zero, Sp, Vector + 8);
        a.La(A0, SpyroMatrix); a.I(9, Sp, A1, Vector); a.Move(A2, A1); a.Call(RotateBy);
        a.Lw(T0, S0, DCount); a.I(12, T0, T0, 15); a.I(11, T0, T1, 8); a.Bne(T1, Zero, "left_or_right"); a.Li(T1, 15); a.Subu(T0, T1, T0);
        a.L("left_or_right");
        a.Sll(T0, T0, 3); a.LbuAbs(T1, SpyroFacing); a.Addu(T0, T0, T1); a.I(9, T0, T0, 128 - 28); a.Sb(T0, S0, DYaw); a.Sb(Zero, S0, DPitch);

        // There, a quarter of the way a frame from where he was; never into the ground or a wall.
        a.L("place");
        a.La(T8, SpyroPosition);
        for (int i = 0; i < 3; i++)
        {
            a.I(35, T8, T1, 4 * i); a.I(35, Sp, T2, Vector + 4 * i); a.I(35, S0, T3, DPlace + 4 * i); a.Addu(T1, T1, T2);
            if (i == 2) a.I(9, T1, T1, Above);
            a.Subu(T1, T1, T3); a.Sra(T1, T1, 2); a.Addu(T1, T1, T3); a.Sw(T1, S1, 0xC + 4 * i);
        }
        a.I(9, S1, A0, 0xC); a.Li(A1, 0x100); a.Li(A2, 0x100); a.Call(SphereHit);
        a.Beq(V0, Zero, "clear");
        a.I(9, S1, A0, 0xC); a.La(A1, CollisionPoint); a.Call(Copy);
        a.L("clear");
        a.Lbu(A1, S0, DYaw); a.Move(A0, S1); a.Li(A2, 0x18); a.Move(A3, Zero); a.Sw(Zero, Sp, 0x10); a.Call(TurnTo);
        a.Lbu(T0, S0, DPitch); a.Sb(T0, S1, 0x45); a.Sb(Zero, S1, 0x44);
        a.Move(A0, S1); a.Li(A1, 4); a.Call(UpdateRow);

        a.L("out");
        a.I(35, Sp, Ra, 0x5C); a.I(35, Sp, S0, 0x58); a.I(35, Sp, S1, 0x54); a.I(35, Sp, S2, 0x50); a.I(35, Sp, S3, 0x4C);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, Frame);

        // ready: v0 = 1 when he is to point now (in play, the buttons held, Sparx there and free), s1 = his row.
        a.L("ready");
        a.Move(V0, Zero);
        a.LwAbs(T0, GameState); a.Bne(T0, Zero, "not");
        a.LwAbs(T1, Held);
        a.I(12, T1, T2, CameraButtons); a.Li(T3, CameraButtons); a.Beq(T2, T3, "asked");
        a.I(12, T1, T2, StickClick); a.Beq(T2, Zero, "not");
        a.L("asked");
        a.LwAbs(S1, SparxMoby); a.Beq(S1, Zero, "not");
        a.I(37, S1, T0, 0x36); a.Li(T1, SparxClass); a.Bne(T0, T1, "not");
        a.Lbu(T0, S1, 0x49); a.Li(T1, SceneSubstate); a.Beq(T0, T1, "not");
        a.Lw(T0, S1, 0); a.Beq(T0, Zero, "not"); a.Lw(T0, T0, 0x10); a.Bne(T0, Zero, "not");
        a.Li(V0, 1);
        a.L("not");
        a.Ret();

        a.L("data");
        for (int i = 0; i < DataBytes; i += 4) a.Part.Emit(0);
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([a.Part], at);
        return (code, labels["entry"]);
    }

    /// <summary>Bytes a level needs for it.</summary>
    public static int ProgramBytes { get; } = Program(UniversalOverlay.Base, UniversalOverlay.Base).Bytes.Length;

    /// <summary>What the program at <paramref name="entry"/> runs as the level's update; null when it is not this program.</summary>
    public static uint? NextUpdate(ReadOnlySpan<byte> overlay, uint entry)
    {
        long at = (long)entry - UniversalOverlay.Base;
        return (entry & 3) == 0 && at >= 0 && at + NextOffset + 4 <= overlay.Length && BinaryPrimitives.ReadUInt32LittleEndian(overlay[(int)at..]) == EntryMarker
            ? BinaryPrimitives.ReadUInt32LittleEndian(overlay[(int)(at + NextOffset)..]) : null;
    }

    /// <summary>Whether the level (its update binding in <paramref name="exe"/>) already has it.</summary>
    public static bool Carries(byte[] exe, int levelId, ReadOnlySpan<byte> overlay)
    {
        if (!UniversalExeBindings.Read(exe, levelId).TryGetValue(UniversalExeBindings.UpdateGlobal, out var update)) return false;
        uint at = update.Value;
        if (NativeMobySaveMap.Leaf(overlay, at) != null)
            at = UniversalMips.BranchTarget(BinaryPrimitives.ReadUInt32LittleEndian(overlay[(int)(at - UniversalOverlay.Base)..]), at);
        return NextUpdate(overlay, at) != null;
    }

    /// <summary>One level with it: its new overlay, with its update binding and copy buffer in <paramref name="exe"/>; null when the
    /// level's memory has no room.</summary>
    public static byte[]? Install(byte[] exe, int levelId, byte[] overlay, byte[] levelData)
    {
        var bindings = UniversalExeBindings.Read(exe, levelId);
        var ov = new UniversalOverlay(overlay, bindings);
        var (bytes, update, copy) = NativeLevelProgram.Lay(overlay, ov.Update, ov.CopyBuffer, at => Program(at, ov.Update));
        var data = new UniversalLevelData(levelData);
        if (!GameRam.HasRoomFor(levelId, data, ov.CopyBuffer, copy)) return null;
        GameRam.Current?.AddedByChoice(levelId, (long)UniversalMobyComposer.RuntimeEnd(data, copy) - UniversalMobyComposer.RuntimeEnd(data, ov.CopyBuffer));
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.UpdateGlobal], update);
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.CopyBufferGlobal], copy);
        return bytes;
    }

    /// <summary>The export step: with the setting on, every listed level gets it, after everything else that takes over a level's
    /// update (swimming, Spyro's look). Nothing happens with it off.</summary>
    public static void ApplyForExport(IDictionary<int, byte[]> replacements, Func<int, byte[]> entryBytes, byte[] exe,
        IEnumerable<LevelDefinition> levels)
    {
        if (Volatile.Read(ref s_scope) is not { On: true } scope) return;
        RequireGame(exe);
        SteadyCamera(exe);
        foreach (var level in levels)
        {
            if (level.SourceWadEntry < 1) continue;
            byte[] Current(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : entryBytes(entry);
            byte[] overlay = Current(level.SourceWadEntry - 1);
            if (Carries(exe, level.LevelId, overlay)) continue;
            if (Install(exe, level.LevelId, overlay, Current(level.SourceWadEntry)) is { } added) replacements[level.SourceWadEntry - 1] = added;
            else scope.LevelsWithout.Add(level.DisplayName);
        }
    }

    /// <summary>A level of the new world (slots 70-74) with it, on its template's bindings; null with the setting off or without room
    /// (then noted).</summary>
    public static byte[]? ApplyToWorldLevel(byte[] exe, int templateLevelId, string name, byte[] overlay, byte[] levelData)
    {
        if (Volatile.Read(ref s_scope) is not { On: true } scope || Carries(exe, templateLevelId, overlay)) return null;
        RequireGame(exe);
        SteadyCamera(exe);
        var added = Install(exe, templateLevelId, overlay, levelData);
        if (added == null) scope.LevelsWithout.Add(name);
        return added;
    }

    /// <summary>The camera stays still while both of its buttons are held (once; a changed routine is refused).</summary>
    internal static void SteadyCamera(byte[] exe)
    {
        var at = exe.AsSpan(checked((int)(CameraTurn - UniversalExeBindings.ExeBase)), 4 * CameraTurnGame.Length);
        uint[] now = new uint[CameraTurnGame.Length];
        for (int i = 0; i < now.Length; i++) now[i] = BinaryPrimitives.ReadUInt32LittleEndian(at[(4 * i)..]);
        if (now.SequenceEqual(CameraTurnStill)) return;
        if (!now.SequenceEqual(CameraTurnGame)) throw new InvalidDataException("The camera's buttons work differently in this game, so Sparx can't be taught to point to treasure.");
        for (int i = 0; i < now.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(at[(4 * i)..], CameraTurnStill[i]);
    }

    /// <summary>Refuses an executable whose routines are not where the USA game has them.</summary>
    private static void RequireGame(byte[] exe)
    {
        foreach (var (address, word) in Expected)
            if (BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(checked((int)(address - UniversalExeBindings.ExeBase)))) != word)
                throw new InvalidDataException("The game's program is not the USA game's, so Sparx can't be taught to point to treasure.");
    }
}
