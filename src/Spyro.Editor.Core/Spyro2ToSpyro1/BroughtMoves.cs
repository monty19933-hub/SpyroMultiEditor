using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>A piece of one of a creature's own animations: its poses <paramref name="From"/> to <paramref name="To"/>
/// (-1: its last).</summary>
public readonly record struct BroughtClip(int Animation, int From = 0, int To = -1);

/// <summary>What a creature brought from Spyro 2 or Year of the Dragon plays for one of its host's animations: pieces of its
/// own animations one after another, kept as <paramref name="Frames"/> poses evenly spaced in time. The sequels keep few poses,
/// each with a length of its own, and draw the way from one to the next; Spyro the Dragon draws it too, but gives every pose
/// of an animation the same length. So the poses are taken from the movement in between, and the animation's speed is set for
/// it to last as long as at home (over <see cref="Pace"/>).</summary>
public sealed record BroughtMove(int Frames, params BroughtClip[] Clips)
{
    /// <summary>It goes round (standing, running): after its last pose comes the first.</summary>
    public bool Loops { get; init; }
    /// <summary>How much faster than at home it plays (a run: as fast as the ground goes by under its feet).</summary>
    public double Pace { get; init; } = 1;
    /// <summary>It gets along in leaps: while it is on the ground it stays where it is, and in the air it makes up for it.</summary>
    public bool Leaps { get; init; }
    /// <summary>Poses its end is held for (it lies there a moment).</summary>
    public int Hold { get; init; }
    /// <summary>An attack: which of the creature's own poses (counted through the pieces) the blow falls in.</summary>
    public int Blow { get; init; }
}

/// <summary>How a creature on the Stone Hill ram's behaviour goes about it, in the game's units (16 to an editor unit) and
/// updates (30 a second). The ram's own: it runs at 100, lowers its head 237 editor units away and runs on, hurts Spyro from
/// the first moment within 94 editor units, turns about on the spot at the end of its own animation and forgets Spyro when he
/// looks away.</summary>
public sealed record BroughtTemper
{
    /// <summary>How far it goes an update: running at Spyro, and going back to its place.</summary>
    public int Run { get; init; } = 100;
    public int Back { get; init; } = 90;
    /// <summary>How far it goes an update as it begins its attack, and how much of that it loses each update from the blow on.</summary>
    public int Lunge { get; init; } = 60;
    public int Brake { get; init; } = 12;
    /// <summary>How near Spyro has to be for the blow to land (editor units).</summary>
    public int Reach { get; init; } = 88;
    /// <summary>How fast it turns to Spyro where it stands, and as it runs (256 to a full turn, an update).</summary>
    public int Watch { get; init; } = 3;
    public int Turn { get; init; } = 5;
}

/// <summary>A move ready for the game: its poses, how far it gets on through them each update (64: a pose an update), the
/// sound slot of the creature's own each pose plays (-1 none), and the pose an attack's blow falls in.</summary>
internal sealed record BroughtTimed(IReadOnlyList<(int X, int Y, int Z)[]> Frames, byte Rate, int[] Sounds, int Blow)
{
    public double UpdatesPerFrame => 64.0 / Rate;
}

internal static class BroughtMoves
{
    /// <summary>The model's poses for each of the ram's animations, from the creature's own (<paramref name="host"/>: how long
    /// the sequel shows each pose, in its own ticks, and the sound it plays).</summary>
    public static IReadOnlyList<BroughtTimed> Time(Spyro2IntoSpyro1Kind kind, IReadOnlyList<YotdAnimation> animations, IReadOnlyList<Spyro2Spyro1Convert.HostAnimation> host) =>
        [.. kind.Moves.Select((m, a) => Time(m, [.. animations.Select(x => x.Frames)], [.. host.Select(h => h.Durations)], [.. host.Select(h => h.Sounds)],
            a == Run ? (kind.Temper ?? new()).Run / kind.Size : 0))];

    /// <summary>The ram's animations by number, as its code plays them.</summary>
    public const int Stand = 0, Run = 1, Beaten = 2, Attack = 3, After = 4;

    internal static BroughtTimed Time(BroughtMove move, IReadOnlyList<IReadOnlyList<(int X, int Y, int Z)[]>> animations,
        IReadOnlyList<int[]> lengths, IReadOnlyList<int[]> sounds, double speed = 0)
    {
        List<((int X, int Y, int Z)[] Pose, double At, int Sound)> steps = [];
        double at = 0;
        foreach (var clip in move.Clips)
        {
            var from = animations[clip.Animation];
            int last = clip.To < 0 ? from.Count - 1 : clip.To;
            if (clip.From < 0 || clip.From > last || last >= from.Count) throw new ArgumentException("A piece of an animation outside it.");
            for (int f = clip.From; f <= last; f++)
            {
                steps.Add((from[f], at, sounds[clip.Animation][f]));
                // (The sequels' frame length counts half updates, rounded up.)
                at += Math.Max(1, (lengths[clip.Animation][f] + 1) / 2);
            }
        }
        // A loop's last pose goes over into its first; any other ends with its last.
        double whole = move.Loops ? at : steps[^1].At;
        int count = whole <= 0 ? 1 : Math.Max(move.Loops ? 1 : 2, move.Frames);
        double each = count == 1 ? 1 : whole / (move.Loops ? count : count - 1);
        var frames = Enumerable.Range(0, count).Select(k => Pose(k * each)).ToList();
        int rate = count == 1 ? 32 : Math.Clamp((int)Math.Round(64 * move.Pace / each), 1, 64);
        if (move.Leaps && move.Loops && speed > 0) frames = Leap(frames, speed * 64 / rate);
        var given = Enumerable.Repeat(-1, count + move.Hold).ToArray();
        foreach (var (_, t, sound) in steps.Where(s => s.Sound >= 0))
        {
            int k = Math.Min(count - 1, (int)Math.Round(t / each));
            while (k < count - 1 && given[k] >= 0) k++;
            if (given[k] < 0) given[k] = sound;
        }
        for (int i = 0; i < move.Hold; i++) frames.Add(frames[^1]);
        return new(frames, (byte)rate, given, Math.Clamp((int)Math.Round(steps[Math.Min(move.Blow, steps.Count - 1)].At / each), 0, count - 1));

        (int X, int Y, int Z)[] Pose(double t)
        {
            int i = steps.Count - 1;
            while (i > 0 && steps[i].At > t + 1e-9) i--;
            var (a, start, _) = steps[i];
            bool end = i == steps.Count - 1;
            if (end && !move.Loops) return a;
            var b = steps[end ? 0 : i + 1].Pose;
            double k = Math.Clamp((t - start) / ((end ? whole : steps[i + 1].At) - start), 0, 1);
            return k < 1e-6 ? a : [.. a.Zip(b, (p, q) => (Mix(p.X, q.X, k), Mix(p.Y, q.Y, k), Mix(p.Z, q.Z, k)))];
        }
        static int Mix(int p, int q, double k) => (int)Math.Round(p + (q - p) * k);
    }

    /// <summary>The object goes on at one speed (<paramref name="advance"/>: how far from pose to pose): each pose is set back
    /// or ahead along its way (x) so that the creature stays where it stands while its feet are down and covers the round's
    /// whole way in the air.</summary>
    private static List<(int X, int Y, int Z)[]> Leap(List<(int X, int Y, int Z)[]> frames, double advance)
    {
        int n = frames.Count, floor = frames.Max(f => f.Max(v => v.Z));
        bool[] down = [.. frames.Select(f => f.Max(v => v.Z) > floor - 60)];
        // A step between two poses with its feet down in both is on the ground.
        bool[] still = [.. Enumerable.Range(0, n).Select(k => down[k] && down[(k + 1) % n])];
        int air = still.Count(s => !s);
        if (air == 0 || air == n) return frames;
        double[] ahead = new double[n];
        for (int k = 1; k < n; k++) ahead[k] = ahead[k - 1] + (still[k - 1] ? 0 : advance * n / air) - advance;
        double middle = (ahead.Min() + ahead.Max()) / 2;
        return [.. frames.Select((f, k) => f.Select(v => (v.X + (int)Math.Round(ahead[k] - middle), v.Y, v.Z)).ToArray())];
    }
}

/// <summary>The Stone Hill ram's behaviour as a brought creature uses it. The importer copies a kind's behaviour code from its
/// source level; the source of a kind with a <see cref="BroughtTemper"/> has the numbers in the ram's code (speeds, distances,
/// the pose a blow falls in) set for the creature. Nothing is added to the code or moved in it.</summary>
internal static class BroughtRam
{
    public const int Class = 0x079;
    private const uint Start = 0x800816DC, Tail = 0x80083E20;
    private static readonly RetailBytes Code = new(2356, 0xC3B3132B583D9E42UL), TailCode = new(88, 0x0989C28307D4CC45UL);

    /// <summary>The poses' numbers and flags of an object the ram's code reads: the pose shown and the one it goes over into.</summary>
    private const int Shown = 0x3E, Next = 0x3F;
    /// <summary>The move routine's flags: 1 and 4 keep to the ground's height, 16 stops before a drop or a step of 25 units.</summary>
    private const int OnGround = 5, StopAtEdges = 0x15;

    /// <summary>How near Spyro lets it begin its attack (editor units): so far that the way it still runs until the blow
    /// (its run fades into the attack over four updates) brings him well within its reach.</summary>
    public static int From(BroughtTemper t, int blow, double updatesPerFrame) =>
        Math.Clamp((int)Math.Round(0.7 * t.Reach + t.Lunge * (4 + blow * updatesPerFrame) / 16), t.Reach + 4, 240);

    public static UniversalOverlay With(UniversalOverlay donor, BroughtTemper t, BroughtTimed attack)
    {
        donor.Expect(Start, Code); donor.Expect(Tail, TailCode);
        if (attack.Blow < 1 || attack.Blow >= attack.Frames.Count - 1) throw new ArgumentException("The blow falls within the attack.");
        byte[] code = donor.Bytes.ToArray();
        void Set(uint address, int was, int now)
        {
            var at = code.AsSpan(checked((int)(address - UniversalOverlay.Base)));
            if (BinaryPrimitives.ReadInt16LittleEndian(at) != was) throw new InvalidDataException($"The ram's code at 0x{address:X8} is not as expected.");
            BinaryPrimitives.WriteInt16LittleEndian(at, checked((short)now));
        }
        // Standing: it turns to Spyro without spinning on the spot.
        Set(0x8008189C, 10, t.Watch);
        // Running at him: its speed and turn; it stops at a drop, and does not give up because he looks the other way.
        Set(0x80081A30, 4, t.Turn); Set(0x80081A54, 100, t.Run); Set(0x80081A48, OnGround, StopAtEdges);
        Set(0x80081AA0, 0x31, 0x81);
        // The attack: where it begins and how fast; from its blow on it slows down, and only then can it hurt him.
        Set(0x80081ACC, 0xED8, 16 * From(t, attack.Blow, attack.UpdatesPerFrame)); Set(0x80081B0C, 100, t.Lunge);
        Set(0x80081BD8, OnGround, StopAtEdges);
        Set(0x80081BEC, Shown, Next); Set(0x80081BF4, 5, attack.Blow + 1);
        Set(0x80081BF8, Branch(0x80081BF8, 0x80081C1C), Branch(0x80081BF8, 0x80081DEC));
        Set(0x80081C08, 0x51, t.Brake); Set(0x80081C10, -5, -t.Brake);
        Set(0x80081C24, 0x5DC, 16 * t.Reach);
        // Afterwards: it stands still from the first pose on, stays facing as it is (the ram's own animation turns it round),
        // and each animation that has played out goes over into the next from its last pose, not from its first.
        Set(0x80081E1C, 6, 0); Set(0x80081E50, OnGround, StopAtEdges); Set(0x80081E80, 0x80, 0);
        Set(0x80083E3C, Next, Shown); Set(0x80081EB0, Next, Shown); Set(0x80081EF0, Next, Shown);
        // Back to its place.
        Set(0x80081F44, 4, t.Turn + 1); Set(0x80081F68, 90, t.Back);
        return new(code, donor.Bindings);
    }

    private static int Branch(uint from, uint to) => (int)(to - from - 4) / 4;
}
