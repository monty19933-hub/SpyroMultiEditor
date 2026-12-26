using System.Buffers.Binary;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>What people of a Year of the Dragon level wait for that a new ground no longer has (USA Rev 1, seen in play
/// 2026-12-23, every person of 22 new levels and homeworlds visited):
/// <list type="bullet">
/// <item><b>A moving piece of the ground.</b> The level's code starts a piece's movement by number (0x80021EFC) and asks for its
/// state (0x80021F60: bit 1, it has come to rest). A new ground has no moving pieces, the question finds none, and what the
/// caller had in the register stays: Bamboo Terrace's last speaker held Spyro for good, waiting for a gate to open. Where the
/// answer's bit 1 is tested, the question's empty delay slot now says "at rest"; a piece that exists (in the level's own
/// sub-areas) overwrites it with its own state (<see cref="AtRest"/>).</item>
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
/// </list></summary>
public static class YearOfTheDragonWaits
{
    /// <summary>The game's question for a moving piece's state.</summary>
    public const uint Question = 0x80021F60;
    /// <summary>The last byte of a level's code that the game checks (<see cref="YearOfTheDragonExport"/>): nothing before it changes.</summary>
    public const uint CheckedEnd = 0x8007B874;
    /// <summary>The state of an open way home (its record's byte 0x48; 0 as stored: its code looks whether it is to be open,
    /// and goes to this one or sinks it).</summary>
    public const byte ArchOpen = 3;
    private const uint Jal = 0x0C000000 | ((Question >> 2) & 0x03FFFFFF), AndiState = 0x30420002, MoveState = 0x00401821, AndiKept = 0x30620002, SayAtRest = 0x24020002;

    /// <summary>The delay slots (offsets in the overlay) that <see cref="AtRest"/> fills.</summary>
    internal static List<int> Slots(byte[] overlay)
    {
        List<int> found = [];
        if (overlay.Length < YearOfTheDragonForeignWriter.XorStart) return found;
        uint end = U32(overlay, 4);
        int stop = (int)Math.Min((long)end - YearOfTheDragonForeignWriter.OverlayBase, overlay.Length) - 40;
        uint At(int at) => U32(overlay, at) ^ end; // (the stored code, from XorStart to the end word)
        for (int at = (int)(CheckedEnd + 4 - YearOfTheDragonForeignWriter.OverlayBase); at < stop; at += 4)
        {
            if (At(at) != Jal || At(at + 4) != 0) continue;
            // Straight away, or kept in another register first and tested a few steps on.
            bool asks = At(at + 8) == AndiState || At(at + 12) == AndiState
                || At(at + 8) == MoveState && Enumerable.Range(3, 7).Any(k => At(at + 4 * k) == AndiKept);
            if (asks) found.Add(at + 4);
        }
        return found;
    }

    /// <summary>A level's code whose waits for a moving piece end where there is no such piece (the same array when the level
    /// has no such wait, or has been changed already).</summary>
    public static byte[] AtRest(byte[] overlay)
    {
        var slots = Slots(overlay);
        if (slots.Count == 0) return overlay;
        byte[] result = (byte[])overlay.Clone();
        foreach (int at in slots) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at), SayAtRest ^ U32(overlay, 4));
        return result;
    }

    // The wait: for each object near by, "is it Zoe (0x110)? then keep her in the speaker's data, and wait unless her state and
    // stage are 0 and 5 (finished)". The compiler left three empty places in it, enough to ask for stage 0 or 1 too (not
    // appeared yet: 0x200 is stage 2, state 0). An object that is not Zoe branches away before it reads what the first one holds.
    private const uint Bne = 0x14450000, Beqz = 0x10400000;
    private static readonly uint[] AsksZoe = [0x24060110, 0x24050500, 0x84620036, 0, 0x14460006, 0, 0xAEC30034, 0x94620048, 0, Bne, 0];
    private static readonly uint[] PassesZoe = [0x24060110, 0x24050500, 0x84620036, 0, 0x14460006, 0x94620048, 0xAEC30034, 0x10450003, 0x2C420200, Beqz, 0];
    private const int WaitBranch = 9;

    /// <summary>Where a level's code waits for every Zoe near by (offsets in the overlay).</summary>
    internal static List<int> ZoeWaits(byte[] overlay)
    {
        List<int> found = [];
        if (overlay.Length < YearOfTheDragonForeignWriter.XorStart) return found;
        uint end = U32(overlay, 4);
        int stop = (int)Math.Min((long)end - YearOfTheDragonForeignWriter.OverlayBase, overlay.Length) - 4 * AsksZoe.Length;
        for (int at = (int)(CheckedEnd + 4 - YearOfTheDragonForeignWriter.OverlayBase); at < stop; at += 4)
            if (Enumerable.Range(0, AsksZoe.Length).All(k => ((U32(overlay, at + 4 * k) ^ end) & (k == WaitBranch ? 0xFFFF0000 : 0xFFFFFFFF)) == AsksZoe[k])) found.Add(at);
        return found;
    }

    /// <summary>A level's code where nobody waits for a Zoe who has not appeared yet (the same array when nobody does).</summary>
    public static byte[] PassZoe(byte[] overlay)
    {
        var waits = ZoeWaits(overlay);
        if (waits.Count == 0) return overlay;
        byte[] result = (byte[])overlay.Clone(); uint end = U32(overlay, 4);
        foreach (int at in waits)
            for (int k = 0; k < PassesZoe.Length; k++)
                BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * k), (PassesZoe[k] | (k == WaitBranch ? (U32(overlay, at + 4 * k) ^ end) & 0xFFFF : 0)) ^ end);
        return result;
    }

    // The snowman's question: lw hits; is it the altar's breath (0x10000000)?; no: skip; how far has it melted (record byte 0x4F,
    // from 32 on)?; ...; less than 160: a little more.
    private static readonly uint[] AsksBreath = [0x8E220018, 0x3C031000, 0x00431024, 0x10400000, 0, 0x9222004F, 0, 0x14400002, 0x24020020, 0xA222004F, 0x9223004F, 0, 0x2C6200A0];
    private const int BreathWord = 1, BreathBranch = 3, MeltedWord = 12;
    private const uint Flame = 0x3C030001, MeltedSoon = 0x2C620022;

    /// <summary>A level's code whose snowmen melt in an ordinary flame (the same array when it has none, or has been changed already).</summary>
    public static byte[] MeltsByFlame(byte[] overlay)
    {
        if (overlay.Length < YearOfTheDragonForeignWriter.XorStart) return overlay;
        uint end = U32(overlay, 4);
        byte[] result = overlay;
        int stop = (int)Math.Min((long)end - YearOfTheDragonForeignWriter.OverlayBase, overlay.Length) - 4 * AsksBreath.Length;
        for (int at = (int)(CheckedEnd + 4 - YearOfTheDragonForeignWriter.OverlayBase); at < stop; at += 4)
        {
            if (!Enumerable.Range(0, AsksBreath.Length).All(k => ((U32(overlay, at + 4 * k) ^ end) & (k == BreathBranch ? 0xFFFF0000 : 0xFFFFFFFF)) == AsksBreath[k])) continue;
            if (ReferenceEquals(result, overlay)) result = (byte[])overlay.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * BreathWord), Flame ^ end);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * MeltedWord), MeltedSoon ^ end);
        }
        return result;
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
