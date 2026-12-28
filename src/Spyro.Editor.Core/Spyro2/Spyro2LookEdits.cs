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
    /// <summary>A song of Spyro the Dragon the level plays instead (its track, 0-47; <see cref="Spyro2SongsFromSpyro1"/>).</summary>
    public int? Spyro1Song { get; set; }
    /// <summary>The level (index in the game's order) whose sky this level shows, with that sky's background colour.</summary>
    public int? SkyFrom { get; set; }
    /// <summary>A sky of another game this level shows instead (Year of the Dragon's: Spyro 2 lays its skies out the same way;
    /// <see cref="Spyro2OtherSkies"/>). Kept with its block, so Create BIN needs no other disc for it.</summary>
    public Sky.OtherGameSky? OtherSky { get; set; }
    /// <summary>This level's colours: a kind (class id) given a colour of its own, as "#RRGGBB"
    /// (<see cref="Spyro2CreatureColours"/>).</summary>
    public Dictionary<int, string>? Colours { get; set; }
    /// <summary>A fly-in when Spyro enters the level, like Spyro the Dragon's (<see cref="Spyro2FlyIn"/>); null: none.</summary>
    public bool? FlyIn { get; set; }
    /// <summary>The whole game's edits, linked in by <see cref="Spyro2LookWriter.Find"/> for writing (not saved).</summary>
    [JsonIgnore] internal Spyro2GameEdits? Game { get; set; }

    [JsonIgnore] public bool IsEmpty => Name is null && Song is null && Spyro1Song is null && SkyFrom is null && OtherSky is null && (Colours is null || Colours.Count == 0) && FlyIn != true;

    /// <summary>A copy of these edits with the whole game's linked in (for writing): every field comes along.</summary>
    internal Spyro2LookEdits WithGame(Spyro2GameEdits game) => new()
    {
        Name = Name, Song = Song, Spyro1Song = Spyro1Song, SkyFrom = SkyFrom, OtherSky = OtherSky, Colours = Colours is null ? null : new(Colours), FlyIn = FlyIn, Game = game,
    };
}

/// <summary>Spyro 2 changes that apply to the whole game (the Game tab). Kept in <see cref="Spyro2Edits.WholeGame"/>.</summary>
public sealed class Spyro2GameEdits
{
    /// <summary>Spyro's colours by part key (<see cref="Spyro2SpyroColours.Parts"/>), as "#RRGGBB"; a missing part keeps
    /// its colours.</summary>
    public Dictionary<string, string>? SpyroColours { get; set; }

    /// <summary>Play as Hunter the cheetah instead of Spyro (<see cref="Spyro2Hunter"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool PlayAsHunter { get; set; }
    /// <summary>Play as Ripto (<see cref="Ripto.RiptoModel"/>), from the same disc.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool PlayAsRipto { get; set; }
    /// <summary>The two above as one choice.</summary>
    [JsonIgnore] public Hunter.PlayAs PlayAs
    {
        get => PlayAsRipto ? Hunter.PlayAs.Ripto : PlayAsHunter ? Hunter.PlayAs.Hunter : Hunter.PlayAs.Spyro;
        set => (PlayAsHunter, PlayAsRipto) = (value == Hunter.PlayAs.Hunter, value == Hunter.PlayAs.Ripto);
    }

    [JsonIgnore] public bool HasColours => SpyroColours is { Count: > 0 };
    [JsonIgnore] public bool IsEmpty => !HasColours && PlayAs == Hunter.PlayAs.Spyro;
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
        // (A random level is called by its made-up name: the game's own is a choice there.)
        if (string.IsNullOrEmpty(name) || name == level.Name && GeneratedName(all, level) == null) { look.Name = null; Tidy(all.For(level)); return; }
        if (Spyro2Names.Problem(name) is { } problem) throw new InvalidDataException(problem);
        // A place of the extra homeworld is named by its plan (its name goes into the executable's spare places).
        if (level.IsExtraPlace) { look.Name = null; Tidy(all.For(level)); Spyro2NewWorld.Rename(all, level.Index, name); return; }
        int total = Spyro2Levels.All.Sum(l => (l.Index == level.Index ? name : NameOf(all, l)).Length + 1);
        if (total > Spyro2Names.PoolBytes)
            throw new InvalidDataException($"The level names are too long all together: the game has room for {Spyro2Names.PoolBytes} letters (with one for the end of each name) and these would need {total}. Shorten this or another name.");
        look.Name = name;
    }

    /// <summary>The made-up name of the random level in the level's place (null: it has none).</summary>
    public static string? GeneratedName(Spyro2Edits all, Spyro2Level level) =>
        level.IsExtraPlace ? null : Generation.GeneratedNames.Of(all.Levels.FirstOrDefault(l => l.Level == level.Index)?.NewGround?.Name);

    /// <summary>The 29 names Create BIN gives the game: the user's, the random levels' own where there is room, the release's.</summary>
    public static IReadOnlyList<string> GameNames(Spyro2Edits all) => Generation.GeneratedNames.Fit([.. Spyro2Levels.All.Select(l => l.Name)],
        [.. Spyro2Levels.All.Select(l => all.Levels.FirstOrDefault(e => e.Level == l.Index)?.Look?.Name)], [.. Spyro2Levels.All.Select(l => GeneratedName(all, l))],
        name => Spyro2Names.Problem(name) == null, Spyro2Names.HasRoom);

    /// <summary>The name the game shows for the level.</summary>
    public static string GameNameOf(Spyro2Edits all, Spyro2Level level) => level.IsExtraPlace ? NameOf(all, level) : GameNames(all)[level.Index];

    /// <summary>The name the level has with the edits (a random level: its place's; <see cref="GameNameOf"/>).</summary>
    public static string NameOf(Spyro2Edits all, Spyro2Level level) => all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.Name ?? level.Name;

    /// <summary>Gives the level song <paramref name="song"/> (null or its own song: back to the release's).</summary>
    public static void SetSong(Spyro2Edits all, Spyro2Level level, int? song)
    {
        var look = all.For(level).EnsureLook();
        if (song is null || song == Spyro2Music.ReleaseLevelSongs[level.TemplateIndex]) { look.Song = null; look.Spyro1Song = null; Tidy(all.For(level)); return; }
        if (Spyro2Music.Problem(song.Value) is { } problem) throw new InvalidDataException(problem);
        look.Song = song;
        look.Spyro1Song = null;
    }

    /// <summary>Gives the level Spyro the Dragon's track <paramref name="track"/> (0-47; or one of Year of the Dragon's
    /// songs, by its track number: <see cref="Music.YearOfTheDragonDisc.LevelSongs"/>; null: back to its Spyro 2 song).
    /// Refused when the game can't take it (<see cref="Spyro2SongsFromSpyro1.Plan"/>: no song place left, the disc too
    /// full); then nothing changes.</summary>
    public static void SetSpyro1Song(Spyro2Edits all, Spyro2Level level, int? track)
    {
        var look = all.For(level).EnsureLook();
        if (track is null) { look.Spyro1Song = null; Tidy(all.For(level)); return; }
        // (Year of the Dragon's level songs, by their track numbers, and brand-new songs come in the same way.)
        if (!Spyro2SongsFromSpyro1.IsSong(track.Value)) throw new InvalidDataException($"Spyro the Dragon has tracks 0 to {Music.Spyro1Music.Tracks - 1}; there is no track {track}.");
        var (song, before) = (look.Song, look.Spyro1Song);
        look.Song = null; look.Spyro1Song = track;
        if (Spyro2SongsFromSpyro1.Plan(all).Problem is { } problem)
        {
            look.Song = song; look.Spyro1Song = before; Tidy(all.For(level));
            throw new InvalidDataException(problem);
        }
    }

    /// <summary>Gives levels their brand-new songs all at once (one by one the early ones would find no song place: each level that
    /// gives up its own song frees one). Where the game can't hold one each, the levels whose songs are most alike share one.
    /// Returns what each level plays; null, with nothing changed, when not even one fits.</summary>
    public static IReadOnlyDictionary<int, Music.NewSongs.NewSong>? SetNewSongs(Spyro2Edits all, IReadOnlyList<(Spyro2Level Level, Music.NewSongs.NewSong Song)> wanted)
    {
        var before = wanted.Select(w => (w.Level, all.For(w.Level).EnsureLook().Song, all.For(w.Level).EnsureLook().Spyro1Song)).ToList();
        var given = Music.NewSongs.NewSongChooser.Share([.. wanted.Select(w => (w.Level.Index, w.Song))], songs =>
        {
            foreach (var (level, _) in wanted) { var look = all.For(level).EnsureLook(); look.Song = null; look.Spyro1Song = songs[level.Index].TrackId; }
            return Spyro2SongsFromSpyro1.Plan(all).Problem == null;
        }, level => Array.FindIndex([.. Spyro2Levels.All], l => l.Homeworld == Spyro2Levels.All[level].Homeworld));
        if (given == null) foreach (var (level, song, other) in before) { var look = all.For(level).EnsureLook(); look.Song = song; look.Spyro1Song = other; }
        foreach (var (level, _) in wanted) Tidy(all.For(level));
        return given;
    }

    /// <summary>The Spyro the Dragon track the level plays with the edits (or the number of a Year of the Dragon or brand-new song;
    /// null: a Spyro 2 song, <see cref="SongOf"/>).</summary>
    public static int? Spyro1SongOf(Spyro2Edits all, Spyro2Level level) => all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.Spyro1Song;

    /// <summary>The song the level plays with the edits.</summary>
    public static int SongOf(Spyro2Edits all, Spyro2Level level) => all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.Song ?? Spyro2Music.ReleaseLevelSongs[level.TemplateIndex];

    /// <summary>Gives the level the sky of level <paramref name="from"/> (null or itself: back to its own sky). Whether
    /// the level has the memory for it is checked by <see cref="Spyro2Export.Check"/> (it needs the disc).</summary>
    public static void SetSky(Spyro2Edits all, Spyro2Level level, Spyro2Level? from)
    {
        var look = all.For(level).EnsureLook();
        look.OtherSky = null;
        if (from is null || from.Index == level.TemplateIndex) { look.SkyFrom = null; Tidy(all.For(level)); return; }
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

    /// <summary>Turns the level's fly-in on or off (refused for a level that can't have one: <see cref="Spyro2FlyIn.Refusal"/>).</summary>
    public static void SetFlyIn(Spyro2Edits all, Spyro2Level level, bool on)
    {
        if (on && Spyro2FlyIn.Refusal(level) is { } why) throw new InvalidDataException(why);
        var look = all.For(level).EnsureLook();
        look.FlyIn = on ? true : null;
        Tidy(all.For(level));
    }

    /// <summary>Whether the level has the fly-in.</summary>
    public static bool HasFlyIn(Spyro2Edits all, Spyro2Level level) => all.Levels.FirstOrDefault(l => l.Level == level.Index)?.Look?.FlyIn == true;

    private static void Tidy(Spyro2LevelEdits edits)
    {
        if (edits.Look is { IsEmpty: true }) edits.Look = null;
    }
}
