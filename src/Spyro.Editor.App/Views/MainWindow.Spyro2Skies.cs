using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Look › Sky on the Spyro 2 tab: another Spyro 2 level's sky (as before, first in the list), a Spyro: Year of the
/// Dragon level's (read from the user's Year of the Dragon disc when chosen: the two games keep skies alike), or a Spyro the
/// Dragon level's (read from the project's own disc and turned into Spyro 2's sky layout, <see cref="Spyro1Skies"/>). One a
/// level has no memory for is refused in words; a sky is greyed until its disc is chosen.</summary>
public partial class MainWindow
{
    /// <summary>A row of the sky list: a Spyro 2 level's sky, a heading, a Year of the Dragon level's sky or a Spyro the Dragon
    /// level's.</summary>
    internal sealed record Spyro2SkyChoice(string Text, int? Spyro2Level, int? YotdLevel, string? Unavailable, int? Spyro1Level = null);

    /// <summary>Tests: reads a Year of the Dragon level's sky (null: from the disc).</summary>
    internal static Func<int, OtherGameSky?>? Spyro2YotdSkyForTesting;
    /// <summary>Tests: reads a Spyro the Dragon level's sky in Spyro 2's layout (null: from the project's disc).</summary>
    internal static Func<int, OtherGameSky?>? Spyro2Spyro1SkyForTesting;

    /// <summary>The project's Spyro the Dragon disc (null: none found).</summary>
    private string? Spyro1SkyDisc()
    {
        try { return ResolveUniversalSourceDisc() is { Length: > 0 } p && File.Exists(p) ? p : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    internal IReadOnlyList<Spyro2SkyChoice> Spyro2SkyChoices(Spyro2Level level)
    {
        List<Spyro2SkyChoice> rows = [.. Spyro2Levels.All.Select(l => new Spyro2SkyChoice(l.Index == level.Index ? "Its own sky" : Spyro2LookWriter.Possessive(l.Name) + " sky", l.Index, null, null))];
        rows.Add(new("Spyro: Year of the Dragon's skies", null, null, "a heading"));
        bool disc = Spyro2YotdSkyForTesting != null || RandomLevelYearOfTheDragonDisc().Length > 0;
        foreach (var y in YearOfTheDragonLevels.All)
            rows.Add(new($"{Spyro2LookWriter.Possessive(y.Name)} sky (Year of the Dragon)", null, y.Index,
                disc ? null : "It is read from your Spyro: Year of the Dragon disc: choose it first (Create ▾ › New Level from Spyro: Year of the Dragon… › Choose Year of the Dragon disc… on Spyro the Dragon's tab, or open it on the Year of the Dragon tab)."));
        rows.Add(new("Spyro the Dragon's skies", null, null, "a heading"));
        bool spyro1 = Spyro2Spyro1SkyForTesting != null || Spyro1SkyDisc() != null;
        foreach (var l in Spyro1Skies.All)
            rows.Add(new($"{Spyro2LookWriter.Possessive(l.Name)} sky (Spyro the Dragon)", null, null,
                spyro1 ? null : "It is read from your Spyro the Dragon (USA) disc, which this project can't find.", l.Index));
        return rows;
    }

    private void AddSpyro2SkyControls(StackPanel panel, Spyro2Level level)
    {
        panel.Children.Add(ModernSectionHeading("Sky"));
        var rows = Spyro2SkyChoices(level);
        var sky = new ComboBox { Name = "Spyro2Sky", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var row in rows)
        {
            bool heading = row.Spyro2Level == null && row.YotdLevel == null && row.Spyro1Level == null;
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
        int Current() => Spyro2OtherSkies.SkyOf(_spyro2Edits, level) switch
        {
            { Game: OtherGameSky.YearOfTheDragon } other => rows.ToList().FindIndex(r => r.YotdLevel == other.Level),
            { Game: OtherGameSky.Spyro1 } other => rows.ToList().FindIndex(r => r.Spyro1Level == other.Level),
            _ => Spyro2LookEditing.SkyOf(_spyro2Edits, level).Index,
        };
        sky.SelectedIndex = Current();
        sky.SelectionChanged += (_, _) =>
        {
            if (sky.SelectedIndex < 0 || sky.SelectedIndex == Current()) return;
            var chosen = rows[sky.SelectedIndex];
            if (chosen.Unavailable != null) { _spyro2Status.Text = $"{chosen.Text} can't come in. {chosen.Unavailable}"; sky.SelectedIndex = Current(); return; }
            _ = ChooseSpyro2SkyAsync(level, chosen).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (sky.SelectedIndex != Current()) sky.SelectedIndex = Current(); }), TaskScheduler.Default);
        };
        panel.Children.Add(sky);
        panel.Children.Add(Spyro2Line("Another Spyro 2 level's sky, a Year of the Dragon level's (the two games keep skies alike) or a Spyro the Dragon level's (turned into Spyro 2's sky layout, every triangle where it was). The smallest skies are Shady Oasis's, Mystic Marsh's and Aquaria Towers', and Beast Makers', Misty Bog's, Peace Keepers' and Icy Flight's; a big sky may not fit a full level.", true));
    }

    /// <summary>Gives the open level the chosen sky (a Year of the Dragon one read from its disc and checked against the level's
    /// memory first); refusals go to the status line and nothing changes.</summary>
    /// <summary>Spyro 2's smallest skies (as the level writer names them when a Spyro 2 sky has no room).</summary>
    internal static readonly string[] Spyro2SmallestSkies = ["Shady Oasis", "Mystic Marsh", "Aquaria Towers"];

    internal async Task ChooseSpyro2SkyAsync(Spyro2Level level, Spyro2SkyChoice chosen)
    {
        if (chosen.Spyro2Level is { } index)
        {
            var from = Spyro2Levels.All[index];
            Spyro2LookEditing.SetSky(_spyro2Edits, level, from.Index == level.Index ? null : from);
            Spyro2Changed();
            ShowSpyro2Sky();
            _spyro2Status.Text = from.Index == level.Index ? $"{level.Name} has its own sky again." : $"{level.Name} has {Spyro2LookWriter.Possessive(from.Name)} sky in your game (shown in the Game Camera view). Create BIN says if it does not fit the level's memory.";
            return;
        }
        if (_spyro2Source?.Disc is not { } disc) return;
        string what, words;
        Func<OtherGameSky> read;
        if (chosen.YotdLevel is { } yotdIndex)
        {
            var yotdLevel = YearOfTheDragonLevels.All[yotdIndex];
            string yotdPath = RandomLevelYearOfTheDragonDisc();
            what = Spyro2LookWriter.Possessive(yotdLevel.Name) + " sky"; words = $"Year of the Dragon's {yotdLevel.Name} sky";
            _spyro2Status.Text = $"Reading {what} from your Year of the Dragon disc…";
            read = () => Spyro2YotdSkyForTesting?.Invoke(yotdIndex) ?? YearOfTheDragonSkies.Sky(new YearOfTheDragonDisc(yotdPath), yotdLevel);
        }
        else if (chosen.Spyro1Level is { } spyro1Index)
        {
            var spyro1Level = Spyro1Skies.All[spyro1Index];
            string? spyro1Path = Spyro1SkyDisc();
            what = Spyro2LookWriter.Possessive(spyro1Level.Name) + " sky"; words = $"Spyro the Dragon's {spyro1Level.Name} sky";
            _spyro2Status.Text = $"Reading {what} from your Spyro the Dragon disc and turning it into Spyro 2's sky layout…";
            read = () => Spyro2Spyro1SkyForTesting?.Invoke(spyro1Index) ?? Spyro1Skies.Sky(spyro1Path ?? "", spyro1Level);
        }
        else return;
        var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
        var spyro1 = Spyro2Spyro1Library();
        (OtherGameSky? Sky, string? Refusal) result;
        try
        {
            result = await Task.Run(() =>
            {
                var other = read();
                Spyro2OtherSkies.SetSky(edits, level, other);
                return ((OtherGameSky?)other, Spyro2Export.Refusal(disc, level, edits.For(level), spyro1));
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _spyro2Status.Text = $"{what} can't come in: {e.Message}";
            return;
        }
        if (CurrentSpyro2Level()?.Index != level.Index) return;
        if (result.Refusal != null)
        {
            if (OtherGameSkyRefusalWords(level.Name, what, result.Refusal, "Spyro 2", Spyro2SmallestSkies) is { } plain)
                ShowStatusWithTechnical(_spyro2Status, plain, result.Refusal, "Spyro 2: sky refused");
            else
                _spyro2Status.Text = $"{level.Name} keeps its sky: {result.Refusal}";
            return;
        }
        Spyro2OtherSkies.SetSky(_spyro2Edits, level, result.Sky);
        Spyro2Changed();
        ShowSpyro2Sky();
        EditorDiagnostics.RecordAction("Spyro 2: sky", $"{level.Name}: {result.Sky!.Name}");
        _spyro2Status.Text = $"{level.Name} has {words} in your game (shown in the Game Camera view).";
    }
}
