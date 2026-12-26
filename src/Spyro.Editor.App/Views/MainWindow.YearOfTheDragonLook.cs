using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>The Year of the Dragon tab's Look › Music (and Look › Sky): the level's song from any of the three games under a
/// heading each (Year of the Dragon's own, Spyro the Dragon's, Spyro 2's), one that can't come in greyed with the reason (its
/// disc not open, no song place left, the 74-minute CD-R full), and the other games' discs Create BIN copies from.</summary>
public partial class MainWindow
{
    /// <summary>A row of the song list: a heading, one of Year of the Dragon's songs, or another game's.</summary>
    internal sealed record YotdSongChoice(string Text, int? Own, int? Other, string? Unavailable);

    /// <summary>Tests: the other games' discs (null: the ones the editor knows of).</summary>
    internal static Func<YotdOtherDiscs>? YotdOtherDiscsForTesting;

    /// <summary>The user's Spyro the Dragon (USA) and Spyro 2 (USA) discs, where the editor knows of them.</summary>
    internal YotdOtherDiscs YotdOtherDiscs()
    {
        if (YotdOtherDiscsForTesting != null) return YotdOtherDiscsForTesting();
        string? spyro1 = null, spyro2 = null;
        try { spyro1 = ResolveUniversalSourceDisc() is { Length: > 0 } p && File.Exists(p) ? p : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        try { spyro2 = _spyro2Source?.Disc?.ImagePath ?? ResolveSpyro2MusicDisc()?.ImagePath; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        return new(spyro1, spyro2);
    }

    /// <summary>The rows of the song list for <paramref name="level"/>, with why each greyed one can't come in.</summary>
    internal IReadOnlyList<YotdSongChoice> YotdSongChoices(YearOfTheDragonLevel level)
    {
        var discs = YotdOtherDiscs();
        string? Trial(Action<YotdEdits> change)
        {
            var trial = YotdEdits.FromJson(_yotdEdits.ToJson());
            try { change(trial); return null; }
            catch (InvalidDataException e) { return e.Message; }
        }
        List<YotdSongChoice> rows = [new("Spyro: Year of the Dragon", null, null, "a heading")];
        int own = YearOfTheDragonSongs.ReleaseLevelSongs[level.Index];
        foreach (var song in YearOfTheDragonSongs.OwnSongs.OrderBy(s => s.Number != own).ThenBy(s => s.LevelIndex))
        {
            bool current = _yotdEdits.LookOf(level.Index)?.OtherSong == null && YearOfTheDragonSongs.SongOf(_yotdEdits, level.Index) == song.Number;
            string? why = current ? null : Trial(t => YearOfTheDragonSongs.SetSong(t, level, song.Number));
            rows.Add(new($"{song.Name}{(song.Number == own ? " — its own" : "")}  ({CustomMusicSlots.Length(song.Sectors)})", song.Number, null, why));
        }
        void Others(string heading, IEnumerable<int> tracks, string? disc, string noDisc)
        {
            rows.Add(new(heading, null, null, "a heading"));
            foreach (int track in tracks)
            {
                string? why = disc == null ? noDisc
                    : _yotdEdits.LookOf(level.Index)?.OtherSong == track ? null
                    : Trial(t => YearOfTheDragonSongs.SetOtherSong(t, level, track));
                rows.Add(new($"{YearOfTheDragonSongs.SongName(track)}  ({YearOfTheDragonSongs.SongLength(track)})", null, track, why));
            }
        }
        Others("Spyro the Dragon", Enumerable.Range(0, Spyro1Music.Tracks), discs.Spyro1Image,
            "It is copied from your Spyro the Dragon (USA) disc: open that on Spyro the Dragon's tab first.");
        Others("Spyro 2: Ripto's Rage!", Spyro2Music.All.Select(s => MusicTrackCatalog.Spyro2TrackBase + s.Number), discs.Spyro2Image,
            "It is copied from your Spyro 2: Ripto's Rage! (USA) disc: open that on the Spyro 2 tab first.");
        // The brand-new songs the game's levels play ("Make a new song…" makes more).
        var made = YearOfTheDragonLevels.All.Select(l => _yotdEdits.LookOf(l.Index)?.OtherSong).OfType<int>().Where(NewSong.IsNew).Distinct().Order().ToList();
        if (made.Count > 0) rows.Add(new(MusicTrackCatalog.NewSongs, null, null, "a heading"));
        foreach (int track in made)
            rows.Add(new($"{YearOfTheDragonSongs.SongName(track)}  ({YearOfTheDragonSongs.SongLength(track)})", null, track, NewSongDiscs.Missing(NewSong.Of(track)!, NewSongGames())
                ?? (_yotdEdits.LookOf(level.Index)?.OtherSong == track ? null : Trial(t => YearOfTheDragonSongs.SetOtherSong(t, level, track)))));
        return rows;
    }

    /// <summary>Look › Music for the open level (its sub-areas play the level's song).</summary>
    private void AddYotdLookControls(StackPanel panel, YotdAreaRow area)
    {
        if (_yotdSource == null) return;
        var level = YearOfTheDragonLevels.All[area.Level];
        panel.Children.Add(ModernSectionHeading("Music"));
        var rows = YotdSongChoices(level);
        var song = new ComboBox { Name = "YotdSong", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var row in rows)
        {
            bool heading = row.Own == null && row.Other == null;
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
        int Current() => _yotdEdits.LookOf(level.Index)?.OtherSong is { } track
            ? rows.ToList().FindIndex(r => r.Other == track)
            : rows.ToList().FindIndex(r => r.Own == YearOfTheDragonSongs.SongOf(_yotdEdits, level.Index));
        song.SelectedIndex = Current();
        var note = Spyro2Line("", true);
        note.Name = "YotdSongNote";
        void Explain() => note.Text = (_yotdEdits.LookOf(level.Index)?.OtherSong is { } t
            ? NewSong.IsNew(t) ? $"Plays a brand-new song, {NewSong.Of(t)!.Title} ({YearOfTheDragonSongs.SongLength(t)}): Create BIN makes it again from the music on your own discs and puts it where a song no level plays any more was."
            : $"Plays {YearOfTheDragonSongs.SongName(t)} ({YearOfTheDragonSongs.SongLength(t)}): Create BIN copies it from that game's disc onto the end of the Year of the Dragon disc, which grows (a 74-minute CD-R holds about 11 minutes more than the game: up to 8 songs from the other games, more only when short ones can share)."
            : "Any of Year of the Dragon's songs, or one of Spyro the Dragon's or Spyro 2's (copied from its disc at Create BIN).")
            + (area.Main ? "" : $" {area.LevelName}'s sub-areas play the level's song.");
        Explain();
        song.SelectionChanged += (_, _) =>
        {
            if (song.SelectedIndex < 0 || song.SelectedIndex == Current()) return;
            var chosen = rows[song.SelectedIndex];
            try
            {
                if (chosen.Unavailable != null) throw new InvalidDataException($"{chosen.Text.Split("  (")[0]} can't come in. {chosen.Unavailable}");
                var before = _yotdEdits.ToJson();
                if (chosen.Other is { } track) YearOfTheDragonSongs.SetOtherSong(_yotdEdits, level, track);
                else if (chosen.Own is { } number) YearOfTheDragonSongs.SetSong(_yotdEdits, level, number);
                PushYotdUndo(new(before));
                YotdChanged();
                RefreshYotdActions();
                EditorDiagnostics.RecordAction("Year of the Dragon: song", $"{level.Name}: {chosen.Text}");
                _yotdStatus.Text = $"{level.Name} plays {chosen.Text.Split("  (")[0].Replace(" — its own", "")} in your game.";
            }
            catch (InvalidDataException e) { _yotdStatus.Text = e.Message; song.SelectedIndex = Current(); }
            Explain();
        };
        panel.Children.Add(song);
        panel.Children.Add(NewSongButtons("Yotd", () => MakeYotdNewSongAsync(level), HasSongBefore(EditorGame.YearOfTheDragon, level.Index.ToString()), () => PutBackYotdSong(level)));
        panel.Children.Add(note);
        AddYotdSkyControls(panel, area);
        AddYotdFlyInControls(panel, area);
    }

    /// <summary>A row of the sky list: a heading, a Year of the Dragon level's sky (its own among them), a Spyro 2 level's or a
    /// Spyro the Dragon level's (<see cref="Spyro1Skies"/>).</summary>
    internal sealed record YotdSkyChoice(string Text, string? Game, int? Level, string? Unavailable);

    /// <summary>Tests: reads a sky of a game ("yotd"/"spyro2"/"spyro1") and level (null: from the discs).</summary>
    internal static Func<string, int, OtherGameSky?>? YotdSkyForTesting;

    internal IReadOnlyList<YotdSkyChoice> YotdSkyChoices(YearOfTheDragonLevel level)
    {
        var discs = YotdOtherDiscs();
        bool yotd = YotdSkyForTesting != null || _yotdSource?.Disc != null, spyro2 = YotdSkyForTesting != null || discs.Spyro2Image != null,
            spyro1 = YotdSkyForTesting != null || discs.Spyro1Image != null;
        List<YotdSkyChoice> rows = [new("Spyro: Year of the Dragon", null, null, "a heading")];
        rows.AddRange(YearOfTheDragonLevels.All.Select(l => new YotdSkyChoice(l.Index == level.Index ? "Its own sky" : Spyro2LookWriter.Possessive(l.Name) + " sky",
            OtherGameSky.YearOfTheDragon, l.Index, l.Index == level.Index || yotd ? null : "It is read from your Year of the Dragon disc: open it first.")));
        rows.Add(new("Spyro 2: Ripto's Rage!", null, null, "a heading"));
        rows.AddRange(Spyro2Levels.All.Select(l => new YotdSkyChoice($"{Spyro2LookWriter.Possessive(l.Name)} sky (Spyro 2)", OtherGameSky.Spyro2, l.Index,
            spyro2 ? null : "It is read from your Spyro 2: Ripto's Rage! (USA) disc: open that on the Spyro 2 tab first.")));
        rows.Add(new("Spyro the Dragon", null, null, "a heading"));
        rows.AddRange(Spyro1Skies.All.Select(l => new YotdSkyChoice($"{Spyro2LookWriter.Possessive(l.Name)} sky (Spyro the Dragon)", OtherGameSky.Spyro1, l.Index,
            spyro1 ? null : "It is read from your Spyro the Dragon (USA) disc, which this project can't find.")));
        return rows;
    }

    /// <summary>The sky block the open area shows with the edits (the look's, else its own).</summary>
    private byte[]? YotdShownSkyBlock(YotdAreaRow area, YotdAreaShown shown)
    {
        try { return _yotdEdits.LookOf(area.Level)?.Sky?.Bytes() ?? shown.SkyBlock; }
        catch (InvalidDataException) { return shown.SkyBlock; }
    }

    /// <summary>Look › Sky for the open level (its sub-areas show the level's sky).</summary>
    private void AddYotdSkyControls(StackPanel panel, YotdAreaRow area)
    {
        var level = YearOfTheDragonLevels.All[area.Level];
        panel.Children.Add(ModernSectionHeading("Sky"));
        var rows = YotdSkyChoices(level);
        var sky = new ComboBox { Name = "YotdSky", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var row in rows)
        {
            bool heading = row.Game == null;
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
            sky.Items.Add(new ComboBoxItem { Content = content, IsEnabled = !heading && row.Unavailable == null, Tag = row });
        }
        int Current() => _yotdEdits.LookOf(level.Index)?.Sky is { } other
            ? rows.ToList().FindIndex(r => r.Game == other.Game && r.Level == other.Level)
            : rows.ToList().FindIndex(r => r.Game == OtherGameSky.YearOfTheDragon && r.Level == level.Index);
        sky.SelectedIndex = Current();
        sky.SelectionChanged += (_, _) =>
        {
            if (sky.SelectedIndex < 0 || sky.SelectedIndex == Current()) return;
            var chosen = rows[sky.SelectedIndex];
            if (chosen.Unavailable != null) { _yotdStatus.Text = $"{chosen.Text} can't come in. {chosen.Unavailable}"; sky.SelectedIndex = Current(); return; }
            var choosing = ChooseYotdSkyAsync(level, chosen);
            choosing.Forget("choosing the Year of the Dragon sky");
            choosing.ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (sky.SelectedIndex != Current()) sky.SelectedIndex = Current(); }), TaskScheduler.Default);
        };
        panel.Children.Add(sky);
        panel.Children.Add(Spyro2Line($"Another Year of the Dragon level's sky, a Spyro 2 level's (the two games keep skies alike) or a Spyro the Dragon level's (turned into this game's sky layout, every triangle where it was). {(area.Main ? "The level's sub-areas" : $"{area.LevelName} and its other sub-areas")} show it too. A larger sky costs the level memory; one it has no room for is refused.", true));
    }

    /// <summary>Gives the level the chosen sky (read from its disc and checked against the level's memory first); a refusal goes
    /// to the status line and nothing changes.</summary>
    internal async Task ChooseYotdSkyAsync(YearOfTheDragonLevel level, YotdSkyChoice chosen)
    {
        if (chosen.Game is not { } game || chosen.Level is not { } index) return;
        var source = _yotdSource;
        var areaEdits = YotdEdits.FromJson(_yotdEdits.ToJson()).OfLevel(level.Index);
        var discs = YotdOtherDiscs();
        string? spyro2 = discs.Spyro2Image, spyro1 = discs.Spyro1Image;
        bool own = game == OtherGameSky.YearOfTheDragon && index == level.Index;
        (OtherGameSky? Sky, string? Refusal) result = (null, null);
        if (!own)
        {
            _yotdStatus.Text = $"Reading {chosen.Text}…";
            try
            {
                result = await Task.Run(() =>
                {
                    var other = YotdSkyForTesting?.Invoke(game, index) ?? (game == OtherGameSky.Spyro2
                        ? Spyro2OtherSkies.Sky(new Spyro2Disc(spyro2 ?? throw new InvalidDataException("Open your Spyro 2 disc on the Spyro 2 tab first.")), Spyro2Levels.All[index])
                        : game == OtherGameSky.Spyro1 ? Spyro1Skies.Sky(spyro1 ?? "", Spyro1Skies.All[index])
                        : YearOfTheDragonSkies.Sky(source?.Disc ?? throw new InvalidDataException("Open your Year of the Dragon disc first."), YearOfTheDragonLevels.All[index]));
                    string? refusal = source?.Disc is { } disc && other != null ? YearOfTheDragonSkies.Refusal(disc, level, areaEdits, other, source.Foreign) : null;
                    return (other, refusal);
                });
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                _yotdStatus.Text = $"{chosen.Text} can't come in: {e.Message}";
                return;
            }
            if (result.Sky == null) { _yotdStatus.Text = $"{chosen.Text} could not be read."; return; }
            if (result.Refusal != null)
            {
                if (OtherGameSkyRefusalWords(level.Name, chosen.Text, result.Refusal, "Year of the Dragon", null) is { } plain)
                    ShowStatusWithTechnical(_yotdStatus, plain, result.Refusal, "Year of the Dragon: sky refused");
                else
                    _yotdStatus.Text = $"{level.Name} keeps its sky: {result.Refusal}";
                return;
            }
        }
        PushYotdUndo(new(_yotdEdits.ToJson()));
        YearOfTheDragonSkies.SetSky(_yotdEdits, level, result.Sky);
        YotdChanged();
        RefreshYotdActions();
        EditorDiagnostics.RecordAction("Year of the Dragon: sky", $"{level.Name}: {result.Sky?.Name ?? "its own"}");
        if (_yotdArea is { } area && area.Level == level.Index && _yotdShown is { } shown) ShowYotdSky(YotdShownSkyBlock(area, shown));
        _yotdStatus.Text = own ? $"{level.Name} has its own sky again." : $"{level.Name} has the sky of {result.Sky!.Name} in your game (shown in the Game Camera view).";
    }
}
