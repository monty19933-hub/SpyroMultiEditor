using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Powers;

/// <summary>Which power-up a Random Game puts in a level, and where. A power is there for something: the power-up stands in
/// the middle of the level's way, past as many creatures as it waits for, and what only its power breaks (a metal chest or
/// box) stands a little farther on, straight ahead of it. A power nothing in a random level needs is not placed: everything
/// a random level holds can be walked to, so nothing asks for superfly, and in Spyro 2 nothing asks for invincibility
/// (Year of the Dragon's metal chest gives way to an invincible charge).</summary>
public static class PowerPlaces
{
    /// <summary>How far from its power-up the chest stands: far enough to be run to, near enough to be seen from it (a power
    /// lasts twenty seconds and more; Spyro runs this far in two or three).</summary>
    public const float ChestNearest = 190, ChestFarthest = 480;
    /// <summary>The clear ground each of them keeps about it.</summary>
    public const float Room = 110;
    /// <summary>The floor in front of it that Spyro runs up on.</summary>
    public const float RunUp = 128;
    /// <summary>The stretch of the level's way a power-up stands on (its shares), the middle of it at best.</summary>
    public const double First = 0.3, Last = 0.75;
    private const float StepHeight = 30;

    /// <summary>One square of floor Spyro walks to: its middle, how far along his walk it lies (0 his start, 1 the far end)
    /// and whether there is open level floor about it, so that a thing can stand there.</summary>
    public readonly record struct Cell(Vector3f At, double Depth, bool Open);

    /// <summary>Whether something a Random Game places beside the power-up needs the power.</summary>
    public static bool HasUse(PowerGame game, PowerKind kind) => kind switch
    {
        PowerKind.Superflame => true,
        PowerKind.Supercharge => game == PowerGame.Spyro2,
        PowerKind.Invincibility => game == PowerGame.Yotd,
        _ => false,
    };

    /// <summary>The floor Spyro walks to in a level of Spyro 2 or Year of the Dragon and comes back from.</summary>
    public static List<Cell> Cells(Spyro2ScatterFloor floor, Vector3f start)
    {
        var survey = floor.Survey(start, requireReturn: true);
        return [.. survey.Walk.Keys.Where(floor.IsPlain).OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Layer).Select(p => new Cell(floor.Point(p), survey.Depth(p),
            floor.IsLevel(p) && floor.Openness(p, 2) >= 2 && !floor.NearDoorway(floor.Point(p), 128)))];
    }

    /// <summary>The floor Spyro walks to in a level of Spyro the Dragon.</summary>
    public static List<Cell> Cells(SceneDocument scene)
    {
        var grid = new LevelFill.FloorGrid(scene);
        var walk = grid.RewardWalk(scene.Spawn, scene.Swimming);
        double far = walk.Count == 0 ? 1 : Math.Max(1, walk.Values.Max());
        return [.. walk.Where(p => !grid.IsWater(p.Key)).OrderBy(p => p.Key.X).ThenBy(p => p.Key.Y).ThenBy(p => p.Key.Layer).Select(p =>
            new Cell(grid.Point(p.Key), p.Value / far, grid.IsLevel(p.Key) && grid.Openness(p.Key, 2) >= 2))];
    }

    /// <summary>Which of a Spyro the Dragon level's loose gems its power-up's chest holds instead (the chest brings none of its
    /// own, so the game's treasure stays what it was): the nearest one worth 10, else 5, 2 or 1; null when only 25s are left.</summary>
    public static int? BoxGem(IReadOnlyList<(Vector3f At, int Value)> loose, Vector3f chest)
    {
        foreach (int value in (int[])[10, 5, 2, 1])
        {
            int best = -1; float near = float.MaxValue;
            for (int i = 0; i < loose.Count; i++)
                if (loose[i].Value == value && MathF.Abs(loose[i].At.X - chest.X) + MathF.Abs(loose[i].At.Y - chest.Y) is float d && d < near) { near = d; best = i; }
            if (best >= 0) return best;
        }
        return null;
    }

    /// <summary>A place for a power-up that waits for <paramref name="creatures"/> defeated creatures, and one for its chest;
    /// null when the level has none.</summary>
    /// <param name="foes">The level's creatures.</param>
    /// <param name="taken">Everything that stands in the level, Spyro's start too.</param>
    /// <param name="keepOff">Places nothing may stand (null: none).</param>
    public static (Vector3f Gate, Vector3f Chest)? Find(IReadOnlyList<Cell> cells, IReadOnlyList<Vector3f> foes, IReadOnlyList<Vector3f> taken, int creatures, Random rng,
        Func<Vector3f, bool>? keepOff = null)
    {
        const float size = LevelFill.Cell;
        static (int, int) Key(float x, float y) => ((int)MathF.Floor(x / size), (int)MathF.Floor(y / size));
        var columns = cells.GroupBy(c => Key(c.At.X, c.At.Y)).ToDictionary(g => g.Key, g => g.ToList());
        // The creatures met first are those with the shortest walk from the start.
        var met = foes.Select(f => cells.Where(c => MathF.Abs(c.At.Z - f.Z) < 200).OrderBy(c => Flat(c.At, f)).Select(c => (double?)c.Depth).FirstOrDefault()).OfType<double>().Order().ToList();
        double from = creatures > 0 && met.Count >= creatures ? Math.Clamp(met[creatures - 1] + 0.02, First, 0.6) : First;
        double best = Math.Max(from, 0.5);
        var stands = cells.Where(c => c.Open && c.Depth >= from && c.Depth <= Last && Clear(c.At)).ToList();
        // Near the middle of the way first; among those a different one for each seed. Spyro runs through the power-up and on
        // into the chest, so floor in front of it too, where the level has such a place.
        var order = stands.Select(c => (Cell: c, Order: Math.Round(Math.Abs(c.Depth - best) * 20) + rng.NextDouble())).OrderBy(c => c.Order).Select(c => c.Cell).Take(300).ToList();
        (Vector3f, Vector3f)? second = null;
        foreach (var gate in order)
        {
            var chests = cells.Where(c => c.Open && c.Depth > gate.Depth && Flat(c.At, gate.At) is >= ChestNearest and <= ChestFarthest && MathF.Abs(c.At.Z - gate.At.Z) <= 120)
                .OrderByDescending(c => c.Depth);
            foreach (var chest in chests)
            {
                if (!Clear(chest.At) || !Straight(gate.At, chest.At)) continue;
                float back = RunUp / Flat(gate.At, chest.At);
                if (Straight(gate.At, new(gate.At.X + (gate.At.X - chest.At.X) * back, gate.At.Y + (gate.At.Y - chest.At.Y) * back, gate.At.Z))) return (gate.At, chest.At);
                second ??= (gate.At, chest.At);
            }
        }
        return second;

        bool Clear(Vector3f p) => keepOff?.Invoke(p) != true && taken.All(t => MathF.Abs(t.Z - p.Z) > 200 || Flat(t, p) >= Room);
        // Floor all the way, with no more than a step from one square to the next.
        bool Straight(Vector3f a, Vector3f b)
        {
            int n = Math.Max(1, (int)MathF.Ceiling(Flat(a, b) / (size / 2)));
            float z = a.Z;
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n;
                if (!columns.TryGetValue(Key(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t), out var here)) return false;
                float next = here.MinBy(c => MathF.Abs(c.At.Z - z)).At.Z;
                if (MathF.Abs(next - z) > StepHeight) return false;
                z = next;
            }
            return true;
        }
    }

    /// <summary>How many of a Random Game's levels have a power-up: one in three, one at least.</summary>
    public static int Wanted(int levels) => levels == 0 ? 0 : Math.Max(1, (int)Math.Round(levels / 3.0));

    /// <summary>The heading (256 to a turn) of a power-up Spyro runs through towards its chest. Spyro 2's gate gives its power to
    /// a Spyro who passes through it, not to one who runs past beside its posts.</summary>
    public static int Facing(Vector3f gate, Vector3f chest) => (int)Math.Round(Math.Atan2(chest.Y - gate.Y, chest.X - gate.X) / (2 * Math.PI) * 256) & 255;

    internal static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
