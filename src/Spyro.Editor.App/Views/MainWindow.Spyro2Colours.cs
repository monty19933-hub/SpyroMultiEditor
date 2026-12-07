using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>This level's colours on the Spyro 2 tab's Look tab: the level's enemies, vases and baskets, animals,
/// characters and other things, each given a colour of its own (<see cref="Spyro2CreatureColours"/>), with Randomize
/// per group, Randomize All and All Their Own, as Spyro the Dragon's Look tab has.</summary>
public partial class MainWindow
{
    private readonly Dictionary<int, IReadOnlyList<Spyro2CreatureKind>> _spyro2ColourKinds = [];
    private int _spyro2ColourKindsLoading = -1;
    /// <summary>Tests: the random source for Randomize (null: a new one each time).</summary>
    internal static Random? Spyro2ColourRandomForTesting;

    private static readonly (Spyro2ClassCategory Category, string Key, string Title)[] Spyro2ColourGroups =
    [
        (Spyro2ClassCategory.Enemy, "enemies", "Enemies"),
        (Spyro2ClassCategory.Container, "containers", "Vases and baskets"),
        (Spyro2ClassCategory.Fodder, "animals", "Animals"),
        (Spyro2ClassCategory.Npc, "characters", "Characters"),
        (Spyro2ClassCategory.Other, "things", "Other things"),
    ];

    /// <summary>The open level's kinds that can take a colour (read from the disc once per level, off the UI thread).</summary>
    private IReadOnlyList<Spyro2CreatureKind>? Spyro2ColourKinds(Spyro2Disc disc, Spyro2Level level)
    {
        if (_spyro2ColourKinds.TryGetValue(level.Index, out var kinds)) return kinds;
        if (_spyro2ColourKindsLoading == level.Index) return null;
        _spyro2ColourKindsLoading = level.Index;
        Task.Run(() => Spyro2CreatureColours.Kinds(level, Spyro2Levels.ReadEntry(disc, level))).ContinueWith(t =>
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                _spyro2ColourKindsLoading = -1;
                _spyro2ColourKinds[level.Index] = t.IsFaulted ? [] : t.Result;
                if (t.IsFaulted) _spyro2Status.Text = "This level's colours could not be read: " + t.Exception!.InnerException!.Message;
                if (CurrentSpyro2Level()?.Index == level.Index) RefreshSpyro2Panels();
            }), TaskScheduler.Default).Forget("reading the Spyro 2 level's colours");
        return null;
    }

    /// <summary>Waits until the open level's colour kinds are read (tests).</summary>
    internal bool Spyro2ColourKindsReadyForTesting => CurrentSpyro2Level() is { } l && _spyro2ColourKinds.ContainsKey(l.Index);

    private void AddSpyro2ColourControls(StackPanel panel, Spyro2Disc disc, Spyro2Level level)
    {
        panel.Children.Add(ModernSectionHeading("This level's colours"));
        var kinds = Spyro2ColourKinds(disc, level);
        if (kinds == null) { panel.Children.Add(Spyro2Line("Reading this level's creatures and things…", true)); return; }
        if (kinds.Count == 0) { panel.Children.Add(Spyro2Line("Nothing in this level has colours that can be changed.", true)); return; }
        panel.Children.Add(Spyro2Line("A colour for this level only: the same kind elsewhere keeps its own. Each keeps its light and shade; eyes, teeth, metal and the like keep theirs. Gems, orbs, portals and Sparx keep their colours (they say what they are, or Spyro's health). Write a colour as #RRGGBB.", true));

        void SetColour(Spyro2CreatureKind kind, ColorRgba? colour)
        {
            Spyro2LookEditing.SetColour(_spyro2Edits, level, kind.Class, colour);
        }
        ColorRgba Shown(Spyro2CreatureKind kind) => Spyro2LookEditing.ColourOf(_spyro2Edits, level, kind.Class) ?? kind.Colour;
        void Randomize(IEnumerable<Spyro2CreatureKind> which, string what)
        {
            var random = Spyro2ColourRandomForTesting ?? new Random();
            int n = 0;
            foreach (var kind in which)
            {
                var (r, g, b) = NativeCreatureColours.WithHue((kind.Colour.R, kind.Colour.G, kind.Colour.B), random.NextDouble());
                SetColour(kind, new ColorRgba(r, g, b)); n++;
            }
            Spyro2Changed();
            RefreshSpyro2Panels();
            _spyro2Status.Text = $"{n} {what} of {Spyro2NameOf(_spyro2Level!)} have new colours in your game.";
        }

        foreach (var (category, key, title) in Spyro2ColourGroups)
        {
            var group = kinds.Where(k => k.Category == category).OrderBy(k => k.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (group.Count == 0) continue;
            var heading = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Margin = new Thickness(0, 6, 0, 0) };
            heading.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var shuffle = NewButton("Randomize", () => Randomize(group, title.ToLowerInvariant()));
            shuffle.Name = "Spyro2RandomizeColours_" + key; Grid.SetColumn(shuffle, 1);
            StyleModernSecondaryButton(shuffle);
            heading.Children.Add(shuffle);
            panel.Children.Add(heading);
            foreach (var kind in group)
            {
                var colour = Shown(kind);
                var swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(1),
                    Background = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B)), VerticalAlignment = VerticalAlignment.Center };
                var hex = new TextBox { Name = $"Spyro2KindColour_{kind.Class:X3}", Text = Spyro2SpyroColours.Format(colour), Width = 92, MinHeight = 28 };
                ToolTip.SetTip(hex, $"{kind.Name}: its own colour is {Spyro2SpyroColours.Format(kind.Colour)}.");
                void Apply()
                {
                    try
                    {
                        var chosen = Spyro2SpyroColours.ParseColour(hex.Text ?? "");
                        if (chosen == Shown(kind)) return;
                        SetColour(kind, chosen == kind.Colour ? null : chosen);
                        swatch.Background = new SolidColorBrush(Color.FromRgb(chosen.R, chosen.G, chosen.B));
                        Spyro2Changed();
                        _spyro2Status.Text = chosen == kind.Colour ? $"{kind.Name} has its own colours again." : $"{kind.Name} is {Spyro2SpyroColours.Format(chosen)} in {Spyro2NameOf(_spyro2Level!)} in your game.";
                    }
                    catch (InvalidDataException e) { _spyro2Status.Text = e.Message; }
                }
                hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
                hex.LostFocus += (_, _) => Apply();
                var own = NewButton("Original", () => { hex.Text = Spyro2SpyroColours.Format(kind.Colour); Apply(); });
                StyleModernSecondaryButton(own);
                panel.Children.Add(new Grid
                {
                    ColumnDefinitions = { new ColumnDefinition(new GridLength(28)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
                    ColumnSpacing = 6,
                    Children =
                    {
                        swatch,
                        new TextBlock { Text = kind.Name, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, TextWrapping = TextWrapping.Wrap, [Grid.ColumnProperty] = 1 },
                        new ContentControl { Content = hex, [Grid.ColumnProperty] = 2 },
                        new ContentControl { Content = own, [Grid.ColumnProperty] = 3 },
                    }
                });
            }
        }
        var all = NewButton("Randomize All", () => Randomize(kinds, "creatures and things"));
        all.Name = "Spyro2RandomizeAllColours"; StyleModernSecondaryButton(all);
        var back = NewButton("All Their Own", () =>
        {
            foreach (var kind in kinds) SetColour(kind, null);
            Spyro2Changed();
            RefreshSpyro2Panels();
            _spyro2Status.Text = $"Everything in {Spyro2NameOf(_spyro2Level!)} has its own colours again.";
        });
        back.Name = "Spyro2AllOwnColours"; StyleModernSecondaryButton(back);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { all, back } });
        panel.Children.Add(Spyro2Line("Objects brought from other levels keep their own colours for now.", true));
    }
}
