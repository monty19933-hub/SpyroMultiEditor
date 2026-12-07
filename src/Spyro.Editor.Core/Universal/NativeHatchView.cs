using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

/// <summary>Routes the renderer to the current level's hatch view, if its object update submitted one this tick.</summary>
internal static class NativeHatchView
{
    internal const uint Cave = 0x8003B160, CaveEnd = 0x8003B1E8, Request = CaveEnd - 8;
    internal const uint CaptionGate = Cave + 0x50, CaptionRequest = Request - 4;
    internal const uint Frame = 0x8007572C, GameState = 0x800757D8, Render = 0x8001ED5C, DrawWorldAndHud = 0x80019698;
    private const uint CallSite = 0x8001227C, CaptionCallSite = 0x8001F008;
    private const string OriginalSha = "ac9b6e6e87b7253ced2119b83c05d99b70813850c213db596fa1e42e4441395e";
    private static readonly byte[] Router = BuildRouter();

    private static int Offset(uint address) => (int)(address - UniversalExeBindings.ExeBase);

    internal static bool TryInstall(byte[] exe)
    {
        if (exe.Length < Offset(CaveEnd)) return false;
        var call = exe.AsSpan(Offset(CallSite), 8);
        var caption = exe.AsSpan(Offset(CaptionCallSite), 8);
        var cave = exe.AsSpan(Offset(Cave), Router.Length);
        uint installed = UniversalMips.EncodeJ(3, Cave);
        uint captionInstalled = UniversalMips.EncodeJ(3, CaptionGate);
        uint word = BinaryPrimitives.ReadUInt32LittleEndian(call);
        uint captionWord = BinaryPrimitives.ReadUInt32LittleEndian(caption);
        if (BinaryPrimitives.ReadUInt32LittleEndian(call[4..]) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(caption[4..]) != 0) return false;
        if (word == installed) return captionWord == captionInstalled && cave.SequenceEqual(Router);
        if (word != UniversalMips.EncodeJ(3, Render) || captionWord != UniversalMips.EncodeJ(3, DrawWorldAndHud) ||
            Convert.ToHexStringLower(SHA256.HashData(cave)) != OriginalSha) return false;
        Router.CopyTo(cave);
        BinaryPrimitives.WriteUInt32LittleEndian(call, installed);
        BinaryPrimitives.WriteUInt32LittleEndian(caption, captionInstalled);
        return true;
    }

    internal static byte[] BuildRouter()
    {
        var c = new NativeCaveAssembler.Block("hatch render entry", false) { Address = Cave };
        c.La("t0", Request).Lw("t9", 0, "t0").LuiHi("t1", Frame);
        c.Sw("zero", -4, "t0").Beqz("t9", "DrawNormally").Sw("zero", 0, "t0");
        c.LoLoad(0x23, "t2", "t1", Frame).Lw("t3", 4, "t0").LoLoad(0x23, "t4", "t1", GameState);
        c.Bne("t2", "t3", "DrawNormally").Nop().Bnez("t4", "DrawNormally").Nop();
        c.Jr("t9").Nop();
        c.Label("DrawNormally").J(Render).Nop();
        if (c.Length > CaptionGate - Cave) throw new InvalidOperationException("The hatch render hook exceeds its executable range.");
        while (c.Length < CaptionGate - Cave) c.Nop();
        c.La("t0", CaptionRequest).Lw("t9", 0, "t0").Nop().Beqz("t9", "DrawHudNormally").Sw("zero", 0, "t0");
        c.Jr("t9").Nop();
        c.Label("DrawHudNormally").J(DrawWorldAndHud).Nop();
        if (c.Length > CaptionRequest - Cave) throw new InvalidOperationException("The hatch caption hook exceeds its executable range.");
        var labels = c.Labels.ToDictionary(p => p.Key, p => Cave + 4u * (uint)p.Value);
        byte[] bytes = new byte[CaveEnd - Cave];
        int i = 0;
        foreach (uint word in c.Encode(labels))
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i), word);
            i += 4;
        }
        return bytes;
    }
}
