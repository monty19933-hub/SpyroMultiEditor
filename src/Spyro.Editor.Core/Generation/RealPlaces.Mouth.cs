using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The ground of a place where a way comes in. In its own level that ground ran out into something else: grass into the foot of
/// a rock, or into snow, on a picture that is half the one and half the other. What it ran into is cut away for the way, and the half
/// that is left was a pale band across it. There the ground goes on as the place's plain ground does.</summary>
internal static class PlaceMouth
{
    /// <summary>The place with the squares of ground laid in it when it was cut (<see cref="PlacePits.Lay"/>, all of one tone) in the picture
    /// and the paint of the floor they lie in, so they go with it whatever it is painted as afterwards.</summary>
    public static RealPlace Patched(RealPlace place)
    {
        const int Laid = -1 - (int)SurfaceRole.Ground; if (!place.Faces.Any(f => f.Picture == Laid)) return place;
        var floors = place.Faces.Where(f => f.Picture >= 0 && f.Solid && place.Roles.GetValueOrDefault(f.Picture) != TextureRole.Liquid && SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.7).ToList();
        return place.With([.. place.Faces.Select(f =>
        {
            if (f.Picture != Laid) return f;
            double x = f.Corners.Average(c => c.X), y = f.Corners.Average(c => c.Y), z = f.Corners.Average(c => c.Z);
            var by = floors.Where(g => Math.Abs(g.Corners.Average(c => c.Z) - z) < 60).Select(g => (Face: g, Off: PlaceGaps.Away(g.Corners, x, y))).OrderBy(g => g.Off).FirstOrDefault();
            if (by.Face == null || by.Off > 200) return f;
            return f with { Picture = by.Face.Picture, Paint = [.. f.Corners.Select(c => by.Face.Paint[Enumerable.Range(0, by.Face.Corners.Length).MinBy(k => Math.Pow(by.Face.Corners[k].X - c.X, 2) + Math.Pow(by.Face.Corners[k].Y - c.Y, 2))])] };
        })]);
    }

    /// <summary>Tests only: the ground as its level has it.</summary>
    [ThreadStatic] internal static bool RuleOff;

    /// <param name="used">The openings ways come to.</param>
    public static IReadOnlyList<SceneryFace> Faces(RealPlace place, IReadOnlyCollection<int> used)
    {
        if (RuleOff || used.Count == 0 || place.Rim.Length == 0) return place.Faces;
        SceneryFace[]? faces = null;
        static bool Flat(SceneryFace f) => Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) > 0.7;
        static (double, double, double) Key(Vector3f v) => (Math.Round(v.X), Math.Round(v.Y), Math.Round(v.Z));
        TextureRole Role(int picture) => place.Roles.GetValueOrDefault(picture);
        var edges = new Dictionary<((double, double, double), (double, double, double)), int>();
        foreach (var f in place.Faces)
            for (int k = 0; k < f.Corners.Length; k++)
            {
                var (a, b) = (Key(f.Corners[k]), Key(f.Corners[(k + 1) % f.Corners.Length])); var e = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                edges[e] = edges.GetValueOrDefault(e) + 1;
            }
        bool Stands(double x, double y, double z) => place.Faces.Any(f => !Flat(f) && f.Corners.Max(c => c.Z) > z + 20 && f.Corners.Min(c => c.Z) < z + 20
            && Enumerable.Range(0, f.Corners.Length).Any(k => { var (a, b) = (f.Corners[k], f.Corners[(k + 1) % f.Corners.Length]); return SpyroPlanner.SegmentDistance(x, y, a.X, a.Y, b.X, b.Y) < 24; }));
        foreach (int n in used)
        {
            var o = place.Openings[n]; List<Vector3f> line = [place.Rim[o.From].At];
            for (int k = o.From; k != o.To; ) { k = (k + 1) % place.Rim.Length; line.Add(place.Rim[k].At); }
            double Off(double x, double y) => line.Count == 1 ? Math.Sqrt((x - line[0].X) * (x - line[0].X) + (y - line[0].Y) * (y - line[0].Y))
                : Enumerable.Range(1, line.Count - 1).Min(k => SpyroPlanner.SegmentDistance(x, y, line[k - 1].X, line[k - 1].Y, line[k].X, line[k].Y));
            // The plain ground there: the picture most of the natural floor by the opening has.
            var near = place.Faces.Select((f, k) => (Face: f, k)).Where(t => Flat(t.Face) && Math.Abs(t.Face.Corners.Average(c => c.Z) - o.Middle.Z) < 80 && t.Face.Corners.Min(c => Off(c.X, c.Y)) < 400).ToList();
            var plain = near.Where(t => t.Face.Picture < 0 || Role(t.Face.Picture) == TextureRole.Ground).GroupBy(t => t.Face.Picture).OrderByDescending(g => g.Sum(t => SceneryCutter.Area(t.Face.Corners))).ThenBy(g => g.Key).FirstOrDefault();
            if (plain == null) continue;
            var ground = plain.Select(t => t.Face).ToList(); var corners = ground.SelectMany(f => f.Corners.Select((c, k) => (At: c, Paint: f.Paint[k]))).ToList(); var on = corners.Select(c => Key(c.At)).ToHashSet();
            // (one row after the other: what lies behind a face that became plain ground follows it, while it is by the edge too)
            var left = near.ToList();
            for (bool more = true; more;)
            {
                more = false;
                foreach (var t in left.ToArray()) if (Plain(t.Face, t.k)) { left.Remove(t); more = true; }
            }
            bool Plain(SceneryFace f, int k)
            {
                if (f.Picture == plain.Key || f.Picture >= 0 && Role(f.Picture) is not (TextureRole.Unknown or TextureRole.Ground or TextureRole.Edge or TextureRole.Rock)) return false;
                float low = f.Corners.Min(c => c.Z), high = f.Corners.Max(c => c.Z);
                if (high - low > 24 || !f.Corners.Any(c => on.Contains(Key(c)))) return false;
                bool open = f.Corners.Min(c => Off(c.X, c.Y)) < 30;
                for (int i = 0; i < f.Corners.Length && !open; i++)
                {
                    // (Its upper edge, or any edge of a level one, with nothing of the place left on it.)
                    var (a, b) = (f.Corners[i], f.Corners[(i + 1) % f.Corners.Length]); if (Math.Min(a.Z, b.Z) < high - 2) continue;
                    var (s, t) = (Key(a), Key(b)); open = edges[s.CompareTo(t) < 0 ? (s, t) : (t, s)] == 1 && !Stands((a.X + b.X) / 2, (a.Y + b.Y) / 2, high);
                }
                if (!open) return false;
                faces ??= [.. place.Faces];
                faces[k] = f with { Picture = plain.Key, Paint = [.. f.Corners.Select(c => corners.MinBy(g => (g.At.X - c.X) * (double)(g.At.X - c.X) + (g.At.Y - c.Y) * (double)(g.At.Y - c.Y) + 4 * (g.At.Z - c.Z) * (double)(g.At.Z - c.Z)).Paint)] };
                foreach (var c in f.Corners) on.Add(Key(c));
                return true;
            }
        }
        return faces ?? place.Faces;
    }
}
