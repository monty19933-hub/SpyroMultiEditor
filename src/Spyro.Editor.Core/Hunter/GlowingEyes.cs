using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Eyes that glow while a fairy's power is on somebody (as Ripto's do beside his orbs in his last fight): only the sixteen colours
/// of his eye picture change, in the game's picture memory, from a cream white to a warm yellow and back again and again. Seen on the
/// face itself, so they turn, nod and blink with him.</summary>
/// <param name="Own">The colours as they are on the disc (sixteen, two bytes each).</param>
/// <param name="Steps">The same colours glowing, from the brightest to the faintest.</param>
internal sealed record GlowingEyes(byte[] Own, IReadOnlyList<byte[]> Steps)
{
    /// <summary>How many steps there are, and for how many updates each stays (a power of two).</summary>
    public const int StepCount = 4, Hold = 4, HoldBits = 2, PaletteBytes = 32;

    /// <summary>Made from the picture's own colours: its rim and lashes (reddish) glow orange, all inside them white.</summary>
    public static GlowingEyes Of(byte[] own)
    {
        static (int R, int G, int B) Of(ushort c) => (c & 31, c >> 5 & 31, c >> 10 & 31);
        var steps = Enumerable.Range(0, StepCount).Select(step =>
        {
            byte[] colours = new byte[PaletteBytes]; float faint = step / (float)(StepCount - 1);
            for (int i = 0; i < 16; i++)
            {
                ushort c = BinaryPrimitives.ReadUInt16LittleEndian(own.AsSpan(2 * i)); if (c == 0) continue;    // (nothing is drawn there)
                var (r, g, _) = Of(c); var glow = r > g ? Vector3.Lerp(new(31, 25, 11), new(31, 17, 3), faint) : Vector3.Lerp(new(31, 31, 27), new(31, 27, 13), faint);
                BinaryPrimitives.WriteUInt16LittleEndian(colours.AsSpan(2 * i), (ushort)(c & 0x8000 | (int)MathF.Round(glow.X) | (int)MathF.Round(glow.Y) << 5 | (int)MathF.Round(glow.Z) << 10));
            }
            return colours;
        }).ToArray();
        return new(own, steps);
    }

    /// <summary>What a game's program keeps of them: where the colours lie (a rectangle, to be filled in: <paramref name="x"/>, <paramref name="y"/>),
    /// his own and the steps.</summary>
    public byte[] Bytes(int x, int y)
    {
        byte[] at = new byte[8];
        foreach (var (k, v) in new[] { (0, x), (1, y), (2, 16), (3, 1) }) BinaryPrimitives.WriteUInt16LittleEndian(at.AsSpan(2 * k), (ushort)v);
        return [.. at, .. Own, .. Steps.SelectMany(s => s)];
    }
    /// <summary>Where his own colours and the first step stand in <see cref="Bytes"/>.</summary>
    public const int OwnAt = 8, StepsAt = OwnAt + PaletteBytes;
}
