using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Create › New Level from Spyro 2: Ripto's Rage!… (Spyro the Dragon's tab): the open level's place is taken by
/// a Spyro 2 level rebuilt from the user's Spyro 2 disc (<see cref="Spyro2LevelImport"/>), the way Year of the Dragon's
/// levels are. The level keeps Spyro 2's swimming rule: Spyro swims in its water (NativeSwimming), unless the owner drains it.</summary>
public sealed partial class MainWindow
{
    internal sealed record Spyro2LevelChoice(Spyro2Level Level, Spyro2LevelPart Part, bool HotGroundIsDeadly, bool FillIn = true, bool Drain = false);
    /// <summary>Answers the Spyro 2 level dialog in tests (null: cancel).</summary>
    internal Func<Spyro2LevelChoice?>? Spyro2LevelChoiceForTesting { get; set; }

    private async Task NewLevelFromSpyro2Async()
    {
        if (!ReadyForOtherGameLevel()) return;
        var slot = _currentLevel!; string root = _workspace.RootPath;
        var choice = Spyro2LevelChoiceForTesting != null ? Spyro2LevelChoiceForTesting() : await ShowSpyro2LevelDialogAsync(slot.DisplayName, OwnerLevelName(slot));
        if (choice == null || _currentLevel != slot || _workspace.RootPath != root) return;
        string disc = Spyro2DiscLocator.Find(_workspace);
        if (!Spyro2DiscLocator.IsUsable(disc)) { _statusText.Text = "Choose your Spyro 2: Ripto's Rage! disc first."; return; }
        var level = choice.Level; var catalog = _retailCatalog;
        string partName = choice.Part switch { Spyro2LevelPart.StartHalf => " (where it begins)", Spyro2LevelPart.OtherHalf => " (the rest)", _ => "" };
        await NewLevelFromOtherGameAsync(slot, new("Spyro 2", level.Name + partName, Spyro2LevelImport.Slug(level) + (choice.Part == Spyro2LevelPart.OtherHalf ? "-2" : ""), choice.FillIn,
            async (binding, usa, pictures, progress, token) =>
            {
                var r = await Task.Run(() => Spyro2LevelImport.ImportAsync(disc, level, usa, catalog, binding,
                    new Spyro2LevelImportOptions { PictureFolder = pictures, Part = choice.Part, HotGroundIsDeadly = choice.HotGroundIsDeadly }, progress, token), token);
                if (choice.Drain) r = r with { Scene = Spyro.Editor.Core.Exporting.NativeSwimming.Drain(r.Scene) };
                return (r.ApplyTo, r.Scene.Name, PlainImportSummary(r.Report, r.Scene, choice.Drain));
            }));
    }

    private async Task<Spyro2LevelChoice?> ShowSpyro2LevelDialogAsync(string levelName, string slotName)
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock { Text = $"Make {levelName} into a Spyro 2 level?", FontSize = 20, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var levels = Spyro2Levels.All.ToList();
        string Label(Spyro2Level l) => l.Kind switch
        {
            Spyro2LevelKind.Homeworld => l.Name + " (homeworld)", Spyro2LevelKind.Speedway => l.Name + " (speedway course)",
            Spyro2LevelKind.Boss => l.Name + " (boss arena)", Spyro2LevelKind.Bonus => l.Name + " (bonus level)", _ => l.Name,
        };
        var pick = new ComboBox { Name = "Spyro2LevelChoice", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = levels.Select(Label).ToArray(), SelectedIndex = 1 };
        var half = new ComboBox { Name = "Spyro2LevelHalf", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = new[] { "The half where it begins", "The rest of it" }, SelectedIndex = 0 };
        var note = new TextBlock { Name = "Spyro2LevelNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) };
        void Refresh()
        {
            var l = levels[Math.Max(0, pick.SelectedIndex)];
            half.IsVisible = Spyro2LevelImport.TooBigWhole.Contains(l.Name);
            note.Text = (Spyro2LevelImport.Note(l) is { } n ? n + "\n" : "") +
                "Spyro swims in its water as in Spyro 2 (□ dives where it is deep), unless you drain it. When it's built, the places reached by swimming are listed; Fill In keeps its dragons and gems out of them.";
        }
        pick.SelectionChanged += (_, _) => Refresh();
        content.Children.Add(pick); content.Children.Add(half); content.Children.Add(note);
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = $"Its ground, walls, textures, water and lava are rebuilt from your Spyro 2 disc and take the place of {levelName}'s terrain and objects. A recovery copy of {levelName} is saved first: ☰ › Restore Before Clear… brings it back.\n" +
                   $"Building takes about a minute. The line under the level's treasure then says which of {slotName}'s dragons, egg thieves and Return Home it still needs. Spyro 2's characters, gems and enemies are not brought over.",
        });
        var hot = new CheckBox { Name = "Spyro2HotGroundDeadly", Content = "Lava and acid are deadly at once (otherwise they burn and throw Spyro back, as in Spyro 2)", IsChecked = false };
        var fill = new CheckBox { Name = "Spyro2FillIn", Content = $"Then put in {slotName}'s dragons and egg thieves, Return Home and gems (you can move them afterwards)", IsChecked = true };
        var drain = new CheckBox { Name = "Spyro2DrainWater", Content = "Drain its water: Spyro walks on the pools' floors (otherwise he swims in it, as in Spyro 2)", IsChecked = false };
        content.Children.Add(hot); content.Children.Add(drain); content.Children.Add(fill);
        var discNote = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(168, 98, 0)) };
        var chooseDisc = NewButton("Choose Spyro 2 disc…"); chooseDisc.Name = "Spyro2ChooseDisc";
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        Button cancel = NewButton("Cancel"), confirm = NewButton("Make Level");
        cancel.Name = "Spyro2LevelCancel"; confirm.Name = "Spyro2LevelConfirm";
        void RefreshDisc()
        {
            bool ok = Spyro2DiscLocator.IsUsable(Spyro2DiscLocator.Find(_workspace));
            discNote.Text = ok ? "" : "This needs your Spyro 2: Ripto's Rage! (USA) disc image. Nothing from that game ships with the editor.";
            discNote.IsVisible = chooseDisc.IsVisible = !ok; confirm.IsEnabled = ok;
        }
        chooseDisc.Click += async (_, _) =>
        {
            var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions { Title = "Select your Spyro 2: Ripto's Rage! (USA) disc image (.bin)", AllowMultiple = false });
            if (files.FirstOrDefault()?.Path.LocalPath is not { } picked) return;
            try { string bin = DiscImageLocator.ResolveImagePath(picked); await Task.Run(() => Spyro2DiscLocator.Configure(_workspace, bin)); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { discNote.Text = e.Message; return; }
            RefreshDisc();
        };
        content.Children.Add(discNote); content.Children.Add(chooseDisc);
        var dialog = new Window { Name = "Spyro2LevelDialog", Title = "New Level from Spyro 2: Ripto's Rage!", Width = 580, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        cancel.Click += (_, _) => dialog.Close(false); confirm.Click += (_, _) => dialog.Close(true);
        StyleModernPrimaryButton(confirm, ModernBlue, 132); actions.Children.Add(cancel); actions.Children.Add(confirm); content.Children.Add(actions);
        Refresh(); RefreshDisc();
        if (!await dialog.ShowDialog<bool>(this) || pick.SelectedIndex < 0) return null;
        var level = levels[pick.SelectedIndex];
        var part = !Spyro2LevelImport.TooBigWhole.Contains(level.Name) ? Spyro2LevelPart.Whole : half.SelectedIndex == 1 ? Spyro2LevelPart.OtherHalf : Spyro2LevelPart.StartHalf;
        return new(level, part, hot.IsChecked == true, fill.IsChecked == true, drain.IsChecked == true);
    }
}
