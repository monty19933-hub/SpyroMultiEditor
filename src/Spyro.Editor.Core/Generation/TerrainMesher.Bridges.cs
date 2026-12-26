using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>What lies under one of the games' own bridges (2026-12-26). The sheet's cells under a made bridge are the bridge's own:
/// a solid slab down to the water. Where one of the games' bridges takes its place (<see cref="RealBridges"/>) those cells went with
/// it and nothing lay there: the sky showed in the water on both sides of the deck, and Spyro could fall through. They are what lies
/// beside them now (the sea, a river, a lake with its bed, a chasm's floor), with a bank up to the land where the made bridge
/// met it.</summary>
internal sealed partial class TerrainMesher
{
    /// <summary>Tests: nothing is laid under the games' bridges, as before 2026-12-26.</summary>
    [ThreadStatic] internal static bool OpenUnderBridges;

    /// <summary>The faces for the ground under <paramref name="bridges"/>, whose faces <paramref name="gone"/> (of
    /// <paramref name="pieces"/>) are about to be taken out (those as high as the land all round them stay: they leave
    /// <paramref name="gone"/>); the sea's bed beside them is laid deeper, as open water has it. None in the sky (nothing lies
    /// beside a bridge there).</summary>
    internal List<TerrainPiece> UnderBridges(IReadOnlyCollection<int> bridges, HashSet<int> gone, List<TerrainPiece> pieces)
    {
        var under = new List<TerrainPiece>();
        if (OpenUnderBridges || _plan.Kind == EnclosureKind.Sky) return under;
        static (int, int) Key(Vector3f v) => ((int)v.X, (int)v.Y);
        var cells = gone.Where(i => !pieces[i].Wall && Up(pieces[i].Corners) > 0.5 && pieces[i].Role != SurfaceRole.Ceiling).Order().ToList();
        if (cells.Count == 0) return under;
        // The floors beside: by the edge they share, each in its own direction.
        var spots = cells.SelectMany(i => pieces[i].Corners.Select(Key)).ToHashSet();
        var beside = new Dictionary<((int, int), (int, int)), int>();
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (gone.Contains(i) || p.Wall || p.Group != null || p.Scenery != null || p.Layer is TerrainPlan.Bed or TerrainPlan.SeaRim or TerrainPlan.None || p.Role is SurfaceRole.Ceiling or SurfaceRole.Underside || Up(p.Corners) <= 0) continue;
            for (int k = 0; k < p.Corners.Length; k++)
            {
                var (a, b) = (Key(p.Corners[k]), Key(p.Corners[(k + 1) % p.Corners.Length]));
                if (spots.Contains(a) && spots.Contains(b)) beside[(a, b)] = i;
            }
        }
        // Cells that touch are one stretch; each stretch is the lower floor most of its edges meet.
        var byEdge = new Dictionary<((int, int), (int, int)), int>();
        foreach (int i in cells) for (int k = 0; k < pieces[i].Corners.Length; k++) byEdge[(Key(pieces[i].Corners[k]), Key(pieces[i].Corners[(k + 1) % pieces[i].Corners.Length]))] = i;
        var left = cells.ToHashSet(); var sea = new List<Vector3f[]>();
        while (left.Count > 0)
        {
            var stretch = new List<int>(); var queue = new Queue<int>(); int first = left.Min(); left.Remove(first); queue.Enqueue(first);
            var lower = new Dictionary<int, (double Length, int Like)>(); var known = new Dictionary<(int, int), float>();
            while (queue.TryDequeue(out int i))
            {
                stretch.Add(i); var c = pieces[i].Corners;
                for (int k = 0; k < c.Length; k++)
                {
                    var (a, b) = (c[k], c[(k + 1) % c.Length]); var back = (Key(b), Key(a));
                    if (byEdge.TryGetValue(back, out int next) && left.Remove(next)) queue.Enqueue(next);
                    if (!beside.TryGetValue(back, out int other)) continue;
                    var p = pieces[other]; float za = p.Corners.First(v => Key(v) == Key(a)).Z, zb = p.Corners.First(v => Key(v) == Key(b)).Z;
                    if (a.Z + b.Z - za - zb < 32) continue; // (16 lower on the whole)
                    double length = Math.Sqrt((b.X - a.X) * (double)(b.X - a.X) + (b.Y - a.Y) * (double)(b.Y - a.Y)); var had = lower.GetValueOrDefault(p.Layer);
                    lower[p.Layer] = (had.Length + length, had.Length > 0 ? had.Like : other);
                }
            }
            // (As high as all beside it: it is land the bridge ends on, and stays.)
            if (lower.Count == 0) { gone.ExceptWith(stretch); continue; }
            var (layer, (_, like)) = lower.OrderByDescending(l => l.Value.Length).ThenBy(l => l.Key).First(); var ground = pieces[like];
            foreach (var ((a, b), i) in beside) if (pieces[i].Layer == layer) foreach (var v in pieces[i].Corners) known[Key(v)] = v.Z;
            Vector3f Down(Vector3f v) => new(v.X, v.Y, known.TryGetValue(Key(v), out float z) ? z : (float)Math.Round(_plan.Height(layer, v.X, v.Y)));
            foreach (int i in stretch)
            {
                var c = pieces[i].Corners; Vector3f[] low = [.. c.Select(Down)];
                if (Clean(low, ground.Role, [.. low.Select(v => _plan.Light(layer, v.X, v.Y))], ground.Kind, layer, false) is not { } piece) continue;
                under.Add(piece with { Natural = ground.Natural, TwoSided = ground.TwoSided, Order = ground.Order });
                if (layer == TerrainPlan.Sea && _plan.SeaDepth > 0) sea.Add(low);
                else if (layer >= 0 && _plan.Zones[layer].IsLake && Bed([.. low.Select(v => new Vector3f(v.X, v.Y, (float)Math.Round(_plan.BedAt(layer, v.X, v.Y))))], _plan.Zones[layer].Z, _plan.Zones[layer].Depth,
                    _plan.Coast || _plan.Kind == EnclosureKind.Sea ? SurfaceRole.Sand : SurfaceRole.Dirt) is { } bed) under.Add(bed);
                // A bank where the land beside stands higher (up to the bridge's own height: over that its wall stands already).
                for (int k = 0; k < c.Length; k++)
                {
                    var (a, b) = (c[k], c[(k + 1) % c.Length]);
                    if (byEdge.ContainsKey((Key(b), Key(a))) || !beside.TryGetValue((Key(b), Key(a)), out int other)) continue;
                    var p = pieces[other]; float za = Math.Min(a.Z, p.Corners.First(v => Key(v) == Key(a)).Z), zb = Math.Min(b.Z, p.Corners.First(v => Key(v) == Key(b)).Z); var (la, lb) = (Down(a), Down(b));
                    if (za < la.Z || zb < lb.Z || za - la.Z + zb - lb.Z < 2) continue;
                    int high = bridges.Contains(p.Layer) ? _plan.Zones.FirstOrDefault(z => z.Kind is "room" or "path" && z.Sdf((a.X + b.X) / 2, (a.Y + b.Y) / 2, _plan.Noise) < 8)?.Id ?? TerrainPlan.Fill : p.Layer;
                    // (Said to be far away, as what lies close under the water is: the deck ends on this bank, and it was painted over the deck.)
                    under.AddRange(WallBands(layer, high, la, lb, new(a.X, a.Y, za), new(b.X, b.Y, zb)).Select(w => w with { Order = UnderWater }));
                }
            }
        }
        if (sea.Count == 0) return under;
        // The sea's bed rose to the made bridge as to a shore: it runs on under this one.
        var beds = Enumerable.Range(0, pieces.Count).Where(i => pieces[i].Layer == TerrainPlan.Bed && pieces[i].Corners.All(v => Math.Abs(v.Z - _plan.SeaBedAt(v.X, v.Y)) <= 3)).ToList();
        _plan.Spanned.UnionWith(bridges);
        Vector3f Deep(Vector3f v) => new(v.X, v.Y, (float)Math.Round(_plan.SeaBedAt(v.X, v.Y)));
        foreach (int i in beds)
        {
            Vector3f[] deeper = [.. pieces[i].Corners.Select(Deep)];
            if (deeper.Zip(pieces[i].Corners).Any(q => q.First.Z < q.Second.Z - 1) && Bed(deeper, _plan.SeaLevel, _plan.SeaDepth, SurfaceRole.Sand) is { } bed) pieces[i] = bed;
        }
        foreach (var low in sea) if (Bed([.. low.Select(Deep)], _plan.SeaLevel, _plan.SeaDepth, SurfaceRole.Sand) is { } bed) under.Add(bed);
        return under;
    }
}
