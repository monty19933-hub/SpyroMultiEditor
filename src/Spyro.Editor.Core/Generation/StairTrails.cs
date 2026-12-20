using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Generation;

/// <summary>Follow consecutive jump-sized risers on the reachable, dry collision floor.
/// Each gem marks a place to stand. A single jump, slope or gap is not a staircase.</summary>
internal static class StairTrails
{
    public static int Budget(int loose) => Math.Min(14, loose * 2 / 7);

    public static List<Vector3f[]> Find(LevelFill.FloorGrid grid, IEnumerable<LevelFill.FloorGrid.Place> dry,
        Vector3f start, int budget, Func<Vector3f, bool> available) =>
        Find(dry.Where(c => grid.IsLevel(c) && !grid.Covered(c) && !grid.IsWater(c)).Select(grid.Point),
            start, budget, p => grid.Walls.Open(p, true) && available(p), grid.Walls.Blocks,
            (x, y, lo, hi) => grid.Floors((x + 0.5f) * LevelFill.Cell, (y + 0.5f) * LevelFill.Cell)
                .Any(f => f.Plain && (Math.Abs(f.Z - lo) <= 10 || Math.Abs(f.Z - hi) <= 10)));

    public static List<Vector3f[]> Find(Spyro2ScatterSurvey survey, int budget, Func<Vector3f, bool> available) =>
        Find(survey.Order.Select(survey.Floor.Point), survey.Start, budget, p =>
            !survey.Floor.NearDoorway(p, 160) && !survey.Floor.WallNear(p, 20, 6, 60) && available(p),
            survey.Floor.Blocked, (x, y, lo, hi) => survey.Floor.FloorsIn(x, y)
                .Any(f => f.Ground == Spyro2ScatterFloor.Ground.Plain && (Math.Abs(f.Z - lo) <= 10 || Math.Abs(f.Z - hi) <= 10)));

    internal static List<Vector3f[]> Find(IEnumerable<Vector3f> floor, Vector3f start, int budget,
        Func<Vector3f, bool> available, Func<int, int, float, bool> blocked, Func<int, int, float, float, bool>? lip = null)
    {
        List<Vector3f[]> result = [];
        if (budget < 3) return result;
        const float cell = LevelFill.Cell;
        var map = new Dictionary<(int X, int Y), Vector3f>();
        foreach (var p in floor)
        {
            var key = ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell));
            // An ambiguous column could route a line between two storeys.
            if (!map.TryAdd(key, p)) map[key] = p with { Z = float.NaN };
        }
        static float D2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
        bool At(int x, int y, out Vector3f p) => map.TryGetValue((x, y), out p) && float.IsFinite(p.Z);
        bool Flat(int x, int y, float z) => At(x, y, out var p) && MathF.Abs(p.Z - z) <= 16 && !blocked(x, y, z);
        static bool Rise(float dz) => dz is >= 36 and <= SpyroMoves.MaxLedge;
        var candidates = new List<(Vector3f[] Run, double Score)>();
        foreach (var ((x, y), foot) in map)
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            if (dx == 0 && dy == 0) continue;
            // The vertical face can exclude the very last cell on a step from the
            // walk. Only pass it if collision confirms dry floor under the lip.
            bool Edge(int a, int b, float z, out int step)
            {
                step = 1;
                if (At(a + dx, b + dy, out var next)) return Rise(next.Z - z);
                step = 2;
                return lip != null && !map.ContainsKey((a + dx, b + dy)) &&
                    At(a + 2 * dx, b + 2 * dy, out next) && Rise(next.Z - z) &&
                    !blocked(a + dx, b + dy, next.Z) && lip(a + dx, b + dy, z, next.Z);
            }
            if (!Edge(x, y, foot.Z, out int first)) continue;
            bool diagonal = dx != 0 && dy != 0;
            int back = diagonal || first == 2 ? 1 : 2;
            var line = new List<Vector3f>(6);
            int width = 0, edge = 0, span = first;
            float last = foot.Z;
            for (int k = -back; k <= 26 && line.Count < 6; k++)
            {
                int a = x + k * dx, b = y + k * dy;
                if (!At(a, b, out var p)) break;
                bool rising = Rise(p.Z - last);
                if (!rising && MathF.Abs(p.Z - last) > 10) break;
                if (blocked(a, b, p.Z) || diagonal && k > -back &&
                    (!At(a - dx, b, out var u) || !At(a, b - dy, out var v) ||
                     u.Z > p.Z + 10 || v.Z > p.Z + 10 || u.Z < last - 10 || v.Z < last - 10 ||
                     blocked(a - dx, b, p.Z) || blocked(a, b - dy, p.Z))) break;
                last = p.Z;
                if (k == -back || k == edge + span + (diagonal || span == 2 ? 1 : 2))
                {
                    if (line.Count > 0 && (!Rise(p.Z - line[^1].Z) || D2(p, line[^1]) is < 80 * 80 or > 210 * 210)) break;
                    if (!Flat(a - 1, b, p.Z) || !Flat(a + 1, b, p.Z) ||
                        !Flat(a, b - 1, p.Z) || !Flat(a, b + 1, p.Z)) break;
                    for (int r = 1; r <= 4; r++)
                    {
                        if (!Flat(a - dy * r, b + dx * r, p.Z) || !Flat(a + dy * r, b - dx * r, p.Z)) break;
                        width++;
                    }
                    line.Add(p);
                    if (line.Count >= 3)
                        candidates.Add(([.. line], 3 * line.Count + 1.5 * width / line.Count - Math.Sqrt(D2(line[0], start)) / 190));
                }
                if (k == edge) k += span - 1;
                else if (k > edge && Edge(a, b, last, out int next))
                {
                    if (line.Count < 2 ||
                        D2(line[^1], p) > SpyroMoves.JumpApexForward * SpyroMoves.JumpApexForward) break;
                    edge = k;
                    span = next;
                    k += span - 1;
                }
                else if (k > edge + 7) break;
            }
        }
        foreach (var (run, _) in candidates.OrderByDescending(c => c.Score)
            .ThenBy(c => c.Run[0].X).ThenBy(c => c.Run[0].Y).ThenBy(c => c.Run[^1].X).ThenBy(c => c.Run[^1].Y))
        {
            if (run.Length > budget || result.Any(prev => prev.Any(q => run.Any(p => D2(q, p) < 320 * 320))) ||
                !run.All(available)) continue;
            result.Add(run);
            budget -= run.Length;
            if (budget < 3) break;
        }
        return result;
    }
}
