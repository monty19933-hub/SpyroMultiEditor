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
    /// <summary>The source "level" for Year of the Dragon (the test hook's class is the kind's place in
    /// <see cref="Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Kinds"/>).</summary>
    internal const int Spyro2FromYotdSource = -2;
    private readonly Dictionary<int, IReadOnlyList<(Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Kind Yotd, Spyro2Spyro1Choice Choice)>> _spyro2YotdChoices = [];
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
    private (string Japan, string Crash) _bonusDiscs;
    private void NoteSpyro2Spyro1Disc()
    {
        string path = ResolveUniversalSourceDisc();
        var bonusDiscs = (UniversalJapaneseDiscLocator.Find(_workspace), Spyro.Editor.Core.Crash.CrashWarpedDiscLocator.Find(_workspace));
        if (path == _spyro2Spyro1DiscPath && bonusDiscs == _bonusDiscs) return;
        _bonusDiscs = bonusDiscs;
        lock (_spyro2Spyro1Choices) { _spyro2Spyro1DiscPath = path; _spyro2Spyro1Library = null; _spyro2Spyro1Choices.Clear(); _spyro2YotdChoices.Clear(); }
    }

    private static string Spyro2Spyro1Kind(Spyro2Spyro1Role role) => role switch
    {
        Spyro2Spyro1Role.Gem => "gem",
        Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest or Spyro2Spyro1Role.LifeChest => "container",
        Spyro2Spyro1Role.Fodder => "fodder",
        Spyro2Spyro1Role.Enemy => "enemy",
        Spyro2Spyro1Role.Statue or Spyro2Spyro1Role.Talker => "character",
        Spyro2Spyro1Role.Objective => "orb",
        _ => "other",
    };

    /// <summary>The rows of the open level's objects from Spyro the Dragon.</summary>
    private IEnumerable<Spyro2ObjectRow> Spyro2FromSpyro1Rows()
    {
        if (CurrentSpyro2Edits()?.FromSpyro1 is not { IsEmpty: false } objects) yield break;
        foreach (var o in objects.Objects)
        {
            var kind = o.Objective == true ? Spyro2Objectives.KindFor(o.Class) : Spyro2Spyro1Catalog.Find(o.Class);
            // (A Year of the Dragon object comes in as its Spyro the Dragon conversion: named by its own kind. The objectives
            // are named as the Guidebook counts them.)
            string name = o.Objective == true && kind is not null ? kind.Name
                : Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.OfSpyro2Object(o) is { } yotd ? $"{yotd.Name} (from Year of the Dragon)"
                : $"{kind?.Name ?? $"Object 0x{o.Class:X3}"} (from Spyro the Dragon)";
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

    /// <summary>The Year of the Dragon kinds the open level can take, each with its refusal (read once per level; they come
    /// in as their Spyro the Dragon conversions, so Spyro the Dragon's disc is needed too). Empty without either disc.</summary>
    internal IReadOnlyList<(Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Kind Yotd, Spyro2Spyro1Choice Choice)> Spyro2YotdChoicesFor(Spyro2Level level)
    {
        lock (_spyro2Spyro1Choices)
            if (_spyro2YotdChoices.TryGetValue(level.Index, out var known)) return known;
        var library = Spyro2Spyro1Library();
        if (_spyro2Source?.Disc is not { } disc || library is null || Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.DiscOf(library) is null) return [];
        var choices = Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Spyro2Choices(disc, level, library);
        lock (_spyro2Spyro1Choices) _spyro2YotdChoices[level.Index] = choices;
        return choices;
    }

    /// <summary>What the Spyro 2 tab says when Year of the Dragon's objects can't be listed.</summary>
    internal string Spyro2YotdObjectsMissing() =>
        Spyro2Spyro1Library() is not { } library ? "Year of the Dragon's objects come in through Spyro the Dragon's: open your Spyro the Dragon (USA) disc on its tab first."
        : Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.DiscOf(library) is null ? Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.NoDisc : "";

    /// <summary>Brings a Year of the Dragon kind (its id) into the open level, beside the selected object or Spyro's start.</summary>
    internal void AddSpyro2FromYotd(string kindId)
    {
        if (CurrentSpyro2Level() is not { } level) return;
        if (Spyro2YotdObjectsMissing() is { Length: > 0 } missing) { _spyro2Status.Text = missing; return; }
        var pair = Spyro2YotdChoicesFor(level).FirstOrDefault(c => c.Yotd.Id == kindId);
        if (pair.Choice is not { } choice) { _spyro2Status.Text = "Year of the Dragon has no such object to bring."; return; }
        if (choice.Refusal is { } why) { _spyro2Status.Text = why; return; }
        var edits = EditCurrentSpyro2Level();
        var added = (edits.FromSpyro1 ??= new Spyro2Spyro1Edits()).Add(choice.Kind.Class, choice.SourceLevel, Spyro2PlaceForNewObject(), 0);
        GroundSpyro2(level, id => id == $"spyro1:{added.Id}");
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2Spyro1MarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Brought Year of the Dragon's {pair.Yotd.Name.Replace("Year of the Dragon ", "", StringComparison.Ordinal)}: it behaves as {level.Name}'s {choice.HostName}. Drag it where you want it.";
    }

    /// <summary>Brings a kind of Spyro the Dragon into the open level, beside the selected object or Spyro's start.</summary>
    internal void AddSpyro2FromSpyro1(int spyro1Class)
    {
        if (CurrentSpyro2Level() is not { } level) return;
        if (Spyro2Spyro1Library() is null) { _spyro2Status.Text = "Spyro the Dragon's objects come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first."; return; }
        var choice = Spyro2Spyro1ChoicesFor(level).FirstOrDefault(c => c.Kind.Class == spyro1Class);
        if (choice is null) { _spyro2Status.Text = "Spyro the Dragon has no such object to bring."; return; }
        if (choice.Refusal is { } why) { _spyro2Status.Text = why; return; }
        var at = Spyro2PlaceForNewObject();
        if (CrossoverBonus.IsBonus(spyro1Class) && _spyro2Source?.Disc is { } disc && Spyro2Spyro1Library() is { } library)
        {
            var trial = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).For(level);
            (trial.FromSpyro1 ??= new()).Add(spyro1Class, choice.SourceLevel, at, 0);
            if (Spyro2Spyro1Import.Refusal(disc, level, trial, library) is { } problem) { _spyro2Status.Text = problem; return; }
        }
        var edits = EditCurrentSpyro2Level();
        var added = (edits.FromSpyro1 ??= new Spyro2Spyro1Edits()).Add(spyro1Class, choice.SourceLevel, at, 0);
        GroundSpyro2(level, id => id == $"spyro1:{added.Id}");
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2Spyro1MarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Added {choice.Kind.Name}. " + (spyro1Class == CrossoverBonus.Sign ? "Set a message in Selected. Flame the sign in play." :
            CrossoverBonus.IsEgg(spyro1Class) ? "Collect it by touch. Its progress is separate from treasure." :
            choice.HostName.Length == 0 ? "Scenery." : $"It acts like {level.Name}’s {choice.HostName}.") + " Drag it where you want it." +
            (choice.Kind.Role == Spyro2Spyro1Role.LifeChest ? " " + Spyro2Spyro1Catalog.LifeChestNote : "");
    }
}
