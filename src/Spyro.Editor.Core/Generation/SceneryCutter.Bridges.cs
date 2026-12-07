using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The games' own bridges (2026-11-30): a deck Spyro walks across, of planks or over a drop, with its rails,
/// ropes and posts, both ends on the level's floor. The cuts for buildings take no bridge (a bridge is mostly floor, and
/// its deck is welded to the land at both ends), so bridges have a cut of their own; the generator stands only those
/// looked at one by one (<see cref="SceneryReview"/>).</summary>
internal static partial class SceneryCutter
{
    /// <summary>A bridge's deck: this long (along the way across), this wide, at least this much longer than wide.</summary>
    public const float BridgeLengthFrom = 300, BridgeLengthTo = 1700, BridgeWidthFrom = 70, BridgeWidthTo = 460, BridgeAspect = 1.8f;
    /// <summary>A deck hangs over a drop where nothing to stand on lies within this far under it (water does not count).</summary>
    public const float BridgeDrop = 150;
    /// <summary>The most faces a bridge may have (with its rails and posts).</summary>
    public const int BridgeFaces = 420;

    /// <summary>The level's bridges: decks (floor Spyro stands on, of planks (<paramref name="role"/>) or hanging over a drop)
    /// joined corner to corner, long and narrow, mostly over a drop, whole from end to end, both ends on the level's floor,
    /// with the rails, ropes and posts standing on them. Each about the middle of its deck at its lowest point; its
    /// <see cref="CutPiece.Front"/> the way across, <see cref="CutPiece.HalfDepth"/> half its deck's length and
    /// <see cref="CutPiece.HalfWidth"/> half its width.</summary>
    public static List<CutPiece> Bridges(IReadOnlyList<CutFace> faces, Func<int, bool> usable, int upSign = 1, Func<int, TextureRole>? role = null, Action<string>? why = null)
    {
        int n = faces.Count;
        var up = new double[n]; var area = new double[n];
        var mid = new Vector3f[n];
        for (int i = 0; i < n; i++)
        {
            up[i] = upSign * Up(faces[i].Corners, faces[i].FrontReversed); area[i] = Area(faces[i].Corners);
            var c = faces[i].Corners;
            mid[i] = new(c.Average(v => v.X), c.Average(v => v.Y), c.Average(v => v.Z));
        }
        bool Liquid(int i) => role?.Invoke(faces[i].Picture) == TextureRole.Liquid;
        // Every face on a grid by what it covers across, for "what lies under".
        const int Cell = 96;
        var grid = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < n; i++)
        {
            var p = faces[i].Corners;
            for (int gx = (int)MathF.Floor(p.Min(v => v.X) / Cell); gx <= (int)MathF.Floor(p.Max(v => v.X) / Cell); gx++)
                for (int gy = (int)MathF.Floor(p.Min(v => v.Y) / Cell); gy <= (int)MathF.Floor(p.Max(v => v.Y) / Cell); gy++)
                {
                    if (!grid.TryGetValue((gx, gy), out var l)) grid[(gx, gy)] = l = [];
                    l.Add(i);
                }
        }
        double? HeightOn(int i, double x, double y)
        {
            var p = faces[i].Corners;
            for (int k = 1; k + 1 < p.Length; k++)
            {
                var (a, b, c) = (p[0], p[k], p[k + 1]);
                double det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(det) < 1e-6) continue;
                double l1 = ((b.X - x) * (c.Y - y) - (b.Y - y) * (c.X - x)) / det, l2 = ((c.X - x) * (a.Y - y) - (c.Y - y) * (a.X - x)) / det, l3 = 1 - l1 - l2;
                if (l1 < -1e-4 || l2 < -1e-4 || l3 < -1e-4) continue;
                return l1 * a.Z + l2 * b.Z + l3 * c.Z;
            }
            return null;
        }
        IEnumerable<int> At(double x, double y) => grid.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell)), out var l) ? l : [];
        // Nothing Spyro could stand on within BridgeDrop under the point (water does not count: a bridge over a river).
        bool Hangs(int self, double x, double y, double z)
        {
            foreach (int j in At(x, y))
            {
                if (j == self || Liquid(j) || up[j] < 0.5) continue;
                if (HeightOn(j, x, y) is double h && h < z - 30 && h > z - BridgeDrop) return false;
            }
            return true;
        }
        // The land's own pictures (as the cutter tells them: those covering much of the level's floor) are no deck: a
        // high floor's edge over a drop is the land's.
        double floorArea = 0;
        var pictureFloor = new Dictionary<int, double>();
        for (int i = 0; i < n; i++)
            if (up[i] >= 0.72) { pictureFloor[faces[i].Picture] = pictureFloor.GetValueOrDefault(faces[i].Picture) + area[i]; floorArea += area[i]; }
        bool Land(int picture) => pictureFloor.GetValueOrDefault(picture) >= 0.02 * floorArea;
        var deck = new bool[n]; var hanging = new bool[n];
        for (int i = 0; i < n; i++)
        {
            if (up[i] < 0.72 || !faces[i].Solid || !usable(faces[i].Picture) || Liquid(i)) continue;
            hanging[i] = Hangs(i, mid[i].X, mid[i].Y, mid[i].Z);
            var r = role?.Invoke(faces[i].Picture) ?? TextureRole.Unknown;
            deck[i] = r == TextureRole.Wood || hanging[i] && !Land(faces[i].Picture) && r is TextureRole.Unknown or TextureRole.Path or TextureRole.Wall;
        }
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        var users = new Dictionary<(int, int, int), List<int>>();
        for (int i = 0; i < n; i++)
            foreach (var v in faces[i].Corners)
            {
                if (!users.TryGetValue(Key(v), out var l)) users[Key(v)] = l = [];
                if (l.Count == 0 || l[^1] != i) l.Add(i);
            }
        var seen = new bool[n];
        var pieces = new List<CutPiece>();
        var copies = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int first = 0; first < n; first++)
        {
            if (!deck[first] || seen[first]) continue;
            // The deck: deck faces joined corner to corner.
            var part = new List<int> { first };
            seen[first] = true;
            for (int k = 0; k < part.Count; k++)
                foreach (var v in faces[part[k]].Corners)
                    foreach (int j in users[Key(v)])
                        if (deck[j] && !seen[j]) { seen[j] = true; part.Add(j); }
            if (part.Count < 3) continue;
            double total = part.Sum(i => area[i]);
            string Where() => $"{part.Count} deck faces at {part.Average(i => mid[i].X):0},{part.Average(i => mid[i].Y):0},{part.Average(i => mid[i].Z):0}";
            if (part.Where(i => hanging[i]).Sum(i => area[i]) < 0.4 * total) { why?.Invoke("not over a drop: " + Where()); continue; }
            // Its long way across (the main axis of its area) and its extent along and across it.
            double mx = part.Sum(i => area[i] * mid[i].X) / total, my = part.Sum(i => area[i] * mid[i].Y) / total;
            double sxx = 0, syy = 0, sxy = 0;
            foreach (int i in part) { double dx = mid[i].X - mx, dy = mid[i].Y - my; sxx += area[i] * dx * dx; syy += area[i] * dy * dy; sxy += area[i] * dx * dy; }
            double axis = 0.5 * Math.Atan2(2 * sxy, sxx - syy), ax = Math.Cos(axis), ay = Math.Sin(axis);
            var deckCorners = part.SelectMany(i => faces[i].Corners).ToList();
            double U(Vector3f v) => (v.X - mx) * ax + (v.Y - my) * ay;
            double V(Vector3f v) => -(v.X - mx) * ay + (v.Y - my) * ax;
            double u0 = deckCorners.Min(U), u1 = deckCorners.Max(U), v0 = deckCorners.Min(V), v1 = deckCorners.Max(V);
            double length = u1 - u0, width = v1 - v0;
            if (length < BridgeLengthFrom || length > BridgeLengthTo || width < BridgeWidthFrom || width > BridgeWidthTo || length < BridgeAspect * width)
            { why?.Invoke($"shape {length:0} x {width:0}: " + Where()); continue; }
            float dz0 = deckCorners.Min(v => v.Z), dz1 = deckCorners.Max(v => v.Z);
            if (dz1 - dz0 > Math.Max(40, 0.12 * length)) { why?.Invoke($"deck climbs {dz1 - dz0:0}: " + Where()); continue; }
            // Whole from end to end along its middle (a deck Spyro can walk without a gap to fall through).
            double cu = (u0 + u1) / 2, cv = (v0 + v1) / 2;
            (double X, double Y) P(double u, double v) => (mx + u * ax - v * ay, my + u * ay + v * ax);
            int samples = 0, covered = 0;
            for (double u = u0 + 20; u <= u1 - 20; u += 24)
            {
                samples++;
                var (x, y) = P(u, cv);
                if (part.Any(i => HeightOn(i, x, y) != null)) covered++;
            }
            if (samples == 0 || covered < 0.92 * samples) { why?.Invoke($"gaps ({covered} of {samples}): " + Where()); continue; }
            // Both ends on the level's floor: floor (not this deck) at the deck's height just beyond each end.
            bool Lands(double u)
            {
                var (x, y) = P(u, cv);
                double z = part.Select(i => HeightOn(i, P(Math.Clamp(u, u0 + 8, u1 - 8), cv).Item1, P(Math.Clamp(u, u0 + 8, u1 - 8), cv).Item2)).OfType<double>().DefaultIfEmpty(dz0).Max();
                foreach (double reach in new[] { 20.0, 50, 90 })
                {
                    var (px, py) = P(u < cu ? u0 - reach : u1 + reach, cv);
                    foreach (int j in At(px, py))
                        if (!deck[j] && up[j] >= 0.72 && HeightOn(j, px, py) is double h && Math.Abs(h - z) <= 60) return true;
                }
                return false;
            }
            if (!Lands(u0) || !Lands(u1)) { why?.Invoke("an end not on the floor: " + Where()); continue; }
            // Its rails, ropes and posts: faces joined to the deck (three steps out) standing on it, over it or just under it,
            // within its ends and a little beside it, not of water.
            var piece = new HashSet<int>(part);
            var ring = new List<int>(part);
            for (int step = 0; step < 3 && ring.Count > 0; step++)
            {
                var next = new List<int>();
                foreach (int i in ring)
                    foreach (var v in faces[i].Corners)
                        foreach (int j in users[Key(v)])
                        {
                            if (piece.Contains(j) || Liquid(j) || !usable(faces[j].Picture) || area[j] > 200 * 200) continue;
                            if (faces[j].Corners.Any(c => U(c) < u0 - 30 || U(c) > u1 + 30 || V(c) < v0 - 60 || V(c) > v1 + 60 || c.Z < dz0 - 220 || c.Z > dz1 + 280)) continue;
                            // (Floor beyond the deck's ends is the land it rests on.)
                            if (up[j] >= 0.72 && !deck[j]) continue;
                            piece.Add(j); next.Add(j);
                        }
                ring = next;
            }
            if (piece.Count > BridgeFaces) { why?.Invoke($"{piece.Count} faces: " + Where()); continue; }
            var list = piece.Order().ToList();
            var corners = list.SelectMany(i => faces[i].Corners).ToList();
            var (fx, fy) = P(cu, cv);
            float z0 = corners.Min(v => v.Z), h = corners.Max(v => v.Z) - z0;
            var moved = list.Select(i => faces[i] with { Corners = [.. faces[i].Corners.Select(v => new Vector3f(MathF.Round(v.X - (float)fx), MathF.Round(v.Y - (float)fy), MathF.Round(v.Z - z0)))] }).ToList();
            float radius = moved.SelectMany(f => f.Corners).Max(v => MathF.Sqrt(v.X * v.X + v.Y * v.Y));
            string signature = $"bridge:{list.Count}:{string.Join(",", moved.Select(f => f.Picture).Order())}:{MathF.Round((float)length / 8)}:{MathF.Round((float)width / 8)}";
            if (copies.TryGetValue(signature, out int c)) { copies[signature] = c + 1; continue; }
            copies[signature] = 1;
            // The deck's height over the piece's lowest point (its middle's).
            float deckTop = (float)(part.Select(i => HeightOn(i, fx, fy)).OfType<double>().DefaultIfEmpty(dz1).Max() - z0);
            pieces.Add(new(moved, radius, h, deckTop, new((float)fx, (float)fy, z0), signature)
            { Front = (float)axis, HalfDepth = (float)(length / 2), HalfWidth = (float)(width / 2) });
        }
        return [.. pieces.Select(p => p with { Copies = copies[p.Signature] })];
    }
}
