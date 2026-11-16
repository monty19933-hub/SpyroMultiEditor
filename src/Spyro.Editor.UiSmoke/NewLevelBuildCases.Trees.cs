using Avalonia.Controls;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Scene;

internal static partial class NewLevelBuildCases
{
    /// <summary>random-trees: a random level (as random-level makes it, RANDOM_* as there), then a tile of its first tree
    /// clicked: the Selected box offers the whole tree; Select Whole Tree selects every tile of it; Move Tree puts it 160
    /// units over, seated on the ground; Remove Tree takes the second tree out. Saved and read back: the first tree moved
    /// with its group, the second gone, every other face kept as made (close-up cutting, distant colours, groups).</summary>
    private static void RandomTreesStep(MainWindow window, string outDir)
    {
        RandomLevelStep(window, outDir);
        var geometry = Get<GeometryCandidate>(window, "_currentGeometry");
        var doc = window.FreshSceneForTesting ?? throw new InvalidOperationException("No built level is open.");
        var trees = doc.Surfaces.Where(s => s.Group?.StartsWith("tree ", StringComparison.Ordinal) == true).Select(s => s.Group!).Distinct().ToList();
        if (trees.Count < 2) throw new InvalidOperationException($"The random level has {trees.Count} trees; this step needs two (choose another RANDOM_SEED or RANDOM_LOOK).");
        string first = trees[0], second = trees[1];
        int tile = Enumerable.Range(0, geometry.Polygons.Count).First(i => geometry.Polygons[i].SectorIndex >= 0 && doc.Surfaces[geometry.Polygons[i].SectorIndex].Group == first);
        Invoke(window, "ShowSelection", ViewportSelectionChangedEventArgs.ForTerrain(tile, geometry.Polygons[tile])); Pump(5);
        Invoke(window, "RefreshSelectedBox"); Pump(3);   // what the view's selection event does after a click
        if (window.SelectedSceneryPiece() != first) throw new InvalidOperationException("Clicking a tile of a tree does not find its tree.");
        var panel = Find<StackPanel>(window, "SelectedPiece");
        var move = Find<Button>(window, "SelectedPieceMove");
        if (!panel.IsVisible || move.Content as string != "Move Tree…") throw new InvalidOperationException("The Selected box does not offer the tree.");
        var tiles = window.SceneryPieceTiles(first);
        window.SelectSceneryPiece(first); Pump(3);
        var view = Get<EditorViewport>(window, "_viewport");
        if (view.MultiSelectedTerrainIndexes.Count != tiles.Count) throw new InvalidOperationException($"Select Whole Tree selected {view.MultiSelectedTerrainIndexes.Count} of its {tiles.Count} tiles.");
        Console.WriteLine($"{first}: {tiles.Count} tiles selected; Selected box: {Get<TextBlock>(window, "_selectedPieceText").Text}");
        var before = tiles.Select(i => geometry.Polygons[i]).SelectMany(p => p.Points).Select(q => (q.X, q.Y)).ToList();
        float cx = (float)before.Average(q => q.X), cy = (float)before.Average(q => q.Y);
        // A click between whole units (as the mouse gives): the tree still lands on the grid.
        if (!window.MoveSceneryPiece(first, cx + 160.4f, cy + 0.3f)) throw new InvalidOperationException("Move Tree refused: " + Status(window));
        var after = tiles.Select(i => geometry.Polygons[i]).SelectMany(p => p.Points).Select(q => (q.X, q.Y)).ToList();
        if (before.Zip(after).Any(p => Math.Abs(p.Second.X - p.First.X - 160) > 0.5 || Math.Abs(p.Second.Y - p.First.Y) > 0.5)) throw new InvalidOperationException("Move Tree did not move every tile by the same step.");
        Console.WriteLine("moved: " + Status(window));
        int secondTiles = window.SceneryPieceTiles(second).Count;
        window.RemoveSceneryPiece(second); Pump(3);
        Console.WriteLine("removed: " + Status(window));
        var save = (Task<bool>)Invoke(window, "SaveFreshSceneAsync")!;
        Wait(() => save.IsCompleted, "Save Level", 120);
        if (!save.Result) throw new InvalidOperationException("Save Level failed: " + Status(window));
        var saved = SceneDocument.Read(SceneDocumentStore.PathForTarget(Workspace(window).RootPath, doc.TargetKey));
        var movedFaces = saved.Surfaces.Where(s => s.Group == first).ToList();
        if (movedFaces.Count != tiles.Count || Math.Abs(movedFaces.SelectMany(s => s.Vertices).Average(v => v.X) - (cx + 160)) > 1)
            throw new InvalidOperationException($"The saved level does not hold the moved tree ({movedFaces.Count} of {tiles.Count} tiles).");
        if (movedFaces.SelectMany(s => s.Vertices).Any(v => v.X != MathF.Round(v.X) || v.Y != MathF.Round(v.Y) || v.Z != MathF.Round(v.Z)))
            throw new InvalidOperationException("The moved tree has corners off the game's whole-unit grid (Create BIN would refuse them).");
        if (saved.Surfaces.Any(s => s.Group == second) || saved.Surfaces.Count != doc.Surfaces.Count - secondTiles)
            throw new InvalidOperationException("The saved level still holds the removed tree.");
        var kept = doc.Surfaces.Where(s => s.Group != first && s.Group != second).ToDictionary(s => s.Id);
        var differ = saved.Surfaces.Where(s => kept.TryGetValue(s.Id, out var o) && (o.CloseDetail != s.CloseDetail || o.Group != s.Group || !(o.DistantColors ?? []).SequenceEqual(s.DistantColors ?? []))).ToList();
        if (differ.Count > 0) throw new InvalidOperationException($"Saving changed {differ.Count} untouched faces' settings.");
        Console.WriteLine($"saved: {saved.Surfaces.Count} faces, {first} moved ({movedFaces.Count} tiles), {second} removed ({secondTiles} tiles), close detail {saved.Surfaces.Count(s => s.CloseDetail)}, distant colours {saved.Surfaces.Count(s => s.DistantColors != null)}");
        Console.WriteLine("NEW_LEVEL_RANDOM_TREES_OK");
    }
}
