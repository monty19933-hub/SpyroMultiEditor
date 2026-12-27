using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Game › Who you play as, on the Spyro 2 and Year of the Dragon tabs: Spyro, or Hunter the cheetah in the whole game
/// Create BIN makes (<see cref="Spyro2Hunter"/>, <see cref="Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonHunter"/>); saved with
/// the game's other changes. (Spyro the Dragon's is Spyro's look, MainWindow.SpyroLook.cs.)</summary>
public partial class MainWindow
{
    internal const string PlayAsTitle = "Who you play as";
    private const string PlayAsMoves =
        "Hunter the cheetah takes Spyro's place with his own moves. Circle shoots his bow instead of flaming: the arrow goes to " +
        "the nearest enemy, chest or vase in front of him and does what Spyro's flame does. Square runs on all fours like a " +
        "cheetah, faster than Spyro's charge, and rams what the charge rams. Gliding brings out the wings he wears in the " +
        "speedways, and he flaps them to hover. Everything else works as it does for Spyro.";
    /// <summary>What playing Spyro 2 as Hunter is (one place, so the card and the user guide say the same).</summary>
    internal const string Spyro2HunterCovers = PlayAsMoves + " The films keep Spyro, and Spyro's colours don't change Hunter. He is " +
        "read from your Spyro: Year of the Dragon (USA) disc (choose it on the Year of the Dragon tab).";
    /// <summary>What playing Year of the Dragon as Hunter is.</summary>
    internal const string YotdHunterCovers = PlayAsMoves + " The films keep Spyro, and the parts you play as Sheila, Sgt. Byrd, Bentley, Agent 9 or Sparx stay theirs. " +
        "Nothing but your Year of the Dragon disc is needed.";

    /// <summary>The card: Spyro or Hunter. <paramref name="name"/> starts its controls' names.</summary>
    private Control BuildPlayAsCard(string name, bool hunter, string hunterLabel, string covers, string? missing, Action<bool> choose)
    {
        StackPanel content = new() { Name = name + "PlayAsPanel", Spacing = 6, Margin = new Thickness(2, 4, 2, 2) };
        var own = new RadioButton { Name = name + "PlayAsSpyro", GroupName = name + "PlayAs", Content = "Spyro", IsChecked = !hunter };
        var other = new RadioButton { Name = name + "PlayAsHunter", GroupName = name + "PlayAs", Content = hunterLabel, IsChecked = hunter };
        content.Children.Add(own);
        content.Children.Add(other);
        content.Children.Add(new TextBlock
        {
            Text = covers, TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17,
            Foreground = new SolidColorBrush(ModernMutedInk), Margin = new Thickness(26, 0, 0, 4)
        });
        var state = new TextBlock { Name = name + "PlayAsState", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        content.Children.Add(state);
        void Tell(bool now)
        {
            state.Text = !now ? "" : missing ?? "You play as Hunter in the games you create.";
            state.IsVisible = state.Text.Length > 0;
            state.Foreground = new SolidColorBrush(now && missing != null ? ModernRed : ModernMutedInk);
        }
        foreach (var (button, wants) in new[] { (own, false), (other, true) })
            button.PropertyChanged += (_, change) =>
            {
                if (change.Property != ToggleButton.IsCheckedProperty || button.IsChecked != true) return;
                EditorDiagnostics.RecordAction("play as", $"{name}: {(wants ? "hunter" : "spyro")}");
                choose(wants);
                Tell(wants);
            };
        Tell(hunter);
        return ShellDisclosure(PlayAsTitle, content, true, name + "CardPlayAs");
    }

    private static string PlayAsStatus(bool hunter) => hunter
        ? "You play as Hunter in the next game you create: Circle shoots his bow, Square runs on all fours, and he glides on his wings."
        : "You play as Spyro again.";

    private Control BuildSpyro2PlayAsCard() => BuildPlayAsCard("Spyro2", _spyro2Edits.WholeGame?.PlayAsHunter == true, "Hunter (from your Year of the Dragon disc)", Spyro2HunterCovers,
        RandomLevelYearOfTheDragonDisc().Length > 0 ? null : Spyro2Hunter.NeedsDisc, hunter =>
        {
            if ((_spyro2Edits.WholeGame?.PlayAsHunter == true) == hunter) return;
            _spyro2Edits.EnsureWholeGame().PlayAsHunter = hunter;
            if (_spyro2Edits.WholeGame!.IsEmpty) _spyro2Edits.WholeGame = null;
            Spyro2Changed();
            _spyro2Status.Text = PlayAsStatus(hunter);
        });

    private Control BuildYotdPlayAsCard() => BuildPlayAsCard("Yotd", _yotdEdits.PlayAsHunter, "Hunter", YotdHunterCovers, null, hunter =>
    {
        if (_yotdEdits.PlayAsHunter == hunter) return;
        _yotdEdits.PlayAsHunter = hunter;
        YotdChanged();
        _yotdStatus.Text = PlayAsStatus(hunter);
    });
}
