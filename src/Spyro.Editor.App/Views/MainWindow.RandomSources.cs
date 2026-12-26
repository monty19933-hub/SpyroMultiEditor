using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

public sealed partial class MainWindow
{
    private static Control SignEditor(string prefix, string? current, Action<string?> save)
    {
        var text = new TextBox { Name = prefix + "SignHint", Text = current ?? "",
            PlaceholderText = "Automatic level hint", MaxLength = UniversalSpecialBehaviors.SignLineMaxChars };
        var apply = new Button { Name = prefix + "ApplySign", Content = "Set hint", HorizontalAlignment = HorizontalAlignment.Left };
        apply.Click += (_, _) =>
        {
            string clean = UniversalSpecialBehaviors.NormalizeSignLine(text.Text ?? "").Trim();
            text.Text = clean;
            string? value = clean.Length == 0 ? null : clean;
            if (value == current) return;
            save(value);
            current = value;
        };
        return new StackPanel { Spacing = 5, Children = { Spyro2Line("Flame this sign to read it. Use up to 24 letters, digits or basic punctuation. Clear for an automatic hint.", true), text, apply } };
    }

    // Keep simple presets and existing saved games intact until the user opts in.
    private sealed class SourcePicker
    {
        public RandomSources? Value { get; set; }
        /// <summary>"Brand-new songs": asked for with or without a mix of sources.</summary>
        public required CheckBox NewSongsBox { get; init; }
        public bool NewSongs => NewSongsBox.IsChecked == true;
        public event Action? Changed;
        public void Notify() => Changed?.Invoke();
    }

    private SourcePicker AddSourcePicker(StackPanel panel, string prefix, SceneryGame host, RandomSources? previous,
        bool first, bool second, bool third, params Control[] automatic)
    {
        var available = (first ? SourceGames.Spyro1 : 0) | (second ? SourceGames.Spyro2 : 0) |
            (third ? SourceGames.Spyro3 : 0) | RandomSources.Bit(host);
        var own = RandomSources.Bit(host);
        bool japan = first && File.Exists(UniversalJapaneseDiscLocator.Find(_workspace));
        bool warped = first && File.Exists(CrashWarpedDiscLocator.Find(_workspace));
        var extras = (japan ? BonusAssets.DragonflyEggs | BonusAssets.Signs : 0) | (warped ? BonusAssets.Crash : 0);
        // A random game asks with or without a mix; the Random Level window has a row for it in its own Music list.
        bool wholeGame = prefix.EndsWith("RandomGame", StringComparison.Ordinal);
        var newSongs = new CheckBox { Name = prefix + "NewSongs", Content = "Brand-new songs", IsChecked = previous?.NewSongs == true };
        ToolTip.SetTip(newSongs, "Every level made plays a song nobody has heard, made from its seed with the sounds in the music on your own discs. " +
            "The Music row says whose sounds are used. When a game can't hold a song for every level, levels that look alike share one.");
        var picker = new SourcePicker { NewSongsBox = newSongs };
        var custom = new CheckBox { Name = prefix + "Sources", Content = "Choose sources", IsChecked = previous != null };
        var chaos = new CheckBox { Name = prefix + "Chaos", Content = "Chaos", IsChecked = previous?.Chaos == true };
        ToolTip.SetTip(custom, "Choose separate games for gems, scenery, enemies, music, level types, terrain looks and rewards.");
        ToolTip.SetTip(chaos, "Use all available games. Keep routes, doors, rewards and memory checks. Clear Chaos to restore your choices.");
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { custom, chaos, newSongs } });
        // One explicit, project-local slot shared by all level, world and game dialogs.
        // Reading a mix never changes the saved recipe, even with fewer discs open.
        var path = Path.Combine(_workspace.RootPath, "_local", "settings", "random-source-mix.json");
        Button MixButton(string id, string caption, string help)
        {
            var b = new Button { Name = prefix + id, Content = caption, MinHeight = 26 };
            ToolTip.SetTip(b, help);
            ToolTip.SetShowOnDisabled(b, true);
            return b;
        }
        var local = MixButton("HostMix", "Host only", "Start with this game's sources and no bonus imports.");
        var save = MixButton("SaveMix", "Save mix", "Replace this project's saved source mix. Level seeds and counts stay separate.");
        var load = MixButton("LoadMix", "Load mix", "Use the mix saved in this project, including in the other two editors.");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { local, save, load } };
        var report = new TextBlock { Name = prefix + "MixStatus", FontSize = 12, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        panel.Children.Add(actions);
        panel.Children.Add(report);
        void Say(string message) { report.Text = message; report.IsVisible = true; }
        var body = new StackPanel { Spacing = 2 };
        panel.Children.Add(body);
        StackPanel Row(string title)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = title, Width = 152, VerticalAlignment = VerticalAlignment.Center });
            body.Children.Add(row);
            return row;
        }
        var titles = Row("Sources");
        foreach (var title in new[] { "Spyro 1", "Spyro 2", "Spyro 3" })
            titles.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Width = 65, FontSize = 12 });
        bool busy = true;
        Action? refresh = null;
        var cells = new List<(CheckBox Box, SourceGames Bit, int Row)>();
        var rows = new List<Action<SourceGames>>();
        Func<SourceGames> Add(string id, string title, SourceGames? was, bool any = false, bool objectives = false)
        {
            var line = Row(title);
            int index = body.Children.Count;
            var allowed = any ? SourceGames.All : available;
            var selected = (was ?? (objectives ? own : allowed)) & allowed;
            if (selected == 0 || objectives) selected |= own;
            foreach (var source in new[] { SourceGames.Spyro1, SourceGames.Spyro2, SourceGames.Spyro3 })
            {
                bool locked = objectives && source == own;
                var box = new CheckBox { Name = prefix + "From" + id + source, Width = 65, MinHeight = 26,
                    IsEnabled = !locked && (allowed & source) != 0, IsChecked = (selected & source) != 0 };
                string label = objectives ? source switch { SourceGames.Spyro1 => "Dragon rescues", SourceGames.Spyro2 => "Orbs", _ => "Dragon eggs" } : title + " from " + source;
                Avalonia.Automation.AutomationProperties.SetName(box, label);
                ToolTip.SetTip(box, locked ? "The host game keeps its story objectives." : !box.IsEnabled ? "Open this game's disc first." : label);
                ToolTip.SetShowOnDisabled(box, true);
                line.Children.Add(box);
                cells.Add((box, source, index));
                box.IsCheckedChanged += (_, _) =>
                {
                    if (busy) return;
                    if (!cells.Any(x => x.Row == index && x.Box.IsChecked == true)) { box.IsChecked = true; return; }
                    refresh?.Invoke();
                };
            }
            rows.Add(mask =>
            {
                foreach (var cell in cells.Where(c => c.Row == index)) cell.Box.IsChecked = (mask & cell.Bit) != 0;
            });
            return () => cells.Where(x => x.Row == index && x.Box.IsChecked == true).Aggregate(SourceGames.None, (m, x) => m | x.Bit);
        }
        var gems = Add("Gems", "Loose gems", previous?.Gems);
        var objects = Add("Objects", "Objects & scenery", previous?.Objects);
        var enemies = Add("Enemies", "Enemies", previous?.Enemies);
        var music = Add("Music", "Music", previous?.Music);
        var terrain = Add("Terrain", "Level types", previous?.Terrain, any: true);
        var looks = Add("Looks", "Terrain looks", previous?.Looks);
        var rewards = Row("");
        foreach (var label in new[] { "Dragons", "Orbs", "Eggs" })
            rewards.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold, Width = 65, FontSize = 12 });
        var collectibles = Add("Rewards", "Collectibles", previous?.Collectibles, objectives: true);
        CheckBox Extra(string label, BonusAssets flag)
        {
            var box = new CheckBox { Name = prefix + flag, Content = label, IsEnabled = (extras & flag) != 0,
                IsChecked = (extras & flag & (previous?.Extras ?? 0)) != 0 };
            if (!box.IsEnabled)
            {
                ToolTip.SetTip(box, !first ? "Open the Spyro 1 disc first." : flag == BonusAssets.Crash
                    ? "Choose the Crash Warped disc in Spyro 1 › Add Object."
                    : "Choose the Japanese Spyro 1 disc in Spyro 1 › Add Object.");
                ToolTip.SetShowOnDisabled(box, true);
            }
            box.IsCheckedChanged += (_, _) => refresh?.Invoke();
            body.Children.Add(box);
            return box;
        }
        var egg = Extra("Dragonfly eggs · Japan", BonusAssets.DragonflyEggs);
        var sign = Extra("Signs · Japan", BonusAssets.Signs);
        var crash = Extra("Crash Warped crates & creatures", BonusAssets.Crash);
        var count = new ComboBox { Name = prefix + "EggsPerLevel", MinWidth = 70,
            ItemsSource = Enumerable.Range(1, RandomSources.MaxHuntSize).ToArray(),
            SelectedIndex = Math.Clamp(previous?.EggsPerLevel ?? 1, 1, RandomSources.MaxHuntSize) - 1 };
        Avalonia.Automation.AutomationProperties.SetName(count, "Dragonfly eggs per level");
        ToolTip.SetTip(count, "Target for each eligible level. A small level may fit fewer. Separate from dragon eggs and story rewards.");
        count.SelectionChanged += (_, _) => refresh?.Invoke();
        var hunt = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = {
            new TextBlock { Text = "Dragonfly eggs per level", VerticalAlignment = VerticalAlignment.Center }, count } };
        // Counts remain editable in Chaos and survive a change of source mix.
        panel.Children.Add(hunt);
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.82 };
        body.Children.Add(hint);
        // Audition Chaos without losing a hand-picked set when it is turned off again.
        var choices = cells.Select(c => c.Box).Concat(new[] { egg, sign, crash }).ToArray();
        bool?[]? beforeChaos = null;
        bool? songsBeforeChaos = null;
        var defaults = automatic.Select(c => c.IsEnabled).ToArray();
        void Refresh()
        {
            if (busy) return;
            busy = true;
            bool enabled = custom.IsChecked == true, all = chaos.IsChecked == true;
            report.IsVisible = false;
            actions.IsVisible = enabled;
            save.IsEnabled = !all;
            load.IsEnabled = File.Exists(path);
            body.IsVisible = enabled;
            body.IsEnabled = !all;
            newSongs.IsVisible = wholeGame || enabled;
            var full = RandomSources.Everything(available, extras, host);
            if (all)
            {
                beforeChaos ??= choices.Select(b => b.IsChecked).ToArray();
                foreach (var cell in cells) if (cell.Box.IsEnabled) cell.Box.IsChecked = true;
                egg.IsChecked = full.Extras.HasFlag(BonusAssets.DragonflyEggs);
                sign.IsChecked = japan;
                crash.IsChecked = warped;
            }
            else if (beforeChaos != null)
            {
                for (int i = 0; i < choices.Length; i++) choices[i].IsChecked = beforeChaos[i];
                beforeChaos = null;
            }
            bool conflict = host == SceneryGame.SpyroTheDragon && collectibles() != own;
            egg.IsEnabled = japan;
            var include = (egg.IsChecked == true ? BonusAssets.DragonflyEggs : 0) |
                (sign.IsChecked == true ? BonusAssets.Signs : 0) | (crash.IsChecked == true ? BonusAssets.Crash : 0);
            picker.Value = !enabled ? null : all ? full : new(gems(), objects(), enemies(), music(), terrain(), looks(), collectibles(), include);
            hunt.IsVisible = enabled && japan && egg.IsChecked == true;
            if (picker.Value is { } recipe) picker.Value = recipe with { EggsPerLevel = Math.Max(1, count.SelectedIndex + 1), NewSongs = newSongs.IsChecked == true };
            hint.Text = "Choose one or more games per row. Story rewards stay. Imports need free space." +
                (wholeGame
                    ? " Checked rewards with a total of 0 use one per eligible level. Clear a box to omit them."
                    : " Checked guest rewards default to one per level.") +
                (host != SceneryGame.SpyroTheDragon ? " Sequels share a gem cut. Find bonus eggs by touch. Flame signs up close for hints." : "") +
                (conflict ? " Dragonfly eggs are saved bonuses when guest rewards use the inventory column." : "") +
                (!japan || !warped ? " Choose bonus discs in Spyro 1 › Add Object." : "");
            for (int i = 0; i < automatic.Length; i++) automatic[i].IsEnabled = !enabled && defaults[i];
            busy = false;
            picker.Notify();
        }
        void Apply(RandomSources mix)
        {
            busy = true;
            beforeChaos = null;
            songsBeforeChaos = null;
            custom.IsChecked = true;
            chaos.IsChecked = false;
            newSongs.IsChecked = mix.NewSongs;
            SourceGames[] masks = [mix.Gems, mix.Objects, mix.Enemies, mix.Music, mix.Terrain, mix.Looks, mix.Collectibles];
            for (int i = 0; i < rows.Count; i++) rows[i](masks[i]);
            egg.IsChecked = mix.Extras.HasFlag(BonusAssets.DragonflyEggs);
            sign.IsChecked = mix.Extras.HasFlag(BonusAssets.Signs);
            crash.IsChecked = mix.Extras.HasFlag(BonusAssets.Crash);
            busy = false;
            Refresh();
        }
        local.Click += (_, _) => Apply(new(own, own, own, own, own, own, own));
        save.Click += (_, _) =>
        {
            if (picker.Value is not { Chaos: false } mix || !mix.Valid()) return;
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(temp, JsonSerializer.Serialize(mix with { EggsPerLevel = 1 }));
                File.Move(temp, path, overwrite: true);
                load.IsEnabled = true;
                Say("Mix saved for all three editors in this project.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Say("Could not save the mix. " + ex.Message);
                try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        };
        load.Click += (_, _) =>
        {
            RandomSources? stored;
            try
            {
                stored = JsonSerializer.Deserialize<RandomSources>(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Say("Could not read the saved mix. Your choices are unchanged.");
                return;
            }
            if (stored is not { Chaos: false } || !stored.Valid())
            {
                Say("The saved mix is invalid. Your choices are unchanged.");
                return;
            }
            var mix = stored.ForHost(host, available, extras);
            Apply(mix);
            Say(mix == stored ? "Saved mix loaded." :
                "Adjusted for open discs and required story rewards. Empty rows use this game. Your saved mix is unchanged.");
        };
        refresh = Refresh;
        custom.IsCheckedChanged += (_, _) => { if (custom.IsChecked != true) chaos.IsChecked = false; Refresh(); };
        // Chaos brings brand-new songs too (they can be unticked); clearing it brings back what was ticked before.
        chaos.IsCheckedChanged += (_, _) =>
        {
            if (busy) return;
            if (chaos.IsChecked == true)
            {
                custom.IsChecked = true;
                songsBeforeChaos ??= newSongs.IsChecked;
                newSongs.IsChecked = true;
            }
            else if (songsBeforeChaos is { } was) { newSongs.IsChecked = was; songsBeforeChaos = null; }
            Refresh();
        };
        newSongs.IsCheckedChanged += (_, _) => Refresh();
        busy = false;
        Refresh();
        return picker;
    }
}
