using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Keeps what Spyro 2 draws in a frame inside its drawing list (USA; 2026-12-22, the owner's freeze on picking up
/// an orb by a pond of a random Aquaria Towers).
/// <para>Each frame the game writes its drawing commands from *(0x80067030) up to *(0x80067034): two lists in turn, one
/// after the other in memory, of the level's size in KB (<see cref="Spyro2Memory"/>). The last 12 KB double as the work
/// table of the objects', the gems' and then the ground's routines. Only the ground's last pass (which leaves 8 KB) and the
/// particles (1 KB) look whether there is room. The objects (up to 60 a frame), the gems, Spyro, the ground's other passes
/// and an orb's 32 stars (260 bytes each) do not: the release's levels never fill the list that far. A new ground with a long view over many
/// objects can, and then the stars run over the end into the list the GPU is still drawing, or the ground's work table
/// wipes commands already written: the GPU follows a broken link and the game stops for good. Measured with a list made
/// too full on purpose: it froze on the orb's stars at 21,500, 23,000 and 26,000 bytes more than the owner's view.</para>
/// <list type="bullet">
/// <item>Levels with a new ground or added objects get larger lists where their memory has room (<see cref="Size"/>), as
/// Year of the Dragon's do, so nothing has to be left out.</item>
/// <item>Should a list fill up all the same, the farthest things are left out for that frame: an object or a gem is only
/// begun, and a star only drawn, with room for what follows it (<see cref="Write"/>). What follows is what the last frame
/// needed after its objects, the ground most of all (found 2026-12-23: with a fixed 36 KB kept, a new Fracture Hills among
/// its twelve big animated inhabitants needed more, the ground's commands ran into its own list of faces and the game stopped).</item>
/// <item>The ground ends where the list does, should a frame need much more than the one before (<see cref="Ground"/>).</item>
/// </list>
/// Year of the Dragon has the same routines but guards its executable's code with a checksum, so only its lists grow.</summary>
public static class Spyro2DrawList
{
    /// <summary>The largest list given to a level, in KB (the release's own go from 112 to 160).</summary>
    public const int LargestKiB = 144;
    /// <summary>Bytes an object needs left before it is begun, beside what the last frame needed after its objects (gems, Spyro,
    /// his shadow and flame, the ground): itself (up to about 6.5 KB), the 12 KB work table, and more of the rest than before.</summary>
    public const int AfterObjects = 0x6A00;
    /// <summary>Of that, what a gem needs before the work table.</summary>
    public const int AfterGems = 0x1400;
    /// <summary>The same for the first frame.</summary>
    public const int FirstNeed = 0x9000;
    /// <summary>How far into the work table the commands of the faces close to the camera may reach.</summary>
    public const int CloseFaces = 0x1B00;
    /// <summary>Bytes a star leaves: words, particles and the counters at the top of the screen.</summary>
    public const int AfterStars = 0x1200;
    /// <summary>Bytes the particles leave (the release: 0x400), so the counters after them always have room.</summary>
    public const int AfterParticles = 0xC00;

    // Where the code goes: a small sound library routine of the release (22 words) that nothing reaches: no jump, no branch
    // and no address of it anywhere in the executable or WAD.WAD, and the routine before it returns (the disc checks look).
    // (Not 0x8001BC40, where it was for a day: no jump leads there, but the bounce routine at 0x8001BBAC branches into it.)
    internal const uint Cave = 0x8005ECB4;
    internal const int CaveWords = 22;
    /// <summary>A second one, of ten words.</summary>
    internal const uint SmallCave = 0x80057A98;
    internal const int SmallCaveWords = 10;
    /// <summary>Two words at the first one's end: how much of the list the objects leave, and where this frame's ended.</summary>
    internal const uint Need = Cave + 4 * 19, ObjectsEnd = Need + 4;
    internal const uint ObjectLoop = 0x80044550, ObjectNext = 0x80044558, ObjectEnd = 0x80045D54;
    internal const uint GemLoop = 0x800470CC, GemNext = 0x800470D4, GemEnd = 0x800480C8;
    internal const uint StarLoop = 0x8004B73C, StarLists = 0x8004B8C4;
    internal const uint ParticlesA = 0x80029234, ParticlesB = 0x80029954;
    // The ground: the code between looking for the pieces in view and drawing them, the passes' loops with where each ends (and
    // where a single face is drawn), the loop that splits faces once more with the jumps back to it, and the way out.
    internal const uint GroundStart = 0x800244E4, GroundStartBranch = 0x80023C9C, SplitLoop = 0x80028514, GroundDone = 0x80029118;
    internal static readonly (uint Loop, uint End)[] PieceLoops = [(0x800245D0, 0x80025434), (0x80025440, 0x80025CC0)];
    internal static readonly (uint Loop, uint End, uint Face)[] FaceLoops = [(0x80025D0C, 0x80026C74, 0x80025DA4), (0x80026C88, 0x80027AC8, 0x80026D20), (0x80027AD4, 0x80028504, 0x80027B6C)];
    internal static readonly uint[] SplitJumps = [0x80028AE4, 0x80028B0C];

    /// <summary>The release's words where the guards go in (one or two of each place).</summary>
    internal static readonly (uint Address, uint Word)[] Expected =
    [
        (Cave, 0x3C058006), (Cave + 4 * (CaveWords - 2), 0x03E00008), (ObjectLoop, 0x00009810), (ObjectLoop + 4, 0x22730044),
        (GemLoop, 0x8FFE0000), (GemLoop + 4, 0x8FE20004), (StarLists, 0x3C0F8006), (StarLists + 36, 0x8D290004),
        (ParticlesA, 0x2252FC00), (ParticlesB, 0x2021FC00),
        (SmallCave, 0x27BDFFE8), (SmallCave + 4 * (SmallCaveWords - 2), JrRa), (GroundStart, 0xAE200000), (GroundStart + 0x70, 0x48CA0000), (GroundStart + 0xD4, 0x00010882),
        (GroundStartBranch, 0x13FE0211), (PieceLoops[0].Loop, 0x8FF90000), (PieceLoops[1].Loop, 0x8FF90000), (FaceLoops[0].Loop, 0x8FF30000), (FaceLoops[1].Loop, 0x8FF30000),
        (FaceLoops[2].Loop, 0x8FF30000), (SplitJumps[0], J(SplitLoop)), (SplitJumps[1], J(SplitLoop)), (GroundDone, 0x3C018006), (GroundDone + 4 * 20, JrRa),
    ];

    /// <summary>A level's list size in KB: as much more as its free memory gives both lists, up to <see cref="LargestKiB"/>
    /// (never less than the release's).</summary>
    public static int Size(int release, int room)
    {
        int spare = Math.Max(0, room - Spyro2LevelWriter.MemoryMargin);
        return Math.Max(release, Math.Min(LargestKiB, release + spare / 2048));
    }

    /// <summary>The executable with the levels' list sizes (by the level's number, the extra homeworld's places too) and,
    /// when there are any, the guards. The bytes are copied, never changed in place.</summary>
    public static byte[] Write(byte[] exe, IReadOnlyDictionary<int, int> sizes)
    {
        if (sizes.Count == 0) return exe;
        if (exe.Length < Offset(StarLists) + 40 || exe.Length < Spyro2Memory.BufferTableOffset + sizes.Keys.Max() + 1
            || Expected.Any(e => Word(exe, e.Address) != e.Word))
            throw new InvalidDataException("The Spyro 2 executable is not the release's where it draws objects, gems and stars.");
        byte[] r = (byte[])exe.Clone();
        foreach (var (level, kib) in sizes)
        {
            if (kib is < 64 or > 160) throw new ArgumentOutOfRangeException(nameof(sizes), kib, "A drawing list is 64 to 160 KB.");
            r[Spyro2Memory.BufferTableOffset + level] = (byte)kib;
        }
        uint[] objects = ObjectGuard(Cave), room = GroundRoom();
        uint rest = Cave + 4 * (uint)objects.Length, head = SmallCave + 4 * (uint)room.Length;
        uint[] gems = GemGuard(rest), first = GemGuardHead(rest);
        if (rest + 4 * gems.Length != Need || room.Length + first.Length != SmallCaveWords) throw new InvalidOperationException("The guards do not fit.");
        foreach (var (address, words) in Ground(exe)) Put(r, address, words);
        Put(r, Cave, [.. objects, .. gems, FirstNeed, 0, 0]);
        Put(r, SmallCave, [.. room, .. first]);
        // The first instruction moves into the jump's delay slot, the second into the guard.
        Put(r, ObjectLoop, [J(Cave), 0x00009810]);
        Put(r, GemLoop, [J(head), 0x8FFE0000]);
        Put(r, StarLists, StarGuard());
        Put(r, ParticlesA, [Immediate(0x22520000, -AfterParticles)]);
        Put(r, ParticlesB, [Immediate(0x20210000, -AfterParticles)]);
        return r;
    }

    /// <summary>Before each object: as much of the list left as the last frame needed after its objects (<see cref="Need"/>), or
    /// the objects end here. Where the list stands is kept for the next frame's count (<see cref="ObjectsEnd"/>).</summary>
    internal static uint[] ObjectGuard(uint at) =>
    [
        Lui(AT, 0x8006), Lw(T5, 0x7030, AT), Lw(A0, Low(Need), AT), Lw(V0, 0x7034, AT), // the list's place, its end
        Addu(A0, A0, T5), Subu(V0, V0, A0),
        Branch(0x04400000, at + 4 * 6, ObjectEnd), Sw(T5, Low(ObjectsEnd), AT),         // bltz v0,end
        J(ObjectNext), Addiu(S3, S3, 0x44),                                             // the next record
    ];

    /// <summary>Before each gem (its routine keeps its place in the list and the work table's in the scratchpad): the first
    /// words, in <see cref="SmallCave"/>, and the rest.</summary>
    internal static uint[] GemGuardHead(uint rest) => [Lui(AT, 0x8006), J(rest), Lw(V1, 0x3E4, GP)];
    internal static uint[] GemGuard(uint at) =>
    [
        Lw(V0, 0x3D8, GP), Lw(AT, Low(Need), AT), Addiu(V0, V0, AfterGems - AfterObjects), Addu(V0, V0, AT), Subu(V1, V1, V0),
        Branch(0x04600000, at + 4 * 5, GemEnd), Lw(V0, 4, RA),                          // bltz v1,end
        J(GemNext), 0,
    ];

    /// <summary>Whether the list has room for the next piece of ground: called with its place in fp, how far it may reach in t7
    /// and the pieces' list in at; the piece (t9 or s3) becomes 0, the mark of its list's end, when there is none.</summary>
    internal static uint[] GroundRoom() =>
        [Sltu(T7, FP, T7), Subu(T7, 0, T7), And(T9, T9, T7), And(S3, S3, T7), Lui(T7, 0x1F80), JrRa, Addiu(RA, AT, 4)];

    /// <summary>The ground's changed words. Five passes draw it, each through its own list in the work table: two through the
    /// pieces (all their faces but those close to the camera), three through single close faces, split in four; then a sixth
    /// splits the closest once more. None looks at the list's room. Their first instructions now ask <see cref="GroundRoom"/>;
    /// the code before the first pass is written shorter (each byte count once, no address twice) to make the place for it.</summary>
    internal static IEnumerable<(uint Address, uint[] Words)> Ground(byte[] exe)
    {
        uint[] Own(uint from, int count) => [.. Enumerable.Range(0, count).Select(k => Word(exe, from + 4 * (uint)k))];
        const uint pieces = GroundStart, split = pieces + 4 * 8, faces = split + 4 * 6, start = faces + 4 * 3, copy = start + 4 * 5;
        List<uint> words =
        [
            // A piece of ground: its faces' commands (at most 64 bytes each) end before the work table, whose first half marks faces.
            Mfc2(T7, 2), Andi(S1, T9, 3), Xor(T9, T9, S1), Lbu(S2, 0x16, T9), 0, Sll(S2, S2, 6), J(SmallCave), Subu(T7, T7, S2),
            // A face to split once more: without room the pass ends (its place becomes its end), the faces stay as they are drawn.
            Addu(AT, RA, 0), Jal(faces), Subu(S3, SP, AT), Addiu(RA, RA, -4), J(SplitLoop), Addu(SP, AT, S3),
            // A close face: before the lists in the work table's second half.
            Mfc2(T7, 2), J(SmallCave), Addiu(T7, T7, CloseFaces),
            // What stood here, shorter.
            .. Own(GroundStart, 3), Lui(AT, 0x8007), Lui(RA, 0x1F80),
            Lw(V0, 0, RA), Addiu(RA, RA, 4), Sltu(V1, RA, FP), Sw(V0, -0x4D00, AT), Branch(0x14600000, copy + 4 * 4, copy), Addiu(AT, AT, 4),
            Lui(AT, 0x8006), Lw(T2, 0x7E84, AT), Lw(T3, 0x7E88, AT), Lw(T4, 0x7E8C, AT), Lw(T5, 0x7E90, AT), Lw(T6, 0x7E94, AT), Lw(T7, 0x7EC4, AT),
            .. Own(GroundStart + 0x70, 6), Lw(FP, 0x7030, AT), Lw(S4, 0x6FFC, AT), Lw(S3, 0x73F4, AT), Lw(V0, 0x7EB0, AT), Lw(V1, 0x7EB4, AT),
            Mfc2(GP, 2), Lw(AT, 0x7EAC, AT), Addiu(RA, GP, 0x2000), Addiu(SP, GP, 0x2300), Addiu(GP, GP, 0x2400), .. Own(GroundStart + 0xD4, 6),
        ];
        while (words.Count < (PieceLoops[0].Loop - GroundStart) / 4) words.Add(0);
        if (words.Count != (PieceLoops[0].Loop - GroundStart) / 4) throw new InvalidOperationException("The ground's guard does not fit.");
        yield return (GroundStart, [.. words]);
        yield return (GroundStartBranch, [Branch(0x13FE0000, GroundStartBranch, start)]);
        foreach (var (loop, end) in PieceLoops)
            yield return (loop, [Addu(AT, RA, 0), Jal(pieces), Lw(T9, 0, AT), Branch(0x13200000, loop + 12, end), 0]);
        foreach (var (loop, end, face) in FaceLoops)
            yield return (loop, [Addu(AT, RA, 0), Jal(faces), Lw(S3, 0, AT), Branch(0x06600000, loop + 12, face), Sll(AT, S3, 2), Branch(0x12600000, loop + 20, end), Lw(V0, 8, AT)]);
        foreach (uint jump in SplitJumps) yield return (jump, [J(split)]);
        // The end: what this frame needed after its objects, and the rest a frame needs, for the next one's objects and gems.
        uint[] back = [RA, FP, SP, GP, 23, 22, 21, 20, S3, S2, S1, 16];
        yield return (GroundDone, [Lui(AT, 0x8006), Lw(V0, Low(ObjectsEnd), AT), Sw(S3, 0x7168, AT), Sw(FP, 0x7030, AT), Subu(V0, FP, V0), Addiu(V0, V0, AfterObjects),
            Sw(V0, Low(Need), AT), Lui(AT, 0x8007), .. back.Select((r, k) => Lw(r, -0x5614 + 0x2C - 4 * k, AT)), JrRa, 0]);
    }

    /// <summary>The stars' three loads of the lists' places, folded, with the check in the words that saves.</summary>
    internal static uint[] StarGuard() =>
    [
        0x3C018006, 0x8C2F6FFC, 0x8C2E7030, 0x8C297034, // lui at,0x8006; lw t7,0x6FFC(at); lw t6,0x7030(at); lw t1,0x7034(at)
        0x8C286FDC, 0x012E4823,                         // lw t0,0x6FDC(at); subu t1,t1,t6
        Immediate(0x25290000, -AfterStars),             // addiu t1,t1,-reserve
        Branch(0x05200000, StarLists + 4 * 7, StarLoop), 0x8C296FE0,  // bltz t1,next star; lw t1,0x6FE0(at)
        0,
    ];

    private static int Offset(uint address) => (int)(address - Spyro2ObjectiveExe.ExeBase) + Spyro2ObjectiveExe.Header;
    private static uint Word(byte[] exe, uint address) => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Offset(address)));
    private static uint J(uint target) => 0x08000000u | ((target >> 2) & 0x03FFFFFF);
    private static uint Jal(uint target) => J(target) | 0x04000000u;

    // The instructions the guards are written with (registers by number).
    private const uint JrRa = 0x03E00008, AT = 1, V0 = 2, V1 = 3, A0 = 4, T2 = 10, T3 = 11, T4 = 12, T5 = 13, T6 = 14, T7 = 15, S1 = 17, S2 = 18, S3 = 19, S4 = 20, T9 = 25, GP = 28, SP = 29, FP = 30, RA = 31;
    private static uint Op(uint op, uint rt, uint rs, int value) => op << 26 | rs << 21 | rt << 16 | (uint)(value & 0xFFFF);
    private static uint Three(uint function, uint rd, uint rs, uint rt) => rs << 21 | rt << 16 | rd << 11 | function;
    private static uint Lui(uint rt, int upper) => Op(15, rt, 0, upper);
    private static uint Lw(uint rt, int offset, uint rs) => Op(35, rt, rs, offset);
    private static uint Lbu(uint rt, int offset, uint rs) => Op(36, rt, rs, offset);
    private static uint Sw(uint rt, int offset, uint rs) => Op(43, rt, rs, offset);
    private static uint Addiu(uint rt, uint rs, int value) => Op(9, rt, rs, value);
    private static uint Andi(uint rt, uint rs, int value) => Op(12, rt, rs, value);
    private static uint Addu(uint rd, uint rs, uint rt) => Three(0x21, rd, rs, rt);
    private static uint Subu(uint rd, uint rs, uint rt) => Three(0x23, rd, rs, rt);
    private static uint And(uint rd, uint rs, uint rt) => Three(0x24, rd, rs, rt);
    private static uint Xor(uint rd, uint rs, uint rt) => Three(0x26, rd, rs, rt);
    private static uint Sltu(uint rd, uint rs, uint rt) => Three(0x2B, rd, rs, rt);
    private static uint Sll(uint rd, uint rt, int by) => rt << 16 | rd << 11 | (uint)by << 6;
    private static uint Mfc2(uint rt, uint from) => 0x48000000 | rt << 16 | from << 11;
    /// <summary>An address's lower half, for a load through 0x80060000.</summary>
    private static int Low(uint address) => (int)(address - 0x80060000);
    private static uint Immediate(uint instruction, int value) => instruction | (ushort)checked((short)value);
    private static uint Branch(uint instruction, uint from, uint to) => Immediate(instruction, ((int)to - (int)from - 4) / 4);
    private static void Put(byte[] exe, uint address, ReadOnlySpan<uint> words)
    {
        for (int k = 0; k < words.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Offset(address) + 4 * k), words[k]);
    }
}
