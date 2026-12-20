using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Generation;

namespace Spyro.Editor.App.Views;

public sealed partial class MainWindow
{
    private static ComboBox GemSourceChoice(string name, RandomGemSource source, bool spyro2, bool yearOfTheDragon, bool spyro1 = true, bool sharedSequelCut = false)
    {
        var options = new ComboBoxItem[]
        {
            new() { Content = "Match the other objects" },
            new() { Content = "Spyro the Dragon", IsEnabled = spyro1 },
            new() { Content = sharedSequelCut ? "Spyro 2 (shared cut)" : "Spyro 2", IsEnabled = spyro2 },
            new() { Content = sharedSequelCut ? "Year of the Dragon (shared cut)" : "Year of the Dragon", IsEnabled = yearOfTheDragon },
            new() { Content = "Mix the available games", IsEnabled = sharedSequelCut ? spyro1 : spyro2 || yearOfTheDragon },
        };
        int selection = (int)source;
        if ((uint)selection >= options.Length || !options[selection].IsEnabled) selection = 0;
        var box = new ComboBox { Name = name, ItemsSource = options, SelectedIndex = selection, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (sharedSequelCut)
            ToolTip.SetTip(box, "Spyro 2 and Year of the Dragon share a loose gem cut. Imported Spyro the Dragon gems keep the same values. Levels with limited save or model space can retain some of their own gems.");
        return box;
    }

    private static Func<(LookGames? Games, RandomGameTerrain? Terrain)> AddRandomGameTerrain(
        StackPanel panel, string prefix, LookGames? games, RandomGameTerrain? previous, out ComboBox[] controls)
    {
        void Add(string label, Control control)
        {
            panel.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold });
            panel.Children.Add(control);
        }

        int kindIndex = Array.FindIndex(RandomLevelKinds, k => !k.Heading && k.Style == previous?.Style &&
            (k.Style.HasValue || k.Games == games));
        var kind = new ComboBox
        {
            Name = prefix + "Kinds", ItemsSource = RandomLevelKindItems(), SelectedIndex = Math.Max(0, kindIndex),
            HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 500,
        };
        ToolTip.SetTip(kind, "Choose one terrain kind or let the seed deal kinds from the games you choose. Homeworlds keep room for their portals.");
        Add("Kinds of level", kind);

        var layout = new ComboBox
        {
            Name = prefix + "Layout", ItemsSource = RandomLevelLayouts.Select(l => l.Label).ToArray(),
            SelectedIndex = Math.Max(0, Array.FindIndex(RandomLevelLayouts, l => l.Layout == previous?.Layout)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        ToolTip.SetTip(layout, "Each new level draws a layout that suits its terrain kind unless you choose one here. Homeworlds use their own plaza layouts.");
        Add("Level layout", layout);

        var paths = new ComboBox
        {
            Name = prefix + "Paths", ItemsSource = RandomLevelPathChoices.Select(p => p.Label).ToArray(),
            SelectedIndex = Math.Max(0, Array.FindIndex(RandomLevelPathChoices, p => p.Paths == (previous?.Paths ?? LevelPaths.Usual))),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Add("Paths and roads", paths);
        controls = [kind, layout, paths];

        return () =>
        {
            var selected = RandomLevelKinds[Math.Clamp(kind.SelectedIndex, 0, RandomLevelKinds.Length - 1)];
            string? shape = RandomLevelLayouts[Math.Max(0, layout.SelectedIndex)].Layout;
            var route = RandomLevelPathChoices[Math.Max(0, paths.SelectedIndex)].Paths;
            var terrain = selected.Style.HasValue || shape != null || route != LevelPaths.Usual
                ? new RandomGameTerrain(selected.Style, shape, route) : null;
            return (selected.Games, terrain);
        };
    }

    private static string RandomGameObjectiveCounts(RandomGameMade level) =>
        (level.Dragons + level.DragonsWanted > 0 ? $", dragons {level.Dragons}/{level.DragonsWanted}" : "") +
        (level.Orbs + level.OrbsWanted > 0 ? $", orbs {level.Orbs}/{level.OrbsWanted}" : "") +
        (level.YotdEggs + level.YotdEggsWanted > 0 ? $", eggs {level.YotdEggs}/{level.YotdEggsWanted}" : "");

    private static TextBlock AddRandomGameSeed(StackPanel panel, TextBox seed, Button newSeed)
    {
        // Remember complete rolls, never intermediate digits as a seed is typed.
        var undo = new Button { Name = seed.Name + "Undo", Content = "Undo", MinHeight = 32, IsEnabled = false };
        var redo = new Button { Name = seed.Name + "Redo", Content = "Redo", MinHeight = 32, IsEnabled = false };
        var past = new List<string>();
        var future = new List<string>();
        ToolTip.SetTip(undo, "Return to the seed before the last roll. All other settings stay the same.");
        ToolTip.SetTip(redo, "Restore the roll you just undid, with the current settings.");
        bool restoring = false;
        void SaveSeed(List<string> list)
        {
            if (!long.TryParse(seed.Text?.Trim(), out long current) || current <= 0) return;
            list.Add(seed.Text!);
            if (list.Count > 50) list.RemoveAt(0);
        }
        void Restore(List<string> from, List<string> to)
        {
            if (from.Count == 0) return;
            SaveSeed(to);
            restoring = true;
            try { seed.Text = from[^1]; }
            finally { restoring = false; }
            from.RemoveAt(from.Count - 1);
            undo.IsEnabled = past.Count > 0;
            redo.IsEnabled = future.Count > 0;
        }
        seed.TextChanging += (_, _) =>
        {
            if (restoring) return;
            future.Clear();
            redo.IsEnabled = false;
        };
        newSeed.Click += (_, _) =>
        {
            SaveSeed(past);
            string roll;
            do { roll = Random.Shared.NextInt64(1, 999_999_999).ToString(); } while (roll == seed.Text?.Trim());
            seed.Text = roll;
            undo.IsEnabled = past.Count > 0;
        };
        undo.Click += (_, _) => Restore(past, future);
        redo.Click += (_, _) => Restore(future, past);
        // Let the numeric field give up space first in the narrower campaign dialogs.
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), ColumnSpacing = 6 };
        newSeed.VerticalAlignment = undo.VerticalAlignment = redo.VerticalAlignment = VerticalAlignment.Center;
        newSeed.MinHeight = undo.MinHeight = redo.MinHeight = 34;
        seed.Width = double.NaN;
        seed.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(newSeed, 1); Grid.SetColumn(undo, 2); Grid.SetColumn(redo, 3);
        row.Children.Add(seed); row.Children.Add(newSeed); row.Children.Add(undo); row.Children.Add(redo);
        panel.Children.Add(row);
        var error = new TextBlock
        {
            Name = seed.Name + "Error",
            Text = "Enter a positive whole number for the seed.",
            Foreground = new SolidColorBrush(Color.FromRgb(170, 60, 40)),
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        };
        panel.Children.Add(error);
        return error;
    }

    private static bool ValidRandomGameSeed(TextBox seed, TextBlock error)
    {
        bool valid = long.TryParse(seed.Text?.Trim(), out long value) && value > 0;
        error.IsVisible = !valid;
        return valid;
    }
}
