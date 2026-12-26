using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.Core.Music;

public sealed record MusicTrackEntry(int TrackId, string DisplayName, bool IsSelectable)
{
    /// <summary>For a song brought in from another game: the unused XA slot the game plays it from (for one that may use
    /// either, <see cref="AnySlot"/>, the one it takes when both are free).</summary>
    public int? CustomSlot { get; init; }
    /// <summary>A song that may take any of the free song places (Spyro 2's songs); the others always use their own.</summary>
    public bool AnySlot { get; init; }
    /// <summary>The game the song comes from (the picker's heading it is listed under).</summary>
    public string Game { get; init; } = MusicTrackCatalog.SpyroTheDragon;
    /// <summary>A heading of the picker (a game's name), never chosen.</summary>
    public bool IsHeading { get; init; }
    /// <summary>For a song from another game: its length in sectors of the slot's channel, when known without its disc.</summary>
    public int? SlotSectors { get; init; }
    public override string ToString() => IsHeading || CustomSlot != null ? DisplayName : $"{DisplayName} (Track {TrackId:00})";
}

public static class MusicTrackCatalog
{
    private static readonly int[] NativeTrackIds =
    [
        0, 2, 32, 26, 33, 6,
        17, 3, 27, 13, 8, 11,
        31, 22, 46, 9, 16, 18,
        15, 7, 21, 29, 23, 1,
        34, 12, 14, 4, 28, 10,
        33, 5, 24, 25, 19, 19
    ];

    private static readonly string[] TrackNames =
    [
        "Artisans",
        "Wild Flight",
        "Stone Hill",
        "Dry Canyon",
        "Haunted Towers",
        "Gnorc Cove",
        "Sunny Flight",
        "Terrace Village",
        "Doctor Shemp",
        "Wizard Peak",
        "Icy Flight",
        "Night Flight",
        "Dark Passage",
        "Ice Cavern",
        "Lofty Castle",
        "Beast Makers",
        "Blowhard",
        "Peace Keepers",
        "Crystal Flight",
        "Gnasty's Loot",
        "Main Title",
        "Misty Bog",
        "Alpine Ridge",
        "Metalhead",
        "Twilight Harbor",
        "Gnasty Gnorc",
        "Town Square",
        "Cliff Town",
        "Jacques",
        "Tree Tops",
        "Unused XA slot A",
        "Magic Crafters",
        "Dark Hollow",
        "Toasty / Gnasty's World",
        "Dream Weavers",
        "Unused XA slot B",
        "Hidden alternate 01",
        "Hidden alternate 02",
        "Hidden alternate 03",
        "Hidden alternate 04",
        "Hidden alternate 05",
        "Hidden alternate 06",
        "Hidden alternate 07",
        "Hidden alternate 08",
        "Hidden alternate 09",
        "Hidden alternate 10",
        "High Caves / hidden alternate 11",
        "Hidden alternate 12"
    ];

    public static IReadOnlyList<MusicTrackEntry> Tracks { get; } = TrackNames
        .Select((name, trackId) => new MusicTrackEntry(trackId, name, trackId is not 30 and not 35))
        .ToArray();

    public static IReadOnlyList<MusicTrackEntry> SelectableTracks { get; } = Tracks
        .Where(track => track.IsSelectable)
        .ToArray();

    public static MusicTrackEntry? Find(int trackId) =>
        trackId >= 0 && trackId < Tracks.Count ? Tracks[trackId] : null;

    /// <summary>The two XA slots no level plays; songs from other games are written into them.</summary>
    public const int UnusedSlotA = 30, UnusedSlotB = 35;

    /// <summary>Six more free song places: on the USA disc tracks 42-45 and 47 are byte-for-byte copies of 36-39 and 41,
    /// and track 40 of 46 (the late-music songs a level switches to after 8-12 minutes; High Caves plays 46 as its own).
    /// The late-music table names entries of the level-to-track table, so pointing entries 42-45, 47 and 40 at their
    /// twins (<see cref="TwinOf"/>) plays the same sound and leaves these tracks free. Used after slots 30 and 35.</summary>
    public static IReadOnlyList<int> TwinSlots { get; } = [42, 43, 44, 45, 47, 40];

    /// <summary>Every place a song from another game can be written into: 30, 35, then the twins' places.</summary>
    public static IReadOnlyList<int> FreeSlots { get; } = [UnusedSlotA, UnusedSlotB, .. TwinSlots];

    public static bool IsTwinSlot(int slot) => TwinSlots.Contains(slot);

    /// <summary>The track with the same sound as twin slot <paramref name="slot"/> (42-45, 47 → 36-39, 41; 40 → 46).</summary>
    public static int TwinOf(int slot) => slot switch
    {
        40 => 46,
        42 or 43 or 44 or 45 or 47 => slot - 6,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), $"Track {slot} is not one of the copies whose place can be freed."),
    };

    public const string SpyroTheDragon = "Spyro the Dragon", Spyro2Game = "Spyro 2: Ripto's Rage!", CrashGame = "Crash Bandicoot: Warped",
        YearOfTheDragonGame = "Spyro: Year of the Dragon", OtherGames = "Other games", NewSongs = "Brand-new songs";

    /// <summary>Spyro 2: Ripto's Rage!'s songs are tracks <see cref="Spyro2TrackBase"/> + the song's number (0-37).</summary>
    public const int Spyro2TrackBase = 200;

    /// <summary>Spyro 2: Ripto's Rage!'s 38 songs (copied from the user's Spyro 2 disc at Create BIN), each able to take
    /// either free song place.</summary>
    public static IReadOnlyList<MusicTrackEntry> Spyro2Tracks { get; } = [.. Spyro2.Spyro2Music.All.Select(song =>
        new MusicTrackEntry(Spyro2TrackBase + song.Number, song.Name + " (Spyro 2: Ripto's Rage!)", true)
        { CustomSlot = UnusedSlotA, AnySlot = true, Game = Spyro2Game, SlotSectors = Spyro2.Spyro2Music.SlotSectors(song) })];

    /// <summary>Songs from other games, played from Spyro's free song places (<see cref="FreeSlots"/>, so a game holds
    /// eight of them): Crash Bandicoot: Warped's (rendered from the user's Crash disc at Create BIN) in slot A, Spyro: Year
    /// of the Dragon's (copied from the user's disc) in slot B, and Spyro 2's (copied from the user's disc) in whichever
    /// are free.</summary>
    public static IReadOnlyList<MusicTrackEntry> CustomTracks { get; } =
    [
        .. Crash.CrashMusic.Songs.Select(song => new MusicTrackEntry(song.TrackId, song.Name + " (Crash Bandicoot: Warped)", true) { CustomSlot = UnusedSlotA, Game = CrashGame }),
        // Lost Fleet in slot B as it always was; the other Year of the Dragon songs in whichever free song place is left.
        .. YearOfTheDragonDisc.LevelSongs.Select(song => song == YearOfTheDragonDisc.LostFleet
            ? new MusicTrackEntry(song.TrackId, song.Name + " (Spyro: Year of the Dragon)", true) { CustomSlot = UnusedSlotB, Game = YearOfTheDragonGame }
            : new MusicTrackEntry(song.TrackId, song.Name + " (Spyro: Year of the Dragon)", true) { CustomSlot = UnusedSlotB, AnySlot = true, Game = YearOfTheDragonGame, SlotSectors = song.Sectors }),
        .. Spyro2Tracks,
    ];

    /// <summary>True for a song copied from Spyro: Year of the Dragon.</summary>
    public static bool IsYearOfTheDragon(int trackId) => YearOfTheDragonDisc.LevelSongs.Any(song => song.TrackId == trackId);

    /// <summary>True for a song copied from Spyro 2: Ripto's Rage!.</summary>
    public static bool IsSpyro2(int trackId) => trackId >= Spyro2TrackBase && trackId < Spyro2TrackBase + Spyro2.Spyro2Music.Songs;

    /// <summary>The Spyro 2 song a track plays (null: not one of Spyro 2's).</summary>
    public static Spyro2.Spyro2Song? Spyro2SongOf(int trackId) => IsSpyro2(trackId) ? Spyro2.Spyro2Music.All[trackId - Spyro2TrackBase] : null;

    /// <summary>What a level can be given: Spyro's own tracks, then the songs from other games.</summary>
    public static IReadOnlyList<MusicTrackEntry> PickerTracks { get; } = [.. SelectableTracks, .. CustomTracks];

    /// <summary>The picker's list with a heading per game: Spyro the Dragon's own tracks, Spyro 2's songs, then the other
    /// games' (headings are never chosen; <see cref="MusicTrackEntry.IsHeading"/>).</summary>
    public static IReadOnlyList<MusicTrackEntry> GroupedPickerTracks { get; } =
    [
        Heading(-1, SpyroTheDragon), .. SelectableTracks,
        Heading(-2, Spyro2Game), .. Spyro2Tracks,
        Heading(-4, YearOfTheDragonGame), .. CustomTracks.Where(t => t.Game is YearOfTheDragonGame),
        Heading(-3, OtherGames), .. CustomTracks.Where(t => t.Game is not (Spyro2Game or YearOfTheDragonGame)),
    ];

    private static MusicTrackEntry Heading(int id, string game) => new(id, game, false) { IsHeading = true, Game = game };

    /// <summary>A built-in track, a song from another game or a brand-new song.</summary>
    public static MusicTrackEntry? FindAny(int trackId) =>
        Find(trackId) ?? CustomTracks.FirstOrDefault(track => track.TrackId == trackId) ?? (NewSong.Of(trackId) is { } song ? New(song) : null);

    /// <summary>True for a song written into a free song place: one from another game or a brand-new one.</summary>
    public static bool IsCustom(int trackId) => NewSong.IsNew(trackId) || CustomTracks.Any(track => track.TrackId == trackId);

    /// <summary>A brand-new song as a level is given it (any free song place takes it; there are too many to list).</summary>
    public static MusicTrackEntry New(NewSong song) =>
        new(song.TrackId, song.Name, true) { CustomSlot = UnusedSlotA, AnySlot = true, Game = NewSongs, SlotSectors = NewSongMaker.Sectors(song) };

    /// <summary>True when the song needs the user's disc of <paramref name="game"/>: it is copied from it, or it is a brand-new
    /// one with sounds from it.</summary>
    public static bool NeedsDisc(int trackId, NewSongGame game) =>
        NewSong.Of(trackId) is { } song ? song.Sounds.HasFlag(game) : game switch
        {
            NewSongGame.Spyro1 => trackId is >= 0 and < Spyro1Music.Tracks,
            NewSongGame.Spyro2 => IsSpyro2(trackId),
            NewSongGame.YearOfTheDragon => IsYearOfTheDragon(trackId),
            _ => false,
        };

    /// <summary>The first of the three tracks level <paramref name="levelIndex"/>'s late music picks from after 8-12 minutes on the
    /// USA disc (entries of the level-to-track table: 36, 39, 42 or 45), or null for a level that keeps its own.</summary>
    internal static int? LateMusic(int levelIndex) => levelIndex switch
    {
        1 or 8 or 15 or 22 or 28 => 36,
        2 or 9 or 19 or 25 or 31 => 39,
        3 or 13 or 20 or 26 or 32 => 42,
        7 or 14 or 21 or 27 => 45,
        _ => null,
    };

    /// <summary>The track entry <paramref name="index"/> of the level-to-track table names on the USA disc (a level's own; 36-47
    /// name themselves).</summary>
    internal static int NativeTrack(int index) => index < NativeTrackIds.Length ? NativeTrackIds[index] : index;

    public static int GetLevelIndex(LevelDefinition level)
    {
        int homeworld = level.LevelId / 10 - 1;
        int slot = level.LevelId % 10;
        if (homeworld is < 0 or >= 6 || slot is < 0 or >= 6)
            throw new InvalidOperationException($"{level.DisplayName} has unsupported level ID {level.LevelId} for music mapping.");

        return homeworld * 6 + slot;
    }

    public static int GetNativeTrackId(LevelDefinition level)
    {
        int levelIndex = GetLevelIndex(level);
        if (levelIndex < 0 || levelIndex >= NativeTrackIds.Length)
            throw new InvalidOperationException($"{level.DisplayName} does not have a native music table slot.");

        return NativeTrackIds[levelIndex];
    }
}
