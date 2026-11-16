using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Add Object on the Spyro 2 tab: an object of any Spyro 2 level brought into the open one (its model,
/// pictures, sounds, settings and behaviour travel with it: <see cref="Spyro2ObjectImport"/>).</summary>
public partial class MainWindow
{
    /// <summary>Markers of objects brought from other levels are numbered from here.</summary>
    private const int Spyro2ImportMarkerBase = 200000;
    private readonly Dictionary<int, IReadOnlyList<Spyro2TravelClass>> _spyro2Catalogs = [];
    private readonly Dictionary<int, Spyro2LevelData> _spyro2SourceLevels = [];

    /// <summary>Tests: chooses in the Add Object window (source level, kind's class); null shows the window.</summary>
    internal static Func<(int Level, int Class)?>? Spyro2AddObjectChoiceForTesting;

    private Spyro2LevelData Spyro2SourceLevel(int level)
    {
        if (!_spyro2SourceLevels.TryGetValue(level, out var data))
            _spyro2SourceLevels[level] = data = Spyro2LevelData.Read(_spyro2Source!.Disc!, Spyro2Levels.All[level]);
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
            yield return new Spyro2ObjectRow(Spyro2ImportMarkerBase + o.Id, source.Class, $"{Spyro2Classes.Label(source)} (from {from})", Spyro2Display.Kind(cls.Category),
                o.Position, o.Heading, o.GemValue ?? source.Gems, ImportId: o.Id, Source: o.SourceIndex, SourceLevel: o.SourceLevel);
        }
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
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2ImportMarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Brought {kind.Name} from {source.Name}: drag it where you want it. Its model, pictures, sounds and behaviour come with it.";
    }

    private IReadOnlyList<Spyro2TravelClass> Spyro2Catalog(int level)
    {
        if (!_spyro2Catalogs.TryGetValue(level, out var list))
            _spyro2Catalogs[level] = list = Spyro2ObjectCatalog.ForLevel(_spyro2Source!.Disc!, Spyro2Levels.All[level]);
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
                else AddSpyro2ObjectFrom(choice.Level, choice.Class);
            }
            return;
        }
        var levels = Spyro2Levels.All.ToList();
        // The first source is Spyro the Dragon (its objects on Spyro 2 behaviours); then every Spyro 2 level.
        var levelPick = new ComboBox
        {
            Name = "Spyro2AddObjectLevel", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "Spyro the Dragon (its objects, doing what Spyro 2's do)" }.Concat(levels.Select(l => l.Name)).ToArray(), SelectedIndex = _spyro2Level.Index + 1,
        };
        var list = new ListBox { Name = "Spyro2AddObjectList", Height = 320 };
        var note = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) };
        var add = NewButton("Add"); add.Name = "Spyro2AddObjectConfirm"; StyleModernPrimaryButton(add, ModernBlue, 100);
        var cancel = NewButton("Cancel");
        IReadOnlyList<Spyro2TravelClass> shown = [];
        IReadOnlyList<Spyro2Spyro1Choice> fromSpyro1 = [];
        var here = CurrentSpyro2Level()!;
        async Task Fill()
        {
            if (levelPick.SelectedIndex == 0)
            {
                note.Text = "Reading Spyro the Dragon's objects for this level (a few seconds)…"; list.ItemsSource = null; shown = [];
                if (Spyro2Spyro1Library() is null) { note.Text = "Spyro the Dragon's objects come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first."; return; }
                try { fromSpyro1 = await Task.Run(() => Spyro2Spyro1ChoicesFor(here)); }
                catch (Exception e) when (e is IOException or InvalidDataException) { note.Text = e.Message; return; }
                if (levelPick.SelectedIndex != 0) return;
                fromSpyro1 = [.. fromSpyro1.OrderBy(c => c.Refusal != null).ThenBy(c => c.Kind.Role).ThenBy(c => c.Kind.Name)];
                list.ItemsSource = fromSpyro1.Select(c => $"{c.Kind.Name}  (does what {c.HostName} does){(c.Refusal != null ? "  — can't come in" : "")}").ToList();
                note.Text = "Each keeps Spyro the Dragon's look and does what the Spyro 2 object named beside it does. Some can't come in: choose one to see why.";
                return;
            }
            fromSpyro1 = [];
            int at = levelPick.SelectedIndex - 1;
            note.Text = $"Reading {levels[at].Name}'s objects…"; list.ItemsSource = null;
            try { shown = await Task.Run(() => Spyro2Catalog(at)); }
            catch (Exception e) when (e is IOException or InvalidDataException) { note.Text = e.Message; return; }
            if (levelPick.SelectedIndex != at) return;
            shown = [.. shown.OrderBy(c => c.Refusal != null).ThenBy(c => c.Category).ThenBy(c => c.Name)];
            list.ItemsSource = shown.Select(c => $"{c.Name}  ({Spyro2Display.Kind(c.Category)}, {c.Placed} in {levels[at].Name}){(c.Refusal != null ? "  — can't travel" : "")}").ToList();
            note.Text = at == _spyro2Level!.Index ? "Objects of this level are added as copies." : "Its model, pictures, sounds and behaviour come with it. Some kinds can't travel: choose one to see why.";
        }
        levelPick.SelectionChanged += async (_, _) => await Fill();
        list.SelectionChanged += (_, _) =>
        {
            if (levelPick.SelectedIndex == 0)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= fromSpyro1.Count) return;
                var f = fromSpyro1[list.SelectedIndex];
                note.Text = f.Refusal ?? $"{f.Kind.Name}: looks as in Spyro the Dragon and does what {f.HostLevel}'s {f.HostName} does." + (f.Kind.Role == Spyro2Spyro1Role.LifeChest ? " " + Spyro2Spyro1Catalog.LifeChestNote : "");
                add.IsEnabled = f.Refusal == null;
                return;
            }
            if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
            var c = shown[list.SelectedIndex];
            note.Text = c.Refusal ?? $"{c.Name}: about {(c.CodeBytes + c.ModelBytes + c.SettingsBytes) / 1024.0:0.#} KB of the level's memory{(c.Sounds > 0 ? $", {c.Sounds} sounds" : "")}.";
            add.IsEnabled = c.Refusal == null;
        };
        var content = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Add an object from any Spyro 2 level, or from Spyro the Dragon", FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Children.Add(levelPick); content.Children.Add(list); content.Children.Add(note);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, add } });
        var dialog = new Window { Name = "Spyro2AddObjectDialog", Title = "Spyro 2: Add Object", Width = 560, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        int? chosenLevel = null, chosenClass = null;
        add.Click += (_, _) =>
        {
            if (levelPick.SelectedIndex == 0 && list.SelectedIndex >= 0 && list.SelectedIndex < fromSpyro1.Count) { chosenLevel = Spyro2FromSpyro1Source; chosenClass = fromSpyro1[list.SelectedIndex].Kind.Class; }
            else if (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Count) { chosenLevel = levelPick.SelectedIndex - 1; chosenClass = shown[list.SelectedIndex].Class; }
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();
        _ = Fill();
        await dialog.ShowDialog(this);
        if (chosenLevel == Spyro2FromSpyro1Source && chosenClass is int s1) AddSpyro2FromSpyro1(s1);
        else if (chosenLevel is int l && chosenClass is int k) AddSpyro2ObjectFrom(l, k);
    }
}
