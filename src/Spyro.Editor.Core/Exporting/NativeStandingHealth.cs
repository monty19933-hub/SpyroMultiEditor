using System.Buffers.Binary;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Spyro the Dragon's Spyro never goes on with less than no health.
/// <para>A hit takes one from his health (0x80041018), and the end of the hurt movement turns "below 0" into his death. A
/// dragon's rescue that begins in that moment puts him back on his feet instead (its end, 0x8002CBD0), and so does the way
/// out of a level: he goes on with -1. Nothing can hurt him then, but no doorway takes him any more either (0x800570FC asks
/// for 0 or more), so the game cannot be played on (seen 2026-12-23 in a random game; the original game has the same
/// fault).</para>
/// <para>The game's own reset (0x8004AC24) runs after every scene and at every arrival. Both its halves load the same
/// address half again and again; six of those loads become: health += health below 0 ? 1 : 0. The half for a level's start
/// changes the word in memory; the half for a scene's end, which keeps his health in s1 while it clears the rest, changes
/// s1. He stands there with 0, one hit from his death, as before that hit.</para></summary>
public static class NativeStandingHealth
{
    private const uint ExeBase = 0x8000F800, Health = 0x80078BBC;
    private const uint HighHalf = 0x3C018008;   // lui at, 0x8008

    /// <summary>Address and new word. A scene's end: srl t1, s1, 31 / addu s1, s1, t1. A level's start: lw t0, health /
    /// srl t1, t0, 31 / addu t0, t0, t1 / sw t0, health.</summary>
    public static readonly IReadOnlyList<(uint Address, uint Word)> Words = Array.AsReadOnly<(uint, uint)>(
    [
        (0x8004AD04, 0x00114FC2), (0x8004AD10, 0x02298821),
        (0x8004ADC4, 0x8C280000 | (Health & 0xFFFF)), (0x8004ADCC, 0x00084FC2), (0x8004ADD4, 0x01094021), (0x8004ADDC, 0xAC280000 | (Health & 0xFFFF)),
    ]);

    /// <summary>What stands around them: each half's first load of the address half, his health read into s1 and written back
    /// from it, and the stores the replaced loads stood before (they go on using the first load).</summary>
    public static readonly IReadOnlyList<(uint Address, uint Word)> Around = Array.AsReadOnly<(uint, uint)>(
    [
        (0x8004ACC0, 0x8E310000 | (Health & 0xFFFF)), (0x8004ACF8, HighHalf), (0x8004AD08, 0xA0228A77), (0x8004AD14, 0xAC310000 | (Health & 0xFFFF)),
        (0x8004AD98, HighHalf), (0x8004ADC8, 0xAC208A88), (0x8004ADD0, 0xAC208CA4), (0x8004ADD8, 0xAC208CA8), (0x8004ADE0, 0xAC208CAC),
    ]);

    /// <summary>Puts it into the executable; one that has it already stays as it is.</summary>
    public static bool ApplyForExport(byte[] exe)
    {
        bool around = Around.All(w => Word(exe, w.Address) == w.Word);
        if (around && Words.All(w => Word(exe, w.Address) == w.Word)) return false;
        if (!around || Words.Any(w => Word(exe, w.Address) != HighHalf))
            throw new InvalidDataException("The game's reset of Spyro is not the USA game's, so his health cannot be kept right after a rescue.");
        foreach (var (address, word) in Words) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan((int)(address - ExeBase)), word);
        return true;
    }

    private static uint Word(byte[] exe, uint pc) =>
        pc - ExeBase + 4 <= exe.Length ? BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan((int)(pc - ExeBase))) : 0;
}
