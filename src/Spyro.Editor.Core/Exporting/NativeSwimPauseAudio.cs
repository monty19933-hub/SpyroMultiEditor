using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Keeps the active swim voices on the SPU while Pause or Inventory opens, then releases
/// them in the native mixer. The game still stops the level's other effects.</summary>
internal static class NativeSwimPauseAudio
{
    // Unused GPU library draw-environment builder. No executable or overlay calls it.
    internal const uint Stub = 0x800606C8, End = 0x800608E0;
    internal const uint Preserve = Stub, Update = Stub + 8, VoiceOwner = End - 12;
    internal const uint PauseStopCall = 0x8002C434, InventoryStopCall = 0x8002C728, MixerCall = 0x80033874;
    internal const uint StopEffectsExcept = 0x80056B28, MixVoices = 0x8005637C;
    internal const uint PendingKeyOn = 0x80076238, PendingKeyOff = PendingKeyOn + 4;
    internal const uint EffectsGain = 0x8007622C, SpuRegisters = 0x80073554;
    private const int PauseState = 2;
    private const uint StopDelay = 0x00002021; // move a0, zero
    private const string SourceHash = "b024bc88a39a2f22ef05d852973fad1cca5e690c259abbec0faa819698ac7ee7";

    internal static void PatchExe(byte[] exe)
    {
        var pause = exe.AsSpan(Offset(PauseStopCall), 8);
        var inventory = exe.AsSpan(Offset(InventoryStopCall), 8);
        var mixer = exe.AsSpan(Offset(MixerCall), 8);
        var storage = exe.AsSpan(Offset(Stub), (int)(End - Stub));
        uint pauseWord = BinaryPrimitives.ReadUInt32LittleEndian(pause);
        uint inventoryWord = BinaryPrimitives.ReadUInt32LittleEndian(inventory);
        uint mixerWord = BinaryPrimitives.ReadUInt32LittleEndian(mixer);
        uint stopHook = UniversalMips.EncodeJ(3, Preserve), mixerHook = UniversalMips.EncodeJ(3, Update);
        uint stockStop = UniversalMips.EncodeJ(3, StopEffectsExcept), stockMixer = UniversalMips.EncodeJ(3, MixVoices);
        byte[] program = Program();
        if (BinaryPrimitives.ReadUInt32LittleEndian(pause[4..]) != StopDelay ||
            BinaryPrimitives.ReadUInt32LittleEndian(inventory[4..]) != StopDelay ||
            BinaryPrimitives.ReadUInt32LittleEndian(mixer[4..]) != 0)
            throw new InvalidDataException("The USA executable's menu or sound mixer delay slot differs from its known layout.");
        if (pauseWord == stopHook && inventoryWord == stopHook && mixerWord == mixerHook && storage.SequenceEqual(program)) return;
        if (pauseWord != stockStop || inventoryWord != stockStop || mixerWord != stockMixer ||
            Convert.ToHexStringLower(SHA256.HashData(storage)) != SourceHash)
            throw new InvalidDataException("The USA executable's swimming pause audio hook differs from its known layout.");

        program.CopyTo(storage);
        BinaryPrimitives.WriteUInt32LittleEndian(pause, stopHook);
        BinaryPrimitives.WriteUInt32LittleEndian(inventory, stopHook);
        BinaryPrimitives.WriteUInt32LittleEndian(mixer, mixerHook);
    }

    internal static byte[] Program()
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("SwimmingPauseAudio");
        c.Address = Stub;
        c.B("scan").Li("t8", 1);
        c.LuiHi("t0", NativeSwimming.GameState).LoLoad(0x23, "t1", "t0", NativeSwimming.GameState).Nop();
        c.Addiu("t1", "t1", -PauseState).Sltiu("t1", "t1", 2); // Pause (2) or Inventory (3)
        c.Beqz("t1", "stock_mix").Move("t8", "zero");

        c.Label("scan").Move("t9", "ra").La("t0", NativeSwimming.SoundVoices).Move("t1", "zero");
        c.La("t2", VoiceOwner).Li("t3", NativeSwimming.ActiveSwimVoiceMode).Li("t6", 1);
        // A newly queued attack is still silent. Let the pause command discard it along with
        // voices already scheduled to stop so an old hardware slot cannot leak into the pause.
        c.La("v0", PendingKeyOn).Lw("v1", 0, "v0");
        c.Lw("t7", (int)(PendingKeyOff - PendingKeyOn), "v0").Nop().Or("t7", "t7", "v1");

        c.Label("voice").Lw("t4", 0, "t0").Lhu("t5", 14, "t0");
        c.Subu("t4", "t4", "t2").Andi("t5", "t5", NativeSwimming.SwimVoiceModeMask);
        c.Bne("t5", "t3", "next").Sltiu("t5", "t4", NativeSwimming.FadingVoiceDelta + 1);
        c.Beqz("t5", "next").Andi("t5", "t4", 3);
        c.Bnez("t5", "next").Nop();
        c.Beqz("t8", "fade").Srlv("v0", "t7", "t1");

        // Preserve a slot at its current pitch and phase in the native group stop. Give it the
        // same release tag the level controller recognizes if the player unpauses mid-fade.
        c.Andi("v0", "v0", 1).Bnez("v0", "next").Addiu("v1", "t2", NativeSwimming.FadingVoiceDelta);
        c.Or("a0", "a0", "t6").Lhu("v0", 4, "t0").B("lower").Sw("v1", 0, "t0");

        c.Label("fade").Li("v1", NativeSwimming.FadingVoiceDelta);
        c.Bne("t4", "v1", "next").Lhu("v0", 4, "t0").Nop();
        c.Beqz("v0", "stop").Nop();
        c.Label("lower").Nop().Addiu("v0", "v0", -NativeSwimming.SwimReleaseStep);
        c.Slti("v1", "v0", 0).Beqz("v1", "levels").Nop().Move("v0", "zero");
        c.Label("levels").Sh("v0", 4, "t0").Beqz("t8", "next").Sh("v0", 6, "t0");

        // The menu animation can delay the next mixer update. Send the first step now,
        // using the mixer's effects gain and the SPU library's stereo volume registers.
        c.LuiHi("t4", SpuRegisters).LoLoad(0x23, "t4", "t4", SpuRegisters).Sll("t5", "t1", 4);
        c.Beqz("t4", "next").LuiHi("v1", EffectsGain);
        c.LoLoad(0x23, "v1", "v1", EffectsGain).Addu("t5", "t5", "t4");
        c.Mult("v0", "v1").Mflo("v0").Sra("v0", "v0", 12);
        c.Sh("v0", 0, "t5").B("next").Sh("v0", 2, "t5");

        // The stock StopSound leaf only clobbers the argument, result and assembler registers.
        c.Label("stop").Move("a0", "t1").Jal(NativeSwimming.StopSound).Li("a1", 4);
        c.Label("next").Addiu("t0", "t0", NativeSwimming.SoundVoiceBytes).Addiu("t1", "t1", 1);
        c.Sltiu("v0", "t1", NativeSwimming.SoundVoiceCount).Bnez("v0", "voice").Sll("t6", "t6", 1);
        c.Beqz("t8", "stock_mix").Move("ra", "t9").J(StopEffectsExcept).Nop();
        c.Label("stock_mix").J(MixVoices).Nop();

        byte[] bytes = new byte[(int)(End - Stub)];
        uint[] words = c.Encode(c.Labels.ToDictionary(label => label.Key, label => Stub + 4 * (uint)label.Value));
        if (words.Length * 4 > VoiceOwner - Stub) throw new InvalidOperationException("The swimming pause audio hook is too large.");
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), words[i]);
        return bytes;
    }

    private static int Offset(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
}
