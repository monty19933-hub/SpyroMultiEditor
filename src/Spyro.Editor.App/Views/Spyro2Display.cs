using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>A Spyro 2 level as the panel shows it, from the Core reader (<see cref="Spyro2Scene"/>): its ground with its
/// pictures, its objects named and sorted by kind, its sky colour and a line about it.</summary>
internal static class Spyro2Display
{
    public static Spyro2LevelShown Load(Spyro2Disc disc, Spyro2Level level, string pictureFolder, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var data = Spyro2LevelData.Read(disc, level);
        token.ThrowIfCancellationRequested();
        var result = Spyro2Scene.BuildAsync(data, pictureFolder, token).GetAwaiter().GetResult();
        var objects = result.Objects.Select(o => new Spyro2ObjectRow(o.Object.Index, o.Object.Class, o.Label, Kind(o.Class.Category), o.Object.Position, o.Object.Heading, o.Object.Gems,
            Part: o.Object.Record.Length > 0x3C ? o.Object.Record[0x3C] : 0)).ToList();
        int named = result.Objects.Count(o => o.Class.Known);
        string summary = $"{result.Scene.Surfaces.Count:N0} faces, {objects.Count:N0} objects ({named:N0} named).";
        return new Spyro2LevelShown(result.Scene, objects, data.SkyBackground, summary, data.Start, data.StartHeading, result.Pictures);
    }

    /// <summary>The panel's word for a catalog category (the markers' colours and the Objects tab's counts use it).</summary>
    internal static string Kind(Spyro2ClassCategory category) => category switch
    {
        Spyro2ClassCategory.Container => "container",
        Spyro2ClassCategory.Npc => "character",
        _ => category.ToString().ToLowerInvariant(),
    };
}
