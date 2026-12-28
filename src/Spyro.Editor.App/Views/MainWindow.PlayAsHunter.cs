using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Game › Who you play as, on the Spyro 2 and Year of the Dragon tabs: Spyro, Hunter the cheetah or Ripto in the whole game
/// Create BIN makes (<see cref="Spyro2Hunter"/>, <see cref="YearOfTheDragonHunter"/>); saved with the game's other changes. (Spyro
/// the Dragon's is Spyro's look, MainWindow.SpyroLook.cs.)</summary>
public partial class MainWindow
{
    internal const string PlayAsTitle = "Who you play as";
    private const string HunterMoves =
        "Hunter the cheetah takes Spyro's place with his own moves. Circle shoots his bow instead of flaming: the arrow goes to " +
        "the nearest enemy, chest or vase in front of him and does what Spyro's flame does. Square runs on all fours like a " +
        "cheetah, faster than Spyro's charge, and swings his bow at what the charge rams. An arrow bounces off what the flame " +
        "can't hurt. Gliding brings out the wings he wears in the " +
        "speedways, and he flaps them to hover. Everything else works as it does for Spyro.";
    private const string RiptoMoves =
        "Ripto takes Spyro's place with his own moves. Circle shoots red lightning from his scepter instead of flaming: it goes to " +
        "the nearest enemy, chest or vase in front of him and does what Spyro's flame does. Square runs with his head down and " +
        "slams his scepter down on what Spyro's charge rams. A bolt bounces off what the flame can't hurt. He glides on his tall " +
        "collar. While a fairy's power is on him, his " +
        "eyes glow as they do in his last fight, and every shot is three bolts. Everything else works as it does for Spyro.";
    /// <summary>What playing Spyro 2 as Hunter is (one place, so the card and the user guide say the same).</summary>
    internal const string Spyro2HunterCovers = HunterMoves + " He is read from your Spyro: Year of the Dragon (USA) disc (choose it on the Year of the Dragon tab).";
    /// <summary>What playing Spyro 2 as Ripto is.</summary>
    internal const string Spyro2RiptoCovers = RiptoMoves + " Nothing but your Spyro 2 disc is needed. In his own fights you play as him against him.";
    /// <summary>What playing Year of the Dragon as Hunter is.</summary>
    internal const string YotdHunterCovers = HunterMoves + " Nothing but your Year of the Dragon disc is needed.";
    /// <summary>What playing Year of the Dragon as Ripto is.</summary>
    internal const string YotdRiptoCovers = RiptoMoves + " He is read from your Spyro 2: Ripto's Rage! (USA) disc (choose it on the Spyro 2 tab).";
    private const string Spyro2FilmsKeep = "With either of them the films keep Spyro, and Spyro's colours don't change them.";
    private const string YotdFilmsKeep = "With either of them the films keep Spyro, and the parts you play as Sheila, Sgt. Byrd, Bentley, Agent 9 or Sparx stay theirs.";

    /// <summary>The card: Spyro, Hunter or Ripto. <paramref name="name"/> starts its controls' names; <paramref name="missing"/> says
    /// what stands in a choice's way (null: nothing).</summary>
    private Control BuildPlayAsCard(string name, PlayAs now, (PlayAs Who, string Label, string Covers)[] others, string both, Func<PlayAs, string?> missing, Action<PlayAs> choose)
    {
        StackPanel content = new() { Name = name + "PlayAsPanel", Spacing = 6, Margin = new Thickness(2, 4, 2, 2) };
        TextBlock Words(string text, double left) => new()
        {
            Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17,
            Foreground = new SolidColorBrush(ModernMutedInk), Margin = new Thickness(left, 0, 0, 4)
        };
        var state = new TextBlock { Name = name + "PlayAsState", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        void Tell(PlayAs who)
        {
            string? why = missing(who);
            state.Text = why ?? (who == PlayAs.Spyro ? "" : $"You play as {who} in the games you create.");
            state.IsVisible = state.Text.Length > 0;
            state.Foreground = new SolidColorBrush(why != null ? ModernRed : ModernMutedInk);
        }
        foreach (var (who, label, covers) in new[] { (PlayAs.Spyro, "Spyro", "") }.Concat(others))
        {
            var button = new RadioButton { Name = name + "PlayAs" + who, GroupName = name + "PlayAs", Content = label, IsChecked = who == now };
            content.Children.Add(button);
            if (covers.Length > 0) content.Children.Add(Words(covers, 26));
            button.PropertyChanged += (_, change) =>
            {
                if (change.Property != ToggleButton.IsCheckedProperty || button.IsChecked != true) return;
                EditorDiagnostics.RecordAction("play as", $"{name}: {who.ToString().ToLowerInvariant()}");
                choose(who);
                Tell(who);
            };
        }
        content.Children.Add(Words(both, 0));
        content.Children.Add(state);
        Tell(now);
        return ShellDisclosure(PlayAsTitle, content, true, name + "CardPlayAs");
    }

    private static string PlayAsStatus(PlayAs who) => who switch
    {
        PlayAs.Hunter => "You play as Hunter in the next game you create: Circle shoots his bow, Square runs on all fours and swings the bow, and he glides on his wings.",
        PlayAs.Ripto => "You play as Ripto in the next game you create: Circle shoots red lightning, Square runs and slams his scepter, and he glides on his collar.",
        _ => "You play as Spyro again."
    };

    private Control BuildSpyro2PlayAsCard() => BuildPlayAsCard("Spyro2", _spyro2Edits.WholeGame?.PlayAs ?? PlayAs.Spyro,
        [(PlayAs.Hunter, "Hunter (from your Year of the Dragon disc)", Spyro2HunterCovers), (PlayAs.Ripto, "Ripto", Spyro2RiptoCovers)], Spyro2FilmsKeep,
        who => who == PlayAs.Hunter && RandomLevelYearOfTheDragonDisc().Length == 0 ? Spyro2Hunter.NeedsDisc : null, who =>
        {
            if ((_spyro2Edits.WholeGame?.PlayAs ?? PlayAs.Spyro) == who) return;
            _spyro2Edits.EnsureWholeGame().PlayAs = who;
            if (_spyro2Edits.WholeGame!.IsEmpty) _spyro2Edits.WholeGame = null;
            Spyro2Changed();
            _spyro2Status.Text = PlayAsStatus(who);
        });

    private Control BuildYotdPlayAsCard() => BuildPlayAsCard("Yotd", _yotdEdits.PlayAs,
        [(PlayAs.Hunter, "Hunter", YotdHunterCovers), (PlayAs.Ripto, "Ripto (from your Spyro 2 disc)", YotdRiptoCovers)], YotdFilmsKeep,
        who => who == PlayAs.Ripto && YotdOtherDiscs().Spyro2Image is not { Length: > 0 } ? YearOfTheDragonHunter.NeedsDisc : null, who =>
        {
            if (_yotdEdits.PlayAs == who) return;
            _yotdEdits.PlayAs = who;
            YotdChanged();
            _yotdStatus.Text = PlayAsStatus(who);
        });
}
