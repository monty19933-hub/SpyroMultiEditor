using Avalonia.Controls;

/// <summary>Reads a game's Your game list as the shared shell lays it out (MainWindow.GameShell.cs): world headings that fold
/// (buttons whose words start with ▾ or ▸), each followed by its levels' rows (buttons with the level's name and its tags).</summary>
internal static class ShellRows
{
    /// <summary>The worlds' titles, in order (without the ▾ / ▸ and its spaces).</summary>
    internal static List<string> Worlds(StackPanel rows) => [.. rows.Children.OfType<Button>().Select(b => (((TextBlock)b.Content!).Text ?? "")[3..])];

    /// <summary>Every level's (and sub-area's) row, in order, folded worlds' too.</summary>
    internal static List<Button> Levels(StackPanel rows) => [.. rows.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<Button>())];

    /// <summary>The rows shown (in worlds that are open).</summary>
    internal static List<Button> Shown(StackPanel rows) => [.. rows.Children.OfType<StackPanel>().Where(p => p.IsVisible).SelectMany(p => p.Children.OfType<Button>())];

    /// <summary>A row's words: the level's name, then its tags.</summary>
    internal static string Words(Button row) => string.Join(" ", ((Panel)row.Content!).Children.OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrEmpty(t)));
}
