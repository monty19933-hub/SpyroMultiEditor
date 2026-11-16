using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A map of a Spyro 2 level seen from above (one pixel per floor cell, <see cref="Spyro2ScatterFloor.Cell"/>
/// units): floors shaded by height (green where Spyro's walk reaches them, grey where it does not), water blue, sinking
/// and burning ground orange, walls dark, Spyro's start white, and objects as dots in their marker colours (gems in their
/// own colour). For research and the evidence of <see cref="Spyro2Scatter"/>.</summary>
public static class Spyro2ScatterMap
{
    public static async Task WriteAsync(string path, Spyro2ScatterSurvey survey, IEnumerable<(Vector3f Position, ColorRgba Colour, int Size)> dots, int scale = 3, CancellationToken token = default)
    {
        var floor = survey.Floor;
        var cells = floor.AllCells().ToList();
        if (cells.Count == 0) throw new InvalidDataException("The level has no floor to draw.");
        int x0 = cells.Min(c => c.X) - 4, y0 = cells.Min(c => c.Y) - 4, x1 = cells.Max(c => c.X) + 4, y1 = cells.Max(c => c.Y) + 4;
        int w = x1 - x0 + 1, h = y1 - y0 + 1;
        float lo = cells.SelectMany(c => floor.FloorsIn(c.X, c.Y)).Min(f => f.Z), hi = cells.SelectMany(c => floor.FloorsIn(c.X, c.Y)).Max(f => f.Z);
        var px = new Rgba32[w * h];
        Array.Fill(px, new Rgba32(24, 24, 28, 255));
        // North (+y) up.
        int Index(int x, int y) => (y1 - y) * w + (x - x0);
        foreach (var (x, y) in cells)
        {
            var floors = floor.FloorsIn(x, y).ToList();
            int top = floors.Count - 1;
            var f = floors[top];
            float shade = 0.35f + 0.65f * (hi > lo ? (f.Z - lo) / (hi - lo) : 0.5f);
            bool reached = Enumerable.Range(0, floors.Count).Any(i => survey.Reached(new(x, y, i)));
            Rgba32 c = f.Ground switch
            {
                Spyro2ScatterFloor.Ground.Water => new(40, 90, (byte)(120 + 100 * shade), 255),
                Spyro2ScatterFloor.Ground.Hazard => new((byte)(150 + 100 * shade), 90, 30, 255),
                Spyro2ScatterFloor.Ground.Doorway => new(170, 90, 220, 255),
                _ => reached ? new((byte)(60 * shade), (byte)(80 + 170 * shade), (byte)(60 * shade), 255) : new((byte)(150 * shade), (byte)(150 * shade), (byte)(150 * shade), 255),
            };
            if (floor.Blocked(x, y, f.Z)) c = new((byte)(c.R / 2 + 50), (byte)(c.G / 3), (byte)(c.B / 3), 255);
            px[Index(x, y)] = c;
        }
        void Dot(Vector3f p, Rgba32 c, int size)
        {
            var (cx, cy) = Spyro2ScatterFloor.CellOf(p.X, p.Y);
            for (int dx = -size; dx <= size; dx++)
                for (int dy = -size; dy <= size; dy++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < x0 || x > x1 || y < y0 || y > y1 || dx * dx + dy * dy > size * size + size) continue;
                    px[Index(x, y)] = c;
                }
        }
        foreach (var (p, c, size) in dots) Dot(p, new(c.R, c.G, c.B, 255), size);
        Dot(survey.Start, new(255, 255, 255, 255), 2);
        var big = new Rgba32[w * scale * h * scale];
        for (int y = 0; y < h * scale; y++)
            for (int x = 0; x < w * scale; x++) big[y * w * scale + x] = px[y / scale * w + x / scale];
        await TerrainTexturePngWriter.WriteRgbaAsync(path, w * scale, h * scale, big, token);
    }
}
