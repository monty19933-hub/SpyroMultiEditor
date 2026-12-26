using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>The three tabs' Random Games deal their levels' kinds and looks across the games asked for
/// (<see cref="RandomGameDeal"/>: each game its share, no look twice), and a level in another game's look plays that game's
/// song where the host has a place for it (Spyro the Dragon: one of its eight free song places; Spyro 2: the room at the end
/// of its disc), else its look's own.</summary>
public sealed partial class MainWindow
{
    /// <summary>What a Random Game says from the press on Make until its first level is begun.</summary>
    internal const string RandomGameChoosingWords = "Random Game: choosing level types, terrain and music…";

    /// <summary>The game's levels dealt (by place), the looks loaded first when another game's looks are asked for:
    /// <paramref name="measuring"/> is told each one measured (the first time only, some seconds in all).</summary>
    internal async Task<Dictionary<int, RandomGameDeal.Dealt>> DealRandomGameAsync(RandomGameOptions options, IReadOnlyList<(int Place, RandomLevelOptions Options)> levels,
        Action<string>? measuring = null)
    {
        var looks = options.Sources != null || UsesCrossGameLooks(new RandomLevelOptions { Looks = options.Looks }) ? await RandomLevelLooksAsync(measuring == null ? null : new Progress<string>(measuring)) : null;
        return RandomGameDeal.Deal(options, levels, looks).ToDictionary(d => d.Place);
    }

    /// <summary>A Spyro the Dragon level of a Random Game in another game's look: that game's song for the look's level (else
    /// another of that game's songs not given yet in the game), where a free song place still takes it (null: the look's own).</summary>
    internal int? Spyro1RandomGameSong(SceneryGame game, string? theme, string levelKey, ISet<int> given)
    {
        if (game == SceneryGame.SpyroTheDragon) return null;
        RefreshMusicAvailability(levelKey);
        var look = _randomLevelLooks?.Find(theme);
        foreach (int track in OtherGameSongs(game, look).OrderBy(given.Contains))
            if (MusicTrackCatalog.FindAny(track) is { CustomSlot: not null } && !_musicUnavailable.ContainsKey(track))
                return track;
        return null;
    }

    /// <summary>The songs of another game for a level in one of its looks: the look's level's own first, then the game's others.</summary>
    private static IEnumerable<int> OtherGameSongs(SceneryGame game, LevelTheme? look)
    {
        if (game == SceneryGame.YearOfTheDragon)
        {
            int? index = look?.YotdLevel is { } name ? YearOfTheDragonLevels.All.FirstOrDefault(l => l.Name == name)?.Index : null;
            return YearOfTheDragonDisc.LevelSongs.OrderBy(s => s.LevelIndex == index ? 0 : 1).Select(s => s.TrackId);
        }
        int? level = look?.Spyro2Level is { } s2 ? Spyro2Levels.All.FirstOrDefault(l => l.Name == s2)?.Index : null;
        return Spyro2Music.All.OrderBy(s => level is int i && s.Levels.Contains(i) ? 0 : 1).Select(s => MusicTrackCatalog.Spyro2TrackBase + s.Number);
    }

    /// <summary>A Spyro 2 level of a Random Game: the song of its look's game (a Spyro 2 look: that level's song; Spyro the
    /// Dragon's or Year of the Dragon's: one of that game's, copied onto the end of the Spyro 2 disc where it still has room),
    /// none given twice; null both: its own.</summary>
    internal (int? Song, int? Spyro1Song) Spyro2RandomGameSong(SceneryGame game, string? theme, Spyro2Level level, ISet<int> given, long? seed = null)
    {
        var look = _randomLevelLooks?.Find(theme);
        if (game == SceneryGame.Spyro2)
        {
            int? index = look?.Spyro2Level is { } name ? Spyro2Levels.All.FirstOrDefault(l => l.Name == name)?.Index : null;
            int? song = index is int i && i < Spyro2Music.ReleaseLevelSongs.Count ? Spyro2Music.ReleaseLevelSongs[i] : null;
            var candidates = new List<int>();
            if (seed.HasValue)
            {
                candidates.AddRange(Spyro2Music.ReleaseLevelSongs.Where(s => s >= 0).Distinct());
                new LevelRandom(seed.Value).Aside("native songs").Shuffle(candidates);
            }
            if (song is int preferred) candidates.Insert(0, preferred);
            foreach (int s in candidates.Distinct().OrderBy(n => given.Contains(200_000 + n)))
            {
                if (seed == null && given.Contains(200_000 + s)) continue;
                var withSong = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
                try { Spyro2LookEditing.SetSong(withSong, level, s == Spyro2Music.ReleaseLevelSongs[level.TemplateIndex] ? null : s); }
                catch (InvalidDataException) { continue; }
                if (Spyro2SongsFromSpyro1.Plan(withSong).Problem == null) return (s, null);
            }
            return (null, null);
        }
        IEnumerable<int> tracks = game == SceneryGame.YearOfTheDragon
            ? OtherGameSongs(game, look).Where(t => RandomLevelYearOfTheDragonDisc().Length > 0)
            : (look?.Music ?? []).Concat(YotdRandomGame.Spyro1Songs);
        foreach (int track in tracks.OrderBy(given.Contains))
        {
            if (!Spyro2SongsFromSpyro1.IsSong(track) || MusicTrackCatalog.IsYearOfTheDragon(track) != (game == SceneryGame.YearOfTheDragon) || MusicTrackCatalog.IsSpyro2(track)) continue;
            // (Tried on a copy of the edits: the disc's room for songs from the other games.)
            var trial = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
            try { Spyro2LookEditing.SetSpyro1Song(trial, level, track); }
            catch (InvalidDataException) { continue; }
            if (Spyro2SongsFromSpyro1.Plan(trial).Problem == null) return (null, track);
        }
        return (null, null);
    }
}
