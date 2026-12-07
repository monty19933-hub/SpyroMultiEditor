using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A person who walks up to Spyro the first time he arrives in their level, and how the editor keeps that walk
/// short. Measured in the emulator (USA Rev 1, 2026-11-29) on a random Lost Fleet where Spyro could not move from his start
/// (Random Game "everything new", seed 2611):
/// <list type="bullet">
/// <item>Lost Fleet's Crazy Ed (class 0x02C, Lost Fleet's code 0x8007C518) greets Spyro on his first visit (the level's
/// visited bit 0x800703E0[level] clear): once the arrival is over (the frame counter 0x8006C720 past 1) he goes to state 21
/// and walks from where he stands straight to Spyro, and Spyro takes no input until Ed reaches him and speaks (the game's
/// mode 0x8006E424 then 1, the talk camera 0x12); after the talk Spyro moves as usual.</item>
/// <item>In the game's own Lost Fleet Ed stands 374 units from Spyro's start, so the walk is over about as soon as the
/// screen has faded in. A new ground placed him like the level's other people, 700 or more units from the start (2,616 in
/// that game): Spyro stood still for some eleven seconds while Ed walked over hills to him, and a wall or a gap on Ed's
/// straight way would hold Spyro there for good.</item>
/// <item>Ed must not stand much nearer either: on later visits he speaks to Spyro when he comes within 187 units (the
/// game's proximity talk 0x80037BE0), and a talk started while the level's arrival still runs leaves the screen black
/// (<see cref="YearOfTheDragonArrivalTalk"/>).</item>
/// </list>
/// So on a new ground Ed stands <see cref="Stand"/> units from the start (<see cref="Nearest"/> at the least) where his
/// straight walk to Spyro runs over level, open floor (<see cref="Spot"/>), facing the start, his path moved along; and
/// Create BIN moves one that an older edit left farther than <see cref="Reach"/> from the start of a new ground (and refuses
/// one dragged that far on the level's own ground).</summary>
public static class YearOfTheDragonArrivalWalk
{
    /// <summary>The class of the person who walks to Spyro on his first arrival in a level (by level index), or null.</summary>
    public static int? Class(int level) => level switch { 20 => 0x02C, _ => null };

    /// <summary>Whether <paramref name="cls"/> is that person in level <paramref name="level"/>.</summary>
    public static bool Walks(int level, int cls) => Class(level) == cls;

    /// <summary>How far from the start the walker stands (the game's own Lost Fleet: 374), the least (beyond the game's
    /// proximity talk of 187 units with room to spare) and the farthest an edit may leave him (more: Create BIN moves him).</summary>
    public const float Stand = 360, Nearest = 280, Reach = 600;

    /// <summary>Steps (32 units) of the straight walk checked, as Spyro's start is (YearOfTheDragonNewGroundObjects.OpenStart):
    /// level, plain floor with nothing at Spyro's height over it, no step of more than 24 units.</summary>
    private const float Step = 32, Rise = 24;

    /// <summary>Where the walker stands on <paramref name="floor"/> for a start at <paramref name="start"/> (Spyro's height
    /// over the floor) facing <paramref name="heading"/> (256 to a turn), and the way he faces (the start): the first of
    /// ahead, then turning out to either side, then behind, at <see cref="Stand"/> units (then nearer, down to
    /// <see cref="Nearest"/>) whose straight way to the start runs over level, open floor, away from
    /// <paramref name="avoid"/>. Null: no such place (the caller keeps the level's own way of placing him).</summary>
    public static (Vector3f At, int Heading)? Spot(Spyro2ScatterFloor floor, Vector3f start, int heading, IEnumerable<Vector3f>? avoid = null)
    {
        var under = floor.Under(start, 8, Spyro2TerrainCompiler.SpyroHeight + 96);
        if (under is not { } s) return null;
        var from = new Vector3f(start.X, start.Y, floor.Point(s).Z);
        var keepOff = avoid?.ToList() ?? [];
        // Ahead first (the player sees him come), then out to either side a sixteenth at a time, behind last.
        List<int> ways = [heading & 0xFF];
        for (int i = 1; i <= 8; i++) { ways.Add((heading + 16 * i) & 0xFF); if (i < 8) ways.Add((heading - 16 * i) & 0xFF); }
        for (float d = Stand; d >= Nearest; d -= 40)
            foreach (int h in ways)
            {
                if (Run(floor, from, h, d) is not { } at) continue;
                if (keepOff.Any(p => (p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y) < 120 * 120)) continue;
                return (new(MathF.Round(at.X), MathF.Round(at.Y), MathF.Round(at.Z)), Spyro2Scatter.Facing(at, start));
            }
        return null;
    }

    /// <summary>The floor point <paramref name="distance"/> from <paramref name="from"/> (a floor point) along heading
    /// <paramref name="h"/> when every step of the way there is level, open floor without a step up or down of more than
    /// <see cref="Rise"/>; else null.</summary>
    private static Vector3f? Run(Spyro2ScatterFloor floor, Vector3f from, int h, float distance)
    {
        double a = h / 256.0 * Math.PI * 2;
        float cx = (float)Math.Cos(a), cy = (float)Math.Sin(a);
        var here = from;
        int steps = (int)MathF.Ceiling(distance / Step);
        for (int k = 1; k <= steps; k++)
        {
            float t = Math.Min(k * Step, distance);
            var next = new Vector3f(from.X + t * cx, from.Y + t * cy, here.Z);
            if (floor.Under(next with { Z = next.Z + Rise }, Rise, 2 * Rise) is not { } u || !floor.IsPlain(u) || !floor.IsLevel(u) || floor.Blocked(u.X, u.Y, floor.Point(u).Z)) return null;
            var q = floor.Point(u);
            if (MathF.Abs(q.Z - here.Z) > Rise) return null;
            here = new(next.X, next.Y, q.Z);
        }
        return here;
    }

    /// <summary>Create BIN's place for a walker an older edit left farther than <see cref="Reach"/> from the start of a new
    /// ground (the floor is not at hand there): <see cref="Stand"/> units behind the start, where the start was chosen with
    /// level, open floor running on behind it for 448 units (YearOfTheDragonNewGroundObjects.StartBehind), facing it.</summary>
    public static (Vector3f At, int Heading) Behind(Vector3f start, int heading)
    {
        double a = ((heading + 128) & 0xFF) / 256.0 * Math.PI * 2;
        var at = new Vector3f(MathF.Round(start.X + Stand * (float)Math.Cos(a)), MathF.Round(start.Y + Stand * (float)Math.Sin(a)), MathF.Round(start.Z - Spyro2TerrainCompiler.SpyroHeight));
        return (at, Spyro2Scatter.Facing(at, start));
    }

    /// <summary>How far (across) <paramref name="at"/> lies from <paramref name="start"/>.</summary>
    public static float Distance(Vector3f at, Vector3f start) => MathF.Sqrt((at.X - start.X) * (at.X - start.X) + (at.Y - start.Y) * (at.Y - start.Y));
}
