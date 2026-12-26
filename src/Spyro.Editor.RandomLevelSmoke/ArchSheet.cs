using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

/// <summary>A doorway in one of the games' own arches as one sees it: how much of the level shows between the arch's stone and the
/// doorway's sky, from the front and from the side, measured from the arch's faces (<see cref="RealArches"/>).</summary>
internal static class ArchSheet
{
    /// <summary>The opening before 2026-12-23: the biggest of the Doorways tool's shapes that fits inside the arch.</summary>
    internal static IReadOnlyList<(double U, double V)> Fitted(RealArches.Fit fit) => DoorwayShapes.Opening(fit.Shape, fit.Scale);

    /// <summary>What one sees through the arch looking <paramref name="degrees"/> off the straight way in: the pixels no stone covers,
    /// and those of them the sky inside <paramref name="opening"/> does not fill. <paramref name="paint"/> takes each pixel (across, up, colour).</summary>
    internal static (int Open, int Gap) See(RealArches.Fit fit, IReadOnlyList<(double U, double V)> opening, double degrees, double pixel = 2, Action<int, int, Rgba32>? paint = null)
    {
        const double wide = 270;
        int w = (int)(2 * wide / pixel), h = (int)((fit.Piece.Height + 20) / pixel);
        double ax = Math.Cos(fit.Axis), ay = Math.Sin(fit.Axis), lean = Math.Tan(degrees * Math.PI / 180);
        var near = new double[w, h]; var shown = new Rgba32[w, h];
        for (int i = 0; i < w; i++) for (int k = 0; k < h; k++) near[i, k] = double.MaxValue;
        foreach (var f in fit.Piece.Faces)
        {
            var c = f.Corners.Select(p => { double u = -ay * p.X + ax * p.Y - fit.U, d = ax * p.X + ay * p.Y - fit.D; return (X: u + d * lean, V: p.Z - RealArches.Sink, D: d); }).ToArray();
            for (int t = 1; t + 1 < c.Length; t++)
            {
                var (a, b, e) = (c[0], c[t], c[t + 1]);
                double full = (b.X - a.X) * (e.V - a.V) - (b.V - a.V) * (e.X - a.X);
                if (Math.Abs(full) < 1e-6) continue;
                double nx = (b.V - a.V) * (e.D - a.D) - (b.D - a.D) * (e.V - a.V), nl = Math.Sqrt(nx * nx + full * full + Math.Pow((b.D - a.D) * (e.X - a.X) - (b.X - a.X) * (e.D - a.D), 2));
                byte grey = (byte)(70 + 110 * Math.Abs(full) / nl + 30 * Math.Max(0, nx / nl));
                for (int i = Math.Max(0, (int)((Math.Min(a.X, Math.Min(b.X, e.X)) + wide) / pixel)); i < w && i * pixel - wide <= Math.Max(a.X, Math.Max(b.X, e.X)); i++)
                    for (int k = Math.Max(0, (int)(Math.Min(a.V, Math.Min(b.V, e.V)) / pixel)); k < h && k * pixel <= Math.Max(a.V, Math.Max(b.V, e.V)); k++)
                    {
                        double x = (i + 0.5) * pixel - wide, v = (k + 0.5) * pixel;
                        double q = ((x - a.X) * (e.V - a.V) - (v - a.V) * (e.X - a.X)) / full, r = ((b.X - a.X) * (v - a.V) - (b.V - a.V) * (x - a.X)) / full;
                        if (q < -1e-6 || r < -1e-6 || q + r > 1 + 1e-6) continue;
                        double d = a.D + q * (b.D - a.D) + r * (e.D - a.D);
                        if (d < near[i, k]) { near[i, k] = d; shown[i, k] = new(grey, grey, grey, 255); }
                    }
            }
        }
        // The open air round the arch, from the picture's sides and top (its foot is on the ground).
        var outside = new bool[w, h]; var stack = new Stack<(int, int)>();
        void Go(int i, int k) { if (i >= 0 && k >= 0 && i < w && k < h && !outside[i, k] && near[i, k] == double.MaxValue) { outside[i, k] = true; stack.Push((i, k)); } }
        for (int k = 0; k < h; k++) { Go(0, k); Go(w - 1, k); }
        for (int i = 0; i < w; i++) Go(i, h - 1);
        while (stack.Count > 0) { var (i, k) = stack.Pop(); Go(i - 1, k); Go(i + 1, k); Go(i, k - 1); Go(i, k + 1); }
        bool Sky(double u, double v)
        {
            for (int e = 0; e < opening.Count; e++)
            {
                var (a, b) = (opening[e], opening[(e + 1) % opening.Count]);
                if ((b.U - a.U) * (v - a.V) - (b.V - a.V) * (u - a.U) < 0) return false;
            }
            return true;
        }
        int open = 0, gap = 0;
        for (int i = 0; i < w; i++)
            for (int k = 0; k < h; k++)
            {
                bool sky = Sky((i + 0.5) * pixel - wide, (k + 0.5) * pixel), bare = near[i, k] == double.MaxValue;
                if (bare && !outside[i, k]) { open++; if (!sky) gap++; }
                paint?.Invoke(i, k, sky && near[i, k] > 0 ? new(120, 170, 235, 255) : !bare ? shown[i, k] : outside[i, k] ? new(236, 236, 230, 255) : new(230, 0, 160, 255));
            }
        return (open, gap);
    }

    /// <summary>Every arch a doorway of Spyro the Dragon can stand in, before (left) and after, straight on and from 40 degrees either
    /// side; what shows of the level between stone and sky is pink.</summary>
    internal static async Task Draw(IReadOnlyList<RealArches.Fit> fits, string file)
    {
        const int pixel = 3; int w = 540 / pixel, h = fits.Max(f => (int)(f.Piece.Height + 20) / pixel) + 6;
        var all = new Rgba32[6 * w * fits.Count * h];
        Array.Fill(all, new Rgba32(255, 255, 255, 255));
        for (int n = 0; n < fits.Count; n++)
            for (int side = 0; side < 6; side++)
            {
                int left = side * w, foot = (n + 1) * h - 3;
                See(fits[n], side < 3 || fits[n].Cut == null ? Fitted(fits[n]) : fits[n].Cut!, new[] { -40, 0, 40 }[side % 3], pixel, (i, k, c) => { if (i < w && foot - k - 1 >= 0) all[(foot - k - 1) * 6 * w + left + i] = c; });
            }
        await TerrainTexturePngWriter.WriteRgbaAsync(file, 6 * w, fits.Count * h, all);
    }
}
