using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 tab's Ground: tiles and their corners dragged in the view (Shift-drag: height), brushes that raise,
/// lower, smooth and level the ground, painting with the level's own textures, and a tile's ground (the kinds the level
/// is made with). Changes are kept as <see cref="Spyro2TerrainEdits"/>; the view follows them at once.</summary>
public partial class MainWindow
{
    private Spyro2TerrainMap? _spyro2Map;
    /// <summary>Per scene surface (by index): its corners in the game's numbering (null: not a face of the map).</summary>
    private (int Sector, int Vertex)[]?[] _spyro2SurfaceCorners = [];
    private int? _spyro2PaintTexture;
    private TerrainPolygon? _spyro2Tile;
    private TabControl? _spyro2Tabs;

    internal Spyro2TerrainMap? Spyro2MapForTesting => _spyro2Map;

    /// <summary>Reads the open level's terrain map (off the screen thread) and shows its saved ground changes.</summary>
    private void LoadSpyro2Ground()
    {
        _spyro2Map = null; _spyro2SurfaceCorners = []; _spyro2Tile = null;
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level || _spyro2Shown is not { } shown) return;
        if (CurrentSpyro2Edits()?.NewGround != null) return;   // the release's map doesn't fit a new ground
        var scene = shown.Scene;
        Task.Run(() => Spyro2TerrainMap.Read(disc, level)).ContinueWith(t => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (t.IsFaulted || !ReferenceEquals(_spyro2Shown?.Scene, scene)) return;
            var map = t.Result;
            _spyro2Map = map;
            _spyro2SurfaceCorners = [.. scene.Surfaces.Select(s => map.Contains(s.Id) ? map.Corners(s.Id).ToArray() : null)];
            UpdateSpyro2GroundView(paints: true);
            RefreshSpyro2Panels();
        }), TaskScheduler.Default).Forget("reading the Spyro 2 level's ground");
    }

    private Spyro2TerrainEdits Spyro2Terrain() => EditCurrentSpyro2Level().Terrain ??= new Spyro2TerrainEdits();

    private string? Spyro2SurfaceId(TerrainPolygon polygon) =>
        _spyro2Shown is { } shown && polygon.SectorIndex >= 0 && polygon.SectorIndex < shown.Scene.Surfaces.Count ? shown.Scene.Surfaces[polygon.SectorIndex].Id : null;

    /// <summary>Every face where the edits put its corners (and, on opening, its painted texture).</summary>
    private void UpdateSpyro2GroundView(bool paints = false)
    {
        if (_spyro2Map is not { } map || _spyro2Viewport.Geometry is not { } geometry) return;
        var terrain = CurrentSpyro2Edits()?.Terrain;
        foreach (var polygon in geometry.Polygons)
        {
            if (polygon.SectorIndex < 0 || polygon.SectorIndex >= _spyro2SurfaceCorners.Length || _spyro2SurfaceCorners[polygon.SectorIndex] is not { } corners || corners.Length != polygon.Points.Count) continue;
            var at = corners.Select(c => terrain?.Moved(c.Sector, c.Vertex) ?? map.Position(c.Sector, c.Vertex)).ToArray();
            polygon.ApplyTerrainPointPositions([.. at.Select(p => new Vector2f(p.X, p.Y))]);
            polygon.ApplyTerrainZValues([.. at.Select(p => p.Z)]);
        }
        if (paints && terrain != null && _spyro2Shown?.Textures is { } pictures)
            foreach (var polygon in geometry.Polygons)
                if (Spyro2SurfaceId(polygon) is { } id && map.Contains(id) && terrain.Paints.FirstOrDefault(p => (p.Sector, p.Face) == map.Face(id)) is { } paint && pictures.TryGetValue(paint.Texture, out var path))
                    _spyro2Viewport.SetAuthoredTerrainTextureFile(polygon.RuntimeKey, path);
        _spyro2Viewport.InvalidateVisual();
    }

    private bool Spyro2GroundReady(out Spyro2TerrainMap map)
    {
        map = _spyro2Map!;
        if (_spyro2Map != null) return true;
        _spyro2Status.Text = _spyro2Source?.Disc == null ? "Changing the ground needs your Spyro 2 disc." : "The level's ground is still being read; try again in a moment.";
        return false;
    }

    private void Spyro2GroundEdit(Action<Spyro2TerrainMap, Spyro2TerrainEdits> edit, string done, bool dragging = true)
    {
        if (!Spyro2GroundReady(out var map)) return;
        try { edit(map, Spyro2Terrain()); }
        catch (Exception e) when (e is InvalidDataException or ArgumentException) { _spyro2Status.Text = e.Message; return; }
        UpdateSpyro2GroundView();
        Spyro2Changed(dragging);
        _spyro2Status.Text = done;
    }

    internal void MoveSpyro2Tile(TerrainPolygon tile, float dx, float dy, float dz)
    {
        if (Spyro2SurfaceId(tile) is not { } id) return;
        Spyro2GroundEdit((map, t) => t.MoveSurface(map, id, new Vector3f(dx, dy, dz)), Math.Abs(dz) > 0.001f ? "Raised or lowered the tile; the tiles round it follow." : "Moved the tile; the tiles round it follow.");
    }

    internal void MoveSpyro2Corner(TerrainPolygon tile, int corner, float dx, float dy, float dz)
    {
        if (Spyro2SurfaceId(tile) is not { } id || _spyro2Map is not { } map || corner < 0 || corner >= tile.Points.Count) return;
        var (sector, vertex) = map.Corner(id, corner);
        var from = CurrentSpyro2Edits()?.Terrain?.Moved(sector, vertex) ?? map.Position(sector, vertex);
        Spyro2GroundEdit((m, t) => t.MoveCorner(m, id, corner, new Vector3f(from.X + dx, from.Y + dy, from.Z + dz)), "Moved the corner.");
    }

    internal void BrushSpyro2Ground(float x, float y, TerrainBrushAction action, double scale)
    {
        if (_spyro2Viewport.Geometry is not { } geometry || !TerrainSnapper.TryFindZAt(geometry.Polygons, x, y, 1e6f, out float z, preferTopSurface: true)) return;
        var brush = action switch
        {
            TerrainBrushAction.Raise => Spyro2Brush.Raise, TerrainBrushAction.Lower => Spyro2Brush.Lower,
            TerrainBrushAction.Blend => Spyro2Brush.Smooth, TerrainBrushAction.Flatten => Spyro2Brush.Flatten, _ => (Spyro2Brush?)null,
        };
        if (brush is not { } b) { _spyro2Status.Text = "Put Back (in Selected) returns a tile's ground as the game has it."; return; }
        float radius = (float)_spyro2Viewport.TerrainBrushRadius, power = (float)(_spyro2Viewport.TerrainBrushStrength * scale);
        // Raise and lower by units each step; smoothing and levelling by a share of the way each step.
        float strength = b is Spyro2Brush.Raise or Spyro2Brush.Lower ? Math.Max(1, power / 8) : Math.Clamp(power / 256, 0.05f, 1);
        int moved = 0;
        Spyro2GroundEdit((map, t) => moved = t.Brush(map, b, new Vector3f(x, y, z), radius, strength), "");
        _spyro2Status.Text = moved == 0 ? "No ground under the brush there." : $"{b} brush: {moved} points of ground changed.";
    }

    internal void PaintSpyro2Tile(TerrainPolygon tile)
    {
        if (_spyro2PaintTexture is not int texture || Spyro2SurfaceId(tile) is not { } id) return;
        Spyro2GroundEdit((map, t) => t.PaintSurface(map, id, texture), $"Painted the tile with texture {texture}.", dragging: false);
        if (_spyro2Shown?.Textures is { } pictures && pictures.TryGetValue(texture, out var path)) _spyro2Viewport.SetAuthoredTerrainTextureFile(tile.RuntimeKey, path);
    }

    internal void SetSpyro2TileGround(TerrainPolygon tile, Spyro2Ground ground)
    {
        if (Spyro2SurfaceId(tile) is not { } id) return;
        Spyro2GroundEdit((map, t) => t.SetSurfaceGround(map, id, ground), $"The tile is {Spyro2GroundName(ground).ToLowerInvariant()} in your game.", dragging: false);
    }

    internal void PutBackSpyro2Tile(TerrainPolygon tile)
    {
        if (Spyro2SurfaceId(tile) is not { } id || _spyro2Map is null) return;
        Spyro2GroundEdit((map, t) => t.RestoreSurface(map, id), "The tile is back as the game has it.", dragging: false);
        if (_spyro2Shown is { } shown && shown.Scene.Surfaces[tile.SectorIndex].Material?.Image is { } original) _spyro2Viewport.SetAuthoredTerrainTextureFile(tile.RuntimeKey, original);
    }

    private static string Spyro2GroundName(Spyro2Ground ground) => ground switch
    {
        Spyro2Ground.Solid => "Ground", Spyro2Ground.Water => "Water to swim in", Spyro2Ground.Sink => "Sinking ground (costs a hit)",
        Spyro2Ground.DeadlySink => "Deadly sinking ground", Spyro2Ground.Hot => "Hot ground", Spyro2Ground.Ice => "Ice", _ => "The level's own kind",
    };

    /// <summary>The Selected box for a tile: where it is, its ground, Put Back.</summary>
    private void ShowSpyro2Tile(TerrainPolygon tile)
    {
        if (_spyro2SelectedLines == null) return;
        _spyro2Tile = tile;
        _spyro2SelectedLines.Children.Clear();
        _spyro2SelectedLines.Children.Add(new TextBlock { Name = "Spyro2SelectedName", Text = "A tile of the ground", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
        if (Spyro2SurfaceId(tile) is not { } id || _spyro2Map is not { } map || !map.Contains(id))
        {
            _spyro2SelectedLines.Children.Add(Spyro2Line(_spyro2Map == null ? "The level's ground is still being read." : "Part of the distant scenery: it can't be changed.", true));
            return;
        }
        var (sector, face) = map.Face(id);
        _spyro2SelectedLines.Children.Add(Spyro2Line($"Piece {sector} of the level, face {face}."));
        if (map.HasGround(id))
        {
            var grounds = map.Grounds.ToList();
            var current = CurrentSpyro2Edits()?.Terrain?.Grounds.FirstOrDefault(g => (g.Sector, g.Face) == (sector, face))?.Ground;
            var pick = new ComboBox
            {
                Name = "Spyro2TileGround", MinWidth = 200, ItemsSource = grounds.Select(Spyro2GroundName).ToArray(),
                SelectedIndex = current is { } g ? grounds.IndexOf(g) : -1, PlaceholderText = "As the game has it",
            };
            pick.SelectionChanged += (_, _) => { if (pick.SelectedIndex >= 0) SetSpyro2TileGround(tile, grounds[pick.SelectedIndex]); };
            _spyro2SelectedLines.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = "Ground", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 }, pick } });
            _spyro2SelectedLines.Children.Add(Spyro2Line(grounds.Count <= 1 ? "This level has no water, sinking ground or ice: Spyro 2 lets a level have only the kinds it was made with." : "Only the kinds this level was made with: the game stops if Spyro steps on any other.", true));
        }
        else _spyro2SelectedLines.Children.Add(Spyro2Line("Scenery Spyro never stands on: its shape and look can change, not its ground.", true));
        var back = NewButton("Put Back", () => PutBackSpyro2Tile(tile)); back.Name = "Spyro2TilePutBack";
        StyleModernSecondaryButton(back);
        _spyro2SelectedLines.Children.Add(back);
        _spyro2SelectedLines.Children.Add(Spyro2Line("Drag to move it (the tiles round it follow), Shift-drag to raise or lower it, drag a corner point to move just that corner.", true));
    }

    /// <summary>The Ground tab: how to change the ground, the brushes, the level's textures to paint with.</summary>
    private void AddSpyro2GroundControls(StackPanel panel)
    {
        if (_spyro2Source?.Disc == null || _spyro2Level == null) return;
        if (CurrentSpyro2Edits()?.NewGround is { } fresh)
        {
            panel.Children.Add(Spyro2Line($"This level has a new ground: {fresh.Name} ({fresh.Faces:N0} faces). Its tiles can't be reshaped or painted here yet; make another one with Create, or go back to the level's own.", true));
            var back = NewButton("Put Back Its Own Ground", PutBackSpyro2Ground); back.Name = "Spyro2PutBackGround";
            StyleModernSecondaryButton(back);
            panel.Children.Add(back);
            return;
        }
        if (_spyro2Map == null) { panel.Children.Add(Spyro2Line("Reading the level's ground…", true)); return; }
        panel.Children.Add(Spyro2Line("Click a tile to select it; drag it to move it, Shift-drag to raise or lower it; drag a corner point to move one corner. Its ground and Put Back are in Selected.", true));

        panel.Children.Add(ModernSectionHeading("Brush"));
        var brushes = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6 };
        foreach (var (label, action) in new[] { ("Off", TerrainBrushAction.Off), ("Raise", TerrainBrushAction.Raise), ("Lower", TerrainBrushAction.Lower), ("Smooth", TerrainBrushAction.Blend), ("Level", TerrainBrushAction.Flatten) })
        {
            var b = new ToggleButton { Name = "Spyro2Brush" + label, Content = label, IsChecked = _spyro2Viewport.TerrainBrushAction == action, MinHeight = 30 };
            b.Click += (_, _) =>
            {
                _spyro2PaintTexture = null; _spyro2Viewport.TerrainTexturePaintMode = false;
                _spyro2Viewport.TerrainBrushAction = action;
                foreach (var other in brushes.Children.OfType<ToggleButton>()) other.IsChecked = ReferenceEquals(other, b);
                _spyro2Status.Text = action == TerrainBrushAction.Off ? "Brush off: clicks select tiles." : $"{label} brush: drag over the ground.";
            };
            brushes.Children.Add(b);
        }
        panel.Children.Add(brushes);
        var size = new Slider { Name = "Spyro2BrushSize", Minimum = 64, Maximum = 2048, Value = _spyro2Viewport.TerrainBrushRadius };
        size.ValueChanged += (_, e) => _spyro2Viewport.TerrainBrushRadius = e.NewValue;
        var strength = new Slider { Name = "Spyro2BrushStrength", Minimum = 8, Maximum = 256, Value = _spyro2Viewport.TerrainBrushStrength };
        strength.ValueChanged += (_, e) => _spyro2Viewport.TerrainBrushStrength = e.NewValue;
        panel.Children.Add(new TextBlock { Text = "Size", FontSize = 12 }); panel.Children.Add(size);
        panel.Children.Add(new TextBlock { Text = "Strength", FontSize = 12 }); panel.Children.Add(strength);

        panel.Children.Add(ModernSectionHeading("Paint"));
        panel.Children.Add(Spyro2Line("Choose one of the level's textures, then click tiles to paint them. Esc or choosing it again stops.", true));
        var textures = new WrapPanel { Name = "Spyro2Textures", Orientation = Orientation.Horizontal, ItemSpacing = 4, LineSpacing = 4 };
        foreach (var (number, path) in (_spyro2Shown?.Textures ?? new Dictionary<int, string>()).OrderBy(p => p.Key))
        {
            Bitmap? picture = null;
            try { picture = new Bitmap(path); } catch (Exception e) when (e is IOException or ArgumentException) { }
            var chip = new ToggleButton
            {
                Name = "Spyro2Texture_" + number, Padding = new Thickness(2), IsChecked = _spyro2PaintTexture == number,
                Content = picture == null ? new TextBlock { Text = number.ToString() } : new Image { Source = picture, Width = 40, Height = 40 },
            };
            ToolTip.SetTip(chip, $"Texture {number}");
            chip.Click += (_, _) =>
            {
                bool on = _spyro2PaintTexture != number;
                _spyro2PaintTexture = on ? number : null;
                _spyro2Viewport.TerrainBrushAction = TerrainBrushAction.Off;
                _spyro2Viewport.TerrainTexturePaintMode = on;
                _spyro2Viewport.TerrainTexturePaintHint = $"texture {number}";
                foreach (var other in textures.Children.OfType<ToggleButton>()) other.IsChecked = on && ReferenceEquals(other, chip);
                _spyro2Status.Text = on ? $"Painting with texture {number}: click tiles." : "Stopped painting.";
            };
            textures.Children.Add(chip);
        }
        panel.Children.Add(textures);

        if (CurrentSpyro2Edits()?.Terrain is { IsEmpty: false } terrain)
        {
            panel.Children.Add(Spyro2Line($"Your changes here: {terrain.Vertices.Count} points moved, {terrain.Paints.Count} tiles painted, {terrain.Grounds.Count} grounds changed.", true));
            var all = NewButton("Put Back All of This Level's Ground", () =>
            {
                Spyro2Terrain().RestoreAll();
                Spyro2Changed();
                if (_spyro2Shown is { } shown && _spyro2Viewport.Geometry is { } g)
                    foreach (var polygon in g.Polygons)
                        if (polygon.SectorIndex >= 0 && polygon.SectorIndex < shown.Scene.Surfaces.Count && shown.Scene.Surfaces[polygon.SectorIndex].Material?.Image is { } original)
                            _spyro2Viewport.SetAuthoredTerrainTextureFile(polygon.RuntimeKey, original);
                UpdateSpyro2GroundView();
                RefreshSpyro2Panels();
                _spyro2Status.Text = "The level's ground is back as the game has it.";
            });
            all.Name = "Spyro2GroundPutBackAll";
            StyleModernSecondaryButton(all);
            panel.Children.Add(all);
        }
    }
}
