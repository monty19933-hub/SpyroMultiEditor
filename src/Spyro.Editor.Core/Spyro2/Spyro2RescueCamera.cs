using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Spyro2;

internal static class Spyro2RescueCamera
{
    internal const uint FixedFlag = 0x80067FC9, FixedPose = 0x80068064, WorldAngle = 0x8001B4B8;
    internal const uint SparxMoby = 0x80067028;
    internal static readonly FixedDragonRescueCamera.Host Host = new(Spyro2FlyIn.Camera, FixedFlag, FixedPose, Spyro2ObjectiveExe.Spyro,
        Angle: WorldAngle, HorizontalLength: 0x8001BA20, Ray: 0x8003CE94, RayHit: 0x8006AB70,
        HatchPromptFlag: Spyro2HatchPrompt.ShotActive, ModelTable: Spyro2ObjectiveExe.ModelTable, SineTable: 0x80061BD8,
        SparxMoby: SparxMoby, CullCloseGameplaySpeaker: true, SpeechMode: 0x8006831C, PendingSpeech: 0x8006835C,
        Facing: SceneFacing.Spyro2);

    internal static byte[] Weights() => FixedDragonRescueCamera.Weights();

    internal static int CaptionX(byte[] exe, string caption)
    {
        // The DrawText glyph table stores the advance in the high byte's low nibble.
        const int glyphs = 0x536A4 + 0x800; // 0x800636A4 in the loaded executable
        int width = 0;
        foreach (char ch in caption)
            width += ch == ' ' ? 10 : (BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(glyphs + 2 * ch)) >> 8) & 15;
        return 256 - width / 2;
    }

    internal static void Emit(NativeCaveAssembler.Block code, NativeCaveAssembler.Block data, string? caption, int captionX, bool voiced,
        bool hatch = false, bool departureEffects = true, byte[]? counterArt = null, byte? localDeparture = null,
        bool actorSight = false, bool maskSparx = true)
    {
        // The sequel builds this null-terminated list before updating its active actors.
        var host = actorSight ? Host with { ActorList = 0x800685F0 } : Host;
        if (!maskSparx) host = host with { SparxMoby = 0 };
        FixedDragonRescueCamera.Emit(code, data, host, voiced, hatch);
        if (caption != null)
            DragonRescueCaption.Emit(code, data, caption, new(Spyro2FlyIn.DrawText, captionX, Colour: 2,
                Spyro2FlyIn.PrimitivePointer, Spyro2FlyIn.PrimitiveEnd, Spyro2FlyIn.LetterBytes,
                ExtraBytes: Spyro2FlyIn.LetterBytes, SeparateBuffers: true), voiced, departureEffects,
                rescueCounter: counterArt != null);
        if (voiced)
        {
            EmitVoice(code, data, cinematicControls: true, localDeparture);
            if (departureEffects)
                DragonRescueDeparture.Emit(code, data, new(Spyro2ObjectiveExe.ParticleGlobal, 0x80067150, FixedCameraFlash: true));
            if (counterArt != null)
                DragonRescueCounter.Emit(code, data, new(Spyro2FlyIn.DrawText, 2, 0x8001B390,
                    Spyro2FlyIn.PrimitivePointer, Spyro2FlyIn.PrimitiveEnd, SeparateBuffers: true), counterArt);
        }
    }

    internal static void EmitHatchlingName(NativeCaveAssembler.Block code, NativeCaveAssembler.Block data, int x)
    {
        DragonRescueCaption.EmitHatchling(code, data, new(Spyro2ObjectiveExe.DrawText, x, 2,
            Spyro2FlyIn.PrimitivePointer, Spyro2FlyIn.PrimitiveEnd, Spyro2FlyIn.LetterBytes,
            Spyro2FlyIn.LetterBytes + DragonRescueCaption.HatchBarPacketBytes, SeparateBuffers: true));
    }

    internal static void EmitVoice(NativeCaveAssembler.Block code, NativeCaveAssembler.Block data, bool cinematicControls, byte? localDeparture)
    {
        DragonRescueVoiceRuntime.Emit(code, data, new(0x80012C58, 0x8006831C, 0x80068348, 0x8006835C,
            Spyro2ObjectiveExe.ModelTable, Spyro2ObjectiveExe.Spyro, Pressed: 0x800683A4, Angle: WorldAngle,
            PlaySound: Spyro2ObjectiveExe.PlaySound, FrameTicks: Spyro2SinkDeath.Game.Frames, LocalDeparture: localDeparture),
            cinematicControls, conversationShots: cinematicControls,
            cullCloseGameplaySpeaker: cinematicControls && Host.CullCloseGameplaySpeaker);
        code.Label("PassVoiceState").Li("t1", DragonRescueVoiceRuntime.State - DragonRescueAppearance.State + 1);
        code.Bne("t0", "t1", "PassGone").La("t1", "RescueVoiceData");
        code.Lw("t1", 0, "t1").Nop().Bne("s0", "t1", "PassGone").Nop();
        code.Jal("RescueVoiceSkip").Move("a0", "s0").J("PassNext").Nop();
    }
}
