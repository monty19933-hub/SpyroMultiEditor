using System.Globalization;
using Avalonia.Input.Platform;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

public partial class MainWindow
{
    private readonly record struct ReviewActivity(string? Challenge = null, string? Pickup = null);

    // Only describe remapped challenges and replacement pickups. An ordinary
    // loose orb or a bonus collectible does not replace a mission.
    private ReviewActivity Activity(SceneryGame host, RandomGameMade m, IReadOnlyList<Spyro2RewardRow>? replacements)
    {
        if (!m.Made || m.Kind == "its own ground") return default;
        var challenges = new List<string>();
        var pickups = new List<string>();
        if (host == SceneryGame.SpyroTheDragon)
        {
            if (m.Thieves > 0) challenges.Add(Count(m.Thieves, "egg thief", "egg thieves"));
            if (m.LockedChest) challenges.Add("Key and locked chest");
        }
        else if (host == SceneryGame.Spyro2)
        {
            var level = Spyro2Levels.All.FirstOrDefault(l => l.Index == m.LevelId)
                ?? Spyro2NewWorld.Places(_spyro2Edits.NewWorld).FirstOrDefault(l => l.Index == m.LevelId);
            if (level != null && _spyro2Edits.Find(m.LevelId) is { NewGround: not null } edits &&
                Spyro2Rewards.NativeTasks(level, edits).Count > 0)
                challenges.Add(edits.NewGround.LampHunt != null ? "Bruno’s three lamp thieves" : "Bounsa’s lizard hunt");
            // The placement report includes homeworld objectives. Looking at
            // moved objects alone would also count ordinary loose orbs.
            var rewards = replacements?.Where(r => r.Level == m.LevelId).DistinctBy(r => r.Id).ToArray() ?? [];
            int orbs = rewards.Count(r => !r.Talisman);
            if (orbs > 0) pickups.Add(Count(orbs, "orb"));
            if (rewards.Any(r => r.Talisman)) pickups.Add("1 talisman");
        }
        else if (_yotdEdits.Find(m.LevelId, 0)?.NewGround is { } ground)
        {
            if (ground.ThiefChases is { Count: > 0 }) challenges.Add("Egg thief chase");
            if (ground.Together?.Contains("chase") == true) challenges.Add("Moneybags chase");
            // A thief's own egg is already a level object and is absent from TaskEggs.
            int thiefEgg = m.LevelId switch { 9 or 27 => 2, 13 => 5, _ => -1 };
            if (ground.Tasks is { Count: > 0 } asked) challenges.Add(Count(asked.Count, "new objective"));
            int eggs = ground.TaskEggs?.Count(r => r.Length > 0 && ground.Tasks?.Any(t => t.Orb == r[0]) != true) ?? 0;
            if (thiefEgg >= 0 && ground.Eggs?.Contains(thiefEgg) == true) eggs++;
            if (eggs > 0) pickups.Add(Count(eggs, "egg"));
        }
        return new(challenges.Count == 0 ? null : string.Join(" · ", challenges),
            pickups.Count == 0 ? null : string.Join(" and ", pickups));
    }

    // Year of the Dragon retries unplaced guest collectibles in other
    // levels. The record keeps the initial split for rerolls. Only adjust
    // the displayed targets when every requested item of that kind fits.
    internal static IReadOnlyList<RandomGameMade> ReviewDistribution(IReadOnlyList<RandomGameMade> levels)
    {
        var made = levels.Where(m => m.Made).ToArray();
        bool dragons = made.Sum(m => m.Dragons) == made.Sum(m => m.DragonsWanted);
        bool orbs = made.Sum(m => m.Orbs) == made.Sum(m => m.OrbsWanted);
        if (!dragons && !orbs) return levels;
        return levels.Select(m =>
        {
            if (!m.Made) return m;
            var notes = new List<string>();
            void Describe(int difference, string kind, IEnumerable<string> other)
            {
                if (difference > 0) notes.Add($"Room here for {Count(difference, "extra " + kind)} from the campaign total.");
                if (difference >= 0) return;
                var destinations = other.ToArray();
                notes.Add(destinations.Length == 1
                    ? $"{Count(-difference, kind)} moved to {destinations[0]}."
                    : $"{Count(-difference, kind)} moved. Levels with extra {kind}s include {string.Join(", ", destinations)}.");
            }
            if (dragons) Describe(m.Dragons - m.DragonsWanted, "dragon", made.Where(o => o.Dragons > o.DragonsWanted).Select(o => o.Place));
            if (orbs) Describe(m.Orbs - m.OrbsWanted, "orb", made.Where(o => o.Orbs > o.OrbsWanted).Select(o => o.Place));
            if (notes.Count == 0) return m;
            return m with
            {
                DragonsWanted = dragons ? m.Dragons : m.DragonsWanted,
                OrbsWanted = orbs ? m.Orbs : m.OrbsWanted,
                Notes = [.. notes, .. m.Notes]
            };
        }).ToArray();
    }

    // Read the recorded choices, even when the user has since changed the mix in
    // the picker. These are inputs to generation. Individual levels can use fewer
    // sources, shrink for available space or have no swimmable water.
    internal sealed record ReviewSettings(LevelDifficulty Difficulty, LevelSize? Size, bool FitEncounters,
        bool? Swimming, RandomSources? Sources)
    {
        public bool NewSongs { get; init; }
        public string Describe(SceneryGame host)
        {
            string size = FitEncounters ? RandomGamePlanner.FitLabel :
                Size == LevelSize.Medium && host != SceneryGame.SpyroTheDragon ? "Medium where it fits" :
                Size?.ToString() ?? "By level seed";
            string water = Swimming switch { true => "Where supported", false => "Off", _ => "By level seed" };
            var lines = new List<string> { $"Difficulty · {Difficulty}     Size · {size}     Swimming · {water}" };
            if (Sources is not { } mix)
            {
                lines.Add("Individual game settings · No custom source mix" + (NewSongs ? " · Brand-new songs" : ""));
                return string.Join(Environment.NewLine, lines);
            }
            lines.Add((mix.Chaos ? "Chaos" : "Custom mix") + " · Each level uses what fits from these sources.");
            (string Label, SourceGames Pool)[] rows = [
                ("Loose gems", mix.Gems), ("Objects & scenery", mix.Objects), ("Enemies", mix.Enemies),
                ("Music", mix.Music), ("Level types", mix.Terrain), ("Terrain looks", mix.Looks),
                ("Collectibles", mix.Collectibles)
            ];
            foreach (var group in rows.GroupBy(row => row.Pool))
            {
                string games = string.Join(" + ", RandomSources.Pool(group.Key).Select(game =>
                    game switch { SceneryGame.SpyroTheDragon => "Spyro 1", SceneryGame.Spyro2 => "Spyro 2", _ => "Spyro 3" }));
                lines.Add($"{string.Join(", ", group.Select(row => row.Label))} · {games}");
            }
            var extras = new List<string>();
            if (mix.HuntSize > 0) extras.Add($"{Count(mix.HuntSize, "dragonfly egg")} per level");
            if (mix.Extras.HasFlag(BonusAssets.Signs)) extras.Add("Japanese signs");
            if (mix.Extras.HasFlag(BonusAssets.Crash)) extras.Add("Crash assets");
            if (NewSongs || mix.NewSongs) extras.Add("Brand-new songs");
            lines.Add("Requested extras · " + (extras.Count == 0 ? "None" : string.Join(", ", extras)));
            return string.Join(Environment.NewLine, lines);
        }
    }

    /// <summary>One results window for the three Random Game commands. The footer
    /// stays on screen even for a long campaign or a long list of converted tasks.</summary>
    internal async Task<bool> ReviewRandomGameAsync(SceneryGame host, string heading, string summary,
        IReadOnlyList<RandomGameMade> levels, string help, bool canBuild = true, string? logic = null,
        IReadOnlyList<string>? music = null, IReadOnlyList<string>? tasks = null, long? campaignSeed = null,
        IReadOnlyList<Spyro2RewardRow>? replacements = null, ReviewSettings? settings = null)
    {
        var original = levels.ToDictionary(m => m.LevelId);
        if (host == SceneryGame.YearOfTheDragon) levels = ReviewDistribution(levels);
        bool second = host == SceneryGame.Spyro2;
        string prefix = host switch { SceneryGame.SpyroTheDragon => "", SceneryGame.Spyro2 => "Spyro2", _ => "Yotd" };
        var body = new DockPanel { Margin = new Thickness(20, 16) };
        var dialog = new Window
        {
            Name = second ? "Spyro2Notice" : prefix + "RandomGameMadeDialog", Title = "Random Game",
            Width = 780, Height = 650, CanResize = true, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body
        };
        if (ScreenFit.MaxHeightOver(this) is { } tallest) dialog.MaxHeight = tallest;
        var top = new StackPanel { Spacing = 9, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(top, Dock.Top);
        body.Children.Add(top);
        top.Children.Add(new TextBlock
        {
            Name = second ? "Spyro2NoticeHeading" : prefix + "RandomGameHeading", Text = heading,
            FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap
        });

        var search = new TextBox { Name = "ReviewSearch", PlaceholderText = "Find a level, size, seed, reward or task…", MinHeight = 32 };
        var clear = NewButton("Clear"); clear.Name = "ReviewClear";
        var activities = levels.ToDictionary(m => m.LevelId, m => Activity(host, m, replacements));
        int challenges = activities.Values.Count(a => a.Challenge != null);
        int pickups = activities.Values.Count(a => a.Pickup != null);
        var show = new ComboBox
        {
            Name = "ReviewActivityFilter", IsVisible = challenges + pickups > 0,
            ItemsSource = new[] { "All activities", $"Challenges ({challenges})", $"Task pickups ({pickups})" },
            SelectedIndex = 0, Margin = new Thickness(0, 0, 8, 0), MinWidth = 174
        };
        ToolTip.SetTip(show, "Challenges include fitted hunts, chases and locked chests. Task pickups replace missions tied to the old terrain. A level can have both.");
        var filter = new DockPanel();
        DockPanel.SetDock(show, Dock.Left);
        filter.Children.Add(show);
        DockPanel.SetDock(clear, Dock.Right);
        clear.Margin = new Thickness(8, 0, 0, 0);
        filter.Children.Add(clear);
        filter.Children.Add(search);
        top.Children.Add(filter);

        static bool CheckLevel(RandomGameMade m) => !m.Complete || m.Kind == "its own ground" || m.UnverifiedBranchEnds > 0;
        int toCheck = levels.Count(CheckLevel);
        var options = new DockPanel();
        var detailsToggle = new CheckBox { Name = "ReviewDetails", Content = "Show notes", IsChecked = false };
        var reviewOnly = new CheckBox
        {
            Name = "ReviewProblems", Content = $"Check levels ({toCheck})", IsVisible = toCheck > 0
        };
        ToolTip.SetTip(reviewOnly, "Show levels with original ground, missing rewards or unverified side paths.");
        var toggles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { detailsToggle, reviewOnly } };
        DockPanel.SetDock(toggles, Dock.Left);
        options.Children.Add(toggles);
        Button CopySeed(string name, string what, long value, string hint)
        {
            string number = value.ToString(CultureInfo.InvariantCulture);
            var copy = NewButton($"Copy {what} seed  {number}");
            copy.Name = name;
            copy.HorizontalAlignment = HorizontalAlignment.Right;
            ToolTip.SetTip(copy, hint);
            copy.Click += async (_, _) =>
            {
                try
                {
                    if (dialog.Clipboard is not { } clipboard) throw new InvalidOperationException();
                    await clipboard.SetTextAsync(number);
                    copy.Content = $"Copied {what} seed  {number}";
                }
                catch (Exception)
                {
                    copy.Content = new SelectableTextBlock { Text = number };
                    ToolTip.SetTip(copy, "Clipboard unavailable. Select this number to copy it manually.");
                }
            };
            return copy;
        }
        if (campaignSeed is > 0)
            options.Children.Add(CopySeed("ReviewCopySeed", "game", campaignSeed.Value,
                "Copy the whole game's seed. Use the same settings and source games to repeat it."));
        top.Children.Add(options);

        bool build = false;
        var count = new TextBlock { Name = "ReviewCount", VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
        var copyReport = NewButton("Copy report");
        copyReport.Name = "ReviewCopyReport";
        ToolTip.SetTip(copyReport, "Copy campaign settings and all levels, seeds, totals, activities and notes, including hidden rows.");
        var report = new System.Text.StringBuilder();
        string game = host switch { SceneryGame.SpyroTheDragon => "Spyro the Dragon", SceneryGame.Spyro2 => "Spyro 2", _ => "Year of the Dragon" };
        report.AppendLine($"{game} · {heading}");
        if (campaignSeed is > 0) report.AppendLine($"Game seed {campaignSeed.Value.ToString(CultureInfo.InvariantCulture)}");
        var choices = settings?.Describe(host);
        if (choices != null) report.AppendLine(choices);
        report.AppendLine(summary);
        if (!string.IsNullOrWhiteSpace(logic)) report.AppendLine(logic);
        if (!canBuild) report.AppendLine("Export blocked. Resolve the reported problems before creating a BIN.");
        if (toCheck > 0) report.AppendLine($"Levels to check · {toCheck}");
        var create = NewButton("Create BIN");
        create.Name = prefix + "RandomGameCreateBin";
        create.IsEnabled = canBuild;
        if (!canBuild) ToolTip.SetTip(create, "Resolve the problems listed in the summary before exporting.");
        var ok = NewButton("OK"); ok.Name = second ? "Spyro2NoticeButton0" : prefix + "RandomGameMadeOk";
        StyleModernPrimaryButton(ok, ModernBlue, 90);
        create.Click += (_, _) => { if (canBuild) { build = true; dialog.Close(); } };
        ok.Click += (_, _) => dialog.Close();
        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { copyReport, create, ok } };
        DockPanel.SetDock(buttons, Dock.Right); footer.Children.Add(buttons); footer.Children.Add(count);
        DockPanel.SetDock(footer, Dock.Bottom); body.Children.Add(footer);

        var rows = new StackPanel { Spacing = 11, Margin = new Thickness(0, 0, 12, 0) };
        var scroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        body.Children.Add(scroll);
        static TextBlock Line(string text, double size = 13) => new SelectableTextBlock()
        {
            Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap
        };
        var intro = new StackPanel { Spacing = 6 };
        var totals = Line(summary);
        totals.Name = second ? "Spyro2NoticeText" : prefix + "RandomGameMadeSummary";
        intro.Children.Add(totals);
        if (!string.IsNullOrWhiteSpace(logic))
            intro.Children.Add(new TextBlock { Name = "RandomGameLogicLine", Text = logic, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (choices != null)
        {
            var details = Line(choices);
            details.Name = "ReviewChoices";
            details.LineHeight = 18;
            intro.Children.Add(new Expander
            {
                Name = "ReviewSettings", Header = "Campaign settings and sources", Content = details,
                HorizontalAlignment = HorizontalAlignment.Stretch
            });
        }
        rows.Children.Add(intro);
        var indexed = new List<(Control Row, string Words, bool Level, bool Review, Control? Note, ReviewActivity Activity)>();
        foreach (var m in levels.OrderBy(m => m.LevelId))
        {
            var row = new StackPanel { Spacing = 3 };
            string title = m.Place;
            if (m.Made && m.Name.Length > 0 && m.Name != m.Place) title += "   ·   " + m.Name;
            var label = Line(title, 15);
            label.FontWeight = FontWeight.SemiBold;
            bool terrain = m.Made && m.Kind is not ("its own ground" or "objects re-laid");
            bool seedAvailable = m.Made && m.Seed > 0 && m.Kind != "its own ground";
            if (seedAvailable)
            {
                var titleRow = new DockPanel();
                var copy = CopySeed($"ReviewLevelSeed{m.LevelId}", terrain ? "level" : "object", m.Seed,
                    terrain ? "Copy this level’s seed. To repeat the entire campaign, use Copy game seed above." :
                        "Copy the seed for object placement on the original ground.");
                copy.Margin = new Thickness(8, 0, 0, 0);
                copy.FontSize = 12;
                copy.MinHeight = 26;
                copy.Padding = new Thickness(9, 3);
                DockPanel.SetDock(copy, Dock.Right);
                titleRow.Children.Add(copy);
                label.VerticalAlignment = VerticalAlignment.Center;
                titleRow.Children.Add(label);
                row.Children.Add(titleRow);
            }
            else row.Children.Add(label);
            string layout = m.Kind == "objects re-laid" ? "New object placement" : m.Look;
            string details = !m.Made ? (second ? "Original ground" : "Unchanged") :
                m.Kind == "its own ground" ? "Original ground" :
                !terrain ? layout : string.IsNullOrWhiteSpace(layout) ? m.Size.ToString() : $"{m.Size}   ·   {layout}";
            if (m.Made)
                details += $"   ·   Gems {m.Treasure:N0}/{m.TreasureWanted:N0}" + RandomGameObjectiveCounts(m) +
                    (m.Thieves < m.ThievesWanted ? $", egg thieves {m.Thieves}/{m.ThievesWanted}" : "") +
                    (m.LockedChestWanted && !m.LockedChest ? ", no locked chest" : "") +
                    (m.Doorways > 0 ? $", {m.Doorways} doorways" : "");
            var plan = original[m.LevelId];
            int moved = m.Notes.Count - plan.Notes.Count;
            if (moved > 0) details += "   ·   " + string.Join(" ", m.Notes.Take(moved));
            if (m.Made && (!m.Complete || m.UnverifiedBranchEnds > 0))
            {
                if (m.UnverifiedBranchEnds > 0) details = $"Check {Count(m.UnverifiedBranchEnds, "side path")}   ·   " + details;
                if (!m.Complete) details = "Check totals   ·   " + details;
                label.Foreground = new SolidColorBrush(Color.FromRgb(170, 80, 30));
            }
            row.Children.Add(Line(details));
            var activity = activities[m.LevelId];
            string action = string.Join("   ·   ", new[] { activity.Challenge,
                activity.Pickup == null ? null : $"Task pickups · {activity.Pickup}" }.Where(s => s != null));
            if (action.Length > 0)
            {
                var play = Line(action);
                play.Name = $"ReviewActivity{m.LevelId}";
                play.FontWeight = FontWeight.Medium;
                row.Children.Add(play);
            }
            Control? explanation = null;
            string notes = string.Join(" ", plan.Notes);
            if (notes.Length > 0)
            {
                var note = Line(notes, 12.5);
                note.Opacity = 0.83;
                note.Name = $"ReviewNote{m.LevelId}";
                explanation = note;
                row.Children.Add(note);
            }
            rows.Children.Add(row);
            string seedWords = seedAvailable ? $"Seed {m.Seed}" : "";
            report.AppendLine().AppendLine(CheckLevel(m) ? $"Check · {title}" : title);
            if (seedAvailable) report.AppendLine($"{(terrain ? "Level" : "Object")} seed {m.Seed.ToString(CultureInfo.InvariantCulture)}");
            report.AppendLine(details);
            if (action.Length > 0) report.AppendLine(action);
            if (notes.Length > 0) report.AppendLine(notes);
            indexed.Add((row, $"{title} {details} {seedWords} {action} {notes}", true, CheckLevel(m), explanation, activity));
        }
        var extras = new List<StackPanel>();
        void Section(string name, string title, IReadOnlyList<string>? entries)
        {
            if (entries is not { Count: > 0 }) return;
            var section = new StackPanel { Name = name, Spacing = 4 };
            var label = Line(title, 15); label.FontWeight = FontWeight.SemiBold;
            section.Children.Add(label);
            report.AppendLine().AppendLine(title);
            foreach (string text in entries)
            {
                report.AppendLine(text);
                var row = Line(text);
                section.Children.Add(row);
                indexed.Add((row, text, false, false, null, default));
            }
            extras.Add(section);
            rows.Children.Add(section);
        }
        Section("ReviewMusic", "Music and skies", music);
        Section("YotdRandomGameTaskEggs", "Changes to tasks and characters", tasks);
        // Keep the whole report independent of the transient search and filters.
        string fullReport = report.ToString().TrimEnd();
        copyReport.Click += async (_, _) =>
        {
            try
            {
                if (dialog.Clipboard is not { } clipboard) throw new InvalidOperationException();
                await clipboard.SetTextAsync(fullReport);
                copyReport.Content = "Report copied";
            }
            catch (Exception)
            {
                if (!dialog.IsVisible) return;
                var text = new TextBox { Name = "ReviewReportText", IsReadOnly = true, AcceptsReturn = true,
                    Text = fullReport, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12) };
                var fallback = new Window { Title = "Select and copy the report", Content = text, Width = 530,
                    Height = 380, WindowStartupLocation = WindowStartupLocation.CenterOwner };
                fallback.Opened += (_, _) => { text.Focus(); text.SelectAll(); };
                await fallback.ShowDialog(dialog);
            }
        };
        var empty = Line("No matches. Try the original level name or clear the search.");
        empty.Name = "ReviewEmpty"; rows.Children.Add(empty);
        var instructions = Line(help, 12.5); rows.Children.Add(instructions);

        void Filter()
        {
            var terms = (search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool focus = reviewOnly.IsChecked == true;
            bool all = terms.Length == 0 && !focus && show.SelectedIndex == 0;
            bool expanded = detailsToggle.IsChecked == true || !all || !canBuild;
            int matches = 0, places = 0;
            foreach (var item in indexed)
            {
                if (item.Note != null) item.Note.IsVisible = expanded || item.Review;
                bool included = show.SelectedIndex switch
                {
                    1 => item.Activity.Challenge != null,
                    2 => item.Activity.Pickup != null,
                    _ => true
                };
                item.Row.IsVisible = included && (!focus || item.Review) && terms.All(word => item.Words.Contains(word, StringComparison.OrdinalIgnoreCase));
                if (item.Row.IsVisible) { matches++; if (item.Level) places++; }
            }
            foreach (var section in extras) section.IsVisible = section.Children.Skip(1).Any(c => c.IsVisible);
            intro.IsVisible = all || !canBuild;
            instructions.IsVisible = all;
            empty.IsVisible = matches == 0;
            clear.IsEnabled = !all;
            count.Text = all ? Count(levels.Count, "level", "levels") : $"{places} of {levels.Count} levels" +
                (matches > places ? $"   ·   {Count(matches - places, "note", "notes")}" : "");
            scroll.Offset = default;
        }
        search.TextChanged += (_, _) => Filter();
        detailsToggle.IsCheckedChanged += (_, _) => Filter();
        reviewOnly.IsCheckedChanged += (_, _) => Filter();
        show.SelectionChanged += (_, _) => Filter();
        clear.Click += (_, _) => { show.SelectedIndex = 0; reviewOnly.IsChecked = false; search.Text = ""; search.Focus(); };
        Filter();
        await dialog.ShowDialog(this);
        return build;
    }
}
