namespace Spyro.Editor.Core.Generation;

/// <summary>The random levels' gaps to the games' own closed on 2026-11-30 (measured with the insomniac study and the
/// view measure against the games' levels): views opened (rooms grown where the faces allow, the land between parts low
/// in cliff kinds too, more of the edge low to look out over), dragons deeper along the walk, more side branches each
/// with a reward, the games' own bridges, Spyro 2's start not crowded with gems, Moneybags on a flat spot, and trees and
/// rocks in bigger clumps.</summary>
internal static class LevelFeel
{
    /// <summary>The levels as the generator made them before 2026-11-30 (for the tests' pinned levels). Also off with
    /// <see cref="TrueSpyro.Off"/> and <see cref="TextureNature.RuleOff"/>, which pin levels made before.</summary>
    [ThreadStatic] internal static bool Off;

    /// <summary>Whether the 2026-11-30 rules apply (the environment's SPYRO_LEVEL_FEEL=0 turns them off for before
    /// pictures in the lab).</summary>
    internal static bool On => !Off && TrueSpyro.On && !EnvOff;

    private static readonly bool EnvOff = Environment.GetEnvironmentVariable("SPYRO_LEVEL_FEEL") == "0";
}
