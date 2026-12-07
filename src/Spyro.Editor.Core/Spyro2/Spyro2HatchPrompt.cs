using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Keeps the story prompt out of the hatch shot while the speaker and its interaction update as usual.</summary>
internal static class Spyro2HatchPrompt
{
    internal const uint DrawMoby = 0x80043944, NextMoby = 0x80043920;
    internal const uint ClearVisibility = 0xA3E0004D, ReadBounds = 0x30850300;
    internal const uint ShotActive = Spyro2ObjectiveExe.GamePercentFunction + 4;
    internal const int LetterClass = 0x137;

    internal static void Emit(NativeCaveAssembler.Block code)
    {
        // The renderer uses ra as the Moby cursor. The hook's delay slot clears visibility as the native loop does.
        code.Label("THatchPrompt").Lhu("v0", 0x36, "ra").Li("at", LetterClass);
        code.Bne("v0", "at", "TDrawPrompt").LuiHi("at", ShotActive);
        code.LoLoad(0x23, "v0", "at", ShotActive).LuiHi("at", Spyro2RescueCamera.FixedFlag);
        code.Beqz("v0", "TDrawPrompt").LoLoad(0x24, "a1", "at", Spyro2RescueCamera.FixedFlag);
        code.Li("at", 1).Bne("a1", "at", "TDrawPrompt").LuiHi("at", Spyro2ObjectiveExe.GameState);
        code.LoLoad(0x23, "v0", "at", Spyro2ObjectiveExe.GameState).Nop();
        code.Beqz("v0", "TSkipPrompt").Nop();
        code.Label("TDrawPrompt").J(DrawMoby + 8).Word(ReadBounds);
        code.Label("TSkipPrompt").J(NextMoby).Nop();
    }
}
