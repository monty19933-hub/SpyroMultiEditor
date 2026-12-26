using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Random Level window's Music list, with both games' songs under a heading each (as Look › Music has
/// them): on Spyro the Dragon's tab its own tracks, Spyro 2's 38 songs and the other games'; on the Spyro 2 tab Spyro 2's
/// songs and Spyro the Dragon's 48 tracks. A song that can't come in is listed greyed with the reason.</summary>
public partial class MainWindow
{
    /// <summary>A row of the Random Level window's Music list: the first ("the look's own" / "its own song"), a heading, a
    /// Spyro the Dragon track (<see cref="Track"/>: also a song from another game played from a free song place) or a
    /// Spyro 2 song (<see cref="Spyro2Song"/>); <see cref="Unavailable"/> says why a greyed one can't come in.</summary>
    internal sealed record RandomMusicRow(string Text, bool Heading, int? Track, int? Spyro2Song, string? Unavailable)
    {
        /// <summary>A brand-new song made from the level's seed, in the mood of what it looks like (MainWindow.NewSongs.cs).</summary>
        public bool NewSong { get; init; }
    }

    internal const string RandomLevelNewSongText = "Brand-new song (made from the seed)";
    private static RandomMusicRow NewSongRow(string? unavailable = null) => new(RandomLevelNewSongText, false, null, null, unavailable) { NewSong = true };

    /// <summary>The Year of the Dragon tab: its own songs, or a brand-new one.</summary>
    internal static IReadOnlyList<RandomMusicRow> RandomLevelYotdMusicRows(string level) => [new($"Its own ({level}'s songs)", false, null, null, null), NewSongRow()];

    /// <summary>Spyro the Dragon's tab: the rows for a level going in place of <paramref name="openKey"/> (null: a level
    /// of the user's own, the New Level or a world's level, which plays Spyro the Dragon's own tracks only).</summary>
    internal IReadOnlyList<RandomMusicRow> RandomLevelMusicRows(bool ownLevel, string? openKey)
    {
        if (!ownLevel) RefreshMusicAvailability(openKey);
        const string ownOnly = "A level of your own (the New Level or a level of your new world) plays Spyro the Dragon's own tracks only: put the level in place of one of the game's to give it this song.";
        List<RandomMusicRow> rows = [new("The look's own (picked by the seed)", false, null, null, null), NewSongRow(ownLevel ? OwnLevelNoNewSong : null)];
        foreach (var track in MusicTrackCatalog.GroupedPickerTracks)
        {
            if (track.IsHeading) { rows.Add(new(track.DisplayName, true, null, null, null)); continue; }
            string? why = track.CustomSlot == null ? null : ownLevel ? ownOnly : _musicUnavailable.GetValueOrDefault(track.TrackId);
            rows.Add(new(track.DisplayName, false, track.TrackId, null, why));
        }
        return rows;
    }

    /// <summary>The Spyro 2 tab: its own song, Spyro 2's songs and Spyro the Dragon's (greyed with the reason, as in
    /// Look › Music).</summary>
    internal IReadOnlyList<RandomMusicRow> RandomLevelSpyro2MusicRows(Spyro2Level level) =>
    [
        new("Its own song", false, null, null, null),
        NewSongRow(),
        .. Spyro2SongChoices(level).Select(r => new RandomMusicRow(r.Text, r.Song == null && r.Spyro1Track == null, r.Spyro1Track, r.Song, r.Song == null && r.Spyro1Track == null ? null : r.Unavailable)),
    ];

    /// <summary>Fills the window's Music list with <paramref name="rows"/> (headings and greyed songs can't be chosen),
    /// keeping the song chosen before when it is still there.</summary>
    private static void ShowRandomLevelMusic(ComboBox music, IReadOnlyList<RandomMusicRow> rows, RandomMusicRow? was)
    {
        music.Items.Clear();
        foreach (var row in rows)
        {
            object content = row.Heading
                ? new TextBlock { Text = row.Text, FontWeight = FontWeight.SemiBold, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(72, 81, 92)) }
                : row.Unavailable == null ? row.Text
                : new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = row.Text, Foreground = new SolidColorBrush(Color.FromRgb(140, 146, 154)) },
                        new TextBlock { Text = "Can't come in. " + row.Unavailable, FontSize = 11, TextWrapping = TextWrapping.Wrap, MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left,
                            Foreground = new SolidColorBrush(Color.FromRgb(150, 110, 60)) },
                    }
                };
            music.Items.Add(new ComboBoxItem { Content = content, IsEnabled = !row.Heading && row.Unavailable == null, Tag = row });
        }
        int keep = was == null ? -1 : rows.ToList().FindIndex(r => !r.Heading && r.Unavailable == null && r.Track == was.Track && r.Spyro2Song == was.Spyro2Song && r.NewSong == was.NewSong);
        music.SelectedIndex = keep >= 0 ? keep : 0;
    }

    /// <summary>The row chosen in the window's Music list (null: the first, its own).</summary>
    private static RandomMusicRow? ChosenRandomLevelMusic(ComboBox music) =>
        music.SelectedIndex > 0 && music.SelectedItem is ComboBoxItem { Tag: RandomMusicRow row } && !row.Heading && row.Unavailable == null ? row : null;

    /// <summary>Tests: the rows the last Random Level window listed under Music.</summary>
    internal IReadOnlyList<RandomMusicRow>? LastRandomLevelMusicRowsForTesting { get; private set; }
}
