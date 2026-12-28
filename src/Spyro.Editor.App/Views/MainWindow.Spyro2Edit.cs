using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Changing Spyro 2 levels: drag, turn, remove and put back, copies, gem values, Spyro's start; kept in the
/// project as they are made (<see cref="Spyro2Edits"/>, _local/spyro2/spyro2-edits.json); Create BIN builds a Spyro 2
/// game from the user's disc with them.</summary>
public partial class MainWindow
{
    /// <summary>Markers of added copies are numbered from here (placed objects keep the game's own numbers).</summary>
    private const int Spyro2CopyMarkerBase = 100000;
    /// <summary>The marker of Spyro's start.</summary>
    private const int Spyro2StartMarker = -100;

    private Spyro2Edits _spyro2Edits = new();
    private List<Spyro2ObjectRow> _spyro2Base = [], _spyro2Rows = [];
    private Spyro2ObjectRow? _spyro2Clipboard;
    private DispatcherTimer? _spyro2SaveTimer;
    private bool _spyro2Unsaved, _spyro2Building;
    private string? _spyro2LastCue;
    private Button? _spyro2SaveButton, _spyro2CreateBinButton, _spyro2ShowGameButton;
    private TextBlock? _spyro2GemLine;

    internal Spyro2Edits Spyro2EditsForTesting => _spyro2Edits;
    internal IReadOnlyList<Spyro2ObjectRow> Spyro2RowsForTesting => _spyro2Rows;
    internal string? Spyro2LastCueForTesting => _spyro2LastCue;
    internal bool Spyro2BuildingForTesting => _spyro2Building;
    private string Spyro2EditsPath => Spyro2Edits.WorkspacePath(_workspace.RootPath);

    private void LoadSpyro2Edits()
    {
        try { _spyro2Edits = Spyro2Edits.Read(Spyro2EditsPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            _spyro2Edits = new();
            _spyro2Status.Text = "Your Spyro 2 changes could not be read (" + e.Message + "); new changes start afresh.";
        }
    }

    private Spyro2LevelEdits? CurrentSpyro2Edits() => _spyro2Level == null ? null : _spyro2Edits.Find(_spyro2Level.Index);

    private Spyro2LevelEdits EditCurrentSpyro2Level()
    {
        var level = _spyro2Level ?? throw new InvalidOperationException("No Spyro 2 level is open.");
        var edits = _spyro2Edits.Levels.FirstOrDefault(l => l.Level == level.Index);
        if (edits == null) { edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name }; _spyro2Edits.Levels.Add(edits); }
        return edits;
    }

    /// <summary>Changes are written to the project at once; a drag a moment after it stops (and in any case on Save, ⌘S,
    /// Create BIN, opening another level, the other game's tab and closing the window).</summary>
    private void Spyro2Changed(bool dragging = false)
    {
        _spyro2Unsaved = true;
        SetSpyro2Check(null);
        RefreshSpyro2GemLine();
        if (!dragging) { SaveSpyro2Edits(); return; }
        _spyro2SaveTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => SaveSpyro2Edits());
        _spyro2SaveTimer.Stop(); _spyro2SaveTimer.Start();
        RefreshSpyro2Actions();
    }

    internal bool SaveSpyro2Edits()
    {
        _spyro2SaveTimer?.Stop();
        if (!_spyro2Unsaved) return true;
        try
        {
            foreach (var level in _spyro2Edits.Levels) level.Tidy();
            Directory.CreateDirectory(Path.GetDirectoryName(Spyro2EditsPath)!);
            _spyro2Edits.Write(Spyro2EditsPath);
            _spyro2Unsaved = false;
            RefreshSpyro2Actions();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _spyro2Status.Text = "Your Spyro 2 changes could not be saved: " + e.Message;
            return false;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // What the view shows: the level's objects with this project's changes.

    /// <summary>The open level's objects as changed: placed ones moved, turned, revalued or removed; copies after them;
    /// Spyro's start last.</summary>
    private void RebuildSpyro2Rows()
    {
        var edits = CurrentSpyro2Edits();
        var rows = new List<Spyro2ObjectRow>();
        foreach (var o in _spyro2Base)
        {
            var change = edits?.Find(o.Index);
            var row = change == null ? o : o with
            {
                Position = change.Position ?? o.Position,
                Heading = change.Heading ?? o.Heading,
                Gems = change.Removed ? 0 : change.GemValue ?? o.Gems,
                Removed = change.Removed,
            };
            if (_spyro2Shown?.TerrainExit is { } exit && row.Index == exit.Index && !row.Removed && row.Position == exit.Saved &&
                change is not { Position: not null, PlacesFollow: not true })
                row = row with { Position = exit.Resolved };
            rows.Add(row);
        }
        foreach (var added in edits?.Added ?? [])
        {
            if (_spyro2Base.FirstOrDefault(o => o.Index == added.Source) is not { } source) continue;
            rows.Add(source with
            {
                Index = Spyro2CopyMarkerBase + added.Id, Name = source.Name + " (copy)", Position = added.Position, Heading = added.Heading,
                Gems = added.GemValue ?? source.Gems, Removed = false, AddedId = added.Id, Source = source.Index,
            });
        }
        rows.AddRange(Spyro2ImportedRows());
        rows.AddRange(Spyro2FromSpyro1Rows());
        rows.AddRange(Spyro2TaskRows());
        if (_spyro2Shown is { } shown)
        {
            var start = edits?.Start;
            rows.Add(new Spyro2ObjectRow(Spyro2StartMarker, -1, "Spyro's start", "start", start?.Position ?? shown.Start, start?.Heading ?? shown.StartHeading));
            // The Game Camera's entry view follows Spyro's start (Return to Entry).
            var at = start?.Position ?? shown.Start;
            _spyro2Viewport.SetLevelEntryPose(new Spyro.Editor.Core.Cache.PortableLevelEntryPose("spyro2-" + (_spyro2Level?.Index ?? -1),
                _spyro2Level?.Name ?? "", -1, -1, 0, (int)Math.Round(at.X * 16), (int)Math.Round(at.Y * 16), (int)Math.Round(at.Z * 16),
                (start?.Heading ?? shown.StartHeading) & 0xFF, 0));
        }
        _spyro2Rows = rows;
        _spyro2Markers = [.. rows.Select(Spyro2Marker)];
        _spyro2Viewport.Mobys = _spyro2Markers;
        RefreshSpyro2Icons();
        _spyro2Viewport.InvalidateVisual();
    }

    private Spyro2ObjectRow? Spyro2Row(Moby? marker) => marker == null ? null : _spyro2Rows.FirstOrDefault(r => r.Index == marker.Index);

    /// <summary>The level's gems as changed against the game's total for it (Create BIN keeps every level's total).</summary>
    private (int Now, int Game) Spyro2Gems() => (_spyro2Rows.Where(r => !r.Removed).Sum(r => r.Gems), _spyro2Base.Sum(r => r.Gems));

    private void RefreshSpyro2GemLine()
    {
        if (_spyro2GemLine == null) return;
        var (now, game) = Spyro2Gems();
        _spyro2GemLine.IsVisible = _spyro2Level != null && game > 0;
        _spyro2GemLine.Text = now == game
            ? $"Gems: {now} of the game's {game}."
            : $"Gems: {now}, {Math.Abs(now - game)} {(now < game ? "short of" : "over")} the game's {game}. The game counts {game} for this level, so Create BIN needs them to add up: change a gem's or a vase's value, or put one back.";
        _spyro2GemLine.Foreground = new SolidColorBrush(now == game ? ShellTreasureInk : Color.FromRgb(176, 96, 0));
    }

    private void RefreshSpyro2Actions()
    {
        if (_spyro2SaveButton != null)
        {
            _spyro2SaveButton.IsEnabled = _spyro2Source != null && !_spyro2Building;
            ToolTip.SetTip(_spyro2SaveButton, _spyro2Unsaved ? "Save your Spyro 2 changes now (⌘S). They are also kept a moment after you make them." : "Your Spyro 2 changes are kept in the project as you make them.");
        }
        if (_spyro2CreateBinButton != null) _spyro2CreateBinButton.IsEnabled = _spyro2Source != null && !_spyro2Building && !_spyro2RandomGameBusy;
        if (_spyro2ShowGameButton != null) _spyro2ShowGameButton.IsVisible = _spyro2LastCue != null && File.Exists(_spyro2LastCue);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Changing objects.

    /// <summary>Drag: the object moves over the ground, keeping its height above it (dz moves it up or down).</summary>
    internal void MoveSpyro2Object(Moby marker, float dx, float dy, float dz)
    {
        if (Spyro2Row(marker) is not { } row || row.Removed) return;
        var from = marker.Position;
        float x = from.X + dx, y = from.Y + dy, z = from.Z + dz;
        if (Math.Abs(dz) < 0.001f && _spyro2Viewport.Geometry is { } geometry &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, from.X, from.Y, from.Z, out float groundFrom) &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, x, y, from.Z, out float groundTo))
            z = from.Z + (groundTo - groundFrom);
        var to = new Vector3f((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(z));
        // One that stood on the floor stays at its own height over it (MainWindow.Grounding.cs).
        if (Math.Abs(dz) < 0.001f && FollowSpyro2Floor(row, from, to) is float onFloor) to = to with { Z = MathF.Round(onFloor) };
        marker.Position = to;
        var edits = EditCurrentSpyro2Level();
        if (row.Index == Spyro2StartMarker) edits.SetStart(to, marker.YawByte);
        else if (row.Task is { } task) Spyro2Tasks.Move(task, row.TaskPart, to, null);
        else if (row.ImportId is int brought) edits.Imported!.Move(brought, to);
        else if (row.Spyro1Id is int fromSpyro1) edits.FromSpyro1!.Move(fromSpyro1, to);
        else if (row.AddedId is int id) edits.MoveAdded(id, to);
        else
        {
            edits.Move(row.Index, to);
            // A creature keeps its home and path in its own data: they move with it, or it runs back to the old ones.
            if (row.Class == Spyro2RewardGround.ExitClass) edits.Change(row.Index).PlacesFollow = false;
            else if (row.Kind is "enemy" or "fodder" or "character") edits.Change(row.Index).PlacesFollow = true;
        }
        int at = _spyro2Rows.IndexOf(row);
        _spyro2Rows[at] = row with { Position = to };
        _spyro2Viewport.InvalidateVisual();
        Spyro2Changed(dragging: true);
        ShowSpyro2Selection(marker);
        _spyro2Status.Text = $"Moved {row.Name}.";
    }

    internal void TurnSpyro2Object(Moby marker, int heading)
    {
        if (Spyro2Row(marker) is not { } row || row.Removed || marker.YawByte == heading) return;
        marker.YawByte = heading;
        var edits = EditCurrentSpyro2Level();
        if (row.Index == Spyro2StartMarker) edits.SetStart(marker.Position, heading);
        else if (row.Task is { } task) Spyro2Tasks.Move(task, row.TaskPart, null, heading);
        else if (row.ImportId is int brought) edits.Imported!.Turn(brought, heading);
        else if (row.Spyro1Id is int fromSpyro1) edits.FromSpyro1!.Turn(fromSpyro1, heading);
        else if (row.AddedId is int id) edits.TurnAdded(id, heading);
        else edits.Turn(row.Index, heading);
        _spyro2Rows[_spyro2Rows.IndexOf(row)] = row with { Heading = heading };
        _spyro2Viewport.InvalidateVisual();
        Spyro2Changed(dragging: true);
        ShowSpyro2Selection(marker);
        _spyro2Status.Text = $"Turned {row.Name} to {Moby.YawByteToDegrees(heading):0.#}°.";
    }

    internal void RemoveSpyro2Object(Spyro2ObjectRow row)
    {
        if (row.Index == Spyro2StartMarker) { _spyro2Status.Text = "Spyro's start can be moved but not removed."; return; }
        var edits = EditCurrentSpyro2Level();
        if (row.Task is { } task) { TakeAwaySpyro2Task(row, task); return; }
        if (row.ImportId is int brought) edits.Imported!.Remove(brought);
        else if (row.Spyro1Id is int fromSpyro1) edits.FromSpyro1!.Remove(fromSpyro1);
        else if (row.AddedId is int id) edits.RemoveAdded(id); else edits.Remove(row.Index);
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        ShowSpyro2Selection(null);
        string warning = row.Kind is "character" or "portal" ? " Removing a character or a portal can leave the level impossible to finish." : "";
        _spyro2Status.Text = $"Removed {row.Name}.{(row.AddedId == null && row.ImportId == null && row.Spyro1Id == null ? " Put it back from the Objects tab." : "")}{warning}";
    }

    /// <summary>Takes away somebody of a new objective: a lost animal fewer to find, or the whole objective, whose orb then lies there.</summary>
    private void TakeAwaySpyro2Task(Spyro2ObjectRow row, Spyro2LevelTask task)
    {
        if (CurrentSpyro2Level() is not { } level) return;
        bool whole = Spyro2Tasks.TakeAway(level, EditCurrentSpyro2Level(), task, row.TaskPart, row.Position);
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        ShowSpyro2Selection(null);
        _spyro2Status.Text = whole ? "Took away the objective: its orb lies there to pick up now." : $"Took away {row.Name}: {task.Need} to find now.";
    }

    internal void PutBackSpyro2Object(Spyro2ObjectRow row)
    {
        var edits = EditCurrentSpyro2Level();
        if (row.Index == Spyro2StartMarker) edits.ResetStart();
        else if (row.ImportId is int brought) edits.Imported!.Remove(brought);
        else if (row.Spyro1Id is int fromSpyro1) edits.FromSpyro1!.Remove(fromSpyro1);
        else if (row.AddedId is int id) edits.RemoveAdded(id);
        else edits.Restore(row.Index);
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        var marker = _spyro2Markers.FirstOrDefault(m => m.Index == row.Index);
        ShowSpyro2Selection(marker);
        _spyro2Status.Text = row.AddedId != null || row.ImportId != null || row.Spyro1Id != null ? $"Took away {row.Name}." : $"{row.Name} is back as the game has it.";
    }

    /// <summary>A copy of an object of the level, beside it (or at <paramref name="at"/>).</summary>
    internal void CopySpyro2Object(Spyro2ObjectRow row, Vector3f? at = null)
    {
        if (row.Index == Spyro2StartMarker || row.Class < 0) { _spyro2Status.Text = "Spyro's start can't be copied."; return; }
        if (row.Spyro1Id != null && CurrentSpyro2Edits()?.FromSpyro1 is { } fromSpyro1 && fromSpyro1.Find(row.Spyro1Id.Value) is { } original)
        {
            // Another of the same kind from Spyro the Dragon, beside it.
            var again = fromSpyro1.Add(original.Class, original.SourceLevel, at ?? new Vector3f(row.Position.X + 64, row.Position.Y + 64, row.Position.Z), row.Heading, original.GemValue);
            again.SignText = original.SignText;
            RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels();
            if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2Spyro1MarkerBase + again.Id) is { } copied) { _spyro2Viewport.FocusMobys([copied]); ShowSpyro2Selection(copied); }
            _spyro2Status.Text = $"Added another {row.Name} beside it: drag it where you want it.";
            return;
        }
        if (row.Task != null) { _spyro2Status.Text = "Somebody of a new objective can be moved, turned or taken away, but not copied."; return; }
        if (row.ImportId != null && CurrentSpyro2Level() is { } here)
        {
            // A copy of an object from another level: brought from there again.
            var again = (EditCurrentSpyro2Level().Imported ??= new()).Add(Spyro.Editor.Core.Spyro2.Spyro2Levels.All[row.SourceLevel], row.Source,
                at ?? new Vector3f(row.Position.X + 64, row.Position.Y + 64, row.Position.Z), row.Heading);
            RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels();
            if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2ImportMarkerBase + again.Id) is { } copied) { _spyro2Viewport.FocusMobys([copied]); ShowSpyro2Selection(copied); }
            _spyro2Status.Text = $"Added another {row.Name} beside it: drag it where you want it.";
            return;
        }
        int source = row.AddedId != null ? row.Source : row.Index;
        var place = at ?? new Vector3f(row.Position.X + 64, row.Position.Y + 64, row.Position.Z);
        if (at == null && _spyro2Viewport.Geometry is { } geometry &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, row.Position.X, row.Position.Y, row.Position.Z, out float g0) &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, place.X, place.Y, row.Position.Z, out float g1))
            place = place with { Z = row.Position.Z + (g1 - g0) };
        var added = EditCurrentSpyro2Level().Add(source, place, row.Heading, row.Gems > 0 && row.Gems != _spyro2Base.First(o => o.Index == source).Gems ? row.Gems : null);
        if (CurrentSpyro2Level() is { } copiedIn) GroundSpyro2(copiedIn, id => id == $"added:{added.Id}");
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        var marker = _spyro2Markers.FirstOrDefault(m => m.Index == Spyro2CopyMarkerBase + added.Id);
        if (marker != null) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        _spyro2Status.Text = $"Added a copy of {row.Name} beside it: drag it where you want it.";
    }

    internal void SetSpyro2GemValue(Spyro2ObjectRow row, int value)
    {
        if (row.Gems == value) return;
        var edits = EditCurrentSpyro2Level();
        if (row.ImportId is int brought) edits.Imported!.SetGemValue(brought, value);
        else if (row.Spyro1Id is int fromSpyro1) edits.FromSpyro1!.SetGemValue(fromSpyro1, value);
        else if (row.AddedId is int id) edits.SetAddedGemValue(id, value);
        else if (value == _spyro2Base.First(o => o.Index == row.Index).Gems) { var change = edits.Change(row.Index); change.GemValue = null; }
        else edits.SetGemValue(row.Index, value);
        _spyro2Rows[_spyro2Rows.IndexOf(row)] = row with { Gems = value };
        Spyro2Changed();
        RefreshSpyro2Panels();
        ShowSpyro2Selection(_spyro2Markers.FirstOrDefault(m => m.Index == row.Index));
        _spyro2Status.Text = $"{row.Name} now gives {value} ({Spyro2Classes.GemColour(value)}).";
    }

    /// <summary>What a new objective is, for the selection card.</summary>
    private string Spyro2TaskNote(Spyro2LevelTask task)
    {
        var level = CurrentSpyro2Level();
        string orb = level != null && Spyro2Rewards.OrbId(level, task.Orb) is { } id && Spyro.Editor.Core.Logic.Spyro2GameLogic.Map(_spyro2Edits.NewWorld).Location(id)?.Name is { } name ? $"the orb \"{name}\"" : "one of the level's orbs";
        var cast = _spyro2Source?.Disc is { } disc && level != null ? Spyro2Tasks.Cast(disc, level, [task]) : [];
        return cast.Count == 0 ? $"New objective for {orb}." : $"New objective for {orb}. {cast[0].Name}: {Spyro2Tasks.Words(task, cast)}.";
    }

    /// <summary>The Selected box's actions for a Spyro 2 object.</summary>
    private void AddSpyro2SelectionActions(Spyro2ObjectRow row, Moby? marker)
    {
        if (_spyro2SelectedLines == null || _spyro2Source == null) return;
        var actions = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
        if (row.Index == Spyro2StartMarker)
        {
            _spyro2SelectedLines.Children.Add(Spyro2Line("Where Spyro begins the level on a new game or Load Game (back from a level he stands by its portal). Drag it, or turn it with its arrow.", true));
            if (CurrentSpyro2Edits()?.Start != null) actions.Children.Add(Action("Put Back", "Spyro2PutBack", () => PutBackSpyro2Object(row)));
        }
        else if (row.Removed)
        {
            _spyro2SelectedLines.Children.Add(Spyro2Line("Removed: it is not in the game Create BIN makes.", true));
            actions.Children.Add(Action("Put Back", "Spyro2PutBack", () => PutBackSpyro2Object(row)));
        }
        else
        {
            if (row.Spyro1Id is int jp && CurrentSpyro2Edits()?.FromSpyro1?.Find(jp) is
                { Class: Spyro.Editor.Core.Universal.CrossoverBonus.Sign } sign)
                _spyro2SelectedLines.Children.Add(SignEditor("Spyro2", sign.SignText, message =>
                {
                    EditCurrentSpyro2Level().FromSpyro1!.Find(jp).SignText = message;
                    Spyro2Changed();
                    _spyro2Status.Text = message == null ? "Automatic hint restored." : "Sign hint updated.";
                }));
            if (_spyro2Source.IsGemHolder(row.Class))
            {
                var values = Spyro2Edits.GemValues;
                var pick = new ComboBox
                {
                    Name = "Spyro2GemValue", MinWidth = 150,
                    ItemsSource = values.Select(v => $"{v} ({Spyro2Classes.GemColour(v)})").ToArray(),
                    SelectedIndex = Array.IndexOf(values, row.Gems),
                };
                pick.SelectionChanged += (_, _) => { if (pick.SelectedIndex >= 0 && values[pick.SelectedIndex] != row.Gems) SetSpyro2GemValue(row, values[pick.SelectedIndex]); };
                _spyro2SelectedLines.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8,
                    Children = { new TextBlock { Text = "Gives", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 }, pick }
                });
            }
            if (row.Task is { } asked) _spyro2SelectedLines.Children.Add(Spyro2Line(Spyro2TaskNote(asked), true));
            else actions.Children.Add(Action("Add a Copy", "Spyro2AddCopy", () => CopySpyro2Object(row)));
            actions.Children.Add(Action(row.AddedId != null || row.ImportId != null || row.Spyro1Id != null || row.Task != null ? "Take Away" : "Remove", "Spyro2Remove", () => RemoveSpyro2Object(row)));
            bool changed = row.AddedId == null && row.ImportId == null && row.Spyro1Id == null && row.Task == null && CurrentSpyro2Edits()?.Find(row.Index) != null;
            if (changed) actions.Children.Add(Action("Put Back", "Spyro2PutBack", () => PutBackSpyro2Object(row)));
            _spyro2SelectedLines.Children.Add(Spyro2Line("Drag to move (it keeps its height above the ground), turn with its arrow, Delete removes" + (row.Task != null ? "." : ", ⌘C ⌘V copies."), true));
        }
        if (actions.Children.Count > 0) _spyro2SelectedLines.Children.Add(ShellActionGrid(actions));

        static Button Action(string text, string name, Action run)
        {
            var b = NewButton(text, run); b.Name = name;
            StyleModernSecondaryButton(b, text is "Remove" or "Take Away" ? ModernRed : null);
            return b;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Create BIN for Spyro 2.

    internal async Task CreateSpyro2BinAsync()
    {
        if (_spyro2RandomGameBusy) { _spyro2Status.Text = "Wait for Random Game to finish before creating a BIN."; return; }
        if (_spyro2Source == null || _spyro2Building || !SaveSpyro2Edits()) return;
        EditorDiagnostics.RecordAction("Spyro 2: Create BIN", $"{_spyro2Edits.Levels.Count(l => !l.IsEmpty)} levels changed");
        NoteSpyro2Spyro1Disc();
        // Objects half in the ground, floating, or straddling a slope or an edge: said in plain words, with Fix It.
        if (!await CheckSpyro2GroundingBeforeCreateAsync()) return;
        var source = _spyro2Source;
        _spyro2Building = true; RefreshSpyro2Actions();
        _spyro2Status.Text = "Checking your Spyro 2 changes…";
        try
        {
            using var hatchling = UseProjectCrossoverHatchling();
            var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
            // Levels left out of the game (☰ › Left Out of the Game…) are made as the game has them.
            int leftOut = WithoutSpyro2LeftOut(edits);
            // Measured as the Random Game measures the game it makes (MainWindow.RandomGame.Spyro2Fit.cs): every level's
            // edits, the code every level carries, the disc space, and a Random Game made here must still be finishable
            // (Spyro2GameLogic).
            var tagged = await Task.Run(() => Spyro2CreateBinMeasure(source, edits, Spyro2RandomGameRefusal));
            IReadOnlyList<string> problems = [.. tagged.Select(p => p.Message)];
            SetSpyro2Check(problems);
            if (problems.Count > 0)
            {
                EditorDiagnostics.RecordWarning("Spyro 2: Create BIN stopped", string.Join(" ", problems.Take(8)));
                _spyro2Status.Text = "Create BIN stopped: " + problems[0] + (problems.Count > 1 ? $" (and {problems.Count - 1} more)" : "");
                // Whose own changes stop it: offered to be left out (as Spyro the Dragon's Fix It leaves out what stops it).
                var blame = await Task.Run(() => Spyro2Blame(source, edits, tagged));
                // A Random Game's levels Create BIN refuses (one made before the game was measured as Create BIN measures
                // it): Fix It For Me makes them fit, as the Random Game now does.
                bool fixIt = !_spyro2FixingIt && _spyro2Source?.Disc is not null && RandomGameRecord.Read(_workspace.RootPath, "spyro2") is not null && tagged.Any(p => p.Level is int);
                _spyro2Building = false; RefreshSpyro2Actions();
                switch (await ShowSpyro2ProblemsChoiceAsync(problems, blame, fixIt))
                {
                    case Spyro2ProblemsChoice.LeaveOut:
                        LeaveOtherGameLevelsOut(Spyro2Folder, blame);
                        await CreateSpyro2BinAsync();
                        break;
                    case Spyro2ProblemsChoice.FixIt:
                        await FixSpyro2RandomGameForMeAsync();
                        break;
                }
                return;
            }
            _spyro2Status.Text = "Making your Spyro 2 game…";
            string output = Path.Combine(Spyro2OutputFolderForTesting ?? EnsureUserOutputDirectory(), "Spyro 2 - Edited.bin");
            string cue = await source.BuildAsync(edits, output, CancellationToken.None);
            string where = "";
            if (Spyro2OutputFolderForTesting == null) (cue, where) = await PutCreatedGameAwayAsync(cue);
            _spyro2LastCue = cue;
            int levels = _spyro2Edits.Levels.Count(l => !l.IsEmpty);
            _spyro2Status.Text = (levels == 0
                ? $"Made {Path.GetFileName(cue)}: no changes yet, so it is the game as it is. Open the CUE file in your emulator."
                : $"Made {Path.GetFileName(cue)} with your changes to {levels} level{(levels == 1 ? "" : "s")}. Open the CUE file in your emulator.") +
                (leftOut > 0 ? $" {leftOut} level{(leftOut == 1 ? " is" : "s are")} left out as the game has {(leftOut == 1 ? "it" : "them")} (☰ › Left Out of the Game…)." : "") + source.BuildNotes + where;
            if (Spyro2OutputFolderForTesting == null) RevealCreatedGame(cue);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            EditorDiagnostics.RecordException("creating the Spyro 2 game", e);
            _spyro2Status.Text = "Create BIN stopped: " + e.Message;
        }
        finally { _spyro2Building = false; RefreshSpyro2Actions(); }
    }

    /// <summary>Tests: where Spyro 2's Create BIN writes (instead of the user's output folder).</summary>
    internal static string? Spyro2OutputFolderForTesting;

    /// <summary>Tests: receives what stops Create BIN instead of the window listing it.</summary>
    internal static Action<IReadOnlyList<string>>? Spyro2ProblemsForTesting;

    /// <summary>What stops Create BIN; with <paramref name="blame"/>, the offer to leave those levels out (true: the user
    /// chose to).</summary>
    private async Task<bool> ShowSpyro2ProblemsAsync(IReadOnlyList<string> problems, IReadOnlyList<OtherGameLeftOut>? blame = null) =>
        await ShowSpyro2ProblemsChoiceAsync(problems, blame, false) == Spyro2ProblemsChoice.LeaveOut;

    private enum Spyro2ProblemsChoice { None, LeaveOut, FixIt }

    /// <summary>Set while Fix It For Me remakes a Random Game (its own Create BIN does not offer it again).</summary>
    private bool _spyro2FixingIt;

    /// <summary>Fix It For Me on a Random Game Create BIN refuses: every level it would refuse made to fit (its power-up out,
    /// its fly-in off, made again from its next seed, fewer dragons and eggs; MainWindow.RandomGame.Spyro2Fit.cs), then
    /// Create BIN again.</summary>
    private async Task FixSpyro2RandomGameForMeAsync()
    {
        if (_spyro2Source?.Disc is not { } disc) return;
        _spyro2FixingIt = true;
        _spyro2Building = true; RefreshSpyro2Actions();
        List<string> notes = [];
        try
        {
            var left = await FitSpyro2RandomGameAsync(disc, true, notes);
            EditorDiagnostics.RecordAction("Spyro 2 Fix It For Me", string.Join(" ", notes) + (left.Count > 0 ? " Still: " + left[0].Message : ""));
            _spyro2Building = false; RefreshSpyro2Actions();
            await CreateSpyro2BinAsync();
            if (notes.Count > 0 && _spyro2Status.Text?.StartsWith("Made ", StringComparison.Ordinal) == true) _spyro2Status.Text += " Fixed first: " + string.Join("; ", notes) + ".";
        }
        finally { _spyro2FixingIt = false; _spyro2Building = false; RefreshSpyro2Actions(); }
    }

    /// <summary>What stops Create BIN, with the offers: leave <paramref name="blame"/> out; with <paramref name="fixIt"/>,
    /// Fix It For Me (a Random Game's levels made to fit).</summary>
    private async Task<Spyro2ProblemsChoice> ShowSpyro2ProblemsChoiceAsync(IReadOnlyList<string> problems, IReadOnlyList<OtherGameLeftOut>? blame, bool fixIt)
    {
        bool offer = blame is { Count: > 0 };
        if (Spyro2ProblemsForTesting != null)
        {
            Spyro2ProblemsForTesting(problems);
            if (fixIt && Spyro2FixItAnswerForTesting?.Invoke(problems) == true) return Spyro2ProblemsChoice.FixIt;
            return offer && LeaveOutAnswerForTesting?.Invoke(LeaveOutWords(blame!)) == true ? Spyro2ProblemsChoice.LeaveOut : Spyro2ProblemsChoice.None;
        }
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Create BIN needs a few changes first", FontSize = 18, FontWeight = FontWeight.SemiBold });
        foreach (var p in problems.Take(12)) content.Children.Add(new TextBlock { Text = "• " + p, TextWrapping = TextWrapping.Wrap });
        if (problems.Count > 12) content.Children.Add(new TextBlock { Text = $"…and {problems.Count - 12} more.", Foreground = new SolidColorBrush(ModernMutedInk) });
        var choice = Spyro2ProblemsChoice.None;
        Window? shown = null;
        var ok = NewButton("OK"); StyleModernPrimaryButton(ok, ModernBlue, 100);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        if (fixIt)
        {
            content.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk),
                Text = "Fix It For Me makes your random game's levels fit: a level Create BIN refuses loses an object of another level that would stop the game there, its power-up or its fly-in, or is made again from its next seed (its rewards, dragons and eggs placed again), and Create BIN goes on.",
            });
            var fix = NewButton("Fix It For Me"); fix.Name = "Spyro2FixItButton";
            fix.Click += (_, _) => { choice = Spyro2ProblemsChoice.FixIt; shown?.Close(); };
            buttons.Children.Add(fix);
        }
        if (offer)
        {
            string names = LeaveOutWords(blame!);
            content.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk),
                Text = $"Or leave {names} out of this game: Create BIN then makes {(blame!.Count == 1 ? "it" : "them")} as the game has {(blame.Count == 1 ? "it" : "them")}. Your changes stay in your project; ☰ › Left Out of the Game… puts them back in.",
            });
            var leaveOut = NewButton("Leave Out and Create BIN"); leaveOut.Name = "Spyro2LeaveOutButton";
            leaveOut.Click += (_, _) => { choice = Spyro2ProblemsChoice.LeaveOut; shown?.Close(); };
            buttons.Children.Add(leaveOut);
        }
        buttons.Children.Add(ok);
        content.Children.Add(buttons);
        var dialog = new Window { Name = "Spyro2ProblemsDialog", Title = "Spyro 2: Create BIN", Width = 560, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        shown = dialog;
        ok.Click += (_, _) => dialog.Close();
        await dialog.ShowDialog(this);
        return choice;
    }

    private void ShowSpyro2Game() => _spyro2Status.Text = ShowCreatedGame(_spyro2LastCue, "Spyro 2 - Edited.cue");
}
