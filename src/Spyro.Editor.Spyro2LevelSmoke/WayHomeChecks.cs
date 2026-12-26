using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>The way home of a level on a new ground (<see cref="Spyro2WayHome"/>): open from the start.</summary>
internal static class WayHomeChecks
{
    public static void Free(Action<bool, string> check)
    {
        // Made-up code: the mark read into a register, a wait, a branch on that register.
        static uint Load(int register, uint of) => 0x24u << 26 | 1u << 21 | (uint)register << 16 | of & 0xFFFF;
        static uint IfZero(int register) => 4u << 26 | (uint)register << 21 | 9;
        static byte[] Code(params uint[] words)
        {
            byte[] b = new byte[4 * words.Length];
            for (int k = 0; k < words.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4 * k), words[k]);
            return b;
        }
        const uint from = Spyro2Overlay.Base + 8;
        check(Spyro2WayHome.Gate(Code(1, 1, 1, Load(2, Spyro2WayHome.Mark), 0, IfZero(2), 1), from) == 20, "way home: the branch on the level's mark is found");
        check(Spyro2WayHome.Gate(Code(1, 1, 1, Load(2, Spyro2WayHome.Mark), 0, IfZero(3), 1), from) is null && Spyro2WayHome.Gate(Code(1, 1, 1, Load(2, Spyro2WayHome.Mark + 4), 0, IfZero(2), 1), from) is null
            && Spyro2WayHome.Gate(Code(Load(2, Spyro2WayHome.Mark), IfZero(2), 1, 1), from) is null, "way home: another register, another byte or code before the arch's is left alone");
    }

    public static void Disc(Spyro2Disc disc, Action<bool, string> check)
    {
        int ways = 0;
        foreach (var level in Spyro2Levels.Read(disc))
        {
            byte[] code = Spyro2Levels.ReadOverlay(disc, level);
            bool stands = Spyro2LevelData.Parse(level, Spyro2Levels.ReadEntry(disc, level)).Objects.Any(o => o.Class == Spyro2WayHome.Arch);
            byte[] open = Spyro2WayHome.Open(level, code, code);
            int changed = Enumerable.Range(0, code.Length / 4).Count(k => !code.AsSpan(4 * k, 4).SequenceEqual(open.AsSpan(4 * k, 4)));
            check(!stands || Spyro2WayHome.Waits(level, code, code), $"{level.Name}: its way home waits for the level's mark");
            check(changed == (Spyro2WayHome.Waits(level, code, code) ? 1 : 0) && !Spyro2WayHome.Waits(level, open, code) && ReferenceEquals(Spyro2WayHome.Open(level, open, code), open), $"{level.Name}: opened by one instruction, once");
            if (stands) ways++;
        }
        check(ways == 18, $"way home: 18 levels end at one ({ways})");
    }
}
