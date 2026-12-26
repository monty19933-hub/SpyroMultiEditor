using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 tab's Look › Music: Spyro 2's 38 songs and Spyro the Dragon's 48 under a heading each; one of
/// Spyro the Dragon's that can't come in is greyed with the reason (its disc not open, the disc too full, no song place
/// left).</summary>
public partial class MainWindow
{
    /// <summary>A row of the Spyro 2 song list: a heading, a Spyro 2 song or a Spyro the Dragon track.</summary>
    internal sealed record Spyro2SongChoice(string Text, int? Song, int? Spyro1Track, string? Unavailable);

    /// <summary>The rows of the song list for <paramref name="level"/>, with why each greyed one can't come in.</summary>
    internal IReadOnlyList<Spyro2SongChoice> Spyro2SongChoices(Spyro2Level level)
    {
        List<Spyro2SongChoice> rows = [new("Spyro 2: Ripto's Rage!", null, null, "a heading")];
        rows.AddRange(Spyro2Look.Songs.Select(s => new Spyro2SongChoice($"{s.Name}  ({s.Seconds / 60:0}:{s.Seconds % 60:00})", s.Number, null, null)));
        rows.Add(new("Spyro the Dragon", null, null, "a heading"));
        bool disc = Spyro2Spyro1Library() != null;
        foreach (int track in Spyro2Look.Spyro1Songs)
        {
            string? why = null;
            if (!disc) why = "It is copied from your Spyro the Dragon (USA) disc: open that on Spyro the Dragon's tab first.";
            else if (Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level) != track)
            {
                var trial = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
                var look = trial.For(level).EnsureLook();
                look.Song = null; look.Spyro1Song = track;
                why = Spyro2SongsFromSpyro1.Plan(trial).Problem;
            }
            rows.Add(new($"{Spyro1Music.Name(track)} (Spyro the Dragon)  ({Spyro1Music.Length(track)})", null, track, why));
        }
        // Year of the Dragon's level songs, copied from its disc onto the end of the Spyro 2 disc as Spyro the Dragon's are.
        rows.Add(new("Spyro: Year of the Dragon", null, null, "a heading"));
        bool yotd = RandomLevelYearOfTheDragonDisc().Length > 0;
        foreach (var y in YearOfTheDragonDisc.LevelSongs)
        {
            string? why = null;
            if (!yotd) why = "It is copied from your Spyro: Year of the Dragon disc: choose it first (Create ▾ › New Level from Spyro: Year of the Dragon… › Choose Year of the Dragon disc… on Spyro the Dragon's tab).";
            else if (Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level) != y.TrackId)
            {
                var trial = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
                var look = trial.For(level).EnsureLook();
                look.Song = null; look.Spyro1Song = y.TrackId;
                why = Spyro2SongsFromSpyro1.Plan(trial).Problem;
            }
            rows.Add(new($"{y.Name} (Year of the Dragon)  ({Spyro2SongsFromSpyro1.SongLength(y.TrackId)})", null, y.TrackId, why));
        }
        // The brand-new songs the game's levels play ("Make a new song…" makes more).
        var made = Spyro2Levels.All.Select(l => Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, l)).OfType<int>().Where(NewSong.IsNew).Distinct().Order().ToList();
        if (made.Count > 0) rows.Add(new(MusicTrackCatalog.NewSongs, null, null, "a heading"));
        foreach (int track in made)
        {
            string? why = NewSongDiscs.Missing(NewSong.Of(track)!, NewSongGames());
            if (why == null && Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level) != track)
            {
                var trial = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
                var look = trial.For(level).EnsureLook();
                look.Song = null; look.Spyro1Song = track;
                why = Spyro2SongsFromSpyro1.Plan(trial).Problem;
            }
            rows.Add(new($"{Spyro2SongsFromSpyro1.SongName(track)}  ({Spyro2SongsFromSpyro1.SongLength(track)})", null, track, why));
        }
        return rows;
    }

    private void AddSpyro2SongControls(StackPanel panel, Spyro2Level level)
    {
        panel.Children.Add(ModernSectionHeading("Music"));
        var rows = Spyro2SongChoices(level);
        var song = new ComboBox { Name = "Spyro2Song", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var row in rows)
        {
            bool heading = row.Song == null && row.Spyro1Track == null;
            object content = heading ? new TextBlock { Text = row.Text, FontWeight = FontWeight.SemiBold, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(72, 81, 92)) }
                : row.Unavailable == null ? row.Text
                : new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = row.Text, Foreground = new SolidColorBrush(Color.FromRgb(140, 146, 154)) },
                        new TextBlock { Text = "Can't come in. " + row.Unavailable, FontSize = 11, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, Foreground = new SolidColorBrush(Color.FromRgb(150, 110, 60)) },
                    }
                };
            song.Items.Add(new ComboBoxItem { Content = content, IsEnabled = !heading && row.Unavailable == null, Tag = row });
        }
        int Current() => Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level) is { } track
            ? rows.ToList().FindIndex(r => r.Spyro1Track == track)
            : rows.ToList().FindIndex(r => r.Song == Spyro2LookEditing.SongOf(_spyro2Edits, level));
        song.SelectedIndex = Current();
        var note = Spyro2Line("", true);
        note.Name = "Spyro2SongNote";
        void Explain() => note.Text = Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level) is { } t
            ? NewSong.IsNew(t)
                ? $"Plays a brand-new song, {NewSong.Of(t)!.Title} ({Spyro2SongsFromSpyro1.SongLength(t)}): Create BIN makes it again from the music on your own discs and puts it where a song no level plays any more was."
            : Spyro2SongsFromSpyro1.IsYotd(t)
                ? $"Plays Year of the Dragon's {YearOfTheDragonDisc.SongOf(t)!.Name} ({Spyro2SongsFromSpyro1.SongLength(t)}): Create BIN copies it from your Year of the Dragon disc onto the end of the Spyro 2 disc, which grows by the song (a 74-minute CD-R holds 20 minutes more than the game)."
                : $"Plays Spyro the Dragon's {Spyro1Music.Name(t)} ({Spyro1Music.Length(t)}): Create BIN copies it from your Spyro the Dragon disc onto the end of the Spyro 2 disc, which grows by the song (a 74-minute CD-R holds 20 minutes more than the game)."
            : "Any of Spyro 2's songs, or one of Spyro the Dragon's or Year of the Dragon's (copied from its disc at Create BIN).";
        Explain();
        song.SelectionChanged += (_, _) =>
        {
            if (song.SelectedIndex < 0 || song.SelectedIndex == Current()) return;
            var chosen = rows[song.SelectedIndex];
            try
            {
                if (chosen.Unavailable != null) throw new InvalidDataException($"{chosen.Text} can't come in. {chosen.Unavailable}");
                if (chosen.Spyro1Track is { } track) Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, track);
                else if (chosen.Song is { } number)
                    Spyro2LookEditing.SetSong(_spyro2Edits, level, number == Spyro2Music.ReleaseLevelSongs[level.TemplateIndex] ? null : number);
                Spyro2Changed();
                _spyro2Status.Text = $"{Spyro2NameOf(_spyro2Level!)} plays {chosen.Text.Split("  (")[0]} in your game.";
            }
            catch (InvalidDataException e) { _spyro2Status.Text = e.Message; song.SelectedIndex = Current(); }
            Explain();
        };
        panel.Children.Add(song);
        panel.Children.Add(NewSongButtons("Spyro2", MakeSpyro2NewSongAsync, HasSongBefore(EditorGame.Spyro2, level.Index.ToString()), PutBackSpyro2Song,
            level.IsExtraPlace ? "A level of your extra homeworld plays Spyro 2's own songs only." : null));
        panel.Children.Add(note);
    }
}
