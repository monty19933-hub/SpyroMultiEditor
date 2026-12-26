using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.RandomLevelSmoke;

/// <summary><c>--pits &lt;level.scene.json&gt;...</c>: ground Spyro can get to from a level's start and never leave (no disc). He walks, slides
/// where it is steep, and takes a held jump (70 up, 112 across; no glide), over every solid face on a grid of 16, all layers. A liquid
/// ends it: its own rules hold there. Played in the emulator (2026-12-22): right at 12 of 13 places; into the 13th he never came, he fell in the sea beside it.</summary>
internal static class PitLab
{
    /// <summary>The grid, how many of its cells a held jump takes him across and how high (a little under what was measured), and how level ground is that he stands on (30 degrees).</summary>
    private const int Cell = 16, Across = 7; private const double Rise = 70, Stands = 0.87;

    /// <summary>A pit: the lowest point he rests at, how many cells he can rest on, the level ground nearest to it that he falls in from (more than 40 above), and how many of the ways he moves lead in.</summary>
    internal sealed record Pit(Vector3f Bed, int Cells, Vector3f? From, int Ways);

    private readonly record struct Top(double Z, double Level, bool Liquid);

    public static int Run(string[] files)
    {
        int levels = 0, with = 0;
        foreach (string file in files)
        {
            var scene = SceneDocument.Read(file); var pits = Find(scene, out int reached); levels++; if (pits.Any(p => p.Cells > 1)) with++;
            Console.WriteLine($"{Path.GetFileName(file)}: {scene.Name}, {reached} cells reached, {pits.Count} pits, {pits.Count(p => p.Cells > 1)} of more than one cell");
            foreach (var p in pits.OrderByDescending(p => p.Cells).Take(8)) Console.WriteLine($"   at {p.Bed.X:0},{p.Bed.Y:0},{p.Bed.Z:0}: {p.Cells} cells, {p.Ways} ways in{(p.From is { } f ? $", from {f.X:0},{f.Y:0},{f.Z:0}" : "")}");
        }
        Console.WriteLine($"{with} of {levels} levels have a pit of more than one cell (one cell is mostly the grid's own roughness)");
        return 0;
    }

    public static List<Pit> Find(SceneDocument scene, out int reached)
    {
        var land = Land(scene); reached = 0; (int I, int J, int K)? first = null; double best = double.MaxValue; var start = scene.Spawn;
        int si = (int)Math.Round(start.X / Cell), sj = (int)Math.Round(start.Y / Cell);
        for (int i = si - 7; i <= si + 7; i++) for (int j = sj - 7; j <= sj + 7; j++)
        {
            int k = Under(land, (i, j), start.Z + 40); if (k < 0) continue; var t = land[(i, j)][k]; if (Math.Abs(t.Z - start.Z) > 60 || t.Level < 0.9 || t.Liquid) continue;
            double d = (i - si) * (i - si) + (j - sj) * (j - sj); if (d < best) { best = d; first = (i, j, k); }
        }
        if (first is not { } from) throw new InvalidDataException("There is no ground at the level's start.");
        // Everywhere he can get to, and which of it leads back to the start or into a liquid.
        var id = new Dictionary<(int, int, int), int> { [from] = 0 }; var all = new List<(int I, int J, int K)> { from }; var rests = new List<bool>(); var ways = new List<(int From, int To)>();
        for (int n = 0; n < all.Count; n++)
        {
            var moves = Moves(land, all[n], out bool rest); rests.Add(rest);
            foreach (var m in moves.Distinct()) { if (!id.TryGetValue(m, out int to)) { id[m] = to = all.Count; all.Add(m); } ways.Add((n, to)); }
        }
        reached = all.Count; var into = ways.ToLookup(w => w.To, w => w.From); var leaves = new bool[all.Count]; var on = new Queue<int>();
        Top At(int n) => land[(all[n].I, all[n].J)][all[n].K];
        for (int n = 0; n < all.Count; n++) if (n == 0 || At(n).Liquid) { leaves[n] = true; on.Enqueue(n); }
        while (on.TryDequeue(out int q)) foreach (int n in into[q]) if (!leaves[n]) { leaves[n] = true; on.Enqueue(n); }
        // The cells beside one another are one pit.
        var pits = new List<Pit>(); var seen = new HashSet<int>();
        for (int n = 0; n < all.Count; n++)
        {
            if (leaves[n] || !seen.Add(n)) continue; var pit = new List<int> { n };
            for (int q = 0; q < pit.Count; q++) foreach (var (x, y) in Beside)
            {
                var c = (all[pit[q]].I + x, all[pit[q]].J + y); if (!land.TryGetValue(c, out var tops)) continue;
                for (int k = 0; k < tops.Count; k++) if (id.TryGetValue((c.Item1, c.Item2, k), out int m) && !leaves[m] && Math.Abs(tops[k].Z - At(pit[q]).Z) < 40 && seen.Add(m)) pit.Add(m);
            }
            var beds = pit.Where(m => rests[m]).ToList(); if (beds.Count == 0) continue;
            int low = beds.MinBy(m => At(m).Z), count = 0; Vector3f? lip = null; double near = double.MaxValue;
            foreach (int m in pit) foreach (int b in into[m]) if (leaves[b])
            {
                count++; double x = all[b].I - all[m].I, y = all[b].J - all[m].J, d = x * x + y * y; if (At(b).Level < Stands || At(b).Z - At(m).Z <= 40 || d >= near) continue;
                near = d; lip = new(all[b].I * Cell, all[b].J * Cell, (float)At(b).Z);
            }
            pits.Add(new(new(all[low].I * Cell, all[low].J * Cell, (float)At(low).Z), beds.Count, lip, count));
        }
        return pits;
    }

    /// <summary>The solid faces and the liquids by cell, the highest first.</summary>
    private static Dictionary<(int I, int J), List<Top>> Land(SceneDocument scene)
    {
        var land = new Dictionary<(int I, int J), List<Top>>();
        foreach (var s in scene.Surfaces)
        {
            bool liquid = s.Kind != null; if (s.NoCollision && !liquid) continue;
            for (int t = 2; t < s.Vertices.Length; t++)
            {
                var (a, b, c) = (s.Vertices[0], s.Vertices[t - 1], s.Vertices[t]);
                double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z, det = ux * vy - uy * vx; if (Math.Abs(det) < 1e-6) continue;
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, level = Math.Abs(det) / Math.Sqrt(nx * nx + ny * ny + det * det);
                int From(double p, double q, double r) => (int)Math.Ceiling(Math.Min(p, Math.Min(q, r)) / Cell - 0.001); int To(double p, double q, double r) => (int)Math.Floor(Math.Max(p, Math.Max(q, r)) / Cell + 0.001);
                for (int i = From(a.X, b.X, c.X); i <= To(a.X, b.X, c.X); i++) for (int j = From(a.Y, b.Y, c.Y); j <= To(a.Y, b.Y, c.Y); j++)
                {
                    double x = i * Cell - a.X, y = j * Cell - a.Y, u = (x * vy - y * vx) / det, v = (ux * y - uy * x) / det; if (u < -0.001 || v < -0.001 || u + v > 1.001) continue;
                    if (!land.TryGetValue((i, j), out var tops)) land[(i, j)] = tops = [];
                    tops.Add(new(a.Z + u * uz + v * vz, level, liquid));
                }
            }
        }
        foreach (var tops in land.Values)
        {
            tops.Sort((a, b) => b.Z != a.Z ? b.Z.CompareTo(a.Z) : b.Level.CompareTo(a.Level)); int kept = 1;
            for (int k = 1; k < tops.Count; k++) if (tops[kept - 1].Z - tops[k].Z >= 3) tops[kept++] = tops[k];
            tops.RemoveRange(kept, tops.Count - kept);
        }
        return land;
    }

    /// <summary>The highest ground of a cell that is not above a height (-1: none).</summary>
    private static int Under(Dictionary<(int I, int J), List<Top>> land, (int, int) c, double z)
    {
        if (land.TryGetValue(c, out var tops)) for (int k = 0; k < tops.Count; k++) if (tops[k].Z <= z) return k;
        return -1;
    }

    private static readonly (int X, int Y)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>Where he can go from where he is: walking, or sliding where it is steep; and where he comes to rest, a held jump.</summary>
    private static List<(int I, int J, int K)> Moves(Dictionary<(int I, int J), List<Top>> land, (int I, int J, int K) at, out bool rests)
    {
        var to = new List<(int, int, int)>(); var here = land[(at.I, at.J)][at.K]; rests = false; if (here.Liquid) return to;
        bool steep = here.Level < Stands; double fall = 0; (int, int, int) slide = default;
        foreach (var (x, y) in Beside)
        {
            var c = (at.I + x, at.J + y); int k = Under(land, c, here.Z + 30); if (k < 0) continue; double rise = land[c][k].Z - here.Z, far = Cell * Math.Sqrt(x * x + y * y);
            // (The foot of a bank over there, not the ground under it.)
            if (rise < -60 && land[c].Any(t => t.Z > here.Z + 30 && t.Z < here.Z + 60)) continue;
            if (steep) { if (rise < -0.3 * far && rise / far < fall) { fall = rise / far; slide = (c.Item1, c.Item2, k); } }
            else if (rise <= 0.47 * far) to.Add((c.Item1, c.Item2, k));
        }
        if (steep && fall < 0) return [slide];
        rests = true;
        for (int r = 0; r < 16; r++)
            for (int s = 2; s <= Across; s++)
            {
                var c = (at.I + (int)Math.Round(Math.Cos(r * Math.PI / 8) * s), at.J + (int)Math.Round(Math.Sin(r * Math.PI / 8) * s)); if (!land.ContainsKey(c)) continue;
                int k = Under(land, c, here.Z + 150);
                // (Ground that is higher than he jumps: a cliff. On a steep bank he lands and slides.)
                if (k < 0 || land[c][k].Z > here.Z + Rise) break;
                to.Add((c.Item1, c.Item2, k));
            }
        return to;
    }
}
