using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Spyro the Dragon's Look › Music with songs from the other games: the picker grouped by game (Spyro the
/// Dragon, Spyro 2: Ripto's Rage!, other games), a song that can't come in greyed with the reason (the eight free song
/// places taken, too long, its disc not chosen), and what Create BIN needs to know (every song from another game the
/// game plays, so all its parts give each the same place; the user's Spyro 2 disc).</summary>
public partial class MainWindow
{
    /// <summary>Why each song from another game can't come into the open level (track → reason in words).</summary>
    private Dictionary<int, string> _musicUnavailable = [];
    private (string Path, Spyro2Disc Disc)? _spyro2MusicDisc;
    private readonly Dictionary<string, (long Length, DateTime Written, int? Track)> _sceneMusicCache = [];
    /// <summary>What the levels of the game Create BIN is making play (the retail stage reads it).</summary>
    private SpyroGameMusic? _stageGameMusic;

    /// <summary>The picker draws a heading per game and greys what can't come in.</summary>
    private void ConfigureMusicPicker()
    {
        _levelMusicTrackBox.ItemTemplate = new FuncDataTemplate<MusicTrackEntry>((track, _) => MusicChoiceView(track));
        _levelMusicTrackBox.ContainerPrepared += (_, e) =>
        {
            if (e.Container.DataContext is MusicTrackEntry track) e.Container.IsEnabled = MusicChoiceProblem(track) == null;
        };
    }

    private Control MusicChoiceView(MusicTrackEntry? track)
    {
        if (track == null) return new TextBlock();
        if (track.IsHeading)
            return new TextBlock { Text = track.DisplayName, FontWeight = FontWeight.SemiBold, FontSize = 12, Margin = new Thickness(0, 6, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(72, 81, 92)) };
        if (!_musicUnavailable.TryGetValue(track.TrackId, out string? why)) return new TextBlock { Text = track.ToString(), TextTrimming = TextTrimming.CharacterEllipsis };
        return new StackPanel
        {
            Spacing = 1,
            Children =
            {
                new TextBlock { Text = track.ToString(), Foreground = new SolidColorBrush(Color.FromRgb(140, 146, 154)), TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = "Can't come in. " + why, FontSize = 11, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 110, 60)) },
            }
        };
    }

    /// <summary>Why a picker entry can't be chosen for the open level (a heading, or a song that can't come in); null
    /// when it can.</summary>
    private string? MusicChoiceProblem(MusicTrackEntry track) =>
        track.IsHeading ? "This is a heading: choose a song under it." : !track.IsSelectable ? $"{track.DisplayName} is not a song a level can play."
        : _musicUnavailable.TryGetValue(track.TrackId, out string? why) ? why : null;

    /// <summary>The picker's entries: Spyro's own tracks only (the new level), or every game's under their headings and the
    /// brand-new songs the project's levels play (and <paramref name="extra"/>), as a new list each time so the greyed entries are
    /// drawn again.</summary>
    private IReadOnlyList<MusicTrackEntry> MusicChoices(bool ownOnly, string? openKey, int? extra = null)
    {
        var made = ForeignSongsInProject(null).Select(s => s.Track.TrackId).Append(extra ?? -1).Append(CurrentLevelTrack() ?? -1).Where(NewSong.IsNew).Distinct().Order()
            .Select(id => MusicTrackCatalog.FindAny(id)!).ToList();
        RefreshMusicAvailability(openKey, made);
        return ownOnly ? MusicTrackCatalog.SelectableTracks
            : [.. MusicTrackCatalog.GroupedPickerTracks, .. made.Count == 0 ? [] : new[] { new MusicTrackEntry(-5, MusicTrackCatalog.NewSongs, false) { IsHeading = true, Game = MusicTrackCatalog.NewSongs } }, .. made];
    }

    /// <summary>Works out which songs from other games can't come into level <paramref name="openKey"/>, from what the
    /// project's other levels play.</summary>
    private void RefreshMusicAvailability(string? openKey, IReadOnlyList<MusicTrackEntry>? made = null)
    {
        var others = ForeignSongsInProject(openKey);
        // Spyro's own tracks no level plays any more are song places too once the free ones are taken (this level's own among them).
        var freed = CustomMusicSlots.Freed(ProjectMusic(openKey));
        bool spyro2 = ResolveSpyro2MusicDisc() != null, yotd = ResolveYearOfTheDragonDisc() != null;
        Dictionary<int, string> greyed = [];
        foreach (var track in MusicTrackCatalog.CustomTracks.Concat(made ?? []))
        {
            string? why = NewSong.Of(track.TrackId) is { } song ? NewSongDiscs.Missing(song, NewSongGames()) ?? CustomMusicSlots.WhyNot(track, others, null, freed)
                : MusicTrackCatalog.IsSpyro2(track.TrackId) && !spyro2
                ? "It is copied from your Spyro 2: Ripto's Rage! disc: choose that with \"Spyro 2 disc…\" below (or open it on the Spyro 2 tab)."
                : MusicTrackCatalog.IsYearOfTheDragon(track.TrackId) && !yotd
                ? "It is copied from your Spyro: Year of the Dragon disc: choose that with \"Year of the Dragon disc…\" below."
                : CustomMusicSlots.WhyNot(track, others, null, freed);
            if (why != null) greyed[track.TrackId] = why;
        }
        _musicUnavailable = greyed;
    }

    /// <summary>The songs from other games the project's levels play, but level <paramref name="exceptKey"/>'s: each
    /// level's saved music (Look › Music) and each rebuilt level's song.</summary>
    private List<(MusicTrackEntry Track, string Level)> ForeignSongsInProject(string? exceptKey)
    {
        List<(MusicTrackEntry, string)> songs = [];
        string root = _workspace.RootPath;
        foreach (var level in _retailCatalog.Levels)
        {
            if (string.Equals(level.Key, exceptKey, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                if (LevelMusicEditStore.Load(root, level) is { } plan && MusicTrackCatalog.FindAny(plan.SelectedTrackId) is { CustomSlot: not null } saved)
                    songs.Add((saved, level.DisplayName));
            }
            catch (InvalidOperationException) { }   // a level without a music slot of its own
            if (level.LevelId is < 10 or > 64 || level.LevelId % 10 > 4) continue;
            string scene = SceneDocumentStore.PathForTarget(root, level.Key);
            if (SceneMusicTrack(scene) is { } id && MusicTrackCatalog.FindAny(id) is { CustomSlot: not null } built)
                songs.Add((built, level.DisplayName));
        }
        return songs;
    }

    /// <summary>The song a saved scene plays (its top-level MusicTrack), read without loading the scene; null when it has
    /// none or can't be read.</summary>
    private int? SceneMusicTrack(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            if (_sceneMusicCache.TryGetValue(path, out var hit) && hit.Length == info.Length && hit.Written == info.LastWriteTimeUtc) return hit.Track;
            var reader = new Utf8JsonReader(File.ReadAllBytes(path));
            int? track = null;
            if (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    bool music = reader.ValueTextEquals("MusicTrack");
                    reader.Read();
                    if (music && reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int value)) { track = value; break; }
                    reader.Skip();
                }
            _sceneMusicCache[path] = (info.Length, info.LastWriteTimeUtc, track);
            return track;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>What the levels of the game Create BIN makes play: the saved music of the levels it includes, the songs of the
    /// rebuilt levels, and the tracks of the user's own levels.</summary>
    private SpyroGameMusic MusicOfBuild(IEnumerable<LevelDefinition> retailLevels, IEnumerable<SceneDocument> scenes)
    {
        Dictionary<int, int> levels = [];
        List<int> also = [];
        foreach (var level in retailLevels)
        {
            try { if (LevelMusicEditStore.Load(_workspace.RootPath, level) is { } plan) levels[MusicTrackCatalog.GetLevelIndex(level)] = plan.SelectedTrackId; }
            catch (InvalidOperationException) { }
        }
        foreach (var scene in scenes)
        {
            int? index = null;
            if (scene.TargetBinding != null)
                try { index = MusicTrackCatalog.GetLevelIndex(scene.ResolveTarget(_retailCatalog)); }
                catch (InvalidOperationException) { }
            if (index is int i) levels[i] = scene.MusicTrack; else also.Add(scene.MusicTrack);
        }
        return new(levels, also);
    }

    /// <summary>The user's Spyro 2: Ripto's Rage! disc for its songs, or null if none is chosen.</summary>
    private Spyro2Disc? ResolveSpyro2MusicDisc()
    {
        string path = Spyro2DiscLocator.Find(_workspace);
        if (_spyro2MusicDisc is { } hit && PathsEqual(hit.Path, path)) return hit.Disc;
        if (string.IsNullOrEmpty(path) || !Spyro2DiscLocator.IsUsable(path)) return null;
        try
        {
            var disc = new Spyro2Disc(path);
            _spyro2MusicDisc = (path, disc);
            return disc;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    private async Task ChooseSpyro2MusicDiscAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Select your Spyro 2: Ripto's Rage! (USA) disc image (.bin)",
            AllowMultiple = false
        });
        string? picked = files.FirstOrDefault()?.Path.LocalPath;
        if (picked == null) return;
        try
        {
            string bin = DiscImageLocator.ResolveImagePath(picked);
            await Task.Run(() => Spyro2DiscLocator.Configure(_workspace, bin));
            _spyro2MusicDisc = null;
            if (_currentLevel != null) RefreshLevelMusicEditor(_currentLevel);
            _levelMusicDetails.Text += "\nSpyro 2 disc found: its songs are ready for Create BIN.";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _levelMusicDetails.Text += "\n" + ex.Message;
        }
    }

    /// <summary>For tests: the open level's picker entries and why the greyed ones can't come in.</summary>
    internal IReadOnlyDictionary<int, string> MusicUnavailableForTesting => _musicUnavailable;
}
