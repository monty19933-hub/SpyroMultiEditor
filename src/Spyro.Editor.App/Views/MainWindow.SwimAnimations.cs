using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Spyro 2's swims on Spyro's own body in the levels that swim (<see cref="NativeSwimAnimations"/>): made at Create BIN
/// from the Spyro 2 disc chosen on the Spyro 2 tab (without it he swims with his own moves, as before). Nothing to choose.</summary>
public sealed partial class MainWindow
{
    /// <summary>Create BIN's scope for Spyro 2's swims: the project's Spyro 2 disc, when one is chosen.</summary>
    private NativeSwimAnimations.Scope UseProjectSwimAnimations() => NativeSwimAnimations.Use(Spyro2DiscLocator.Find(_workspace));

    /// <summary>What Create BIN says about Spyro 2's swims: the swimming levels without room for them (nothing otherwise).</summary>
    private static string SwimAnimationsExportNote() =>
        NativeSwimAnimations.Enabled ? NativeSwimAnimations.NoRoomNote(NativeSwimAnimations.CurrentLevelsWithout) + NativeSwimAnimations.SoundExportNote() : "";

    /// <summary>The bytes Random Game keeps free in a level that swims for Spyro 2's swims (none without a Spyro 2 disc).</summary>
    private long RandomGameSwimAnimationRoom() => string.IsNullOrEmpty(Spyro2DiscLocator.Find(_workspace)) ? 0 : NativeSwimAnimations.RoomNeeded;
}
