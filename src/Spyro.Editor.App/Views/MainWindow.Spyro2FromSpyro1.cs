using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Spyro the Dragon's objects on the Spyro 2 tab (<see cref="Spyro2Spyro1Import"/>): each keeps Spyro the Dragon's
/// look and takes the nearest Spyro 2 kind's behaviour (a gem of the same value, a basket or vase, the life jar, an
/// animal, an enemy, a talking statue, scenery). Kept in <see cref="Spyro2LevelEdits.FromSpyro1"/>.</summary>
public partial class MainWindow
{
    /// <summary>Markers of objects from Spyro the Dragon are numbered from here.</summary>
    private const int Spyro2Spyro1MarkerBase = 300000;
    /// <summary>The source "level" Add Object's window and its test hook use for Spyro the Dragon.</summary>
    internal const int Spyro2FromSpyro1Source = -1;
    private readonly Dictionary<int, IReadOnlyList<Spyro2Spyro1Choice>> _spyro2Spyro1Choices = [];
    private string? _spyro2Spyro1DiscPath;
    private UniversalSourceLibrary? _spyro2Spyro1Library;

    /// <summary>Spyro the Dragon's disc library for building Spyro the Dragon objects into Spyro 2 (the original disc the
    /// Spyro the Dragon tab uses), or null when there is none. The path is read on the UI thread; the library is made
    /// once, on whichever thread first needs it.</summary>
    internal UniversalSourceLibrary? Spyro2Spyro1Library()
    {
        string? path = _spyro2Spyro1DiscPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        lock (_spyro2Spyro1Choices)
            return _spyro2Spyro1Library ??= NewSourceLibrary(path, _retailCatalog);
    }

    /// <summary>Remembers which Spyro the Dragon disc the Spyro 2 tab builds from (UI thread).</summary>
    private void NoteSpyro2Spyro1Disc()
    {
        string path = ResolveUniversalSourceDisc();
        if (path == _spyro2Spyro1DiscPath) return;
        lock (_spyro2Spyro1Choices) { _spyro2Spyro1DiscPath = path; _spyro2Spyro1Library = null; _spyro2Spyro1Choices.Clear(); }
    }

    private static string Spyro2Spyro1Kind(Spyro2Spyro1Role role) => role switch
    {
        Spyro2Spyro1Role.Gem => "gem",
        Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest or Spyro2Spyro1Role.LifeChest => "container",
        Spyro2Spyro1Role.Fodder => "fodder",
        Spyro2Spyro1Role.Enemy => "enemy",
        Spyro2Spyro1Role.Statue or Spyro2Spyro1Role.Talker => "character",
        _ => "other",
    };

    /// <summary>The rows of the open level's objects from Spyro the Dragon.</summary>
    private IEnumerable<Spyro2ObjectRow> Spyro2FromSpyro1Rows()
    {
        if (CurrentSpyro2Edits()?.FromSpyro1 is not { IsEmpty: false } objects) yield break;
        foreach (var o in objects.Objects)
        {
            var kind = Spyro2Spyro1Catalog.Find(o.Class);
            string name = $"{kind?.Name ?? $"Object 0x{o.Class:X3}"} (from Spyro the Dragon)";
            yield return new Spyro2ObjectRow(Spyro2Spyro1MarkerBase + o.Id, o.Class, name, kind is null ? "other" : Spyro2Spyro1Kind(kind.Role),
                o.Position, o.Heading, Spyro2Spyro1Catalog.Gems(o), Spyro1Id: o.Id);
        }
    }

    /// <summary>The kinds of Spyro the Dragon the open level can take, each with its refusal (read once per level; about
    /// six seconds).</summary>
    internal IReadOnlyList<Spyro2Spyro1Choice> Spyro2Spyro1ChoicesFor(Spyro2Level level)
    {
        lock (_spyro2Spyro1Choices)
            if (_spyro2Spyro1Choices.TryGetValue(level.Index, out var known)) return known;
        var library = Spyro2Spyro1Library();
        if (_spyro2Source?.Disc is not { } disc || library is null) return [];
        var choices = Spyro2Spyro1Catalog.ForLevel(disc, level, library);
        lock (_spyro2Spyro1Choices) _spyro2Spyro1Choices[level.Index] = choices;
        return choices;
    }

    /// <summary>Brings a kind of Spyro the Dragon into the open level, beside the selected object or Spyro's start.</summary>
    internal void AddSpyro2FromSpyro1(int spyro1Class)
    {
        if (CurrentSpyro2Level() is not { } level) return;
        if (Spyro2Spyro1Library() is null) { _spyro2Status.Text = "Spyro the Dragon's objects come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first."; return; }
        var choice = Spyro2Spyro1ChoicesFor(level).FirstOrDefault(c => c.Kind.Class == spyro1Class);
        if (choice is null) { _spyro2Status.Text = "Spyro the Dragon has no such object to bring."; return; }
        if (choice.Refusal is { } why) { _spyro2Status.Text = why; return; }
        var edits = EditCurrentSpyro2Level();
        var added = (edits.FromSpyro1 ??= new Spyro2Spyro1Edits()).Add(spyro1Class, choice.SourceLevel, Spyro2PlaceForNewObject(), 0);
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2Spyro1MarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Brought Spyro the Dragon's {choice.Kind.Name}: it behaves as {level.Name}'s {choice.HostName}. Drag it where you want it." +
            (choice.Kind.Role == Spyro2Spyro1Role.LifeChest ? " " + Spyro2Spyro1Catalog.LifeChestNote : "");
    }
}
