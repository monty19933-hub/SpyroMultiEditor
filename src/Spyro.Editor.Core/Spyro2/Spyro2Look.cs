using Spyro.Editor.Core.Sky;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>How a Spyro 2 level looks and sounds with the edits: the name the game shows, the song it plays, the level
/// whose sky it has, and whether each differs from the release.</summary>
public sealed record Spyro2LevelLook(Spyro2Level Level, string Name, Spyro2Song Song, Spyro2Level SkyFrom)
{
    /// <summary>The song of Spyro the Dragon the level plays instead of <see cref="Song"/> (its track; null: none).</summary>
    public int? Spyro1Song { get; init; }
    public bool Renamed => Name != Level.Name;
    public bool SongChanged => Spyro1Song != null || Song.Number != Spyro2Music.ReleaseLevelSongs[Level.TemplateIndex];
    public bool SkyChanged => SkyFrom.Index != Level.TemplateIndex;
}

/// <summary>What the Look tab shows for Spyro 2 (read side; <see cref="Spyro2LookEditing"/> changes it): every
/// level's current look, the songs to choose from, and a level's sky as a panorama the view can draw.</summary>
public static class Spyro2Look
{
    /// <summary>The level's look with the edits (no disc needed).</summary>
    public static Spyro2LevelLook Of(Spyro2Edits edits, Spyro2Level level) =>
        new(level, Spyro2LookEditing.NameOf(edits, level), Spyro2Music.All[Spyro2LookEditing.SongOf(edits, level)], Spyro2LookEditing.SkyOf(edits, level))
        { Spyro1Song = Spyro2LookEditing.Spyro1SongOf(edits, level) };

    /// <summary>Every level's look with the edits, in the game's order.</summary>
    public static IReadOnlyList<Spyro2LevelLook> All(Spyro2Edits edits) => [.. Spyro2Levels.All.Select(l => Of(edits, l))];

    /// <summary>The songs a level can play (all 38, named by the levels that play them in the release).</summary>
    public static IReadOnlyList<Spyro2Song> Songs => Spyro2Music.All;

    /// <summary>Spyro the Dragon's songs a level can play too (its 48 tracks, copied from its disc at Create BIN;
    /// <see cref="Spyro2SongsFromSpyro1"/>).</summary>
    public static IReadOnlyList<int> Spyro1Songs { get; } = [.. Enumerable.Range(0, Music.Spyro1Music.Tracks)];

    /// <summary>The sky the level shows with the edits (its own or the one it was given), from the user's disc.</summary>
    public static Spyro2SkyData Sky(Spyro2Disc disc, Spyro2Edits edits, Spyro2Level level) =>
        edits.Find(level.Index)?.Look?.OtherSky is { } other ? Spyro2Sky.Decode(other.Bytes()) : Spyro2Sky.Read(disc, Spyro2LookEditing.SkyOf(edits, level));

    /// <summary>That sky as a 360° panorama for the view (middle facing +X, as <c>EditorViewport.SetSkyPanorama</c>
    /// expects).</summary>
    public static SkyImage SkyPanorama(Spyro2Disc disc, Spyro2Edits edits, Spyro2Level level, int width = 2048) =>
        Spyro2Sky.Render(Sky(disc, edits, level), width);
}
