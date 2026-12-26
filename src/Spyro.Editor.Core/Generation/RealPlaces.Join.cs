using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Two real places made one: an opening of the one stood before an opening of the other, a short passage between them in
/// the first one's own floor and walls. To the layout, the land round it and every check it is a place like any other, so Spyro goes
/// from one game's room straight into another's with no made land between.</summary>
internal static class PlaceJoin
{
    /// <summary>How long the passage is, the shortest that leaves the two clear of each other.</summary>
    private static readonly double[] Lengths = [70, 120, 180, 250, 330];
    /// <summary>The least the walls of two joined places are apart, away from the passage.</summary>
    private const double Clear = 36;
    /// <summary>The height a passage's walls have at least: more than Spyro jumps.</summary>
    private const float Wall = 180;

    /// <returns>The two as one place; null when they do not go together there.</returns>
    /// <param name="oa">The opening of the first the passage leaves by.</param>
    /// <param name="ob">The opening of the second it comes to.</param>
    /// <param name="walled">The level's land stands on walls: the passage has them too. Else the land comes down to its floor as banks.</param>
    public static RealPlace? Of(RealPlace a, int oa, RealPlace b, int ob, bool mirror, bool walled)
    {
        var pa = new PlacedPlace { Place = a }; var o = pa.Opening(oa); var q = b.Openings[ob];
        if (o.Half > 1.9 * q.Width / 2 || q.Width / 2 > 1.9 * o.Half) return null;
        // (Plain ground where the passage comes in, on both sides: what the ground ran out into there is gone.)
        a = Plain(a, oa); b = Plain(b, ob); pa = new PlacedPlace { Place = a };
        // (Turned so the two openings look at each other.)
        double ox = mirror ? -q.Dx : q.Dx, angle = Math.Atan2(-o.Dy, -o.Dx) - Math.Atan2(q.Dy, ox);
        foreach (double length in Lengths)
        {
            var pb = new PlacedPlace { Place = b, Mirror = mirror, Angle = angle }; var m = pb.Opening(ob);
            double far = Math.Max(0, o.Front) + length + Math.Max(0, m.Front);
            pb.X = Math.Round(o.X + o.Dx * far - m.X); pb.Y = Math.Round(o.Y + o.Dy * far - m.Y); pb.Z = Math.Round(o.Z - m.Z);
            if (Apart(pa, oa, pb, ob) && Make(pa, oa, pb, ob, walled) is { } made) return made;
        }
        return null;
    }

    private static RealPlace Plain(RealPlace p, int opening) { var faces = PlaceMouth.Faces(p, [opening]); return ReferenceEquals(faces, p.Faces) ? p : p.With(faces); }

    /// <summary>The rim corners an opening runs between as the place stands, the edge counter-clockwise.</summary>
    private static (int From, int To) Run(PlacedPlace p, int opening)
    {
        var o = p.Place.Openings[opening];
        return p.Mirror ? (p.Corner(o.To), p.Corner(o.From)) : (o.From, o.To);
    }

    private static bool Apart(PlacedPlace a, int oa, PlacedPlace b, int ob)
    {
        bool Off(PlacedPlace p, int opening, PlacedPlace other)
        {
            var (from, to) = Run(p, opening); int n = p.Edge.Length, wide = (to - from + n) % n;
            for (int k = 0; k < n; k++)
            {
                bool door = (k - from + n) % n <= wide; var (c, d) = (p.Edge[k], p.Edge[(k + 1) % n]);
                for (int s = 0; s < 3; s++) if (other.Sdf(c.X + (d.X - c.X) * s / 3, c.Y + (d.Y - c.Y) * s / 3) < (door ? 20 : Clear)) return false;
            }
            return true;
        }
        return Off(a, oa, b) && Off(b, ob, a);
    }

    private static RealPlace? Make(PlacedPlace a, int oa, PlacedPlace b, int ob, bool walled)
    {
        var (ra, rb) = (a.Rim, b.Rim); int na = ra.Length, nb = rb.Length;
        var (a0, a1) = Run(a, oa); var (b0, b1) = Run(b, ob);
        // The passage's four corners: by the first place on its right and its left, by the second likewise.
        var (ar, al, bl, br) = (ra[a0], ra[a1], rb[b0], rb[b1]);
        if (Crossed(ar.At, br.At, al.At, bl.At)) return null;
        var faces = new List<SceneryFace>();
        void Take(PlacedPlace p)
        {
            foreach (var f in p.Place.Faces)
            {
                var c = f.Corners.Select(p.At).ToArray();
                if (c.Distinct().Count() == c.Length && !SpyroStructures.Degenerate(c)) faces.Add(f with { Corners = c, FrontReversed = p.Mirror ? !f.FrontReversed : f.FrontReversed });
            }
        }
        Take(a); Take(b);
        var averages = Merge(a.Place.Averages, b.Place.Averages); var roles = Merge(a.Place.Roles, b.Place.Roles);
        // Its floor: the first place's own by the opening, coming to the colours of the second's by its end.
        var o = a.Opening(oa); var q = b.Opening(ob);
        if (Under(a, o.X - 60 * o.Dx, o.Y - 60 * o.Dy, o.Z) is not { } floor) return null;
        var end = Under(b, q.X - 60 * q.Dx, q.Y - 60 * q.Dy, q.Z);
        var near = floor.Paint; var there = near;
        if (end is { } e && floor.Picture >= 0 && e.Picture >= 0 && averages.TryGetValue(floor.Picture, out var own) && averages.TryGetValue(e.Picture, out var its))
            there = PlaceDealer.Shades([TextureCoherence.Drawn(its, e.Paint)], own)[0];
        else if (end is { } e2 && floor.Picture < 0 && e2.Picture < 0) there = e2.Paint;
        double ax = Math.Max(0, o.Front), width = 0, long_ = Math.Sqrt(Math.Pow(q.X - o.X, 2) + Math.Pow(q.Y - o.Y, 2));
        // (From under the first's edge to under the second's, however ragged they are.)
        double In(PlaceRim[] rim, int from, int to, double mx, double my, double dx, double dy) { double least = 0; int n = rim.Length; for (int k = from; ; k = (k + 1) % n) { least = Math.Min(least, (rim[k].At.X - mx) * dx + (rim[k].At.Y - my) * dy); if (k == to) return least; } }
        double s0 = In(ra, a0, a1, o.X, o.Y, o.Dx, o.Dy) - 14, s1 = long_ - In(rb, b0, b1, q.X, q.Y, q.Dx, q.Dy) + 14;
        if (s0 < -170 || s1 > long_ + 170) return null;
        // It runs from the first's edge to the second's and has their corners there: nothing of it lies under or over their floors (the
        // game has no depth to tell two floors apart that lie on each other, and drew both in pieces).
        static Vector3f[] Line(PlaceRim[] rim, int from, int to) { var l = new List<Vector3f>(); for (int k = from; ; k = (k + 1) % rim.Length) { l.Add(new((float)Math.Round(rim[k].At.X), (float)Math.Round(rim[k].At.Y), (float)Math.Round(rim[k].FloorZ))); if (k == to) return [.. l]; } }
        static double[] Along(Vector3f[] line) { var at = new double[line.Length]; for (int k = 1; k < line.Length; k++) at[k] = at[k - 1] + Math.Sqrt(Math.Pow(line[k].X - line[k - 1].X, 2) + Math.Pow(line[k].Y - line[k - 1].Y, 2)); double all = Math.Max(1e-6, at[^1]); for (int k = 0; k < at.Length; k++) at[k] /= all; at[^1] = 1; return at; }
        static (double X, double Y, double Z) On(Vector3f[] line, double[] at, double u) { int k = 1; while (k < line.Length - 1 && at[k] < u) k++; double t = Math.Clamp((u - at[k - 1]) / Math.Max(1e-9, at[k] - at[k - 1]), 0, 1); return (line[k - 1].X + (line[k].X - line[k - 1].X) * t, line[k - 1].Y + (line[k].Y - line[k - 1].Y) * t, line[k - 1].Z + (line[k].Z - line[k - 1].Z) * t); }
        var edgeA = Line(ra, a0, a1); var edgeB = Line(rb, b0, b1); Array.Reverse(edgeB); if (edgeA.Length < 2 || edgeB.Length < 2) return null;
        var (onA, onB) = (Along(edgeA), Along(edgeB)); double apart = 0;
        for (int k = 0; k <= 8; k++) { var (p, r) = (On(edgeA, onA, k / 8.0), On(edgeB, onB, k / 8.0)); double on = (r.X - p.X) * o.Dx + (r.Y - p.Y) * o.Dy; if (on < 4) return null; apart += on / 9; }
        width = Math.Max(o.Half, q.Half) * 2; int across = Math.Max(1, (int)Math.Round(width / 150)), along = Math.Max(1, (int)Math.Round(apart / 150));
        (double X, double Y, double Z) Side(PlaceRim p, PlaceRim r, double s)
        {
            // Along the wall from the edgeA's jamb to the second's; straight on past them.
            double u0 = (p.At.X - o.X) * o.Dx + (p.At.Y - o.Y) * o.Dy, u1 = (r.At.X - o.X) * o.Dx + (r.At.Y - o.Y) * o.Dy, t = Math.Clamp((s - u0) / Math.Max(1, u1 - u0), 0, 1), on = s - (u0 + (u1 - u0) * t);
            return (p.At.X + (r.At.X - p.At.X) * t + o.Dx * on, p.At.Y + (r.At.Y - p.At.Y) * t + o.Dy * on, p.FloorZ + (r.FloorZ - (double)p.FloorZ) * t);
        }
        // Each corner's colour: how the floor of either place looks nearest to it, so the passage meets both as they are there.
        List<(Vector3f At, ColorRgba Paint)> Floors(PlacedPlace p)
        {
            var corners = new List<(Vector3f At, ColorRgba Paint)>();
            foreach (var f in p.Place.Faces)
            {
                if (!f.Solid || f.Picture < 0 != floor.Picture < 0 || SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.7) continue;
                if (f.Picture >= 0 && (!averages.ContainsKey(f.Picture) || !averages.ContainsKey(floor.Picture))) continue;
                for (int k = 0; k < f.Corners.Length; k++) corners.Add((p.At(f.Corners[k]), f.Picture == floor.Picture || f.Picture < 0 ? f.Paint[k] : PlaceDealer.Shades([TextureCoherence.Drawn(averages[f.Picture], f.Paint[k])], averages[floor.Picture])[0]));
            }
            return corners;
        }
        var (looksA, looksB) = (Floors(a), Floors(b));
        static ColorRgba Look(List<(Vector3f At, ColorRgba Paint)> corners, (double X, double Y, double Z) to, ColorRgba plain)
        {
            double r = 0, g = 0, b = 0, all = 0;
            foreach (var (c, paint) in corners)
            {
                double d = (c.X - to.X) * (c.X - to.X) + (c.Y - to.Y) * (c.Y - to.Y) + 4 * (c.Z - to.Z) * (c.Z - to.Z); if (d > 240 * 240) continue;
                double w = 1 / ((d + 900) * (d + 900)); r += paint.R * w; g += paint.G * w; b += paint.B * w; all += w;
            }
            return all <= 0 ? plain : new((byte)Math.Round(r / all), (byte)Math.Round(g / all), (byte)Math.Round(b / all));
        }
        (Vector3f[] At, double[] U, ColorRgba[] Paint) Row(int j)
        {
            if (j == 0) return (edgeA, onA, [.. edgeA.Select(p => Look(looksA, (p.X, p.Y, p.Z), near))]);
            if (j == along) return (edgeB, onB, [.. edgeB.Select(p => Look(looksB, (p.X, p.Y, p.Z), there))]);
            double t = j / (double)along; var at = new Vector3f[across + 1]; var paint = new ColorRgba[across + 1]; var u = new double[across + 1];
            var (r0, r1, l0, l1) = (On(edgeA, onA, 0), On(edgeB, onB, 0), On(edgeA, onA, 1), On(edgeB, onB, 1));
            double sx = l0.X + (l1.X - l0.X) * t - r0.X - (r1.X - r0.X) * t, sy = l0.Y + (l1.Y - l0.Y) * t - r0.Y - (r1.Y - r0.Y) * t, wide = Math.Max(1, Math.Sqrt(sx * sx + sy * sy));
            for (int i = 0; i <= across; i++)
            {
                u[i] = i / (double)across; var (p, r) = (On(edgeA, onA, u[i]), On(edgeB, onB, u[i]));
                // (Its sides a little on under the land or the walls that stand on them.)
                double on = i == 0 ? -12 : i == across ? 12 : 0, x = p.X + (r.X - p.X) * t + sx / wide * on, y = p.Y + (r.Y - p.Y) * t + sy / wide * on, z = p.Z + (r.Z - p.Z) * t;
                bool under = false; foreach (var q in new[] { a, b }) if (q.Sdf(x, y) < 0) { z = Math.Min(z, q.FloorAt(x, y)); under = true; }
                at[i] = new((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(z - (under ? 2 : 0)));
                var (c, d) = (Look(looksA, p, near), Look(looksB, r, there)); byte M(byte v, byte w) => (byte)Math.Round(v + (w - v) * t); paint[i] = new(M(c.R, d.R), M(c.G, d.G), M(c.B, d.B));
            }
            return (at, u, paint);
        }
        for (int j = 0; j < along; j++)
        {
            var (p, r) = (Row(j), Row(j + 1));
            for (int i = 0, k = 0; i < p.At.Length - 1 || k < r.At.Length - 1;)
            {
                double pu = i < p.At.Length - 1 ? p.U[i + 1] : 9, ru = k < r.At.Length - 1 ? r.U[k + 1] : 9; bool both = Math.Abs(pu - ru) < 0.6 / across;
                Vector3f[] c; ColorRgba[] paint;
                if (both) { c = [p.At[i], r.At[k], r.At[k + 1], p.At[i + 1]]; paint = [p.Paint[i], r.Paint[k], r.Paint[k + 1], p.Paint[i + 1]]; i++; k++; }
                else if (pu < ru) { c = [p.At[i], r.At[k], p.At[i + 1]]; paint = [p.Paint[i], r.Paint[k], p.Paint[i + 1]]; i++; }
                else { c = [p.At[i], r.At[k], r.At[k + 1]]; paint = [p.Paint[i], r.Paint[k], r.Paint[k + 1]]; k++; }
                if (c.Distinct().Count() < c.Length || SpyroStructures.Degenerate(c)) continue;
                faces.Add(new(c, floor.Picture, paint, false, SceneryCutter.Up(c, false) < 0, true) { Order = 1 }); // (as the games give flat ground: FaceOrder)
            }
        }
        // One edge round the two: the first's from the passage's left round to its right, on along the passage's wall, the second's likewise.
        var rim = new List<PlaceRim>(); var fromA = new Dictionary<int, int>(); var fromB = new Dictionary<int, int>();
        PlaceRim Jamb(PlaceRim r, bool leaves) { if (!walled) return r with { At = r.At with { Z = r.FloorZ }, Top = r.FloorZ, Floor = !leaves && r.Floor }; float top = Math.Max(r.Top, r.FloorZ + Wall); return r with { At = r.At with { Z = top }, Top = top, Floor = !leaves && r.Floor }; }
        for (int k = a1; ; k = (k + 1) % na) { fromA[k] = rim.Count; rim.Add(k == a0 ? Jamb(ra[k], true) : k == a1 ? Jamb(ra[k], false) : ra[k]); if (k == a0) break; }
        for (int k = b1; ; k = (k + 1) % nb) { fromB[k] = rim.Count; rim.Add(k == b0 ? Jamb(rb[k], true) : k == b1 ? Jamb(rb[k], false) : rb[k]); if (k == b0) break; }
        // (Its edge must not cross itself, or no land can be laid round it.)
        for (int i = 0; i < rim.Count; i++)
            for (int j = i + 2; j < rim.Count; j++)
                if ((i > 0 || j < rim.Count - 1) && Crossed(rim[i].At, rim[(i + 1) % rim.Count].At, rim[j].At, rim[(j + 1) % rim.Count].At)) return null;
        // Its walls, in the first's own (the second's where the first has none).
        var walls = rim.Select((r, k) => r with { Floor = k != fromA[a0] && k != fromB[b0] }).ToArray();
        if (walled) faces.AddRange(PlaceClose.Walls(faces, walls, p => roles.GetValueOrDefault(p)));
        // Its openings: those of both but the two the passage took.
        var openings = new List<PlaceOpening>(); var of = new List<(bool First, int Opening)>();
        foreach (var (p, taken, first) in new[] { (a, oa, true), (b, ob, false) })
            for (int k = 0; k < p.Place.Openings.Count; k++)
            {
                if (k == taken) continue;
                var (from, to) = Run(p, k); var map = first ? fromA : fromB; var w = p.Opening(k);
                if (!map.TryGetValue(from, out int f) || !map.TryGetValue(to, out int t) || t < f) return null;
                // (One that looks into the other place's wall is no way out: closed, as those left over are.)
                double reach = Math.Max(0, w.Front) + PlacedPlace.Margin + 150; bool shut = false;
                foreach (var c in new[] { rim[f].At, rim[t].At, new Vector3f((float)w.X, (float)w.Y, 0) })
                {
                    Vector3f near0 = new((float)(c.X + 4 * w.Dx), (float)(c.Y + 4 * w.Dy), 0), far0 = new((float)(w.X + (c.X - w.X) * 0.8 + reach * w.Dx), (float)(w.Y + (c.Y - w.Y) * 0.8 + reach * w.Dy), 0);
                    for (int i = 0; i < rim.Count && !shut; i++) if (!(i >= f && i < t) && Crossed(near0, far0, rim[i].At, rim[(i + 1) % rim.Count].At)) shut = true;
                    if ((first ? b : a).Sdf(far0.X, far0.Y) < 200) shut = true;
                }
                if (shut) continue;
                openings.Add(new(f, t, new((float)w.X, (float)w.Y, (float)w.Z), (float)(2 * w.Half), (float)w.Dx, (float)w.Dy, (float)w.Front)); of.Add((first, k));
            }
        bool Leads((bool First, int Opening) p, (bool First, int Opening) r)
        {
            bool[][] T(bool first) => (first ? a : b).Place.Through; int Door(bool first) => first ? oa : ob;
            return p.First == r.First ? T(p.First)[p.Opening][r.Opening] : T(p.First)[p.Opening][Door(p.First)] && T(r.First)[Door(r.First)][r.Opening];
        }
        var floors = a.Place.Floor.Select(f => (At: a.At(f.At), f.Room)).Concat(b.Place.Floor.Select(f => (At: b.At(f.At), f.Room))).ToList();
        for (double s = ax + 16; s < long_ - Math.Max(0, q.Front); s += 32)
        {
            var (r, l) = (Side(ar, br, s), Side(al, bl, s)); double wide = Math.Sqrt((r.X - l.X) * (r.X - l.X) + (r.Y - l.Y) * (r.Y - l.Y)); double u = s / long_;
            for (double w = 16; w < wide; w += 32) floors.Add((new((float)(r.X + (l.X - r.X) * w / wide), (float)(r.Y + (l.Y - r.Y) * w / wide), (float)(o.Z + (q.Z - o.Z) * u)), (float)Math.Min(w, wide - w)));
        }
        // About a point of its floor near the middle of it all.
        double cx = (rim.Min(r => r.At.X) + rim.Max(r => r.At.X)) / 2, cy = (rim.Min(r => r.At.Y) + rim.Max(r => r.At.Y)) / 2;
        var middle = floors.OrderBy(f => Math.Sqrt(Math.Pow(f.At.X - cx, 2) + Math.Pow(f.At.Y - cy, 2)) + (f.Room >= 90 ? 0 : 500)).First().At;
        middle = new((float)Math.Round(middle.X), (float)Math.Round(middle.Y), (float)Math.Round(middle.Z));
        Vector3f To(Vector3f v) => new(v.X - middle.X, v.Y - middle.Y, v.Z - middle.Z);
        var parts = new List<(RealPlace, Vector3f)>();
        foreach (var p in new[] { a, b }) foreach (var (place, at) in p.Place.Parts) parts.Add((place, To(p.At(at))));
        return new RealPlace
        {
            Id = $"{a.Place.Id}/{oa}+{b.Place.Id}/{ob}{(b.Mirror ? "m" : "")}", Name = $"{a.Place.Name} and {b.Place.Name}", Game = a.Place.Game, Level = a.Place.Level, LevelName = a.Place.LevelName, Look = a.Place.Look,
            Kind = PlaceKind.Court, Thumbs = Merge(a.Place.Thumbs, b.Place.Thumbs), Averages = averages, Roles = roles, At = a.Place.At,
            Faces = [.. faces.Select(f => f with { Corners = [.. f.Corners.Select(To)] })], Rim = [.. rim.Select(r => r with { At = To(r.At), FloorZ = r.FloorZ - middle.Z, Top = r.Top - middle.Z })],
            Openings = [.. openings.Select(p => p with { Middle = To(p.Middle) })], Through = [.. of.Select(p => of.Select(r => Leads(p, r)).ToArray())],
            Floor = [.. floors.Select(f => (To(f.At), f.Room))], Radius = rim.Max(r => (float)Math.Sqrt(Math.Pow(r.At.X - middle.X, 2) + Math.Pow(r.At.Y - middle.Y, 2))), Joined = parts,
        };
    }

    private static bool Crossed(Vector3f a, Vector3f b, Vector3f c, Vector3f d)
    {
        static double Side(Vector3f p, Vector3f q, Vector3f r) => (q.X - p.X) * (double)(r.Y - p.Y) - (q.Y - p.Y) * (double)(r.X - p.X);
        return Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
    }

    /// <summary>The floor a place has at a point: the picture most of it near there is of, and its paint.</summary>
    private static (int Picture, ColorRgba Paint)? Under(PlacedPlace p, double x, double y, double z)
    {
        var by = new Dictionary<int, (double Weight, List<ColorRgba> Paint)>();
        foreach (var f in p.Place.Faces)
        {
            if (!f.Solid || SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.7) continue;
            var c = f.Corners.Select(p.At).ToArray(); double mx = c.Average(v => v.X), my = c.Average(v => v.Y), d = Math.Sqrt((mx - x) * (mx - x) + (my - y) * (my - y));
            if (d > 420 || Math.Abs(c.Average(v => v.Z) - z) > 60) continue;
            if (!by.TryGetValue(f.Picture, out var had)) had = (0, []);
            had.Paint.AddRange(f.Paint); by[f.Picture] = (had.Weight + SceneryCutter.Area(c) / Math.Pow(1 + d / 120, 2), had.Paint);
        }
        if (by.Count == 0) return null;
        var best = by.MaxBy(b => b.Value.Weight); return (best.Key, TextureCoherence.Mean(best.Value.Paint));
    }

    private static Dictionary<int, T> Merge<T>(IReadOnlyDictionary<int, T> a, IReadOnlyDictionary<int, T> b) { var to = new Dictionary<int, T>(a); foreach (var (k, v) in b) to.TryAdd(k, v); return to; }

    /// <summary>The places of a deal joined into runs of two or three where they go together: a big one with another on from it, the
    /// nearest in colour first.</summary>
    /// <param name="most">How many joins at most.</param>
    /// <param name="faces">How many faces one run may have.</param>
    public static List<RealPlace> Runs(PlaceDeal deal, LevelRandom rnd, int most, int faces, bool walled)
    {
        var left = deal.Places.ToList(); int made = 0;
        for (int tries = 0; made < most && tries < 14 && left.Count > 1; tries++)
        {
            var a = rnd.Pick<RealPlace>([.. left.Select(p => (p, p.Openings.Count == 0 ? 0.001 : p.Openings.Count + (p.Joined == null ? 1.0 : 0.5)))]);
            var others = left.Where(p => p != a && p.Openings.Count > 0 && p.Parts.Count + a.Parts.Count <= 3 && p.Faces.Count + a.Faces.Count <= faces).ToList();
            if (a.Openings.Count == 0 || others.Count == 0) continue;
            var b = rnd.Pick(others);
            // (One way out has to be left for the level.)
            if (a.Openings.Count + b.Openings.Count < 3) continue;
            int oa = rnd.Next(0, a.Openings.Count), ob = rnd.Next(0, b.Openings.Count); bool mirror = rnd.Chance(0.5);
            var key = (a, oa, b, ob, mirror, walled);
            if (!deal.Joins.TryGetValue(key, out var one)) deal.Joins[key] = one = Of(a, oa, b, ob, mirror, walled);
            if (one == null || one.Openings.Count == 0) continue;
            left.Remove(a); left.Remove(b); left.Add(one); made++;
        }
        return left;
    }
}
