using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The loader reserves room after the object work area to copy the original title-screen demo.
/// In normal play, a crowded level can keep its hatch camera there. A demo overwrites the camera's
/// entry table with the recording, so the overlay never calls into the camera while it plays.</summary>
internal static class Spyro2DemoHatchCamera
{
    internal const uint Signature = 0x48435448; // HTCH
    private const uint Uncached = 0x20000000, DemoMode = 0x80067024, ObjectWork = 0x80067174;
    private const int Start = 0, Resume = 1, Tick = 2, Interrupt = 3, HeaderWords = 5;

    internal static uint Address(byte[] entry, string level, int overlayBytes, int workAt)
    {
        var parts = Spyro2LevelData.Subfile(entry, level);
        return checked(Spyro2Memory.OverlayAddress + (uint)(overlayBytes + workAt
            + Spyro2Memory.Kept(entry.AsSpan(parts[1].Offset, parts[1].Size))
            + Spyro2Memory.Kept(entry.AsSpan(parts[2].Offset, parts[2].Size))));
    }

    internal static byte[]? Attach(byte[] entry, string level, Spyro2LogicFile logic, uint address, int nameX)
    {
        int at = logic.FixupsAt + Spyro2Memory.WorkAfterFixups;
        if (logic.DemoBytes <= 4 || logic.UsedBytes > at) return null;
        var (logicAt, size) = Spyro2LevelData.Subfile(entry, level)[3];
        if (logicAt + size != entry.Length) return null;
        byte[] payload = Build(address, nameX);
        if (payload.Length > logic.DemoBytes) return null;
        int used = at + payload.Length;
        int kept = Math.Max(size, (used + Spyro2LogicFile.Sector - 1) & ~(Spyro2LogicFile.Sector - 1));
        byte[] output = new byte[logicAt + kept];
        entry.CopyTo(output, 0);
        payload.CopyTo(output, logicAt + at);
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(0x1C), kept);
        return output;
    }

    internal static bool IsAttached(byte[] entry, string level)
    {
        var (at, size) = Spyro2LevelData.Subfile(entry, level)[3];
        var logic = Spyro2LogicFile.Parse(entry.AsSpan(at, size).ToArray(), level);
        int viewAt = logic.FixupsAt + Spyro2Memory.WorkAfterFixups;
        return viewAt <= size - 4 && BinaryPrimitives.ReadUInt32LittleEndian(entry.AsSpan(at + viewAt)) == Signature;
    }

    internal static byte[] Build(uint address, int nameX)
    {
        // The stream is read with the level data. Fetch its instructions through uncached RAM.
        uint start = address | Uncached;
        var asm = new NativeCaveAssembler();
        var camera = asm.Code("DemoHatchCamera");
        var data = asm.Data("DemoHatchCameraStorage");
        FixedDragonRescueCamera.Emit(camera, data, Spyro2RescueCamera.Host, hatch: true);
        FixedDragonRescueCamera.EmitHatchInterruption(camera, "RescueCameraTick");
        camera.Label("DrawDemoHatch").Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal("RescueCameraTick").Nop();
        camera.La("t0", "RescueCameraData").Lw("a0", 0, "t0").Nop().Beqz("a0", "DrawDemoHatchDone").Nop();
        camera.Jal("HatchCaption").Nop();
        camera.Label("DrawDemoHatchDone").Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
        Spyro2RescueCamera.EmitHatchlingName(camera, data, nameX);

        camera.Address = start + 4 * HeaderWords;
        // The native text renderer uses the pointer's high byte when it forms the GPU packet length.
        data.Address = address + (uint)(4 * HeaderWords + camera.Length);
        var bridge = asm.Code("DemoHatchNativeCalls");
        bridge.Address = (data.Address + (uint)data.Length) | Uncached;
        Dictionary<uint, uint> targets = [];
        for (int i = 0; i < camera.Items.Count; i++)
        {
            var item = camera.Items[i];
            if (item.Fix != NativeCaveAssembler.Fix.Jump || item.Label != null) continue;
            // An immediate jump is limited to its own address segment. Tail-call the native
            // routine in cached RAM with the original return address and arguments.
            if (!targets.TryGetValue(item.Absolute, out uint call))
            {
                targets[item.Absolute] = call = bridge.Address + (uint)bridge.Length;
                bridge.La("at", item.Absolute).Jr("at").Nop();
            }
            camera.Items[i] = item with { Absolute = call };
        }
        Dictionary<string, uint> labels = [];
        foreach (var block in asm.Blocks)
            foreach (var (label, index) in block.Labels)
                labels.Add(label, block.Address + (uint)(4 * index));
        byte[] payload = new byte[HeaderWords * 4 + camera.Length + data.Length + bridge.Length];
        uint[] header = [Signature, labels["HatchCameraStart"], labels["HatchCameraResume"],
            labels["DrawDemoHatch"], labels["HatchCameraInterrupt"]];
        int at = 0;
        foreach (uint word in header.Concat(asm.Blocks.SelectMany(b => b.Encode(labels))))
        {
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(at), word);
            at += 4;
        }
        return payload;
    }

    internal static void EmitOverlayHooks(NativeCaveAssembler.Block c, uint address, string? rescueTick)
    {
        c.Label("PassStartHatchCamera").Move("a0", "s0").Jal("CallDemoHatch").Li("a1", Start).J("PassNext").Nop();
        c.Label("PassHatchAfterDialogue").Move("a0", "s0").Jal("CallDemoHatch").Li("a1", Resume).J("PassHatch").Nop();
        c.Label("PassNativeScene").Li("t1", Spyro2ObjectiveExe.DialogueState).Bne("t0", "t1", "PassAbandon").Nop();
        c.Label("PassNativeDialogue");
        if (rescueTick != null) c.Jal(rescueTick).Move("a0", "zero");
        c.Li("a0", 1).Jal("CallDemoHatch").Li("a1", Interrupt).J("PassReturn").Nop();

        c.Label("PassTickDemoHatch");
        if (rescueTick != null)
        {
            c.Sw("ra", 20, "sp").Jal(rescueTick).Sw("a0", 24, "sp");
            c.Lw("a0", 24, "sp").Lw("ra", 20, "sp");
        }
        c.Beqz("a0", "CallDemoHatch").Li("a1", Interrupt).J("CallDemoHatch").Li("a1", Tick);

        c.Label("CallDemoHatch").LuiHi("t6", DemoMode).LoLoad(0x23, "t7", "t6", DemoMode);
        c.LoLoad(0x23, "t8", "t6", ObjectWork).Bnez("t7", "SkipDemoHatch").Addiu("t8", "t8", Spyro2Memory.WorkAfterFixups);
        c.La("t6", address).Bne("t8", "t6", "SkipDemoHatch").Nop().Lw("t9", 0, "t8");
        c.Lui("t6", (int)(Signature >> 16)).Ori("t6", "t6", (int)(Signature & 0xFFFF));
        c.Bne("t9", "t6", "SkipDemoHatch").Sll("t7", "a1", 2).Addu("t8", "t8", "t7");
        c.Lw("t9", 4, "t8").Nop().Jr("t9").Nop();
        c.Label("SkipDemoHatch").Jr("ra").Nop();
    }
}
