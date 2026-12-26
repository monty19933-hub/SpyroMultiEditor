using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

/// <summary>A small software picture of level faces for the places lab: from above (a map) or from a camera, textured and lit
/// as the games draw them (texel by corner colour over 128), faces seen from behind left out.</summary>
internal sealed class PlacesView
{
    public readonly int W, H;
    public readonly Rgba32[] Image;
    private readonly float[] _depth;
    /// <summary>Asked for: which face each point of the picture shows (-1: none; seen from behind: -2 less its number).</summary>
    public int[]? Faces; private int _face;
    public PlacesView Told() { Faces = new int[W * H]; Array.Fill(Faces, -1); return this; }
    public PlacesView(int w, int h, Rgba32? back = null) { W = w; H = h; Image = new Rgba32[w * h]; _depth = new float[w * h]; Array.Fill(Image, back ?? new Rgba32(40, 44, 56, 255)); Array.Fill(_depth, float.MaxValue); }

    private readonly record struct P(double X, double Y, double D, double U, double V, double R, double G, double B);

    private static readonly (double, double)[] Quad = [(1, 0), (0, 0), (0, 1), (1, 1)], Tri = [(0, 0), (0, 1), (1, 1)];

    /// <summary>From straight above: (x, y) at the picture's (0, H) corner, <paramref name="scale"/> pixels a unit.</summary>
    public void Map(IEnumerable<CutFace> faces, int upSign, Func<int, Rgba32[]?> pixels, double x0, double y0, double scale, double below = double.MaxValue, bool ceilings = false)
    {
        foreach (var f in faces)
        {
            double up = upSign * SceneryCutter.Up(f.Corners, f.FrontReversed);
            if (!ceilings && up <= 0.001 && !f.TwoSided || f.Corners.Min(c => c.Z) > below) continue;
            var uv = f.Corners.Length == 4 ? Quad : Tri;
            var p = f.Corners.Select((c, k) => new P((c.X - x0) * scale, H - (c.Y - y0) * scale, -c.Z, uv[k].Item1, uv[k].Item2, f.Paint[k].R, f.Paint[k].G, f.Paint[k].B)).ToArray();
            Fill(p, pixels(f.Picture), false);
        }
    }

    /// <summary>From a camera at <paramref name="eye"/> looking at <paramref name="at"/>.</summary>
    public void Look(IEnumerable<CutFace> faces, int upSign, Func<int, Rgba32[]?> pixels, Vector3f eye, Vector3f at, double fov = 0.9, bool backs = false)
    {
        double fx = at.X - eye.X, fy = at.Y - eye.Y, fz = at.Z - eye.Z, fl = Math.Sqrt(fx * fx + fy * fy + fz * fz);
        fx /= fl; fy /= fl; fz /= fl;
        // Right = forward x up; up = right x forward.
        double rx = fy, ry = -fx, rl = Math.Sqrt(rx * rx + ry * ry); if (rl < 1e-6) { rx = 1; ry = 0; rl = 1; }
        rx /= rl; ry /= rl;
        double ux = ry * fz, uy = -rx * fz, uz = rx * fy - ry * fx;
        double focal = W / 2.0 / Math.Tan(fov / 2);
        int number = -1;
        foreach (var f in faces)
        {
            number++;
            var c = f.Corners;
            // The face's own way it looks.
            double nx = 0, ny = 0, nz = 0;
            for (int k = 0; k < c.Length; k++)
            {
                var a = c[k]; var b = c[(k + 1) % c.Length];
                nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
            }
            double s = f.FrontReversed ? -upSign : upSign;
            bool behind = !f.TwoSided && (nx * (eye.X - c[0].X) + ny * (eye.Y - c[0].Y) + nz * (eye.Z - c[0].Z)) * s <= 0;
            if (behind && !backs) continue;
            _face = behind ? -2 - number : number;
            var uv = c.Length == 4 ? Quad : Tri;
            var view = c.Select((v, k) =>
            {
                double dx = v.X - eye.X, dy = v.Y - eye.Y, dz = v.Z - eye.Z;
                return new P(dx * rx + dy * ry, dx * ux + dy * uy + dz * uz, dx * fx + dy * fy + dz * fz, uv[k].Item1, uv[k].Item2, f.Paint[k].R, f.Paint[k].G, f.Paint[k].B);
            }).ToList();
            // Cut at the near plane.
            const double Near = 8;
            var kept = new List<P>();
            for (int k = 0; k < view.Count; k++)
            {
                var a = view[k]; var b = view[(k + 1) % view.Count];
                if (a.D >= Near) kept.Add(a);
                if (a.D >= Near != b.D >= Near)
                {
                    double t = (Near - a.D) / (b.D - a.D);
                    double L(double p, double q) => p + (q - p) * t;
                    kept.Add(new(L(a.X, b.X), L(a.Y, b.Y), Near, L(a.U, b.U), L(a.V, b.V), L(a.R, b.R), L(a.G, b.G), L(a.B, b.B)));
                }
            }
            if (kept.Count < 3) continue;
            Fill([.. kept.Select(p => p with { X = W / 2.0 + p.X / p.D * focal, Y = H / 2.0 - p.Y / p.D * focal })], pixels(f.Picture), true);
        }
    }

    private void Fill(P[] p, Rgba32[]? texture, bool perspective)
    {
        int size = texture == null ? 0 : (int)Math.Round(Math.Sqrt(texture.Length));
        for (int k = 1; k + 1 < p.Length; k++)
        {
            var (a, b, c) = (p[0], p[k], p[k + 1]);
            double det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(det) < 1e-9) continue;
            int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(H - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(W - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double px = x + 0.5, py = y + 0.5;
                    double l1 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / det, l2 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / det, l3 = 1 - l1 - l2;
                    if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                    double d;
                    if (perspective)
                    {
                        double w1 = l1 / a.D, w2 = l2 / b.D, w3 = l3 / c.D, sum = w1 + w2 + w3;
                        d = 1 / sum; l1 = w1 / sum; l2 = w2 / sum; l3 = w3 / sum;
                    }
                    else d = l1 * a.D + l2 * b.D + l3 * c.D;
                    int at = y * W + x;
                    if (d >= _depth[at]) continue;
                    double r = l1 * a.R + l2 * b.R + l3 * c.R, g = l1 * a.G + l2 * b.G + l3 * c.G, bl = l1 * a.B + l2 * b.B + l3 * c.B;
                    double tr = 128, tg = 128, tb = 128;
                    if (texture != null)
                    {
                        double u = l1 * a.U + l2 * b.U + l3 * c.U, v = l1 * a.V + l2 * b.V + l3 * c.V;
                        var t = texture[Math.Clamp((int)(v * size), 0, size - 1) * size + Math.Clamp((int)(u * size), 0, size - 1)];
                        if (t.A == 0) continue;
                        tr = t.R; tg = t.G; tb = t.B;
                    }
                    _depth[at] = (float)d;
                    if (Faces != null) Faces[at] = _face;
                    Image[at] = new((byte)Math.Min(255, tr * r / 128), (byte)Math.Min(255, tg * g / 128), (byte)Math.Min(255, tb * bl / 128), 255);
                }
        }
    }

    public void Dot(double x, double y, int r, Rgba32 colour)
    {
        for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++)
            {
                int px = (int)x + dx, py = (int)y + dy;
                if (px >= 0 && py >= 0 && px < W && py < H) Image[py * W + px] = colour;
            }
    }

    public void Line(double x0, double y0, double x1, double y1, Rgba32 colour, int r = 0)
    {
        double len = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
        for (int k = 0; k <= len; k++) Dot(x0 + (x1 - x0) * k / len, y0 + (y1 - y0) * k / len, r, colour);
    }

    private static readonly Dictionary<char, string> Font = new()
    {
        ['0'] = "111101101101111", ['1'] = "010110010010111", ['2'] = "111001111100111", ['3'] = "111001111001111", ['4'] = "101101111001001", ['5'] = "111100111001111", ['6'] = "111100111101111",
        ['7'] = "111001001001001", ['8'] = "111101111101111", ['9'] = "111101111001111", ['-'] = "000000111000000", [':'] = "000010000010000", ['.'] = "000000000000010", ['s'] = "111100111001111",
    };
    public void Text(double x, double y, string s, Rgba32 colour, int size = 2)
    {
        foreach (char ch in s)
        {
            if (Font.TryGetValue(ch, out var d))
                for (int r = 0; r < 5; r++) for (int c = 0; c < 3; c++)
                        if (d[r * 3 + c] == '1')
                            for (int sy = 0; sy < size; sy++) for (int sx = 0; sx < size; sx++)
                                { int px = (int)x + c * size + sx, py = (int)y + r * size + sy; if (px >= 0 && py >= 0 && px < W && py < H) Image[py * W + px] = colour; }
            x += 4 * size;
        }
    }

    public void Paste(PlacesView other, int x, int y)
    {
        for (int r = 0; r < other.H && y + r < H; r++) Array.Copy(other.Image, r * other.W, Image, (y + r) * W + x, Math.Min(other.W, W - x));
    }

    public void Save(string path) => TerrainTexturePngWriter.WriteRgbaAsync(path, W, H, Image).GetAwaiter().GetResult();
}
