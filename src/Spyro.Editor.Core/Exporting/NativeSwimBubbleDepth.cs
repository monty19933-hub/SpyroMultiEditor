using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Runs a swimming level's bubble renderer at the native particle pass, with the active scene's
/// packet buffer and depth buckets. Dry levels and other game states go straight to the original pass.</summary>
internal static class NativeSwimBubbleDepth
{
    // An unused memory-card library routine. The original executable and overlay callbacks do not enter it.
    internal const uint Stub = 0x80066A08, End = 0x80066AC8, Callback = End - 8, OwnerLevel = End - 4;
    internal const uint CurrentLevel = 0x8007596C, ParticleDraw = 0x800573C8;
    internal const uint DrawCursor = 0x800757B0, DrawEnd = 0x80075780, DepthBuckets = 0x80075820;
    internal const int PacketReserve = 0x400, DepthShift = 7, Buckets = 256;
    private const string SourceHash = "d0da08394747ef336a78da5046def48a9f5e889ba981999c8fd5be38d4682a3c";

    // Gate the call sites so the native particle routines and their import certificates stay byte-for-byte.
    internal static IReadOnlyList<uint> CallSites { get; } =
        [0x8001A454, 0x8001CA80, 0x8001D04C, 0x8001D198, 0x8001D4D0, 0x8001D5EC, 0x8001E158, 0x8001F020];

    internal static void PatchExe(byte[] exe)
    {
        uint stock = UniversalMips.EncodeJ(3, ParticleDraw), hooked = UniversalMips.EncodeJ(3, Stub);
        uint[] calls = CallSites.Select(at => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Offset(at)))).ToArray();
        var storage = exe.AsSpan(Offset(Stub), (int)(End - Stub));
        var program = Program();
        if (calls.All(word => word == hooked) && storage.SequenceEqual(program)) return;
        if (!calls.All(word => word == stock) || Convert.ToHexStringLower(SHA256.HashData(storage)) != SourceHash)
            throw new InvalidDataException("The USA executable's swimming bubble draw hook differs from its known layout.");

        program.CopyTo(storage);
        foreach (uint at in CallSites)
            BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Offset(at)), hooked);
    }

    internal static byte[] Program()
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("SwimmingBubbleDraw");
        c.Address = Stub;
        c.La("t0", NativeSwimming.GameState).Lw("t1", 0, "t0").La("t0", CurrentLevel);
        c.Bnez("t1", "stock").Lw("t1", 0, "t0");
        c.La("t0", Callback).Lw("t2", 0, "t0").Lw("t3", 4, "t0");
        c.Beqz("t2", "stock").Nop().Bne("t1", "t3", "stock").Nop();
        c.Addiu("sp", "sp", -24).Sw("ra", 20, "sp");
        c.Word(0x0140F809u).Nop(); // jalr t2
        c.Lw("ra", 20, "sp").Addiu("sp", "sp", 24);
        c.Label("stock").J(ParticleDraw).Nop();

        byte[] bytes = new byte[(int)(End - Stub)];
        uint[] words = c.Encode(c.Labels.ToDictionary(label => label.Key, label => Stub + 4 * (uint)label.Value));
        if (words.Length * 4 > Callback - Stub) throw new InvalidOperationException("The swimming bubble draw hook is too large.");
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), words[i]);
        return bytes;
    }

    private static int Offset(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
}
