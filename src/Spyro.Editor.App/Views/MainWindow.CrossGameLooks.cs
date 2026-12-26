using Avalonia.Controls;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Random levels in the looks of all three games (<see cref="RandomLevelLooks"/>): Spyro the Dragon's levels, Spyro
/// 2's and Year of the Dragon's, measured from the user's Spyro 2 and Year of the Dragon discs the first time
/// (<see cref="Spyro2Looks"/>, <see cref="YearOfTheDragonLooks"/>, kept in the project's editor-cache), and mixes of one
/// game's ground with another's rock. Both Random Level windows (Spyro the Dragon's
/// Create › Random Level… and Random Homeworld…, the Spyro 2 tab's Create › Random Level Here…) list them under "In the
/// style of".</summary>
public sealed partial class MainWindow
{
    private RandomLevelLooks? _randomLevelLooks;
    private string? _randomLevelLooksKey;
    private readonly SemaphoreSlim _randomLevelLooksGate = new(1, 1);

    /// <summary>Tests: the looks random levels use instead of the project's (null answer: Spyro the Dragon's only).</summary>
    internal Func<RandomLevelLooks?>? RandomLevelLooksForTesting { get; set; }
    /// <summary>Tests: looks that take their time (or fail), telling what they measure.</summary>
    internal Func<IProgress<string>?, Task<RandomLevelLooks>>? RandomLevelLooksMeasuringForTesting { get; set; }

    /// <summary>One line of "In the style of": a look (its key), a choice left to the seed among some games' looks, or a
    /// heading naming the game the looks under it come from.</summary>
    internal sealed record LookChoice(string Label, string? Theme, LookGames? Games, bool Heading = false, bool Unavailable = false);

    /// <summary>What "both games" draws on, in one line for the Random Level windows.</summary>
    internal const string BothGamesLookNote =
        "Both games: a Spyro 2 look takes that level's ground, rock, colours, sky and water (measured from your Spyro 2 disc the first time); " +
        "Mix both games takes one game's ground with the other's rock.";

    /// <summary>What "all three games" adds, in one line (after <see cref="BothGamesLookNote"/>).</summary>
    internal const string AllGamesLookNote =
        "All three games: a Year of the Dragon look does the same from your Year of the Dragon disc; Mix all three games takes one game's ground with another's rock.";

    /// <summary>What the window says when the Year of the Dragon disc has not been chosen (the scenery note's wording).</summary>
    internal const string NoYearOfTheDragonLookNote =
        "Year of the Dragon's looks are left out until you choose its disc (Create ▾ › New Level from Spyro: Year of the Dragon… › " +
        "Choose Year of the Dragon disc…); \"all three games\" then takes the other two games' looks.";

    /// <summary>The choices of "In the style of": first the seed's choices (Spyro the Dragon's looks as before, either
    /// game's, a mix of both, then all three games' and a mix of any two of them), then Spyro the Dragon's levels, then
    /// Spyro 2's (unavailable without the Spyro 2 disc), then Year of the Dragon's (unavailable without its disc).
    /// <paramref name="host"/>: on the Spyro 2 tab, the open level (its own look is marked).</summary>
    internal List<LookChoice> RandomLevelLookChoices(string? host = null)
    {
        bool disc = Spyro2DiscLocator.IsUsable(Spyro2DiscLocator.Find(_workspace));
        bool yotd = RandomLevelYearOfTheDragonDisc().Length > 0;
        List<LookChoice> list =
        [
            new("Surprise me (Spyro the Dragon's looks)", null, null),
            new("Surprise me from both games", null, LookGames.BothGames, Unavailable: !disc),
            new("Mix both games (one game's ground with the other's rock)", null, LookGames.Mixed, Unavailable: !disc),
            // All three games: without the Year of the Dragon disc they take the other two games' looks (as the scenery
            // choice does), so they are offered whenever Spyro 2's are.
            new("Surprise me from all three games", null, LookGames.AllGames, Unavailable: !disc && !yotd),
            new("Mix all three games (one game's ground with another's rock)", null, LookGames.MixedAll, Unavailable: !disc && !yotd),
            new("Spyro the Dragon", null, null, Heading: true),
        ];
        list.AddRange(LevelThemes.All.Select(t => new LookChoice(host == null ? t.Name : "Like " + t.Name, t.Key, null)));
        list.Add(new(disc ? "Spyro 2: Ripto's Rage!" : "Spyro 2: Ripto's Rage! (choose your Spyro 2 disc on the Spyro 2 tab)", null, null, Heading: true));
        list.Add(new("Surprise me from Spyro 2", null, LookGames.Spyro2, Unavailable: !disc));
        foreach (var level in Spyro2Looks.LookLevels())
        {
            string name = host == null ? level.Name : "Like " + level.Name;
            if (host != null && string.Equals(host, level.Name, StringComparison.OrdinalIgnoreCase)) name += " (this level: its own textures)";
            list.Add(new(name, RandomLevelLooks.KeyFor(level.Name), null, Unavailable: !disc));
        }
        list.Add(new(yotd ? "Spyro: Year of the Dragon" : "Spyro: Year of the Dragon (choose its disc: Create ▾ › New Level from Spyro: Year of the Dragon…)", null, null, Heading: true));
        list.Add(new("Surprise me from Year of the Dragon", null, LookGames.YearOfTheDragon, Unavailable: !yotd));
        foreach (var level in YearOfTheDragonLooks.LookLevels())
            list.Add(new(host == null ? level.Name : "Like " + level.Name, RandomLevelLooks.YotdKeyFor(level.Name), null, Unavailable: !yotd));
        return list;
    }

    /// <summary>What "In the style of" offers, in one line for its tip.</summary>
    internal const string LookChoiceTip =
        "The level it looks like: one of Spyro the Dragon's levels, one of Spyro 2's or one of Year of the Dragon's (its ground, rock, colours, sky and water), " +
        "or left to the seed among one game's looks, both of the first two games' or all three games' (each game as likely as the others). A mix takes one game's ground with another game's rock.";

    /// <summary>What a Random Game's "In the style of" does, in one line for its tip.</summary>
    internal const string RandomGameLooksTip =
        "Whose levels each new level looks like (its ground, rock, colours, sky and water): Spyro the Dragon's, Spyro 2's (from your Spyro 2 disc), Year of the Dragon's (from its disc), " +
        "both of the first two games', all three games' or a mix of one game's ground with another's rock. With several games each gets its share of the game's levels, and no look comes twice until every one of its game's has come.";

    /// <summary>The list's "Surprise me from all three games" where it can be had (another game's looks are there), else the
    /// first choice (Spyro the Dragon's looks).</summary>
    internal static int AllGamesLooks(IReadOnlyList<LookChoice> choices) => Math.Max(0, choices.ToList().FindIndex(c => c.Games == LookGames.AllGames && c.Theme == null && !c.Heading && !c.Unavailable));

    /// <summary>The look list as combo-box items (headings bold and not choosable; looks that need the Spyro 2 disc
    /// greyed out without it).</summary>
    internal static IReadOnlyList<ComboBoxItem> LookChoiceItems(IReadOnlyList<LookChoice> choices) =>
        [.. choices.Select(c => new ComboBoxItem
        {
            // A Spyro 2 look says so in the closed box too ("Glimmer (Spyro 2)"); looks stand indented under their game.
            Content = RandomLevelLooks.IsSpyro2Key(c.Theme) && !c.Label.Contains("(this level", StringComparison.Ordinal) ? c.Label + " (Spyro 2)"
                : RandomLevelLooks.IsYotdKey(c.Theme) ? c.Label + " (Year of the Dragon)" : c.Label,
            Margin = c.Theme != null ? new Avalonia.Thickness(14, 0, 0, 0) : default,
            IsEnabled = !c.Heading && !c.Unavailable,
            FontWeight = c.Heading ? FontWeight.SemiBold : FontWeight.Normal,
        })];

    /// <summary>Whether a random level made with these choices may take a look of Spyro 2 (or a mix), which needs the
    /// looks measured from the Spyro 2 disc.</summary>
    internal static bool UsesCrossGameLooks(RandomLevelOptions options) =>
        options.Looks is not (null or LookGames.SpyroTheDragon) || RandomLevelLooks.IsCrossKey(options.Theme);

    /// <summary>The looks of all three games for the project (Spyro 2's and Year of the Dragon's read from editor-cache,
    /// measured from their discs the first time: about half a minute each). Without a disc: that game's looks are left
    /// out (without both: Spyro the Dragon's only).</summary>
    internal async Task<RandomLevelLooks> RandomLevelLooksAsync(IProgress<string>? progress = null)
    {
        if (RandomLevelLooksMeasuringForTesting is { } slow) return await slow(progress);
        if (RandomLevelLooksForTesting is { } test) return test() ?? RandomLevelLooks.Spyro1Only;
        string root = _workspace.RootPath, folder = Spyro2Looks.FolderIn(Path.Combine(root, "editor-cache"));
        string disc = Spyro2DiscLocator.Find(_workspace);
        bool usable = Spyro2DiscLocator.IsUsable(disc);
        string yotd = RandomLevelYearOfTheDragonDisc(), yotdFolder = YearOfTheDragonLooks.FolderIn(Path.Combine(root, "editor-cache"));
        await _randomLevelLooksGate.WaitAsync();
        try
        {
            string key = $"{root}|{(usable ? disc : "")}|{yotd}";
            if (_randomLevelLooksKey == key && _randomLevelLooks != null) return _randomLevelLooks;
            var library = await Task.Run(() => Spyro2Looks.LoadOrBuild(folder, usable ? disc : null, progress));
            var third = await Task.Run(() => YearOfTheDragonLooks.LoadOrBuild(yotdFolder, yotd.Length > 0 ? yotd : null, progress));
            var looks = RandomLevelLooks.From(library, third);
            _randomLevelLooks = looks; _randomLevelLooksKey = key;
            return looks;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
        {
            EditorDiagnostics.RecordException("measuring Spyro 2's and Year of the Dragon's looks", e);
            return RandomLevelLooks.Spyro1Only;
        }
        finally { _randomLevelLooksGate.Release(); }
    }

    /// <summary>The name of a look for sentences ("Spyro 2's Glimmer", "Year of the Dragon's Sunny Villa", "Artisans", a mix's two).</summary>
    internal string RandomLevelLookTitle(string? key) =>
        key == null ? "" : _randomLevelLooks?.Find(key)?.Title ?? LevelThemes.Find(key)?.Name ?? key;
}
