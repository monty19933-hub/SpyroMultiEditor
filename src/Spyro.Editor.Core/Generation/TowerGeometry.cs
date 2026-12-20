using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Some turrets were joined to the castle that hid their back walls. A path or hilltop
/// exposes all sides. Recover only regular, solid shafts with a complete roof and a clipped base.</summary>
internal static class TowerGeometry
{
    // Sharing a grid square with a hillside forces distant geometry to shed vertices.
    // Keep a small tower intact when one spare sector can hold both its detail levels.
    public static void KeepTogether(IReadOnlyList<TerrainPiece> pieces, int[] sectors, int count, int limit)
    {
        if (count >= limit) return;
        var towers = Enumerable.Range(0, pieces.Count).Where(i => pieces[i].Tower && pieces[i].Group != null)
            .GroupBy(i => pieces[i].Group);
        int next = count;
        foreach (var group in towers)
        {
            var corners = group.SelectMany(i => pieces[i].Corners).Distinct().ToArray();
            if (2 * (corners.Length + group.Count()) > Spyro2.Spyro2TerrainCompiler.MaxFarWords ||
                corners.Max(v => v.Z) - corners.Min(v => v.Z) > Spyro2.Spyro2TerrainCompiler.MaxRise ||
                corners.Max(v => v.X) - corners.Min(v => v.X) > Spyro2.Spyro2TerrainCompiler.MaxSpan ||
                corners.Max(v => v.Y) - corners.Min(v => v.Y) > Spyro2.Spyro2TerrainCompiler.MaxSpan) continue;
            foreach (int i in group) sectors[i] = next;
            if (++next == limit) break;
        }
        if (next == count) return;
        var dense = sectors.Distinct().Order().Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        for (int i = 0; i < sectors.Length; i++) sectors[i] = dense[sectors[i]];
    }

    public static SceneryPiece Freestanding(SceneryPiece piece)
    {
        if (!piece.Reviewed || piece.Kind != SceneryKind.Tower || piece.Faces.Count < 12) return piece;
        var layers = piece.Faces.SelectMany(f => f.Corners).Distinct().GroupBy(v => v.Z).OrderBy(g => g.Key).ToArray();
        if (layers.Length < 5 || layers[^1].Count() != 1 || layers[0].Key != 0) return piece;
        int top = layers.Length - 2, n = layers[top].Count();
        if (n is < 4 or > 12 || layers[0].Count() >= n || layers[top - 1].Count() != n ||
            layers[top - 2].Count() != n || (top + 1) * n > SceneryPalette.MaxBuildingFaces) return piece;

        // Infer the axis from the eaves. Each existing corner must agree with a unique spoke
        // of a regular polygon, allowing for the original game's integer coordinates.
        float x = MathF.Round(layers[top].Average(v => v.X)), y = MathF.Round(layers[top].Average(v => v.Y));
        double Radius(Vector3f p) => Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));
        double Angle(Vector3f p) => Math.Atan2(p.Y - y, p.X - x);
        var tip = layers[^1].Single();
        if (Radius(tip) > 3) return piece;
        double step = Math.Tau / n, start = Angle(layers[top].MaxBy(v => v.X));
        var index = new Dictionary<Vector3f, (int Row, int Spoke)> { [tip] = (top + 1, 0) };
        var rings = new Vector3f[top + 1, n];
        float footprint = 0;
        for (int row = 0; row <= top; row++)
        {
            if (layers[row].Count() < 3 || layers[row].Count() > n) return piece;
            double r = layers[row].Average(Radius);
            if (r < 24) return piece;
            var used = new HashSet<int>();
            for (int i = 0; i < n; i++)
                rings[row, i] = new((float)Math.Round(r * Math.Cos(start + i * step)),
                    (float)Math.Round(r * Math.Sin(start + i * step)), layers[row].Key);
            foreach (var v in layers[row])
            {
                int i = ((int)Math.Round((Angle(v) - start) / step) % n + n) % n;
                var expected = rings[row, i];
                if (!used.Add(i) || Math.Abs(v.X - x - expected.X) > 4 || Math.Abs(v.Y - y - expected.Y) > 4) return piece;
                index[v] = (row, i);
                rings[row, i] = new(v.X - x, v.Y - y, v.Z);
            }
            for (int i = 0; i < n; i++)
            {
                var p = rings[row, i];
                float distance = MathF.Sqrt(p.X * p.X + p.Y * p.Y);
                if (distance > piece.Radius) return piece;
                if (row == 0) footprint = Math.Max(footprint, distance);
            }
        }

        // Require consecutive sides between adjacent rings. Reject holes in the base that
        // could be doorways, non-solid detail, cross-braces, duplicate panels and open roofs.
        var panels = new Dictionary<(int Row, int Side), SceneryFace>();
        foreach (var face in piece.Faces)
        {
            var ids = face.Corners.Select(v => index[v]).ToArray();
            if (ids.Length is < 3 or > 4 || ids.Distinct().Count() != ids.Length) return piece;
            int row = ids.Min(v => v.Row);
            if (row > top || ids.Max(v => v.Row) != row + 1 ||
                (row == top ? ids.Length != 3 : ids.Length != 4 || !face.Solid)) return piece;
            var sides = ids.Where(v => v.Row <= top).Select(v => v.Spoke).Distinct().ToArray();
            if (sides.Length != 2) return piece;
            int side = (sides[0] + 1) % n == sides[1] ? sides[0] : sides[1];
            if (!sides.Contains((side + 1) % n) || !panels.TryAdd((row, side), face)) return piece;
            if (row < top && (ids[0].Row == ids[2].Row || ids[0].Spoke == ids[2].Spoke ||
                              ids[1].Row == ids[3].Row || ids[1].Spoke == ids[3].Spoke)) return piece;
        }
        bool Has(int row, int side) => panels.ContainsKey((row, side));
        int remaining = Enumerable.Range(0, n).Count(i => Has(0, i));
        if (remaining < 2 || remaining > n / 2 ||
            Enumerable.Range(0, n).Count(i => Has(0, i) && !Has(0, (i + 1) % n)) != 1) return piece;

        // Rotate a neighbour from the same course, including its corner order, paint, material
        // and collision winding. Keep the original faces in order and the shared library intact.
        var faces = piece.Faces.Select(f => f with
        {
            Corners = [.. f.Corners.Select(v => new Vector3f(v.X - x, v.Y - y, v.Z))]
        }).ToList();
        for (int row = 0; row <= top; row++)
        {
            var present = Enumerable.Range(0, n).Where(i => Has(row, i)).ToArray();
            if (present.Length < 2 || row >= top - 1 && present.Length != n) return piece;
            for (int i = 0; i < n; i++)
            {
                if (Has(row, i)) continue;
                int src = present.MinBy(j => Math.Min(Math.Abs(i - j), n - Math.Abs(i - j)));
                var face = panels[(row, src)];
                faces.Add(face with { Corners = [.. face.Corners.Select(v =>
                    rings[index[v].Row, (index[v].Spoke + i - src + n) % n])] });
            }
        }
        return piece with { Faces = faces, Trunk = Math.Max(footprint, piece.Trunk),
            HalfWidth = Math.Max(footprint, piece.HalfWidth), HalfDepth = Math.Max(footprint, piece.HalfDepth) };
    }
}
