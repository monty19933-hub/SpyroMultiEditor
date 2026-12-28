using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Game Settings › Spyro's look: Spyro 2's own Spyro, or Hunter the cheetah, or Ripto, in the games Create BIN makes
/// (<see cref="NativeSpyroLook"/>), one choice for the whole game, saved with the project (<see cref="SpyroLookSettings"/>) as
/// soon as it is made. They come from the discs chosen on the Spyro 2 and Year of the Dragon tabs.</summary>
public sealed partial class MainWindow
{
    private readonly RadioButton _spyroLookOwn = new() { Name = "SpyroLookOwn", GroupName = "SpyroLook", Content = "Spyro the Dragon's own Spyro" };
    private readonly RadioButton _spyroLookSpyro2 = new() { Name = "SpyroLookSpyro2", GroupName = "SpyroLook", Content = "Spyro 2's Spyro (from your Spyro 2 disc)" };
    private readonly RadioButton _spyroLookHunter = new() { Name = "SpyroLookHunter", GroupName = "SpyroLook", Content = "Play as Hunter (Year of the Dragon disc)" };
    private readonly RadioButton _spyroLookRipto = new() { Name = "SpyroLookRipto", GroupName = "SpyroLook", Content = "Play as Ripto (Spyro 2 disc)" };
    private readonly TextBlock _spyroLookSummary = new() { Name = "SpyroLookSummary", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private bool _syncingSpyroLook;

    /// <summary>What Spyro 2's Spyro covers (one place, so the card and the user guide say the same).</summary>
    internal const string SpyroLookCovers =
        "Spyro 2's Spyro takes the game's Spyro's place, Spyro 2's own animations in step with every move: standing, running, " +
        "jumping, gliding, charging, flaming, rolling, hurt, losing a life, waiting, flying in the flight levels, swimming (in " +
        "levels from Spyro 2 and Year of the Dragon) and hovering (Hover, above: his own wing flap). In the films (a dragon's " +
        "rescue, flying into or out of a level, the title) the game's own Spyro shows. Spyro's colours (above) colour him too. " +
        "He needs memory in every level: with the 8 MB memory setting every level has him (the fullest with fewer frames of " +
        "his moves or only his main ones); with 2 MB 14 of the game's levels have no room and some only part of him, and " +
        "Create BIN names them. In a few levels with no picture memory to spare he has his colours painted on. It needs your " +
        "Spyro 2: Ripto's Rage! (USA) disc (choose it on the Spyro 2 tab), and it can't go with Play as Crash.";

    /// <summary>What playing as Hunter is (one place, so the card and the user guide say the same).</summary>
    internal const string HunterCovers =
        "Hunter the cheetah takes Spyro's place with his own moves. Circle shoots his bow instead of flaming: the arrow goes to " +
        "the nearest enemy, chest or vase in front of him and does what Spyro's flame does. Square runs on all fours like a " +
        "cheetah, faster than Spyro's charge, and swings his bow at what the charge rams. An arrow bounces off what the flame " +
        "can't hurt. Gliding brings out the wings he wears in " +
        "the speedways, and with Hover (above) he flaps them. He talks to the dragons he frees, and swims in levels from Spyro 2 " +
        "and Year of the Dragon. Flying into or out of a level and the title still show Spyro. He needs memory in every level: " +
        "with the 8 MB memory setting every level has him; with 2 MB about half of the game's levels have no room, and Create " +
        "BIN names them. It needs your Spyro: Year of the Dragon (USA) disc (choose it on the Year of the Dragon tab), and it " +
        "can't go with Play as Crash.";

    /// <summary>What playing as Ripto is (one place, so the card and the user guide say the same).</summary>
    internal const string RiptoCovers =
        "Ripto takes Spyro's place with his own moves. Circle shoots red lightning from his scepter instead of flaming: it goes to " +
        "the nearest enemy, chest or vase in front of him and does what Spyro's flame does. Square runs with his head down and " +
        "slams his scepter down on what Spyro's charge rams. A bolt bounces off what the flame can't hurt. He glides on his tall " +
        "collar, and swims in levels from Spyro 2 and Year " +
        "of the Dragon. After a fairy's kiss his eyes glow, as they do in his last fight, for as long as it lasts, and every shot " +
        "is three bolts. Flying into or out of a level and the title still show Spyro. He needs as much memory in every level " +
        "as Hunter does: choose 8 MB under Memory to have him in all of them. It needs your Spyro 2: Ripto's Rage! (USA) disc " +
        "(choose it on the Spyro 2 tab), and it can't go with Play as Crash.";

    private Control BuildSpyroLookSection()
    {
        StackPanel content = new() { Name = "SpyroLookPanel", Spacing = 6, Margin = new Avalonia.Thickness(2, 4, 2, 2) };
        content.Children.Add(_spyroLookOwn);
        foreach (var (button, covers) in new[] { (_spyroLookSpyro2, SpyroLookCovers), (_spyroLookHunter, HunterCovers), (_spyroLookRipto, RiptoCovers) })
        {
            content.Children.Add(button);
            content.Children.Add(new TextBlock
            {
                Text = covers,
                TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17, Foreground = new SolidColorBrush(ModernMutedInk),
                Margin = new Avalonia.Thickness(26, 0, 0, 4)
            });
        }
        content.Children.Add(_spyroLookSummary);
        foreach (var (button, look) in new[] { (_spyroLookOwn, SpyroLook.SpyroTheDragon), (_spyroLookSpyro2, SpyroLook.Spyro2), (_spyroLookHunter, SpyroLook.Hunter), (_spyroLookRipto, SpyroLook.Ripto) })
            button.PropertyChanged += (_, change) =>
            {
                if (_syncingSpyroLook || change.Property != ToggleButton.IsCheckedProperty || button.IsChecked != true) return;
                try { SaveSpyroLook(look); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    EditorDiagnostics.RecordException("saving Spyro's look", error);
                    _statusText.Text = "Could not save Spyro's look: " + error.Message;
                }
                RefreshSpyroLookSettings();
            };
        RefreshSpyroLookSettings();
        var section = BuildModernDisclosure("Spyro's look", content, false);
        section.Name = "SpyroLookSection";
        return section;
    }

    private void SaveSpyroLook(SpyroLook look)
    {
        if (_createBinBusy || _workspaceTransitionBusy) throw new InvalidOperationException("Wait for the current task to finish.");
        SpyroLookSettings.Save(_workspace.RootPath, look);
        EditorDiagnostics.RecordAction("Spyro's look", look switch { SpyroLook.Spyro2 => "spyro2", SpyroLook.Hunter => "hunter", SpyroLook.Ripto => "ripto", _ => "own" });
        _statusText.Text = look switch
        {
            SpyroLook.Spyro2 => "Spyro's look is Spyro 2's Spyro: in the next game you create, he swims and hovers as Spyro 2's Spyro.",
            SpyroLook.Hunter => "You play as Hunter in the next game you create: Circle shoots his bow, Square runs on all fours, and he glides on his wings.",
            SpyroLook.Ripto => PlayAsStatus(Spyro.Editor.Core.Hunter.PlayAs.Ripto),
            _ => "Spyro's look is the game's own Spyro again."
        };
    }

    /// <summary>Whether any level is played as Crash (Play as Crash goes in the game).</summary>
    private bool ProjectPlaysAsCrash()
    {
        try { return !IsLeftOut(ExportParts.PlayAsCrash) && CrashPlayerSettings.Load(_workspace.RootPath).Count > 0; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException) { return false; }
    }

    /// <summary>Shows the project's saved choice and what stands in its way (on project and level changes, and after each choice).</summary>
    private void RefreshSpyroLookSettings()
    {
        SpyroLook look = SpyroLook.SpyroTheDragon;
        string error = "";
        try { look = SpyroLookSettings.Load(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { error = e.Message; }
        _syncingSpyroLook = true;
        try
        {
            _spyroLookOwn.IsChecked = error.Length == 0 && look == SpyroLook.SpyroTheDragon;
            _spyroLookSpyro2.IsChecked = error.Length == 0 && look == SpyroLook.Spyro2;
            _spyroLookHunter.IsChecked = error.Length == 0 && look == SpyroLook.Hunter;
            _spyroLookRipto.IsChecked = error.Length == 0 && look == SpyroLook.Ripto;
            _spyroLookOwn.IsEnabled = _spyroLookSpyro2.IsEnabled = _spyroLookHunter.IsEnabled = _spyroLookRipto.IsEnabled = !_createBinBusy;
        }
        finally { _syncingSpyroLook = false; }
        string? why = error.Length > 0 ? null : NativeSpyroLook.WhyNot(look, look is SpyroLook.Spyro2 or SpyroLook.Ripto ? Spyro2DiscLocator.Find(_workspace) : "",
            ProjectPlaysAsCrash(), look == SpyroLook.Hunter ? YearOfTheDragonDiscLocator.Find(_workspace) : "");
        bool small = false;
        try { small = look is SpyroLook.Hunter or SpyroLook.Ripto && GameMemorySettings.Load(_workspace.RootPath) == GameMemoryMode.PlayStation2MB; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
        _spyroLookSummary.Text = error.Length > 0 ? "The saved choice could not be read, so Create BIN stops until you choose Spyro's look again: " + error
            : why ?? look switch
            {
                SpyroLook.Spyro2 => "Spyro 2's Spyro: the games you create have him.",
                SpyroLook.Hunter or SpyroLook.Ripto => $"{look}: you play as him in the games you create." +
                    (small ? $" This project makes 2 MB games, so about half of the levels keep Spyro. Choose 8 MB under Memory to have {look} in all of them." : ""),
                _ => ""
            };
        _spyroLookSummary.Foreground = why != null || error.Length > 0 ? new SolidColorBrush(ModernRed) : new SolidColorBrush(ModernMutedInk);
        _spyroLookSummary.IsVisible = _spyroLookSummary.Text.Length > 0;
    }

    /// <summary>Create BIN's look scope: the export's level steps put Spyro 2's Spyro, Hunter or Ripto in when the project asks. A choice
    /// that can't be built stops Create BIN in words (Fix It For Me can leave it out).</summary>
    private NativeSpyroLook.Scope UseProjectSpyroLook()
    {
        SpyroLook look;
        try { look = IsLeftOut(ExportParts.SpyroLook) ? SpyroLook.SpyroTheDragon : SpyroLookSettings.Load(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { throw new InvalidDataException("Spyro's look (Game tab) could not be read. Choose it again. (" + e.Message + ")", e); }
        string disc = look is SpyroLook.Spyro2 or SpyroLook.Ripto ? Spyro2DiscLocator.Find(_workspace) : "";
        string yotd = look == SpyroLook.Hunter ? YearOfTheDragonDiscLocator.Find(_workspace) : "";
        if (NativeSpyroLook.WhyNot(look, disc, ProjectPlaysAsCrash(), yotd) is { } why) throw new InvalidDataException(why);
        return NativeSpyroLook.Use(look, disc, yotd);
    }

    /// <summary>What Create BIN says about Spyro's look: the levels without room for him, and those where he is painted.</summary>
    private static string SpyroLookExportNote()
    {
        if (!NativeSpyroLook.Enabled) return "";
        string note = NativeSpyroLook.NoRoomNote(NativeSpyroLook.CurrentLevelsWithout) + NativeSpyroLook.PartNote(NativeSpyroLook.CurrentPlans);
        var plain = NativeSpyroLook.CurrentPlainLevels;
        if (plain.Count > 0) note += $" Spyro 2's Spyro has his colours painted on, without his pictures, in {string.Join(", ", plain)} (no picture memory to spare there).";
        return note;
    }
}
