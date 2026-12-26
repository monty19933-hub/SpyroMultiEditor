using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Where Spyro may arrive inside a real place, as he does in the games' own levels: on open level floor, his camera
/// clear behind him, with as much of the place before him as there is to see.</summary>
internal static class PlaceStart
{
    /// <param name="At">The spot, as the place stands in its own level's coordinates about its middle.</param>
    /// <param name="Opening">The opening he looks towards (-1: none in view).</param>
    /// <param name="Score">How much of the picture the place fills, its walls counting more than its floor.</param>
    internal readonly record struct Spot(Vector3f At, double Fx, double Fy, int Opening, double Score)
    {
        /// <summary>By which the best is chosen: the score, and for an arrival how much there is to look at from the height the game's own camera has.</summary>
        public double Rank { get; init; } = Score;
    }

    /// <summary>How far behind Spyro his camera flies, and how high (as the lab's views have it).</summary>
    private const float Behind = 200, Over = 170;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int, int), Spot?> Known = [];

    /// <summary>The best spot of a place; null when it has no room to arrive in.</summary>
    public static Spot? Of(RealPlace place) => Known.GetOrAdd((place.Id, place.Faces.Count, place.Floor.Length), _ => Find(place));

    private static Spot? Find(RealPlace place) => Best(place, true, 1).Select(s => (Spot?)s).FirstOrDefault();

    /// <summary>The best views of a place from where Spyro stands in it, each from another spot.</summary>
    /// <param name="arrive">Only where he can arrive.</param>
    internal static List<Spot> Best(RealPlace place, bool arrive, int most)
    {
        var floor = place.Floor;
        var cells = new Dictionary<(int, int), List<float>>();
        static (int, int) Cell(double x, double y) => ((int)Math.Floor(x / 32), (int)Math.Floor(y / 32));
        foreach (var (p, _) in floor) { if (!cells.TryGetValue(Cell(p.X, p.Y), out var l)) cells[Cell(p.X, p.Y)] = l = []; l.Add(p.Z); }
        // Floor under a point about as high as one beside it.
        bool Level(double x, double y, float z, float most)
        {
            var (i, j) = Cell(x, y);
            for (int a = i - 1; a <= i + 1; a++) for (int b = j - 1; b <= j + 1; b++) if (cells.TryGetValue((a, b), out var l) && l.Any(h => Math.Abs(h - z) <= most)) return true;
            return false;
        }
        var solid = place.Faces.Where(f => f.Solid && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) > 0.7).Select(f => f.Corners).ToList();
        var spots = new List<Vector3f>();
        foreach (var (p, _) in floor.Where(f => f.Room >= (arrive ? 130 : 70)).OrderByDescending(f => Math.Min(f.Room, 260)).ThenBy(f => f.At.X * f.At.X + f.At.Y * f.At.Y))
        {
            if (spots.Count >= (arrive ? 18 : 30)) break;
            if (spots.Any(s => Math.Abs(s.X - p.X) + Math.Abs(s.Y - p.Y) < 230)) continue;
            // (No floor over his head: the level's height there would be that one's.)
            if (cells[Cell(p.X, p.Y)].Any(h => h > p.Z + 40)) continue;
            if (!arrive || NativeAuthoredSpawn.PortalArrivalCovered(new(p.X, p.Y, p.Z + 32), solid)) spots.Add(p);
        }
        if (spots.Count == 0) return [];
        var sights = new PlaceClose.View(place.Faces);
        var found = new List<Spot>();
        foreach (var p in spots)
        {
            Spot? best = null;
            for (int turn = 0; turn < 16; turn++)
            {
                double fx = Math.Cos(turn * Math.PI / 8), fy = Math.Sin(turn * Math.PI / 8);
                bool open = true;
                for (int d = 40; d <= Behind + 60 && open; d += 40) open = Level(p.X - fx * d, p.Y - fy * d, p.Z, 40);
                for (int d = 40; d <= 280 && open; d += 40) open = Level(p.X + fx * d, p.Y + fy * d, p.Z, 40);
                if (!open) continue;
                var (up, down, back, near) = sights.Share(new((float)(p.X - fx * Behind), (float)(p.Y - fy * Behind), p.Z + Over), fx, fy);
                // (Some sky over it is good: the games' arrivals show about a quarter.)
                double score = 1.5 * Math.Min(up, 0.36) + 0.4 * down - 4 * back - 0.9 * near;
                int toward = -1; double nearest = 0.62;
                for (int o = 0; o < place.Openings.Count; o++)
                {
                    var m = place.Openings[o].Middle; double tx = m.X - p.X, ty = m.Y - p.Y, tl = Math.Sqrt(tx * tx + ty * ty);
                    if (tl < 120) continue;
                    double off = Math.Acos(Math.Clamp((tx * fx + ty * fy) / tl, -1, 1));
                    if (off < nearest) { nearest = off; toward = o; }
                }
                // (He looks to where he is to go: a wall before him is no welcome.)
                score += toward >= 0 ? 0.15 : -0.3;
                double rank = arrive ? score + 0.5 * sights.Rich(new((float)(p.X - fx * 175), (float)(p.Y - fy * 175), p.Z + 45), fx, fy) : score;
                if (best is not { } b || rank > b.Rank) best = new(p, fx, fy, toward, score) { Rank = rank };
            }
            if (best is { } good) found.Add(good);
        }
        if (arrive && Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "places")
            Console.Error.WriteLine($"arriving in {place.Id}: " + string.Join("; ", found.OrderByDescending(s => s.Rank).Take(6).Select(s => $"{s.At.X:0},{s.At.Y:0},{s.At.Z:0} to {Math.Atan2(s.Fy, s.Fx) * 180 / Math.PI:0} opening {s.Opening} score {s.Score:0.00} rich {(s.Rank - s.Score) * 2:0.0}")));
        return [.. found.OrderByDescending(s => s.Rank).Take(most)];
    }
}
