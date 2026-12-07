using System.Buffers.Binary;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

public static partial class UniversalSpecialBehaviors
{
    private const uint OrbGlintPool = 0x80077108, AllocateOrbGlint = 0x8005882C;
    private const int OrbGlintSlots = 6, OrbGlintLifeOffset = 0x0C, OrbGlintPeriod = 32;
    private const int OrbGlintStyle = 0x400E, OrbGlintLandingSparks = 4;
    // The native star fades each colour channel in steps of eight.
    private const uint OrbLandingGold = 0x2C40D8E8;
    // Lifetime, half-period, starting angle, and angular velocity for the host's rotating glint.
    private const uint OrbGlintMotion = 0x03101830, OrbGlintColour = 0x00B8E8FF;

    internal static bool SupportsOrbGlints(byte[]? executable)
    {
        if (executable is null) return false;
        bool Match(uint address, uint word)
        {
            int offset = 0x800 + (int)(address - 0x80010000);
            return executable.Length >= offset + 4 && BinaryPrimitives.ReadUInt32LittleEndian(executable.AsSpan(offset)) == word;
        }
        return Match(AllocateOrbGlint, 0x3C018007) && Match(AllocateOrbGlint + 4, 0x24217108)
            && Match(AllocateOrbGlint + 8, 0x202200C0) && Match(AllocateOrbGlint + 0x10, 0x9023000C)
            && Match(0x80058554, 0x27187108) && Match(0x80058568, 0x8F01000C)
            && Match(0x80058610, 0x3085FF00) && Match(0x80058614, 0x308400FF)
            && Match(0x8003AB94, 0xA2030014) && Match(0x8003AB98, 0xA2020015);
    }

    private static void CallOrbGlint(Asm a, string label)
    {
        a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label));
        a.Nop();
    }

    private static void EmitOrbGlintSlots(Asm a, string tag, int properties)
    {
        // A placed orb keeps the slot index plus one in its private second word. The stock
        // renderer ignores the upper half of the scale/range word, which can identify the owner.
        a.L(tag + "_glint_slot");
        a.I(35, properties, V0, 4); a.R(Zero, S1, T2, 16, 0); a.I(9, V0, V0, -1);
        a.I(11, V0, T0, OrbGlintSlots); a.Br(4, T0, Zero, tag + "_glint_lost"); a.I(13, T2, T2, OrbGlintStyle);
        OrbGlintAddress(a);
        a.I(35, V0, T1, 0x14); a.I(36, V0, T0, OrbGlintLifeOffset);
        a.Br(5, T2, T1, tag + "_glint_lost"); a.Nop();
        a.Br(4, T0, Zero, tag + "_glint_lost"); a.Nop();
        a.Part.Emit(UniversalMips.JrRa); a.Nop();
        a.L(tag + "_glint_lost");
        a.I(43, properties, Zero, 4); a.Part.Emit(UniversalMips.JrRa); a.I(9, Zero, V0, 0);

        a.L(tag + "_glint_position");
        a.I(35, S1, T0, 0x0C); a.I(35, S1, T1, 0x10); a.I(35, S1, T2, 0x14);
        a.I(43, V0, T0, 0); a.I(43, V0, T1, 4); a.I(9, T2, T2, Spyro2OrbLook.Centre);
        a.Part.Emit(UniversalMips.JrRa); a.I(43, V0, T2, 8);
    }

    private static void EmitOrbGlintIdle(Asm a, string tag, int properties, bool goldLandings)
    {
        a.L(tag + "_glint_idle");
        a.I(36, S1, T0, Spyro2OrbLook.StateOffset); a.I(9, Zero, T1, Spyro2OrbLook.Resting);
        a.Br(4, T0, T1, tag + "_glint_landing"); a.I(35, properties, T1, 4);
        // Use the orb's turn as the clock and stagger nearby orbs by row address.
        a.I(36, S1, T0, 0x46);
        a.Br(5, T1, Zero, tag + "_loop"); a.R(Zero, S1, T1, 3, 2);
        a.R(T0, T1, T1, 0, 0x26); a.I(12, T1, T1, (OrbGlintPeriod - 1) * OrbSpin);
        a.Br(5, T1, Zero, tag + "_loop"); a.Nop();
        a.Jal(AllocateOrbGlint); a.Nop();
        // The last two entries remain available for key and chest sparkles.
        a.I(11, V0, T0, OrbGlintSlots); a.Br(4, T0, Zero, tag + "_loop"); a.I(9, V0, T0, 1);
        a.I(43, properties, T0, 4);
        OrbGlintAddress(a);
        a.R(Zero, S1, T0, 16, 0); a.I(13, T0, T0, OrbGlintStyle); a.I(43, V0, T0, 0x14);
        a.La(T0, OrbGlintColour); a.I(43, V0, T0, 0x10);
        a.La(T0, OrbGlintMotion);
        a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: tag + "_glint_position"));
        a.I(43, V0, T0, OrbGlintLifeOffset);
        a.J(tag + "_loop"); a.Nop();

        // Landings emit their own four sparks at the orb's centre, independently of the glint.
        a.L(tag + "_glint_landing");
        a.I(35, Sp, V0, 0x24); a.I(15, Zero, T3, UniversalMips.Hi(ParticleSpawnGlobal));
        a.I(11, V0, T0, ObjectiveIdleLimit);
        a.Br(4, T0, Zero, tag + "_loop"); a.I(9, V0, V0, 1);
        a.I(35, T3, T1, 0x5824); a.I(35, T3, T2, 0x5738); a.I(9, T1, T1, 0x2000);
        a.Br(4, T1, T2, tag + "_loop"); a.I(9, Zero, A0, OrbGlintLandingSparks);
        a.I(35, T3, T0, UniversalMips.Lo(ParticleSpawnGlobal)); a.I(43, Sp, V0, 0x24);
        a.R(T0, Zero, V0, 0, 0x21);
        a.Br(4, V0, Zero, tag + "_loop"); a.I(9, Zero, A1, goldLandings ? 12 : SparkleParticle);
        if (goldLandings)
        {
            // The native star copies the moby's transform immediately. Raise its origin for this call
            // and restore the authored landing height before any further object processing.
            a.I(35, S1, T0, 0x14); a.La(A3, OrbLandingGold);
            a.I(43, Sp, T0, 0x38); a.I(9, T0, T0, Spyro2OrbLook.Centre); a.R(S1, Zero, A2, 0, 0x21);
            a.R(V0, Zero, Ra, 0, 9); a.I(43, S1, T0, 0x14);
            a.I(35, Sp, T0, 0x38); a.Nop(); a.I(43, S1, T0, 0x14);
        }
        else
        {
            a.I(35, S1, T0, 0x0C); a.I(35, S1, T1, 0x10); a.I(35, S1, T2, 0x14);
            a.I(43, Sp, T0, 0x30); a.I(43, Sp, T1, 0x34); a.I(9, T2, T2, Spyro2OrbLook.Centre); a.I(43, Sp, T2, 0x38);
            a.I(9, Sp, A2, 0x30); a.R(V0, Zero, Ra, 0, 9); a.I(9, Zero, A3, 0);
        }
        a.J(tag + "_loop"); a.Nop();
    }

    private static void OrbGlintAddress(Asm a)
    {
        // Each native slot is 24 bytes. V0 enters as an index and returns as a pointer.
        a.R(Zero, V0, T0, 1, 0); a.R(T0, V0, T0, 0, 0x21); a.R(Zero, T0, T0, 3, 0);
        a.La(V0, OrbGlintPool); a.R(T0, V0, V0, 0, 0x21);
    }
}
