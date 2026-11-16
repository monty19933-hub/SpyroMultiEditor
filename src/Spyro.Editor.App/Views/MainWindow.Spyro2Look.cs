using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 tab's Look (a level's name, song and sky) and Game (Spyro's colours) controls.</summary>
public partial class MainWindow
{
    private IReadOnlyDictionary<string, ColorRgba>? _spyro2OriginalSpyroColours;
    private CancellationTokenSource? _spyro2SkyLoading;

    private Spyro2Level? CurrentSpyro2Level() => _spyro2Level == null ? null : Spyro2Levels.All[_spyro2Level.Index];

    /// <summary>The level's name as the game will show it (the project's if changed).</summary>
    private string Spyro2NameOf(Spyro2LevelRow level) => Spyro2LookEditing.NameOf(_spyro2Edits, Spyro2Levels.All[level.Index]);

    private void AddSpyro2LookControls(StackPanel panel)
    {
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) return;

        // Name.
        panel.Children.Add(ModernSectionHeading("Level name"));
        var name = new TextBox { Name = "Spyro2LevelName", Text = Spyro2LookEditing.NameOf(_spyro2Edits, level), MinHeight = 32 };
        var nameNote = Spyro2Line("", true);
        nameNote.Name = "Spyro2LevelNameNote";
        void Explain() => nameNote.Text = Spyro2Names.Problem(name.Text) ?? $"Shown in the game's menus and Guidebook. The game calls it {level.Name}.";
        void Apply()
        {
            string text = name.Text ?? "";
            if (text == Spyro2LookEditing.NameOf(_spyro2Edits, level)) return;
            try
            {
                Spyro2LookEditing.SetName(_spyro2Edits, level, text == level.Name ? null : text);
                Spyro2Changed();
                RefreshSpyro2Navigator();
                _spyro2LevelTitle.Text = text;
                _spyro2Status.Text = text == level.Name ? $"{level.Name} has its own name again." : $"{level.Name} is called {text} in your game.";
            }
            catch (InvalidDataException e) { nameNote.Text = e.Message; }
        }
        name.TextChanged += (_, _) => Explain();
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
        name.LostFocus += (_, _) => Apply();
        Explain();
        var ownName = NewButton("Game's Name", () => { name.Text = level.Name; Apply(); }); ownName.Name = "Spyro2LevelNameReset";
        StyleModernSecondaryButton(ownName);
        panel.Children.Add(name); panel.Children.Add(nameNote); panel.Children.Add(ownName);

        // Song.
        panel.Children.Add(ModernSectionHeading("Music"));
        var songs = Spyro2Look.Songs;
        var song = new ComboBox
        {
            Name = "Spyro2Song", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = songs.Select(s => $"{s.Name}  ({s.Seconds / 60:0}:{s.Seconds % 60:00})").ToArray(),
            SelectedIndex = songs.ToList().FindIndex(s => s.Number == Spyro2LookEditing.SongOf(_spyro2Edits, level)),
        };
        song.SelectionChanged += (_, _) =>
        {
            if (song.SelectedIndex < 0) return;
            var chosen = songs[song.SelectedIndex];
            if (chosen.Number == Spyro2LookEditing.SongOf(_spyro2Edits, level)) return;
            try
            {
                Spyro2LookEditing.SetSong(_spyro2Edits, level, chosen.Number == Spyro.Editor.Core.Spyro2.Spyro2Music.ReleaseLevelSongs[level.Index] ? null : chosen.Number);
                Spyro2Changed();
                _spyro2Status.Text = $"{Spyro2NameOf(_spyro2Level!)} plays {chosen.Name} in your game.";
            }
            catch (InvalidDataException e) { _spyro2Status.Text = e.Message; }
        };
        panel.Children.Add(song);
        panel.Children.Add(Spyro2Line("Any of Spyro 2's songs. (Songs from other games can't be added to Spyro 2 yet.)", true));

        // Sky.
        panel.Children.Add(ModernSectionHeading("Sky"));
        var skies = Spyro2Levels.All.ToList();
        var sky = new ComboBox
        {
            Name = "Spyro2Sky", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = skies.Select(l => l.Index == level.Index ? "Its own sky" : Spyro2LookWriter.Possessive(l.Name) + " sky").ToArray(),
            SelectedIndex = Spyro2LookEditing.SkyOf(_spyro2Edits, level).Index,
        };
        sky.SelectionChanged += (_, _) =>
        {
            if (sky.SelectedIndex < 0 || sky.SelectedIndex == Spyro2LookEditing.SkyOf(_spyro2Edits, level).Index) return;
            var from = skies[sky.SelectedIndex];
            Spyro2LookEditing.SetSky(_spyro2Edits, level, from.Index == level.Index ? null : from);
            Spyro2Changed();
            ShowSpyro2Sky();
            _spyro2Status.Text = from.Index == level.Index ? $"{level.Name} has its own sky again." : $"{level.Name} has {Spyro2LookWriter.Possessive(from.Name)} sky in your game (shown in the Game Camera view). Create BIN says if it does not fit the level's memory.";
        };
        panel.Children.Add(sky);
        panel.Children.Add(Spyro2Line("Another Spyro 2 level's sky. The smallest are Shady Oasis's, Mystic Marsh's and Aquaria Towers'; a big sky may not fit a full level.", true));

        AddSpyro2ColourControls(panel, disc, level);
    }

    /// <summary>Draws the level's sky (its own or the one chosen) behind it in the view.</summary>
    private void ShowSpyro2Sky()
    {
        _spyro2SkyLoading?.Cancel();
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) { _spyro2Viewport.SetSkyPanorama(null); return; }
        var loading = _spyro2SkyLoading = new CancellationTokenSource();
        var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
        _ = Task.Run(() => Spyro2Look.SkyPanorama(disc, edits, level, 1024)).ContinueWith(t =>
        {
            if (loading.IsCancellationRequested || t.IsFaulted) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (!loading.IsCancellationRequested) _spyro2Viewport.SetSkyPanorama(t.Result); });
        }, TaskScheduler.Default);
    }

    private void AddSpyro2GameControls(StackPanel panel)
    {
        if (_spyro2Source?.Disc is not { } disc) return;
        panel.Children.Add(ModernSectionHeading("Spyro's colours"));
        panel.Children.Add(Spyro2Line("For the whole game: every level, the films and the title screen. Write a colour as #RRGGBB.", true));
        try { _spyro2OriginalSpyroColours ??= Spyro2SpyroColours.OriginalColours(Spyro2SpyroColours.ReleasePalettes(disc)); }
        catch (Exception e) when (e is IOException or InvalidDataException) { panel.Children.Add(Spyro2Line("Spyro's colours could not be read from your disc: " + e.Message, true)); return; }
        var current = Spyro2SpyroColours.Colours(_spyro2Edits.WholeGame);
        foreach (var part in Spyro2SpyroColours.Parts)
        {
            var original = _spyro2OriginalSpyroColours.TryGetValue(part.Key, out var o) ? o : new ColorRgba(128, 128, 128);
            var colour = current.TryGetValue(part.Key, out var c) ? c : original;
            var swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B)), VerticalAlignment = VerticalAlignment.Center };
            var hex = new TextBox { Name = "Spyro2Colour_" + part.Key, Text = Spyro2SpyroColours.Format(colour), Width = 92, MinHeight = 28 };
            ToolTip.SetTip(hex, part.Description);
            void Apply()
            {
                try
                {
                    var chosen = Spyro2SpyroColours.ParseColour(hex.Text ?? "");
                    if (Spyro2SpyroColours.Colours(_spyro2Edits.WholeGame).TryGetValue(part.Key, out var was) ? was == chosen : chosen == original) return;
                    Spyro2SpyroColours.Set(_spyro2Edits, part.Key, chosen == original ? null : chosen);
                    swatch.Background = new SolidColorBrush(Color.FromRgb(chosen.R, chosen.G, chosen.B));
                    Spyro2Changed();
                    _spyro2Status.Text = $"Spyro's {part.Name.ToLowerInvariant()}: {Spyro2SpyroColours.Format(chosen)} in your game.";
                }
                catch (InvalidDataException e) { _spyro2Status.Text = e.Message; }
            }
            hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
            hex.LostFocus += (_, _) => Apply();
            var reset = NewButton("Original", () => { hex.Text = Spyro2SpyroColours.Format(original); Apply(); });
            StyleModernSecondaryButton(reset);
            panel.Children.Add(new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(new GridLength(28)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
                ColumnSpacing = 6,
                Children =
                {
                    swatch,
                    new TextBlock { Text = part.Name, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, [Grid.ColumnProperty] = 1 },
                    new ContentControl { Content = hex, [Grid.ColumnProperty] = 2 },
                    new ContentControl { Content = reset, [Grid.ColumnProperty] = 3 },
                }
            });
        }
    }
}
