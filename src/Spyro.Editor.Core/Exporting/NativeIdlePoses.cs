using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>The poses Spyro takes when he has stood still a while. The game goes round nine states (the table at 0x8006BC60, read
/// at 0x80041558: 18 and 36-43, animations 19 and 37-44) and takes the next one whose animation the level has; no level of the
/// game has any of them but 19 and 40, so he looks about and yawns in turn. Spyro 2's swims lie in the free slots 39 and 41-44
/// (<see cref="NativeSwimAnimations"/>): in a level that swims he would wait on dry land in the first frame of a stroke and stay
/// so until he is moved. Their states give their places in the round to the game's own two.</summary>
internal static class NativeIdlePoses
{
    internal const uint Table = 0x8006BC60;
    internal static ReadOnlySpan<int> Stock => [18, 36, 37, 38, 39, 40, 41, 42, 43];
    internal static ReadOnlySpan<int> Own => [18, 36, 37, 39, 18, 39, 18, 39, 36];

    internal static void PatchExe(byte[] exe)
    {
        var table = exe.AsSpan(checked((int)(Table - UniversalExeBindings.ExeBase)), 4 * Stock.Length);
        bool stock = true, own = true;
        for (int i = 0; i < Stock.Length; i++)
        {
            int state = BinaryPrimitives.ReadInt32LittleEndian(table[(4 * i)..]);
            stock &= state == Stock[i]; own &= state == Own[i];
        }
        if (own) return;
        if (!stock) throw new InvalidDataException("The USA executable's waiting poses differ from their known layout.");
        for (int i = 0; i < Own.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(table[(4 * i)..], Own[i]);
    }
}
