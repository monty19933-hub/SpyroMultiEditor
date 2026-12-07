using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Persistence;

namespace Spyro.Editor.App.Views;

public sealed partial class MainWindow
{
    private CrossoverHatchlingScope UseProjectCrossoverHatchling()
    {
        try { return new(CrossoverHatchlingSettings.Load(_workspace.RootPath)); }
        catch (JsonException error) { throw new InvalidDataException("Choose the crossover hatchling again. The saved choice could not be read.", error); }
    }

    private async Task ChooseCrossoverHatchlingAsync()
    {
        if (_createBinBusy || _spyro2Building || _workspaceTransitionBusy) return;
        string workspace = _workspace.RootPath;
        CrossoverHatchling current = CrossoverHatchling.Miles;
        try { current = CrossoverHatchlingSettings.Load(workspace); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            _statusText.Text = error.Message;
        }

        var choices = new ComboBox
        {
            Name = "CrossoverHatchlingChoice",
            ItemsSource = Enum.GetValues<CrossoverHatchling>(),
            SelectedItem = current,
            MinWidth = 160,
        };
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock
        {
            Text = "Choose the Sunny Villa dragon that hatches from crossover eggs in your Spyro the Dragon and Spyro 2 exports.",
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(choices);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        Button cancel = NewButton("Cancel"), save = NewButton("Save");
        save.Name = "SaveCrossoverHatchling";
        StyleModernPrimaryButton(save, ModernBlue, 90);
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        content.Children.Add(buttons);

        var dialog = new Window
        {
            Name = "CrossoverHatchlingDialog",
            Title = "Crossover Hatchling",
            Width = 435,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = content,
        };
        cancel.Click += (_, _) => dialog.Close(false);
        save.Click += (_, _) => dialog.Close(true);

        if (!await dialog.ShowDialog<bool>(this) || choices.SelectedItem is not CrossoverHatchling selected) return;
        try
        {
            CrossoverHatchlingSettings.Save(workspace, selected);
            SetSpyro2Check(null);
            _statusText.Text = $"Crossover eggs will hatch {selected} in the next BIN you create.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _statusText.Text = "Could not save the crossover hatchling. " + error.Message;
        }
    }
}
