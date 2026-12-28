using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Add Object on the Spyro 2 tab: an object of any Spyro 2 level brought into the open one (its model,
/// pictures, sounds, settings and behaviour travel with it: <see cref="Spyro2ObjectImport"/>).</summary>
public partial class MainWindow
{
    /// <summary>Markers of objects brought from other levels are numbered from here.</summary>
    private const int Spyro2ImportMarkerBase = 200000;
    /// <summary>Marker numbers of whoever the level's new objectives put into it.</summary>
    private const int Spyro2TaskMarkerBase = 400000;
    private readonly Dictionary<int, IReadOnlyList<Spyro2TravelClass>> _spyro2Catalogs = [];
    private readonly Dictionary<int, Spyro2LevelData> _spyro2SourceLevels = [];

    /// <summary>Tests: chooses in the Add Object window (source level, kind's class); null shows the window.</summary>
    internal static Func<(int Level, int Class)?>? Spyro2AddObjectChoiceForTesting;
    /// <summary>Tests: runs before the window's list is read for a source (its place in the source box), and may throw.</summary>
    internal static Action<int>? Spyro2AddObjectFillFaultForTesting;
    /// <summary>Tests: the open Add Object window's source box, list and words (null: none open).</summary>
    internal (ComboBox Source, ListBox List, TextBlock Note)? Spyro2AddObjectWindowForTesting { get; private set; }

    /// <summary>The words Add Object's lists open with when the open level is past the objects the game keeps marks for
    /// (<see cref="Spyro2LevelWriter.FullNote"/>): its own, the copies and the other levels' and games' objects added to it.</summary>
    internal string? Spyro2FullNote(Spyro2Level level) =>
        Spyro2LevelWriter.FullNote(level.Name, _spyro2Base.Count + (CurrentSpyro2Edits() is { } e
            ? e.Added.Count + (e.Imported?.Objects.Count ?? 0) + (e.FromSpyro1?.Objects.Count ?? 0) : 0));

    private Spyro2LevelData Spyro2SourceLevel(int level)
    {
        if (!_spyro2SourceLevels.TryGetValue(level, out var data))
            _spyro2SourceLevels[level] = data = Spyro2LevelData.Read(_spyro2Source!.Disc!, Spyro2LevelAt(level));
        return data;
    }

    /// <summary>The rows of the open level's brought objects (after its placed objects and copies).</summary>
    private IEnumerable<Spyro2ObjectRow> Spyro2ImportedRows()
    {
        if (CurrentSpyro2Edits()?.Imported is not { IsEmpty: false } imported || _spyro2Source?.Disc == null) yield break;
        foreach (var o in imported.Objects)
        {
            Spyro2Object source;
            try { source = Spyro2SourceLevel(o.SourceLevel).Objects.First(x => x.Index == o.SourceIndex); }
            catch (Exception e) when (e is InvalidOperationException or IOException or InvalidDataException) { continue; }
            var cls = Spyro2Classes.Find(source.Class);
            string from = Spyro2Levels.All[o.SourceLevel].Name;
            yield return new Spyro2ObjectRow(Spyro2ImportMarkerBase + o.Id, source.Class, Spyro2PowerRowName(o) ?? $"{Spyro2Classes.Label(source)} (from {from})", Spyro2Display.Kind(cls.Category),
                o.Position, o.Heading, o.GemValue ?? source.Gems, ImportId: o.Id, Source: o.SourceIndex, SourceLevel: o.SourceLevel);
        }
    }

    /// <summary>The rows of whoever the open level's new objectives put into it: who asks, a friend to look up, lost animals.</summary>
    private IEnumerable<Spyro2ObjectRow> Spyro2TaskRows()
    {
        if (CurrentSpyro2Edits()?.Tasks is not { Count: > 0 } tasks || _spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) return [];
        List<Spyro2Tasks.Shown> cast;
        try { cast = Spyro2Tasks.Cast(disc, level, tasks); }
        catch (Exception e) when (e is IOException or InvalidDataException) { return []; }
        return cast.Select((c, i) => new Spyro2ObjectRow(Spyro2TaskMarkerBase + i, c.Class, c.Part switch
        {
            0 => $"{c.Name} ({Spyro2Tasks.Words(c.Task, cast)})",
            1 => $"{c.Name} (who {cast.First(x => x.Task == c.Task && x.Part == 0).Name} asks after)",
            _ => c.Name,
        }, c.Part < 2 ? "character" : "fodder", c.Position, c.Heading, Source: c.Source, Task: c.Task, TaskPart: c.Part));
    }

    /// <summary>Where a new object goes: beside the selected object, else beside Spyro's start, on the ground.</summary>
    private Vector3f Spyro2PlaceForNewObject()
    {
        var near = Spyro2Row(_spyro2Viewport.SelectedMoby) ?? _spyro2Rows.FirstOrDefault(r => r.Kind == "start");
        var at = near?.Position ?? default;
        var place = new Vector3f(at.X + 128, at.Y, at.Z);
        if (_spyro2Viewport.Geometry is { } geometry && TerrainSnapper.TryFindZAt(geometry.Polygons, place.X, place.Y, at.Z, out float z)) place = place with { Z = z };
        return place;
    }

    /// <summary>Brings a kind of object from another Spyro 2 level into the open one, beside the selected object or
    /// Spyro's start.</summary>
    internal void AddSpyro2ObjectFrom(int sourceLevel, int sourceClass)
    {
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level) return;
        var source = Spyro2Levels.All[sourceLevel];
        var catalog = Spyro2Catalog(sourceLevel);
        if (catalog.FirstOrDefault(c => c.Class == sourceClass) is not { } kind) { _spyro2Status.Text = "That level has no such object."; return; }
        if (kind.Refusal is { } why) { _spyro2Status.Text = why; return; }
        if (sourceLevel == level.Index)
        {
            // An object of this very level: a copy, as Add a Copy makes.
            if (_spyro2Base.FirstOrDefault(r => r.Index == kind.FirstObject) is { } same) CopySpyro2Object(same, Spyro2PlaceForNewObject());
            return;
        }
        if (Spyro2ObjectImport.Refusal(disc, level, source, kind.FirstObject) is { } refusal) { _spyro2Status.Text = refusal; return; }
        var edits = EditCurrentSpyro2Level();
        var added = (edits.Imported ??= new Spyro2ImportEdits()).Add(source, kind.FirstObject, Spyro2PlaceForNewObject(), 0);
        GroundSpyro2(level, id => id == $"imported:{added.Id}");
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2ImportMarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Brought {kind.Name} from {source.Name}: drag it where you want it. Its model, pictures, sounds and behaviour come with it.";
    }

    private IReadOnlyList<Spyro2TravelClass> Spyro2Catalog(int level)
    {
        if (!_spyro2Catalogs.TryGetValue(level, out var list))
            _spyro2Catalogs[level] = list = Spyro2ObjectCatalog.ForLevel(_spyro2Source!.Disc!, Spyro2LevelAt(level));
        return list;
    }

    internal async Task ShowSpyro2AddObjectAsync()
    {
        if (_spyro2Source?.Disc == null || _spyro2Level == null) { _spyro2Status.Text = "Open a level of your Spyro 2 disc first."; return; }
        NoteSpyro2Spyro1Disc();
        if (Spyro2AddObjectChoiceForTesting != null)
        {
            if (Spyro2AddObjectChoiceForTesting() is { } choice)
            {
                if (choice.Level == Spyro2FromSpyro1Source)
                {
                    var current = CurrentSpyro2Level()!;
                    await Task.Run(() => Spyro2Spyro1ChoicesFor(current));
                    AddSpyro2FromSpyro1(choice.Class);
                }
                else if (choice.Level == Spyro2ObjectivesSource) await AddSpyro2ObjectiveAsync((Spyro2ObjectiveKind)choice.Class);
                else if (choice.Level == Spyro2PowersSource) await AddSpyro2PowerAsync(choice.Class);
                else if (choice.Level == Spyro2FromYotdSource)
                {
                    var current = CurrentSpyro2Level()!;
                    await Task.Run(() => Spyro2YotdChoicesFor(current));
                    AddSpyro2FromYotd(Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Kinds[choice.Class].Id);
                }
                else AddSpyro2ObjectFrom(choice.Level, choice.Class);
            }
            return;
        }
        var levels = Spyro2Levels.All.ToList();
        // The first source is Spyro the Dragon (its objects on Spyro 2 behaviours); then every Spyro 2 level; last Year of
        // the Dragon (its objects the same way).
        var levelPick = new ComboBox
        {
            Name = "Spyro2AddObjectLevel", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "Spyro the Dragon (its objects, doing what Spyro 2's do)" }.Concat(levels.Select(l => l.Name))
                .Append("Spyro: Year of the Dragon (its objects, doing what Spyro 2's do)")
                .Append("Collectibles › Objectives: dragons and Year of the Dragon eggs (counted in the Guidebook)")
                .Append("Power-ups and power shrines (superflame, superfly, invincibility…)").ToArray(), SelectedIndex = _spyro2Level.Index + 1,
        };
        // Each kind with its picture from the game, as Spyro the Dragon's object gallery shows them (made as they are listed).
        var list = _spyro2AddObjectList = new ListBox { Name = "Spyro2AddObjectList", Height = 320, ItemTemplate = Spyro2PictureRowTemplate(28) };
        var note = new TextBlock { Name = "Spyro2AddObjectNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) };
        Spyro2AddObjectWindowForTesting = (levelPick, list, note);
        var add = NewButton("Add"); add.Name = "Spyro2AddObjectConfirm"; StyleModernPrimaryButton(add, ModernBlue, 100);
        var cancel = NewButton("Cancel");
        IReadOnlyList<Spyro2TravelClass> shown = [];
        IReadOnlyList<Spyro2Spyro1Choice> fromSpyro1 = [];
        IReadOnlyList<(Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Kind Yotd, Spyro2Spyro1Choice Choice)> fromYotd = [];
        int yotdSource = levels.Count + 1, objectivesSource = levels.Count + 2, powersSource = levels.Count + 3;
        IReadOnlyList<Spyro2PowerChoice> powers = [];
        IReadOnlyList<(Spyro2ObjectiveKind Kind, string Name, string? Refusal)> objectives = [];
        var here = CurrentSpyro2Level()!;
        // (A list that can't be read says so in the window and the session log; it never closes the editor: the owner's
        // crash of 2026-11-24 came from Spyro the Dragon's list.)
        async Task Fill()
        {
            try { await FillList(); }
            catch (Exception e) when (!BackgroundWork.IsFatal(e) && e is not OperationCanceledException)
            {
                note.Text = $"This list could not be read: {e.Message}";
                list.ItemsSource = null; shown = []; fromSpyro1 = []; fromYotd = []; objectives = []; powers = [];
                BackgroundWork.Report("listing what Add Object can bring", e);
            }
        }
        async Task FillList()
        {
            if (Spyro2AddObjectFillFaultForTesting is { } fault) fault(levelPick.SelectedIndex);
            fromYotd = []; objectives = []; powers = [];
            if (levelPick.SelectedIndex == powersSource)
            {
                shown = []; fromSpyro1 = [];
                powers = Spyro2PowerChoices(here);
                list.ItemsSource = Spyro2PowerItems(here);
                note.Text = "The game's own power-up gate, lit after the enemies you choose are defeated in the level, and shrines that give a power for good once the whole game's counts reach what you choose. Some can't go in: choose one to see why.";
                return;
            }
            if (levelPick.SelectedIndex == objectivesSource)
            {
                note.Text = "Checking what this level can take (a few seconds)…"; list.ItemsSource = null; shown = []; fromSpyro1 = [];
                var read = await Spyro2ObjectiveChoicesAsync(here);
                if (levelPick.SelectedIndex != objectivesSource) return;
                objectives = read;
                string dragonSource = Spyro2Spyro1Library() is { } lib ? await Task.Run(() => Spyro2Objectives.DragonSource(lib) ?? "") : "";
                var oItems = objectives.Select(o => new Spyro2PictureListItem(o.Name + (o.Refusal != null ? "  — can't go in" : ""),
                    o.Kind == Spyro2ObjectiveKind.Dragon ? Spyro1KindIconKey(dragonSource, Spyro2Objectives.DragonModelClass) : Spyro1KindIconKey(Spyro2Objectives.EggSource, Spyro2Objectives.EggId))).ToList();
                QueueSpyro2Icons(oItems.Select(i => i.Key!));
                list.ItemsSource = oItems;
                note.Text = "Collected when Spyro touches them, with sparkles. The Guidebook counts them: each level's page shows the ones it holds (found/placed), the world page the whole game's, and a level's percentage counts each as an orb. The memory card remembers them.";
                return;
            }
            if (levelPick.SelectedIndex == yotdSource)
            {
                note.Text = "Reading Year of the Dragon's objects for this level (a few seconds)…"; list.ItemsSource = null; shown = []; fromSpyro1 = [];
                if (Spyro2YotdObjectsMissing() is { Length: > 0 } missing) { note.Text = missing; return; }
                IReadOnlyList<(Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Kind Yotd, Spyro2Spyro1Choice Choice)> read;
                try { read = await Task.Run(() => Spyro2YotdChoicesFor(here)); }
                catch (Exception e) when (e is IOException or InvalidDataException) { note.Text = e.Message; return; }
                if (levelPick.SelectedIndex != yotdSource) return;
                fromYotd = [.. read.OrderBy(c => c.Choice.Refusal != null).ThenBy(c => c.Choice.Kind.Role).ThenBy(c => c.Yotd.Name)];
                var yItems = fromYotd.Select(c => new Spyro2PictureListItem($"{c.Yotd.Name}  (does what {c.Choice.HostName} does){(c.Choice.Refusal != null ? "  — can't come in" : "")}",
                    Spyro1KindIconKey(c.Choice.SourceLevel, c.Choice.Kind.Class))).ToList();
                QueueSpyro2Icons(yItems.Select(i => i.Key!));
                list.ItemsSource = yItems;
                note.Text = Spyro2FullNote(here) ?? "Each keeps Year of the Dragon's look and does what the Spyro 2 object named beside it does (Spyro 2's gems are Year of the Dragon's already). Some can't come in: choose one to see why.";
                return;
            }
            if (levelPick.SelectedIndex == 0)
            {
                note.Text = "Reading Spyro the Dragon's objects for this level (a few seconds)…"; list.ItemsSource = null; shown = [];
                if (Spyro2Spyro1Library() is null) { note.Text = "Spyro the Dragon's objects come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first."; return; }
                try { fromSpyro1 = await Task.Run(() => Spyro2Spyro1ChoicesFor(here)); }
                catch (Exception e) when (e is IOException or InvalidDataException) { note.Text = e.Message; return; }
                if (levelPick.SelectedIndex != 0) return;
                fromSpyro1 = [.. fromSpyro1.OrderBy(c => c.Refusal != null).ThenBy(c => c.Kind.Role).ThenBy(c => c.Kind.Name)];
                var s1Items = fromSpyro1.Select(c => new Spyro2PictureListItem($"{c.Kind.Name}  ({(c.HostName.Length == 0 ? "scenery" : $"acts like {c.HostName}")}){(c.Refusal != null ? "  — can't come in" : "")}",
                    Spyro2Spyro1Catalog.GemValue(c.Kind.Class) is int value ? Spyro2KindIconKey(here.Index, 1, value, 0, gem: true) : Spyro1KindIconKey(c.SourceLevel, c.Kind.Class))).ToList();
                QueueSpyro2Icons(s1Items.Select(i => i.Key!));
                list.ItemsSource = s1Items;
                note.Text = Spyro2FullNote(here) ?? "Each keeps Spyro the Dragon's look and does what the Spyro 2 object named beside it does. Some can't come in: choose one to see why.";
                return;
            }
            fromSpyro1 = [];
            int at = levelPick.SelectedIndex - 1;
            note.Text = $"Reading {levels[at].Name}'s objects…"; list.ItemsSource = null;
            try { shown = await Task.Run(() => Spyro2Catalog(at)); }
            catch (Exception e) when (e is IOException or InvalidDataException) { note.Text = e.Message; return; }
            // The list is filled only while the same level is still chosen (its entry in the box is the level plus one).
            if (levelPick.SelectedIndex != at + 1) return;
            shown = [.. shown.OrderBy(c => c.Refusal != null).ThenBy(c => c.Category).ThenBy(c => c.Name)];
            var items = shown.Select(c => new Spyro2PictureListItem($"{c.Name}  ({Spyro2Display.Kind(c.Category)}, {c.Placed} in {levels[at].Name}){(c.Refusal != null ? "  — can't travel" : "")}",
                Spyro2KindIconKey(at, c.Class, 1, 0, gem: c.Category == Spyro2ClassCategory.Gem))).ToList();
            QueueSpyro2Icons(items.Select(i => i.Key!));
            list.ItemsSource = items;
            note.Text = Spyro2FullNote(here) ?? (at == _spyro2Level!.Index ? "Objects of this level are added as copies." : "Its model, pictures, sounds and behaviour come with it. Some kinds can't travel: choose one to see why.");
        }
        levelPick.SelectionChanged += (_, _) => Fill().Forget("listing what Add Object can bring");
        list.SelectionChanged += (_, _) =>
        {
            if (levelPick.SelectedIndex == powersSource)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= powers.Count) return;
                note.Text = Spyro2PowerNote(powers[list.SelectedIndex]);
                add.IsEnabled = powers[list.SelectedIndex].Refusal == null;
                return;
            }
            if (levelPick.SelectedIndex == objectivesSource)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= objectives.Count) return;
                var o = objectives[list.SelectedIndex];
                note.Text = o.Refusal ?? (o.Kind == Spyro2ObjectiveKind.Dragon ? Spyro2Objectives.DragonNote : Spyro2Objectives.EggNote);
                add.IsEnabled = o.Refusal == null;
                return;
            }
            if (levelPick.SelectedIndex == yotdSource)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= fromYotd.Count) return;
                var y = fromYotd[list.SelectedIndex];
                note.Text = y.Choice.Refusal ?? $"{y.Yotd.Name}: looks as in Year of the Dragon and does what {y.Choice.HostLevel}'s {y.Choice.HostName} does.";
                add.IsEnabled = y.Choice.Refusal == null;
                return;
            }
            if (levelPick.SelectedIndex == 0)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= fromSpyro1.Count) return;
                var f = fromSpyro1[list.SelectedIndex];
                note.Text = f.Refusal ?? (CrossoverBonus.IsBonus(f.Kind.Class)
                    ? CrossoverBonus.Third.First(k => k.SourceClass == f.Kind.Class).Description
                    : $"{f.Kind.Name} acts like {f.HostLevel}’s {f.HostName}." + (f.Kind.Role == Spyro2Spyro1Role.LifeChest ? " " + Spyro2Spyro1Catalog.LifeChestNote : ""));
                add.IsEnabled = f.Refusal == null;
                return;
            }
            if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
            var c = shown[list.SelectedIndex];
            note.Text = c.Refusal ?? $"{c.Name}: about {(c.CodeBytes + c.ModelBytes + c.SettingsBytes) / 1024.0:0.#} KB of the level's memory{(c.Sounds > 0 ? $", {c.Sounds} sounds" : "")}.";
            add.IsEnabled = c.Refusal == null;
        };
        var content = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Add an object from any Spyro 2 level, or from Spyro the Dragon or Year of the Dragon", FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Children.Add(levelPick); content.Children.Add(list); content.Children.Add(note);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, add } });
        var dialog = new Window { Name = "Spyro2AddObjectDialog", Title = "Spyro 2: Add Object", Width = 560, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        int? chosenLevel = null, chosenClass = null;
        string? chosenYotd = null;
        Spyro2ObjectiveKind? chosenObjective = null;
        int? chosenPower = null;
        add.Click += (_, _) =>
        {
            if (levelPick.SelectedIndex == powersSource && list.SelectedIndex >= 0 && list.SelectedIndex < powers.Count) chosenPower = list.SelectedIndex;
            else if (levelPick.SelectedIndex == objectivesSource && list.SelectedIndex >= 0 && list.SelectedIndex < objectives.Count) chosenObjective = objectives[list.SelectedIndex].Kind;
            else if (levelPick.SelectedIndex == yotdSource && list.SelectedIndex >= 0 && list.SelectedIndex < fromYotd.Count) chosenYotd = fromYotd[list.SelectedIndex].Yotd.Id;
            else if (levelPick.SelectedIndex == 0 && list.SelectedIndex >= 0 && list.SelectedIndex < fromSpyro1.Count) { chosenLevel = Spyro2FromSpyro1Source; chosenClass = fromSpyro1[list.SelectedIndex].Kind.Class; }
            else if (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Count) { chosenLevel = levelPick.SelectedIndex - 1; chosenClass = shown[list.SelectedIndex].Class; }
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();
        Fill().Forget("listing what Add Object can bring");
        try { await dialog.ShowDialog(this); }
        finally { _spyro2AddObjectList = null; Spyro2AddObjectWindowForTesting = null; }
        if (chosenPower is int power) await AddSpyro2PowerAsync(power);
        else if (chosenObjective is { } objective) await AddSpyro2ObjectiveAsync(objective);
        else if (chosenYotd != null) AddSpyro2FromYotd(chosenYotd);
        else if (chosenLevel == Spyro2FromSpyro1Source && chosenClass is int s1) AddSpyro2FromSpyro1(s1);
        else if (chosenLevel is int l && chosenClass is int k) AddSpyro2ObjectFrom(l, k);
    }
}
