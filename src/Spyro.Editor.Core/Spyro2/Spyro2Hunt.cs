using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Japanese bonus hunts in Ripto's Rage and Year of the Dragon use the same
/// collision survey, always starting from Spyro, never from an isolated treasure.</summary>
public sealed class Spyro2Hunt(Spyro2ScatterSurvey survey, long seed, IReadOnlyList<DesignSpot>? landmarks)
{
    public readonly record struct Site(Vector3f At, Vector3f Approach, int Heading);
    private readonly Spyro2ScatterFloor floor = survey.Floor;

    public Site? Find(bool egg, Func<Vector3f, float, bool> free) =>
        Plan(egg, 1, free) is [var site] ? site : null;

    // A single survey serves the whole hunt. Walk distance distinguishes a late ledge
    // above the start from an early clearing. Planar separation keeps the rewards
    // from stacking on top of one another even when the route doubles back.
    public IReadOnlyList<Site> Plan(bool egg, int count, Func<Vector3f, float, bool> free)
    {
        if (count <= 0) return [];
        count = egg ? Math.Min(count, RandomSources.MaxHuntSize) : 1;
        var rnd = new LevelRandom(seed).Aside(egg ? "egg-hunt" : "guide-post");
        var start = survey.Start;
        // Distance from the long walk in cells. Give a clue just beside that walk and
        // a reward a few steps off it, in a nook or on top of a climb where possible.
        var route = new Dictionary<(int, int), List<float>>();
        foreach (var cell in survey.LongRoute())
        {
            var key = (cell.X, cell.Y);
            if (!route.TryGetValue(key, out var levels)) route[key] = levels = [];
            levels.Add(floor.Point(cell).Z);
        }
        int Offset(Spyro2ScatterFloor.Place c, float z)
        {
            for (int r = 0; r <= 4; r++)
                for (int x = -r; x <= r; x++)
                    for (int y = -r; y <= r; y++)
                        if ((Math.Abs(x) == r || Math.Abs(y) == r) &&
                            route.TryGetValue((c.X + x, c.Y + y), out var heights) && heights.Any(h => MathF.Abs(z - h) <= 48))
                            return r;
            return 5;
        }

        double target = egg ? 0.53 + rnd.NextDouble() * 0.38 : 0.10 + rnd.NextDouble() * 0.15;
        List<(Spyro2ScatterFloor.Place Cell, double Depth, double Score)> sites = [];
        foreach (var cell in survey.Order)
        {
            var at = floor.Point(cell);
            float dx = at.X - start.X, dy = at.Y - start.Y;
            float distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance < (egg ? 350 : 240) || survey.Openness(cell) < 2) continue;
            double depth = survey.Depth(cell);
            if (egg && depth < 0.18) continue;
            int off = Offset(cell, at.Z);
            double score = rnd.NextDouble() * 0.20;
            if (egg)
            {
                score += 1.3 * RewardLandmarks.Proximity(landmarks, at) + (survey.Raised(cell) ? 0.32 : 0)
                    + 0.08 * off + (survey.Openness(cell) is 2 or 3 ? 0.12 : 0);
            }
            else
            {
                score -= 0.20 * Math.Abs(off - 2) + 0.00045 * Math.Abs(distance - 560)
                    + 0.002 * Math.Abs(at.Z - start.Z);
                if (survey.Openness(cell) >= 3) score += 0.16;
            }
            sites.Add((cell, depth, score));
        }
        List<Site> chosen = [];
        HashSet<Spyro2ScatterFloor.Place> blocked = [];
        for (int n = 0; n < count; n++)
        {
            double aim = count == 1 ? target : 0.28 + 0.61 * n / (count - 1);
            double Weight((Spyro2ScatterFloor.Place Cell, double Depth, double Score) s) =>
                s.Score - (count == 1 ? 1 : 2.6) * Math.Abs(aim - s.Depth);
            int before = chosen.Count;
            foreach (var (cell, _, _) in sites.Where(s => !blocked.Contains(s.Cell)).OrderByDescending(Weight))
            {
                var at = floor.Point(cell);
                blocked.Add(cell);
                if (chosen.Any(s => (at.X - s.At.X) * (at.X - s.At.X) + (at.Y - s.At.Y) * (at.Y - s.At.Y) < 440 * 440)) continue;
                if (TrySite(at) is not { } spot) continue;
                chosen.Add(spot);
                break;
            }
            if (chosen.Count == before) break;
        }
        return chosen;

        Site? TrySite(Vector3f at)
        {
            if (!free(at, egg ? 224 : 140) || floor.NearDoorway(at, 160) || floor.WallNear(at, 40, 6, 80)) return null;
            var from = survey.Approach(at);
            int facing = Spyro2Scatter.Facing(at, from);
            // A real place to stand within the sign's flame cone (116 units), or a
            // clear final run-in to the egg. Sample the exact quantised heading.
            float angle = facing * (MathF.PI / 128);
            var approach = new Vector3f(at.X + MathF.Cos(angle) * 80, at.Y + MathF.Sin(angle) * 80, at.Z);
            if (floor.Under(approach, 32, 32) is not { } under) return null;
            approach = approach with { Z = floor.Point(under).Z };
            if (!free(approach, 78) || floor.NearDoorway(approach, 140) ||
                floor.WallNear(approach, 32, 6, 80) || !survey.ClearWalk(at, approach)) return null;
            return new(at, approach, facing);
        }
    }
}
