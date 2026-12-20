using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Objects stand on the floor the way the three games stand theirs, on every tab (<see cref="ObjectGrounding"/>):
/// Random Level, Random Game and Random objects stand what they placed when they finish; Add Object stands the new
/// object; a drag keeps an object that stood on the floor at its resting height; Create BIN checks every object the
/// project placed or moved and, when some are half in the ground, floating or straddling a slope or an edge, says so in
/// plain words with Fix It (stand them right) or Make It As It Is.</summary>
public sealed partial class MainWindow
{
    /// <summary>Tests: answers the Create BIN notice (its text and buttons → the index pressed: 0 Fix It, 1 make it as it
    /// is, 2 or -1 cancel). Every notice's text is listed in <see cref="GroundingNoticesForTesting"/>.</summary>
    internal static Func<string, IReadOnlyList<string>, int>? GroundingAnswerForTesting;
    internal static List<string> GroundingNoticesForTesting { get; } = [];
    /// <summary>Lab only (the showcase film): the notice is shown even when the editor runs headless.</summary>
    internal static bool GroundingWindowEvenHeadlessForTesting { get; set; }

    /// <summary>Set while Random objects places a whole arrangement: the objects are stood together at its end (each one
    /// kept clear of the others), not one by one as they are added.</summary>
    private bool _groundingDeferred;

    /// <summary>Tests: what the last Random objects' grounding did (null: none ran).</summary>
    internal GroundingReport? LastRandomObjectsGrounding { get; private set; }
    /// <summary>Tests: what the last Spyro 2 Random objects' and Year of the Dragon ground's grounding did.</summary>
    internal GroundingReport? LastSpyro2Grounding { get; private set; }
    internal GroundingReport? LastYotdGrounding { get; private set; }

    private static readonly string[] GroundingButtons = ["Fix It", "Make It As It Is", "Cancel"];
    private const float LinkedGroundingDistance = 384;

    /// <summary>The Create BIN notice: 0 Fix It, 1 make it as it is, anything else cancel.</summary>
    private async Task<int> AskGroundingAsync(string text)
    {
        GroundingNoticesForTesting.Add(text);
        EditorDiagnostics.RecordAction("Create BIN: objects not standing right", text);
        if (_quietCreate) return 0;
        if (GroundingAnswerForTesting is { } answer) return answer(text, GroundingButtons);
        // A window nobody sees (the editor's own tests run it headless): made as it is, as before.
        if (!GroundingWindowEvenHeadlessForTesting && PlatformImpl?.GetType().FullName?.Contains("Headless", StringComparison.Ordinal) == true) return 1;
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock { Text = "Some objects are not standing on the floor", FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock
        {
            Text = "Fix It stands each one as the games stand theirs: at its own height over the floor, moved a little onto flat floor where it straddles a slope or an edge. Make It As It Is leaves them where they are.",
            FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk),
        });
        var dialog = new Window
        {
            Name = "GroundingNotice", Title = "Create BIN", Width = 500, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content, ShowInTaskbar = false,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        int pressed = -1;
        for (int i = 0; i < GroundingButtons.Length; i++)
        {
            int index = i;
            var button = NewButton(GroundingButtons[i]);
            button.Name = "GroundingButton" + i;
            if (i == 0) StyleModernPrimaryButton(button, ModernBlue, 110);
            button.Click += (_, _) => { pressed = index; dialog.Close(); };
            row.Children.Add(button);
        }
        content.Children.Add(row);
        await dialog.ShowDialog(this);
        return pressed;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Spyro the Dragon.

    /// <summary>The open level's floor (its faces as shown; a level you built knows which are water, lava or ooze).</summary>
    private GroundFloor? Spyro1GroundFloor()
    {
        if (_currentGeometry == null || _currentGeometry.Polygons.Count == 0) return null;
        var scene = _freshSceneDocument;
        return GroundFloor.From(_currentGeometry.Polygons, p =>
        {
            if (p.SurfaceBehaviorEdit is { } b) return GroundFloor.SurfaceOf(new AuthoredSurfaceKind(b.SurfaceType, b.Param1, b.Param2));
            if (scene != null && p.SectorIndex >= 0 && p.SectorIndex < scene.Surfaces.Count)
                return scene.Surfaces[p.SectorIndex].NoCollision ? null : GroundFloor.SurfaceOf(scene.Surfaces[p.SectorIndex].Kind);
            return GroundSurface.Plain;
        });
    }

    /// <summary>The floor Spyro reaches in the open level you built, from its start (null: one of the game's own levels,
    /// whose reach the editor does not judge).</summary>
    private GroundReach? Spyro1Reach(bool requireReturn = false)
    {
        if (_freshSceneDocument == null || _currentGeometry == null) return null;
        try { return requireReturn ? GroundReach.ForRewards(CaptureFreshScene()) : GroundReach.From(CaptureFreshScene()); }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { return null; }
    }

    /// <summary>Stands <paramref name="anchors"/> (each with what is linked to it) on the open level's floor; returns
    /// the report (null: no floor).</summary>
    private GroundingReport? GroundSpyro1Mobys(IReadOnlyList<Moby> anchors, bool heightOnly = false, bool requireReturn = false)
    {
        if (!ObjectGrounding.Enabled) return null;
        var live = anchors.Where(m => !m.IsRemoved && _currentMobys.Contains(m)).Distinct().ToList();
        if (live.Count == 0 || Spyro1GroundFloor() is not { } floor) return null;
        // A group whose own object has no height of its own over the floor (a dragon stands on its pedestal) is stood by
        // the member that stands on the floor at its place (the pedestal); the group moves with it.
        Moby Stander(Moby m) => Spyro1Grounding.For(0, m).Free
            ? GetLinkedMoveMobys(m).FirstOrDefault(o => !ReferenceEquals(o, m) && !o.IsRemoved && !Spyro1Grounding.For(0, o).Free
                && MathF.Abs(o.Position.X - m.Position.X) + MathF.Abs(o.Position.Y - m.Position.Y) < 8) ?? m
            : m;
        var reach = Spyro1Reach(requireReturn);
        var standers = live.Select(Stander).ToList();
        var objects = standers.Select((m, i) => Spyro1Grounding.For(i, m)).ToList();
        var initial = ObjectGrounding.Check(floor, objects, reach);
        var linked = new HashSet<Moby>();
        foreach (var anchor in live)
        {
            if (linked.Contains(anchor)) continue;
            var group = GetLinkedMoveMobys(anchor).ToList();
            if (group.Count <= 1 || group.Any(linked.Contains)) continue;
            linked.UnionWith(group);
            var moves = LinkedFloorMoves(floor, reach, _currentMobys, group, heightOnly);
            foreach (var (member, at) in moves)
            {
                var delta = new Vector3f(at.X - member.Position.X, at.Y - member.Position.Y, at.Z - member.Position.Z);
                MoveMoby(member, delta.X, delta.Y, delta.Z);
                TranslateOwnedNativeMovement(member, delta);
            }
        }
        var singles = objects.Where(o => !linked.Contains(live[o.Key]))
            .Select(o => heightOnly ? o with { MaxShift = 0 } : o).ToList();
        var occupied = _currentMobys.Where(m => !m.IsRemoved && !m.IsEditorControl && (!live.Contains(m) || linked.Contains(m)))
            .Select(m => m.Position).ToList();
        var grid = _freshSceneDocument is { } scene && singles.Any(o => live[o.Key].UniversalPathNodes is { Count: > 1 })
            ? new LevelFill.FloorGrid(scene) : null;
        foreach (var o in singles)
        {
            var m = live[o.Key];
            var (result, route) = Spyro1Grounding.GroundPatrol(floor, grid, m, o, occupied, reach, heightOnly);
            if (result.Changed)
            {
                MoveLinkedMobyGroup(m, result.Position.X - o.Position.X, result.Position.Y - o.Position.Y,
                    result.Position.Z - o.Position.Z, snapToTerrain: false);
                if (route != null) m.UniversalPathNodes = route;
            }
            occupied.Add(standers[o.Key].Position);
        }
        var after = ObjectGrounding.Check(floor, standers.Select((m, i) => Spyro1Grounding.For(i, m)).ToList(), reach);
        var resultReport = new GroundingReport([.. initial.Objects.Select((o, i) =>
            new GroundedObject(o.Object, after.Objects[i].Position, o.Before, after.Objects[i].Before))]);
        if (resultReport.Changed > 0) _viewport.InvalidateVisual();
        return resultReport;
    }

    /// <summary>A drag of <paramref name="m"/> from <paramref name="from"/>: its height at its resting height over the floor
    /// where it now is, when it stood on the floor before (else it keeps its height over the ground).</summary>
    private void FollowSpyro1Floor(Moby m, Vector3f from)
    {
        if (!ObjectGrounding.Enabled) return;
        if (m.IsRemoved || Spyro1GroundFloor() is not { } floor) return;
        if (ObjectGrounding.Follow(floor, Spyro1Grounding.For(0, m), from, m.Position) is float z && Math.Abs(z - m.Position.Z) > 0.5f)
            MoveLinkedMobyGroup(m, 0, 0, z - m.Position.Z, snapToTerrain: false);
    }

    /// <summary>Before Create BIN: the open level's placed and moved objects and every level you built, checked. False:
    /// cancelled.</summary>
    private async Task<bool> CheckSpyro1GroundingBeforeCreateAsync()
    {
        if (!ObjectGrounding.Enabled) return true;
        List<string> lines = [];
        var open = _currentMobys.Where(m => !m.IsRemoved && (m.IsAdded || m.HasLoadedNativeEdit || _freshSceneDocument != null) && !m.IsEditorControl).ToList();
        GroundingReport? here = null;
        if (open.Count > 0 && Spyro1GroundFloor() is { } floor)
        {
            here = Spyro1Grounding.Ground(floor, open, check: true, reach: Spyro1Reach());
            if (here.Words() is { } words) lines.Add($"{_currentLevel?.DisplayName ?? "This level"}: {words}");
        }
        // The other levels you built (saved scenes), each on its own faces.
        List<(SceneDocument Scene, string Path, GroundingReport Report)> stored = [];
        string openPath = _freshSceneDocument != null ? FreshScenePath : "";
        try
        {
            foreach (var doc in SceneDocumentStore.ReadAll(_workspace.RootPath, _retailCatalog).Concat(SceneDocumentStore.ReadWorld(_workspace.RootPath, _retailCatalog)))
            {
                string path = SceneDocumentStore.PathForTarget(_workspace.RootPath, doc.TargetKey);
                if (path == openPath || doc.Objects.Count == 0) continue;
                var report = Spyro1Grounding.Ground(GroundFloor.From(doc), [.. doc.Objects.Select(o => o.Value).Where(m => !m.IsRemoved && !m.IsEditorControl)], check: true, reach: GroundReach.From(doc));
                if (report.Words() is { } words) { stored.Add((doc, path, report)); lines.Add($"{doc.Name}: {words}"); }
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
        if (lines.Count == 0) return true;
        int answer = await AskGroundingAsync(string.Join("\n", lines.Take(8)) + (lines.Count > 8 ? $"\n…and {lines.Count - 8} more levels." : ""));
        if (answer == 1) return true;
        if (answer != 0) { _statusText.Text = "Create BIN was cancelled: some objects are not standing on the floor."; return false; }
        int fixedCount = 0;
        if (here?.WrongBefore > 0) fixedCount += GroundSpyro1Mobys(open)?.Changed ?? 0;
        foreach (var (scene, path, _) in stored)
        {
            var mobys = scene.Objects.Select(o => o.Value).Where(m => !m.IsRemoved && !m.IsEditorControl).ToList();
            int changed = ApplyStoredSpyro1Grounding(mobys, GroundFloor.From(scene), new LevelFill.FloorGrid(scene), GroundReach.From(scene));
            if (changed == 0) continue;
            fixedCount += changed;
            try { await scene.SaveAsync(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _statusText.Text = $"{scene.Name} could not be saved: {e.Message}"; return false; }
        }
        _statusText.Text = $"Stood {fixedCount} object{(fixedCount == 1 ? "" : "s")} on the floor.";
        return true;
    }

    private static List<(Moby Member, Vector3f At)> LinkedFloorMoves(GroundFloor floor, GroundReach? reach,
        IReadOnlyList<Moby> level, IReadOnlyList<Moby> group, bool heightOnly)
    {
        var occupied = level.Where(m => !m.IsRemoved && !m.IsEditorControl && !group.Contains(m)).Select(m => m.Position);
        float distance = heightOnly || group.Any(m => m.UniversalPathNodes is { Count: > 0 }) ? 0 : LinkedGroundingDistance;
        var offset = Spyro1Grounding.FitLinked(floor, group, occupied, reach, distance);
        if (offset is not { } shift || shift == default) return [];
        return [.. group.Select(m => (m, Spyro1Grounding.LinkedPosition(m.Position, shift)))];
    }

    private int ApplyStoredSpyro1Grounding(IReadOnlyList<Moby> mobys, GroundFloor floor, LevelFill.FloorGrid grid, GroundReach? reach)
    {
        int changed = 0;
        var linked = new HashSet<Moby>();
        foreach (var m in mobys)
        {
            if (linked.Contains(m)) continue;
            var group = MobyLinkTraversal.GetLinkedMoveMobys(m, mobys).Concat(GetUniversalMoveGroupMembers(m, mobys)).Distinct().ToList();
            if (group.Count <= 1 || group.Any(linked.Contains)) continue;
            linked.UnionWith(group);
            foreach (var (member, at) in LinkedFloorMoves(floor, reach, mobys, group, heightOnly: false))
            {
                member.Position = at;
                changed++;
            }
        }
        for (int i = 0; i < mobys.Count; i++)
        {
            var m = mobys[i];
            if (linked.Contains(m)) continue;
            var others = mobys.Where(o => !ReferenceEquals(o, m)).Select(o => o.Position).ToList();
            var (result, route) = Spyro1Grounding.GroundPatrol(floor, grid, m, Spyro1Grounding.For(i, m), others, reach);
            if (!result.Changed) continue;
            m.Position = result.Position;
            if (route != null) m.UniversalPathNodes = route;
            changed++;
        }
        return changed;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Spyro 2.

    /// <summary>Stands a Spyro 2 level's placed objects (<paramref name="only"/>: just these, by
    /// <see cref="Spyro2Grounding"/>'s names); null when the level can't be read.</summary>
    private GroundingReport? GroundSpyro2(Spyro2Level level, Func<string, bool>? only = null)
    {
        if (!ObjectGrounding.Enabled) return null;
        if (_spyro2Source?.Disc is not { } disc) return null;
        var edits = _spyro2Edits.Levels.FirstOrDefault(l => l.Level == level.Index);
        if (edits == null) return null;
        try
        {
            var report = Spyro2Grounding.Ground(disc, level, edits, only: only);
            if (report.Changed > 0) { Spyro2Changed(); if (CurrentSpyro2Level()?.Index == level.Index) { RebuildSpyro2Rows(); RefreshSpyro2Panels(); } }
            return report;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { EditorDiagnostics.RecordAction("Spyro 2: objects not stood", e.Message); return null; }
    }

    /// <summary>The object of a Spyro 2 row to ground (its class as the row has it).</summary>
    private static GroundObject Spyro2GroundObject(Spyro2ObjectRow row, Spyro2Level level, Vector3f at) => row.Spyro1Id != null
        ? ObjectRest.Foreign(0, RestGame.Spyro1, row.Class, at, name: row.Name)
        : ObjectRest.Own(0, RestGame.Spyro2, row.Class, at, level.Name, name: row.Name);

    /// <summary>A drag's height for a Spyro 2 object that stood on the floor (null: keep its height over the ground).</summary>
    private float? FollowSpyro2Floor(Spyro2ObjectRow row, Vector3f from, Vector3f to)
    {
        if (CurrentSpyro2Level() is not { } level || _spyro2Viewport.Geometry is not { } geometry || row.Index == Spyro2StartMarker) return null;
        var floor = _spyro2DragFloor is { } cached && ReferenceEquals(cached.Geometry, geometry) ? cached.Floor : (_spyro2DragFloor = (geometry, GroundFloor.From(geometry.Polygons))).Value.Floor;
        return ObjectGrounding.Follow(floor, Spyro2GroundObject(row, level, from), from, to);
    }
    private (GeometryCandidate Geometry, GroundFloor Floor)? _spyro2DragFloor;

    /// <summary>Before Spyro 2's Create BIN: every changed level's placed objects checked. False: cancelled.</summary>
    private async Task<bool> CheckSpyro2GroundingBeforeCreateAsync()
    {
        if (!ObjectGrounding.Enabled) return true;
        if (_spyro2Source?.Disc is not { } disc) return true;
        List<(Spyro2Level Level, GroundingReport Report)> wrong = [];
        await Task.Run(() =>
        {
            foreach (var edits in _spyro2Edits.Levels.Where(l => !l.IsEmpty && Spyro2LevelOf(l.Level) is not null).ToList())
            {
                var level = Spyro2LevelAt(edits.Level);
                try { if (Spyro2Grounding.Check(disc, level, edits) is { WrongBefore: > 0 } r) lock (wrong) wrong.Add((level, r)); }
                catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { }
            }
        });
        if (wrong.Count == 0) return true;
        var lines = wrong.OrderBy(w => w.Level.Index).Select(w => $"{w.Level.Name}: {w.Report.Words()}").ToList();
        int answer = await AskGroundingAsync(string.Join("\n", lines.Take(8)) + (lines.Count > 8 ? $"\n…and {lines.Count - 8} more levels." : ""));
        if (answer == 1) return true;
        if (answer != 0) { _spyro2Status.Text = "Create BIN was cancelled: some objects are not standing on the floor."; return false; }
        int stood = 0;
        foreach (var (level, _) in wrong) stood += GroundSpyro2(level)?.Changed ?? 0;
        SaveSpyro2Edits();
        _spyro2Status.Text = $"Stood {stood} object{(stood == 1 ? "" : "s")} on the floor.";
        return true;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Year of the Dragon.

    /// <summary>Stands a Year of the Dragon area's placed objects (<paramref name="only"/>: just these); null when the
    /// area can't be read.</summary>
    private GroundingReport? GroundYotd(YearOfTheDragonArea area, Func<string, bool>? only = null)
    {
        if (!ObjectGrounding.Enabled) return null;
        if (_yotdSource?.Disc is not { } disc) return null;
        var edits = _yotdEdits.Find(area.Level.Index, area.Number);
        if (edits == null) return null;
        try
        {
            var report = YotdGrounding.Ground(disc, area, edits, only: only);
            if (report.Changed > 0) { YotdChanged(); if (_yotdArea is { } open && open.Level == area.Level.Index && open.Area == area.Number) { RebuildYotdRows(); RefreshYotdPanels(); } }
            return report;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { EditorDiagnostics.RecordAction("Year of the Dragon: objects not stood", e.Message); return null; }
    }

    /// <summary>The object of a Year of the Dragon row to ground.</summary>
    private static GroundObject YotdGroundObject(YotdObjectRow row, string areaName, Vector3f at)
    {
        if (row.ForeignKind is { } key && YearOfTheDragonForeign.Find(key) is { } kind)
            return ObjectRest.Foreign(0, kind.Game == YotdForeignGame.SpyroTheDragon ? RestGame.Spyro1 : RestGame.Spyro2, kind.SourceClass, at, name: row.Name);
        return ObjectRest.Own(0, RestGame.Yotd, row.Class, at, areaName, name: row.Name);
    }

    /// <summary>A drag's height for a Year of the Dragon object that stood on the floor (null: keep its height over the ground).</summary>
    private float? FollowYotdFloor(YotdObjectRow row, Vector3f from, Vector3f to)
    {
        if (_yotdArea is not { } area || _yotdViewport.Geometry is not { } geometry || row.Index == YotdStartMarker) return null;
        var floor = _yotdDragFloor is { } cached && ReferenceEquals(cached.Geometry, geometry) ? cached.Floor : (_yotdDragFloor = (geometry, GroundFloor.From(geometry.Polygons))).Value.Floor;
        return ObjectGrounding.Follow(floor, YotdGroundObject(row, area.Name, from), from, to);
    }
    private (GeometryCandidate Geometry, GroundFloor Floor)? _yotdDragFloor;

    /// <summary>Before Year of the Dragon's Create BIN: every changed area's placed objects checked. False: cancelled.</summary>
    private async Task<bool> CheckYotdGroundingBeforeCreateAsync()
    {
        if (!ObjectGrounding.Enabled) return true;
        if (_yotdSource?.Disc is not { } disc) return true;
        List<(YearOfTheDragonArea Area, GroundingReport Report)> wrong = [];
        await Task.Run(() =>
        {
            foreach (var edits in _yotdEdits.Areas.Where(a => !a.IsEmpty && a.Level >= 0 && a.Level < YearOfTheDragonLevels.All.Count).ToList())
            {
                var area = new YearOfTheDragonArea(YearOfTheDragonLevels.All[edits.Level], edits.Area);
                try { if (YotdGrounding.Check(disc, area, edits) is { WrongBefore: > 0 } r) lock (wrong) wrong.Add((area, r)); }
                catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { }
            }
        });
        if (wrong.Count == 0) return true;
        var lines = wrong.OrderBy(w => w.Area.Level.Index).ThenBy(w => w.Area.Number).Select(w => $"{w.Area.Name}: {w.Report.Words()}").ToList();
        int answer = await AskGroundingAsync(string.Join("\n", lines.Take(8)) + (lines.Count > 8 ? $"\n…and {lines.Count - 8} more areas." : ""));
        if (answer == 1) return true;
        if (answer != 0) { _yotdStatus.Text = "Create BIN was cancelled: some objects are not standing on the floor."; return false; }
        int stood = 0;
        foreach (var (area, _) in wrong) stood += GroundYotd(area)?.Changed ?? 0;
        SaveYotdEdits();
        _yotdStatus.Text = $"Stood {stood} object{(stood == 1 ? "" : "s")} on the floor.";
        return true;
    }
}
