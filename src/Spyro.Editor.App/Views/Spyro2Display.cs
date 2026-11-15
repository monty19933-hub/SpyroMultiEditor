using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>A Spyro 2 level as the panel shows it, from the Core reader. Until the reader can build a level's scene,
/// opening one says so plainly.</summary>
internal static class Spyro2Display
{
    public static Spyro2LevelShown Load(Spyro2Disc disc, Spyro2Level level, string pictureFolder, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _ = Spyro2Levels.ReadEntry(disc, level);
        throw new InvalidDataException("showing Spyro 2's levels comes in the next part of this build (the level list is read from your disc).");
    }
}
