using Avalonia.Controls;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 tab's fly-in switch (Look card), and the words the Random Level and Random Game windows use for it
/// (Core <see cref="Spyro2FlyIn"/>).</summary>
public partial class MainWindow
{
    internal const string FlyInText = "Fly-in when Spyro enters (like Spyro the Dragon)";
    internal const string Spyro2FlyInTip = "When Spyro comes into the level he glides down from the sky onto its start, with \"Entering …\" written at the top in Spyro 2's lettering, and every gem already found there flies into a Spyro 2 chest in front of him: Spyro 2's gems in their colours and Spyro the Dragon's gems in theirs. ✕ skips it. Off unless you choose it; the homeworlds, speedways and boss arenas never have one.";

    /// <summary>The level's fly-in switch on the Look card.</summary>
    private void AddSpyro2FlyInControls(StackPanel panel, Spyro2Level level)
    {
        panel.Children.Add(ModernSectionHeading("Fly-in"));
        var box = new CheckBox { Name = "Spyro2FlyIn", Content = FlyInText, IsChecked = Spyro2LookEditing.HasFlyIn(_spyro2Edits, level) };
        ToolTip.SetTip(box, Spyro2FlyInTip);
        var note = Spyro2Line(Spyro2FlyIn.Refusal(level) ?? "Off unless chosen. Create BIN writes it into the level; ✕ skips it in the game.", true);
        note.Name = "Spyro2FlyInNote";
        if (Spyro2FlyIn.Refusal(level) is not null) { box.IsChecked = false; box.IsEnabled = false; }
        box.IsCheckedChanged += (_, _) =>
        {
            bool on = box.IsChecked == true;
            if (on == Spyro2LookEditing.HasFlyIn(_spyro2Edits, level)) return;
            try
            {
                Spyro2LookEditing.SetFlyIn(_spyro2Edits, level, on);
                Spyro2Changed();
                _spyro2Status.Text = on ? $"{Spyro2NameOf(_spyro2Level!)} has a fly-in in your game." : $"{Spyro2NameOf(_spyro2Level!)} has no fly-in again.";
            }
            catch (InvalidDataException e) { box.IsChecked = false; note.Text = e.Message; }
        };
        panel.Children.Add(box); panel.Children.Add(note);
    }

    // (Random Level and Random Game give their levels the fly-in through GiveSpyro2FlyInAsync, each level measured as
    // Create BIN measures it with one: MainWindow.RandomGame.Spyro2Fit.cs.)
}
