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
    /// <summary>Tests: the last arrangement made (its words, what came from Spyro the Dragon).</summary>
    internal Spyro2ScatterResult? LastSpyro2ScatterForTesting { get; private set; }
    /// <summary>How many of the objects the last arrangement brought in are Year of the Dragon's.</summary>
    internal int LastSpyro2ScatterFromYotd { get; private set; }

    /// <summary>What "both games" draws on, in one line for the Spyro 2 tab's Random Objects window.</summary>
    internal const string Spyro2BothGamesObjectsNote =
        "Both games: some of the level's groups get Spyro the Dragon's gems, baskets and chests (holding the same gems, so the level still adds up to 400), " +
        "and a few of its enemies and animals join the level's own; each does the job of the nearest Spyro 2 kind. Needs your Spyro the Dragon disc.";

    /// <summary>What "all three games" adds, after <see cref="Spyro2BothGamesObjectsNote"/>.</summary>
    internal const string Spyro2AllGamesObjectsNote =
        "All three games: Year of the Dragon's gem baskets, vases and bottles, bunnies, frogs, lizards, its rhynoc and scorpion join them too (needs your Year of the Dragon disc).";

    /// <summary>The Random Objects window's last "Objects from" was all three games (tests set it with
    /// <see cref="Spyro2ScatterChoiceForTesting"/>).</summary>
    internal bool Spyro2ScatterAllGames { get; set; }

    internal async Task Spyro2RandomObjectsAsync()
    {
        if (_spyro2Source == null || CurrentSpyro2Level() is not { } level)
        {
            await ShowSpyro2NoticeAsync("Random Objects", "Open one of the levels of your Spyro 2 disc first (in Your game on the left).");
            return;
        }
        if (Spyro2Scatter.Refusal(level) is { } why)
        {
            // Offer the nearest level or homeworld whose objects can be arranged.
            if (NearestSpyro2Level(level, l => Spyro2Scatter.Refusal(l) == null) is not { } nearest) { await ShowSpyro2NoticeAsync("Random Objects", why); return; }
            if (await ShowSpyro2NoticeAsync($"Random Objects can't arrange {level.Name}", why + $" {nearest.Name} can: open it and arrange its objects?", $"Open {nearest.Name}", "Cancel") != 0) return;
            if (!await OpenSpyro2LevelByIndexAsync(nearest.Index)) return;
            level = CurrentSpyro2Level()!;
        }
        if (_spyro2Source?.Disc is not { } disc)
        {
            await ShowSpyro2NoticeAsync("Random Objects", "Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…): the objects are arranged from it.");
            return;
        }
        if (Spyro2ScatterChoiceForTesting == null) Spyro2ScatterAllGames = false;
        var options = Spyro2ScatterChoiceForTesting != null ? Spyro2ScatterChoiceForTesting() : await ShowSpyro2ScatterDialogAsync(level);
        if (options == null || CurrentSpyro2Level()?.Index != level.Index) return;
        if (await PlaceSpyro2RandomObjectsAsync(level, disc, options, quiet: false, yotd: Spyro2ScatterAllGames && options.Spyro1 != null) is { } words)
        {
            // Dragons and Year of the Dragon eggs (Spyro2Objectives), when asked for (or to take out an earlier spread).
            if (Spyro2ScatterDragons + Spyro2ScatterEggs > 0 || CurrentSpyro2Edits()?.FromSpyro1?.Objects.Any(o => o.Objective == true && o.Random == true) == true)
                words += " " + await SpreadSpyro2ObjectivesAsync(level, disc, options.Seed, Spyro2ScatterDragons, Spyro2ScatterEggs);
            _spyro2Status.Text = words;
        }
    }

    /// <summary>Arranges the open level's objects (Random Objects, and Random Level Here's "then fill it"); returns what was
    /// done in words (null: nothing was, and the user was told why). Quiet: no windows: without Spyro the Dragon's disc
    /// only the level's own objects are placed, and what stopped it comes back in the words. <paramref name="yotd"/>: all
    /// three games (Year of the Dragon's kinds join Spyro the Dragon's, both brought as Spyro the Dragon objects are).</summary>
    private async Task<string?> PlaceSpyro2RandomObjectsAsync(Spyro2Level level, Spyro2Disc disc, Spyro2ScatterOptions options, bool quiet, bool yotd = false)
    {
        if (Spyro2Scatter.Refusal(level) is { } refused) return quiet ? refused : null;
        string? fellBack = null;
        SaveSpyro2Edits();
        var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index);
        // A new ground (a random level's) with deep water: a few of the gems on its bottom, where a dive reaches.
        if (edits?.NewGround is { IsEmpty: false }) options = options with { UnderWater = true };
        // Both games: the Spyro the Dragon kinds the level can take (read once per level, a few seconds).
        NoteSpyro2Spyro1Disc();
        var spyro1 = Spyro2Spyro1Library();
        if (options.Spyro1 is { } asked && asked.Count == 0)
        {
            if (spyro1 == null && quiet)
            {
                options = options with { Spyro1 = null };
                fellBack = $"(Spyro the Dragon's disc isn't open on its tab, so only {level.Name}'s own objects were placed.) ";
            }
            else if (spyro1 == null) { await ShowSpyro2NoticeAsync("Objects from both games need Spyro the Dragon's disc", "Spyro the Dragon's objects come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first, then Random Objects… again."); return null; }
            else
            {
                _spyro2Status.Text = $"Finding which of Spyro the Dragon's objects {level.Name} can take (the first time takes a few seconds)…";
                var choices = await Task.Run(() => Spyro2Spyro1ChoicesFor(level));
                if (CurrentSpyro2Level()?.Index != level.Index) return null;
                if (yotd)
                {
                    // All three games: Year of the Dragon's kinds offered with Spyro the Dragon's (first or after them, by the
                    // seed, so a level's gem holders are now one game's, now the other's).
                    if (Spyro2YotdObjectsMissing() is { Length: > 0 } missing) fellBack = missing + " ";
                    else
                    {
                        _spyro2Status.Text = $"Finding which of Year of the Dragon's objects {level.Name} can take…";
                        var third = (await Task.Run(() => Spyro2YotdChoicesFor(level))).Select(c => c.Choice).ToList();
                        if (CurrentSpyro2Level()?.Index != level.Index) return null;
                        choices = new Spyro.Editor.Core.Generation.LevelRandom(options.Seed ^ 0x594F5444).Chance(0.5) ? [.. third, .. choices] : [.. choices, .. third];
                    }
                }
                options = options with { Spyro1 = choices };
            }
        }
        _spyro2Status.Text = $"Arranging {level.Name}'s objects…";
        _spyro2NotArranged = null;
        Spyro2ScatterResult result;
        try
        {
            result = await Task.Run(() => options.Spyro1 is { Count: > 0 } && spyro1 != null
                ? Spyro2Scatter.ArrangeBoth(disc, level, edits, options, spyro1)
                : Spyro2Scatter.Arrange(disc, level, TakenOutBrought(edits), options, spyro1));
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentOutOfRangeException)
        {
            _spyro2NotArranged = e.Message;
            if (quiet) return $"{level.Name}'s objects can't be arranged: {e.Message}";
            await ShowSpyro2NoticeAsync($"{level.Name}'s objects can't be arranged", e.Message);
            return null;
        }
        if (CurrentSpyro2Level()?.Index != level.Index) return null;
        LastSpyro2ScatterForTesting = result;
        // What an earlier arrangement with both games brought from Spyro the Dragon goes first (its gems back to the level's own).
        var current = EditCurrentSpyro2Level();
        Spyro2Scatter.TakeOutBrought(current);
        result.ApplyTo(current);
        // Everything placed stands on the floor, its whole footprint tested (MainWindow.Grounding.cs).
        LastSpyro2Grounding = GroundSpyro2(level);
        // A metal box at the foot of each supercharge track of a random level (MainWindow.Supercharge.cs).
        string? chests = await GiveSpyro2MetalChestsAsync(disc, level);
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        int fromYotd = current.FromSpyro1?.Objects.Count(o => o.Random == true && Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.IsKey(o.SourceLevel)) ?? 0;
        LastSpyro2ScatterFromYotd = fromYotd;
        return fellBack + string.Join(" ", result.Words) + (fromYotd > 0 ? $" {fromYotd} of the objects brought in are Year of the Dragon's." : "")
            + (result.TakenOut.Count > 0 ? $" {result.TakenOut.Count} taken out." : "") + (chests != null ? " " + chests : "");
    }

    /// <summary>Why the last arrangement left the level's objects where they stood (null: it placed them).</summary>
    private string? _spyro2NotArranged;

    /// <summary>A copy of a level's edits without what an earlier arrangement with both games brought.</summary>
    private static Spyro2LevelEdits? TakenOutBrought(Spyro2LevelEdits? edits)
    {
        if (edits?.FromSpyro1 is not { } mine || !mine.Objects.Any(o => o.Random == true)) return edits;
        var all = new Spyro2Edits(); all.Levels.Add(edits);
        var copy = Spyro2Edits.FromJson(all.ToJson()).Find(edits.Level)!;
        Spyro2Scatter.TakeOutBrought(copy);
        return copy;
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
        string[] counts = ["None", "1", "2", "3", "4", "5"];
        var dragonCount = new ComboBox { Name = "Spyro2ScatterDragons", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = counts, SelectedIndex = 0 };
        var eggCount = new ComboBox { Name = "Spyro2ScatterEggs", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = counts, SelectedIndex = 0 };
        var from = new ComboBox { Name = "Spyro2ScatterFrom", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = new[] { "This game: the level's own objects", "Both games: the level's own and Spyro the Dragon's", "All three games: Year of the Dragon's too" }, SelectedIndex = 0 };
        ToolTip.SetTip(from, Spyro2BothGamesObjectsNote);
        var fromRow = new Grid { ColumnDefinitions = new ColumnDefinitions("120,*") };
        var fromLabel = new TextBlock { Text = "Objects from", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        Grid.SetColumn(from, 1); fromRow.Children.Add(fromLabel); fromRow.Children.Add(from);
        content.Children.Add(fromRow);
        content.Children.Add(new TextBlock { Name = "Spyro2ScatterFromNote", Text = Spyro2BothGamesObjectsNote + " " + Spyro2AllGamesObjectsNote, TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
        // Laid out as Spyro the Dragon's Random objects: a label column, each with what it does in its tip.
        var newSeed = NewButton("New Seed", () => seed.Text = Random.Shared.Next(1, 100000).ToString()); newSeed.Name = "Spyro2ScatterNewSeed";
        ToolTip.SetTip(newSeed, "Roll a new seed: another arrangement with these choices.");
        var seedRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,Auto") };
        Grid.SetColumn(newSeed, 2); seedRow.Children.Add(seed); seedRow.Children.Add(newSeed);
        foreach (var (label, control, tip) in new (string, Control, string)[]
        {
            ("Seed", seedRow, "The same seed places them the same way."),
            ("Treasure", keep, $"{level.Name}'s gems, vases and baskets, placed in the game's own little groups at corners, wall feet and raised places; its gems still add up to 400."),
            ("Enemies", enemies, "Its enemies: placed afresh near the ways in and along the way, left where they are, or taken out."),
            ("Animals", fodder, "Its animals, food for Sparx: placed afresh in little groups, left where they are, or taken out."),
            ("Dragons", dragonCount, Spyro2Objectives.DragonNote + " Placed at the level's harder places, far from the start (needs your Spyro the Dragon disc)."),
            ("Eggs", eggCount, Spyro2Objectives.EggNote + " Placed at the level's harder places, far from the start (needs your Year of the Dragon disc)."),
        })
        {
            Grid row = new() { ColumnDefinitions = new ColumnDefinitions("120,*") };
            TextBlock text = new() { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            ToolTip.SetTip(text, tip); ToolTip.SetTip(control, tip);
            Grid.SetColumn(control, 1);
            row.Children.Add(text); row.Children.Add(control);
            content.Children.Add(row);
        }
        var cancel = NewButton("Cancel"); var go = NewButton("Randomize");
        StyleModernPrimaryButton(go, ModernBlue, 110);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, go } });
        var dialog = new Window { Name = "Spyro2ScatterDialog", Title = "Spyro 2: Random Objects", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        cancel.Click += (_, _) => dialog.Close(false); go.Click += (_, _) => dialog.Close(true);
        if (!await dialog.ShowDialog<bool>(this)) return null;
        static Spyro2ScatterCreatures Way(int i) => i switch { 1 => Spyro2ScatterCreatures.Keep, 2 => Spyro2ScatterCreatures.TakeOut, _ => Spyro2ScatterCreatures.Arrange };
        long.TryParse(seed.Text, out long s);
        Spyro2ScatterAllGames = from.SelectedIndex == 2;
        Spyro2ScatterDragons = dragonCount.SelectedIndex; Spyro2ScatterEggs = eggCount.SelectedIndex;
        return new Spyro2ScatterOptions
        {
            Seed = s == 0 ? Random.Shared.Next(1, 100000) : s,
            KeepTreasure = keep.SelectedIndex switch { 1 => 0.25, 2 => 0.5, _ => 0 },
            Enemies = Way(enemies.SelectedIndex), Fodder = Way(fodder.SelectedIndex),
            // Both games: the kinds are read when the window closes (an empty list asks for them).
            Spyro1 = from.SelectedIndex >= 1 ? [] : null,
        };
    }
}
