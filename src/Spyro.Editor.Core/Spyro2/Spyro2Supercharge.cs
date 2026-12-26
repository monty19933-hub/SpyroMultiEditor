using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2 (USA): the supercharge (states 61 and 25, <see cref="SuperchargeProgram"/>) in a level whose own code has
/// none.
/// <list type="bullet">
/// <item>The cases are Hurricos' (<see cref="DonorLevel"/>: its four hooks' cases for both states reach nothing but their own
/// function's end and the executable), copied into one or more whole sectors added at the end of the level's code; the
/// level's hooks (<see cref="Spyro2SinkDeath.Hooks"/>: set by the loading overlay, one block per level) each start with a
/// jump to their wrapper, their first two words moved into it (Mystic Marsh's sinking, when the level has it, keeps
/// working: its wrapper is what those words jump to).</item>
/// <item>Spyro's supercharged run and jump show pieces 61 (6,084 bytes) and 25 (4,400 bytes) of his level-local
/// animations, which only the supercharge levels carry; Hurricos' are put into the level's model list slot 0, before its
/// end word (the models after them, and their registrations, move by as much). Without them the game stops drawing
/// Spyro (Year of the Dragon, measured: the anim table's entry 61 pointed to nothing).</item>
/// <item>What puts Spyro in the state: the game's supercharge power-up gate (class 460, power 1) passed through
/// (0x8006A1C0 = 1: state 61 at once; 0x8006A1BC = 1: a charge goes on supercharged).</item>
/// </list></summary>
public static class Spyro2Supercharge
{
    /// <summary>Hurricos: the donor of the cases and the pieces.</summary>
    public const int DonorLevel = 4;
    /// <summary>Spyro's state word.</summary>
    public const uint StateWord = 0x8006A040;
    /// <summary>The levels whose own code has the supercharge (their hooks have cases for state 61): Idol Springs, Hurricos,
    /// the speedways, Fracture Hills, Robotica Farms, Ripto's Arena.</summary>
    public static readonly IReadOnlySet<int> Native = new HashSet<int> { 2, 4, 7, 14, 18, 19, 24, 25, 28 };
    public static readonly IReadOnlyList<int> Pieces = [SuperchargeProgram.RunState, SuperchargeProgram.JumpState];

    /// <summary>Whether the editor gives the level the supercharge (its hooks are known and it has none of its own).</summary>
    public static bool Supported(int level) => level >= 0 && level < Spyro2SinkDeath.Hooks.Count && !Native.Contains(level);

    private static uint Word(byte[] b, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)(a - Spyro2Overlay.Base)));
    private static void Put(byte[] b, uint a, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan((int)(a - Spyro2Overlay.Base)), w);
    private static uint J(uint target) => 0x08000000u | ((target >> 2) & 0x03FFFFFF);

    /// <summary>Whether the level's edits need Spyro's supercharge: its new ground has supercharge ground (a supercharge
    /// track), or a supercharge power-up gate was brought into a level whose own code has no supercharge.</summary>
    public static bool Wanted(Spyro2Level level, Spyro2LevelEdits edits) => NeedsCode(level, edits) || NeedsRoutine(level, edits);

    /// <summary>Whether the level needs Hurricos' supercharge code: its own has none and it has a supercharge track or a
    /// supercharge power-up gate.</summary>
    public static bool NeedsCode(Spyro2Level level, Spyro2LevelEdits edits) =>
        Supported(level.Index) && (Tracks(edits.NewGround, null, level.Name).Count > 0 || HasGate(edits));

    /// <summary>Whether the level needs the per-frame routine: it has a supercharge track (the routine supercharges a
    /// charging Spyro on it), or a metal box where Spyro can be supercharged (the routine lets a supercharged hit break it).</summary>
    public static bool NeedsRoutine(Spyro2Level level, Spyro2LevelEdits edits) =>
        (Native.Contains(level.Index) || Supported(level.Index)) && Tracks(edits.NewGround, null, level.Name).Count > 0
        || (Native.Contains(level.Index) || NeedsCode(level, edits)) && (edits.Imported?.Objects ?? []).Any(Powers.Spyro2Powers.IsMetalBox);

    private static bool HasGate(Spyro2LevelEdits edits) => (edits.Imported?.Objects ?? []).Any(o => Powers.Spyro2Powers.GateOf(o)?.Kind == Powers.PowerKind.Supercharge);

    /// <summary>Whether a level's code carries the program.</summary>
    public static bool Carries(byte[] overlay) => SuperchargeProgram.Find(overlay) >= 0;

    /// <summary>Spyro's charge (state 12, on the ground: medium 4), measured in Hurricos.</summary>
    public const int ChargeState = 12, OnGround = 4;
    public const uint Medium = 0x8006A048, SpyroPosition = 0x80069FF0, GoSupercharged = 0x8006A1C0, StaySupercharged = 0x8006A1BC;
    /// <summary>The most supercharge triangles the program tests (a random level's tracks have a few dozen).</summary>
    public const int MaxTriangles = 160;
    /// <summary>How far above a track's lowest and highest points Spyro may be and still be on it (editor units).</summary>
    public const int TrackBelow = 24, TrackAbove = 64;

    /// <summary>The hit word bit a supercharged Spyro's hit sets (with the charge's 0x20000; measured in Glimmer: supercharged
    /// into a box, 0x60000), and the bit Sunny Beach's metal box breaks on (its code: the hit word and 0x100000, the
    /// superflame's; a normal flame leaves 0x100).</summary>
    public const int SuperchargeHit = 0x40000, SuperflameHit = 0x100000;
    public const uint Objects = 0x80066F14;

    /// <summary>The per-frame routine (chained at the end of the level's update).
    /// <list type="bullet">
    /// <item>Tracks: Spyro 2's executable supercharges a charging Spyro on supercharge ground only when he flies (medium 6 and
    /// 0x80069894 not negative: the speedways), so a charging Spyro standing in one of <paramref name="tracks"/> (seen
    /// from above, within the heights) gets what the supercharge power-up gate gives (0x8006A1C0 and 0x8006A1BC set: state
    /// 61 at once, and his charge goes on supercharged).</item>
    /// <item>Metal boxes (Sunny Beach's, class 186, <paramref name="boxes"/>): one a supercharged Spyro hit (its hit word
    /// has <see cref="SuperchargeHit"/>) gets the superflame bits too, so its own code breaks it on its next update.</item>
    /// </list>
    /// <paramref name="ret"/>: the word the update ended with (its jr ra, or the jump another program made of it).</summary>
    internal static uint[] TrackRoutine(uint at, uint ret, IReadOnlyList<SuperchargeGround.Triangle> tracks, bool boxes = false)
    {
        var asm = new Exporting.NativeCaveAssembler();
        var c = asm.Code("SuperchargeTracks");
        if (boxes)
        {
            // Every live object of the box's class with a supercharged hit: the superflame bits as well.
            c.LuiHi("t0", Objects).LoLoad(0x23, "t0", "t0", Objects).Nop().Beqz("t0", "Tracks").Nop();
            c.Lw("t1", -4, "t0").Nop();
            c.Label("Box");
            c.Blez("t1", "Tracks").Nop();
            c.Lhu("t2", 0x36, "t0").Li("t3", Powers.Spyro2Powers.MetalBoxClass).Bne("t2", "t3", "NextBox").Lbu("t2", 0x48, "t0");
            c.Nop().Andi("t2", "t2", 0x80).Bnez("t2", "NextBox").Lw("t2", 0x18, "t0");
            c.Nop().Srl("t3", "t2", 18).Andi("t3", "t3", 1).Beqz("t3", "NextBox").Nop();
            c.Lui("t3", SuperflameHit >> 16).Word((10u << 21) | (11u << 16) | (10u << 11) | 0x25).Sw("t2", 0x18, "t0");   // or t2,t2,t3
            c.Label("NextBox");
            c.Addiu("t0", "t0", 0x58).B("Box").Addiu("t1", "t1", -1);
        }
        c.Label("Tracks");
        if (tracks.Count == 0) c.B("Out").Nop();
        c.LuiHi("t0", StateWord).LoLoad(0x23, "t0", "t0", StateWord).Li("t1", ChargeState).Bne("t0", "t1", "Out").Nop();
        c.LuiHi("t0", Medium).LoLoad(0x23, "t0", "t0", Medium).Li("t1", OnGround).Bne("t0", "t1", "Out").Nop();
        c.LuiHi("t0", StaySupercharged).LoLoad(0x23, "t0", "t0", StaySupercharged).Nop().Bnez("t0", "Out").Nop();
        c.La("t9", SpyroPosition).Lw("a0", 0, "t9").Lw("a1", 4, "t9").Lw("a2", 8, "t9").Sra("a0", "a0", 4).Sra("a1", "a1", 4).Sra("a2", "a2", 4);
        c.La("t2", "Tris").LuiHi("t3", "Count").LoLoad(0x23, "t3", "t3", "Count").Nop();
        c.Label("Loop");
        c.Blez("t3", "Out").Nop();
        // Heights first, then the three edges' sides: inside when none is negative or none is positive.
        c.Lh("t4", 12, "t2").Lh("t5", 14, "t2").Addiu("t4", "t4", -TrackBelow).Addiu("t5", "t5", TrackAbove);
        c.Slt("t6", "a2", "t4").Bnez("t6", "Next").Slt("t6", "t5", "a2").Bnez("t6", "Next").Nop();
        c.Move("v1", "zero").Move("a3", "zero");
        for (int e = 0; e < 3; e++)
        {
            int p = 4 * e, q = 4 * ((e + 1) % 3);
            c.Lh("t4", p, "t2").Lh("t5", p + 2, "t2").Lh("t6", q, "t2").Lh("t7", q + 2, "t2");
            c.Subu("t6", "t6", "t4").Subu("t7", "t7", "t5").Subu("t4", "a0", "t4").Subu("t5", "a1", "t5");
            c.Mult("t6", "t5").Mflo("t8").Nop().Nop().Mult("t7", "t4").Mflo("t9").Subu("t8", "t8", "t9");
            c.Slt("t9", "t8", "zero").Addu("v1", "v1", "t9").Slt("t9", "zero", "t8").Addu("a3", "a3", "t9");
        }
        c.Beqz("v1", "Hit").Nop().Beqz("a3", "Hit").Nop();
        c.Label("Next");
        c.Addiu("t2", "t2", 16).B("Loop").Addiu("t3", "t3", -1);
        c.Label("Hit");
        c.Li("t0", 1).LuiHi("t1", GoSupercharged).LoLoad(0x2B, "t0", "t1", GoSupercharged).LuiHi("t1", StaySupercharged).LoLoad(0x2B, "t0", "t1", StaySupercharged);
        c.Label("Out");
        c.Word(ret).Nop();
        c.Label("Count").Word((uint)tracks.Count);
        c.Label("Tris");
        foreach (var t in tracks)
        {
            static uint H(short a, short b) => (ushort)a | ((uint)(ushort)b << 16);
            c.Word(H(t.X0, t.Y0)).Word(H(t.X1, t.Y1)).Word(H(t.X2, t.Y2)).Word(H(t.Low, t.High));
        }
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (name, index) in c.Labels) labels[name] = at + 4 * (uint)index;
        return c.Encode(labels);
    }

    /// <summary>Takes out the metal boxes at the feet of <paramref name="runs"/>, the supercharge tracks of a ground that
    /// goes (left in, they would stand wherever the next ground happens to be). A box anywhere else stays: a superflame
    /// breaks it too. Returns how many went.</summary>
    public static int TakeOutTrackBoxes(Spyro2LevelEdits edits, IReadOnlyList<SuperchargeGround.Run> runs) =>
        edits.Imported?.Objects.RemoveAll(o => Powers.Spyro2Powers.IsMetalBox(o)
            && runs.Any(r => MathF.Abs(o.Position.X - r.Chest.X) < 120 && MathF.Abs(o.Position.Y - r.Chest.Y) < 120)) ?? 0;

    /// <summary>The supercharge triangles of a new ground (its collision and kinds; none when it has no supercharge ground).</summary>
    public static List<SuperchargeGround.Triangle> Tracks(Spyro2NewGround? ground, Spyro2TerrainFile? release, string name)
    {
        if (ground is null || ground.IsEmpty || ground.Collision.Length == 0) return [];
        IReadOnlyList<int> types = ground.Kinds is { } brought ? [.. brought.Select(k => k[0])] : [.. (release?.Kinds ?? []).Select(k => k.Type)];
        if (!types.Contains(SuperchargeGround.KindType)) return [];
        var list = SuperchargeGround.Triangles(Spyro2Collision.Read(ground.Collision, 0, name), types);
        if (list.Count > MaxTriangles) list = [.. list.OrderByDescending(t => Math.Abs((t.X1 - t.X0) * (t.Y2 - t.Y0) - (t.X2 - t.X0) * (t.Y1 - t.Y0))).Take(MaxTriangles)];
        return list;
    }

    /// <summary>A level's four state hooks (<paramref name="own"/>) with the donor's for each and the first two words a
    /// wrapper takes over: the hook's own, or the jump another program (the sinking's, the supercharge's) put there.</summary>
    internal static List<SuperchargeProgram.Hook> HooksOf(byte[] overlay, uint[] own, int donorLevel, string name)
    {
        var from = Spyro2SinkDeath.Hooks[donorLevel];
        var hooks = new List<SuperchargeProgram.Hook>();
        for (int k = 0; k < 4; k++)
        {
            uint[] moved = [Word(overlay, own[k]), Word(overlay, own[k] + 4)];
            bool jumped = moved[0] >> 26 == 2 && moved[1] == 0;
            if (!jumped && (!moved.All(Spyro2SinkDeath.Movable) || moved[0] == 0))
                throw new InvalidDataException($"{name}'s code does not start its state hooks the way the editor expects.");
            hooks.Add(new(from[k], k == 0, own[k], moved));
        }
        return hooks;
    }

    /// <summary>The level's code with the program in whole sectors added at its end and each hook sent to its wrapper
    /// (unchanged when it carries the program already; a level with a supercharge of its own gets only the tracks'
    /// routine). <paramref name="donor"/>: Hurricos' code as released; <paramref name="tracks"/>: the level's supercharge
    /// ground (the routine that supercharges a charging Spyro on it is chained at the end of its update,
    /// <paramref name="updateReturn"/>).</summary>
    public static byte[] AddToOverlay(byte[] overlay, Spyro2Level level, byte[] donor, IReadOnlyList<SuperchargeGround.Triangle>? tracks = null, uint updateReturn = 0,
        bool copy = true, bool boxes = false)
    {
        copy &= Supported(level.Index);
        if (!copy && tracks is not { Count: > 0 } && !boxes) throw new InvalidOperationException($"{level.Name} can't be given Spyro's supercharge.");
        if (Carries(overlay)) return overlay;
        if (overlay.Length % 2048 != 0) throw new InvalidDataException($"{level.Name}'s code is not a whole number of sectors.");
        var own = Spyro2SinkDeath.Hooks[level.Index];
        var hooks = copy ? HooksOf(overlay, own, DonorLevel, level.Name) : [];
        uint at = Spyro2Overlay.Base + (uint)overlay.Length;
        uint? DonorWord(uint a) => a >= Spyro2Overlay.Base && a + 4 <= Spyro2Overlay.Base + (uint)donor.Length ? Word(donor, a) : null;
        // (A level with its own supercharge: the magic word and end mark only, so the routine is found and not added twice.)
        var (words, wrappers) = copy ? SuperchargeProgram.Assemble(DonorWord, hooks, StateWord, at, Spyro2Overlay.Base, Spyro2Overlay.Base + (uint)donor.Length)
            : ([SuperchargeProgram.Magic, SuperchargeProgram.EndMark], []);
        uint[] routine = [];
        uint routineAt = at + 4 * (uint)words.Length;
        if (tracks is { Count: > 0 } || boxes)
        {
            uint ret = Word(overlay, updateReturn);
            if (ret != 0x03E00008 && ret >> 26 != 2) throw new InvalidDataException($"{level.Name}'s code does not end its update as the editor expects.");
            routine = TrackRoutine(routineAt, ret, tracks, boxes);
        }
        byte[] result = new byte[overlay.Length + (4 * (words.Length + routine.Length) + 2047) / 2048 * 2048];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        for (int i = 0; i < routine.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * (words.Length + i)), routine[i]);
        for (int k = 0; k < wrappers.Length; k++) { Put(result, own[k], J(wrappers[k])); Put(result, own[k] + 4, 0); }
        if (routine.Length > 0) Put(result, updateReturn, J(routineAt));
        return result;
    }

    /// <summary>The level's data with Spyro's supercharge pieces (61, 25) from <paramref name="donor"/> (Hurricos' data) in
    /// its model list's slot 0 before the end word; the entry unchanged when it carries them; null when a list is not laid
    /// out as the game's.</summary>
    public static byte[]? WithPieces(byte[] entry, byte[] donor, string name) => WithPieces(entry, donor, name, DonorLevel, Pieces);

    /// <summary>The level's data with Spyro's <paramref name="wanted"/> pieces from <paramref name="donorLevel"/>'s.</summary>
    internal static byte[]? WithPieces(byte[] entry, byte[] donor, string name, int donorLevel, IReadOnlyList<int> wanted)
    {
        var subs = Spyro2LevelData.Subfile(entry, name);
        var regs = Spyro2Models.Registered(entry);
        if (regs.Count == 0 || regs[0].Class != 0 || regs[0].EntryOffset != subs[2].Offset) return null;
        var dsubs = Spyro2LevelData.Subfile(donor, Spyro2Levels.All[donorLevel].Name);
        int o2 = subs[2].Offset, s2 = subs[2].Size;
        byte[] sub2 = entry.AsSpan(o2, s2).ToArray();
        var (pieces, end) = SuperchargeProgram.Missing(sub2, 0, sub2.Length, donor.AsSpan(dsubs[2].Offset, dsubs[2].Size), 0, dsubs[2].Size, wanted);
        if (end < 0) return SinkProgram.Pieces(sub2, 0, sub2.Length) is { End: >= 0 } list && wanted.All(id => list.Pieces.Any(p => p.Id == id)) ? entry : null;
        for (int k = 4; k < Spyro2LevelData.Subfiles; k++)
            if (subs[k].Size != 0) return null;   // (no Spyro 2 level has more)
        int kept = Spyro2Memory.Kept(sub2);
        byte[] newSub2 = [.. sub2.AsSpan(0, end), .. pieces, .. sub2.AsSpan(end, Math.Max(kept, end + 4) - end)];
        int n = pieces.Length;
        static int Align(int x) => (x + 2047) / 2048 * 2048;
        int o3 = o2 + Align(newSub2.Length), s3 = subs[3].Size;
        byte[] result = new byte[o3 + s3];
        entry.AsSpan(0, o2).CopyTo(result);
        newSub2.CopyTo(result, o2);
        entry.AsSpan(subs[3].Offset, s3).CopyTo(result.AsSpan(o3));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 2 + 4), Align(newSub2.Length));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 3), o3);
        for (int i = 0; i < Spyro2Models.Registrations; i++)
        {
            int at = Spyro2Models.RegistrationOffsets + 4 * i, o = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at));
            if (o == 0) break;
            if (o > o2 + end) BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), o + n);
        }
        return result;
    }

    /// <summary>The level's code and data with the supercharge (the program and the pieces); refuses (in words) a level
    /// left without the memory for them. <paramref name="room"/> works out the memory left for given code and data.</summary>
    public static (byte[] Overlay, byte[] Entry) Apply(Spyro2Level level, byte[] overlay, byte[] entry, byte[] donorOverlay, byte[] donorEntry, Func<int, byte[], int> room,
        IReadOnlyList<SuperchargeGround.Triangle>? tracks = null, uint updateReturn = 0, bool copy = true, bool boxes = false)
    {
        byte[] code = AddToOverlay(overlay, level, donorOverlay, tracks, updateReturn, copy, boxes);
        byte[] data = (copy && Supported(level.Index) ? WithPieces(entry, donorEntry, level.Name) : entry)
            ?? throw new InvalidDataException($"{level.Name}'s models are not laid out the way the editor expects, so it can't be given Spyro's supercharge.");
        int left = room(code.Length, data);
        if (left < Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory left for Spyro's supercharge (its code and his supercharged run and jump take {code.Length - overlay.Length + data.Length - entry.Length:N0} bytes; {Math.Max(0, left):N0} are free): take the supercharge track or the metal chest out of {level.Name}, or make its random level smaller.");
        return (code, data);
    }
}
