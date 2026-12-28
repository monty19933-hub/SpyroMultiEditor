using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Seashell Shore begins under water, and on a new ground it must not (USA Rev 1, read from the code and played on the
/// original and on two new grounds, 2026-12-23). As a level begins, the executable asks for Seashell Shore's id (14, at
/// 0x8002C7A4) and puts Spyro into his swimming state (41): the original starts in a cave under the sea. On dry new ground he
/// stood on the grass swimming, Sparx in his bubble: the stick only turned him, and he moved only while the player held a
/// swimming button.
/// <para>Neither the executable's code nor the level's may change (<see cref="YearOfTheDragonWaits"/>: both are added up). But
/// Spyro's state is changed by one routine (0x8004BF1C), which leaves the swimming states to the level's own code, through a word
/// of its header. That word goes to a routine behind the level's code, which looks who asked: the level's beginning, in
/// the main area, gets Spyro on his feet (state 0, by the level's own case for standing, which its state 20 has);
/// everyone else gets the swimming he asked for.</para></summary>
public static class YearOfTheDragonDryStart
{
    /// <summary>The one level that begins under water (level index).</summary>
    public const int Level = 4;
    /// <summary>The header word that names the level's own code for a new state, that code, its table of cases (the first is state 20's)
    /// and its case for standing.</summary>
    internal const int Hook = 0x2C;
    internal const uint Enter = 0x80096BCC, Cases = 0x80075354, Standing = 0x80096C0C;
    internal const int StandingState = 20, FirstSwim = 40;
    /// <summary>Where the executable's level start goes on after asking for Spyro's state, and the word that names the sub-area.</summary>
    internal const uint LevelStart = 0x8002C7C4, SubArea = 0x8006C6A8;
    /// <summary>How far up the stack the state routine keeps who asked, as it calls the header's word.</summary>
    internal const int Asker = 0x74;
    /// <summary>"DRY1": the routine's first word.</summary>
    internal const uint Magic = 0x31595244;

    /// <summary>The routine to run at <paramref name="at"/>, before <paramref name="own"/> (what the header's word named). The state asked
    /// for is in a0, and in s5, which the state routine then keeps.</summary>
    internal static (uint[] Words, uint Entry) Routine(uint at, uint own)
    {
        var c = new NativeCaveAssembler().Code("DryStart");
        c.Word(Magic).Label("Entry").Lw("t0", Asker, "sp").La("t1", LevelStart).Bne("t0", "t1", "Own").LuiHi("t2", SubArea).LoLoad(0x23, "t2", "t2", SubArea).Addiu("t3", "a0", -FirstSwim);
        c.Bnez("t2", "Own").Sltiu("t3", "t3", 2).Beqz("t3", "Own").Nop().Move("s5", "zero").Li("a0", StandingState);
        c.Label("Own").J(own).Nop();
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (label, index) in c.Labels) labels[label] = at + 4 * (uint)index;
        return (c.Encode(labels), labels["Entry"]);
    }

    /// <summary>The level's code with a dry start (the same array when it has one already): the last of the routines its header's word
    /// goes through, so that the state routine calls it itself. Refuses code that is not <paramref name="release"/>'s.</summary>
    public static byte[] Apply(byte[] overlay, byte[] release)
    {
        for (int at = 0; at + 4 <= overlay.Length; at += 0x800) if (Word(overlay, at) == Magic) return overlay;
        const uint overlayBase = YearOfTheDragonForeignWriter.OverlayBase;
        int standing = (int)(Cases - overlayBase); // (before XorStart: stored as it is)
        if (overlay.Length < release.Length || release.Length < standing + 4 || Word(release, Hook) != Enter || Word(release, standing) != Standing || Word(overlay, standing) != Standing)
            throw new InvalidDataException("Seashell Shore's code differs from the release's where Spyro begins to swim, so it can't be given a dry start.");
        var (words, entry) = Routine(overlayBase + (uint)overlay.Length, Word(overlay, Hook));
        byte[] result = YearOfTheDragonWaits.Behind(overlay, words, "Seashell Shore");
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Hook), entry);
        return result;
    }

    private static uint Word(byte[] overlay, int at) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at));
}
