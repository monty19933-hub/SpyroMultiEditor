using System.Buffers.Binary;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Locates a placement table using the Count routine's load of its address, including in older exports.</summary>
internal static class ObjectiveOverlayTable
{
    internal static int Find(byte[] overlay, uint loadAddress, int program, ReadOnlySpan<uint> count)
    {
        // Count starts with lui/addiu loading the table, then four stable instructions that read its first row.
        int bytes = count.Length * sizeof(uint);
        uint WordAt(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(offset));
        for (int i = program; i <= overlay.Length - bytes; i += 4)
        {
            uint high = WordAt(i), low = WordAt(i + 4);
            if ((high >> 16) != (count[0] >> 16) || (low >> 16) != (count[1] >> 16))
                continue;
            int j = 2;
            while (j < count.Length && WordAt(i + 4 * j) == count[j])
                j++;
            if (j != count.Length)
                continue;
            int table = unchecked((int)(((high & 0xFFFF) << 16) + (short)low - loadAddress));
            if (table >= i + bytes && table <= overlay.Length - 2)
                return table;
        }
        return -1;
    }
}
