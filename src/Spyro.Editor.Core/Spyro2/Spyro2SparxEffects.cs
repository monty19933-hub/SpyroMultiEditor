using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Lets the native Sparx update honor the rescue camera's draw range for the trail and glow too.</summary>
internal static class Spyro2SparxEffects
{
    private const int CaseBytes = 0x210;
    private const int At = 1, V0 = 2, V1 = 3, A2 = 6;
    private const int Sine = 0x1BD8, Cosine = 0x1C58;
    private const uint AllocateGlow = 0x8004A87C;
    private const uint TrailParticle = 0x24050042; // addiu a1, zero, 0x42

    internal static bool FollowDrawRange(Spyro2Overlay stock, byte[] overlay)
    {
        if (!stock.Update.Cases.TryGetValue(Spyro2CreatureColours.Sparx, out uint entry)) return false;
        int at = (int)(entry - Spyro2Overlay.Base);
        if (at < 0 || at + CaseBytes > stock.Bytes.Length || at + CaseBytes > overlay.Length) return false;
        Span<byte> destination = overlay.AsSpan(at, CaseBytes);
        if (!destination.SequenceEqual(stock.Bytes.Slice(at, CaseBytes))) return false;

        Span<uint> code = stackalloc uint[CaseBytes / 4];
        for (int i = 0; i < code.Length; i++) code[i] = BinaryPrimitives.ReadUInt32LittleEndian(destination[(4 * i)..]);
        int trailCheck = code[..48].IndexOf(0x28420002u); // slti v0, v0, 2
        if (trailCheck < 2 || code[trailCheck - 1] != 0 || code[trailCheck + 1] >> 16 != 0x1440) return false;
        int first = trailCheck + 3;
        int end = trailCheck + 2 + (short)code[trailCheck + 1];
        if (end < first + 24 || end + 23 >= code.Length) return false;
        var trail = code[first..end];
        int particle = trail.IndexOf(TrailParticle);
        if (particle < 0 || trail[(particle + 1)..].IndexOf(TrailParticle) < 0) return false;

        int actor = 0;
        foreach (uint word in trail)
            if ((word & 0xFC1FFFFF) == 0x90030046) // lbu v1, 0x46(actor), Sparx's heading
            {
                actor = UniversalMips.Rs(word);
                break;
            }
        if (actor is < 16 or > 23 || !GuardTrail(code, first, end) || !GuardGlow(code, end, actor)) return false;
        code[trailCheck - 1] = UniversalMips.EncodeI(0x24, actor, At, 0x4C);
        for (int i = 0; i < code.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(destination[(4 * i)..], code[i]);
        return true;
    }

    private static bool GuardTrail(Span<uint> code, int first, int end)
    {
        // Fold one sine-table low address into its load. Its old slot holds the new branch,
        // so no native instruction address outside this setup or level allocation moves.
        for (int low = first + 2; low < first + 17; low++)
        {
            uint word = code[low];
            int register = UniversalMips.Rt(word), addressLow = UniversalMips.Imm(word);
            if (addressLow is not (Sine or Cosine) || word != UniversalMips.EncodeI(9, register, register, addressLow)
                || code[low - 1] != UniversalMips.EncodeI(15, 0, register, 0x8006)) continue;
            int address = addressLow == Sine ? V1 : V0;
            int sample = addressLow == Sine ? V1 : A2;
            uint addIndex = 0x00600021u | (uint)(register << 16 | address << 11); // addu address, v1, register
            int indexed = code[(low + 1)..end].IndexOf(addIndex);
            if (indexed < 0) continue;
            int afterIndex = low + 2 + indexed;
            int load = code[afterIndex..end].IndexOf(UniversalMips.EncodeI(0x21, address, sample, 0));
            if (load < 0) continue;
            for (int i = first; i < low; i++)
                if (UniversalMips.IsBranch(code[i])) return false;
            code[afterIndex + load] |= (uint)addressLow;
            code[first..low].CopyTo(code[(first + 1)..(low + 1)]);
            code[first] = SkipIfHidden(first, end);
            return true;
        }
        return false;
    }

    private static bool GuardGlow(Span<uint> code, int start, int actor)
    {
        int offset = code[start..(start + 5)].IndexOf(0x28420003u); // slti v0, v0, 3
        if (offset < 2) return false;
        int check = start + offset, first = check + 3, clear = check + 13;
        uint load = code[first];
        if (code[check - 1] != 0 || code[check + 1] != 0x1440000B || code[check + 2] != 0 || code[first + 1] != 0
            || code[check + 9] != UniversalMips.EncodeJ(3, AllocateGlow) || code[clear] != load
            || (load & 0xFC1FFFFF) != 0x8C020010 || code[clear + 4] != 0xA0400010
            || code[clear + 5] != UniversalMips.EncodeI(0x2B, UniversalMips.Rs(load), 0, 0x10)) return false;

        // Move the existing load into the health branch's delay slot. The hidden case uses
        // the game's own cleanup so the current glow stops and the next visible update can recreate it.
        code[check - 1] = UniversalMips.EncodeI(0x24, actor, At, 0x4C);
        code[check + 2] = load;
        code[first] = SkipIfHidden(first, clear);
        return true;
    }

    private static uint SkipIfHidden(int from, int to) => UniversalMips.EncodeI(4, At, 0, to - from - 1);
}
