using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>The Year of the Dragon tab's dragons (Spyro the Dragon) and orbs (Spyro 2) as collectibles
/// (<see cref="YearOfTheDragonObjectives"/>): Add Object's "Collectibles › Objectives" list, Random Objects' and Random Game's
/// counts, and the words that say what the game holds. They are objects of other games (rows, markers, pictures and Create
/// BIN as those); the editor's code collects, counts and saves them, and the Atlas shows them.</summary>
public partial class MainWindow
{
    internal const string YotdObjectivesListLabel = "Collectibles › Objectives (Spyro the Dragon's dragons, Spyro 2's orbs)";
    /// <summary>Tests: the dragons and orbs Random Objects (and Random Game, for the whole game) deals, in place of the window's boxes.</summary>
    internal Func<(int Dragons, int Orbs)>? YotdObjectivesCountForTesting { get; set; }
    private (int Dragons, int Orbs) _yotdObjectivesAsked;
    private string? _yotdGameObjectivesDealt;

    /// <summary>What the whole game holds, in words (empty when none).</summary>
    internal string YotdObjectiveTotalsWords()
    {
        var (d, o) = YearOfTheDragonObjectives.In(_yotdEdits);
        if (d + o == 0) return "";
        List<string> kinds = [];
        if (d > 0) kinds.Add(Count(d, "dragon", "dragons"));
        if (o > 0) kinds.Add(Count(o, "orb", "orbs"));
        return $"The game holds {string.Join(" and ", kinds)}: the Atlas counts them (each level's page and the contents page) and they count toward the percentages.";
    }

    /// <summary>Add Object's list of the collectibles: the dragon and the orb, each with why it can't come in here.</summary>
    private void FillYotdObjectivesList(ListBox list, TextBlock note, YotdAreaRow here, Action<IReadOnlyList<YotdForeignChoice>> shown)
    {
        note.Text = "Reading what this level can take…";
        list.ItemsSource = null;
        var source = _yotdSource;
        if (source == null) return;
        Task.Run(() =>
        {
            IReadOnlyList<YotdForeignChoice> choices;
            try { choices = source.ObjectiveChoices(here); }
            catch (Exception e) when (e is IOException or InvalidDataException) { Dispatcher.UIThread.Post(() => note.Text = e.Message); return; }
            Dispatcher.UIThread.Post(() =>
            {
                shown(choices);
                var pictures = new List<Image>();
                list.ItemsSource = choices.Select(c =>
                {
                    var image = new Image { Width = 32, Height = 32 };
                    pictures.Add(image);
                    return new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 8,
                        Children = { image, new TextBlock { Text = $"{c.Kind.Name}  (collectible, from {c.Kind.GameName}){(c.Refusal != null ? "  — can't come in" : "")}", VerticalAlignment = VerticalAlignment.Center } },
                    };
                }).ToList();
                note.Text = "Collected when Spyro touches one: it bursts into sparkles, the game's save remembers it, and the Atlas counts it (the level's page and the contents page). Each counts toward the percentages as an egg does.";
                string root = YotdIconsRoot;
                var sources = source.Foreign;
                Task.Run(() =>
                {
                    for (int i = 0; i < choices.Count; i++)
                    {
                        string? png = YotdForeignPicture(choices[i].Kind, sources, root);
                        if (png == null) continue;
                        int k = i;
                        Dispatcher.UIThread.Post(() => { try { pictures[k].Source = new Bitmap(png); } catch (Exception e) when (e is IOException or ArgumentException) { } });
                    }
                }).Forget("drawing the collectibles' pictures");
            });
        }).Forget("listing the collectibles Year of the Dragon can take");
    }

    /// <summary>Why a dragon or an orb can't come into the open area (null: it can).</summary>
    private string? YotdObjectiveRefusal(string key, YotdAreaRow here)
    {
        if (_yotdSource == null || !YearOfTheDragonObjectives.IsObjective(key)) return null;
        try { return _yotdSource.ObjectiveChoices(here).FirstOrDefault(c => c.Kind.Key == key)?.Refusal; }
        catch (Exception e) when (e is IOException or InvalidDataException) { return e.Message; }
    }

    /// <summary>Two boxes, the dragons and the orbs (0 to <paramref name="most"/>), under <paramref name="caption"/>; returns
    /// what they hold when asked.</summary>
    private Func<(int Dragons, int Orbs)> AddYotdObjectiveCounts(Panel panel, string caption, string tip, int most, (int Dragons, int Orbs) start, string name, Action<ComboBox, ComboBox>? bind = null)
    {
        ComboBox Box(string what, int value) => new()
        {
            Name = name + what, Width = 90, SelectedIndex = Math.Clamp(value, 0, most),
            ItemsSource = Enumerable.Range(0, most + 1).Select(n => (object)n.ToString()).ToArray(),
        };
        var dragons = Box("Dragons", start.Dragons);
        var orbs = Box("Orbs", start.Orbs);
        bind?.Invoke(dragons, orbs);
        ToolTip.SetTip(dragons, tip); ToolTip.SetTip(orbs, tip);
        panel.Children.Add(new TextBlock { Text = caption, FontWeight = FontWeight.SemiBold });
        foreach (var (label, field) in new[] { ("Dragons (Spyro 1)", dragons), ("Orbs (Spyro 2)", orbs) })
        {
            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            line.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(field, 1);
            line.Children.Add(field);
            panel.Children.Add(line);
        }
        return () => (Math.Max(0, dragons.SelectedIndex), Math.Max(0, orbs.SelectedIndex));
    }

    internal const string YotdObjectivesCountTip = "Spyro the Dragon's crystal dragons and Spyro 2's orbs to collect, put on floor Spyro walks to. The Atlas counts them and they count toward the percentages; each needs the other game's disc (open it on its tab).";

    /// <summary>Random Objects' dragons and orbs for a level (after its objects were placed): put down, kept only when the
    /// game can take the level (else taken back, in words).</summary>
    internal async Task<string?> SpreadYotdObjectivesAsync(YearOfTheDragonLevel level, long seed, int dragons, int orbs,
        bool replaceExisting = true)
    {
        if (_yotdSource is not { Disc: { } disc } source) return null;
        var main = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
        if (dragons + orbs == 0 && YearOfTheDragonObjectives.RandomIn(main) == (0, 0)) return null;
        var row = source.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) ?? YotdDiscSource.Row(new YearOfTheDragonArea(level, 0));
        var refusals = YearOfTheDragonObjectives.Kinds.Select(k => (k, Why: YotdObjectiveRefusal(k.Key, row))).ToList();
        if (dragons > 0 && refusals[0].Why is { } noDragon) { dragons = 0; _yotdStatus.Text = noDragon; }
        if (orbs > 0 && refusals[1].Why is { } noOrb) { orbs = 0; _yotdStatus.Text = noOrb; }
        var trial = YotdEdits.FromJson(_yotdEdits.ToJson());
        var tmain = trial.For(new YearOfTheDragonArea(level, 0));
        int put;
        try
        {
            put = await Task.Run(() =>
            {
                byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
                float fall = YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level);
                var data = YearOfTheDragonRandomObjects.MainArea(level, entry, tmain);
                int n = YearOfTheDragonObjectives.Spread(tmain, data, dragons, orbs, seed, fall, replaceExisting);
                if ((n > 0 || replaceExisting) && YotdLevelRefusal(level, trial) is { } refused)
                    throw new InvalidDataException(refused);
                return n;
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException)
        {
            return $"No dragons or orbs could go into {level.Name}: {e.Message}";
        }
        if (!replaceExisting && put == 0) return null;
        main.Foreign = tmain.Foreign;
        YotdChanged();
        if (_yotdArea?.Level == level.Index) { RebuildYotdRows(); RefreshYotdPanels(); }
        int asked = dragons + orbs;
        return asked == 0 ? null : put == asked ? $"{Count(put, "dragon or orb", "dragons and orbs")} put down to collect." : $"{put} of the {asked} dragons and orbs asked for had room in {level.Name}.";
    }

    /// <summary>Random Game's dragons and orbs: the whole game's numbers dealt over the levels made (each level's put down by
    /// Random Objects' way); returns what went where, in words.</summary>
    internal async Task<string?> DealYotdObjectivesAsync(IReadOnlyList<YearOfTheDragonLevel> levels, long seed, int dragons, int orbs)
    {
        if (levels.Count == 0) return null;
        var deal = YearOfTheDragonObjectives.Deal([.. levels.Select(l => l.Index)], dragons, orbs, seed);
        List<string> notes = [];
        foreach (var level in levels)
        {
            var (d, o) = deal[level.Index];
            if (d + o == 0 && (_yotdEdits.Find(level.Index, 0) is not { } existing ||
                YearOfTheDragonObjectives.RandomIn(existing) == (0, 0))) continue;
            if (await SpreadYotdObjectivesAsync(level, seed ^ (level.Index * 7919L), d, o) is { } note && note.StartsWith("No dragons", StringComparison.Ordinal)) notes.Add(note);
        }
        if (dragons + orbs == 0) return null;

        (int Dragons, int Orbs) Counts(YearOfTheDragonLevel level) => _yotdEdits.Find(level.Index, 0) is { } area
            ? YearOfTheDragonObjectives.RandomIn(area) : (0, 0);
        async Task FillRemainingAsync(bool dragon, int wanted)
        {
            int CountIn(YearOfTheDragonLevel level) => dragon ? Counts(level).Dragons : Counts(level).Orbs;
            int left = wanted - levels.Sum(CountIn);
            // Reuse already loaded models first. An extra pickup in the same level usually costs only its object record.
            foreach (var level in levels.OrderByDescending(l => CountIn(l) > 0).ThenBy(l => CountIn(l)))
            {
                if (left <= 0 || _yotdRandomGameStop) break;
                int before = CountIn(level);
                int more = Math.Min(left, YearOfTheDragonObjectives.MaxPerLevel - before);
                if (more <= 0) continue;
                for (int count = more; count > 0; count /= 2)
                {
                    await SpreadYotdObjectivesAsync(level, seed ^ (level.Index * 7919L), dragon ? count : 0, dragon ? 0 : count, replaceExisting: false);
                    int added = CountIn(level) - before;
                    if (added == 0) continue;
                    left -= added;
                    break;
                }
            }
        }

        await FillRemainingAsync(true, dragons);
        await FillRemainingAsync(false, orbs);
        int put = levels.Sum(l => Counts(l).Dragons + Counts(l).Orbs);
        var (td, to) = YearOfTheDragonObjectives.In(_yotdEdits);
        return $"Dragons and orbs: {td} dragons and {to} orbs over the game ({put} of the {dragons + orbs} asked for fit)."
            + (put < dragons + orbs && notes.Count > 0 ? " " + string.Join(" ", notes) : "");
    }
}
