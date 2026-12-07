using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Lets a wet level supply horizontal velocity before each of the native player's collision steps.</summary>
internal static class NativeSwimSurfaceMotion
{
    // Tail of the unreferenced library space used by the draw-buffer guard. The two code ranges are disjoint.
    internal const uint Stub = NativeDrawBufferGuard.CaveEnd, End = 0x80069608, Callback = End - 4;
    internal const uint AddVelocity = 0x80017758;
    internal const uint CallSite = 0x80047AF0;
    private const string SourceHash = "e563ee1e8b396bccde25608ac362a8a0ec41939d91fe1c0cd97e9cda3c0ddf8f";

    internal static void PatchExe(byte[] exe)
    {
        const int T0 = 8, T1 = 9, T2 = 10;
        uint[] stub =
        [
            UniversalMips.EncodeI(15, 0, T2, UniversalMips.Hi(NativeSwimming.GameState)),
            UniversalMips.EncodeI(35, T2, T2, UniversalMips.Lo(NativeSwimming.GameState)),
            UniversalMips.EncodeI(15, 0, T0, UniversalMips.Hi(Callback)),
            UniversalMips.EncodeI(5, T2, 0, 6),
            UniversalMips.EncodeI(35, T0, T1, UniversalMips.Lo(Callback)),
            0,
            UniversalMips.EncodeI(4, T1, 0, 3),
            0,
            (uint)(T1 << 21) | 8, // jr t1 preserves the original caller's return address
            0,
            UniversalMips.EncodeJ(2, AddVelocity),
            0,
        ];
        Span<byte> expected = stackalloc byte[(int)(End - Stub)];
        expected.Clear();
        for (int i = 0; i < stub.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(expected[(4 * i)..], stub[i]);

        var storage = exe.AsSpan(Offset(Stub), expected.Length);
        var call = exe.AsSpan(Offset(CallSite), 4);
        uint actual = BinaryPrimitives.ReadUInt32LittleEndian(call);
        uint installed = UniversalMips.EncodeJ(3, Stub);
        bool validDelay = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Offset(CallSite + 4))) == 0x2486FFF4u;
        if (validDelay && actual == installed && storage.SequenceEqual(expected)) return;
        if (!validDelay || actual != UniversalMips.EncodeJ(3, AddVelocity) || Convert.ToHexStringLower(SHA256.HashData(storage)) != SourceHash)
            throw new InvalidDataException("The USA executable's surface swimming movement hook differs from its known layout.");

        expected.CopyTo(storage);
        BinaryPrimitives.WriteUInt32LittleEndian(call, installed);
    }

    private static int Offset(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
}
