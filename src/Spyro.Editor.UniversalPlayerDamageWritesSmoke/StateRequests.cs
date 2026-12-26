using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

/// <summary>States of Spyro's that object code asks for (<see cref="UniversalPlayerStateRequests"/>), on made-up instruction sequences.</summary>
internal static class StateRequests
{
    private static uint I(int op, int rs, int rt, int imm) => UniversalMips.EncodeI(op, rs, rt, unchecked((short)imm));
    private static uint Or(int rd, int rs, int rt) => ((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | 0x25;
    private const int Zero = 0, At = 1, V0 = 2, V1 = 3, A0 = 4, S4 = 20;

    internal static void Run(Action<bool, string> check, Func<uint[], (UniversalOverlay Overlay, SortedSet<uint> Code)> fixture)
    {
        (int[] States, int Unknown) Read(params uint[] words)
        {
            var f = fixture([.. words, UniversalMips.JrRa, 0]);
            var (requests, unknown) = UniversalPlayerStateRequests.Analyze(f.Overlay, f.Code);
            return ([.. requests.Select(r => r.State)], unknown.Count);
        }
        bool Is((int[] States, int Unknown) r, int unknown, params int[] states) => r.Unknown == unknown && r.States.SequenceEqual(states);
        uint high = I(15, 0, At, 0x8008), contact = I(43, At, V0, 0x8C4C), wanted = I(43, At, V0, 0x8C70), readBack = I(35, At, V0, 0x8C4C), flag = I(15, 0, V0, 0x8000);
        check(Is(Read(high, flag, I(13, V0, V0, 0x1000), contact), 0, 26), "the push flag is state 26");
        check(Is(Read(high, flag, I(13, V0, V0, 0x2147), contact), 0), "other contact flags ask for nothing");
        check(Is(Read(high, readBack, 0, I(13, V0, V0, 0x1000), contact), 0, 26), "the push flag added to flags read back");
        check(Is(Read(high, readBack, 0, flag, I(35, At, V1, 0x8C4C), I(13, V0, V0, 0x200), Or(V0, V1, V0), contact), 0), "another flag added to flags read back asks for nothing");
        check(Is(Read(high, I(9, 0, V0, 8), wanted), 0, 8) && Is(Read(high, I(9, 0, V0, 35), I(43, At, V0, 0x8AD0)), 0, 35), "a state asked for by its number, and one written straight in");
        check(Is(Read(high, I(35, At, V0, 0x8000), 0, wanted), 1), "a state from a variable is reported, not guessed");
        check(Is(Read(high, I(35, At, V0, 0x8000), 0, contact), 1), "contact flags from a variable are reported");
        check(Is(Read(high, I(9, 0, V0, 45), wanted), 1), "a number past the last state is reported");
        // The value is set before one way in and before the other: both count.
        check(Is(Read(high, I(4, A0, 0, 3), I(9, 0, V0, 8), I(9, 0, V0, 17), 0, wanted), 0, 8, 17), "where two paths meet, each path's state counts");
        check(Is(Read(high, flag, I(4, A0, 0, 2), I(13, V0, V0, 0x200), I(13, V0, V0, 0x1000), contact), 0, 26), "a push set on one path only counts");
        check(Is(Read(high, I(4, A0, 0, 2), 0, I(9, 0, V0, 8), wanted), 1), "a value only one path sets is reported");
        // Compared equal with a number, a variable is that number from there on.
        check(Is(Read(high, I(35, A0, S4, 0x48), I(9, 0, V1, 6), I(5, S4, V1, 2), 0, I(43, At, S4, 0x8C70)), 0, 6), "a comparison tells the state");
        // A call keeps s0-s7 only; a0 is the state for the game's own set-state routines, delay slot included.
        check(Is(Read(high, I(9, 0, S4, 8), UniversalMips.EncodeJ(3, 0x80010000), 0, high, I(43, At, S4, 0x8C70)), 0, 8), "a call keeps s4");
        check(Is(Read(high, I(9, 0, V0, 8), UniversalMips.EncodeJ(3, 0x80010000), 0, high, wanted), 1), "a call does not keep v0");
        foreach (uint routine in new[] { UniversalPlayerStateRequests.SetState, UniversalPlayerStateRequests.SetStateIfAlive })
            check(Is(Read(UniversalMips.EncodeJ(3, routine), I(9, 0, A0, 32)), 0, 32), "a call of the game's set-state routine");
        check(Is(Read(high, I(9, 0, V0, 8), I(43, At, V0, 0x8C74)), 0), "the word beside it is no state");
    }
}
