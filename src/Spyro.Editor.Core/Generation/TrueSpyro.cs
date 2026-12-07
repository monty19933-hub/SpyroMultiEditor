namespace Spyro.Editor.Core.Generation;

/// <summary>What makes a random level read as one of the games' own (2026-11-28, measured against the games' levels from
/// Spyro's own camera): the land between its parts and at stretches of its edge low enough to see over
/// (<see cref="TerrainPlan.SeeOverAt"/>), Spyro starting at the first room's edge looking in across it, with the level's
/// centrepiece in view, and its trees and rocks standing in clumps at the floors' edges and corners.</summary>
internal static class TrueSpyro
{
    /// <summary>The levels as the generator made them before 2026-11-28 (for the tests' pinned levels). Also off with
    /// <see cref="TextureNature.RuleOff"/>, which pins levels made before 2026-11-24.</summary>
    [ThreadStatic] internal static bool Off;

    /// <summary>Whether the 2026-11-28 rules apply.</summary>
    internal static bool On => !Off && !TextureNature.RuleOff;
}
