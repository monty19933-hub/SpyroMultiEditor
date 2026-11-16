using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Random objects on the Spyro 2 tab's Objects tab (<see cref="Spyro2Scatter"/>): the open level's own gems,
/// vases, baskets, animals and enemies placed afresh the way Spyro 2's levels place them, over its ground (its new
/// ground when it has one); the level's gems still add up to 400. Characters, orbs, portals and the like stay.</summary>
public partial class MainWindow
{
    /// <summary>Tests: answers the Random objects window (null: cancel).</summary>
    internal Func<Spyro2ScatterOptions?>? Spyro2ScatterChoiceForTesting { get; set; }

    internal async Task Spyro2RandomObjectsAsync()
    {
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) { _spyro2Status.Text = "Open a level of your Spyro 2 disc first."; return; }
        if (Spyro2Scatter.Refusal(level) is { } why) { _spyro2Status.Text = why; return; }
        var options = Spyro2ScatterChoiceForTesting != null ? Spyro2ScatterChoiceForTesting() : await ShowSpyro2ScatterDialogAsync(level);
        if (options == null || CurrentSpyro2Level()?.Index != level.Index) return;
        SaveSpyro2Edits();
        var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index);
        _spyro2Status.Text = $"Arranging {level.Name}'s objects…";
        Spyro2ScatterResult result;
        try { result = await Task.Run(() => Spyro2Scatter.Arrange(disc, level, edits, options)); }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentOutOfRangeException) { _spyro2Status.Text = e.Message; return; }
        if (CurrentSpyro2Level()?.Index != level.Index) return;
        result.ApplyTo(EditCurrentSpyro2Level());
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        _spyro2Status.Text = string.Join(" ", result.Words) + (result.TakenOut.Count > 0 ? $" {result.TakenOut.Count} taken out." : "");
    }

    private async Task<Spyro2ScatterOptions?> ShowSpyro2ScatterDialogAsync(Spyro2Level level)
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = $"Random objects in {level.Name}", FontSize = 19, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk),
            Text = $"{level.Name}'s own gems, vases, baskets, animals and enemies are placed afresh, the way Spyro 2's levels place them: treasure in the game's own little groups at corners, wall feet and raised places, guards near the ways in. Its gems still add up to 400. Characters, orbs, talismans, portals and anything that moves the ground stay where they are.",
        });
        var seed = new TextBox { Name = "Spyro2ScatterSeed", Text = Random.Shared.Next(1, 100000).ToString() };
        var keep = new ComboBox { Name = "Spyro2ScatterKeep", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = new[] { "Move all of its treasure", "Leave a quarter where it is", "Leave half where it is" }, SelectedIndex = 0 };
        string[] ways = ["Place them afresh", "Leave them where they are", "Take them out"];
        var enemies = new ComboBox { Name = "Spyro2ScatterEnemies", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = ways, SelectedIndex = 0 };
        var fodder = new ComboBox { Name = "Spyro2ScatterFodder", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = ways, SelectedIndex = 0 };
        foreach (var (label, control) in new (string, Control)[] { ("Seed (the same seed places them the same way)", seed), ("Treasure", keep), ("Enemies", enemies), ("Animals", fodder) })
        {
            content.Children.Add(new TextBlock { Text = label, FontSize = 12 });
            content.Children.Add(control);
        }
        var cancel = NewButton("Cancel"); var go = NewButton("Place Them");
        StyleModernPrimaryButton(go, ModernBlue, 110);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, go } });
        var dialog = new Window { Name = "Spyro2ScatterDialog", Title = "Spyro 2: Random Objects", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        cancel.Click += (_, _) => dialog.Close(false); go.Click += (_, _) => dialog.Close(true);
        if (!await dialog.ShowDialog<bool>(this)) return null;
        static Spyro2ScatterCreatures Way(int i) => i switch { 1 => Spyro2ScatterCreatures.Keep, 2 => Spyro2ScatterCreatures.TakeOut, _ => Spyro2ScatterCreatures.Arrange };
        long.TryParse(seed.Text, out long s);
        return new Spyro2ScatterOptions
        {
            Seed = s == 0 ? Random.Shared.Next(1, 100000) : s,
            KeepTreasure = keep.SelectedIndex switch { 1 => 0.25, 2 => 0.5, _ => 0 },
            Enemies = Way(enemies.SelectedIndex), Fodder = Way(fodder.SelectedIndex),
        };
    }
}
