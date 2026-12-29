using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

internal static class DragonRescueCaption
{
    internal const int StorageBytes = 32, Vertical = 204, HatchBarPacketBytes = 2 * 24;
    private const int NativeNames = 0x5FE94, NativePrefix = 0x65DAC;
    private sealed record Caption(string? Text);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Caption> Captions = new();

    internal static string? ForSource(UniversalSourceLibrary? source) =>
        source is null ? null : Captions.GetValue(source, library => new(Read(library))).Text;

    private static string? Read(UniversalSourceLibrary library)
    {
        try
        {
            var level = library.Get("artisans").Level;
            // Cutscene zero is the same Artisans stream used for the crossover rescue model.
            var scene = DragonRescueCameraLocator.Locate(library.ImagePath, level).Values.FirstOrDefault(data => data.CutsceneIndex == 0);
            if (scene is null) return null;
            byte[] exe = library.Disc.Exe;
            int row = NativeNames + 4 * scene.DragonNameIndex;
            if (exe.Length <= NativePrefix || row < 0 || row + 4 > exe.Length) return null;
            long at = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(row))
                - (long)BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(0x18)) + 0x800;
            if (at < 0 || at >= exe.Length) return null;
            string? prefix = ReadText(exe.AsSpan(NativePrefix));
            string? name = ReadText(exe.AsSpan((int)at));
            return prefix is not null && name is not null && prefix.Length + name.Length + 1 < StorageBytes
                ? prefix + " " + name : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException)
        {
            return null;
        }
    }

    internal static string? ReadText(ReadOnlySpan<byte> bytes)
    {
        var window = bytes[..Math.Min(StorageBytes, bytes.Length)];
        int length = window.IndexOf((byte)0);
        if (length <= 0) return null;
        foreach (byte ch in window[..length])
            if (ch != (byte)' ' && (ch < (byte)'A' || ch > (byte)'Z')) return null;
        return Encoding.ASCII.GetString(window[..length]);
    }

    /// <summary><c>PrimitiveEnd</c>: a word that differs between the two halves of the drawing memory (where the half ends, or with
    /// <c>SeparateBuffers</c> also which one it is).</summary>
    internal readonly record struct Host(uint Draw, int X, int Colour, uint PrimitivePointer, uint PrimitiveEnd,
        int LetterBytes, int ExtraBytes, bool SeparateBuffers);

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, string title, Host host,
        bool voiced = false, bool departureEffects = false, uint departureEntry = 0, bool rescueCounter = false)
    {
        int letters = title.Count(ch => ch != ' ');
        int packetBytes = host.LetterBytes * letters + host.ExtraBytes;
        const int first = DragonRescueAppearance.State + DragonRescueAppearance.AppearAt - 1;
        const int length = DragonRescueAppearance.FinishAt - DragonRescueAppearance.AppearAt + 1;

        // A rescue can have a name even when the host camera already owns the view.
        c.Label("RescueSceneStart").La("t0", "RescueCaptionState");
        if (rescueCounter) c.La("t1", "RescueCounterState").Sw("zero", 0, "t1");
        if (voiced)
        {
            c.Sw("a0", 0, "t0").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
            c.Jal("RescueCameraStart").Sw("a0", 20, "sp");
            c.Lw("a0", 20, "sp").Lw("ra", 16, "sp").J("RescueVoiceStart").Addiu("sp", "sp", 24);
        }
        else
            c.J("RescueCameraStart").Sw("a0", 0, "t0");
        c.Label("RescueSceneTick").Addiu("sp", "sp", -40).Sw("ra", 32, "sp");
        if (voiced)
        {
            c.Jal("RescueVoiceTick").Sw("a0", 24, "sp");
            if (departureEntry != 0) c.Jal(departureEntry).Nop();
            else if (departureEffects) c.Jal("RescueDepartureDraw").Nop();
            if (rescueCounter) c.Jal("RescueCounterDraw").Nop();
            c.Lw("a0", 24, "sp").Nop();
        }
        c.Jal("RescueCameraTick").Sw("a0", 24, "sp");
        c.La("t1", "RescueCaptionState").Lw("t0", 24, "sp").Lw("t2", 0, "t1");
        c.Beqz("t0", "RescueCaptionClose").Nop().Beqz("t2", "RescueCaptionOut").Nop();
        c.Lbu("t3", 0x48, "t2").Nop().Addiu("t3", "t3", -first).Sltiu("t3", "t3", length);
        if (voiced)
        {
            c.Bnez("t3", "RescueCaptionDraw").Lbu("t3", 0x48, "t2").Li("t4", DragonRescueVoiceRuntime.State);
            c.Bne("t3", "t4", "RescueCaptionClose").LuiHi("t3", "RescueVoiceData", DragonRescueVoiceRuntime.SceneTick);
            c.LoLoad(0x23, "t4", "t3", "RescueVoiceData", DragonRescueVoiceRuntime.SceneTick).Nop();
            c.Sltiu("t4", "t4", DragonRescueDialogue.VoiceStartTick).Beqz("t4", "RescueCaptionOut").Nop();
            c.Label("RescueCaptionDraw");
        }
        else
            c.Beqz("t3", "RescueCaptionClose").Nop();

        EmitDraw(c, host, "RescueCaption", Vertical, packetBytes);
        c.B("RescueCaptionOut").Nop();
        c.Label("RescueCaptionClose").Sw("zero", 0, "t1");
        c.Label("RescueCaptionOut").Lw("ra", 32, "sp").Nop().Jr("ra").Addiu("sp", "sp", 40);

        EmitStorage(d, title, host, "RescueCaption");
    }

    // The hatch pass has already validated the placed egg and the host's game state.
    internal static void EmitHatchling(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, Host host)
    {
        const string label = "HatchCaption";
        string title = EggHatchAppearance.HatchlingName;
        c.Label(label).Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("a0", 24, "sp").La("t1", label + "State");
        EmitDraw(c, host, label, HatchCamera.Spyro2NameY, title.Length * host.LetterBytes + host.ExtraBytes, hatch: true);
        c.Label(label + "Out").Lw("ra", 32, "sp").Nop().Jr("ra").Addiu("sp", "sp", 40);
        EmitStorage(d, title, host, label);
    }

    private static void EmitStorage(NativeCaveAssembler.Block d, string title, Host host, string label)
    {
        d.Label(label + "State").Bytes(new byte[host.SeparateBuffers ? 12 : 4]);
        d.Label(label + "Text").Bytes(Encoding.ASCII.GetBytes(title + "\0"));
        if (host.SeparateBuffers)
        {
            int packetBytes = host.LetterBytes * title.Count(ch => ch != ' ') + host.ExtraBytes;
            d.Label(label + "Packets0").Bytes(new byte[packetBytes]);
            d.Label(label + "Packets1").Bytes(new byte[packetBytes]);
        }
    }

    private static void EmitDraw(NativeCaveAssembler.Block c, Host host, string label, int y, int packetBytes, bool hatch = false)
    {
        c.LuiHi("t0", host.PrimitivePointer);
        string endBase = "t0";
        if ((host.PrimitiveEnd + 0x8000) >> 16 != (host.PrimitivePointer + 0x8000) >> 16)
        {
            endBase = "t2";
            c.LuiHi(endBase, host.PrimitiveEnd);
        }
        c.LoLoad(0x23, "t2", endBase, host.PrimitiveEnd).LoLoad(0x23, "t3", "t0", host.PrimitivePointer);
        c.Beqz("t2", label + "Out").Nop().Beqz("t3", label + "Out").Nop();
        if (host.SeparateBuffers)
        {
            // The update sees the arena used by the last frame. Keep both caption lists outside it
            // so the GPU can finish reading one while the CPU builds the next frame.
            c.Lw("t4", 8, "t1").Nop().Beq("t2", "t4", label + "Out").Nop().Sw("t2", 8, "t1");
            c.Lw("t4", 4, "t1").Nop().Bnez("t4", label + "Buffer").Nop();
            c.Sw("t2", 4, "t1").Move("t4", "t2");
            c.Label(label + "Buffer").La("t5", label + "Packets0").Beq("t2", "t4", label + "Use").Nop();
            c.La("t5", label + "Packets1");
            c.Label(label + "Use").LoLoad(0x2B, "t5", "t0", host.PrimitivePointer).Sw("t3", 20, "sp");
        }
        else
        {
            // Year of the Dragon's level frame hook draws into the current frame, as its fly-in does.
            c.Subu("t2", "t2", "t3").Slti("t2", "t2", packetBytes).Bnez("t2", label + "Out").Nop();
        }
        if (hatch) EmitSpyro2HatchBars(c);
        c.La("a0", label + "Text").Li("a1", host.X).Li("a2", y).Li("a3", host.Colour);
        c.Jal(host.Draw).Sw("zero", 16, "sp");
        if (host.SeparateBuffers)
            c.Lw("t3", 20, "sp").LuiHi("t0", host.PrimitivePointer).LoLoad(0x2B, "t3", "t0", host.PrimitivePointer);
    }

    private static void EmitSpyro2HatchBars(NativeCaveAssembler.Block c)
    {
        // The host routine subtracts one from the height when its scene flag is off, then
        // queues two 24-byte polygons. Our caption buffers have room for both.
        const uint bars = 0x8006701C, enabled = 0x80067100, drawBars = 0x8004D604;
        c.La("t0", bars).Lw("t1", 0, "t0").Lw("t2", (int)(enabled - bars), "t0");
        c.Lw("t4", 24, "sp").Bnez("t2", "HatchCaptionTextOnly").Sw("t1", 28, "sp");
        if (EggHatchAppearance.UsesLongClock)
        {
            EggHatchAppearance.ReadLongClock(c, "t4", "t3", "t5", "HatchCaptionTextOnly");
            c.Lbu("t4", 0x3C, "t4").Nop();
        }
        else
            c.Lbu("t3", 0x48, "t4").Lbu("t4", 0x3C, "t4").Addiu("t3", "t3", -EggHatchAppearance.State);
        c.Beqz("t4", "HatchCaptionBarAge").Nop().Addiu("t3", "t3", EggHatchAppearance.AppearAt);
        c.Label("HatchCaptionBarAge").Sltiu("t2", "t3", EggHatchAppearance.FinishAt)
            .Beqz("t2", "HatchCaptionTextOnly").Nop();
        HatchCamera.EmitBarHeight(c, EggHatchAppearance.FinishAt, "HatchCaptionBar");
        // A native conversation can leave closing bars. Fill only when the hatch needs a
        // thicker frame and preserve the remaining height for the host's next draw.
        c.Lw("t1", 28, "sp").Addiu("t3", "t3", 1).Sltu("t2", "t1", "t3");
        c.Beqz("t2", "HatchCaptionTextOnly").Nop();
        c.Jal(drawBars).Sw("t3", 0, "t0");
        c.Lw("t1", 28, "sp").LuiHi("t0", bars).LoLoad(0x2B, "t1", "t0", bars);
        c.Label("HatchCaptionTextOnly");
    }

}
