using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.App.Views;

/// <summary>Trees and boulders of a random level, whole: their tiles share a group (<see cref="Core.Editing.AuthoredSurface.Group"/>),
/// so clicking any tile of one offers, in the Selected box, to select, move or remove the whole tree or rock.</summary>
public sealed partial class MainWindow
{
    private StackPanel? _selectedPiecePanel;
    private TextBlock? _selectedPieceText;
    private Button? _selectedPieceSelect, _selectedPieceMove, _selectedPieceRemove;
    /// <summary>The tree or rock waiting for its new place (the next click in the view).</summary>
    private string? _movingPiece;

    /// <summary>The tree or rock the selected tile belongs to, in a level you built (null: none).</summary>
    internal string? SelectedSceneryPiece() =>
        _freshSceneDocument is { } doc && _selectedMoby == null && _selectedTerrain is { IsTerrainRemoved: false } face && face.SectorIndex >= 0 && face.SectorIndex < doc.Surfaces.Count
            ? doc.Surfaces[face.SectorIndex].Group : null;

    /// <summary>The view's tiles of a tree or rock (not removed ones).</summary>
    internal List<int> SceneryPieceTiles(string piece)
    {
        if (_freshSceneDocument is not { } doc || _currentGeometry is not { } geometry) return [];
        return [.. Enumerable.Range(0, geometry.Polygons.Count).Where(i =>
        {
            var p = geometry.Polygons[i];
            return !p.IsTerrainRemoved && p.SectorIndex >= 0 && p.SectorIndex < doc.Surfaces.Count && doc.Surfaces[p.SectorIndex].Group == piece;
        })];
    }

    /// <summary>What a piece is called, from its group's name ("tree 3" → Tree, "dead tree 1" → Dead Tree, "crystal 5" →
    /// Crystal).</summary>
    private static string PieceWord(string piece)
    {
        var words = piece.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !w.All(char.IsDigit)).ToArray();
        return words.Length == 0 ? "Tree" : string.Join(' ', words.Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }

    private Control BuildSelectedPiecePanel()
    {
        _selectedPieceText = TerrainNote();
        _selectedPieceSelect = NewButton("Select Whole Tree", () => { if (SelectedSceneryPiece() is { } p) SelectSceneryPiece(p); });
        _selectedPieceMove = NewButton("Move Tree…", () => { if (SelectedSceneryPiece() is { } p) BeginMoveSceneryPiece(p); });
        _selectedPieceRemove = NewButton("Remove Tree", () => { if (SelectedSceneryPiece() is { } p) RemoveSceneryPiece(p); });
        _selectedPieceSelect.Name = "SelectedPieceSelect"; _selectedPieceMove.Name = "SelectedPieceMove"; _selectedPieceRemove.Name = "SelectedPieceRemove";
        foreach (var b in new[] { _selectedPieceSelect, _selectedPieceMove, _selectedPieceRemove }) StyleModernSecondaryButton(b);
        _selectedPiecePanel = new StackPanel
        {
            Name = "SelectedPiece", Spacing = 6, IsVisible = false,
            Children = { _selectedPieceText, new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6, Children = { _selectedPieceSelect, _selectedPieceMove, _selectedPieceRemove } } }
        };
        return _selectedPiecePanel;
    }

    private void RefreshSelectedPiece()
    {
        if (_selectedPiecePanel == null || _selectedPieceText == null) return;
        string? piece = SelectedSceneryPiece();
        _selectedPiecePanel.IsVisible = piece != null;
        if (piece == null) return;
        string word = PieceWord(piece);
        _selectedPieceText.Text = $"This tile is part of {("aeiou".Contains(char.ToLowerInvariant(word[0])) ? "an" : "a")} {word.ToLowerInvariant()} ({SceneryPieceTiles(piece).Count} tiles). Move or remove it whole; Spyro bumps into it where it stands.";
        _selectedPieceSelect!.Content = $"Select Whole {word}";
        _selectedPieceMove!.Content = $"Move {word}…";
        _selectedPieceRemove!.Content = $"Remove {word}";
    }

    internal void SelectSceneryPiece(string piece)
    {
        var tiles = SceneryPieceTiles(piece);
        _viewport.SetTerrainMultiSelection(tiles);
        _statusText.Text = $"The whole {PieceWord(piece).ToLowerInvariant()} is selected ({tiles.Count} tiles).";
    }

    internal void RemoveSceneryPiece(string piece)
    {
        var tiles = SceneryPieceTiles(piece);
        if (tiles.Count == 0 || _currentGeometry is not { } geometry) return;
        ClearTerrainBrushUndoHistory();
        foreach (int i in tiles) geometry.Polygons[i].StageTerrainRemoval();
        // Left selected, so Undo Terrain brings it all back.
        _viewport.SetTerrainMultiSelection(tiles);
        _viewport.NotifyTerrainPresentationDataChanged();
        RefreshCurrentLevelDetails();
        RefreshActionAvailability();
        RefreshSelectedBox();
        _statusText.Text = $"Removed the {PieceWord(piece).ToLowerInvariant()} ({tiles.Count} tiles). Undo Terrain brings it back while it stays selected; Save Level records it.";
    }

    private void BeginMoveSceneryPiece(string piece)
    {
        _movingPiece = piece;
        _viewport.ObjectPlacementMode = true;
        _statusText.Text = $"Click where the {PieceWord(piece).ToLowerInvariant()} should stand (Esc to leave it where it is).";
    }

    /// <summary>The next click of the view placed the tree or rock waiting for a place.</summary>
    private bool PlaceMovingPiece(Avalonia.Point screenPoint)
    {
        if (_movingPiece is not { } piece) return false;
        _movingPiece = null;
        _viewport.ObjectPlacementMode = false;
        if (!_viewport.TryGetObjectPlacementPosition(screenPoint, default, out var at, out int tile) || tile < 0)
        {
            _statusText.Text = $"Click on the ground to place the {PieceWord(piece).ToLowerInvariant()}.";
            return true;
        }
        MoveSceneryPiece(piece, at.X, at.Y);
        return true;
    }

    private void CancelMovingPiece()
    {
        if (_movingPiece == null) return;
        _movingPiece = null;
        _statusText.Text = "The tree stays where it was.";
    }

    /// <summary>Moves a tree or rock so that it stands at (x, y): every tile of it by the same step, seated on the ground
    /// there as it stood on the ground before (the ground under its middle, other tiles than its own).</summary>
    internal bool MoveSceneryPiece(string piece, float x, float y)
    {
        var tiles = SceneryPieceTiles(piece);
        if (tiles.Count == 0 || _currentGeometry is not { } geometry) return false;
        var mine = tiles.Select(i => geometry.Polygons[i]).ToList();
        var others = geometry.Polygons.Where(p => !p.IsTerrainRemoved && !mine.Contains(p)).ToList();
        float cx = mine.SelectMany(p => p.Points).Average(q => q.X), cy = mine.SelectMany(p => p.Points).Average(q => q.Y);
        float foot = mine.SelectMany(p => p.ZValues).Min();
        string word = PieceWord(piece).ToLowerInvariant();
        if (!TerrainSnapper.TryFindZAt(others, cx, cy, foot + 40, out float before)) before = foot;
        if (!TerrainSnapper.TryFindZAt(others, x, y, before + 400, out float after))
        {
            _statusText.Text = $"There is no ground there for the {word}.";
            return false;
        }
        // Whole units: the game's grid takes nothing finer (Create BIN refuses a fractional corner).
        float dx = MathF.Round(x - cx), dy = MathF.Round(y - cy), dz = MathF.Round(after - before);
        ClearTerrainBrushUndoHistory();
        foreach (var p in mine)
        {
            p.ApplyTerrainPointPositions([.. p.Points.Select(q => new Vector2f(q.X + dx, q.Y + dy))]);
            p.ApplyTerrainZValues([.. p.ZValues.Select(z => z + dz)]);
        }
        _viewport.NotifyTerrainPresentationDataChanged();
        RefreshCurrentLevelDetails();
        RefreshSelectedBox();
        _statusText.Text = $"Moved the {word} ({tiles.Count} tiles). Move it again to change your mind; Save Level records it.";
        return true;
    }
}
