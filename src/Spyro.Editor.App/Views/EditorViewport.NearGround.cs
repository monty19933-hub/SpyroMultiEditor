using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Spyro.Editor.Core.Rendering;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.App.Views;

/// <summary>Ground that reaches past the camera. A corner beside or behind the camera has no place on the screen, and a face
/// with such a corner used to be left out whole: the ground nearest the camera was missing and the sky showed there, a large
/// flat patch along the bottom of the view. Here such a face is cut to what the camera sees (each half in small pieces, so
/// that its picture keeps its perspective this near) and drawn like every other face, on all three games' tabs.</summary>
public sealed partial class EditorViewport
{
    private const double FlyNearDepth = 48;
    private const int NearGroundPieces = 6;

    /// <summary>A corner of a piece, seen from the camera: to the right, up and ahead of it, its place in the picture
    /// (0..1, down from the top) and its shade.</summary>
    internal readonly record struct NearCorner(double Right, double Up, double Depth, double U, double V, double R, double G, double B)
    {
        public static NearCorner Mix(NearCorner a, NearCorner b, double t) => new(
            a.Right + (b.Right - a.Right) * t, a.Up + (b.Up - a.Up) * t, a.Depth + (b.Depth - a.Depth) * t,
            a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t,
            a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    /// <summary>A face's three or four corners as triangles, each in small pieces cut to the view: no nearer than
    /// <see cref="FlyNearDepth"/>, and within <paramref name="across"/> and <paramref name="high"/> of the middle at depth 1.</summary>
    internal static List<NearCorner[]> CutNearGround(IReadOnlyList<NearCorner> outline, double across, double high)
    {
        List<NearCorner[]> pieces = [];
        for (int k = 1; k < outline.Count - 1; k++)
        {
            NearCorner a = outline[0], b = outline[k], c = outline[k + 1];
            NearCorner At(int i, int j)
            {
                // i steps from a towards b, j of them turned towards c.
                if (i == 0) return a;
                NearCorner side = NearCorner.Mix(a, b, i / (double)NearGroundPieces), other = NearCorner.Mix(a, c, i / (double)NearGroundPieces);
                return NearCorner.Mix(side, other, j / (double)i);
            }
            for (int i = 0; i < NearGroundPieces; i++)
                for (int j = 0; j <= i; j++)
                {
                    Add([At(i, j), At(i + 1, j), At(i + 1, j + 1)]);
                    if (j < i) Add([At(i, j), At(i + 1, j + 1), At(i, j + 1)]);
                }
        }
        return pieces;

        void Add(List<NearCorner> piece)
        {
            piece = Cut(piece, p => p.Depth - FlyNearDepth);
            piece = Cut(piece, p => across * p.Depth - p.Right);
            piece = Cut(piece, p => across * p.Depth + p.Right);
            piece = Cut(piece, p => high * p.Depth - p.Up);
            piece = Cut(piece, p => high * p.Depth + p.Up);
            if (piece.Count >= 3) pieces.Add([.. piece]);
        }

        static List<NearCorner> Cut(List<NearCorner> piece, Func<NearCorner, double> inside)
        {
            List<NearCorner> kept = [];
            for (int i = 0; i < piece.Count; i++)
            {
                NearCorner a = piece[i], b = piece[(i + 1) % piece.Count];
                double da = inside(a), db = inside(b);
                if (da >= 0) kept.Add(a);
                if (da >= 0 != db >= 0) kept.Add(NearCorner.Mix(a, b, da / (da - db)));
            }
            return kept;
        }
    }

    /// <summary>Tests: how many faces the last frame cut at the camera.</summary>
    internal int NearGroundFacesForTesting { get; private set; }

    private static double FlyFocal(Rect bounds) => Math.Min(bounds.Width, bounds.Height) * 0.9;

    private static Point NearPoint(Rect bounds, NearCorner c) =>
        new(bounds.Center.X + c.Right * FlyFocal(bounds) / c.Depth, bounds.Center.Y - c.Up * FlyFocal(bounds) / c.Depth);

    /// <summary>The face as seen from the camera if some of its corners, not all, lie beside or behind the camera; null when
    /// it is drawn as usual, is not in view or has been taken away.</summary>
    private ProjectedTerrainFace? NearGroundFace(Rect bounds, int index, TerrainPolygon polygon)
    {
        if (_nativeGteProjectionExperimentEnabled || polygon.IsTerrainRemoved || polygon.VertexIndexes.Count < 4) return null;
        int count = Math.Min(polygon.Points.Count, polygon.ZValues.Length);
        double[] right = new double[count], up = new double[count], depth = new double[count];
        for (int i = 0; i < count; i++)
            (right[i], up[i], depth[i]) = FlyCameraSpace(_flyCamera, ToFlyViewX(polygon.Points[i].X), ToFlyViewY(polygon.Points[i].Y), polygon.ZValues[i]);
        if (!depth.Any(d => d > FlyNearDepth) || !depth.Any(d => d <= FlyNearDepth) ||
            !TryBuildRawFaceSlotDepths(polygon, right, out double[] slotRight) ||
            !TryBuildRawFaceSlotDepths(polygon, up, out double[] slotUp) ||
            !TryBuildRawFaceSlotDepths(polygon, depth, out double[] slotDepth))
            return null;
        // The face's corners take the picture's corners as TryDrawNativeTerrainFace gives them.
        NearCorner[] corners = [.. Enumerable.Range(0, 4).Select(s => new NearCorner(slotRight[s], slotUp[s], slotDepth[s], s is 1 or 2 ? 1 : 0, s < 2 ? 1 : 0, 0, 0, 0))];
        List<NearCorner[]> pieces = NearGroundPiecesOf(bounds, polygon, corners);
        if (pieces.Count == 0) return null;
        return new ProjectedTerrainFace(index, polygon, [], pieces.Average(p => p.Average(c => c.Depth)), NearCorners: corners);
    }

    private static List<NearCorner[]> NearGroundPiecesOf(Rect bounds, TerrainPolygon polygon, IReadOnlyList<NearCorner> corners)
    {
        bool triangle = DistinctSlots(polygon.VertexIndexes) == 3;
        int[] winding = polygon.FaceFlip
            ? triangle ? FlipTriangle : FlipQuad
            : triangle ? PlainTriangle : PlainQuad;
        double focal = FlyFocal(bounds);
        return CutNearGround([.. winding.Select(s => corners[s])], (bounds.Width / 2 + 2) / focal, (bounds.Height / 2 + 2) / focal);
    }

    /// <summary>Draws a face of <see cref="NearGroundFace"/>: into the batch, or by itself in a view without one.</summary>
    private void DrawNearGround(DrawingContext context, TerrainBatch? batch, Rect bounds, ProjectedTerrainFace face, Color fillColor, double emphasis)
    {
        TerrainPolygon polygon = face.Polygon;
        NearCorner[] corners = [.. face.NearCorners!];
        Color tint = Color.FromArgb((byte)Math.Clamp(Math.Round(255 * emphasis), 0, 255), fillColor.R, fillColor.G, fillColor.B);
        bool guarded = RequiresGuardedNativeTerrainBlendFallback(polygon);
        bool authored = _authoredTerrainTextureImages.TryGetValue(polygon.RuntimeKey, out Bitmap? picture);
        bool plain = !authored && polygon.IsNativeUntexturedSentinel;
        if (!authored && !plain && !guarded)
            picture = GetTerrainTextureImage(polygon.TextureId, NativeTerrainTexturePreviewTier.Normal);
        if (guarded || (picture == null && !plain))
        {
            FlushTerrainBatch(context, batch);
            Color flat = Color.FromArgb(Math.Min(fillColor.A, guarded ? (byte)224 : (byte)255), fillColor.R, fillColor.G, fillColor.B);
            foreach (NearCorner[] piece in NearGroundPiecesOf(bounds, polygon, corners))
                DrawPolygon(context, [.. piece.Select(c => NearPoint(bounds, c))], new SolidColorBrush(flat), null);
            return;
        }

        for (int s = 0; s < 4; s++)
        {
            Color c = NativeTerrainCornerColor(polygon, s, Math.Max(corners[s].Depth, FlyNearDepth), fillColor, forTextureModulation: !plain);
            corners[s] = corners[s] with { R = c.R, G = c.G, B = c.B };
        }
        SKRect cell = default;
        bool batched = batch != null && (plain || batch.Sheet.TryGetCell(picture!, out cell));
        if (!batched) FlushTerrainBatch(context, batch);
        static byte Shade(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
        List<(NearCorner[] Piece, Point[] Points)> pieces =
            [.. NearGroundPiecesOf(bounds, polygon, corners).Select(piece => (piece, piece.Select(c => NearPoint(bounds, c)).ToArray()))];
        if (batched)
        {
            foreach (var (piece, points) in pieces)
                for (int k = 1; k < piece.Length - 1; k++)
                    foreach (int i in (ReadOnlySpan<int>)[0, k, k + 1])
                        batch!.Add(points[i], plain ? batch.Sheet.White : new SKPoint(
                                (float)(cell.Left + piece[i].U * cell.Width), (float)(cell.Top + piece[i].V * cell.Height)),
                            new SKColor(Shade(piece[i].R), Shade(piece[i].G), Shade(piece[i].B), fillColor.A));
            if (emphasis > 0)
                foreach (var (_, points) in pieces) batch!.Fan(points, new SKColor(tint.R, tint.G, tint.B, tint.A));
            return;
        }

        // All the shades before the picture: a piece's shade reaches a little over its neighbour's edge.
        foreach (var (piece, points) in pieces)
            for (int k = 1; k < piece.Length - 1; k++)
            {
                Color Of(int i) => Color.FromArgb(fillColor.A, Shade(piece[i].R), Shade(piece[i].G), Shade(piece[i].B));
                DrawGouraudTriangle(context, points[0], Of(0), points[k], Of(k), points[k + 1], Of(k + 1), 1);
            }
        if (!plain)
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None, BitmapBlendingMode = BitmapBlendingMode.Multiply }))
                foreach (var (piece, points) in pieces)
                    for (int k = 1; k < piece.Length - 1; k++)
                    {
                        Point Place(int i) => new(piece[i].U * picture!.PixelSize.Width, piece[i].V * picture.PixelSize.Height);
                        DrawAffineTextureTriangle(context, picture!, Place(0), Place(k), Place(k + 1), points[0], points[k], points[k + 1]);
                    }
        if (emphasis > 0)
            foreach (var (_, points) in pieces) DrawPolygon(context, points, new SolidColorBrush(tint), null);
    }
}
