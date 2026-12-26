using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>How a level runs one texture along its walls (measured from its faces, <see cref="WallBands.Measure"/>):
/// <paramref name="Length"/> units of wall, the shares of it at the top of a wall, at its foot, alone (top and foot at once)
/// and between; its band's height; the share that has the same texture beside it (a band that runs on, not a single
/// picture); how it is turned (quarter turns: 0 as stored, 2 upside down) and the share turned that way; the textures most
/// often under and over it on the same wall and the floor's over a top one (-1: none).</summary>
public sealed record WallBand(int Texture, int Length, double Top, double Foot, double Alone, double Middle, int Height, double Runs, int Turn, double TurnShare, int Under, int Over, int FloorOver);

/// <summary>The bands of a level's walls: what stands at their feet, along their tops and between. The games build a wall of
/// two to five bands of different textures; a random level's walls learn theirs from the look's own level.</summary>
public static class WallBands
{
    /// <summary>Measures them from faces with their corners top right, top left, bottom left, bottom right of the picture as
    /// stored (triangles are left out: a band is made of four-cornered faces).</summary>
    public static IReadOnlyList<WallBand> Measure(IEnumerable<(Vector3f[] Points, int Texture)> faces)
    {
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        var list = faces.ToList();
        var kinds = new char[list.Count];
        var edges = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        static ((int, int, int), (int, int, int)) Edge((int, int, int) a, (int, int, int) b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);
        for (int i = 0; i < list.Count; i++)
        {
            var p = list[i].Points;
            var n = Normal(p);
            kinds[i] = Math.Abs(n.Z) >= 0.6 ? 'f' : Math.Abs(n.Z) <= 0.45 ? 'w' : 's';
            for (int k = 0; k < p.Length; k++)
            {
                var e = Edge(Key(p[k]), Key(p[(k + 1) % p.Length]));
                if (!edges.TryGetValue(e, out var at)) edges[e] = at = [];
                at.Add(i);
            }
        }
        var of = new SortedDictionary<int, Tally>();
        for (int i = 0; i < list.Count; i++)
        {
            var (p, texture) = list[i];
            if (kinds[i] != 'w' || p.Length != 4) continue;
            var level = new List<(double Z, double Length, ((int, int, int), (int, int, int)) Edge)>();
            var upright = new List<((int, int, int), (int, int, int))>();
            for (int k = 0; k < 4; k++)
            {
                Vector3f a = p[k], b = p[(k + 1) % 4];
                double run = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)), rise = Math.Abs(a.Z - b.Z);
                if (run > 20 && run > rise) level.Add(((a.Z + b.Z) / 2, run, Edge(Key(a), Key(b)))); else if (rise > 8) upright.Add(Edge(Key(a), Key(b)));
            }
            if (level.Count < 2) continue;
            level.Sort((x, y) => x.Z.CompareTo(y.Z));
            var (low, high) = (level[0], level[^1]);
            if (high.Z - low.Z < 6) continue;
            double length = (low.Length + high.Length) / 2;
            if (!of.TryGetValue(texture, out var t)) of[texture] = t = new();
            double Mid(int j) => list[j].Points.Average(v => (double)v.Z);
            var over = edges[high.Edge].Where(j => j != i).ToList(); var under = edges[low.Edge].Where(j => j != i).ToList();
            var wallOver = over.Where(j => kinds[j] == 'w' && Mid(j) > high.Z).ToList(); var wallUnder = under.Where(j => kinds[j] == 'w' && Mid(j) < low.Z).ToList();
            t.Length += length;
            if (wallOver.Count == 0 && wallUnder.Count == 0) t.Alone += length; else if (wallOver.Count == 0) t.Top += length; else if (wallUnder.Count == 0) t.Foot += length; else t.Middle += length;
            t.Heights.Add((high.Z - low.Z, length));
            t.Turns[Turn(p)] += length;
            double share = upright.Count == 0 ? 0 : upright.Count(e => edges[e].Any(j => j != i && kinds[j] == 'w' && list[j].Texture == texture)) / (double)upright.Count;
            t.Runs += share * length;
            foreach (int j in wallOver) if (list[j].Texture != texture) t.Over[list[j].Texture] = t.Over.GetValueOrDefault(list[j].Texture) + length;
            foreach (int j in wallUnder) if (list[j].Texture != texture) t.Under[list[j].Texture] = t.Under.GetValueOrDefault(list[j].Texture) + length;
            if (wallOver.Count == 0) foreach (int j in over) if (kinds[j] == 'f') t.Floor[list[j].Texture] = t.Floor.GetValueOrDefault(list[j].Texture) + length;
        }
        static int Most(Dictionary<int, double> d) => d.Count == 0 ? -1 : d.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First().Key;
        return [.. of.Select(x =>
        {
            var t = x.Value; double half = 0; int height = 0;
            foreach (var (h, l) in t.Heights.OrderBy(h => h.Height)) { height = (int)Math.Round(h); half += l; if (half * 2 >= t.Length) break; }
            int turn = Enumerable.Range(0, 4).MaxBy(k => t.Turns[k]);
            static double R(double v) => Math.Round(v, 2);
            return new WallBand(x.Key, (int)Math.Round(t.Length), R(t.Top / t.Length), R(t.Foot / t.Length), R(t.Alone / t.Length), R(t.Middle / t.Length), height, R(t.Runs / t.Length),
                turn, R(t.Turns[turn] / t.Length), Most(t.Under), Most(t.Over), Most(t.Floor));
        })];
    }

    private sealed class Tally
    {
        public double Length, Top, Foot, Alone, Middle, Runs;
        public readonly double[] Turns = new double[4];
        public readonly List<(double Height, double Length)> Heights = [];
        public readonly Dictionary<int, double> Over = [], Under = [], Floor = [];
    }

    /// <summary>The quarter turns a wall's picture is drawn with: 0 as stored, 1 its right side up, 2 upside down, 3 its left
    /// side up. Drawn again so on a wall seen from the front with corners top right, top left, bottom left, bottom right,
    /// the picture's corner k lies on the wall's corner (k + turn) mod 4.</summary>
    internal static int Turn(Vector3f[] p)
    {
        double up = p[0].Z + p[1].Z - p[2].Z - p[3].Z, right = p[0].Z + p[3].Z - p[1].Z - p[2].Z;
        return Math.Abs(up) >= Math.Abs(right) ? up >= 0 ? 0 : 2 : right >= 0 ? 1 : 3;
    }

    private static Vector3f Normal(Vector3f[] p)
    {
        double x = 0, y = 0, z = 0;
        for (int k = 0; k < p.Length; k++)
        {
            Vector3f a = p[k], b = p[(k + 1) % p.Length];
            x += (a.Y - b.Y) * (a.Z + b.Z); y += (a.Z - b.Z) * (a.X + b.X); z += (a.X - b.X) * (a.Y + b.Y);
        }
        double l = Math.Sqrt(x * x + y * y + z * z);
        return l < 1e-9 ? default : new((float)(x / l), (float)(y / l), (float)(z / l));
    }
}
