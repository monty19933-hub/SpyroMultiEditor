using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Create › Extra Homeworld… on the Spyro 2 and Year of the Dragon tabs: a homeworld of the game copied as a sixth
/// world with two of its levels copied as its own (<see cref="Spyro2NewWorld"/>, <see cref="YearOfTheDragonNewWorld"/>),
/// saved in the game's edits file and written by Create BIN.</summary>
public partial class MainWindow
{
    /// <summary>What the Extra Homeworld window asked for (null: no extra homeworld), as the game-neutral fields.</summary>
    internal sealed record ExtraHomeworldChoice(string Name, int Home, int Entrance, int WayBack, IReadOnlyList<(int Source, string Name)> Levels);
    /// <summary>Tests: answers the Extra Homeworld window (the outer null: cancel; an inner null: none).</summary>
    internal Func<ExtraHomeworldChoice?[]?>? ExtraHomeworldChoiceForTesting { get; set; }

    private sealed record ExtraHomeworldGame(string Game, IReadOnlyList<(int Index, string Name)> Homes, Func<int, IReadOnlyList<(int Index, string Name)>> Doorways,
        Func<int, IReadOnlyList<(int Index, string Name)>> Sources, Func<ExtraHomeworldChoice, string?> Refusal, int Room, string? NotYet = null);

    internal async Task Spyro2ExtraHomeworldAsync()
    {
        var game = new ExtraHomeworldGame("Spyro 2", [.. Spyro2Levels.Homeworlds.Select(h => (h.Index, h.Name))],
            h => [.. Spyro2NewWorld.DoorwayLevels(h).Select(l => (l.Index, l.Name))], h => [.. Spyro2NewWorld.Sources(h).Select(l => (l.Index, l.Name))],
            c => Spyro2NewWorld.Refusal(ToSpyro2(c)), Spyro2NewWorld.MaxLevels);
        var p = _spyro2Edits.NewWorld ?? Spyro2NewWorld.Default();
        var current = new ExtraHomeworldChoice(p.Name, p.Home, p.Entrance, p.WayBack, [.. p.Levels.Select(l => (l.Source, l.Name))]);
        var answer = ExtraHomeworldChoiceForTesting != null ? ExtraHomeworldChoiceForTesting() : await ExtraHomeworldWindowAsync(game, current, _spyro2Edits.NewWorld != null);
        if (answer == null) return;
        var before = _spyro2Edits.NewWorld;
        _spyro2Edits.NewWorld = answer[0] is { } c ? ToSpyro2(c) : null;
        // Its places: gone with it, started again where what they are made from changed, and each given a new ground of its
        // own (made now) where it has none (MainWindow.Spyro2ExtraPlaces.cs).
        DropSpyro2Places(before);
        _spyro2Unsaved = true; SaveSpyro2Edits();
        RefreshSpyro2Navigator();
        string words = ExtraHomeworldWords(answer[0], "Spyro 2", i => Spyro2Levels.All[i].Name);
        _spyro2Status.Text = words;
        if (_spyro2Edits.NewWorld != null && Spyro2PlacesWithoutGround() is { Count: > 0 } bare)
            _spyro2Status.Text = (words + " " + await MakeSpyro2PlacesAsync(bare, Spyro2ExtraHomeworldSeedForTesting ?? new Random().NextInt64(1, 999_999_999))).Trim();
    }

    /// <summary>Tests: the seed Create › Extra Homeworld… makes its places' grounds from (null: a new one each time).</summary>
    internal long? Spyro2ExtraHomeworldSeedForTesting { get; set; }

    internal async Task YotdExtraHomeworldAsync()
    {
        var game = new ExtraHomeworldGame("Year of the Dragon", [.. new[] { 0, 9, 18, 27 }.Select(i => (i, YearOfTheDragonLevels.All[i].Name))],
            h => [.. YearOfTheDragonNewWorld.DoorwayLevels(h).Select(l => (l.Index, l.Name))], h => [.. YearOfTheDragonNewWorld.Sources(h).Select(l => (l.Index, l.Name))],
            c => YearOfTheDragonNewWorld.Refusal(ToYotd(c)), YearOfTheDragonNewWorld.MaxLevels);
        var p = _yotdEdits.NewWorld ?? YearOfTheDragonNewWorld.Default();
        var current = new ExtraHomeworldChoice(p.Name, p.Home, p.Entrance, p.WayBack, [.. p.Levels.Select(l => (l.Source, l.Name))]);
        var answer = ExtraHomeworldChoiceForTesting != null ? ExtraHomeworldChoiceForTesting() : await ExtraHomeworldWindowAsync(game, current, _yotdEdits.NewWorld != null);
        if (answer == null) return;
        _yotdEdits.NewWorld = answer[0] is { } c ? ToYotd(c) : null;
        _yotdUnsaved = true; SaveYotdEdits();
        _yotdStatus.Text = ExtraHomeworldWords(answer[0], "Year of the Dragon", i => YearOfTheDragonLevels.All[i].Name);
    }

    internal static Spyro2NewWorldPlan ToSpyro2(ExtraHomeworldChoice c) => new()
    {
        Name = c.Name, Home = c.Home, Entrance = c.Entrance, WayBack = c.WayBack, Levels = [.. c.Levels.Select(l => new Spyro2NewWorldLevel { Source = l.Source, Name = l.Name })],
    };

    internal static YotdNewWorldPlan ToYotd(ExtraHomeworldChoice c) => new()
    {
        Name = c.Name, Home = c.Home, Entrance = c.Entrance, WayBack = c.WayBack, Levels = [.. c.Levels.Select(l => new YotdNewWorldLevel { Source = l.Source, Name = l.Name })],
    };

    private static string ExtraHomeworldWords(ExtraHomeworldChoice? c, string game, Func<int, string> name) => c == null
        ? $"No extra homeworld: Create BIN builds {game} with its own worlds."
        : game == "Spyro 2"
        ? $"Extra homeworld {c.Name}, with {string.Join(" and ", c.Levels.Select(l => l.Name))}: made from {name(c.Home)} and {string.Join(" and ", c.Levels.Select(l => name(l.Source)))} (their people, doorways and code), each on a ground of its own; edit them in Your game under {c.Name}. " +
          $"{name(c.Home)}'s doorway to {name(c.Entrance)} leads to it; its doorway to {name(c.WayBack)} leads back. Create BIN puts it on the disc."
        : $"Extra homeworld {c.Name}: a copy of {name(c.Home)} with {string.Join(" and ", c.Levels.Select(l => $"{l.Name} (a copy of {name(l.Source)})"))}. " +
          $"{name(c.Home)}'s doorway to {name(c.Entrance)} leads to it; its doorway to {name(c.WayBack)} leads back. Create BIN puts it on the disc.";

    /// <summary>The window: on/off, the name, the homeworld copied, the entrance and way back, and each level's source and
    /// name; a refusal in words keeps OK greyed.</summary>
    private async Task<ExtraHomeworldChoice?[]?> ExtraHomeworldWindowAsync(ExtraHomeworldGame game, ExtraHomeworldChoice current, bool on)
    {
        TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        ComboBox Combo(string name) => new() { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 420 };
        var enabled = new CheckBox { Name = "ExtraHomeworldOn", Content = "Add an extra homeworld with two levels of its own", IsChecked = on };
        var nameBox = new TextBox { Name = "ExtraHomeworldName", Text = current.Name };
        var home = Combo("ExtraHomeworldHome");
        home.ItemsSource = game.Homes.Select(h => (object)h.Name).ToArray();
        home.SelectedIndex = Math.Max(0, game.Homes.ToList().FindIndex(h => h.Index == current.Home));
        ComboBox entrance = Combo("ExtraHomeworldEntrance"), wayBack = Combo("ExtraHomeworldWayBack");
        var sources = Enumerable.Range(0, game.Room).Select(k => Combo($"ExtraHomeworldLevel{k}")).ToArray();
        var names = Enumerable.Range(0, game.Room).Select(k => new TextBox { Name = $"ExtraHomeworldLevelName{k}", Text = k < current.Levels.Count ? current.Levels[k].Name : $"Level {k + 1}" }).ToArray();
        var note = new TextBlock { Name = "ExtraHomeworldNote", TextWrapping = TextWrapping.Wrap, MaxWidth = 520, Foreground = new SolidColorBrush(Color.FromRgb(160, 40, 30)) };
        int HomeIndex() => game.Homes[Math.Clamp(home.SelectedIndex, 0, game.Homes.Count - 1)].Index;
        void Fill(ComboBox box, IReadOnlyList<(int Index, string Name)> items, int want)
        {
            box.ItemsSource = items.Select(i => (object)i.Name).ToArray();
            box.SelectedIndex = Math.Max(0, items.ToList().FindIndex(i => i.Index == want));
        }
        void Refill(ExtraHomeworldChoice c)
        {
            int h = HomeIndex();
            Fill(entrance, game.Doorways(h), c.Entrance);
            Fill(wayBack, game.Sources(h), c.WayBack);
            for (int k = 0; k < sources.Length; k++) Fill(sources[k], game.Sources(h), k < c.Levels.Count ? c.Levels[k].Source : -1);
        }
        int Pick(ComboBox box, IReadOnlyList<(int Index, string Name)> items) => items.Count == 0 ? -1 : items[Math.Clamp(box.SelectedIndex, 0, items.Count - 1)].Index;
        ExtraHomeworldChoice Read()
        {
            int h = HomeIndex();
            return new(nameBox.Text?.Trim() ?? "", h, Pick(entrance, game.Doorways(h)), Pick(wayBack, game.Sources(h)),
                [.. Enumerable.Range(0, sources.Length).Select(k => (Pick(sources[k], game.Sources(h)), names[k].Text?.Trim() ?? ""))]);
        }
        Refill(current);
        Button cancel = NewButton("Cancel"), ok = NewButton("OK");
        cancel.Name = "ExtraHomeworldCancel"; ok.Name = "ExtraHomeworldOk";
        StyleModernPrimaryButton(ok, ModernBlue, 100);
        void Check()
        {
            string? why = enabled.IsChecked == true ? game.Refusal(Read()) : null;
            note.Text = why ?? "";
            ok.IsEnabled = why == null;
        }
        home.SelectionChanged += (_, _) => { Refill(Read() with { Levels = [] }); Check(); };
        foreach (var c in new Control[] { entrance, wayBack, nameBox, enabled }.Concat(sources).Concat(names))
        {
            if (c is ComboBox cb) cb.SelectionChanged += (_, _) => Check();
            if (c is TextBox tb) tb.TextChanged += (_, _) => Check();
            if (c is CheckBox ch) ch.IsCheckedChanged += (_, _) => Check();
        }
        var content = new StackPanel { Margin = new Thickness(20, 16, 20, 16), Spacing = 6, Width = 560 };
        content.Children.Add(new TextBlock { Text = $"{game.Game}: Extra Homeworld", FontSize = 20, FontWeight = FontWeight.SemiBold });
        bool fresh = game.Game == "Spyro 2";
        content.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Text = fresh
            ? $"A fourth world for {game.Game} with {game.Room} levels of its own, in the game's spare level places: made from one of its homeworlds and {game.Room} of that homeworld's levels " +
              "(their people, doorways and code), and each given a new random ground of its own when you press OK. They are levels like any other: open them in Your game, under the new world's name, " +
              "and change their objects, ground and look. Their gems, orbs and saves count on their own. The homeworld's doorway to the entrance level leads to it " +
              "(that level is then reached through the new world), and its doorway to the way-back level leads home."
            : $"A sixth world for {game.Game}: one of its homeworlds copied (ground, people and doorways), with {game.Room} of that homeworld's levels copied as its own levels, " +
              "in the game's spare level places. Their gems, collectibles and saves count on their own. The homeworld's doorway to the entrance level leads to it " +
              "(that level is then reached through the new world), and its doorway to the way-back level leads home." });
        if (game.NotYet != null) content.Children.Add(new TextBlock { Name = "ExtraHomeworldNotYet", TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(160, 90, 20)), Text = game.NotYet });
        content.Children.Add(enabled);
        content.Children.Add(Label("Name")); content.Children.Add(nameBox);
        content.Children.Add(Label(fresh ? "Made from" : "Copied from")); content.Children.Add(home);
        content.Children.Add(Label("Entrance: the doorway of")); content.Children.Add(entrance);
        content.Children.Add(Label("Way back: the doorway of")); content.Children.Add(wayBack);
        for (int k = 0; k < sources.Length; k++)
        {
            content.Children.Add(Label(fresh ? $"Level {k + 1}: made from" : $"Level {k + 1}: a copy of"));
            content.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*"), Children = { sources[k], names[k] } });
            Grid.SetColumn(names[k], 2);
        }
        content.Children.Add(note);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } });
        ExtraHomeworldChoice?[]? answer = null;
        var dialog = new Window { Name = "ExtraHomeworldDialog", Title = "Extra Homeworld", SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = new ScrollViewer { Content = content } };
        if (ScreenFit.MaxHeightOver(this) is { } tallest) dialog.MaxHeight = tallest;
        cancel.Click += (_, _) => dialog.Close();
        ok.Click += (_, _) => { answer = [enabled.IsChecked == true ? Read() : null]; dialog.Close(); };
        Check();
        await dialog.ShowDialog(this);
        return answer;
    }

    // ---- Random Game's "Extra homeworld" (both tabs): the default plan on or off, kept in the game's edits ----
    private bool? _spyro2ExtraHomeworldAsked, _yotdExtraHomeworldAsked;

    private CheckBox Spyro2ExtraHomeworldBox()
    {
        var box = new CheckBox { Name = "Spyro2RandomGameExtraHomeworld", Content = "Extra homeworld (a fourth world with two levels of its own, all made new with the rest)", IsChecked = _spyro2Edits.NewWorld != null };
        ToolTip.SetTip(box, "Create › Extra Homeworld… sets it up in detail. Winter Tundra's doorway to Dragon Shores leads to it; it and its two levels (made from Winter Tundra, Mystic Marsh and Cloud Temples: their people, doorways and code) each get a new ground, each counting its own gems and orbs.");
        return box;
    }

    private CheckBox YotdExtraHomeworldBox()
    {
        var box = new CheckBox { Name = "YotdRandomGameExtraHomeworld", Content = "Extra homeworld (a fifth world: Sunrise Spring copied with two of its levels)", IsChecked = _yotdEdits.NewWorld != null };
        ToolTip.SetTip(box, "Create › New World… sets it up in detail. Sunrise Spring's doorway to Mushroom Speedway leads to it; Sunny Villa and Cloud Spires are copied as its levels (as Create BIN writes them), each counting its own gems and eggs.");
        return box;
    }

    /// <summary>Applies the Random Game window's Extra homeworld box (once); the words for the summary ("" when unchanged).</summary>
    internal string ApplySpyro2ExtraHomeworldAsked()
    {
        if (_spyro2ExtraHomeworldAsked is not { } want) return "";
        _spyro2ExtraHomeworldAsked = null;
        if (want == (_spyro2Edits.NewWorld != null)) return "";
        var before = _spyro2Edits.NewWorld;
        _spyro2Edits.NewWorld = want ? Spyro2NewWorld.Default() : null;
        DropSpyro2Places(before);
        _spyro2Unsaved = true; SaveSpyro2Edits();
        RefreshSpyro2Navigator();
        return want ? " " + ExtraHomeworldWords(new(Spyro2NewWorld.DefaultName, 21, 27, 25, [(22, "Glass Grotto"), (23, "Prism Peaks")]), "Spyro 2", i => Spyro2Levels.All[i].Name) : " No extra homeworld.";
    }

    internal string ApplyYotdExtraHomeworldAsked()
    {
        if (_yotdExtraHomeworldAsked is not { } want) return "";
        _yotdExtraHomeworldAsked = null;
        if (want == (_yotdEdits.NewWorld != null)) return "";
        _yotdEdits.NewWorld = want ? YearOfTheDragonNewWorld.Default() : null;
        _yotdUnsaved = true; SaveYotdEdits();
        return want ? " " + ExtraHomeworldWords(new(YearOfTheDragonNewWorld.DefaultName, 0, 5, 4, [(1, "Glass Grotto"), (2, "Prism Peaks")]), "Year of the Dragon", i => YearOfTheDragonLevels.All[i].Name) : " No extra homeworld.";
    }
}
