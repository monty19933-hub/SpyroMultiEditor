using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Whether a piece of the executable is free to put code in: every way the game could get into it from outside.
/// (A search for jumps and addresses alone once took half of a routine in use for free: a branch led into it.)</summary>
internal static class FreePlace
{
    /// <summary>What leads into the <paramref name="words"/> words at <paramref name="place"/> from outside them: jumps, calls,
    /// branches and addresses (whole, or made of an upper and a lower half) in the executable, jumps, calls and addresses in
    /// <paramref name="others"/> (code loaded beside it), and the code before it running on.</summary>
    public static List<string> WaysIn(byte[] exe, IEnumerable<byte[]> others, uint place, int words)
    {
        const uint returns = 0x03E00008;
        const int halvesApart = 24;
        List<string> ways = [];
        uint end = place + 4 * (uint)words;
        bool In(uint a) => a >= place && a < end;
        void Look(ReadOnlySpan<byte> bytes, Func<int, string?> name)
        {
            int count = bytes.Length / 4;
            for (int i = 0; i < count; i++)
            {
                uint w = Word(bytes, i), op = w >> 26;
                string? kind = op is 2 or 3 && In(0x80000000 | ((w & 0x03FFFFFF) << 2)) ? op == 2 ? "jump" : "call" : In(w) ? "address" : null;
                if (op == 15 && (w << 16) - place + 0x8000 < 0x10000)
                    for (int k = i + 1; k < Math.Min(count, i + halvesApart) && kind == null; k++)
                    {
                        uint v = Word(bytes, k);
                        if ((v >> 26) is 8 or 9 or 13 && ((v >> 21) & 31) == ((w >> 16) & 31)
                            && In((w << 16) + ((v >> 26) == 13 ? v & 0xFFFF : (uint)(short)v))) kind = "address in halves";
                    }
                if (kind != null && name(i) is { } at) ways.Add($"{kind} at {at}");
            }
        }
        var code = exe.AsSpan(Spyro2ObjectiveExe.Header);
        string? Own(int i) => Spyro2ObjectiveExe.ExeBase + 4 * (uint)i is var a && In(a) ? null : $"0x{a:X8}";
        Look(code, Own);
        for (int i = 0; i < code.Length / 4; i++)
        {
            uint w = Word(code, i), op = w >> 26;
            bool branch = op is 1 or 4 or 5 or 6 or 7 || op == 18 && ((w >> 21) & 31) == 8;
            if (branch && In(Spyro2ObjectiveExe.ExeBase + 4 * (uint)(i + 1 + (short)w)) && Own(i) is { } at) ways.Add($"branch at {at}");
        }
        uint before = Word(code, (int)(place - 8 - Spyro2ObjectiveExe.ExeBase) / 4);
        if (before != returns && before >> 26 != 2) ways.Add("the code before it runs on");
        int n = 0;
        foreach (byte[] other in others) { int number = n++; Look(other, i => $"{number}+0x{4 * i:X}"); }
        return ways;
    }

    private static uint Word(ReadOnlySpan<byte> bytes, int i) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[(4 * i)..]);
}
