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

    private Spyro2Level? CurrentSpyro2Level() => _spyro2Level == null ? null : Spyro2LevelOf(_spyro2Level.Index);

    /// <summary>The level's name as the game will show it (the project's if changed).</summary>
    private string Spyro2NameOf(Spyro2LevelRow level) => Spyro2LevelOf(level.Index) is { } l ? Spyro2LookEditing.NameOf(_spyro2Edits, l) : level.Name;

    /// <summary>The name the game shows for it: a random level's own while there is room.</summary>
    private string Spyro2GameNameOf(Spyro2LevelRow level) => Spyro2LevelOf(level.Index) is { } l ? Spyro2LookEditing.GameNameOf(_spyro2Edits, l) : level.Name;

    /// <summary>A level's tag in the lists of both tabs: a random level's says what the game calls it now.</summary>
    private static string NewGroundTag(string gameName, string name) => gameName == name ? "new ground" : "new ground: " + gameName;

    private void AddSpyro2LookControls(StackPanel panel)
    {
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) return;

        // Name.
        panel.Children.Add(ModernSectionHeading("Level name"));
        var name = new TextBox { Name = "Spyro2LevelName", Text = Spyro2LookEditing.GameNameOf(_spyro2Edits, level), MinHeight = 32 };
        var nameNote = Spyro2Line("", true);
        nameNote.Name = "Spyro2LevelNameNote";
        void Explain() => nameNote.Text = Spyro2Names.Problem(name.Text) ?? $"Shown in the game's menus and Guidebook. The game calls it {level.Name}.";
        void Apply()
        {
            string text = name.Text ?? "";
            if (text == Spyro2LookEditing.GameNameOf(_spyro2Edits, level)) return;
            try
            {
                Spyro2LookEditing.SetName(_spyro2Edits, level, text);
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

        // Song: Spyro 2's own or Spyro the Dragon's (MainWindow.Spyro2Songs.cs).
        AddSpyro2SongControls(panel, level);

        // Sky: another Spyro 2 level's or a Year of the Dragon level's (MainWindow.Spyro2Skies.cs).
        AddSpyro2SkyControls(panel, level);

        AddSpyro2ColourControls(panel, disc, level);
    }

    /// <summary>Draws the level's sky (its own or the one chosen) behind it in the view.</summary>
    private void ShowSpyro2Sky()
    {
        _spyro2SkyLoading?.Cancel();
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) { _spyro2Viewport.SetSkyPanorama(null); return; }
        var loading = _spyro2SkyLoading = new CancellationTokenSource();
        var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
        Task.Run(() => Spyro2Look.SkyPanorama(disc, edits, level, 1024)).ContinueWith(t =>
        {
            if (loading.IsCancellationRequested || t.IsFaulted) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (!loading.IsCancellationRequested) _spyro2Viewport.SetSkyPanorama(t.Result); });
        }, TaskScheduler.Default).Forget("drawing the Spyro 2 sky");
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
