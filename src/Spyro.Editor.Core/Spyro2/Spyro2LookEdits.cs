using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>How one Spyro 2 level looks and sounds (the Look tab): the name the game's menus show, the song it plays
/// and whose sky it has. Null fields keep the release's. Kept in <see cref="Spyro2LevelEdits.Look"/>; written by
/// <see cref="Spyro2LookWriter"/> through <see cref="Spyro2Export"/> (the name and the song into the executable, the sky
/// into the level's file).</summary>
public sealed class Spyro2LookEdits
{
    /// <summary>The name the game shows for the level (Guidebook, pause screen, "... Talisman", "... Complete!").</summary>
    public string? Name { get; set; }
    /// <summary>The song the level plays (<see cref="Spyro2Music"/> numbers, 0-37).</summary>
    public int? Song { get; set; }
    /// <summary>The level (index in the game's order) whose sky this level shows, with that sky's background colour.</summary>
    public int? SkyFrom { get; set; }
    /// <summary>This level's colours: a kind (class id) given a colour of its own, as "#RRGGBB"
    /// (<see cref="Spyro2CreatureColours"/>).</summary>
    public Dictionary<int, string>? Colours { get; set; }
    /// <summary>The whole game's edits, linked in by <see cref="Spyro2LookWriter.Find"/> for writing (not saved).</summary>
    [JsonIgnore] internal Spyro2GameEdits? Game { get; set; }

    [JsonIgnore] public bool IsEmpty => Name is null && Song is null && SkyFrom is null && (Colours is null || Colours.Count == 0);

    /// <summary>A copy of these edits with the whole game's linked in (for writing): every field comes along.</summary>
    internal Spyro2LookEdits WithGame(Spyro2GameEdits game) => new()
    {
        Name = Name, Song = Song, SkyFrom = SkyFrom, Colours = Colours is null ? null : new(Colours), Game = game,
    };
}

/// <summary>Spyro 2 changes that apply to the whole game (the Game tab). Kept in <see cref="Spyro2Edits.WholeGame"/>.</summary>
public sealed class Spyro2GameEdits
{
    /// <summary>Spyro's colours by part key (<see cref="Spyro2SpyroColours.Parts"/>), as "#RRGGBB"; a missing part keeps
    /// its colours.</summary>
    public Dictionary<string, string>? SpyroColours { get; set; }

    [JsonIgnore] public bool IsEmpty => SpyroColours is null || SpyroColours.Count == 0;
}

/// <summary>Setting and reading the look of Spyro 2 levels in the edits, with the checks the game needs (refusals are
/// <see cref="InvalidDataException"/>s in words for the user).</summary>
public static class Spyro2LookEditing
{
    /// <summary>The level's look edits (created when missing).</summary>
    public static Spyro2LookEdits EnsureLook(this Spyro2LevelEdits edits) => edits.Look ??= new Spyro2LookEdits();

    /// <summary>The game-wide edits (created when missing).</summary>
    public static Spyro2GameEdits EnsureWholeGame(this Spyro2Edits edits) => edits.WholeGame ??= new Spyro2GameEdits();

    /// <summary>Renames the level (null or the release's name: back to the release's). Refused when the game's font or
    /// menus cannot show it, or when all names together no longer fit (see <see cref="Spyro2Names"/>).</summary>
    public static void SetName(Spyro2Edits all, Spyro2Level level, string? name)
    {
        name = name?.Trim();
        var look = all.For(level).EnsureLook();
        if (string.IsNullOrEmpty(name) || name == level.Name) { look.Name = null; Tidy(all.For(level)); return; }
        if (Spyro2Names.Problem(name) is { } problem) throw new InvalidDataException(problem);
        int total = Spyro2Levels.All.Sum(l => (l.Index == level.Index ? name : NameOf(all, l)).Length + 1);
        if (total > Spyro2Names.PoolBytes)
            throw new InvalidDataException($"The level names are too long all together: the game has room for {Spyro2Names.PoolBytes} letters (with one for the end of each name) and these would need {total}. Shorten this or another name.");
        look.Name = name;
    }

    /// <summary>The name the level has with the edits.</summary>
    public static string NameOf(Spyro2Edits all, Spyro2Level level) => all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.Name ?? level.Name;

    /// <summary>Gives the level song <paramref name="song"/> (null or its own song: back to the release's).</summary>
    public static void SetSong(Spyro2Edits all, Spyro2Level level, int? song)
    {
        var look = all.For(level).EnsureLook();
        if (song is null || song == Spyro2Music.ReleaseLevelSongs[level.Index]) { look.Song = null; Tidy(all.For(level)); return; }
        if (Spyro2Music.Problem(song.Value) is { } problem) throw new InvalidDataException(problem);
        look.Song = song;
    }

    /// <summary>The song the level plays with the edits.</summary>
    public static int SongOf(Spyro2Edits all, Spyro2Level level) => all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.Song ?? Spyro2Music.ReleaseLevelSongs[level.Index];

    /// <summary>Gives the level the sky of level <paramref name="from"/> (null or itself: back to its own sky). Whether
    /// the level has the memory for it is checked by <see cref="Spyro2Export.Check"/> (it needs the disc).</summary>
    public static void SetSky(Spyro2Edits all, Spyro2Level level, Spyro2Level? from)
    {
        var look = all.For(level).EnsureLook();
        if (from is null || from.Index == level.Index) { look.SkyFrom = null; Tidy(all.For(level)); return; }
        look.SkyFrom = from.Index;
    }

    /// <summary>Gives kind <paramref name="cls"/> of the level a colour of its own (null: back to its own colours).
    /// Whether the level has the kind and room for its colours is checked by <see cref="Spyro2Export.Check"/>.</summary>
    public static void SetColour(Spyro2Edits all, Spyro2Level level, int cls, ColorRgba? colour)
    {
        if (colour is not null && !Spyro2CreatureColours.Offered(cls)) throw new InvalidDataException(Spyro2CreatureColours.KeepsWhy(cls));
        var look = all.For(level).EnsureLook();
        if (colour is { } c) (look.Colours ??= [])[cls] = Spyro2SpyroColours.Format(c);
        else look.Colours?.Remove(cls);
        if (look.Colours is { Count: 0 }) look.Colours = null;
        Tidy(all.For(level));
    }

    /// <summary>The colour kind <paramref name="cls"/> has in the level with the edits (null: its own).</summary>
    public static ColorRgba? ColourOf(Spyro2Edits all, Spyro2Level level, int cls) =>
        all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.Colours?.TryGetValue(cls, out var text) == true ? Spyro2SpyroColours.ParseColour(text) : null;

    /// <summary>The level whose sky the level shows with the edits.</summary>
    public static Spyro2Level SkyOf(Spyro2Edits all, Spyro2Level level) =>
        all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.SkyFrom is { } from ? Spyro2Levels.All[from] : level;

    private static void Tidy(Spyro2LevelEdits edits)
    {
        if (edits.Look is { IsEmpty: true }) edits.Look = null;
    }
}
