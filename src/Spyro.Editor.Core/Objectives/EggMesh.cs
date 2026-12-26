using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Objectives;

/// <summary>A Year of the Dragon egg of fewer triangles that still looks round. The egg is a tip, rings of corners one above the
/// other and a tip; dropping whole rings keeps its round outline, and one colour at each corner lets its faces run into each other
/// (and pack as quads).</summary>
internal static class EggMesh
{
    /// <summary>The rings between the two tips, from the lowest up (null: the model is not made of rings).</summary>
    private static List<int[]>? Rings((int X, int Y, int Z)[] rest)
    {
        int low = rest.Min(v => v.Z), high = rest.Max(v => v.Z), gap = (high - low) / 32;
        List<List<int>> levels = [];
        foreach (int i in Enumerable.Range(0, rest.Length).OrderBy(i => rest[i].Z))
            if (levels.Count > 0 && rest[i].Z - rest[levels[^1][0]].Z <= gap) levels[^1].Add(i);
            else levels.Add([i]);
        if (levels.Count < 4 || levels[0].Count != 1 || levels[^1].Count != 1) return null;
        int sides = levels[1].Count;
        double Turn(int i) => Math.Atan2(rest[i].Y, rest[i].X);
        List<int[]> rings = [];
        foreach (var level in levels.Skip(1).SkipLast(1))
        {
            // Each corner's place around the ring, as in the lowest one.
            int[] ring = [.. Enumerable.Repeat(-1, sides)];
            double first = Turn(levels[1][0]);
            foreach (int i in level)
            {
                int side = (int)Math.Round((Turn(i) - first) / (2 * Math.PI / sides) + sides) % sides;
                if (ring[side] >= 0) return null;
                ring[side] = i;
            }
            if (ring.Contains(-1)) return null;
            rings.Add(ring);
        }
        return rings;
    }

    /// <summary>The egg with only the rings <paramref name="keep"/> (null: all of them), in one standing pose and its own colours
    /// (<paramref name="plain"/>: the egg without its pictures; null: it is not made of rings, or has fewer).</summary>
    internal static Spyro1Model? WithRings(Spyro1Model plain, IReadOnlyList<int>? keep = null)
    {
        var animation = plain.Animations[0];
        var rest = animation.Frames[0];
        if (Rings(rest) is not { } rings || keep != null && keep.Any(k => k >= rings.Count)) return null;
        keep ??= [.. Enumerable.Range(0, rings.Count)];
        // Each corner of the whole egg goes to the same place on the nearest ring kept.
        int[] to = [.. Enumerable.Range(0, rest.Length)];
        for (int r = 0; r < rings.Count; r++)
        {
            int nearest = keep.MinBy(k => Math.Abs(rest[rings[k][0]].Z - rest[rings[r][0]].Z));
            for (int side = 0; side < rings[r].Length; side++) to[rings[r][side]] = rings[nearest][side];
        }
        var corners = animation.Faces.SelectMany(f => f.Corners).ToLookup(c => to[c.Vertex]);
        int[] kept = [.. to.Distinct().Order()];
        var (at, colour) = (new Dictionary<int, int>(), new Dictionary<int, (byte R, byte G, byte B)>());
        foreach (int v in kept)
        {
            at[v] = at.Count;
            colour[v] = ((byte)corners[v].Average(c => c.R), (byte)corners[v].Average(c => c.G), (byte)corners[v].Average(c => c.B));
        }
        HashSet<(int, int, int)> seen = [];
        List<Spyro1Face> faces = [];
        foreach (var face in animation.Faces)
            for (int half = 0; half < face.Corners.Length - 2; half++)
            {
                // (Quads are stored as a strip.)
                var c = face.Corners;
                int[] v = [.. (c.Length == 3 ? new[] { c[0], c[1], c[2] } : half == 0 ? [c[0], c[2], c[1]] : [c[1], c[2], c[3]]).Select(x => to[x.Vertex])];
                if (v.Distinct().Count() < 3) continue;
                int[] sorted = [.. v.Order()];
                if (!seen.Add((sorted[0], sorted[1], sorted[2]))) continue;
                faces.Add(face with { Corners = [.. v.Select(x => c[0] with { Vertex = at[x], R = colour[x].R, G = colour[x].G, B = colour[x].B, U = 0, V = 0 })] });
            }
        return plain with { Animations = [animation with { Frames = [[.. kept.Select(v => rest[v])]], FrameSounds = [-1], Faces = faces }] };
    }

    /// <summary>That egg with <paramref name="sides"/> corners on every ring kept instead of its own number: the new ones lie on the
    /// same round outline, between the old ones and in the colours between theirs.</summary>
    internal static Spyro1Model? WithSides(Spyro1Model plain, IReadOnlyList<int> keep, int sides)
    {
        if (WithRings(plain, keep) is not { } model) return null;
        var animation = model.Animations[0];
        var rest = animation.Frames[0];
        if (sides < 3 || Rings(rest) is not { } rings) return null;
        var colour = animation.Faces.SelectMany(f => f.Corners).GroupBy(c => c.Vertex).ToDictionary(g => g.Key, g => g.First());
        int low = Enumerable.Range(0, rest.Length).MinBy(i => rest[i].Z), high = Enumerable.Range(0, rest.Length).MaxBy(i => rest[i].Z);
        List<(int X, int Y, int Z)> at = [rest[low]];
        List<Spyro1Corner> look = [colour[low]];
        foreach (int[] ring in rings)
        {
            double x = ring.Average(i => rest[i].X), y = ring.Average(i => rest[i].Y);
            for (int side = 0; side < sides; side++)
            {
                double place = (double)side * ring.Length / sides, part = place - Math.Floor(place);
                int a = ring[(int)place], b = ring[((int)place + 1) % ring.Length];
                double Mix(double from, double to) => from + (to - from) * part;
                double Out(int i) => Math.Sqrt(Math.Pow(rest[i].X - x, 2) + Math.Pow(rest[i].Y - y, 2));
                double dx = Mix(rest[a].X, rest[b].X) - x, dy = Mix(rest[a].Y, rest[b].Y) - y, grow = Mix(Out(a), Out(b)) / Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                at.Add(((int)Math.Round(x + dx * grow), (int)Math.Round(y + dy * grow), (int)Math.Round(Mix(rest[a].Z, rest[b].Z))));
                look.Add(colour[a] with { R = (byte)Mix(colour[a].R, colour[b].R), G = (byte)Mix(colour[a].G, colour[b].G), B = (byte)Mix(colour[a].B, colour[b].B) });
            }
        }
        at.Add(rest[high]);
        look.Add(colour[high]);
        // The faces look the same way out as the egg's own.
        (double X, double Y, double Z) middle = (at.Average(v => v.X), at.Average(v => v.Y), at.Average(v => v.Z));
        double Outward((int X, int Y, int Z) a, (int X, int Y, int Z) b, (int X, int Y, int Z) c)
        {
            double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
            return (uy * vz - uz * vy) * (a.X - middle.X) + (uz * vx - ux * vz) * (a.Y - middle.Y) + (ux * vy - uy * vx) * (a.Z - middle.Z);
        }
        var own = animation.Faces[0];
        bool positive = Outward(rest[own.Corners[0].Vertex], rest[own.Corners[1].Vertex], rest[own.Corners[2].Vertex]) > 0;
        List<Spyro1Face> faces = [];
        void Face(int a, int b, int c)
        {
            if (Outward(at[a], at[b], at[c]) > 0 != positive) (b, c) = (c, b);
            faces.Add(own with { Corners = [.. new[] { a, b, c }.Select(i => look[i] with { Vertex = i, U = 0, V = 0 })] });
        }
        for (int side = 0; side < sides; side++)
        {
            int next = (side + 1) % sides, last = 1 + sides * (rings.Count - 1);
            Face(0, 1 + side, 1 + next);
            for (int p = 1; p < last; p += sides) { Face(p + side, p + sides + side, p + next); Face(p + next, p + sides + side, p + sides + next); }
            Face(last + side, at.Count - 1, last + next);
        }
        return model with { Animations = [animation with { Frames = [[.. at]], Faces = faces }] };
    }
}
