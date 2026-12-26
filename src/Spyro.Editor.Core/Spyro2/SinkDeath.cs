using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Where a game keeps what Spyro's sinking state (30) reads and writes, and the executable's routines it calls
/// (Spyro 2 USA and Year of the Dragon USA Rev 1 are twins: the same code at other addresses).</summary>
public sealed record SinkGame(
    string Name,
    uint State, uint StateTime, uint Medium, uint Moving, uint Fall, uint Health, uint SoundHandle, uint SoundId, uint Sinking, uint Jumped,
    uint CameraHold, uint Pad, uint Frames, uint SpyroPos, uint Speed1, uint Speed2, uint Floor,
    uint AnimTable, uint ParticleSpawn, uint Sounds,
    uint ZeroVector, uint CopyVector, uint Step1, uint Step2, uint FindFloor, uint PlaySound, uint Die, uint SetState)
{
    /// <summary>Further words the game's own sinking start clears (Year of the Dragon: two).</summary>
    public IReadOnlyList<uint> AlsoCleared { get; init; } = [];
    /// <summary>The particles' sprite table (one pointer per particle kind to a 12-byte entry: [kind, 0, 8, 0], then the
    /// sprite's u0 v0 palette and u1 v1 page words, which the executable's particle drawing reads) and the particle pool's
    /// next free record (32-byte records: kind, type, ..., colour bytes +12-14, drawing code +15); 0: no splash of ours.</summary>
    public uint ParticleTable { get; init; }
    public uint ParticleNext { get; init; }
    /// <summary>The particle kind whose sprite is the water's spray (the swimming levels' splash, Spyro 2 kind 46).</summary>
    public int SprayKind { get; init; } = 46;
    /// <summary>Year of the Dragon's third per-frame hook does one call for the state: (routine, its argument).</summary>
    public (uint Routine, uint Argument)? Extra { get; init; }
    public uint SpyroZ => SpyroPos + 8;
}

/// <summary>Spyro sinking in a deadly liquid and losing a life, as the games' own sinking ground does (Spyro 2's Mystic
/// Marsh, Year of the Dragon's Charmed Ridge), for levels that have no sinking of their own (2026-11-29, the owner: "the
/// death effect should be the same drowning effect when going into bad water like in spyro 1").
/// <para>Measured in the emulator (both games alike): the executable's ground-kind handler, on deadly sinking ground (type
/// 0, first parameter set), takes all of Spyro's health (-1), sets a 90-frame timer and puts him in state 30 through the
/// state setter. The state's moves are the level's own code: the setter calls the level's enter hook with the state, and
/// three executable state switches call the level's per-frame hooks for it. Mystic Marsh's state-30 cases (the program
/// below does the same): on entering, medium 7, the fall speed 0, a splash (particle kind 5) and its sinking sound; each
/// frame his speeds zeroed, the fall speed growing by 512 a frame (to 0x9000) and his height going down by the growth / 64
/// (about half a unit a frame, the camera staying above), the floor under him looked up for his shadow; once the fall
/// speed passes 0x8FFF (about 72 frames) the executable's life-lost routine (the fade, a life, the start again); on sinking
/// ground that is not deadly (health left) X between his 16th and 60th frame in it throws him out (state 5), after that
/// his health is taken. Spyro shows
/// piece 30 of his level-local animations (wings up, flailing), which only the four sinking levels carry: the editor
/// brings it with the level when there is memory for it, else he shows his falling-over animation (31, always loaded).</para>
/// <para>The program: one block of words (magic, wrappers, handlers, end mark). Each wrapper runs in place of a hook: on
/// state 30 it goes to the handler, which returns to the executable; on any other state it does what the hook did
/// (Spyro 2: the hook's first two instructions, moved into the wrapper, then the rest of the hook; Year of the Dragon: the
/// hook itself, which the overlay's header names).</para></summary>
public static class SinkProgram
{
    /// <summary>"SNK1": the program's first word.</summary>
    public const uint Magic = 0x314B4E53;
    /// <summary>"SNK.": its last word (so the program's end is never taken for padding).</summary>
    public const uint EndMark = 0x2E4B4E53;
    public const int SinkState = 30, FallbackAnimation = 31;
    /// <summary>The splash (2026-11-30): one particle of kind <see cref="SplashKind"/> for each of <see cref="SplashVelocities"/>
    /// at Spyro (every level's particle code of both games spawns kind 0 at a given place, moving at a given speed, see-through
    /// and fading over 32 frames: the sparks of a gem), drawn with the water's spray sprite (the level's own,
    /// <see cref="SinkGame.SprayKind"/>, else one brought into its texture memory) while the splash lasts
    /// (<see cref="SplashFrames"/> frames: kind 0's own sprite back after).</summary>
    public const int SplashKind = 0, SplashFrames = 40;
    /// <summary>The splash particles' speeds (world units a frame, x y z): a ring of eight out and up, four more nearly
    /// straight up.</summary>
    public static readonly IReadOnlyList<(int X, int Y, int Z)> SplashVelocities =
    [
        (24, 0, 40), (17, 17, 40), (0, 24, 40), (-17, 17, 40), (-24, 0, 40), (-17, -17, 40), (0, -24, 40), (17, -17, 40),
        (6, 6, 64), (-6, 6, 64), (-6, -6, 64), (6, -6, 64),
    ];

    public enum Handler { Enter, Still, Sink, Death, Extra }

    /// <summary>One hook the program takes over: which handler state 30 goes to, the hook (Spyro 2: its address, whose first
    /// two words the wrapper carries; Year of the Dragon: the function the header named, 0 when none) and, for Spyro 2,
    /// those two words.</summary>
    public sealed record Wrap(Handler Handler, uint Hook, uint[]? Moved = null);

    /// <summary>The program assembled to run at <paramref name="at"/>; the labels are "W0".. (wrappers, in order) and the
    /// handlers' names.</summary>
    public static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Assemble(SinkGame g, uint at, IReadOnlyList<Wrap> wraps, bool piece, (uint UvPalette, uint UvPage)? spray = null)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Sink");
        void LwAbs(string r, uint a) => c.LuiHi(r, a).LoLoad(0x23, r, r, a);
        void SwAbs(string r, string tmp, uint a) => c.LuiHi(tmp, a).LoLoad(0x2B, r, tmp, a);
        void SbAbs(string r, string tmp, uint a) => c.LuiHi(tmp, a).LoLoad(0x28, r, tmp, a);
        static uint Jalr(int rs) => (uint)(rs << 21) | (31u << 11) | 9u;
        c.Word(Magic);
        for (int k = 0; k < wraps.Count; k++)
        {
            var w = wraps[k];
            c.Label("W" + k);
            if (w.Handler == Handler.Enter) c.Li("t1", SinkState).Beq("a0", "t1", "Enter").Nop();
            else { LwAbs("t0", g.State); c.Li("t1", SinkState).Beq("t0", "t1", w.Handler.ToString()).Nop(); }
            if (w.Moved is { Length: 2 } moved) c.Word(moved[0]).Word(moved[1]).J(w.Hook + 8).Nop();
            else if (w.Hook == 0) c.Jr("ra").Nop();
            else c.J(w.Hook).Nop();
        }
        var used = wraps.Select(w => w.Handler).ToHashSet();

        // Entering the state (the enter hook's case 30).
        c.Label("Enter").Addiu("sp", "sp", -32).Sw("ra", 24, "sp");
        c.Li("t0", 7); SwAbs("t0", "t1", g.Medium);
        c.Li("t0", 1); SbAbs("t0", "t1", g.Sinking);
        c.Li("t0", 15); SwAbs("t0", "t1", g.CameraHold);
        SwAbs("zero", "t1", g.Moving); SwAbs("zero", "t1", g.Fall);
        foreach (uint a in g.AlsoCleared) SwAbs("zero", "t1", a);
        if (!piece)
        {
            // No piece 30 in the level: his falling-over animation (always loaded) in its place.
            LwAbs("t0", g.AnimTable); c.Nop();
            c.Lw("t1", 4 * FallbackAnimation, "t0").Nop().Sw("t1", 4 * SinkState, "t0");
        }
        // The splash (the level's particle code, when it has any particles).
        LwAbs("t0", g.ParticleSpawn); c.Nop();
        c.Beqz("t0", "E1").Nop();
        bool splash = g.ParticleTable != 0;
        void LwL(string r, string label, int off = 0) => c.LuiHi(r, label, off).LoLoad(0x23, r, r, label, off);
        void SwL(string r, string tmp, string label, int off = 0) => c.LuiHi(tmp, label, off).LoLoad(0x2B, r, tmp, label, off);
        if (splash)
        {
            // The spray sprite: the level's own (its swimming splash), else the one Create BIN brought (none: the game's
            // own stars). Kind 10's sprite is the spray while the splash lasts (Death puts it back).
            c.Sw("t0", 28, "sp");
            c.La("t2", "Desc");
            LwAbs("t3", g.ParticleTable + 4 * (uint)g.SprayKind); c.Nop();
            c.Beqz("t3", "EBrought").Nop();
            c.Lw("t4", 4, "t3").Lw("t5", 8, "t3").Nop();
            c.Sw("t4", 4, "t2").Sw("t5", 8, "t2");
            c.B("EHave").Nop();
            c.Label("EBrought"); LwL("t4", "Desc", 4); c.Nop();
            c.Beqz("t4", "EPlain").Nop();
            c.Label("EHave");
            LwL("t4", "Saved"); c.Nop();
            c.Bnez("t4", "EKept").Nop();
            LwAbs("t4", g.ParticleTable + 4 * SplashKind); c.Nop();
            SwL("t4", "t1", "Saved");
            c.Label("EKept");
            SwAbs("t2", "t1", g.ParticleTable + 4 * SplashKind);
            // One particle at Spyro for each speed (the speed's offset in the list kept on the stack over the call).
            c.Sw("zero", 16, "sp");
            c.Label("ESpark").Lw("t0", 28, "sp").Lw("t1", 16, "sp");
            c.Li("a0", 1).Li("a1", SplashKind).La("a2", g.SpyroPos).La("a3", "Vel").Addu("a3", "a3", "t1").Word(Jalr(8)).Nop();
            c.Lw("t1", 16, "sp").Nop().Addiu("t1", "t1", 12).Sw("t1", 16, "sp");
            c.Slti("t2", "t1", 12 * SplashVelocities.Count).Bnez("t2", "ESpark").Nop();
            c.B("E1").Nop();
            c.Label("EPlain").Lw("t0", 28, "sp").Nop();
        }
        c.Li("a0", 5).Li("a1", 10).Move("a2", "zero").Word(Jalr(8)).Move("a3", "zero");
        // The sinking sound, where the level has one in Spyro's sound slot 14.
        c.Label("E1"); LwAbs("t0", g.Sounds); c.Nop();
        c.Beqz("t0", "E2").Nop();
        c.Lbu("a0", 14, "t0").Li("t1", 0xFF).Beq("a0", "t1", "E2").Nop();
        SwAbs("a0", "t1", g.SoundId);
        c.Move("a1", "zero").Jal(g.PlaySound).Move("a2", "zero");
        SwAbs("v0", "t1", g.SoundHandle);
        c.Label("E2").Lw("ra", 24, "sp").Addiu("sp", "sp", 32).Jr("ra").Nop();

        // Each frame: no speed.
        c.Label("Still").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        c.La("a0", g.Speed1).Jal(g.ZeroVector).Nop();
        c.La("a0", g.Speed2).Jal(g.ZeroVector).Nop();
        c.Lw("ra", 16, "sp").Addiu("sp", "sp", 24).Jr("ra").Nop();

        // Each frame: down into the liquid (height += fall / 64, fall += frames x 512 up to 0x9000 (9,600 with health
        // left), height -= fall / 64), the floor under him looked up as the game's own does.
        c.Label("Sink").Addiu("sp", "sp", -40).Sw("ra", 32, "sp");
        c.La("t2", g.SpyroZ).Lw("t3", 0, "t2");
        LwAbs("t4", g.Fall); LwAbs("t5", g.Frames); c.Nop();
        c.Sra("t6", "t4", 6).Addu("t3", "t3", "t6").Sw("t3", 0, "t2");
        c.Sll("t5", "t5", 9).Addu("t4", "t4", "t5");
        LwAbs("t7", g.Health); c.Nop();
        c.Slti("t6", "t7", 0).Bnez("t6", "SDead").Nop();
        c.Slti("t6", "t4", 9601).Bnez("t6", "SKeep").Nop().Li("t4", 9600).B("SKeep").Nop();
        c.Label("SDead").Li("t6", 0x9001).Subu("t7", "t4", "t6").Slti("t7", "t7", 0).Bnez("t7", "SKeep").Nop().Li("t4", 0x9000);
        c.Label("SKeep"); SwAbs("t4", "t1", g.Fall);
        c.Jal(g.Step1).Nop().Jal(g.Step2).Nop();
        c.Addiu("a0", "sp", 16).La("a1", g.SpyroPos).Jal(g.CopyVector).Nop();
        c.Lw("t0", 24, "sp").Nop().Addiu("t0", "t0", 1024).Sw("t0", 24, "sp");
        c.Addiu("a0", "sp", 16).Jal(g.FindFloor).Li("a1", 3072);
        SwAbs("v0", "t1", g.Floor);
        LwAbs("t0", g.Fall); c.La("t2", g.SpyroZ).Lw("t3", 0, "t2").Sra("t0", "t0", 6).Subu("t3", "t3", "t0").Sw("t3", 0, "t2");
        c.Lw("ra", 32, "sp").Addiu("sp", "sp", 40).Jr("ra").Nop();

        // Each frame: the life goes once he is under (fall speed past 0x8FFF). With health left (sinking ground that is not
        // deadly; none on deadly ground): X pressed between his 16th and 60th frame in the state throws him out (state 5),
        // from his 61st his health is taken, as the games' own.
        c.Label("Death").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        if (splash)
        {
            // The splash over (its particles gone): kind 10's own sprite back.
            LwL("t0", "Saved"); c.Nop();
            c.Beqz("t0", "DKept").Nop();
            LwAbs("t1", g.StateTime); c.Nop();
            c.Slti("t1", "t1", SplashFrames).Bnez("t1", "DKept").Nop();
            SwAbs("t0", "t1", g.ParticleTable + 4 * SplashKind);
            SwL("zero", "t1", "Saved");
            c.Label("DKept");
        }
        LwAbs("t0", g.Pad); c.Nop();
        c.Andi("t0", "t0", 0x40).Beqz("t0", "D1").Nop().Li("t1", 1); SbAbs("t1", "t2", g.Jumped);
        c.Label("D1"); LwAbs("t0", g.Health); c.Nop();
        c.Slti("t1", "t0", 0).Beqz("t1", "DAlive").Nop();
        LwAbs("t1", g.Fall); c.Li("t2", 0x9000).Subu("t3", "t1", "t2").Slti("t3", "t3", 0).Bnez("t3", "DOut").Nop();
        c.Li("t4", -1); SwAbs("t4", "t1", g.SoundHandle);
        c.Jal(g.Die).Nop().B("DOut").Nop();
        c.Label("DAlive"); LwAbs("t0", g.StateTime); c.Nop();
        c.Slti("t1", "t0", 61).Bnez("t1", "DEarly").Nop();
        c.Li("t4", -1); SwAbs("t4", "t1", g.Health); c.B("DOut").Nop();
        c.Label("DEarly").Slti("t1", "t0", 16).Bnez("t1", "DOut").Nop();
        c.LuiHi("t2", g.Jumped).LoLoad(0x24, "t2", "t2", g.Jumped).Nop().Beqz("t2", "DOut").Nop();
        if (splash)
        {
            LwL("t0", "Saved"); c.Nop();
            c.Beqz("t0", "DThrow").Nop();
            SwAbs("t0", "t1", g.ParticleTable + 4 * SplashKind);
            SwL("zero", "t1", "Saved");
            c.Label("DThrow");
        }
        c.Jal(g.SetState).Li("a0", 5);
        c.Label("DOut").Lw("ra", 16, "sp").Addiu("sp", "sp", 24).Jr("ra").Nop();

        if (g.Extra is { } extra)
        {
            c.Label("Extra").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
            c.La("a0", extra.Argument).Jal(extra.Routine).Nop();
            c.Lw("ra", 16, "sp").Addiu("sp", "sp", 24).Jr("ra").Nop();
        }
        else if (used.Contains(Handler.Extra)) throw new ArgumentException("This game has no extra per-frame call.", nameof(wraps));
        if (splash)
        {
            // Data: the spray's sprite entry (kind 10's header, then the brought sprite's words; 0: none brought) and kind
            // 10's own entry while the splash lasts.
            c.Label("Desc").Word(0x00080000u | (uint)SplashKind).Word(spray?.UvPalette ?? 0).Word(spray?.UvPage ?? 0);
            c.Label("Saved").Word(0);
            c.Label("Vel");
            foreach (var (x, y, z) in SplashVelocities) c.Word((uint)x).Word((uint)y).Word((uint)z);
        }
        c.Word(EndMark);
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (name, index) in c.Labels) labels.Add(name, at + 4 * (uint)index);
        return (c.Encode(labels), labels);
    }

    /// <summary>The two sprite-entry words of a 32 x 32 4-bit sprite at <paramref name="at"/> (halfwords of the level's half of
    /// texture memory, x 0-511, rows 0-511) with its 16 colours at <paramref name="clut"/>: u0 v0 and the palette word, u1 v1
    /// and the page word (blend 1, added, as the games' own spray).</summary>
    public static (uint UvPalette, uint UvPage) SprayWords((int X, int Y) at, (int X, int Y) clut)
    {
        int absX = at.X + 512, pageX = absX / 64 * 64, u0 = (absX - pageX) * 4, v0 = at.Y % 256;
        uint page = (uint)(pageX / 64 | (at.Y / 256) << 4 | 1 << 5), palette = (uint)((clut.X + 512) / 16 | clut.Y << 6);
        return ((uint)(u0 | v0 << 8) | palette << 16, (uint)((u0 + 31) | (v0 + 31) << 8) | page << 16);
    }

    /// <summary>A 32 x 32 4-bit sprite (8 halfwords a row) and its 16 colours read from a level's half of texture memory
    /// (<paramref name="vram"/>: 512 x 512 halfwords).</summary>
    public static (ushort[] Pixels, ushort[] Clut) Sprite(ReadOnlySpan<byte> vram, (int X, int Y, int ClutX, int ClutY) at)
    {
        var pixels = new ushort[8 * 32];
        for (int r = 0; r < 32; r++) for (int x = 0; x < 8; x++) pixels[r * 8 + x] = BinaryPrimitives.ReadUInt16LittleEndian(vram[((((at.Y + r) * 512) + at.X + x) * 2)..]);
        var clut = new ushort[16];
        for (int i = 0; i < 16; i++) clut[i] = BinaryPrimitives.ReadUInt16LittleEndian(vram[(((at.ClutY * 512) + at.ClutX + i) * 2)..]);
        return (pixels, clut);
    }

    /// <summary>Where the program starts in a level's code (the offset of its magic word; -1: none).</summary>
    public static int Find(ReadOnlySpan<byte> overlay)
    {
        for (int at = 0; at + 4 <= overlay.Length; at += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay[at..]) == Magic) return at;
        return -1;
    }

    /// <summary>Spyro's level-local animation pieces in a model list's slot 0 ([id][length][data]..., ended by -1): each
    /// piece's id and where it lies (offset of its id word), and where the end word lies (-1: not laid out so).</summary>
    public static (List<(int Id, int At, int Length)> Pieces, int End) Pieces(ReadOnlySpan<byte> data, int at, int limit)
    {
        List<(int, int, int)> list = [];
        for (int k = 0; k < 128 && at >= 0 && at + 4 <= limit; k++)
        {
            int id = BinaryPrimitives.ReadInt32LittleEndian(data[at..]);
            if (id == -1) return (list, at);
            if (at + 8 > limit) break;
            int length = BinaryPrimitives.ReadInt32LittleEndian(data[(at + 4)..]);
            if (id is < 0 or > 63 || length <= 0 || length > 0x40000 || length % 4 != 0 || at + 8 + length > limit) break;
            list.Add((id, at, length));
            at += 8 + length;
        }
        return (list, -1);
    }

    /// <summary>The piece <paramref name="id"/> as stored ([id][length][data]; null: the list has none).</summary>
    public static byte[]? Piece(ReadOnlySpan<byte> data, int at, int limit, int id)
    {
        var (pieces, _) = Pieces(data, at, limit);
        foreach (var p in pieces) if (p.Id == id) return data.Slice(p.At, 8 + p.Length).ToArray();
        return null;
    }
}

/// <summary>Spyro 2 (USA): the sinking death in a level without sinking ground of its own (<see cref="SinkProgram"/>).
/// <list type="bullet">
/// <item>The level's hooks are set by the loading overlay (WAD entry 1), one block of constant addresses per level
/// (<see cref="Hooks"/>, read from the release): the enter hook 0x800670A8 and the per-frame hooks 0x80067078 (speeds),
/// 0x80067074 (moves) and 0x80067010 (checks). Each hook's first two instructions (a stack frame, or a load of the state;
/// never a branch, never t0/t1) move into its wrapper and are replaced by a jump to it.</item>
/// <item>The program lies in the overlay's zero padding after the release's last word where it fits (no code reads that
/// padding: no level's code names an address there), else in a whole sector added at its end (as the editor's other
/// programs); the level's data loads after the overlay's whole sectors.</item>
/// <item>Piece 30 (7,492 bytes, the same in the four sinking levels) is brought from Mystic Marsh into the level's model
/// list slot 0, before its end word (the models after it, and their registrations, move by as much) when the level has the
/// memory (<see cref="WithSinkPiece"/>).</item>
/// <item>Crystal Glacier, Scorch, Shady Oasis and Mystic Marsh sink Spyro with their own code: nothing is added there.</item>
/// </list></summary>
public static class Spyro2SinkDeath
{
    public static readonly SinkGame Game = new("Spyro 2",
        State: 0x8006A040, StateTime: 0x8006A04C, Medium: 0x8006A048, Moving: 0x8006A044, Fall: 0x8006A13C, Health: 0x8006A248, SoundHandle: 0x8006A254, SoundId: 0x8006A258,
        Sinking: 0x8006A1AC, Jumped: 0x8006A1AE, CameraHold: 0x8006838C, Pad: 0x800683A4, Frames: 0x80067018, SpyroPos: 0x80069FF0,
        Speed1: 0x8006A078, Speed2: 0x8006A084, Floor: 0x8006A018, AnimTable: 0x80066F24, ParticleSpawn: 0x800670FC, Sounds: 0x80067020,
        ZeroVector: 0x8001BDA0, CopyVector: 0x8001BDB0, Step1: 0x8002C0F4, Step2: 0x8002CC88, FindFloor: 0x8003EE84, PlaySound: 0x80050720, Die: 0x80032E74, SetState: 0x800351D8)
    {
        ParticleTable = 0x80069E30, ParticleNext = 0x80066FD8, SprayKind = 46,
    };

    /// <summary>The levels whose particle code has the water's spray (kind 46: they swim, or Mystic Marsh); the others are
    /// given the spray's sprite by Create BIN (<see cref="WithSpray"/>).</summary>
    public static readonly IReadOnlySet<int> OwnSpray = new HashSet<int> { 0, 2, 5, 6, 7, 9, 12, 14, 19, 21, 22, 27 };
    /// <summary>Where the spray's sprite is in Mystic Marsh's texture memory (<see cref="PieceSource"/>; the level's half: x
    /// 0-511, rows 0-511): a 32 x 32 4-bit picture (8 halfwords a row) and its 16 colours; drawn added (the page's blend 1),
    /// as there.</summary>
    internal static readonly (int X, int Y, int ClutX, int ClutY) SprayAt = (288, 128, 304, 184);

    public const uint EnterGlobal = 0x800670A8, SpeedGlobal = 0x80067078, MoveGlobal = 0x80067074, CheckGlobal = 0x80067010;
    /// <summary>The level Spyro's sinking piece comes from (Mystic Marsh).</summary>
    public const int PieceSource = 22;
    /// <summary>The levels that sink Spyro with their own code (Crystal Glacier, Scorch, Shady Oasis, Mystic Marsh).</summary>
    public static readonly IReadOnlySet<int> Native = new HashSet<int> { 11, 15, 16, 22 };

    /// <summary>Each level's hooks as the loading overlay sets them (USA): enter, speeds, moves, checks.</summary>
    public static readonly IReadOnlyList<uint[]> Hooks =
    [
        [0x8006F0A0, 0x8006D8B0, 0x8006EA3C, 0x8006F774], [0x8006EE18, 0x8006DB88, 0x8006EA48, 0x8006F1D0], [0x8006F3EC, 0x8006DCA8, 0x8006EDE0, 0x8006FC20],
        [0x8006EEEC, 0x8006E018, 0x8006EBD0, 0x8006F3DC], [0x8006E7A0, 0x8006DAA8, 0x8006E498, 0x8006EC40], [0x8006F0D0, 0x8006DBD0, 0x8006EC1C, 0x8006F9A0],
        [0x8006F6B8, 0x8006DCB0, 0x8006EF88, 0x8007004C], [0x8006EB58, 0x8006D990, 0x8006E7A4, 0x8006EF64], [0x8006EA04, 0x8006DA20, 0x8006E714, 0x8006EDE0],
        [0x8006F000, 0x8006D898, 0x8006E9D4, 0x8006F644], [0x8006E5CC, 0x8006DDE0, 0x8006E3A0, 0x8006E868], [0x8006E9FC, 0x8006DBA8, 0x8006E76C, 0x8006EE00],
        [0x8006F610, 0x8006DAC0, 0x8006F068, 0x8006FF2C], [0x8006E90C, 0x8006DB40, 0x8006E4FC, 0x8006ED80], [0x8006EB30, 0x8006D968, 0x8006E77C, 0x8006EF3C],
        [0x8006E60C, 0x8006DCB8, 0x8006E2FC, 0x8006E9F4], [0x8006E9D0, 0x8006E2A8, 0x8006E78C, 0x8006ED04], [0x8006F288, 0x8006DBC8, 0x8006EDEC, 0x8006F788],
        [0x8006ECB8, 0x8006DC48, 0x8006E8AC, 0x8006F190], [0x8006ED2C, 0x8006D930, 0x8006E850, 0x8006F180], [0x8006E258, 0x8006DAE8, 0x8006E020, 0x8006E4C0],
        [0x8006EFAC, 0x8006D898, 0x8006EAD8, 0x8006F748], [0x8006F374, 0x8006DA48, 0x8006EE04, 0x8006FDD4], [0x8006DDA0, 0x8006D790, 0x8006DC68, 0x8006DFB8],
        [0x8006EF94, 0x8006D948, 0x8006EAFC, 0x8006F420], [0x8006ECE8, 0x8006DD70, 0x8006E918, 0x8006F304], [0x8006F874, 0x8006DFD0, 0x8006F288, 0x8006FDD8],
        [0x8006EBE8, 0x8006DB14, 0x8006E7D4, 0x8006F27C], [0x8006F340, 0x8006DF58, 0x8006EEE0, 0x8006F7A4],
    ];

    /// <summary>Whether the editor can give the level the sinking death (its hooks are known and the level has none of its own).</summary>
    public static bool Supported(int level) => level >= 0 && level < Hooks.Count && !Native.Contains(level);

    /// <summary>Whether a level's new ground needs the sinking death: it brought deadly sinking ground (Spyro the Dragon's
    /// liquids) into a level without sinking of its own.</summary>
    public static bool Wanted(Spyro2Level level, Spyro2NewGround? ground) =>
        Supported(level.TemplateIndex) && ground?.Kinds is { } kinds && kinds.Any(k => k.Length >= 2 && k[0] == 0 && k[1] != 0);

    private static uint Word(byte[] b, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)(a - Spyro2Overlay.Base)));
    private static void Put(byte[] b, uint a, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan((int)(a - Spyro2Overlay.Base)), w);
    private static uint J(uint target) => (2u << 26) | ((target >> 2) & 0x03FFFFFF);

    /// <summary>Whether an instruction can move into a wrapper (no branch or jump; it reads neither t0 nor t1, which the
    /// wrapper sets before it).</summary>
    internal static bool Movable(uint w)
    {
        uint op = w >> 26, rs = (w >> 21) & 31, rt = (w >> 16) & 31;
        if (op is 1 or 2 or 3 or 4 or 5 or 6 or 7 || (op == 0 && (w & 63) is 8 or 9) || op is 16 or 18) return false;
        bool readsRt = op == 0 || op >= 40;   // R-type, stores
        return rs is not (8 or 9) && !(readsRt && rt is 8 or 9);
    }

    /// <summary>The program's wrappers for a level (enter, speeds, moves, checks), with the words each hook's start holds in
    /// <paramref name="release"/> (the level's code as released).</summary>
    internal static List<SinkProgram.Wrap> Wraps(int level, byte[] release)
    {
        var h = Hooks[level];
        SinkProgram.Handler[] handlers = [SinkProgram.Handler.Enter, SinkProgram.Handler.Still, SinkProgram.Handler.Sink, SinkProgram.Handler.Death];
        List<SinkProgram.Wrap> wraps = [];
        for (int k = 0; k < 4; k++)
        {
            uint[] moved = [Word(release, h[k]), Word(release, h[k] + 4)];
            if (!moved.All(Movable) || moved[0] == 0) throw new InvalidDataException($"{Spyro2Levels.All[level].Name}'s code does not start its state hooks the way the editor expects.");
            wraps.Add(new(handlers[k], h[k], moved));
        }
        return wraps;
    }

    /// <summary>The level's code with the program: in the release's zero padding when it fits and is untouched, else in a
    /// whole sector added at the end; each hook's first two words replaced by a jump to its wrapper. Unchanged when it
    /// carries the program already.</summary>
    public static byte[] AddToOverlay(byte[] overlay, byte[] release, Spyro2Level level, bool piece, (uint, uint)? spray = null)
    {
        if (!Supported(level.TemplateIndex)) throw new InvalidOperationException($"{level.Name} sinks Spyro with its own code.");
        if (SinkProgram.Find(overlay) >= 0) return overlay;
        if (overlay.Length < release.Length || overlay.Length % 2048 != 0) throw new InvalidDataException($"{level.Name}'s code is not laid out as the game's.");
        var wraps = Wraps(level.TemplateIndex, release);
        foreach (var w in wraps)
            if (Word(overlay, w.Hook) != w.Moved![0] || Word(overlay, w.Hook + 4) != w.Moved[1])
                throw new InvalidDataException($"{level.Name}'s state hooks were changed by another edit; the editor can't add Spyro's sinking to it.");
        int used = release.Length;
        while (used > 0 && release[used - 1] == 0) used--;
        int padAt = (used + 7) & ~7;
        int size = 4 * SinkProgram.Assemble(Game, Spyro2Overlay.Base, wraps, piece, spray).Words.Length;
        bool padFree = overlay.AsSpan(used, release.Length - used).IndexOfAnyExcept((byte)0) < 0;
        int at = padFree && padAt + size <= release.Length ? padAt : overlay.Length;
        uint start = Spyro2Overlay.Base + (uint)at;
        var (words, labels) = SinkProgram.Assemble(Game, start, wraps, piece, spray);
        byte[] result = new byte[Math.Max(overlay.Length, (at + 4 * words.Length + 2047) / 2048 * 2048)];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * i), words[i]);
        for (int k = 0; k < wraps.Count; k++)
        {
            Put(result, wraps[k].Hook, J(labels["W" + k]));
            Put(result, wraps[k].Hook + 4, 0);
        }
        return result;
    }

    /// <summary>Whether a level's code carries the program.</summary>
    public static bool Carries(byte[] overlay) => SinkProgram.Find(overlay) >= 0;

    /// <summary>The level's data with Spyro's sinking piece (30) from <paramref name="source"/> (Mystic Marsh's data) put
    /// in its model list's slot 0, before the end word: the models after it, and the registrations that name them, move
    /// by the piece's size, and the object file after them; null when the level carries it already or either list is not
    /// laid out as the game's.</summary>
    public static byte[]? WithSinkPiece(byte[] entry, byte[] source, string name)
    {
        var piece = PieceOf(source, Spyro2Levels.All[PieceSource].Name);
        if (piece is null) return null;
        var subs = Spyro2LevelData.Subfile(entry, name);
        var regs = Spyro2Models.Registered(entry);
        if (regs.Count == 0 || regs[0].Class != 0 || regs[0].EntryOffset != subs[2].Offset) return null;
        int o2 = subs[2].Offset, s2 = subs[2].Size;
        byte[] sub2 = entry.AsSpan(o2, s2).ToArray();
        var (pieces, end) = SinkProgram.Pieces(sub2, 0, sub2.Length);
        if (end < 0 || pieces.Any(p => p.Id == SinkProgram.SinkState)) return null;
        int kept = Spyro2Memory.Kept(sub2);
        byte[] newSub2 = [.. sub2.AsSpan(0, end), .. piece, .. sub2.AsSpan(end, Math.Max(kept, end + 4) - end)];
        int n = piece.Length;
        static int Align(int x) => (x + 2047) / 2048 * 2048;
        int o3 = o2 + Align(newSub2.Length);
        int s3 = subs[3].Size;
        byte[] result = new byte[o3 + s3];
        entry.AsSpan(0, o2).CopyTo(result);
        newSub2.CopyTo(result, o2);
        entry.AsSpan(subs[3].Offset, s3).CopyTo(result.AsSpan(o3));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 2 + 4), Align(newSub2.Length));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 3), o3);
        for (int k = 4; k < Spyro2LevelData.Subfiles; k++)
            if (subs[k].Size != 0) return null;   // (no Spyro 2 level has more)
        for (int i = 0; i < Spyro2Models.Registrations; i++)
        {
            int at = Spyro2Models.RegistrationOffsets + 4 * i, o = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at));
            if (o == 0) break;
            if (o > o2 + end) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), o + n);
        }
        return result;
    }

    /// <summary>The level's data with the water's spray sprite (<see cref="SprayAt"/>, from Mystic Marsh's data,
    /// <paramref name="source"/>) in texture memory nothing reads (free of its terrain textures, its models' pictures and
    /// palettes and Spyro's own page, and empty in the file), and the sprite's two entry words for the splash
    /// (<see cref="SinkProgram"/>); unchanged with no words when the level has a spray of its own (<see cref="OwnSpray"/>) or no
    /// room for one.</summary>
    public static (byte[] Entry, (uint UvPalette, uint UvPage)? Words) WithSpray(Spyro2Level level, byte[] entry, byte[] source)
    {
        if (OwnSpray.Contains(level.Index)) return (entry, null);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var from = Spyro2LevelData.Subfile(source, Spyro2Levels.All[PieceSource].Name);
        if (subs[0].Size < Spyro2LevelData.VramBytes || from[0].Size < Spyro2LevelData.VramBytes) return (entry, null);
        byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(vram) { ScreenPicturesLast = true };
        try { foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t); }
        catch (InvalidDataException) { return (entry, null); }
        foreach (var m in Spyro2TerrainCompiler.ModelBytes(entry, level.Name))
        {
            try { space.MarkModel(m); Spyro2PaletteStacks.MarkModel(space, m); }
            catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { return (entry, null); }
        }
        space.Mark(448, 256, 511, 511);
        space.MarkHeaderPictures(entry.AsSpan(subs[3].Offset, subs[3].Size));
        space.MarkScreenPictures(level.Index, entry.AsSpan(subs[1].Offset, subs[1].Size));
        space.KeepUnknown();
        if (space.Find(8, 32, 64, 8) is not { } at) return (entry, null);
        space.Mark(at.X, at.Y, at.X + 7, at.Y + 31);
        if (space.Find(16, 1, 512, 16) is not { } clut) return (entry, null);
        byte[] result = (byte[])entry.Clone();
        void Copy(int sx, int sy, int dx, int dy, int w) =>
            source.AsSpan(from[0].Offset + (sy * 512 + sx) * 2, w * 2).CopyTo(result.AsSpan(subs[0].Offset + (dy * 512 + dx) * 2));
        for (int r = 0; r < 32; r++) Copy(SprayAt.X, SprayAt.Y + r, at.X, at.Y + r, 8);
        Copy(SprayAt.ClutX, SprayAt.ClutY, clut.X, clut.Y, 16);
        return (result, SinkProgram.SprayWords(at, clut));
    }

    /// <summary>The spray's sprite as Mystic Marsh's data (<paramref name="source"/>) holds it.</summary>
    public static (ushort[] Pixels, ushort[] Clut)? SpraySprite(byte[] source)
    {
        var from = Spyro2LevelData.Subfile(source, Spyro2Levels.All[PieceSource].Name);
        return from[0].Size < Spyro2LevelData.VramBytes ? null : SinkProgram.Sprite(source.AsSpan(from[0].Offset, Spyro2LevelData.VramBytes), SprayAt);
    }

    /// <summary>Piece 30 as Mystic Marsh stores it ([30][length][data]; null: not there).</summary>
    public static byte[]? PieceOf(byte[] source, string name)
    {
        var subs = Spyro2LevelData.Subfile(source, name);
        return SinkProgram.Piece(source.AsSpan(subs[2].Offset, subs[2].Size), 0, subs[2].Size, SinkProgram.SinkState);
    }

    /// <summary>The level's code and data with Spyro's sinking death (the program, and the piece when the memory allows);
    /// refuses a level left without the memory for the program itself. <paramref name="room"/> works out the memory left
    /// for given code and data.</summary>
    public static (byte[] Overlay, byte[] Entry, bool Piece) Apply(Spyro2Level level, byte[] overlay, byte[] release, byte[] entry, byte[] pieceSource, Func<int, byte[], int> room,
        (uint, uint)? placed = null)
    {
        // The splash's spray sprite where the level has none of its own: the one its new ground placed (Spyro2NewGround.Spray),
        // else into free texture memory now (no memory taken either way).
        (uint, uint)? spray = placed;
        if (spray is null) (entry, spray) = WithSpray(level, entry, pieceSource);
        if (WithSinkPiece(entry, pieceSource, level.Name) is { } withPiece)
        {
            byte[] code = AddToOverlay(overlay, release, level, piece: true, spray);
            if (room(code.Length, withPiece) >= Spyro2LevelWriter.MemoryMargin) return (code, withPiece, true);
        }
        bool carried = Spyro2Models.Registered(entry) is { Count: > 0 } regs && SinkProgram.Pieces(entry.AsSpan(regs[0].EntryOffset), 0, entry.Length - regs[0].EntryOffset).Pieces.Any(p => p.Id == SinkProgram.SinkState);
        byte[] plain = AddToOverlay(overlay, release, level, piece: carried, spray);
        int left = room(plain.Length, entry);
        if (left < Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory left for Spyro's sinking in its deadly water ({plain.Length - overlay.Length:N0} bytes of code): make its new ground again smaller or simpler, or take something out of {level.Name}.");
        return (plain, entry, carried);
    }
}
