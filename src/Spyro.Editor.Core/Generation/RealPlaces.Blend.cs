using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The light of a level's real places and of the made land round them brought together: each place keeps its own
/// painted light, as a whole half way to the land's brightness, and the land beside it comes to its floor's colour where
/// the two meet, so no edge shows where the one ends and the other begins.</summary>
internal static class PlaceBlend
{
    /// <summary>How far from a place's edge the land's colour is its own again.</summary>
    private const double Reach = 480;
    /// <summary>How far from a place's edge faces of different pictures (grass, a path) still have the same colour where they meet:
    /// all of it up to <see cref="Reach"/>, none this far out.</summary>
    private const double Shared = 800;
    /// <summary>Tests only: the rule before, each picture's colour carried by itself.</summary>
    [ThreadStatic] internal static bool RuleOff;
    /// <summary>This thread's last <see cref="Carry"/>: how many corners near a place are shared by made ground of different pictures,
    /// and how far apart the pictures look there on average, before and after.</summary>
    [ThreadStatic] internal static (int Corners, double Before, double After) Last;

    internal readonly record struct Tone(double R, double G, double B)
    {
        public double Light => 0.3 * R + 0.59 * G + 0.11 * B;
        public static Tone Of(ColorRgba texture, ColorRgba paint) => new(texture.R * paint.R / 128.0, texture.G * paint.G / 128.0, texture.B * paint.B / 128.0);
        public Tone Times(double k) => new(R * k, G * k, B * k);
        public Tone To(Tone t, double u) => new(R + (t.R - R) * u, G + (t.G - G) * u, B + (t.B - B) * u);
        private (double Hue, double Strong) Colour
        {
            get
            {
                double most = Math.Max(R, Math.Max(G, B)), least = Math.Min(R, Math.Min(G, B)), span = most - least;
                if (span < 1e-6) return (0, 0);
                double hue = most == R ? (G - B) / span : most == G ? 2 + (B - R) / span : 4 + (R - G) / span;
                return (hue * 60, span / Math.Max(1, most));
            }
        }
        /// <summary>Whether two colours are of a kind however bright they are (1: grass and grass; 0: grass and brick).</summary>
        public double Alike(Tone t)
        {
            var (a, s) = Colour; var (b, u) = t.Colour;
            double apart = Math.Abs(a - b) % 360; if (apart > 180) apart = 360 - apart;
            double pale = 1 - Smooth((Math.Max(s, u) - 0.15) / 0.15);
            return Math.Max(pale, Smooth(1 - (apart - 25) / 35) * Smooth((Math.Min(s, u) - 0.1) / 0.2));
        }
    }

    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
    internal static byte Shade(double v) => (byte)Math.Clamp((int)Math.Round(v / 4) * 4, 8, 252);

    /// <param name="shown">Each face's texture's average colour (null: not known, the face keeps its colours).</param>
    /// <param name="distant">A face's colours far off, from its colours near by.</param>
    public static void Carry(List<AuthoredSurface> surfaces, IReadOnlyList<TerrainPiece> pieces, IReadOnlyList<ColorRgba?> shown, TerrainPlan plan,
        Func<ColorRgba[], AuthoredMaterial?, ColorRgba[]?> distant)
    {
        var places = plan.Zones.Where(z => z.Place != null).ToDictionary(z => z.Id, z => z.Place!);
        if (places.Count == 0) return;
        bool Mine(TerrainPiece p) => (p.Scenery != null || p.Drawn) && places.ContainsKey(p.Layer);
        bool Land(TerrainPiece p) => p.Scenery == null && !p.Drawn && p.Texture == null && p.Group == null && p.Kind == null;
        static bool Flat(TerrainPiece p) => Math.Abs(SceneryCutter.Up(p.Corners, p.FrontReversed)) > 0.7;
        void Set(int k, ColorRgba[] near)
        {
            surfaces[k] = surfaces[k] with
            {
                NearColors = near, Color = new((byte)near.Average(c => c.R), (byte)near.Average(c => c.G), (byte)near.Average(c => c.B)), DistantColors = distant(near, surfaces[k].Material), FarColors = surfaces[k].FarColors != null ? near : null,
            };
        }
        Tone? Mean(Func<TerrainPiece, bool> which)
        {
            double sum = 0; var all = new Tone();
            for (int k = 0; k < pieces.Count; k++)
            {
                if (shown[k] is not { } texture || surfaces[k].NearColors is not { } near || !which(pieces[k]) || !Flat(pieces[k])) continue;
                double area = SceneryCutter.Area(pieces[k].Corners) / near.Length;
                foreach (var c in near) { var t = Tone.Of(texture, c); all = new(all.R + t.R * area, all.G + t.G * area, all.B + t.B * area); sum += area; }
            }
            return sum <= 0 ? null : all.Times(1 / sum);
        }
        // Each place's light as a whole, half way to the land's.
        if (Mean(p => Land(p) && (p.Layer >= 0 || p.Layer == TerrainPlan.Fill)) is { } land)
            foreach (int zone in places.Keys)
            {
                if (Mean(p => p.Layer == zone && Mine(p)) is not { } own) continue;
                double by = Math.Clamp(Math.Sqrt(Math.Max(8, land.Light) / Math.Max(8, own.Light)), 0.7, 1.4);
                for (int k = 0; k < pieces.Count; k++)
                {
                    if (pieces[k].Layer != zone || !Mine(pieces[k]) || surfaces[k].NearColors is not { } near) continue;
                    // Its ground of the land's own kind (grass beside grass) comes half way to the land's colour too.
                    double r = by, g = by, b = by;
                    if (Flat(pieces[k]) && shown[k] is { } texture && Tone.Of(texture, new(128, 128, 128)) is var plain && land.Alike(plain) is > 0.05 and var alike)
                    {
                        double light = land.Light / Math.Max(4, plain.Light);
                        double To(double wanted, double has) => 1 + (Math.Clamp(Math.Sqrt(Math.Max(6, wanted) / Math.Max(6, has * light)), 0.6, 1.5) - 1) * alike;
                        r *= To(land.R, plain.R); g *= To(land.G, plain.G); b *= To(land.B, plain.B);
                    }
                    Set(k, [.. near.Select(c => new ColorRgba(Shade(c.R * r), Shade(c.G * g), Shade(c.B * b), c.A))]);
                }
            }
        // The places' floors where they end: how they look there.
        var ends = new Dictionary<(int, int), List<(Vector3f At, Tone Look)>>();
        foreach (var (zone, place) in places)
        {
            var rim = place.Rim;
            var corners = new HashSet<(int, int)>(rim.Select(r => ((int)Math.Round(r.At.X), (int)Math.Round(r.At.Y))));
            for (int k = 0; k < pieces.Count; k++)
            {
                if (pieces[k].Layer != zone || !Mine(pieces[k]) || !Flat(pieces[k]) || shown[k] is not { } texture || surfaces[k].NearColors is not { } near) continue;
                for (int i = 0; i < near.Length; i++)
                {
                    var c = pieces[k].Corners[i];
                    if (!corners.Contains(((int)Math.Round(c.X), (int)Math.Round(c.Y)))) continue;
                    var key = ((int)Math.Floor(c.X / Reach), (int)Math.Floor(c.Y / Reach));
                    if (!ends.TryGetValue(key, out var l)) ends[key] = l = [];
                    l.Add((c, Tone.Of(texture, near[i])));
                }
            }
        }
        if (ends.Count == 0) return;
        for (int k = 0; k < pieces.Count; k++)
        {
            if (!Land(pieces[k]) || pieces[k].Wall || shown[k] is not { } texture || surfaces[k].NearColors is not { } near) continue;
            ColorRgba[]? made = null;
            for (int i = 0; i < near.Length; i++)
            {
                var at = pieces[k].Corners[i];
                int cx = (int)Math.Floor(at.X / Reach), cy = (int)Math.Floor(at.Y / Reach);
                double nearest = double.MaxValue, weights = 0; var sum = new Tone();
                for (int x = cx - 1; x <= cx + 1; x++) for (int y = cy - 1; y <= cy + 1; y++)
                    foreach (var (c, look) in ends.GetValueOrDefault((x, y)) ?? [])
                    {
                        // (Something higher or lower is further off.)
                        double d2 = (c.X - at.X) * (c.X - at.X) + (c.Y - at.Y) * (c.Y - at.Y) + 4 * (c.Z - at.Z) * (c.Z - at.Z);
                        if (d2 > Reach * Reach) continue;
                        nearest = Math.Min(nearest, d2);
                        double w = 1 / ((d2 + 1600) * (d2 + 1600));
                        sum = new(sum.R + look.R * w, sum.G + look.G * w, sum.B + look.B * w); weights += w;
                    }
                if (weights <= 0) continue;
                var there = sum.Times(1 / weights); var own = Tone.Of(texture, near[i]);
                double close = Smooth(1 - Math.Sqrt(nearest) / Reach), alike = there.Alike(own);
                // Of another stuff (paving beside grass), only how light it is comes over.
                var light = own.Times(Math.Clamp(there.Light / Math.Max(4, own.Light), 0.62, 1.6));
                var want = own.To(light.To(there, alike), close);
                static double By(double wanted, byte average) => wanted * 128 / Math.Max((byte)6, average);
                made ??= [.. near];
                made[i] = new(Shade(By(want.R, texture.R)), Shade(By(want.G, texture.G)), Shade(By(want.B, texture.B)), near[i].A);
            }
            if (made != null) Set(k, made);
        }
        static double By2(double wanted, byte average) => wanted * 128 / Math.Max((byte)6, average);
        ColorRgba Painted(Tone want, ColorRgba texture, byte a) => new(Shade(By2(want.R, texture.R)), Shade(By2(want.G, texture.G)), Shade(By2(want.B, texture.B)), a);
        // Where two faces of made ground with different pictures meet, both come to one colour there, so grass and path run into each
        // other over a square instead of ending at a line.
        var level = Enumerable.Range(0, pieces.Count).Where(k => Land(pieces[k]) && !pieces[k].Wall && !pieces[k].Patch && Flat(pieces[k]) && shown[k] != null && surfaces[k].NearColors != null).ToList();
        var meet = new Dictionary<(int, int, int), List<(int Piece, int Corner, Tone Look)>>();
        foreach (int k in level)
            for (int i = 0; i < surfaces[k].NearColors!.Length; i++)
            {
                var c = pieces[k].Corners[i]; var key = ((int)Math.Round(c.X), (int)Math.Round(c.Y), (int)Math.Round(c.Z));
                if (!meet.TryGetValue(key, out var l)) meet[key] = l = [];
                l.Add((k, i, Tone.Of(shown[k]!.Value, surfaces[k].NearColors![i])));
            }
        double Apart(out int corners)
        {
            double sum = 0; corners = 0;
            foreach (var ((x, y, _), l) in meet)
            {
                if (l.Select(p => shown[p.Piece]).Distinct().Count() < 2 || places.Values.Min(p => p.Sdf(x, y)) > Reach) continue;
                var looks = l.Select(p => Tone.Of(shown[p.Piece]!.Value, surfaces[p.Piece].NearColors![p.Corner])).ToList(); corners++;
                sum += Math.Max(looks.Max(t => t.R) - looks.Min(t => t.R), Math.Max(looks.Max(t => t.G) - looks.Min(t => t.G), looks.Max(t => t.B) - looks.Min(t => t.B)));
            }
            return corners == 0 ? 0 : sum / corners;
        }
        double before = Apart(out int shared); Last = (shared, before, before);
        if (RuleOff) return;
        var changed = new Dictionary<int, ColorRgba[]>();
        foreach (var ((x, y, _), l) in meet)
        {
            if (l.Select(p => shown[p.Piece]).Distinct().Count() < 2) continue;
            double near = 1 - Smooth((places.Values.Min(p => p.Sdf(x, y)) - Reach) / (Shared - Reach)); if (near <= 0) continue;
            // (Each picture once, however many faces of it meet there.)
            var looks = l.GroupBy(p => shown[p.Piece]).Select(g => new Tone(g.Average(p => p.Look.R), g.Average(p => p.Look.G), g.Average(p => p.Look.B))).ToList();
            var mean = new Tone(looks.Average(t => t.R), looks.Average(t => t.G), looks.Average(t => t.B));
            foreach (var (k, i, look) in l)
            {
                if (!changed.TryGetValue(k, out var paint)) changed[k] = paint = [.. surfaces[k].NearColors!];
                paint[i] = Painted(look.To(mean, near), shown[k]!.Value, paint[i].A);
            }
        }
        foreach (var (k, paint) in changed) Set(k, paint);
        Last = (shared, before, Apart(out _));
        // A square laid over an opening looks like the ground it lies in.
        for (int k = 0; k < pieces.Count; k++)
        {
            if (!pieces[k].Patch || shown[k] is not { } texture || surfaces[k].NearColors is not { } near) continue;
            var box = pieces[k].Corners; double mx = box.Average(c => c.X), my = box.Average(c => c.Y), mz = box.Average(c => c.Z);
            var by = new List<(Vector3f At, Tone Look)>();
            for (int n = 0; n < pieces.Count; n++)
            {
                if (pieces[n].Patch || pieces[n].Wall || shown[n] is not { } its || surfaces[n].NearColors is not { } paint || !(Land(pieces[n]) || Mine(pieces[n])) || !Flat(pieces[n])) continue;
                for (int i = 0; i < paint.Length; i++)
                {
                    var c = pieces[n].Corners[i];
                    if (Math.Abs(c.X - mx) < 300 && Math.Abs(c.Y - my) < 300 && Math.Abs(c.Z - mz) < 60) by.Add((c, Tone.Of(its, paint[i])));
                }
            }
            if (by.Count == 0) continue;
            Set(k, [.. box.Select((at, i) =>
            {
                double all = 0; var sum = new Tone();
                foreach (var (c, look) in by)
                {
                    double d = (c.X - at.X) * (double)(c.X - at.X) + (c.Y - at.Y) * (double)(c.Y - at.Y) + 4 * (c.Z - at.Z) * (double)(c.Z - at.Z), w = 1 / ((d + 900) * (d + 900));
                    sum = new(sum.R + look.R * w, sum.G + look.G * w, sum.B + look.B * w); all += w;
                }
                return Painted(sum.Times(1 / all), texture, near[i].A);
            })]);
        }
    }
}
