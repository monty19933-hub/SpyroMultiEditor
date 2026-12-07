using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The games' own buildings, trees, rocks and crystals for random levels (<see cref="SceneryLibrary"/>): made from
/// the user's discs (Spyro the Dragon's read levels, Spyro 2's and Year of the Dragon's discs) the first time (about a
/// quarter of a minute) and kept in the project's editor-cache, then read from there. Without any of them random levels
/// have made houses, towers, trees and boulders, as before.</summary>
public sealed partial class MainWindow
{
    private SceneryLibrary? _sceneryLibrary;
    private string? _sceneryLibraryKey;
    private readonly SemaphoreSlim _sceneryLibraryGate = new(1, 1);

    /// <summary>Tests: the library random levels use instead of the project's (null: the project's, made from its discs).</summary>
    internal Func<SceneryLibrary?>? SceneryLibraryForTesting { get; set; }

    /// <summary>The "Buildings and trees from" choices, for the game the level is made for (the first three are the
    /// choices before Year of the Dragon came in, in their old places).</summary>
    internal static (string Label, SceneryFrom? From)[] SceneryChoices(SceneryGame game) =>
    [
        ("All three games, where they suit the look (the usual)", null),
        (game switch { SceneryGame.Spyro2 => "Spyro 2's only", SceneryGame.YearOfTheDragon => "Year of the Dragon's only", _ => "Spyro the Dragon's only" }, SceneryFrom.ThisGame),
        ("Spyro the Dragon and Spyro 2, always mixed", SceneryFrom.BothGames),
        ("All three games, always mixed", SceneryFrom.AllGames),
    ];

    internal const string SceneryChoiceNote =
        "The games' own houses, huts, towers, temples, trees, rocks and crystals, taken from their levels on your discs " +
        "(Spyro 2's need your Spyro 2 disc, Year of the Dragon's your Year of the Dragon disc; Spyro the Dragon's come " +
        "from its levels once they have been opened). Made ones stand only where none of those fit.";

    /// <summary>What the window says when the Year of the Dragon disc has not been chosen.</summary>
    internal const string NoYearOfTheDragonNote =
        "Year of the Dragon's buildings and trees are left out until you choose its disc (Create ▾ › New Level from " +
        "Spyro: Year of the Dragon… › Choose Year of the Dragon disc…); the other two games' are used.";

    /// <summary>The user's Year of the Dragon disc, when one was chosen and it is the release the editor reads ("" none).</summary>
    private string RandomLevelYearOfTheDragonDisc()
    {
        string path = Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Find(_workspace);
        return !string.IsNullOrEmpty(path) && Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.IsUsable(path) ? path : "";
    }

    /// <summary>The project's scenery library (made the first time; null when there is nothing to make it from).</summary>
    private async Task<SceneryLibrary?> RandomLevelSceneryAsync(IProgress<string>? progress = null)
    {
        if (SceneryLibraryForTesting is { } test) return test();
        string root = _workspace.RootPath, cache = Path.Combine(root, "editor-cache");
        string spyro1 = ResolveUniversalSourceDisc(), spyro2 = Spyro2DiscLocator.Find(_workspace), yotd = RandomLevelYearOfTheDragonDisc();
        var catalog = _retailCatalog;
        await _sceneryLibraryGate.WaitAsync();
        try
        {
            // Made again only when the inputs give more than before (another disc, levels read since): the library itself
            // tells (LoadOrBuild); this only saves reading it each time a level is made.
            int read = Directory.Exists(cache) ? Directory.EnumerateFiles(cache, "*-runtime-scene-editor-overlay.json").Count() : 0;
            string key = $"{root}|{spyro1}|{spyro2}|{yotd}|{read}";
            if (_sceneryLibraryKey == key) return _sceneryLibrary;
            var inputs = new SceneryInputs(Directory.Exists(cache) ? cache : null, File.Exists(spyro1) ? spyro1 : null,
                !string.IsNullOrEmpty(spyro2) && Spyro2DiscLocator.IsUsable(spyro2) ? spyro2 : null, yotd.Length > 0 ? yotd : null);
            var made = await Task.Run(() => SceneryLibraryMaking.LoadOrBuild(SceneryLibrary.FolderIn(cache), catalog, inputs, progress));
            _sceneryLibrary = made; _sceneryLibraryKey = key;
            return made;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException or ArgumentException)
        {
            EditorDiagnostics.RecordException("making the library of the games' trees and rocks", e);
            return null;
        }
        finally { _sceneryLibraryGate.Release(); }
    }

    /// <summary>The texture slots a Spyro the Dragon random level carries Spyro 2's tree pictures in (and the user's own
    /// pictures), for the level's picture folder; read from the original disc once. Null without the disc.</summary>
    private async Task<PictureCarriers?> RandomLevelCarriersAsync(string folder)
    {
        string disc = ResolveUniversalSourceDisc();
        if (string.IsNullOrEmpty(disc) || !File.Exists(disc)) return null;
        if (_pictureCarriers == null || _pictureCarriersDisc != disc)
        {
            var catalog = _retailCatalog;
            _pictureCarriers = await Task.Run(() => Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(NewSourceLibrary(disc, catalog), catalog,
                catalog.Levels.Select(l => l.Key), disc).Select(c => (c.Wad, c.Id)).ToList());
            _pictureCarriersDisc = disc;
        }
        return new(_pictureCarriers, folder);
    }

    /// <summary>Whether a Spyro the Dragon random level made with these options may take Spyro 2's or Year of the Dragon's
    /// pieces (their pictures then need carrier slots).</summary>
    private static bool NeedsSpyro2Pictures(RandomLevelOptions options, SceneryLibrary? scenery) =>
        scenery != null && options.SceneryFrom != SceneryFrom.ThisGame
        && scenery.Pieces.Any(p => p.Game == SceneryGame.Spyro2 || p.Game == SceneryGame.YearOfTheDragon && options.SceneryFrom != SceneryFrom.BothGames);

    /// <summary>The folder a random level's pictures go in (its own pictures and Spyro 2's trees).</summary>
    private string RandomLevelPictureFolder(long seed) => Path.Combine(_workspace.RootPath, "custom-terrain-textures", $"random-{(ulong)seed:x}");
}
