using System.Text.Json.Serialization;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>How one Year of the Dragon level sounds and looks (the tab's Look › Music and Look › Sky): the song it plays and
/// whose sky it has. Null fields keep the release's. Kept in <see cref="YotdEdits.Looks"/>; written by
/// <see cref="YearOfTheDragonSongs"/> (the songs: the executable's music tables, songs of the other games after the disc's
/// end) and <see cref="YearOfTheDragonSkies"/> (the sky: the level's ground file).</summary>
public sealed class YotdLevelLook
{
    public int Level { get; set; }
    /// <summary>The level's name when the edits were saved (for people reading the file; <see cref="Level"/> decides).</summary>
    public string LevelName { get; set; } = "";
    /// <summary>Another of Year of the Dragon's songs the level plays (its number in the game's song table, 0-36).</summary>
    public int? Song { get; set; }
    /// <summary>A song of another game the level plays instead: Spyro the Dragon's track (0-47) or Spyro 2's
    /// (<see cref="Music.MusicTrackCatalog.Spyro2TrackBase"/> + its number), copied from that game's disc at Create BIN.</summary>
    public int? OtherSong { get; set; }
    /// <summary>A sky from another game (or another Year of the Dragon level) the level and its sub-areas, which share the level's
    /// sky, show instead of its own.</summary>
    public Sky.OtherGameSky? Sky { get; set; }

    [JsonIgnore] public bool IsEmpty => Song is null && OtherSong is null && Sky is null;
}
