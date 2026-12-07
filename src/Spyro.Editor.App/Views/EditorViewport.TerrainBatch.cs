using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.App.Views;

/// <summary>The ground of a view whose faces show pictures of their own (<see cref="SetAuthoredTerrainTextureFiles"/>:
/// Spyro 2's tab) drawn in a few large batches instead of face by face.
/// <para>Face by face, every face cost about ten drawing commands (its shading cut into 8-18 small flat triangles, then
/// its picture twice through a clip and a transform), so a level of 6,000-7,000 faces sent some 70,000 commands per
/// frame and the view managed about ten frames a second while the camera moved. Batched, the faces that follow one
/// another in drawing order go to the screen as one list of triangles (one Skia <c>DrawVertices</c>): every level
/// picture packed into one sheet, each corner carrying its picture position and its shade, the shade multiplying the
/// picture as before. The drawing order, the shading, the pictures (unfiltered), the edited faces' tint and the
/// distance fog are kept; only faces that need more than a tint (the selected face, removed faces, faces without a
/// picture) are still drawn one by one, between the batches, so the order is unchanged.</para></summary>
public sealed partial class EditorViewport
{
    /// <summary>Draws the authored ground in batches (Spyro 2's view sets it; Spyro the Dragon's view keeps its own path).</summary>
    public bool BatchAuthoredTerrain { get; set; }

    private TerrainPictureSheet? _terrainSheet;
    private bool _terrainSheetStale = true;
    private TerrainBatch? _terrainBatch;
    private TerrainBatchFrameStats _terrainBatchStats;

    /// <summary>Tests and the timing lab: the last frame's batched faces, batches and faces drawn one by one.</summary>
    internal TerrainBatchFrameStats TerrainBatchStatsForTesting => _terrainBatchStats;

    internal readonly record struct TerrainBatchFrameStats(int BatchedFaces, int Batches, int SeparateFaces, int SheetPictures);

    private void MarkTerrainSheetStale() => _terrainSheetStale = true;

    /// <summary>The sheet holding every picture the ground shows (rebuilt when the pictures change); null when the view
    /// does not batch or there are no pictures.</summary>
    private TerrainPictureSheet? CurrentTerrainSheet()
    {
        if (!BatchAuthoredTerrain) return null;
        if (_terrainSheetStale)
        {
            _terrainSheetStale = false;
            _terrainSheet = TerrainPictureSheet.Build(_authoredTerrainPictures.Values);
        }
        return _terrainSheet;
    }

    /// <summary>Starts a frame's batching (null: this view draws face by face).</summary>
    private TerrainBatch? BeginTerrainBatch()
    {
        _terrainBatchStats = default;
        if (CurrentTerrainSheet() is not { } sheet) return null;
        var batch = _terrainBatch ??= new TerrainBatch();
        batch.Begin(sheet);
        _terrainBatchStats = new(0, 0, 0, sheet.Pictures);
        return batch;
    }

    /// <summary>Sends the triangles gathered so far to the screen as one drawing command.</summary>
    private void FlushTerrainBatch(DrawingContext context, TerrainBatch? batch)
    {
        if (batch == null || batch.Count == 0) return;
        context.Custom(batch.Take(new Rect(Bounds.Size)));
        _terrainBatchStats = _terrainBatchStats with { Batches = _terrainBatchStats.Batches + 1 };
    }

    private void CountSeparateTerrainFace(TerrainBatch? batch)
    {
        if (batch != null) _terrainBatchStats = _terrainBatchStats with { SeparateFaces = _terrainBatchStats.SeparateFaces + 1 };
    }

    /// <summary>Adds one face to the batch exactly as <see cref="DrawTerrainFace"/> would draw it (its picture under its
    /// corner shades, the edited-face tint, the distance fog). False when the face needs the face-by-face path; then
    /// nothing was added.</summary>
    private bool TryBatchTerrainFace(
        TerrainBatch batch,
        IReadOnlyList<Point> points,
        TerrainPolygon polygon,
        Color fillColor,
        bool flyView,
        double emphasis,
        IReadOnlyList<double>? cameraDepths,
        bool suppressGameViewFog,
        out NativeTerrainFaceRenderKind kind)
    {
        kind = NativeTerrainFaceRenderKind.UnresolvedFallback;
        if (polygon.IsTerrainRemoved || RequiresGuardedNativeTerrainBlendFallback(polygon) || points.Count < 3 || polygon.VertexIndexes.Count < 4)
            return false;
        if (!TryBuildRawFaceSlotPoints(polygon, points, out Point[] rawPoints))
            return false;
        double[]? rawDepths = null;
        if (flyView && (cameraDepths == null || !TryBuildRawFaceSlotDepths(polygon, cameraDepths, out rawDepths)))
            return false;

        bool triangle = DistinctSlots(polygon.VertexIndexes) == 3;
        int[] winding = polygon.FaceFlip
            ? triangle ? FlipTriangle : FlipQuad
            : triangle ? PlainTriangle : PlainQuad;
        if (!HasThreeDistinctPoints(rawPoints, winding))
            return false;

        Color faceColor = fillColor;
        bool authored = _authoredTerrainTextureImages.TryGetValue(polygon.RuntimeKey, out Bitmap? picture);
        Span<SKColor> shades = stackalloc SKColor[4];
        Span<SKPoint> places = stackalloc SKPoint[4];
        if (!authored && polygon.IsNativeUntexturedSentinel)
        {
            for (int slot = 0; slot < 4; slot++)
            {
                Color c = flyView
                    ? NativeTerrainCornerColor(polygon, slot, rawDepths![slot], faceColor, forTextureModulation: false)
                    : NativeTerrainMapCornerColor(polygon, slot, faceColor, forTextureModulation: false);
                shades[slot] = new SKColor(c.R, c.G, c.B, c.A);
                places[slot] = batch.Sheet.White;
            }
            kind = NativeTerrainFaceRenderKind.NativeUntexturedGouraud;
        }
        else if (authored && batch.Sheet.TryGetCell(picture!, out SKRect cell))
        {
            // The face's corners take the picture's corners in the order the face-by-face path gives them.
            places[0] = new SKPoint(cell.Left, cell.Bottom);
            places[1] = new SKPoint(cell.Right, cell.Bottom);
            places[2] = new SKPoint(cell.Right, cell.Top);
            places[3] = new SKPoint(cell.Left, cell.Top);
            for (int slot = 0; slot < 4; slot++)
            {
                Color c = flyView
                    ? NativeTerrainCornerColor(polygon, slot, rawDepths![slot], faceColor)
                    : NativeTerrainMapCornerColor(polygon, slot, faceColor);
                shades[slot] = new SKColor(c.R, c.G, c.B, c.A);
            }
            kind = NativeTerrainFaceRenderKind.NativeTexture;
        }
        else
            return false;

        for (int i = 1; i < winding.Length - 1; i++)
        {
            int a = winding[0], b = winding[i], c = winding[i + 1];
            batch.Add(rawPoints[a], places[a], shades[a]);
            batch.Add(rawPoints[b], places[b], shades[b]);
            batch.Add(rawPoints[c], places[c], shades[c]);
        }

        // An edited face's tint over its picture (its outline comes with the edited faces' outlines afterwards).
        if (emphasis > 0)
        {
            byte overlayAlpha = (byte)Math.Clamp(Math.Round(255 * emphasis), 0, 255);
            batch.Fan(points, new SKColor(faceColor.R, faceColor.G, faceColor.B, overlayAlpha));
        }
        if (TryFlyGameViewFogColor(points, cameraDepths, suppressGameViewFog, out Color fog))
            batch.Fan(points, new SKColor(fog.R, fog.G, fog.B, fog.A));
        _terrainBatchStats = _terrainBatchStats with { BatchedFaces = _terrainBatchStats.BatchedFaces + 1 };
        return true;
    }

    private static readonly int[] FlipTriangle = [1, 2, 3], FlipQuad = [0, 1, 2, 3], PlainTriangle = [3, 2, 1], PlainQuad = [3, 2, 1, 0];

    private static int DistinctSlots(IReadOnlyList<int> slots)
    {
        int a = slots[0], b = slots[1], c = slots[2], d = slots[3];
        int count = 1;
        if (b != a) count++;
        if (c != a && c != b) count++;
        if (d != a && d != b && d != c) count++;
        return count;
    }

    private static bool HasThreeDistinctPoints(Point[] points, int[] winding)
    {
        Span<Point> seen = stackalloc Point[4];
        int count = 0;
        foreach (int slot in winding)
        {
            Point p = points[slot];
            bool known = false;
            for (int i = 0; i < count; i++) if (seen[i] == p) { known = true; break; }
            if (!known) seen[count++] = p;
        }
        return count >= 3;
    }

    /// <summary>Many outlines with one pen in one drawing command. A shared edge is then drawn once rather than twice, so
    /// the pen is made as dark as two strokes of it laid over each other (what the face-by-face outlines showed).</summary>
    private static void DrawOutlinesTogether(DrawingContext context, IEnumerable<IReadOnlyList<Point>> outlines, Pen pen, bool sharedEdges = true)
    {
        StreamGeometry geometry = new();
        bool any = false;
        using (StreamGeometryContext stream = geometry.Open())
        {
            foreach (IReadOnlyList<Point> points in outlines)
            {
                if (points.Count < 3) continue;
                stream.BeginFigure(points[0], false);
                for (int i = 1; i < points.Count; i++) stream.LineTo(points[i]);
                stream.EndFigure(true);
                any = true;
            }
        }
        if (!any) return;
        if (sharedEdges && pen.Brush is ISolidColorBrush { Color: var color })
        {
            double alpha = color.A / 255.0;
            byte doubled = (byte)Math.Clamp(Math.Round(255 * (1 - (1 - alpha) * (1 - alpha))), 0, 255);
            pen = new Pen(new SolidColorBrush(Color.FromArgb(doubled, color.R, color.G, color.B)), pen.Thickness);
        }
        context.DrawGeometry(null, pen, geometry);
    }

    /// <summary>The triangles of one frame's run of faces, until they are sent.</summary>
    internal sealed class TerrainBatch
    {
        private readonly List<SKPoint> _positions = new(16384), _places = new(16384);
        private readonly List<SKColor> _shades = new(16384);
        public TerrainPictureSheet Sheet { get; private set; } = null!;
        public int Count => _positions.Count;

        public void Begin(TerrainPictureSheet sheet)
        {
            Sheet = sheet;
            _positions.Clear(); _places.Clear(); _shades.Clear();
        }

        public void Add(Point position, SKPoint place, SKColor shade)
        {
            _positions.Add(new SKPoint((float)position.X, (float)position.Y));
            _places.Add(place);
            _shades.Add(shade);
        }

        /// <summary>A plain-coloured polygon (a tint or fog over the face before it), as a fan of triangles.</summary>
        public void Fan(IReadOnlyList<Point> points, SKColor colour)
        {
            for (int i = 1; i < points.Count - 1; i++)
            {
                Add(points[0], Sheet.White, colour);
                Add(points[i], Sheet.White, colour);
                Add(points[i + 1], Sheet.White, colour);
            }
        }

        /// <summary>The gathered triangles as one drawing command; the batch starts again empty.</summary>
        public ICustomDrawOperation Take(Rect bounds)
        {
            var operation = new TerrainBatchOperation(bounds, Sheet, [.. _positions], [.. _places], [.. _shades]);
            _positions.Clear(); _places.Clear(); _shades.Clear();
            return operation;
        }
    }

    /// <summary>One run of faces drawn as one list of triangles: each corner's colour multiplies the picture sheet's texel
    /// (nearest texel, as the face-by-face path drew pictures).</summary>
    private sealed class TerrainBatchOperation(Rect bounds, TerrainPictureSheet sheet, SKPoint[] positions, SKPoint[] places, SKColor[] shades) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point p) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
            using ISkiaSharpApiLease lease = feature.Lease();
            using SKVertices vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, positions, places, shades);
            using SKShader shader = sheet.Image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None));
            using SKPaint paint = new() { Shader = shader, IsAntialias = false };
            lease.SkCanvas.DrawVertices(vertices, SKBlendMode.Modulate, paint);
        }
    }

    /// <summary>Every picture the ground shows, packed in one sheet with a one-texel border copied from each picture's own
    /// edge (so the nearest texel at a picture's edge never comes from its neighbour), and a white patch for plain colours.
    /// The face-by-face path laid each picture over its face's shades with Multiply, which keeps the shade wherever the
    /// picture is see-through; the sheet's texels are made opaque the same way (1 - alpha + alpha x colour) so that
    /// multiplying gives exactly that.</summary>
    internal sealed class TerrainPictureSheet
    {
        private readonly Dictionary<Bitmap, SKRect> _cells;
        public SKImage Image { get; }
        public SKPoint White { get; }
        public int Pictures => _cells.Count;

        private TerrainPictureSheet(SKImage image, Dictionary<Bitmap, SKRect> cells, SKPoint white)
        { Image = image; _cells = cells; White = white; }

        public bool TryGetCell(Bitmap picture, out SKRect cell) => _cells.TryGetValue(picture, out cell);

        public static TerrainPictureSheet? Build(IEnumerable<Bitmap> pictures)
        {
            List<(Bitmap Picture, int W, int H, byte[] Rgba)> read = [];
            foreach (Bitmap picture in pictures)
                if (picture.PixelSize.Width > 0 && picture.PixelSize.Height > 0 && TryReadBitmapRgba(picture, out byte[] rgba))
                    read.Add((picture, picture.PixelSize.Width, picture.PixelSize.Height, rgba));
            if (read.Count == 0) return null;

            // Shelves of pictures (tallest first), 1,024 texels wide or the widest picture.
            const int white = 4;
            int sheetWidth = Math.Max(1024, read.Max(r => r.W + 2));
            List<(int Index, int X, int Y)> placed = [];
            int x = white + 2, y = 0, shelf = white + 2;
            foreach (var (item, index) in read.Select((r, i) => (r, i)).OrderByDescending(p => p.r.H).ThenBy(p => p.i))
            {
                int w = item.W + 2, h = item.H + 2;
                if (x + w > sheetWidth) { x = 0; y += shelf; shelf = 0; }
                placed.Add((index, x, y));
                x += w;
                shelf = Math.Max(shelf, h);
            }
            int sheetHeight = y + shelf;
            byte[] sheet = new byte[sheetWidth * sheetHeight * 4];
            for (int py = 0; py < white; py++)
                sheet.AsSpan(py * sheetWidth * 4, white * 4).Fill(255);
            Dictionary<Bitmap, SKRect> cells = [];
            foreach (var (index, cx, cy) in placed)
            {
                var (picture, w, h, rgba) = read[index];
                for (int ty = -1; ty <= h; ty++)
                    for (int tx = -1; tx <= w; tx++)
                    {
                        int sx = Math.Clamp(tx, 0, w - 1), sy = Math.Clamp(ty, 0, h - 1);
                        int s = (sy * w + sx) * 4, d = ((cy + 1 + ty) * sheetWidth + cx + 1 + tx) * 4;
                        int alpha = rgba[s + 3];
                        for (int k = 0; k < 3; k++)
                            sheet[d + k] = (byte)((255 * (255 - alpha) + alpha * rgba[s + k] + 127) / 255);
                        sheet[d + 3] = 255;
                    }
                cells[picture] = new SKRect(cx + 1, cy + 1, cx + 1 + w, cy + 1 + h);
            }
            var info = new SKImageInfo(sheetWidth, sheetHeight, SKColorType.Rgba8888, SKAlphaType.Opaque);
            SKImage image = SKImage.FromPixelCopy(info, sheet, sheetWidth * 4)
                ?? throw new InvalidOperationException("The ground's picture sheet could not be made.");
            return new TerrainPictureSheet(image, cells, new SKPoint(white / 2f, white / 2f));
        }
    }
}
