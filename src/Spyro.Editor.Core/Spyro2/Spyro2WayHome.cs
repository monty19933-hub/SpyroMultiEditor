using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The way home at the end of a level on a new ground. Spyro 2 shows the arch (class 426) only once Spyro has the
/// level's talisman, in the last homeworld's levels its main orb: until then nothing stands there. On its own ground the way
/// leads to it all the same; on a random one the end of the level was an empty spot, and a task that can't be played there
/// would have kept it shut. So a new ground's stands open from the start, as the game shows it to Spyro coming back to a
/// level he finished: the arch reads the level's mark (a byte a level) in its first step and leaves while it is 0; that one
/// branch is taken out of the level's own code. Walking in is leaving the level as from the pause menu: nothing counts as done.</summary>
public static class Spyro2WayHome
{
    public const int Arch = 426;
    /// <summary>The level's mark: its talisman (or main orb) is had. One byte per level.</summary>
    public const uint Mark = 0x8006B264;
    /// <summary>How far (words) into the arch's code its first step reads the mark.</summary>
    private const int Within = 40;

    /// <summary>The level's code with its way home open from the start; the same bytes when it has none, or when it is open
    /// already.</summary>
    public static byte[] Open(Spyro2Level level, byte[] overlay, byte[] release)
    {
        if (Code(level, release) is not { } from || Gate(overlay, from) is not { } at) return overlay;
        byte[] result = (byte[])overlay.Clone();
        result.AsSpan(at, 4).Clear();
        return result;
    }

    /// <summary>Whether the level's way home waits for its mark (its code as the release has it).</summary>
    public static bool Waits(Spyro2Level level, byte[] overlay, byte[] release) => Code(level, release) is { } from && Gate(overlay, from) is not null;

    // (A level is written many times while a random game is made: its code is read through once.)
    private static readonly ConcurrentDictionary<(int, int), uint?> Codes = new();
    private static uint? Code(Spyro2Level level, byte[] release) => Codes.GetOrAdd((level.TemplateIndex, release.Length),
        _ => Spyro2Overlay.Parse(level, release).Update.Cases.TryGetValue(Arch, out uint from) ? from : null);

    /// <summary>Where (in the overlay's bytes) the branch is that leaves while the mark is 0: the mark loaded into a register,
    /// and that register against 0 within the next words. Null: none.</summary>
    internal static int? Gate(byte[] overlay, uint from)
    {
        int start = (int)(from - Spyro2Overlay.Base);
        if (start < 0) return null;
        uint Word(int at) => at + 4 <= overlay.Length ? BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) : 0;
        for (int k = 0; k < Within; k++)
        {
            uint load = Word(start + 4 * k);
            if (load >> 26 != 0x24 || (load & 0xFFFF) != (Mark & 0xFFFF)) continue;
            uint register = load >> 16 & 31;
            for (int next = k + 1; next <= k + 3; next++)
            {
                uint branch = Word(start + 4 * next);
                if (branch >> 26 == 4 && (branch >> 21 & 31) == register && (branch >> 16 & 31) == 0) return start + 4 * next;
            }
        }
        return null;
    }
}
