using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Seashell Shore begins under water, and on a new ground it must not (USA Rev 1, read from the code and played on the
/// original and on two new grounds, 2026-12-23). As a level begins, the executable asks for Seashell Shore's id (14, at
/// 0x8002C7A4) and puts Spyro into his swimming state (41): the original starts in a cave under the sea. On dry new ground he
/// stood on the grass swimming, Sparx in his bubble: the stick only turned him, and he moved only while the player held a
/// swimming button.
/// <para>The executable's own code is checked at every level load and must stay. But Spyro's state is changed by one routine
/// (0x8004BF1C), which leaves the swimming states to the level's own code, and that part lies past what the game checks. There
/// the swimming case now looks who asked: the level's beginning, in the main area, gets Spyro on his feet (state 0, by the
/// code's own case for standing); everyone else gets the swimming he asked for. Same length: two empty places, a jump and two
/// words that were cleared twice made the room.</para></summary>
public static class YearOfTheDragonDryStart
{
    /// <summary>The one level that begins under water (level index).</summary>
    public const int Level = 4;
    /// <summary>Where the level's code has its swimming case (states 40 and 41), the end of that case, its case for standing, and
    /// the way out of all cases.</summary>
    internal const uint Case = 0x80096E00, End = 0x80096F88, Standing = 0x80096C0C, Out = 0x800973D4;
    internal const int CaseWords = 10, EndWords = 21;
    /// <summary>Where the executable's level start goes on after asking for Spyro's state, and the word that names the sub-area.</summary>
    internal const uint LevelStart = 0x8002C7C4, SubArea = 0x8006C6A8;
    /// <summary>SHA-256 of the release's two pieces of code, one after the other.</summary>
    private const string Release = "73a096468d8b66cee187ecea3698a0f2e0c5f10c962ced6a1cb513ef97149585";

    private const int Zero = 0, At = 1, V0 = 2, V1 = 3, T0 = 8, T1 = 9, T2 = 10, S0 = 16, S5 = 21, Sp = 29;
    private const uint Words = 0x80070000; // Spyro's words lie round it: 0x450 his state, 0x454, 0x458 what he is in (11: water), 0x560

    /// <summary>The two pieces of code as written. The asker's return address lies 0xE4 bytes up the stack: this routine's frame
    /// of 0x70 bytes, then the state routine's, which keeps it at +0x74.</summary>
    internal static (uint[] Case, uint[] End) Code()
    {
        const uint clear = End + 4, water = End + 8, inWater = End + 20, asked = End + 48, back = Case + 12;
        uint[] first =
        [
            Lw(T0, 0xE4, Sp), J(asked), Lui(S0, Words),
            Addiu(S0, S0, 0x458), Lw(V1, 0, S0), Addiu(V0, Zero, 7), Beq(V1, V0, Case + 24, inWater),
            Addiu(V0, V1, -11), Sltiu(V0, V0, 2), Bne(V0, Zero, Case + 36, inWater), // (the next word, which stays, only sets v0)
        ];
        uint[] last =
        [
            Lui(At, Words), Sw(Zero, 0x560, At), Addiu(V0, Zero, 11), J(Out), Sw(V0, 0x458, At),
            Lui(At, Words), Lw(V1, 0x450, At), Addiu(V0, Zero, 42), Bne(V1, V0, inWater + 12, water), Addiu(V0, Zero, 2), J(clear), Sw(V0, 0x454, At),
            Lui(T1, LevelStart + 0x8000), Addiu(T1, T1, Low(LevelStart)), Lw(T2, Low(SubArea), S0), Xor(T0, T0, T1), Or(T0, T0, T2),
            Bne(T0, Zero, asked + 20, back), 0, J(Standing), Addu(S5, Zero, Zero),
        ];
        return first.Length == CaseWords && last.Length == EndWords ? (first, last) : throw new InvalidOperationException("The dry start's code does not fit its place.");
    }

    /// <summary>The level's code with a dry start (the same array when it has one already). Refuses code that is not the release's.</summary>
    public static byte[] Apply(byte[] overlay)
    {
        uint end = overlay.Length >= 8 ? BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(4)) : 0; // (from XorStart on the code is stored xor this word)
        int first = (int)(Case - YearOfTheDragonForeignWriter.OverlayBase), last = (int)(End - YearOfTheDragonForeignWriter.OverlayBase);
        if (first < YearOfTheDragonForeignWriter.XorStart || overlay.Length < last + 4 * EndWords || end < End + 4 * EndWords) throw Unknown();
        uint[] was = [.. Enumerable.Range(0, CaseWords).Select(k => Word(first + 4 * k)), .. Enumerable.Range(0, EndWords).Select(k => Word(last + 4 * k))];
        var (a, b) = Code();
        if (was.SequenceEqual(a.Concat(b))) return overlay;
        byte[] plain = new byte[4 * was.Length];
        for (int k = 0; k < was.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(plain.AsSpan(4 * k), was[k]);
        if (Convert.ToHexStringLower(SHA256.HashData(plain)) != Release) throw Unknown();
        byte[] result = (byte[])overlay.Clone();
        for (int k = 0; k < a.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(first + 4 * k), a[k] ^ end);
        for (int k = 0; k < b.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(last + 4 * k), b[k] ^ end);
        return result;
        uint Word(int at) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) ^ end;
        static InvalidDataException Unknown() => new("Seashell Shore's code differs from the release's where Spyro begins to swim, so it can't be given a dry start.");
    }

    private static int Low(uint address) => (short)(ushort)address;
    private static uint I(int op, int rs, int rt, int imm) => (uint)(op << 26 | rs << 21 | rt << 16) | (ushort)imm;
    private static uint Lui(int rt, uint address) => I(15, 0, rt, (int)(address >> 16));
    private static uint Lw(int rt, int off, int rs) => I(35, rs, rt, off);
    private static uint Sw(int rt, int off, int rs) => I(43, rs, rt, off);
    private static uint Addiu(int rt, int rs, int imm) => I(9, rs, rt, imm);
    private static uint Sltiu(int rt, int rs, int imm) => I(11, rs, rt, imm);
    private static uint Beq(int rs, int rt, uint at, uint to) => I(4, rs, rt, ((int)to - (int)at - 4) / 4);
    private static uint Bne(int rs, int rt, uint at, uint to) => I(5, rs, rt, ((int)to - (int)at - 4) / 4);
    private static uint R(int funct, int rd, int rs, int rt) => (uint)(rs << 21 | rt << 16 | rd << 11 | funct);
    private static uint Addu(int rd, int rs, int rt) => R(33, rd, rs, rt);
    private static uint Or(int rd, int rs, int rt) => R(37, rd, rs, rt);
    private static uint Xor(int rd, int rs, int rt) => R(38, rd, rs, rt);
    private static uint J(uint to) => 2u << 26 | to >> 2 & 0x03FFFFFF;
}
