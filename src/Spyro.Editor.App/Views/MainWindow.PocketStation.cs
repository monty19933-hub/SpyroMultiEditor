using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

public sealed partial class MainWindow
{
    private sealed class PocketScreen : Control
    {
        private static readonly IBrush Lcd = new SolidColorBrush(Color.Parse("#C4D1A7"));
        private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#26382F"));
        private uint[] _rows = new uint[32];

        public void SetFrame(PocketStation.Screen frame)
        {
            _rows = frame.Rows;
            IsVisible = true;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Lcd, new Rect(Bounds.Size));
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    if ((_rows[y] & (1u << x)) != 0)
                        context.FillRectangle(Ink, new Rect(6 + 4 * x, 6 + 4 * y, 4, 4));
        }
    }

    private Task PocketStationAsync() => ShowNurseryAsync(null);

    private async Task ShowNurseryAsync(PocketStation? nursery)
    {
        var dialog = new Window
        {
            Name = "PocketNursery", Title = "PocketStation  •  Dragonfly nursery", Width = 604, Height = 650,
            MinWidth = 452, MinHeight = 430, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var body = new StackPanel { Margin = new Thickness(22, 16), Spacing = 10 };
        TextBlock Text(string message, int size = 14, bool strong = false) => new()
        {
            Text = message, TextWrapping = TextWrapping.Wrap, FontSize = size,
            FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center
        };
        WrapPanel Row(params Control[] controls)
        {
            var row = new WrapPanel();
            foreach (var c in controls) { c.Margin = new Thickness(0, 0, 10, 4); row.Children.Add(c); }
            return row;
        }
        var cards = new FilePickerFileType("Raw PlayStation card") { Patterns = ["*.mcd", "*.mcr"] };
        async Task<string?> Select(string title, FilePickerFileType type)
        {
            var files = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                { Title = title, AllowMultiple = false, FileTypeFilter = [type] });
            return files.FirstOrDefault()?.TryGetLocalPath();
        }

        bool unsaved = false;
        var discard = new Button { Content = "Discard changes and close", IsVisible = false };
        string? map = null;
        PocketStation.Progress? progress = null;
        int transferPage = 0;
        int[] earnedPages = [];
        string EggName(int index) => transferPage > 0 && progress != null ? progress.EggName(transferPage, index) : $"Egg {index + 1}";
        var slot = new ComboBox { ItemsSource = new[] { "Save 1", "Save 2", "Save 3" }, SelectedIndex = 0, MinWidth = 106 };
        var page = new ComboBox { Name = "PocketPage", MinWidth = 162 };
        var openPage = new Button { Name = "PocketOpenPage", Content = "Transfer page" };
        var pageRow = Row(page, openPage);
        pageRow.IsVisible = false;
        var tally = Text("", 14, true);
        tally.Name = "PocketEarned";
        tally.IsVisible = false;
        void ForgetCard()
        {
            transferPage = 0;
            progress = null;
            earnedPages = [];
            pageRow.IsVisible = tally.IsVisible = false;
        }
        slot.SelectionChanged += (_, _) => ForgetCard();
        var selected = Text("Choose the .eggs.json beside the exact BIN you played.", 13);
        var message = Text("Your original card stays unchanged. Save each transfer under a new name.", 13);
        var count = Text("No transfer open", 17, true);
        var lcd = new PocketScreen { Name = "PocketLcd", IsVisible = false, Width = 140, Height = 140 };
        var choices = new ComboBox { Name = "PocketEggs", MinWidth = 146, MaxWidth = 340, PlaceholderText = "Choose an egg" };
        var slots = Enumerable.Range(0, 4).Select(i => Text($"Slot {i + 1}     Empty")).ToArray();
        var replay = Enumerable.Range(0, 4).Select(i =>
        {
            var button = new Button { Name = $"PocketReplay{i + 1}", Content = "Replay", MinHeight = 26 };
            Avalonia.Automation.AutomationProperties.SetName(button, $"Replay hatch in slot {i + 1}");
            ToolTip.SetTip(button, "Replay the Japanese hatch screens. The card and waiting eggs stay unchanged.");
            return button;
        }).ToArray();
        var fresh = new StackPanel { Spacing = 6 };
        var editor = new StackPanel { Spacing = 7, IsVisible = false };
        var hatch = new Button { Name = "PocketHatch", Content = "Hatch egg" };
        var import = new Button { Name = "PocketImport", Content = "Read game card…", IsEnabled = false };
        void Refresh()
        {
            if (nursery == null) return;
            fresh.IsVisible = false;
            editor.IsVisible = true;
            count.Text = $"{nursery.Pending} waiting     •     {nursery.Occupied} of 4 slots occupied";
            if (!lcd.IsVisible && nursery.Occupied > 0)
            {
                int first = Enumerable.Range(0, 4).First(nursery.SlotOccupied);
                if (nursery.HatchScreens(first + 1).LastOrDefault() is { } infant) lcd.SetFrame(infant);
            }
            choices.ItemsSource = nursery.PendingEggs.Select(EggName).ToArray();
            choices.SelectedIndex = nursery.Pending == 0 ? -1 : 0;
            choices.IsEnabled = hatch.IsEnabled = nursery.Pending > 0 && nursery.Occupied < 4;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Text = $"Slot {i + 1}     {nursery.NurseryInfo(i)}";
                replay[i].IsVisible = nursery.SlotOccupied(i);
            }
        }
        async Task TryAsync(Func<Task> work)
        {
            body.IsEnabled = false;
            try { await work(); }
            catch (Exception ex) { message.Text = ex.Message; }
            finally { body.IsEnabled = true; }
        }
        var select = new Button { Name = "PocketMap", Content = "Choose egg map…" };
        select.Click += async (_, _) => await TryAsync(async () =>
        {
            var path = await Select("Egg map from Create BIN", new FilePickerFileType("Egg map") { Patterns = ["*.eggs.json"] });
            if (path == null) return;
            var hunt = PocketHunt.Read(path);
            map = path;
            selected.Text = $"{Path.GetFileName(path)}   •   Spyro {hunt.Host}   •   {hunt.Eggs.Length} placed";
            ForgetCard();
            slot.SelectedIndex = 0;
            slot.IsEnabled = hunt.Host != 2;
            import.IsEnabled = true;
            message.Text = hunt.Host == 2 ? "Spyro 2 currently reads Save 1." : "Select the save you played. Only pages with earned eggs will appear.";
        });
        async Task OpenPageAsync()
        {
            if (progress is not { } snapshot || (uint)page.SelectedIndex >= earnedPages.Length) return;
            int group = earnedPages[page.SelectedIndex];
            string? japan = ResolveUniversalJapaneseSource()?.ImagePath;
            japan ??= await Select("Original Spyro the Dragon (Japan) disc", new FilePickerFileType("Japanese BIN") { Patterns = ["*.bin"] });
            if (japan == null) return;
            message.Text = "Loading the Japanese PocketStation program…";
            nursery = await Task.Run(() => PocketStation.Transfer(japan, snapshot, group));
            transferPage = group;
            unsaved = true;
            message.Text = $"Page {group} of {snapshot.Pages}. Names refer to original level slots. Save now or hatch here first.";
            Refresh();
        }
        openPage.Click += async (_, _) => await TryAsync(OpenPageAsync);
        import.Click += async (_, _) => await TryAsync(async () =>
        {
            if (map == null) return;
            string? raw = await Select("Card containing your saved US game", cards);
            if (raw == null) return;
            ForgetCard();
            int file = slot.SelectedIndex + 1;
            progress = await Task.Run(() => PocketStation.Inspect(map, raw, file));
            earnedPages = progress.EarnedPages;
            tally.Text = $"{Path.GetFileName(raw)} · Save {file} · {progress.Earned} of {progress.Hunt.Eggs.Length} eggs found";
            tally.IsVisible = true;
            if (earnedPages.Length == 0)
            {
                message.Text = "No earned eggs found. Check the save slot and the egg map for the game you played.";
                return;
            }
            page.ItemsSource = earnedPages.Select(p => $"Page {p} · {progress.OnPage(p).Length} earned").ToArray();
            page.SelectedIndex = 0;
            pageRow.IsVisible = true;
            message.Text = "Each page becomes a separate transfer of up to 64 eggs.";
            if (earnedPages.Length == 1) await OpenPageAsync();
        });
        var resume = new Button { Name = "PocketResume", Content = "Open an existing transfer…" };
        resume.Click += async (_, _) => await TryAsync(async () =>
        {
            string? path = await Select("Reopen a PocketStation transfer", cards);
            if (path == null) return;
            nursery = PocketStation.Resume(path);
            ForgetCard();
            message.Text = $"Opened {Path.GetFileName(path)}. Changes stay here until you save a new card.";
            Refresh();
        });
        async Task PlayHatchAsync(PocketStation card, int number)
        {
            editor.IsEnabled = false;
            try
            {
                foreach (var screen in card.HatchScreens(number))
                {
                    if (!dialog.IsVisible) return;
                    lcd.SetFrame(screen);
                    await Task.Delay(screen.Ticks * 8);
                }
            }
            finally { editor.IsEnabled = true; }
        }
        for (int i = 0; i < replay.Length; i++)
        {
            int number = i + 1;
            replay[i].Click += async (_, _) =>
            {
                if (nursery == null || !nursery.SlotOccupied(number - 1)) return;
                try { await PlayHatchAsync(nursery, number); }
                catch (Exception ex) { message.Text = ex.Message; }
            };
        }
        hatch.Click += async (_, _) =>
        {
            if (nursery == null || choices.SelectedIndex < 0) return;
            try
            {
                int index = nursery.PendingEggs[choices.SelectedIndex];
                var result = nursery.Hatch(index);
                unsaved = true;
                discard.IsVisible = false;
                hatch.IsEnabled = choices.IsEnabled = false;
                message.Text = $"Hatching {EggName(index)}…";
                await PlayHatchAsync(nursery, result.Slot);
                if (unsaved && !discard.IsVisible)
                    message.Text = $"{EggName(index)} hatched in slot {result.Slot}  •  Breed {result.Breed}. Save a new card to keep it.";
                Refresh();
            }
            catch (Exception ex) { Refresh(); message.Text = ex.Message; }
        };
        var save = new Button { Name = "PocketSave", Content = "Save a new card…" };
        save.Click += async (_, _) => await TryAsync(async () =>
        {
            if (nursery == null) return;
            var output = await dialog.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "New PocketStation card", DefaultExtension = "mcd", FileTypeChoices = [cards],
                SuggestedFileName = $"Sparx-{DateTime.Now:yyyyMMdd-HHmmss}.mcd"
            });
            if (output?.TryGetLocalPath() is not { } dest) return;
            if (File.Exists(dest)) { message.Text = "That name already exists. Choose a new name to keep both cards."; return; }
            nursery.SaveNew(dest);
            unsaved = false;
            discard.IsVisible = false;
            message.Text = $"Saved {dest}";
            _statusText.Text = message.Text;
        });
        body.Children.Add(Text("Dragonfly nursery", 24, true));
        fresh.Children.Add(Text("Save in the game after finding a Japanese dragonfly egg. Close the emulator before opening its memory card."));
        fresh.Children.Add(Text("New transfer", 17, true));
        fresh.Children.Add(Row(select, slot));
        fresh.Children.Add(selected);
        fresh.Children.Add(import);
        fresh.Children.Add(pageRow);
        fresh.Children.Add(new Separator());
        fresh.Children.Add(Text("Continue hatching", 17, true));
        fresh.Children.Add(resume);
        editor.Children.Add(count);
        editor.Children.Add(Row(choices, hatch));
        var column = new StackPanel { Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < slots.Length; i++) column.Children.Add(Row(slots[i], replay[i]));
        editor.Children.Add(Row(lcd, column));
        editor.Children.Add(Text("Replay shows the hatch again without using another egg. Keep this card for personal play. It contains the Japanese program.", 13));
        var back = new Button { Name = "PocketBack", Content = "Other transfers" };
        ToolTip.SetTip(back, "After saving, return to the egg map or transfer another earned page.");
        back.Click += (_, _) =>
        {
            if (unsaved)
            {
                message.Text = "Save this transfer under a new name before opening another.";
                return;
            }
            nursery = null;
            transferPage = 0;
            lcd.IsVisible = editor.IsVisible = false;
            fresh.IsVisible = true;
            message.Text = earnedPages.Length > 0 ? "Select an earned page or read another card." : "Choose an egg map or open a transfer.";
        };
        editor.Children.Add(Row(save, back));
        body.Children.Add(tally);
        body.Children.Add(fresh);
        body.Children.Add(editor);
        body.Children.Add(new Separator());
        body.Children.Add(message);
        var done = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right };
        done.Click += (_, _) => dialog.Close();
        var viewer = new ScrollViewer { Content = body };
        dialog.Closing += (_, e) =>
        {
            if (!unsaved) return;
            e.Cancel = true;
            message.Text = "This transfer has unsaved changes. Save a new card to keep them, or discard the changes.";
            discard.IsVisible = true;
            viewer.ScrollToEnd();
        };
        discard.Click += (_, _) => { unsaved = false; dialog.Close(); };
        body.Children.Add(Row(discard, done));
        if (nursery != null)
        {
            message.Text = "Choose an egg to hatch or replay an occupied slot. Save a new card to keep changes.";
            Refresh();
        }
        dialog.Content = viewer;
        await dialog.ShowDialog(this);
    }
}
