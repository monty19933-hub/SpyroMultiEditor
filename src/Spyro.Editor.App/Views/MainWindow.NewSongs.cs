using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Brand-new songs (<see cref="NewSong"/>) on the three tabs: Look › Music › "Make a new song…" (a mood, how busy, another
/// one, the seed, a listen, a WAV file, used in the open level and taken back), and the mood a level made at random wants. A
/// project keeps a song as its number and Create BIN makes it again from the music on the user's own discs.</summary>
public partial class MainWindow
{
    /// <summary>Tests: the games whose discs are there and what the songs' sounds are read from (null: the user's discs).</summary>
    internal static Func<(NewSongGame Games, INewSongSource Source)>? NewSongSoundsForTesting;
    /// <summary>Tests: where "Save as WAV…" writes (null: the user is asked).</summary>
    internal static Func<string?>? NewSongWaveForTesting;
    internal const string MakeNewSongText = "Make a new song…", SongBeforeText = "Put Back the Song Before";
    /// <summary>How many of the songs heard in the window can be gone back to, and how many of them stay ready to play.</summary>
    internal const int NewSongsKept = 12, NewSongsReady = 5;
    internal const string MakeNewSongTip = "A song nobody has heard, made from a number with the sounds in the music on your own discs. Listen to it here, try another, and use it in this level.";

    /// <summary>What a level played before it was given a brand-new song (taken back by "Put Back the Song Before").</summary>
    private readonly record struct SongBefore(EditorGame Game, string Level, int? Own, int? Other);
    private readonly List<SongBefore> _songsBefore = [];

    /// <summary>The discs whose music brand-new songs can take their sounds from.</summary>
    private (string? Spyro1, string? Spyro2, string? Yotd) NewSongDiscPaths()
    {
        var others = YotdOtherDiscs();
        string yotd = _yotdSource?.Disc?.ImagePath ?? RandomLevelYearOfTheDragonDisc();
        return (others.Spyro1Image, others.Spyro2Image, yotd.Length > 0 ? yotd : null);
    }

    /// <summary>The games whose music brand-new songs can take their sounds from now.</summary>
    internal NewSongGame NewSongGames()
    {
        if (NewSongSoundsForTesting != null) return NewSongSoundsForTesting().Games;
        var (spyro1, spyro2, yotd) = NewSongDiscPaths();
        return (spyro1 != null ? NewSongGame.Spyro1 : 0) | (spyro2 != null ? NewSongGame.Spyro2 : 0) | (yotd != null ? NewSongGame.YearOfTheDragon : 0);
    }

    /// <summary>The Music row's games whose discs are there (all that are there, when none is ticked or there is no mix).</summary>
    internal NewSongGame NewSongGames(RandomSources? sources)
    {
        var available = NewSongGames();
        var asked = sources == null ? available : (NewSongGame)(int)sources.Music & available;
        return asked == NewSongGame.None ? available : asked;
    }

    private INewSongSource OpenNewSongSounds()
    {
        Avalonia.Threading.Dispatcher.UIThread.VerifyAccess();   // the discs' paths are the window's
        if (NewSongSoundsForTesting != null) return NewSongSoundsForTesting().Source;
        var (spyro1, spyro2, yotd) = NewSongDiscPaths();
        return new NewSongDiscs(spyro1, spyro2, yotd);
    }

    /// <summary>What the "Make a new song…" window is for: a level, the mood that suits it, the song it plays, why a song can't come
    /// in (null: it can) and how it is given.</summary>
    internal sealed record NewSongPlace(string Level, NewSongMood Mood, int? Playing, Func<NewSong, string?> Problem);

    /// <summary>The Music card's "Make a new song…" with, once one was used in the level, the way back.</summary>
    private Control NewSongButtons(string prefix, Func<Task> make, bool canPutBack, Action putBack, string? refusal = null)
    {
        var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var button = NewAsyncButton(MakeNewSongText, make);
        button.Name = prefix + "NewSong";
        button.IsEnabled = refusal == null;
        ToolTip.SetTip(button, refusal ?? MakeNewSongTip);
        ToolTip.SetShowOnDisabled(button, true);
        row.Children.Add(button);
        if (canPutBack)
        {
            var back = NewButton(SongBeforeText, putBack);
            back.Name = prefix + "SongBefore";
            ToolTip.SetTip(back, "Takes the new song back: the level plays what it played before.");
            row.Children.Add(back);
        }
        return row;
    }

    private bool HasSongBefore(EditorGame game, string level) => _songsBefore.Any(b => b.Game == game && b.Level == level);

    private void RememberSong(SongBefore before)
    {
        _songsBefore.Add(before);
        if (_songsBefore.Count > 60) _songsBefore.RemoveAt(0);
    }

    private SongBefore? TakeSongBefore(EditorGame game, string level)
    {
        int at = _songsBefore.FindLastIndex(b => b.Game == game && b.Level == level);
        if (at < 0) return null;
        var before = _songsBefore[at];
        _songsBefore.RemoveAt(at);
        return before;
    }

    /// <summary>The window: a mood, how busy, the seed (or another one), whose sounds; the song played, saved as a WAV file, or used
    /// in the level. Null: closed without using one.</summary>
    internal async Task<NewSong?> ShowNewSongAsync(NewSongPlace place)
    {
        var available = NewSongGames();
        if (available == NewSongGame.None)
        {
            await ShowConfirmationAsync("NewSongNoDisc", "Make a new song", "Open a Spyro disc first",
                "A new song is made with the sounds in the music on your own discs. Open your Spyro the Dragon, Spyro 2 or Year of the Dragon disc on its tab, then make a song.", "OK");
            return null;
        }
        var now = place.Playing is int playing ? NewSong.Of(playing) : null;
        var random = new Random();
        var mood = new ComboBox { Name = "NewSongMood", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = Enum.GetValues<NewSongMood>().Select(NewSong.MoodName).ToArray(), SelectedIndex = (int)(now?.Mood ?? place.Mood) };
        ToolTip.SetTip(mood, $"What kind of place the song is for. {NewSong.MoodName(place.Mood)} suits {place.Level}.");
        var energy = new ComboBox { Name = "NewSongEnergy", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = Enum.GetValues<NewSongEnergy>().Select(NewSong.EnergyName).ToArray(), SelectedIndex = (int)(now?.Energy ?? NewSongEnergy.Medium) };
        ToolTip.SetTip(energy, "How fast and busy the song is.");
        var seed = new TextBox { Name = "NewSongSeed", Width = 96, MaxLength = 5, VerticalContentAlignment = VerticalAlignment.Center, Text = (now?.Seed ?? random.Next(1, NewSong.Seeds)).ToString() };
        ToolTip.SetTip(seed, "The song's number, 0 to 99,999. The same number, mood and sounds always make the same song, so you can write one down and make it again.");
        var another = NewButton("Another One"); another.Name = "NewSongAnother";
        ToolTip.SetTip(another, "Rolls a new number: a different song in the same mood. While one plays, the new one plays at once.");
        var back = NewButton("The One Before"); back.Name = "NewSongBack"; back.IsEnabled = false;
        ToolTip.SetTip(back, "Skipped past one you liked? Goes back to the song you heard before this one and plays it.");
        ToolTip.SetShowOnDisabled(back, true);
        var heardList = new ComboBox { Name = "NewSongHeard", HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "The songs you listen to are kept here", IsEnabled = false };
        ToolTip.SetTip(heardList, $"The last {NewSongsKept} songs you listened to, newest first. Pick one to hear it again.");
        NewSongGame[] every = [NewSongGame.Spyro1, NewSongGame.Spyro2, NewSongGame.YearOfTheDragon];
        var games = every.Where(g => available.HasFlag(g)).ToList();
        var from = games.Select(g => new CheckBox { Name = "NewSongFrom" + g, Content = NewSongDiscs.GameName(g), IsChecked = now == null || now.Sounds.HasFlag(g) || (now.Sounds & available) == 0, Tag = g }).ToList();
        foreach (var box in from)
            ToolTip.SetTip(box, "Drums, basses, pianos and the rest are picked out of the music on this disc. At least one game stays ticked.");
        // The games whose discs aren't open are listed too: with them the same number gives another song.
        CheckBox SoundsOf(NewSongGame g)
        {
            if (from.Find(b => (NewSongGame)b.Tag! == g) is { } open) return open;
            var closedDisc = new CheckBox { Name = "NewSongWithout" + g, Content = $"{NewSongDiscs.GameName(g)} (its disc isn't open)", IsChecked = false, IsEnabled = false };
            ToolTip.SetTip(closedDisc, $"Open your {NewSongDiscs.GameName(g)} disc on its own tab to add its sounds. The same song number then makes a different song.");
            ToolTip.SetShowOnDisabled(closedDisc, true);
            return closedDisc;
        }
        // Which games to open, and why it matters; the level's own song, when it needs one of them, comes first (Refresh).
        var missing = NewSongGame.All & ~available;
        bool oneMissing = every.Count(g => missing.HasFlag(g)) == 1;
        var missingNote = Spyro2Line(missing == NewSongGame.None ? "" : $"Open {NewSongDiscs.GameNames(missing)} on {(oneMissing ? "its tab" : "their tabs")} to add {(oneMissing ? "its" : "their")} sounds. "
            + $"The same song number makes a different song without {(oneMissing ? "it" : "them")}.", true);
        missingNote.Name = "NewSongMissing"; missingNote.IsVisible = missing != NewSongGame.None;
        string? itsOwn = now != null && NewSongDiscs.Missing(now, available) != null
            ? $"{place.Level} plays {now.Title} with sounds from {NewSongDiscs.GameNames(now.Sounds & missing)} too. To hear it as it is, open {(every.Count(g => (now.Sounds & missing).HasFlag(g)) == 1 ? "that game on its tab" : "those games on their tabs")} first: made here now, this number is a different song."
            : null;
        var length = Spyro2Line("", true); length.Name = "NewSongLength";
        var play = NewButton("Play"); play.Name = "NewSongPlay"; play.MinWidth = 90;
        ToolTip.SetTip(play, "Makes the song and plays it here, twice through and to its end, where it fades away as the games' own songs do.");
        var save = NewButton("Save as WAV…"); save.Name = "NewSongSave";
        ToolTip.SetTip(save, "Saves the song as a sound file (once through, to its end, where it fades away as the games' own songs do).");
        var status = new TextBlock { Name = "NewSongStatus", TextWrapping = TextWrapping.Wrap, FontSize = 12, MinHeight = 34 };
        var use = NewButton("Use in " + place.Level); use.Name = "NewSongUse";
        StyleModernPrimaryButton(use, ModernBlue, Math.Max(132, use.Content!.ToString()!.Length * 9 + 28));
        var cancel = NewButton("Cancel"); cancel.Name = "NewSongCancel"; cancel.IsCancel = true;
        // One height, no margins of their own and the words in the middle, so that every row lines up.
        foreach (var button in new[] { another, back, play, save, cancel, use })
        {
            button.Margin = default; button.MinHeight = 36;
            button.VerticalAlignment = VerticalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
        }

        static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Width = 96 };
        static StackPanel Row(params Control[] parts) { var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; r.Children.AddRange(parts); return r; }
        DockPanel Wide(string label, Control box) { var text = Label(label); DockPanel.SetDock(text, Dock.Left); return new DockPanel { Children = { text, box } }; }
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12, Children =
        {
            new TextBlock { Text = "Make a new song", FontSize = 20, FontWeight = FontWeight.SemiBold },
            new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 20, Text = "A song nobody has heard, made with the sounds in the music on your own discs. Listen, try another, and use the one you like." },
            Wide("Mood", mood), Wide("How busy", energy), Row(Label("Song number"), seed, another, back), Wide("Heard so far", heardList),
        } };
        var sounds = new StackPanel { Spacing = 2 };
        sounds.Children.AddRange(every.Select(SoundsOf));
        var soundsLabel = Label("Sounds from"); soundsLabel.VerticalAlignment = VerticalAlignment.Top; soundsLabel.Margin = new Thickness(0, 6, 0, 0);
        content.Children.Add(Row(soundsLabel, sounds));
        content.Children.Add(missingNote);
        content.Children.Add(length);
        content.Children.Add(Row(play, save));
        content.Children.Add(status);
        var actions = Row(cancel, use);
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        content.Children.Add(actions);
        var dialog = new Window { Name = "NewSongDialog", Title = "Make a new song", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };

        using var player = SongPlayers.New();
        string folder = Path.Combine(Path.GetTempPath(), "spyro-new-song-" + Guid.NewGuid().ToString("N"));
        INewSongSource? source = null;
        CancellationTokenSource? making = null;
        bool closed = false;
        int listens = 0;
        NewSong? last = null;
        List<NewSong> heard = [];                       // oldest first
        List<(NewSong Song, string File)> ready = [];    // the last few as sound files
        bool showing = false;

        NewSong? Read() => int.TryParse(seed.Text?.Trim(), out int number) && number is >= 0 and < NewSong.Seeds
            ? new(number, (NewSongMood)Math.Max(0, mood.SelectedIndex), (NewSongEnergy)Math.Max(0, energy.SelectedIndex),
                from.Where(b => b.IsChecked == true).Aggregate(NewSongGame.None, (m, b) => m | (NewSongGame)b.Tag!)) : null;
        void Stop()
        {
            making?.Cancel();
            making = null;
            player.Stop();
            play.Content = "Play";
        }
        string Told(NewSong song) => $"{song.Title}, {NewSong.EnergyName(song.Energy).ToLowerInvariant()}"
            + (from.Count > 1 && song.Sounds != available ? $" ({string.Join(" and ", games.Where(g => song.Sounds.HasFlag(g)).Select(NewSongDiscs.GameName))})" : "");
        // The song heard before the one shown (one typed in or rolled but not heard: the last one heard).
        NewSong? Before() => Read() is { } song && heard.IndexOf(song) is var at && at >= 0 ? at > 0 ? heard[at - 1] : null : heard.Count > 0 ? heard[^1] : null;
        void Refresh()
        {
            var song = Read();
            back.IsEnabled = Before() != null;
            showing = true;
            heardList.ItemsSource = Enumerable.Reverse(heard).Select(Told).ToArray();
            heardList.SelectedIndex = song == null || !heard.Contains(song) ? -1 : heard.Count - 1 - heard.IndexOf(song);
            heardList.IsEnabled = heard.Count > 0;
            showing = false;
            string? problem = song == null ? "Type a song number from 0 to 99,999, or press Another One." : place.Problem(song);
            length.Text = song == null ? "" : $"{song.Title}: {CustomMusicSlots.Length(NewSongMaker.Sectors(song))}, then it starts again by itself.";
            use.IsEnabled = problem == null;
            play.IsEnabled = save.IsEnabled = song != null;
            status.Text = problem == null ? song!.Seed == now?.Seed && song.Mood == now.Mood && song.Energy == now.Energy ? itsOwn ?? "" : "" : song == null ? problem : $"It can't be used in {place.Level}. {problem}";
        }
        // The song in sound, made off the window's thread (about a second); null when another was asked for meanwhile.
        async Task<NewSongTake?> SoundOf(NewSong song)
        {
            making?.Cancel();
            var mine = making = new CancellationTokenSource();
            var sounds = source ??= OpenNewSongSounds();   // (which discs: the window's thread knows)
            try { return await Task.Run(() => NewSongMaker.Take(song, sounds, mine.Token), mine.Token) is var sound && !mine.IsCancellationRequested && !closed ? sound : null; }
            catch (OperationCanceledException) { return null; }
        }
        async Task Listen()
        {
            if (Read() is not { } song) return;
            player.Stop();
            play.Content = "Stop";
            try
            {
                string? file = ready.Find(r => r.Song == song).File;
                if (file == null)
                {
                    status.Text = "Making the song…";
                    if (await SoundOf(song) is not { } take) return;
                    string made = file = Path.Combine(folder, $"{++listens}.wav");
                    await Task.Run(() =>
                    {
                        Directory.CreateDirectory(folder);
                        // (A little quieter than the disc has it, as music players play it.)
                        short[] quiet = Array.ConvertAll(NewSongMaker.Play(song, take, times: 2), s => (short)(s * 7 / 10));
                        using var to = File.Create(made);
                        NewSongMaker.WriteWave(to, quiet);
                    });
                    if (closed) return;
                    ready.Add((song, made));
                }
                else making ??= new CancellationTokenSource();
                if (closed || Read() != song || (string?)play.Content != "Stop") return;
                if (player.Play(file) is { } cannot) { play.Content = "Play"; status.Text = cannot; return; }
                if (!heard.Contains(song)) heard.Add(song);
                if (heard.Count > NewSongsKept) heard.RemoveAt(0);
                for (; ready.Count > NewSongsReady && ready[0].Song != song; ready.RemoveAt(0)) File.Delete(ready[0].File);
                Refresh();
                if (status.Text.Length == 0) status.Text = $"Playing {song.Title}, twice through.";
                EditorDiagnostics.RecordAction("New song played", song.Name);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                play.Content = "Play";
                status.Text = "The song could not be made: " + e.Message;
            }
        }
        // Another song while one plays: the new one plays at once (not while a number is being typed).
        async Task Changed(bool typing = false)
        {
            var song = Read();
            if (showing || song == last) return;
            last = song;
            bool listening = (string?)play.Content == "Stop";
            Stop();
            Refresh();
            if (listening && !typing) await Listen();
        }
        // One of the songs heard, played again.
        async Task Again(NewSong song)
        {
            Stop();
            showing = true;
            mood.SelectedIndex = (int)song.Mood; energy.SelectedIndex = (int)song.Energy; seed.Text = song.Seed.ToString();
            foreach (var box in from) box.IsChecked = song.Sounds.HasFlag((NewSongGame)box.Tag!);
            showing = false;
            last = Read();
            Refresh();
            await Listen();
        }
        back.Click += async (_, _) => { if (Before() is { } song) await Again(song); };
        heardList.SelectionChanged += async (_, _) =>
        {
            if (!showing && heardList.SelectedIndex is >= 0 and var at && at < heard.Count && heard[heard.Count - 1 - at] is var song && song != Read()) await Again(song);
        };
        mood.SelectionChanged += async (_, _) => await Changed();
        energy.SelectionChanged += async (_, _) => await Changed();
        seed.TextChanged += async (_, _) => await Changed(typing: true);
        foreach (var box in from)
            box.IsCheckedChanged += async (_, _) =>
            {
                if (showing) return;
                if (from.All(b => b.IsChecked != true)) { box.IsChecked = true; return; }
                await Changed();
            };
        another.Click += async (_, _) =>
        {
            seed.Text = random.Next(1, NewSong.Seeds).ToString();
            await Changed();
        };
        play.Click += async (_, _) =>
        {
            if ((string?)play.Content == "Stop") { Stop(); Refresh(); }
            else await Listen();
        };
        player.Ended += () => Dispatcher.UIThread.Post(() => { if (!closed && !player.Playing && making != null) { play.Content = "Play"; Refresh(); } });
        save.Click += async (_, _) =>
        {
            if (Read() is not { } song) return;
            Stop();
            string? to = NewSongWaveForTesting?.Invoke();
            if (NewSongWaveForTesting == null)
                to = (await dialog.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "Save the song as a WAV file", DefaultExtension = "wav", FileTypeChoices = [new("WAV sound") { Patterns = ["*.wav"] }],
                    SuggestedFileName = $"{NewSong.MoodName(song.Mood)} {song.Seed} ({NewSong.EnergyName(song.Energy).ToLowerInvariant()}).wav",
                }))?.TryGetLocalPath();
            if (to == null || closed) return;
            status.Text = "Making the song…";
            try
            {
                if (await SoundOf(song) is not { } take) return;
                await Task.Run(() => { using var file = File.Create(to); NewSongMaker.WriteWave(file, NewSongMaker.Play(song, take, times: 1)); });
                status.Text = $"Saved {to}";
                EditorDiagnostics.RecordAction("New song saved as WAV", song.Name);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { status.Text = "The song could not be saved: " + e.Message; }
        };
        NewSong? answer = null;
        cancel.Click += (_, _) => dialog.Close();
        use.Click += (_, _) => { answer = Read(); dialog.Close(); };
        dialog.Closed += (_, _) =>
        {
            closed = true;
            making?.Cancel();
            player.Stop();
            try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        };
        last = Read();
        Refresh();
        await dialog.ShowDialog(this);
        return answer;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Spyro the Dragon's tab.

    internal const string OwnLevelNoNewSong = "A level of your own (the New Level or a level of your new world) plays Spyro the Dragon's own tracks only: make a level in place of one of the game's to give it a new song.";

    /// <summary>Why the open level can't be given a brand-new song at all (null: it can).</summary>
    private string? NewSongRefusal() => _currentLevel == null ? "Open a level first." : _freshSceneDocument is { TargetBinding: null } ? OwnLevelNoNewSong
        : _freshSceneDocument == null && UnusedLevel65BlankLevelLabProfileRegistry.IsLabLevel(_currentLevel) ? "This level's music can't be changed." : null;

    internal async Task MakeNewSongForLevelAsync()
    {
        if (_currentLevel is not { } level || NewSongRefusal() != null) return;
        var song = await ShowNewSongAsync(new(level.DisplayName, NewSongChooser.MoodOf(null, _freshSceneDocument?.Name, level.DisplayName, level.Key), CurrentLevelTrack(),
            s => CustomMusicSlots.WhyNot(MusicTrackCatalog.New(s), ForeignSongsInProject(level.Key), null, CustomMusicSlots.Freed(ProjectMusic(level.Key)))));
        if (song == null || _currentLevel?.Key != level.Key) return;
        await GiveLevelSongAsync(song.TrackId);
        EditorDiagnostics.RecordAction("New song used", $"{level.DisplayName}: {song.Name}");
    }

    /// <summary>The track the open level plays: the scene's, the saved one, or its own.</summary>
    private int? CurrentLevelTrack() => _freshSceneDocument is { } scene ? scene.MusicTrack
        : _currentLevel == null ? null : LevelMusicEditStore.Load(_workspace.RootPath, _currentLevel)?.SelectedTrackId ?? MusicTrackCatalog.GetNativeTrackId(_currentLevel);

    /// <summary>Gives the open level a track as Look › Music's own button does, keeping what it played before.</summary>
    private async Task GiveLevelSongAsync(int track, bool remember = true)
    {
        if (_currentLevel is not { } level || CurrentLevelTrack() is not int before || MusicTrackCatalog.FindAny(track) is not { } entry) return;
        _levelMusicTrackBox.ItemsSource = MusicChoices(ownOnly: false, _freshSceneDocument?.TargetBinding?.LevelKey ?? level.Key, extra: track);
        _levelMusicTrackBox.SelectedItem = entry;
        await SaveLevelMusicPlanAsync();
        if (CurrentLevelTrack() != track) return;
        if (remember && track != before) RememberSong(new(EditorGame.Spyro1, level.Key, before, null));
        RefreshLevelMusicEditor(level);
        _statusText.Text = $"{level.DisplayName} plays {entry.DisplayName} in your game.";
    }

    /// <summary>Takes the open level's last brand-new song back. False: there is none to take back.</summary>
    internal async Task<bool> PutBackLevelSongAsync()
    {
        if (_currentLevel is not { } level || TakeSongBefore(EditorGame.Spyro1, level.Key) is not { Own: int track }) return false;
        await GiveLevelSongAsync(track, remember: false);
        return true;
    }

    /// <summary>The music of the game this project makes as far as Look › Music knows it: what each level given music plays (level
    /// <paramref name="givenKey"/> counted as given some) and what the user's own levels play.</summary>
    private SpyroGameMusic ProjectMusic(string? givenKey = null)
    {
        string root = _workspace.RootPath;
        Dictionary<int, int> levels = [];
        List<int> also = [];
        foreach (var level in _retailCatalog.Levels)
        {
            try
            {
                int index = MusicTrackCatalog.GetLevelIndex(level);
                if (string.Equals(level.Key, givenKey, StringComparison.OrdinalIgnoreCase)) levels[index] = int.MaxValue;
                else if (level.LevelId is >= 10 and <= 64 && SceneMusicTrack(SceneDocumentStore.PathForTarget(root, level.Key)) is { } built) levels[index] = built;
                else if (LevelMusicEditStore.Load(root, level) is { } plan) levels[index] = plan.SelectedTrackId;
            }
            catch (InvalidOperationException) { }   // a level without a music slot of its own
        }
        IEnumerable<string> own = ["authored65", NewWorldDocument.KeyFor(NewWorldDocument.Homeworld), .. NewWorldDocument.LevelSlots.Select(NewWorldDocument.KeyFor)];
        foreach (string key in own) if (SceneMusicTrack(SceneDocumentStore.PathForTarget(root, key)) is { } track) also.Add(track);
        return new(levels, also);
    }

    /// <summary>Why Spyro 2 or Year of the Dragon has no place left for a new song, and what to do about it. (Each of their levels
    /// given other music leaves its own song's place free, unless something else still plays that song.)</summary>
    private static string NoSongPlace(IEnumerable<(int? Track, string Level)> others)
    {
        var given = others.Where(o => o.Track != null).GroupBy(o => o.Track!.Value)
            .Select(g => $"{MusicTrackCatalog.FindAny(g.Key)?.DisplayName.Replace(" (brand-new)", "") ?? "a song"} in {string.Join(" and ", g.Select(o => o.Level))}").ToList();
        string why = given.Count == 0 ? "There is no place for a new song in this game yet"
            : $"Every place for a new song in this game is taken ({string.Join(", ", given.Take(3))}{(given.Count > 3 ? $" and {given.Count - 3} more" : "")})";
        return $"{why}. To free one, give another level the song of a different level of this game. Or type the number of a song another level has: levels can share a song.";
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The Spyro 2 tab.

    internal async Task MakeSpyro2NewSongAsync()
    {
        if (CurrentSpyro2Level() is not { } level || level.IsExtraPlace) return;
        var song = await ShowNewSongAsync(new(Spyro2NameOf(_spyro2Level!), NewSongChooser.MoodOf(null, level.Name), Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level), s =>
        {
            var trial = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
            try { Spyro2LookEditing.SetSpyro1Song(trial, level, s.TrackId); return null; }
            catch (InvalidDataException) { return NoSongPlace(Spyro2Levels.All.Where(l => l.Index != level.Index).Select(l => (Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, l), l.Name))); }
        }));
        if (song == null || CurrentSpyro2Level()?.Index != level.Index) return;
        var before = SongBeforeOf(level);
        try { Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, song.TrackId); }
        catch (InvalidDataException e) { _spyro2Status.Text = e.Message; return; }
        RememberSong(before);
        Spyro2Changed();
        RefreshSpyro2Panels();
        EditorDiagnostics.RecordAction("Spyro 2: new song used", $"{level.Name}: {song.Name}");
        _spyro2Status.Text = $"{Spyro2NameOf(_spyro2Level!)} plays {song.Name} in your game.";
    }

    private SongBefore SongBeforeOf(Spyro2Level level) =>
        new(EditorGame.Spyro2, level.Index.ToString(), Spyro2LookEditing.SongOf(_spyro2Edits, level), Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, level));

    internal void PutBackSpyro2Song()
    {
        if (CurrentSpyro2Level() is not { } level || TakeSongBefore(EditorGame.Spyro2, level.Index.ToString()) is not { } before) return;
        try
        {
            if (before.Other is int other) Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, other);
            else Spyro2LookEditing.SetSong(_spyro2Edits, level, before.Own == Spyro2Music.ReleaseLevelSongs[level.TemplateIndex] ? null : before.Own);
            _spyro2Status.Text = $"{Spyro2NameOf(_spyro2Level!)} plays the song it played before.";
        }
        catch (InvalidDataException e) { _spyro2Status.Text = e.Message; }
        Spyro2Changed();
        RefreshSpyro2Panels();
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The Year of the Dragon tab (its Undo takes a song back too).

    internal async Task MakeYotdNewSongAsync(YearOfTheDragonLevel level)
    {
        var song = await ShowNewSongAsync(new(level.Name, NewSongChooser.MoodOf(null, level.Name), _yotdEdits.LookOf(level.Index)?.OtherSong, s =>
        {
            var trial = YotdEdits.FromJson(_yotdEdits.ToJson());
            try { YearOfTheDragonSongs.SetOtherSong(trial, level, s.TrackId); return null; }
            catch (InvalidDataException) { return NoSongPlace(YearOfTheDragonLevels.All.Where(l => l.Index != level.Index).Select(l => (_yotdEdits.LookOf(l.Index)?.OtherSong, l.Name))); }
        }));
        if (song == null || _yotdArea?.Level != level.Index) return;
        var before = new SongBefore(EditorGame.YearOfTheDragon, level.Index.ToString(), YearOfTheDragonSongs.SongOf(_yotdEdits, level.Index), _yotdEdits.LookOf(level.Index)?.OtherSong);
        if (!ChangeYotdSong(level, edits => YearOfTheDragonSongs.SetOtherSong(edits, level, song.TrackId), $"{level.Name} plays {song.Name} in your game.")) return;
        RememberSong(before);
        EditorDiagnostics.RecordAction("Year of the Dragon: new song used", $"{level.Name}: {song.Name}");
        RefreshYotdPanels();
    }

    internal void PutBackYotdSong(YearOfTheDragonLevel level)
    {
        if (TakeSongBefore(EditorGame.YearOfTheDragon, level.Index.ToString()) is not { } before) return;
        ChangeYotdSong(level, edits =>
        {
            if (before.Other is int other) YearOfTheDragonSongs.SetOtherSong(edits, level, other);
            else if (before.Own is int own) YearOfTheDragonSongs.SetSong(edits, level, own);
        }, $"{level.Name} plays the song it played before.");
        RefreshYotdPanels();
    }

    private bool ChangeYotdSong(YearOfTheDragonLevel level, Action<YotdEdits> change, string said)
    {
        string before = _yotdEdits.ToJson();
        try { change(_yotdEdits); }
        catch (InvalidDataException e) { _yotdStatus.Text = e.Message; return false; }
        PushYotdUndo(new(before));
        YotdChanged();
        RefreshYotdActions();
        _yotdStatus.Text = said;
        return true;
    }
}
