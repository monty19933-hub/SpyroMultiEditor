using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>What people of a Year of the Dragon level wait for that a new ground no longer has (USA Rev 1, seen in play
/// 2026-12-23, every person of 22 new levels and homeworlds visited):
/// <list type="bullet">
/// <item><b>A moving piece of the ground.</b> The level's code starts a piece's movement by number (0x80021EFC) and asks for its
/// state (0x80021F60: bit 1, it has come to rest). A new ground has no moving pieces, the question finds none, and what the
/// caller had in the register stays: Bamboo Terrace's last speaker held Spyro for good, waiting for a gate to open. A question
/// about a piece that is not there is answered with the state of the last piece looked at: the new ground has one, which
/// moves nothing, is asked for by nobody and lies at rest (<see cref="WithPieceAtRest"/>).</item>
/// <item><b>A thing taken away.</b> A thing put away counts as done for whoever waits for it. Enchanted Towers' last speaker
/// waits for the statue to fall: with the statue put away he fetched Spyro across the level the moment he arrived. He is a
/// plain speaker there (<see cref="Plain"/>).</item>
/// <item><b>Zoe.</b> The princess at the end of Charmed Ridge holds Spyro after her farewell until every Zoe near by has
/// finished. Where the game stands Zoe, Spyro has just met her; on a new ground she may be one he has walked past, and
/// she never finishes. Nobody waits for a Zoe who has not appeared yet (<see cref="PassZoe"/>).</item>
/// <item><b>An altar's breath.</b> Frozen Altars' two snowmen (10 gems each) melt only in the breath an altar of the old ground
/// gave Spyro while he stood by it (hit bit 0x10000000). The altars are put away, so an ordinary flame melts them
/// (<see cref="MeltsByFlame"/>). That breath touched them in every picture and melted them over a second or two; one good flame
/// is enough now, as for the creatures round them. With their altar gone they stand still and take no hold of Spyro.</item>
/// <item><b>The way home.</b> The arch (class 0x0B6) lies 128 units under the ground until the level's closing talk is heard or
/// its first egg is found, which on a new ground may lie anywhere: who reached the end of the level saw nothing there. It
/// stands open from the start (<see cref="ArchOpen"/>), as the game has it on every visit after the first egg.</item>
/// </list>
/// <para>No word of a level's own code changes for this. Until 2.1 some did, and the game knew: in 24 levels somebody adds up the
/// level's whole code, a little every frame, up to its class table (Bamboo Terrace's walker needs about a minute and a half). When
/// the sum is wrong the level takes eggs away, marks other levels' gems as found, stops talks or spoils the game's own code (read
/// from the code and seen in play 2026-12-28). So the level's data answers, and routines behind the code (<see cref="AddRoutines"/>)
/// which the class table names, as it does for the objects of other games.</para></summary>
public static class YearOfTheDragonWaits
{
    /// <summary>The game's question for a moving piece's state.</summary>
    public const uint Question = 0x80021F60;
    /// <summary>The first word of a level's code that the game adds up (every level load, to 0x8007B874; somebody in the level goes on
    /// to the class table): nothing from here to that table changes (<see cref="YearOfTheDragonExport.CheckCode"/>).</summary>
    public const uint CheckedStart = 0x80074A2C;
    /// <summary>The state of an open way home (its record's byte 0x48; 0 as stored: its code looks whether it is to be open,
    /// and goes to this one or sinks it).</summary>
    public const byte ArchOpen = 3;
    private const uint Jal = 0x0C000000 | ((Question >> 2) & 0x03FFFFFF), AndiState = 0x30420002, MoveState = 0x00401821, AndiKept = 0x30620002, Return = 0x03E00008;

    /// <summary>Whether a level's code asks if a moving piece has come to rest.</summary>
    public static bool AsksForPieces(byte[] overlay)
    {
        if (overlay.Length < YearOfTheDragonForeignWriter.XorStart) return false;
        uint end = U32(overlay, 4);
        int stop = (int)Math.Min((long)end - YearOfTheDragonForeignWriter.OverlayBase, overlay.Length) - 40;
        uint At(int at) => U32(overlay, at) ^ end; // (the stored code, from XorStart to the end word)
        for (int at = YearOfTheDragonForeignWriter.XorStart; at < stop; at += 4)
        {
            if (At(at) != Jal || At(at + 4) != 0) continue;
            // Straight away, or kept in another register first and tested a few steps on.
            if (At(at + 8) == AndiState || At(at + 12) == AndiState || At(at + 8) == MoveState && Enumerable.Range(3, 7).Any(k => At(at + 4 * k) == AndiKept)) return true;
        }
        return false;
    }

    /// <summary>The number of the piece at rest: nobody asks for it.</summary>
    internal const byte RestingPiece = 0xFE;
    private const int Lists = 7, PieceBlock = 24, EmptyBlock = 8;

    /// <summary>A level whose new ground's lists of moving pieces are empty (<see cref="YearOfTheDragonTerrainCompiler"/>), with one in
    /// the first of them: a picture that would change (number, state: bit 1, at rest; step; time; its picture; one step: that same
    /// picture), which the game's own loop passes over. The lists together keep their length, so nothing else in the file moves.</summary>
    public static byte[] WithPieceAtRest(byte[] entry, YearOfTheDragonLevel level)
    {
        var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[new YearOfTheDragonArea(level, 0).LogicSubfile];
        byte[] result = (byte[])entry.Clone();
        var logic = result.AsSpan(offset, size);
        int at = YearOfTheDragonLogicFile.HeaderBytes, first = at + Length(logic, at), end = first;
        int[] lengths = new int[Lists];
        for (int k = 0; k < Lists; k++)
        {
            lengths[k] = Length(logic, end);
            if (lengths[k] < EmptyBlock || BinaryPrimitives.ReadInt32LittleEndian(logic[(end + 4)..]) != 0) throw new InvalidDataException($"{level.Name}'s lists of moving pieces are not empty as a new ground's are.");
            end += lengths[k];
        }
        // The room comes from the lists after it, whose old pieces nobody reads any more.
        int need = PieceBlock - lengths[0];
        if (need > 0)
        {
            lengths[0] = PieceBlock;
            for (int k = 1; k < Lists && need > 0; k++) { int take = Math.Min(need, lengths[k] - EmptyBlock); lengths[k] -= take; need -= take; }
            if (need > 0) throw new InvalidDataException($"{level.Name} has no room for the piece at rest its people ask for.");
        }
        logic[first..end].Clear();
        for (int k = 0, b = first; k < Lists; b += lengths[k++]) BinaryPrimitives.WriteInt32LittleEndian(logic[b..], lengths[k]);
        BinaryPrimitives.WriteInt32LittleEndian(logic[(first + 4)..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(logic[(first + 8)..], 8); // (from the block's word 1)
        logic[first + 12] = RestingPiece; logic[first + 13] = 2;
        return result;
        int Length(ReadOnlySpan<byte> file, int block)
        {
            int length = block + 8 <= file.Length ? BinaryPrimitives.ReadInt32LittleEndian(file[block..]) : 0;
            return length >= 4 && length % 4 == 0 && block + length <= file.Length ? length : throw new InvalidDataException($"{level.Name}'s object file is not laid out as the game's.");
        }
    }

    // The wait: for each object near by, "is it Zoe (0x110)? then keep her in the speaker's data, and wait unless her state and
    // stage are 0 and 5 (finished)".
    private const uint ZoeClass = 0x110, Finished = 0x500, Appeared = 0x200, ActiveObjects = 0x8006E868;
    private static readonly uint[] AsksZoe = [0x24060110, 0x24050500, 0x84620036, 0, 0x14460006, 0, 0xAEC30034, 0x94620048, 0, 0x14450000, 0];
    // The snowman's question: lw hits; is it the altar's breath (0x10000000)?; no: skip; how far has it melted (record byte 0x4F,
    // from 32 on)?; ...; less than 160: a little more.
    private static readonly uint[] AsksBreath = [0x8E220018, 0x3C031000, 0x00431024, 0x10400000, 0, 0x9222004F, 0, 0x14400002, 0x24020020, 0xA222004F, 0x9223004F, 0, 0x2C6200A0];
    private const int WaitBranch = 9, BreathBranch = 3, Hits = 0x18, Melting = 0x4F, MeltingFrom = 34, Melted = 160;

    /// <summary>"WAIT": the routines' first word.</summary>
    internal const uint Magic = 0x54494157;

    /// <summary>The kinds of object whose code asks something, by class: the question's place lies in the routine the class table names,
    /// before that routine ends.</summary>
    private static List<int> Askers(byte[] overlay, string name, uint[] question, int branch)
    {
        uint end = U32(overlay, 4); var table = YearOfTheDragonForeignWriter.ClassTable(overlay, name, out int tableAt);
        List<int> found = [];
        for (int at = YearOfTheDragonForeignWriter.XorStart; at < tableAt - 4 * question.Length; at += 4)
        {
            if (!Enumerable.Range(0, question.Length).All(k => ((U32(overlay, at + 4 * k) ^ end) & (k == branch ? 0xFFFF0000 : 0xFFFFFFFF)) == question[k])) continue;
            uint address = YearOfTheDragonForeignWriter.OverlayBase + (uint)at, routine = table.Where(t => t <= address).DefaultIfEmpty(0u).Max();
            if (routine == 0 || Enumerable.Range(0, (int)(address - routine) / 4).Any(k => (U32(overlay, (int)(routine - YearOfTheDragonForeignWriter.OverlayBase) + 4 * k) ^ end) == Return))
                throw new InvalidDataException($"{name}'s code asks a question of the old ground where the editor doesn't know who asks.");
            found.AddRange(Enumerable.Range(0, table.Length).Where(c => table[c] == routine));
        }
        return [.. found.Distinct()];
    }

    /// <summary>A level's code with the routines its people and snowmen need on a new ground, in whole sectors behind it (the same array
    /// when it needs none, or has them): nobody waits for a Zoe who has not appeared yet, and an ordinary flame melts the snowmen.</summary>
    public static byte[] AddRoutines(byte[] overlay, string name)
    {
        if (overlay.Length < YearOfTheDragonForeignWriter.XorStart + 4 * 1024) return overlay;
        for (int at = 0; at + 4 <= overlay.Length; at += 0x800) if (U32(overlay, at) == Magic) return overlay;
        List<int> zoe = Askers(overlay, name, AsksZoe, WaitBranch), snow = Askers(overlay, name, AsksBreath, BreathBranch);
        if (zoe.Count + snow.Count == 0) return overlay;
        var table = YearOfTheDragonForeignWriter.ClassTable(overlay, name, out _);
        var (words, entries) = Routines(YearOfTheDragonForeignWriter.OverlayBase + (uint)overlay.Length, zoe.ToDictionary(c => c, c => table[c]), snow.ToDictionary(c => c, c => table[c]));
        return YearOfTheDragonForeignWriter.WithClassTable(Behind(overlay, words, name), name, entries);
    }

    /// <summary>A level's code with more behind it, in whole sectors.</summary>
    internal static byte[] Behind(byte[] overlay, uint[] words, string name)
    {
        const int sector = 2048;
        if (overlay.Length % sector != 0) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        byte[] result = new byte[overlay.Length + (4 * words.Length + sector - 1) / sector * sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        return result;
    }

    /// <summary>The routines to run at <paramref name="at"/>, for the classes that wait for Zoe and for the snowmen (class: its own
    /// routine), and where each class enters.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<int, uint> Entries) Routines(uint at, IReadOnlyDictionary<int, uint> zoe, IReadOnlyDictionary<int, uint> snow)
    {
        const int most = 8, kept = 16, frame = kept + 8 * most + 8;
        var c = new NativeCaveAssembler().Code("Waits");
        c.Word(Magic);
        foreach (var (cls, own) in zoe)
        {
            // Every Zoe near by who has not appeared passes for one who has finished, while whoever waits looks round.
            string n = "Zoe" + cls;
            c.Label(n).Addiu("sp", "sp", -frame).Sw("ra", frame - 4, "sp").Addiu("t1", "sp", kept).La("t0", ActiveObjects).Li("t4", (int)ZoeClass).Li("t7", (int)Finished);
            c.Label(n + "Next").Lw("t2", 0, "t0").Addiu("t6", "sp", kept + 8 * most - 8).Beqz("t2", n + "Own").Addiu("t0", "t0", 4).Lhu("t3", 0x36, "t2").Lhu("t5", 0x48, "t2").Bne("t3", "t4", n + "Next").Sltiu("t3", "t5", (int)Appeared);
            c.Beqz("t3", n + "Next").Nop().Beq("t1", "t6", n + "Own").Nop().Sw("t2", 0, "t1").Sw("t5", 4, "t1").Sh("t7", 0x48, "t2").B(n + "Next").Addiu("t1", "t1", 8);
            c.Label(n + "Own").Jal(own).Sw("zero", 0, "t1").Addiu("t1", "sp", kept).Li("t7", (int)Finished);
            c.Label(n + "Back").Lw("t2", 0, "t1").Lw("t5", 4, "t1").Beqz("t2", n + "Out").Addiu("t1", "t1", 8).Lhu("t3", 0x48, "t2").Nop().Bne("t3", "t7", n + "Back").Nop().B(n + "Back").Sh("t5", 0x48, "t2");
            c.Label(n + "Out").Lw("ra", frame - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", frame);
        }
        foreach (var (cls, own) in snow)
        {
            // The flame counts as the altar's breath, and one good flame is enough.
            string n = "Snow" + cls;
            c.Label(n).Lw("t0", Hits, "a0").Lui("t1", 1).And("t2", "t0", "t1").Beqz("t2", n + "Own").Lui("t3", 0x1000).Or("t0", "t0", "t3").Sw("t0", Hits, "a0").Lbu("t4", Melting, "a0").Li("t6", Melted).Sltiu("t5", "t4", MeltingFrom).Bnez("t5", n + "Own").Nop().Sb("t6", Melting, "a0");
            c.Label(n + "Own").J(own).Nop();
        }
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (label, index) in c.Labels) labels[label] = at + 4 * (uint)index;
        return (c.Encode(labels), zoe.Keys.Select(k => (k, labels["Zoe" + k])).Concat(snow.Keys.Select(k => (k, labels["Snow" + k]))).ToDictionary(x => x.Item1, x => x.Item2));
    }

    /// <summary>The people who come to Spyro as soon as a thing is done: per level their class, the kind (the first byte of
    /// their own data) that does so, and the data word that names the thing.</summary>
    internal static readonly IReadOnlyDictionary<int, (int Class, byte Kind, int Word)> Thankful = new Dictionary<int, (int, byte, int)> { [11] = (0x131, 2, 11) };

    /// <summary>Whether this person waits for a thing that is put away (<paramref name="put"/> says so of an object's index), and
    /// so has to be a plain speaker (kind 0). <paramref name="own"/>: where the person's own data starts in <paramref name="logic"/>.</summary>
    internal static bool Plain(int level, int cls, byte[] logic, int own, int ownEnd, Func<int, bool> put) =>
        Thankful.TryGetValue(level, out var t) && t.Class == cls && own > 0 && own + 4 * t.Word + 4 <= ownEnd && logic[own] == t.Kind
        && put(BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(own + 4 * t.Word)));

    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
}
