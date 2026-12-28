using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Changing Year of the Dragon levels (stage 2): drag, turn, remove and put back, copies (⌘C ⌘V, Add a Copy),
/// Add Object from this level's areas and from other levels, gem values, Spyro's start (main area), Undo (⌘Z). Changes are
/// kept in the project as they are made (<see cref="YotdEdits"/>, _local/yotd/yotd-edits.json; the Multi-Editor's own
/// project folder); Create BIN makes a playable Year of the Dragon game from the user's disc with them
/// (<see cref="YearOfTheDragonExport"/>). Every change is checked as it is made: one the game could not take (a kind this
/// area can't draw, no memory left) is taken back at once and the window says why, in plain words.</summary>
public partial class MainWindow
{
    /// <summary>Markers of added copies are numbered from here (placed objects keep the game's own numbers).</summary>
    private const int YotdCopyMarkerBase = 100000;
    /// <summary>The marker of Spyro's start.</summary>
    private const int YotdStartMarker = -100;
    /// <summary>Markers of the eggs an "everything new" ground lays to pick up are numbered from here.</summary>
    private const int YotdTaskEggMarkerBase = 300000;
    /// <summary>Markers of whoever a level's new objectives put into it are numbered from here.</summary>
    private const int YotdTaskMarkerBase = 400000;
    /// <summary>What the editor says of an egg an "everything new" ground lays to pick up.</summary>
    internal const string YotdTaskEggWords = "An egg to pick up that came with this level's new ground (its task needed the level's own ground). It comes and goes with the new ground, so it can't be moved, copied or taken out here: make the level again to lay it somewhere else.";
    private const int YotdUndoDepth = 100;

    private YotdEdits _yotdEdits = new();
    private bool _yotdEditsRead;
    private List<YotdObjectRow> _yotdRows = [];
    private YotdObjectRow? _yotdClipboard;
    private DispatcherTimer? _yotdSaveTimer;
    private bool _yotdUnsaved, _yotdBuilding;
    private string? _yotdLastCue;
    private sealed record YotdUndoStep(string Edits, IReadOnlyDictionary<string, string?>? RandomGameFiles = null);
    private readonly List<YotdUndoStep> _yotdUndo = [];
    private (int Marker, DateTime At)? _yotdLastDrag;
    private (int Now, int Release)? _yotdOtherGems;
    private Button? _yotdSaveButton, _yotdCreateBinButton, _yotdUndoButton, _yotdAddObjectButton, _yotdShowGameButton;
    private TextBlock? _yotdGemLine;

    /// <summary>Tests: where Create BIN writes (instead of the user's output folder).</summary>
    internal static string? YotdOutputFolderForTesting;
    /// <summary>Tests: chooses in the Add Object window (source level, area, class); null shows the window.</summary>
    internal static Func<(int Level, int Area, int Class)?>? YotdAddObjectChoiceForTesting;

    internal YotdEdits YotdEditsForTesting => _yotdEdits;
    internal IReadOnlyList<YotdObjectRow> YotdRowsForTesting => _yotdRows;
    internal string? YotdLastCueForTesting => _yotdLastCue;
    internal bool YotdBuildingForTesting => _yotdBuilding;
    private string YotdEditsPath => YotdEdits.WorkspacePath(_workspace.RootPath);

    private void ReadYotdEdits()
    {
        if (_yotdEditsRead) return;
        _yotdEditsRead = true;
        try { _yotdEdits = YotdEdits.Read(YotdEditsPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            _yotdEdits = new();
            _yotdStatus.Text = "Your Year of the Dragon changes could not be read (" + e.Message + "); new changes start afresh.";
        }
    }

    private YotdAreaEdits? CurrentYotdEdits() => _yotdArea == null ? null : _yotdEdits.Find(_yotdArea.Level, _yotdArea.Area);

    private YotdAreaEdits EditCurrentYotdArea()
    {
        var area = _yotdArea ?? throw new InvalidOperationException("No Year of the Dragon level is open.");
        return _yotdEdits.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[area.Level], area.Area));
    }

    /// <summary>Keeps what the edits were before a change, for Undo (a drag counts once).</summary>
    private void RememberYotdUndo(int? dragMarker = null)
    {
        if (dragMarker is int m && _yotdLastDrag is { } last && last.Marker == m && DateTime.UtcNow - last.At < TimeSpan.FromMilliseconds(800))
        {
            _yotdLastDrag = (m, DateTime.UtcNow);
            return;
        }
        _yotdLastDrag = dragMarker is int marker ? (marker, DateTime.UtcNow) : null;
        PushYotdUndo(new(_yotdEdits.ToJson()));
        RefreshYotdActions();
    }

    private void PushYotdUndo(YotdUndoStep step)
    {
        _yotdUndo.Add(step);
        if (!_yotdRandomGameBusy && _yotdUndo.Count > YotdUndoDepth) _yotdUndo.RemoveAt(0);
    }

    private void RestoreYotdUndo()
    {
        var before = _yotdUndo[^1];
        _yotdUndo.RemoveAt(_yotdUndo.Count - 1);
        _yotdEdits = YotdEdits.FromJson(before.Edits);
        if (before.RandomGameFiles is null) return;
        foreach (var (path, contents) in before.RandomGameFiles)
        {
            if (contents is null) File.Delete(path);
            else
            {
                string temp = path + ".tmp";
                File.WriteAllText(temp, contents);
                File.Move(temp, path, overwrite: true);
            }
        }
    }

    /// <summary>Takes back the last change (⌘Z or Undo).</summary>
    internal void UndoYotdChange()
    {
        if (_yotdUndo.Count == 0) { _yotdStatus.Text = "Nothing to undo on the Year of the Dragon tab."; return; }
        if (_yotdRandomGameBusy) return;
        bool wholeGame = _yotdUndo[^1].RandomGameFiles is not null;
        RestoreYotdUndo();
        if (wholeGame) RefreshYotdNavigator();
        _yotdLastDrag = null;
        RebuildYotdRows();
        YotdChanged();
        RefreshYotdPanels();
        ShowYotdSelection(null);
        _yotdStatus.Text = "Took back the last change.";
    }

    /// <summary>Changes are written to the project at once; a drag a moment after it stops (and in any case on Save, ⌘S,
    /// Create BIN, opening another area, the other games' tabs and closing the window).</summary>
    private void YotdChanged(bool dragging = false)
    {
        _yotdUnsaved = true;
        SetYotdCheck(null);
        RefreshYotdGemLine();
        if (!dragging) { SaveYotdEdits(); return; }
        _yotdSaveTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => SaveYotdEdits());
        _yotdSaveTimer.Stop(); _yotdSaveTimer.Start();
        RefreshYotdActions();
    }

    internal bool SaveYotdEdits()
    {
        _yotdSaveTimer?.Stop();
        if (!_yotdUnsaved) return true;
        try
        {
            _yotdEdits.Write(YotdEditsPath);
            _yotdUnsaved = false;
            RefreshYotdActions();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _yotdStatus.Text = "Your Year of the Dragon changes could not be saved: " + e.Message;
            return false;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // What the view shows: the area's objects with this project's changes.

    /// <summary>The open area's objects as changed: placed ones moved, turned, revalued or removed; copies after them;
    /// Spyro's start last (main area).</summary>
    private void RebuildYotdRows()
    {
        var shown = _yotdShown;
        var area = _yotdArea;
        var rows = new List<YotdObjectRow>();
        if (shown != null && area != null)
        {
            var edits = CurrentYotdEdits();
            var asking = YotdTaskRows();
            foreach (var o in shown.Objects)
            {
                // An egg somebody gives for a new objective, and whoever gives it in the game as released, are not in the level.
                if (asking.LeftOut.Contains(o.Index)) continue;
                var change = edits?.Find(o.Index);
                var row = change == null ? o : o with
                {
                    Position = change.Position ?? o.Position, Heading = change.Heading ?? o.Heading,
                    Gems = change.Removed ? 0 : change.GemValue ?? o.Gems, Removed = change.Removed,
                };
                rows.Add(edits?.NewGround?.ThiefChases?.Any(c => c.Thief == o.Index) == true
                    ? row with { Name = "Egg thief", Named = true }
                    : row);
            }
            foreach (var added in edits?.Added ?? [])
            {
                var source = added.Copied ? shown.Objects.FirstOrDefault(o => o.Index == added.Source)
                    : _yotdSource?.SourceObject(added.FromLevel ?? area.Level, added.FromArea ?? area.Area, added.Source);
                if (source == null) continue;
                string from = added.Copied ? "copy" : "from " + (added.FromLevel is int l && l != area.Level ? YearOfTheDragonLevels.All[l].Name : $"sub-area {added.FromArea}".Replace("sub-area 0", "the main area"));
                rows.Add(source with
                {
                    Index = YotdCopyMarkerBase + added.Id, Name = $"{source.Name} ({from})", Position = added.Position, Heading = added.Heading,
                    Gems = added.GemValue ?? source.Gems, Removed = false, AddedId = added.Id, Source = added.Source, FromLevel = added.FromLevel, FromArea = added.FromArea,
                });
            }
            rows.AddRange(YotdForeignRows(edits));
            rows.AddRange(asking.Rows);
            // "Everything new": the eggs the new ground lays to pick up (shown, not edited: they go with the ground).
            if (area.Main)
                rows.AddRange(YearOfTheDragonEverythingNew.TaskEggsOf(YearOfTheDragonLevels.All[area.Level], edits?.NewGround).Select((e, k) =>
                    new YotdObjectRow(YotdTaskEggMarkerBase + k, YearOfTheDragonEverythingNew.EggClass, $"Egg to pick up: {e.Name}", "egg", e.At, e.Heading, TaskEgg: true)));
            if (area.Main)
            {
                var start = edits?.Start;
                rows.Add(new YotdObjectRow(YotdStartMarker, -1, "Spyro's start", "start", start?.Position ?? shown.Start, start?.Heading ?? shown.StartHeading));
            }
        }
        _yotdRows = rows;
        _yotdMarkers = [.. rows.Select(YotdMarker)];
        _yotdViewport.Mobys = _yotdMarkers;
        RefreshYotdIcons();
        _yotdViewport.InvalidateVisual();
    }

    /// <summary>The rows of whoever the open level's new objectives put into it (who asks, a friend to look up, lost animals), and the
    /// level's own objects that are not in the game meanwhile.</summary>
    private (IReadOnlyList<YotdObjectRow> Rows, HashSet<int> LeftOut) YotdTaskRows()
    {
        if (_yotdArea is not { Main: true } area || CurrentYotdEdits()?.NewGround is not { Tasks: { Count: > 0 } tasks } ground || _yotdSource?.Disc is not { } disc) return ([], []);
        try
        {
            var level = YearOfTheDragonLevels.All[area.Level];
            var cast = YearOfTheDragonTasks.Cast(disc, level, tasks);
            return ([.. cast.Select((c, i) => new YotdObjectRow(YotdTaskMarkerBase + i, c.Class, c.Part switch
            {
                0 => $"{c.Name} ({YearOfTheDragonTasks.Words(c.Task, cast)})",
                1 => $"{c.Name} (who {cast.First(x => x.Task == c.Task && x.Part == 0).Name} asks after)",
                _ => c.Name,
            }, c.Part < 2 ? "character" : "fodder", c.Position, c.Heading, Source: c.Source, Task: c.Task, TaskPart: c.Part))], YearOfTheDragonTasks.LeftOut(disc, level, ground));
        }
        catch (Exception e) when (e is IOException or InvalidDataException) { return ([], []); }
    }

    /// <summary>What a new objective is, for the selection card.</summary>
    private string YotdTaskNote(Spyro.Editor.Core.Spyro2.Spyro2LevelTask task)
    {
        if (_yotdArea is not { } area) return "";
        var level = YearOfTheDragonLevels.All[area.Level];
        string egg = $"New objective for the egg \"{YearOfTheDragonEverythingNew.EggName(level, task.Orb)}\".";
        var cast = _yotdSource?.Disc is { } disc ? YearOfTheDragonTasks.Cast(disc, level, [task]) : [];
        return cast.Count == 0 ? egg : $"{egg} {cast[0].Name}: {YearOfTheDragonTasks.Words(task, cast)}.";
    }

    private YotdObjectRow? YotdRow(Moby? marker) => marker == null ? null : _yotdRows.FirstOrDefault(r => r.Index == marker.Index);

    /// <summary>The level's placed gems now and as released (all its areas): the other areas' as counted when the area
    /// opened, the open area's from the view.</summary>
    private (int Now, int Release)? YotdGems()
    {
        if (_yotdShown == null) return null;
        int open = _yotdRows.Where(r => !r.Removed && r.Index != YotdStartMarker).Sum(r => r.Gems), openRelease = _yotdShown.Objects.Sum(o => o.Gems);
        return _yotdOtherGems is { } other ? (other.Now + open, other.Release + openRelease) : (open, openRelease);
    }

    /// <summary>The other areas' gems of the open level (with their edits), counted off the window's thread.</summary>
    private void CountYotdOtherGems()
    {
        _yotdOtherGems = null;
        if (_yotdSource is not { } source || _yotdArea is not { } area) return;
        var others = _yotdEdits.OfLevel(area.Level).Where(e => e.Area != area.Area).Select(e => e.Clone()).ToList();
        int openRelease = _yotdShown?.Objects.Sum(o => o.Gems) ?? 0;
        Task.Run(() => source.LevelGems(area.Level, others)).ContinueWith(t =>
        {
            if (t.IsFaulted || t.Result is not { } all) return;
            Dispatcher.UIThread.Post(() =>
            {
                if (!ReferenceEquals(_yotdArea, area)) return;
                // The preview leaves the open area as released: what it counts there is taken off.
                _yotdOtherGems = (all.Now - openRelease, all.Release - openRelease);
                RefreshYotdGemLine();
            });
        }, TaskScheduler.Default).Forget("counting the Year of the Dragon game's gems");
    }

    private void RefreshYotdGemLine()
    {
        if (_yotdGemLine == null) return;
        var gems = YotdGems();
        _yotdGemLine.IsVisible = gems is { Release: > 0 } || gems is { Now: > 0 };
        if (gems is not { } g) return;
        string level = _yotdArea is { } a ? a.LevelName : "this level";
        _yotdGemLine.Text = g.Now == g.Release
            ? $"Placed gems in {level}: {g.Now} of {g.Release}."
            : $"Placed gems in {level}: {g.Now}, {Math.Abs(g.Now - g.Release)} {(g.Now < g.Release ? "short of" : "over")} the game's {g.Release}. The game counts the level finished only with all its gems, so Create BIN needs them to add up: change a gem's or a basket's value, or put one back.";
        _yotdGemLine.Foreground = new SolidColorBrush(g.Now == g.Release ? ShellTreasureInk : Color.FromRgb(176, 96, 0));
    }

    private void RefreshYotdActions()
    {
        bool open = _yotdSource != null && !_yotdBuilding && !_yotdRandomGameBusy;
        if (_yotdSaveButton != null)
        {
            _yotdSaveButton.IsEnabled = open;
            ToolTip.SetTip(_yotdSaveButton, _yotdUnsaved ? "Save your Year of the Dragon changes now (⌘S). They are also kept a moment after you make them." : "Your Year of the Dragon changes are kept in the project as you make them.");
        }
        if (_yotdUndoButton != null) _yotdUndoButton.IsEnabled = _yotdUndo.Count > 0 && !_yotdBuilding && !_yotdRandomGameBusy;
        if (_yotdAddObjectButton != null) _yotdAddObjectButton.IsEnabled = open && _yotdShown != null;
        if (_yotdCreateBinButton != null) _yotdCreateBinButton.IsEnabled = open;
        if (_yotdShowGameButton != null) _yotdShowGameButton.IsVisible = _yotdLastCue != null && File.Exists(_yotdLastCue);
    }

    /// <summary>After a change that adds or grows something: takes it back at once when the game could not take it.</summary>
    private bool YotdChangeFits()
    {
        if (_yotdSource == null || _yotdArea == null) return true;
        string? why;
        try { why = _yotdSource.Refusal(_yotdArea.Level, _yotdEdits.OfLevel(_yotdArea.Level)); }
        catch (Exception e) when (e is IOException or InvalidDataException) { why = e.Message; }
        if (why == null) return true;
        if (_yotdUndo.Count > 0) RestoreYotdUndo();
        RebuildYotdRows();
        RefreshYotdPanels();
        _ = ShowYotdNoticeAsync("That can't go in", why);
        return false;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Changing objects.

    private const string YotdThiefChaseWords = "This thief and its egg belong to a generated chase. Use Random Level Here to lay out a new course.";

    private bool OnYotdThiefChase(YotdObjectRow row) => row.AddedId == null && row.ForeignId == null
        && CurrentYotdEdits()?.NewGround?.ThiefChases?.Any(c => c.Contains(row.Index)) == true;

    /// <summary>Drag: the object moves over the ground, keeping its height above it (dz moves it up or down).</summary>
    internal void MoveYotdObject(Moby marker, float dx, float dy, float dz)
    {
        if (YotdRow(marker) is not { } row || row.Removed) return;
        if (row.Index == YotdStartMarker && _yotdArea is { Main: false }) return;
        if (row.TaskEgg) { _yotdStatus.Text = YotdTaskEggWords; return; }
        if (OnYotdThiefChase(row)) { _yotdStatus.Text = YotdThiefChaseWords; return; }
        var from = marker.Position;
        float x = from.X + dx, y = from.Y + dy, z = from.Z + dz;
        if (Math.Abs(dz) < 0.001f && _yotdViewport.Geometry is { } geometry &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, from.X, from.Y, from.Z, out float groundFrom) &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, x, y, from.Z, out float groundTo))
            z = from.Z + (groundTo - groundFrom);
        var to = new Vector3f((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(z));
        // One that stood on the floor stays at its own height over it (MainWindow.Grounding.cs).
        if (Math.Abs(dz) < 0.001f && FollowYotdFloor(row, from, to) is float onFloor) to = to with { Z = MathF.Round(onFloor) };
        if (to.X < 0 || to.Y < 0 || to.Z < 0) { _yotdStatus.Text = "The game places objects only above and to the right of the level's corner (0, 0, 0)."; return; }
        RememberYotdUndo(marker.Index);
        marker.Position = to;
        var edits = EditCurrentYotdArea();
        if (row.Index == YotdStartMarker) edits.SetStart(to, marker.YawByte);
        else if (row.Task is { } task) Spyro.Editor.Core.Spyro2.Spyro2Tasks.Move(task, row.TaskPart, to, null);
        else if (row.ForeignId is int f) edits.MoveForeign(f, to);
        else if (row.AddedId is int id) edits.MoveAdded(id, to);
        else edits.Move(row.Index, to);
        _yotdRows[_yotdRows.IndexOf(row)] = row with { Position = to };
        _yotdViewport.InvalidateVisual();
        YotdChanged(dragging: true);
        ShowYotdSelection(marker);
        _yotdStatus.Text = $"Moved {row.Name}.";
    }

    internal void TurnYotdObject(Moby marker, int heading)
    {
        if (YotdRow(marker) is not { } row || row.Removed || marker.YawByte == heading) return;
        if (row.Index == YotdStartMarker && _yotdArea is { Main: false }) return;
        if (row.TaskEgg) { _yotdStatus.Text = YotdTaskEggWords; return; }
        if (OnYotdThiefChase(row)) { _yotdStatus.Text = YotdThiefChaseWords; return; }
        RememberYotdUndo(marker.Index);
        marker.YawByte = heading;
        var edits = EditCurrentYotdArea();
        if (row.Index == YotdStartMarker) edits.SetStart(marker.Position, heading);
        else if (row.Task is { } task) Spyro.Editor.Core.Spyro2.Spyro2Tasks.Move(task, row.TaskPart, null, heading);
        else if (row.ForeignId is int f) edits.TurnForeign(f, heading);
        else if (row.AddedId is int id) edits.TurnAdded(id, heading);
        else edits.Turn(row.Index, heading);
        _yotdRows[_yotdRows.IndexOf(row)] = row with { Heading = heading };
        _yotdViewport.InvalidateVisual();
        YotdChanged(dragging: true);
        ShowYotdSelection(marker);
        _yotdStatus.Text = $"Turned {row.Name} to {Moby.YawByteToDegrees(heading):0.#}°.";
    }

    internal void RemoveYotdObject(YotdObjectRow row)
    {
        if (row.Index == YotdStartMarker) { _yotdStatus.Text = "Spyro's start can be moved but not removed."; return; }
        if (row.TaskEgg) { _yotdStatus.Text = YotdTaskEggWords; return; }
        if (OnYotdThiefChase(row)) { _yotdStatus.Text = YotdThiefChaseWords; return; }
        if (row.Removed) return;
        if (row.Kind == "egg" && row.AddedId == null)
        {
            _ = ShowYotdNoticeAsync("That can't be taken out", "A dragon egg can be moved but not taken out: the game counts each level's eggs (the totals are in its code), so a level without one could never be finished.");
            return;
        }
        RememberYotdUndo();
        var edits = EditCurrentYotdArea();
        if (row.Task is { } task)
        {
            bool whole = YearOfTheDragonTasks.TakeAway(edits, task, row.TaskPart);
            RebuildYotdRows();
            YotdChanged();
            RefreshYotdPanels();
            ShowYotdSelection(null);
            _yotdStatus.Text = whole ? "Took away the objective: its egg lies in the level to pick up now." : $"Took away {row.Name}: {task.Need} to find now.";
            return;
        }
        if (row.ForeignId is int f) edits.RemoveForeign(f);
        else if (row.AddedId is int id) edits.RemoveAdded(id); else edits.Remove(row.Index);
        RebuildYotdRows();
        YotdChanged();
        RefreshYotdPanels();
        ShowYotdSelection(null);
        string warning = row.Kind is "character" or "portal" or "controller" ? " Removing a character, a portal or one of the level's helpers can leave the level impossible to finish." : "";
        _yotdStatus.Text = $"Removed {row.Name}.{(row.AddedId == null && row.ForeignId == null ? " Put it back from the Selected box, or ⌘Z." : "")}{warning}";
    }

    internal void PutBackYotdObject(YotdObjectRow row)
    {
        if (OnYotdThiefChase(row)) { _yotdStatus.Text = YotdThiefChaseWords; return; }
        RememberYotdUndo();
        var edits = EditCurrentYotdArea();
        if (row.Index == YotdStartMarker) edits.ResetStart();
        else if (row.ForeignId is int f) edits.RemoveForeign(f);
        else if (row.AddedId is int id) edits.RemoveAdded(id);
        else edits.Restore(row.Index);
        RebuildYotdRows();
        YotdChanged();
        RefreshYotdPanels();
        ShowYotdSelection(_yotdMarkers.FirstOrDefault(m => m.Index == row.Index));
        _yotdStatus.Text = row.AddedId != null || row.ForeignId != null ? $"Took away {row.Name}." : $"{row.Name} is back as the game has it.";
    }

    /// <summary>A copy of an object of the area, beside it (or at <paramref name="at"/>).</summary>
    internal void CopyYotdObject(YotdObjectRow row, Vector3f? at = null)
    {
        if (row.Index == YotdStartMarker || row.Class < 0) { _yotdStatus.Text = "Spyro's start can't be copied."; return; }
        if (row.TaskEgg) { _yotdStatus.Text = YotdTaskEggWords; return; }
        if (OnYotdThiefChase(row)) { _yotdStatus.Text = YotdThiefChaseWords; return; }
        if (row.Task != null) { _yotdStatus.Text = "Somebody of a new objective can be moved, turned or taken away, but not copied."; return; }
        var place = at ?? YotdBeside(row.Position);
        if (row.ForeignKind is { } foreign)
        {
            string? text = row.ForeignId is int id ? CurrentYotdEdits()?.ForeignObject(id).SignText : null;
            AddYotdForeign(foreign, place, row.Heading, row.Kind is "gem" or "container" ? row.Gems : null, text);
            return;
        }
        RememberYotdUndo();
        var edits = EditCurrentYotdArea();
        int? gem = row.Gems > 0 && row.Gems != (row.AddedId != null ? row.Gems : _yotdShown?.Objects.FirstOrDefault(o => o.Index == row.Index)?.Gems) ? row.Gems : null;
        var added = row.AddedId != null
            ? edits.Add(row.Source, place, row.Heading, row.Gems > 0 ? row.Gems : null, row.FromLevel, row.FromArea)
            : edits.Add(row.Index, place, row.Heading, gem);
        if (_yotdArea is { } open) GroundYotd(new YearOfTheDragonArea(YearOfTheDragonLevels.All[open.Level], open.Area), id => id == $"added:{added.Id}");
        RebuildYotdRows();
        if (!YotdChangeFits()) return;
        YotdChanged();
        RefreshYotdPanels();
        var marker = _yotdMarkers.FirstOrDefault(m => m.Index == YotdCopyMarkerBase + added.Id);
        if (marker != null) { _yotdViewport.FocusMobys([marker]); ShowYotdSelection(marker); }
        _yotdStatus.Text = $"Added a copy of {row.Name} beside it: drag it where you want it.";
    }

    /// <summary>Beside a place, on the ground.</summary>
    private Vector3f YotdBeside(Vector3f at)
    {
        var place = new Vector3f(at.X + 64, at.Y + 64, at.Z);
        if (_yotdViewport.Geometry is { } geometry &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, at.X, at.Y, at.Z, out float g0) &&
            TerrainSnapper.TryFindZAt(geometry.Polygons, place.X, place.Y, at.Z, out float g1))
            place = place with { Z = at.Z + (g1 - g0) };
        return place;
    }

    internal void SetYotdGemValue(YotdObjectRow row, int value)
    {
        if (row.Gems == value || row.Removed) return;
        RememberYotdUndo();
        var edits = EditCurrentYotdArea();
        if (row.ForeignId is int f) edits.SetForeignGemValue(f, value);
        else if (row.AddedId is int id) edits.SetAddedGemValue(id, value);
        else if (value == _yotdShown?.Objects.FirstOrDefault(o => o.Index == row.Index)?.Gems) edits.Change(row.Index).GemValue = null;
        else edits.SetGemValue(row.Index, value);
        _yotdRows[_yotdRows.IndexOf(row)] = row with { Gems = value };
        YotdChanged();
        RefreshYotdPanels();
        ShowYotdSelection(_yotdMarkers.FirstOrDefault(m => m.Index == row.Index));
        _yotdStatus.Text = $"{row.Name} now gives {value}.";
    }

    /// <summary>The Selected box's actions for an object.</summary>
    private void AddYotdSelectionActions(YotdObjectRow row)
    {
        if (_yotdSelectedLines == null || _yotdSource == null) return;
        var actions = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
        if (row.Index == YotdStartMarker)
        {
            _yotdSelectedLines.Children.Add(Spyro2Line("Where Spyro begins the level when he comes in from his homeworld or a new game. Drag it, or turn it with its arrow.", true));
            if (CurrentYotdEdits()?.Start != null) actions.Children.Add(Action("Put Back", "YotdPutBack", () => PutBackYotdObject(row)));
        }
        else if (row.TaskEgg)
            _yotdSelectedLines.Children.Add(Spyro2Line(YotdTaskEggWords, true));
        else if (OnYotdThiefChase(row))
            _yotdSelectedLines.Children.Add(Spyro2Line(YotdThiefChaseWords, true));
        else if (row.Task is { } asked)
        {
            _yotdSelectedLines.Children.Add(Spyro2Line(YotdTaskNote(asked), true));
            actions.Children.Add(Action("Take Away", "YotdRemove", () => RemoveYotdObject(row)));
            _yotdSelectedLines.Children.Add(Spyro2Line("Drag to move (it keeps its height above the ground), turn with its arrow, Delete removes, ⌘Z undoes.", true));
        }
        else if (row.Removed)
        {
            _yotdSelectedLines.Children.Add(Spyro2Line("Removed: it is not in the game Create BIN makes.", true));
            actions.Children.Add(Action("Put Back", "YotdPutBack", () => PutBackYotdObject(row)));
        }
        else
        {
            if (row.Kind is "gem" or "container")
            {
                var values = YotdEdits.GemValues;
                var pick = new ComboBox { Name = "YotdGemValue", MinWidth = 120, ItemsSource = values.Select(v => v.ToString()).ToArray(), SelectedIndex = Array.IndexOf(values, row.Gems) };
                pick.SelectionChanged += (_, _) => { if (pick.SelectedIndex >= 0 && values[pick.SelectedIndex] != row.Gems) SetYotdGemValue(row, values[pick.SelectedIndex]); };
                _yotdSelectedLines.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8,
                    Children = { new TextBlock { Text = row.Kind == "gem" ? "Worth" : "Gives", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 }, pick }
                });
            }
            AddYotdForeignLine(row);
            actions.Children.Add(Action("Add a Copy", "YotdAddCopy", () => CopyYotdObject(row)));
            actions.Children.Add(Action(row.AddedId != null || row.ForeignId != null ? "Take Away" : "Remove", "YotdRemove", () => RemoveYotdObject(row)));
            if (row.AddedId == null && row.ForeignId == null && CurrentYotdEdits()?.Find(row.Index) != null) actions.Children.Add(Action("Put Back", "YotdPutBack", () => PutBackYotdObject(row)));
            _yotdSelectedLines.Children.Add(Spyro2Line("Drag to move (it keeps its height above the ground), turn with its arrow, Delete removes, ⌘C ⌘V copies, ⌘Z undoes.", true));
        }
        if (actions.Children.Count > 0) _yotdSelectedLines.Children.Add(ShellActionGrid(actions));

        static Button Action(string text, string name, Action run)
        {
            var b = NewButton(text, run); b.Name = name;
            StyleModernSecondaryButton(b, text is "Remove" or "Take Away" ? ModernRed : null);
            return b;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Add Object: kinds from this area, the level's other areas and other levels.

    /// <summary>Copies the first object of a kind placed in an area (this one or elsewhere) into the open area, beside the
    /// selected object or Spyro's start.</summary>
    internal void AddYotdObjectFrom(int level, int area, int cls)
    {
        if (_yotdSource == null || _yotdArea is not { } here || _yotdShown == null) return;
        IReadOnlyList<YotdAddChoice> choices;
        try { choices = _yotdSource.AddChoices(here, level, area); }
        catch (Exception e) when (e is IOException or InvalidDataException) { _ = ShowYotdNoticeAsync("That can't go in", e.Message); return; }
        if (choices.FirstOrDefault(c => c.Class == cls) is not { } kind) { _yotdStatus.Text = "That area has no such object."; return; }
        if (kind.Refusal is { } why) { _ = ShowYotdNoticeAsync("That can't go in", why); return; }
        var near = YotdRow(_yotdViewport.SelectedMoby) ?? _yotdRows.FirstOrDefault(r => r.Index == YotdStartMarker) ?? _yotdRows.FirstOrDefault();
        var place = YotdBeside(near?.Position ?? _yotdShown.Start);
        if (level == here.Level && area == here.Area && _yotdShown.Objects.FirstOrDefault(o => o.Index == kind.FirstObject) is { } same)
        {
            CopyYotdObject(same, place);
            return;
        }
        RememberYotdUndo();
        var added = EditCurrentYotdArea().Add(kind.FirstObject, place, 0, null, level, area);
        GroundYotd(new YearOfTheDragonArea(YearOfTheDragonLevels.All[here.Level], here.Area), id => id == $"added:{added.Id}");
        RebuildYotdRows();
        if (!YotdChangeFits()) return;
        YotdChanged();
        RefreshYotdPanels();
        if (_yotdMarkers.FirstOrDefault(m => m.Index == YotdCopyMarkerBase + added.Id) is { } marker) { _yotdViewport.FocusMobys([marker]); ShowYotdSelection(marker); }
        string from = level == here.Level ? (area == 0 ? $"{here.LevelName}'s main area" : $"{here.LevelName}'s sub-area {area}") : YearOfTheDragonLevels.All[level].Name;
        _yotdStatus.Text = $"Added a {kind.Name} from {from}: drag it where you want it.";
    }

    internal async Task ShowYotdAddObjectAsync()
    {
        if (_yotdSource == null || _yotdArea is not { } here) { _yotdStatus.Text = "Open a level of your Year of the Dragon disc first."; return; }
        NoteYotdForeignDiscs();
        if (YotdForeignChoiceForTesting?.Invoke() is { } foreignKey) { AddYotdForeign(foreignKey); return; }
        if (YotdAddObjectChoiceForTesting != null)
        {
            if (YotdAddObjectChoiceForTesting() is { } choice) AddYotdObjectFrom(choice.Level, choice.Area, choice.Class);
            return;
        }
        var areas = _yotdSource.Areas.ToList();
        var areaPick = new ComboBox
        {
            Name = "YotdAddObjectArea", HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = YotdForeignLists.Select(f => f.Label).Append(YotdObjectivesListLabel).Append(YotdPowersListLabel).Concat(areas.Select(a => a.FullName)).ToArray(),
            SelectedIndex = YotdForeignLists.Length + 2 + Math.Max(0, areas.FindIndex(a => a.Key == here.Key)),
        };
        // The other games' lists, then the collectibles (Spyro the Dragon's dragons, Spyro 2's orbs), the power-ups, then the areas.
        int lists = YotdForeignLists.Length + 2;
        IReadOnlyList<YotdForeignChoice> foreignShown = [];
        IReadOnlyList<YotdPowerChoice> powersShown = [];
        YotdPowerChoice? chosenPower = null;
        var list = new ListBox { Name = "YotdAddObjectList", Height = 320 };
        var note = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) };
        var add = NewButton("Add"); add.Name = "YotdAddObjectConfirm"; StyleModernPrimaryButton(add, ModernBlue, 100);
        var cancel = NewButton("Cancel");
        IReadOnlyList<YotdAddChoice> shown = [];
        async Task Fill()
        {
            list.Tag = new object();
            if (areaPick.SelectedIndex is >= 0 and var pickedList && pickedList < lists)
            {
                shown = []; foreignShown = []; powersShown = [];
                if (pickedList == YotdForeignLists.Length + 1) FillYotdPowersList(list, note, here, c => powersShown = c);
                else if (pickedList == YotdForeignLists.Length) FillYotdObjectivesList(list, note, here, c => foreignShown = c);
                else FillYotdForeignList(list, note, here, YotdForeignLists[pickedList].Game, c => foreignShown = c);
                return;
            }
            var from = areas[Math.Max(0, areaPick.SelectedIndex - lists)];
            note.Text = $"Reading {from.FullName}'s objects…"; list.ItemsSource = null; shown = [];
            int at = areaPick.SelectedIndex;
            try { shown = await Task.Run(() => _yotdSource.AddChoices(here, from.Level, from.Area)); }
            catch (Exception e) when (e is IOException or InvalidDataException) { note.Text = e.Message; return; }
            if (areaPick.SelectedIndex != at) return;
            shown = [.. shown.OrderBy(c => c.Refusal != null).ThenBy(c => c.Kind).ThenBy(c => c.Name)];
            list.ItemsSource = shown.Select(c => $"{c.Name}  ({c.Kind}, {c.Placed} there){(c.Refusal != null ? "  — can't come in" : "")}").ToList();
            note.Text = from.Key == here.Key ? "Objects of this area are added as copies."
                : "A copy of the first one there comes in. Kinds this area can't draw, or this level's code can't run, can't come in: choose one to see why.";
        }
        areaPick.SelectionChanged += (_, _) => Fill().Forget("listing what Add Object can bring");
        list.SelectionChanged += (_, _) =>
        {
            if (areaPick.SelectedIndex == lists - 1)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= powersShown.Count) return;
                var p = powersShown[list.SelectedIndex];
                note.Text = p.Refusal ?? (p.Shrine ? Spyro.Editor.Core.Powers.YotdPowers.Shrine.Description : Spyro.Editor.Core.Powers.YotdPowers.Gate.Description);
                add.IsEnabled = p.Refusal == null;
                return;
            }
            if (areaPick.SelectedIndex < lists)
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= foreignShown.Count) return;
                var f = foreignShown[list.SelectedIndex];
                note.Text = f.Refusal ?? f.Kind.Description;
                add.IsEnabled = f.Refusal == null;
                return;
            }
            if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
            var c = shown[list.SelectedIndex];
            note.Text = c.Refusal ?? $"{c.Name}: a copy of object {c.FirstObject} of that area.";
            add.IsEnabled = c.Refusal == null;
        };
        var content = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = $"Add an object to {here.FullName}", FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Children.Add(areaPick); content.Children.Add(list); content.Children.Add(note);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, add } });
        var dialog = new Window { Name = "YotdAddObjectDialog", Title = "Year of the Dragon: Add Object", Width = 560, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        (int Level, int Area, int Class)? chosen = null;
        string? chosenForeign = null;
        add.Click += (_, _) =>
        {
            if (areaPick.SelectedIndex == lists - 1)
            {
                if (list.SelectedIndex >= 0 && list.SelectedIndex < powersShown.Count) chosenPower = powersShown[list.SelectedIndex];
            }
            else if (areaPick.SelectedIndex >= 0 && areaPick.SelectedIndex < lists)
            {
                if (list.SelectedIndex >= 0 && list.SelectedIndex < foreignShown.Count) chosenForeign = foreignShown[list.SelectedIndex].Kind.Key;
            }
            else if (list.SelectedIndex >= 0 && list.SelectedIndex < shown.Count && areaPick.SelectedIndex >= lists)
                chosen = (areas[areaPick.SelectedIndex - lists].Level, areas[areaPick.SelectedIndex - lists].Area, shown[list.SelectedIndex].Class);
            dialog.Close();
        };
        cancel.Click += (_, _) => dialog.Close();
        Fill().Forget("listing what Add Object can bring");
        await dialog.ShowDialog(this);
        if (chosenPower is { } power) await AddYotdPowerAsync(power);
        else if (chosenForeign is { } key) AddYotdForeign(key);
        else if (chosen is { } pick) AddYotdObjectFrom(pick.Level, pick.Area, pick.Class);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Create BIN for Year of the Dragon.

    internal async Task CreateYotdBinAsync()
    {
        if (_yotdRandomGameBusy) { _yotdStatus.Text = "Wait for Random Game to finish before creating a BIN."; return; }
        if (_yotdSource == null || _yotdBuilding || !SaveYotdEdits()) return;
        // Objects half in the ground, floating, or straddling a slope or an edge: said in plain words, with Fix It.
        if (!await CheckYotdGroundingBeforeCreateAsync()) return;
        var source = _yotdSource;
        _yotdBuilding = true; RefreshYotdActions();
        _yotdStatus.Text = "Checking your Year of the Dragon changes…";
        EditorDiagnostics.RecordAction("Year of the Dragon: Create BIN", $"{_yotdEdits.Areas.Count(a => !a.IsEmpty)} areas changed");
        try
        {
            var edits = YotdEdits.FromJson(_yotdEdits.ToJson());
            edits.Discs = YotdOtherDiscs(); // songs of the other games are copied from their discs
            // Levels left out of the game (☰ › Left Out of the Game…) are made as the game has them.
            int leftOut = WithoutYotdLeftOut(edits);
            if (source.Disc != null && YotdRandomGameRecord.Read(_workspace.RootPath) is { } randomGame)
            {
                var verdict = YearOfTheDragonRandomGameLogic.Check(edits, randomGame.Seed);
                if (!verdict.Finishable)
                {
                    SetYotdCheck([verdict.Refusal]);
                    _yotdStatus.Text = "Create BIN stopped. " + verdict.Refusal;
                    await ShowYotdNoticeAsync("This random game can't be finished", verdict.Refusal);
                    return;
                }
            }
            var problems = await Task.Run(() => source.Check(edits));
            SetYotdCheck(problems);
            if (problems.Count > 0)
            {
                EditorDiagnostics.RecordWarning("Year of the Dragon: Create BIN stopped", string.Join(" ", problems.Take(8)));
                _yotdStatus.Text = "Create BIN stopped: " + problems[0] + (problems.Count > 1 ? $" (and {problems.Count - 1} more)" : "");
                // Whose own changes stop it: offered to be left out (as Spyro the Dragon's Fix It leaves out what stops it).
                var blame = await Task.Run(() => YotdBlame(edits));
                _yotdBuilding = false; RefreshYotdActions();
                string text = string.Join("\n\n", problems.Take(8)) + (problems.Count > 8 ? $"\n\n…and {problems.Count - 8} more." : "");
                if (blame.Count > 0)
                    text += $"\n\nOr leave {LeaveOutWords(blame)} out of this game: Create BIN then makes {(blame.Count == 1 ? "it" : "them")} as the game has {(blame.Count == 1 ? "it" : "them")}. Your changes stay in your project; ☰ › Left Out of the Game… puts them back in.";
                int pressed = await ShowYotdNoticeAsync("Create BIN needs a few changes first", text, blame.Count > 0 ? ["OK", "Leave Out and Create BIN"] : ["OK"]);
                if (blame.Count > 0 && (LeaveOutAnswerForTesting is { } answer ? answer(LeaveOutWords(blame)) : pressed == 1))
                {
                    LeaveOtherGameLevelsOut(YotdFolder, blame);
                    await CreateYotdBinAsync();
                }
                return;
            }
            _yotdStatus.Text = "Making your Year of the Dragon game…";
            string output = Path.Combine(YotdOutputFolderForTesting ?? EnsureUserOutputDirectory(), "Spyro - Year of the Dragon - Edited.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            var (cue, told) = await source.MakeAsync(edits, output, CancellationToken.None);
            string where = "";
            if (YotdOutputFolderForTesting == null) (cue, where) = await PutCreatedGameAwayAsync(cue);
            _yotdLastCue = cue;
            int areas = edits.Areas.Count(a => !a.IsEmpty), looks = edits.Looks.Count(l => !l.IsEmpty);
            string what = string.Join(" and ", new[] { areas > 0 ? $"your changes to {areas} area{(areas == 1 ? "" : "s")}" : null, looks > 0 ? $"{looks} level{(looks == 1 ? "'s" : "s'")} music or sky" : null }.OfType<string>());
            _yotdStatus.Text = (areas == 0 && looks == 0
                ? $"Made {Path.GetFileName(cue)}: no changes yet, so it is the game as it is. Open the CUE file in your emulator."
                : $"Made {Path.GetFileName(cue)} with {what}. Open the CUE file in your emulator.") +
                (leftOut > 0 ? $" {leftOut} level{(leftOut == 1 ? " is" : "s are")} left out as the game has {(leftOut == 1 ? "it" : "them")} (☰ › Left Out of the Game…)." : "") + string.Concat(told.Select(t => $" {t}.")) + where;
            if (YotdOutputFolderForTesting == null) RevealCreatedGame(cue);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            EditorDiagnostics.RecordException("creating the Year of the Dragon game", e);
            _yotdStatus.Text = "Create BIN stopped: " + e.Message;
        }
        finally { _yotdBuilding = false; RefreshYotdActions(); }
    }

    private Button MakeYotdShowGameButton()
    {
        var b = _yotdShowGameButton = NewButton("Show Game File", ShowYotdGame);
        b.Name = "YotdShowGameButton"; b.IsVisible = false;
        return b;
    }

    private void ShowYotdGame() => _yotdStatus.Text = ShowCreatedGame(_yotdLastCue, "Spyro - Year of the Dragon - Edited.cue");
}
