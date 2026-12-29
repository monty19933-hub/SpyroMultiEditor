using Block = Spyro.Editor.Core.Exporting.NativeCaveAssembler.Block;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Words a program of ours writes on the screen from Year of the Dragon's update (a level's per-frame function). The game builds a
/// picture's drawing list in one of the two halves of its drawing memory, starts the graphics chip on it and runs the update while it
/// draws: there the game's pointer still stands behind the list just started, while the words belong to the next picture. Letters written
/// at that place were built over two pictures later while the chip could still be reading them: whenever the view had meanwhile become
/// fuller, the chip followed a broken link and drew garbage all over the textures until the level was left, or the game stood still (seen
/// 2026-12-28 in a sub-area of Sunny Villa, "1 of 4 found" on the screen while Sheila fell; the title of the fly-in and the signs of the
/// dragonfly eggs were written the same way). Spyro 2's programs have memory of their own for it (<see cref="Spyro2.Spyro2FlyIn"/>).
/// <para>Here the letters go to the very top of the half the NEXT picture is built in, and the game is told that a half is that much
/// shorter, so nothing it draws comes there. The picture after that is built in the other half, and the one that uses this half again waits
/// for the chip first (the game's DrawSync at 0x8001E880). No level memory is needed. The size is put right at the next update: the second
/// half always starts that far behind the first (the swap 0x8001E684-0x8001E6E8; the pause's own sizes 0x8001DE0C and 0x8001E0A0).</para>
/// <para>Several programs of one level may write at once: each calls <c>TextFrame</c> before it calls the one that was there before it, so
/// that all sizes are put right before any is made smaller, and takes its place below the others'.</para></summary>
internal static class YearOfTheDragonScreenText
{
    /// <summary>The half in use (one of two drawing environments): a word that tells the two apart, whatever their size.</summary>
    internal const uint Environment = YearOfTheDragonOrbHud.DrawEnvironment;
    internal const uint FirstStart = YearOfTheDragonOrbHud.FirstEnvironment + YearOfTheDragonOrbHud.DrawingBuffer,
        SecondStart = YearOfTheDragonOrbHud.SecondEnvironment + YearOfTheDragonOrbHud.DrawingBuffer, Size = 0x8006C8BC;
    private const uint Cursor = YearOfTheDragonOrbHud.Cursor;
    /// <summary>What the game's text routine writes for a letter (spaces take nothing), and before the first one.</summary>
    internal const int LetterBytes = 20, HeadBytes = 12;

    /// <summary>The bytes to keep free for these texts, all on the screen at once.</summary>
    internal static int Bytes(params IEnumerable<string> texts) => (texts.Sum(t => HeadBytes + LetterBytes * t.Count(ch => ch != ' ')) + 255) & ~255;

    /// <summary>The routines <c>TextFrame</c> (once an update, before anything else; keeps all but t0-t4) and <c>Text</c> (called instead of
    /// the game's centred text routine: a0 text, a1 middle, a2 height, a3 colour) and their two words. Texts of an update that had no
    /// picture since the last one are left out: those of the last one are still waiting.</summary>
    internal static void Emit(Block c, int bytes)
    {
        c.Label("TextFrame").La("t0", "TextState").Lw("t1", 0, "t0").LuiHi("t2", Environment).LoLoad(0x23, "t2", "t2", Environment);
        c.Beqz("t1", "TextFrameOut").Sw("zero", 4, "t0").Beq("t1", "t2", "TextWaits").Nop();
        c.LuiHi("t3", SecondStart).LoLoad(0x23, "t3", "t3", SecondStart).LuiHi("t4", FirstStart).LoLoad(0x23, "t4", "t4", FirstStart);
        c.Nop().Subu("t3", "t3", "t4").LuiHi("t4", Size).LoLoad(0x2B, "t3", "t4", Size).Sw("zero", 0, "t0");
        c.Label("TextFrameOut").Jr("ra").Nop();
        c.Label("TextWaits").Li("t3", 1).Jr("ra").Sw("t3", 4, "t0");

        c.Label("Text").La("t0", "TextState").Lw("t1", 4, "t0").Li("t2", 1).Beq("t1", "t2", "TextNone").Nop().Bnez("t1", "TextPlace").Nop();
        c.LuiHi("t3", Environment).LoLoad(0x23, "t3", "t3", Environment).LuiHi("t4", FirstStart).LoLoad(0x23, "t4", "t4", FirstStart);
        c.LuiHi("t1", SecondStart).LoLoad(0x23, "t1", "t1", SecondStart).LuiHi("t6", Size).LoLoad(0x23, "t5", "t6", Size);
        c.Sw("t3", 0, "t0").Addiu("t5", "t5", -bytes).LoLoad(0x2B, "t5", "t6", Size).La("t2", YearOfTheDragonOrbHud.FirstEnvironment);
        c.Beq("t3", "t2", "TextTop").Nop().Move("t1", "t4");
        c.Label("TextTop").Addu("t1", "t1", "t5");
        c.Label("TextPlace").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").LuiHi("t3", Cursor).LoLoad(0x23, "t4", "t3", Cursor).LoLoad(0x2B, "t1", "t3", Cursor);
        c.Jal(YearOfTheDragonFlyIn.DrawCentred).Sw("t4", 24, "sp");
        c.LuiHi("t3", Cursor).LoLoad(0x23, "t1", "t3", Cursor).La("t0", "TextState").Lw("t4", 24, "sp").Sw("t1", 4, "t0");
        c.LoLoad(0x2B, "t4", "t3", Cursor).Lw("ra", 28, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);
        c.Label("TextNone").Jr("ra").Nop();
        // The environment the last text was written under (0: put right since), and where the next one of this update goes (0: none yet, 1: none now).
        c.Label("TextState").Word(0).Word(0);
    }
}
