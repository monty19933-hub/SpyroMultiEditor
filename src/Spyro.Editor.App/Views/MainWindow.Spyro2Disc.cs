using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Workspace;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 panel's game from the user's Spyro 2 disc (<see cref="Spyro2DiscLocator"/> remembers it).</summary>
internal sealed class Spyro2DiscSource : ISpyro2Source
{
    private readonly Spyro2Disc _disc;
    private readonly Dictionary<int, Spyro2Level> _levels;

    public Spyro2DiscSource(Spyro2Disc disc)
    {
        _disc = disc;
        var levels = Spyro2Levels.Read(disc);
        _levels = levels.ToDictionary(l => l.Index);
        Levels = [.. levels.Select(l => new Spyro2LevelRow(l.Index, l.Name, l.Homeworld, l.Kind.ToString()))];
    }

    public IReadOnlyList<Spyro2LevelRow> Levels { get; }

    public Spyro2Disc? Disc => _disc;

    public Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token)
    {
        // (An extra homeworld's place: its template's data as the disc has it, Spyro2NewWorld.Places.)
        var l = _levels.TryGetValue(level.Index, out var own) ? own : Spyro2NewWorld.LevelOf(level.Index, World?.Invoke());
        return Task.Run(() => Spyro2Display.Load(_disc, l, pictureFolder, token), token);
    }

    /// <summary>The game's extra homeworld (its places are levels of the tab too).</summary>
    public Func<Spyro2NewWorldPlan?>? World { get; set; }

    public bool IsGemHolder(int cls) => Spyro2Classes.IsGemHolder(cls);

    /// <summary>Spyro the Dragon's disc library, for objects from Spyro the Dragon (null: none open).</summary>
    public Func<Spyro.Editor.Core.Universal.UniversalSourceLibrary?>? Spyro1 { get; set; }

    /// <summary>The user's Year of the Dragon disc image, for its songs ("" or null: none chosen).</summary>
    public Func<string?>? Yotd { get; set; }

    private Spyro2ExportOptions Options() => new() { Spyro1 = Spyro1?.Invoke(), YearOfTheDragonDisc = Yotd?.Invoke() is { Length: > 0 } yotd ? yotd : null };

    public IReadOnlyList<string> Check(Spyro2Edits edits) => Spyro2Export.Check(_disc, edits, Options());

    public IReadOnlyList<Spyro2ExportProblem> Problems(Spyro2Edits edits) => Spyro2Export.Problems(_disc, edits, Options());

    public async Task<string> BuildAsync(Spyro2Edits edits, string outputBin, CancellationToken token)
    {
        var made = await Task.Run(() => Spyro2Export.Build(_disc.ImagePath, edits, outputBin, Options()), token);
        BuildNotes = string.Concat(made.Notes.Select(n => " " + n));
        return made.CuePath;
    }

    public string BuildNotes { get; private set; } = "";
}

public partial class MainWindow
{
    /// <summary>Connects the Spyro 2 panel to the user's Spyro 2 disc: the one chosen before (or found beside the
    /// workspace), and Open Spyro 2 Disc… remembering a new one.</summary>
    private void ConnectSpyro2Disc()
    {
        _openSpyro2Source ??= () =>
        {
            string path = Spyro2DiscLocator.Find(_workspace);
            return path.Length > 0 && Spyro2DiscLocator.IsUsable(path) ? new Spyro2DiscSource(new Spyro2Disc(path)) { Spyro1 = Spyro2Spyro1Library, Yotd = RandomLevelYearOfTheDragonDisc, World = () => _spyro2Edits.NewWorld } : null;
        };
        _configureSpyro2Disc ??= picked => Task.Run(() => Spyro2DiscLocator.Configure(_workspace, DiscImageLocator.ResolveImagePath(picked)));
    }
}
