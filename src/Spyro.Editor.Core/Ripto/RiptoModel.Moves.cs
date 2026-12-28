using System.Numerics;
using Spyro.Editor.Core.Hunter;
using Clip = Spyro.Editor.Core.Hunter.HunterModel.Clip;

namespace Spyro.Editor.Core.Ripto;

/// <summary>Ripto's movements: which of his own poses he takes, and the ones made from them.</summary>
public sealed partial class RiptoModel
{
    // His own animations on the disc.
    private const int Stand = 0, Run = 1, Slam = 2, Raise = 4, Charge = 5, Leap = 6, Crouch = 8, Roar = 12, Reel = 14;
    public const int RunFrames = 12, ChargeFrames = 8, StrokeFrames = 12;

    // ---- Turning his parts ----
    /// <summary>One of his own frames in this model's size, facing straight ahead where he stands.</summary>
    private Vector3[] Own(int animation, int frame) => Larger([.. _own[animation].Frames[frame].Select(p => new Vector3(p.X, p.Y, p.Z) * Scale)]);
    /// <summary>His scepter, longer from his hand on and its head larger: he is small on the screen, and it is what he fights with.
    /// Below his hand it is short: that end came out of the back of his robe, where the camera is.</summary>
    private const float ScepterLong = 1.2f, ScepterThick = 1.5f, ScepterButt = 0.45f;
    private static Vector3[] Larger(Vector3[] p)
    {
        var hand = Mean(p, Fist); var head = Mean(p, ScepterHead) - hand; var along = Vector3.Normalize(head);
        foreach (int v in Scepter)
        {
            var d = p[v] - hand; float far = Vector3.Dot(d, along); var aside = d - far * along;
            far = Array.IndexOf(ScepterHead, v) >= 0 ? head.Length() * ScepterLong + (far - head.Length()) * ScepterThick : far * (far < 0 ? ScepterButt : ScepterLong);
            p[v] = hand + far * along + aside * ScepterThick;
        }
        return p;
    }
    private static Vector3 Mean(Vector3[] p, int[] of) { Vector3 m = default; foreach (int v in of) m += p[v] / of.Length; return m; }
    private static Vector3[] Moved(Vector3[] p, Vector3 by) => [.. p.Select(v => v + by)];
    private static Vector3[] Mixed(Vector3[] a, Vector3[] b, double share) => [.. a.Select((p, i) => Vector3.Lerp(p, b[i], (float)share))];
    /// <summary>His feet on the ground (0), or as far above it.</summary>
    private static Vector3[] Standing(Vector3[] p, double up = 0) => Moved(p, new(0, 0, (float)-up - Skirt.Max(v => p[v].Z)));
    /// <summary>His waist where it is when he stands: ahead, and to the side by a share of what it was.</summary>
    private Vector3[] Centred(Vector3[] p, float side = 0)
    {
        var (own, home) = (Mean(p, WaistRing), Mean(Own(Stand, 0), WaistRing));
        return Moved(p, new(home.X - own.X, (side - 1) * own.Y, 0));
    }

    /// <summary>Some parts turned about a place; vertices of <paramref name="half"/> go half the way.</summary>
    private static void Turn(Vector3[] p, Vector3 about, Matrix4x4 by, Func<int, bool> which, int[]? half = null)
    {
        for (int v = 0; v < p.Length; v++)
        {
            if (!which(v)) continue;
            var to = about + Vector3.TransformNormal(p[v] - about, by);
            p[v] = half != null && Array.IndexOf(half, v) >= 0 ? Vector3.Lerp(p[v], to, 0.5f) : to;
        }
    }
    private static Matrix4x4 Lean(double degrees) => HunterModel.Lean(degrees);
    private static Matrix4x4 Rolled(double degrees) => Matrix4x4.CreateFromAxisAngle(Vector3.UnitX, (float)(degrees * Math.PI / 180));
    private static bool Above(int v) => Parts[v] != Part.Skirt || Array.IndexOf(WaistRing, v) >= 0;
    private static bool Topmost(int v) => Parts[v] is Part.Head or Part.Collar;

    /// <summary>All above the waist bent forward.</summary>
    private static void Bend(Vector3[] p, double degrees) => Turn(p, Mean(p, WaistRing), Lean(degrees), Above, WaistRing);
    /// <summary>His head and his collar about the neck.</summary>
    private static void Nod(Vector3[] p, double degrees) => Turn(p, Mean(p, NeckRing), Lean(degrees), Topmost);
    private static void Arm(Vector3[] p, bool left, Matrix4x4 by)
    {
        int[] shoulder = left ? LeftShoulder : RightShoulder; var at = Mean(p, shoulder);
        Turn(p, at, by, v => left ? Parts[v] == Part.LeftArm : Parts[v] is Part.RightArm or Part.Scepter, shoulder);
    }
    private static readonly int[] Fist = [43, 44, 108, 109, 110, 111], ScepterHead = [.. Scepter.Except([41, 42, 70])];
    /// <summary>The scepter turned in his hand to point this way.</summary>
    private static void Point(Vector3[] p, float ahead, float right, float down)
    {
        var hand = Mean(p, Fist); Vector3 from = Vector3.Normalize(p[ScepterTip] - hand), to = Vector3.Normalize(new(ahead, right, down)), axis = Vector3.Cross(from, to);
        if (axis.Length() < 1e-4f) return;
        Turn(p, hand, Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Atan2(axis.Length(), Vector3.Dot(from, to))), v => Parts[v] == Part.Scepter);
    }

    /// <summary>His collar by rows, from his neck to its edge, each from his left to his right.</summary>
    private static readonly int[][] CollarRows = [[173, 182, 185, 186, 102, 103, 104], [61, 183, 50, 51, 55, 101, 65], [62, 184, 54, 52, 53, 100, 63]];
    /// <summary>How far it leans from straight behind him to straight up as he stands (degrees), and how much of a lean its rows take: it bends
    /// from his neck on.</summary>
    private const double CollarUp = 58;
    private static readonly double[] RowBends = [0.55, 0.85, 1];
    /// <summary>His collar: high, stiff, narrow at his neck and wide at its edge, open to the front like a cobra's hood. It keeps the shape it
    /// has as he stands in the game, whatever he does; it leans back in the wind, and its edge flutters. (It is no cloak: made to hang down his
    /// back, it was not he any more, 2026-12-27.)</summary>
    /// <param name="up">Its lean: 0 straight behind him, 90 straight up; <see cref="CollarUp"/> as he stands.</param>
    /// <param name="flutter">How far its edge goes up and down, at <paramref name="t"/> of its round, and by <paramref name="swing"/> to the sides.</param>
    /// <param name="open">How wide it is, of its own width.</param>
    private void Collar(Vector3[] p, double up, double t = 0, double flutter = 0, double swing = 0, double open = 1, double lift = 0)
    {
        var own = Own(Stand, 0); Vector3 from = Mean(own, NeckRing), neck = Mean(p, NeckRing);
        // (As his shoulders are turned, and up is up.)
        var side = Vector3.Normalize(p[91] - p[92]); var back = Vector3.Normalize(Vector3.Cross(new(0, 0, 1), side)); if (back.X > 0) back = -back; var high = Vector3.Cross(back, side); if (high.Z > 0) high = -high;
        for (int row = 0; row < 3; row++)
            for (int k = 0; k < 7; k++)
            {
                var d = own[CollarRows[row][k]] - from; double turn = (up - CollarUp) * RowBends[row] * Math.PI / 180, sin = Math.Sin(turn), cos = Math.Cos(turn), out_ = row / 2.0, wing = Math.Abs(k - 3) / 3.0;
                double behind = -d.X * cos + d.Z * sin, above = -d.Z * cos - d.X * sin, wave = 2 * Math.PI * t - 1.1 * row;
                double lean = up * Math.PI / 180, flap = flutter * out_ * Math.Sin(wave - 0.9 * wing) + lift * wing * wing * out_;   // (across its face)
                behind -= flap * Math.Sin(lean); above += flap * Math.Cos(lean);
                p[CollarRows[row][k]] = neck + side * (float)(d.Y * (1 + (open - 1) * (row + 1) / 3) + swing * out_ * Math.Sin(wave)) + back * (float)behind + high * (float)above;
            }
    }

    /// <summary>How his collar stands in a pose: its lean (0 straight behind him, 90 straight up), how far its edge is from his neck, and how wide it is at his neck and at its edge.</summary>
    internal static (double Up, double Far, double Narrow, double Wide) CollarOf(Vector3[] p)
    {
        var edge = Mean(p, CollarRows[2]) - Mean(p, NeckRing);
        return (Math.Atan2(-edge.Z, -edge.X) * 180 / Math.PI, edge.Length(), (p[CollarRows[0][0]] - p[CollarRows[0][^1]]).Length(), (p[CollarLeft] - p[CollarRight]).Length());
    }

    /// <summary>The skirt and legs of one frame and all above of another, waist on waist.</summary>
    private static Vector3[] Joined(Vector3[] legs, Vector3[] above)
    {
        var by = Mean(legs, WaistRing) - Mean(above, WaistRing);
        return [.. legs.Select((p, v) => Parts[v] == Part.Skirt ? p : above[v] + by)];
    }

    // ---- His movements ----
    public override IReadOnlyList<Vector3[]> Frames(Clip clip)
    {
        lock (_made) return _made.TryGetValue(clip, out var known) ? known : _made[clip] = [.. Made(clip).Select(f => f.Select(p => p * Drawn).ToArray())];
    }

    private IReadOnlyList<Vector3[]> Made(Clip clip)
    {
        IReadOnlyList<Vector3[]> Owns(int animation, params int[] frames) => [.. frames.Select(f => Standing(Centred(Own(animation, f))))];
        IReadOnlyList<Vector3[]> Rounds(int frames, Func<double, Vector3[]> at) => [.. Enumerable.Range(0, frames).Select(i => at(i / (double)frames))];
        return clip switch
        {
            Clip.Standing or Clip.Talking => [.. Enumerable.Range(0, _own[Stand].Frames.Count).Select(f => Own(Stand, f))],
            Clip.Walking => Rounds(RunFrames, t => { var p = Mixed(Standing(Own(Stand, 0)), Running(t), 0.55); Collar(p, 52, t, 28, 22); return p; }),
            Clip.Jogging or Clip.Running => Rounds(RunFrames, Running),
            Clip.Stopping => [.. new[] { 14, 20, 13, 5 }.Select((back, i) => Skidding(back))],
            Clip.Jumping => Owns(Leap, 1, 2),
            Clip.Falling => Owns(Leap, 4, 5),
            Clip.Landing => Owns(Leap, 7, 10),
            Clip.Gallop => Rounds(ChargeFrames, Headbutt),
            Clip.GallopLeap => [HeadbuttLeap(8, 0), HeadbuttLeap(3, 0.4), HeadbuttLeap(-4, 1), HeadbuttLeap(-10, 1)],
            Clip.WingsFlap => Rounds(8, t => Sailing(26 * Math.Sin(2 * Math.PI * t), 4 * Math.Cos(2 * Math.PI * t), t - 0.2)),
            Clip.WingsGlide => Rounds(4, t => Sailing(5 * Math.Sin(2 * Math.PI * t), 0, t)),
            Clip.Shoot => [.. Enumerable.Range(0, 5).Select(Shooting)],
            Clip.ShootRunning => Rounds(RunFrames, t => CastingAsHeRuns(t, 1)),
            Clip.ShootRunningAway => Rounds(RunFrames, t => CastingAsHeRuns(t, ShotAway)),
            Clip.ShootAir => [.. Enumerable.Range(0, 5).Select(i => Joined(Standing(Centred(Own(Leap, 4))), Shooting(i)))],
            Clip.Strike => [.. Enumerable.Range(0, HunterModel.StrikeFrames).Select(Slamming)],
            Clip.Blow => [.. Enumerable.Range(HunterModel.StrikeHeld, HunterModel.StrikeFrames - HunterModel.StrikeHeld).Select(i => Joined(Running(0.13 * i), Slamming(i)))],
            // (He runs on under it: his robe is all that is seen of his legs.)
            Clip.StrikeLegs => [],
            Clip.Hurt => Owns(Reel, 5, 7, 9, 6),
            Clip.Dying => [.. new[] { 5, 24, 50, 76, 88, 88 }.Select(Toppled)],
            Clip.Rolling => Rounds(8, t => Tumbling(360 * t)),
            Clip.Treading => Rounds(StrokeFrames, t => Swimming(t, 12, 4, 56)),
            Clip.Paddling => Rounds(StrokeFrames, t => Swimming(t, 52, 40, 42)),
            Clip.Drifting => Rounds(StrokeFrames, t => Swimming(t, 38, 26, 48, 0.5)),
            Clip.Swimming => Rounds(StrokeFrames, t => Swimming(t, 78, 58, 34)),
            Clip.SwimmingFast => Rounds(ChargeFrames, Diving),
            Clip.Climbing => Rounds(8, Climbing),
            Clip.Sitting => Rounds(8, t => Listening(t)),
            Clip.Flattened => [[.. Own(Stand, 0).Select(p => new Vector3(p.X * 1.3f, p.Y * 1.5f, p.Z * 0.04f))]],
            _ => throw new ArgumentOutOfRangeException(nameof(clip)),
        };
    }

    /// <summary>A pose between two of an animation's frames, which goes round.</summary>
    private Vector3[] Between(int animation, double t)
    {
        int n = _own[animation].Frames.Count; double at = (t - Math.Floor(t)) * n; int a = (int)at;
        return Mixed(Own(animation, a), Own(animation, (a + 1) % n), at - a);
    }

    /// <summary>His own run, which throws him from side to side, with most of that taken out: the camera is behind him now.</summary>
    private Vector3[] Running(double t)
    {
        var p = Centred(Between(Run, t), 0.3f); Bend(p, 11); Nod2(p, -7);
        // (The wind of his run lays it back a little, and it goes up and down with his steps.)
        Collar(p, 41 - 7 * Math.Cos(4 * Math.PI * t), t, 34, 26);
        return p;
    }

    private Vector3[] Skidding(double back)
    {
        var p = Mixed(Own(Stand, 0), Standing(Centred(Own(Leap, 8))), 0.7); Turn(p, Vector3.Zero, Lean(-back), _ => true); Collar(p, CollarUp + back, back / 40, 20);
        return Standing(Moved(p, new((float)back * 6, 0, 0)));
    }

    /// <summary>The headbutt: he runs bent forward, his head down and his horn straight ahead, the collar laid back by the wind.</summary>
    private Vector3[] Headbutt(double t)
    {
        var legs = Standing(Centred(Between(Charge, t), 0.3f), 30 + 30 * Math.Cos(4 * Math.PI * t)); double bob = Math.Cos(4 * Math.PI * t);
        var above = Own(Slam, 12);
        // (The scepter out of the way, back along his side.)
        Bend(above, -24); Nod2(above, 14 + 3 * bob); Arm(above, false, Lean(46)); Arm(above, true, Lean(46)); Point(above, -1, 0.25f, -0.18f);
        var p = Joined(legs, above); Turn(p, Mean(p, WaistRing), Rolled(6 * Math.Sin(2 * Math.PI * t)), v => Parts[v] != Part.Skirt); Collar(p, 24 - 5 * bob, t, 42, 30, 0.94);
        return p;
    }

    private Vector3[] HeadbuttLeap(double down, double tucked)
    {
        var legs = Mixed(Centred(Between(Charge, 0.25)), Centred(Own(Leap, 4)), tucked);
        var p = Joined(Standing(legs), Headbutt(0.25)); Turn(p, Mean(p, WaistRing), Lean(down), _ => true);
        return p;
    }

    /// <summary>When the scepter points ahead and the lightning leaves it (<see cref="Frames"/> of <see cref="Clip.Shoot"/>).</summary>
    public const int ShotAway = 3;
    /// <summary>Casting: the scepter goes up, back over his shoulder, and is thrust ahead with both hands.</summary>
    private Vector3[] Shooting(int step)
    {
        var p = step switch { 0 => Own(Raise, 3), 1 => Own(Raise, 5), 2 => Mixed(Own(Raise, 7), Own(Raise, 1), 0.35), 3 => Own(Raise, 0), _ => Own(Raise, 1) };
        p = Standing(Centred(p));
        if (step == ShotAway) Bend(p, 8);
        // (The collar out of the way of what he aims at, and thrown back when the lightning leaves.)
        Collar(p, step switch { 0 => 54, 1 => 46, 2 => 44, ShotAway => 32, _ => 42 }, 0.1 * step, step == ShotAway ? 30 : 12);
        return p;
    }

    /// <summary>His own slam: the scepter goes up over his shoulder and comes down ahead of him with all of his weight.</summary>
    private Vector3[] Slamming(int step)
    {
        var p = Standing(Centred(step switch { 0 => Own(Slam, 4), HunterModel.StrikeHeld => Own(Slam, 7), 2 => Own(Slam, 10), HunterModel.StrikeHit => Own(Slam, 11), 4 => Own(Slam, 12), _ => Own(Slam, 14) }));
        // (It comes down a little to his right: right before him, he and his collar would hide the scepter from the camera behind him.)
        double right = step switch { 0 or HunterModel.StrikeHeld => 0, 2 => 14, HunterModel.StrikeHit => 24, 4 => 26, _ => 20 };
        Turn(p, Mean(p, WaistRing), HunterModel.Turned(right), v => Parts[v] != Part.Skirt);
        // (The collar swings up behind him with the blow; in the game it flies over his head, and nothing else of him could be seen.)
        Collar(p, step switch { 0 => 48, HunterModel.StrikeHeld => 36, 2 => 46, HunterModel.StrikeHit => 50, 4 => 54, _ => 52 }, 0.15 * step, 16);
        return p;
    }

    private Vector3[] CastingAsHeRuns(double t, int step)
    {
        var p = Joined(Running(t), Shooting(step)); Turn(p, Mean(p, WaistRing), Rolled(3 * Math.Sin(2 * Math.PI * t)), v => Parts[v] != Part.Skirt);
        Collar(p, 41 - 7 * Math.Cos(4 * Math.PI * t), t, 34, 26);
        return p;
    }

    /// <summary>His collar as a sail: lying forward, arms out, the collar opened wide behind his head and
    /// beating (<paramref name="beat"/>: how far its sides are up).</summary>
    private Vector3[] Sailing(double beat, double nose, double wave)
    {
        var p = Centred(Own(Leap, 3)); 
        Arm(p, true, Rolled(62)); Arm(p, false, Rolled(-62));
        Turn(p, Mean(p, WaistRing), Lean(62 + nose), _ => true);
        Nod2(p, -46); Collar(p, 26 - nose, wave, 26, 0, 1.6, 7 * beat);
        var middle = Mean(p, WaistRing); return Moved(p, new(-middle.X, 0, -560 - middle.Z));
    }
    /// <summary>His head alone.</summary>
    private static void Nod2(Vector3[] p, double degrees) => Turn(p, Mean(p, NeckRing), Lean(degrees), v => Parts[v] == Part.Head);

    /// <summary>Tipped over backwards about his heels.</summary>
    private Vector3[] Toppled(int back)
    {
        var p = Mixed(Own(Stand, 0), Standing(Centred(Own(Leap, 4))), Math.Min(1, back / 50.0));
        Turn(p, Vector3.Zero, Lean(-back), _ => true);
        float down = Skirt.Concat(Chest).Max(v => p[v].Z);
        return [.. p.Select(v => v with { X = v.X + back * 5, Z = Math.Min(0, v.Z - down) })];
    }

    private Vector3[] Tumbling(double degrees)
    {
        var p = Standing(Centred(Own(Roar, 2))); Point(p, 0.3f, -1, 0); Collar(p, 74);
        var middle = Mean(p, [.. WaistRing, .. NeckRing]);
        Turn(p, middle, Rolled(degrees), _ => true);
        return Moved(p, new(0, 0, -Enumerable.Range(0, Body).Where(v => Parts[v] is not (Part.Scepter or Part.Collar)).Max(v => p[v].Z)));
    }

    /// <summary>In the water: his run's legs and arms, lying forward by <paramref name="lean"/> with his head up again by
    /// <paramref name="up"/>, the collar laid back by the water, up by <paramref name="collar"/> degrees.</summary>
    private Vector3[] Swimming(double t, double lean, double up, double collar, double size = 1)
    {
        var p = Mixed(Centred(Own(Leap, 4)), Centred(Between(Run, t), 0.1f), 0.8 * size); double sin = Math.Sin(2 * Math.PI * t), cos = Math.Cos(2 * Math.PI * t);
        Arm(p, true, Rolled(34 + 26 * sin) * Lean(-40 * cos * size)); Arm(p, false, Rolled(-34 + 26 * sin) * Lean(40 * cos * size));
                Turn(p, Mean(p, WaistRing), Rolled(7 * sin) * Lean(lean), _ => true); Nod2(p, -up); Point(p, 1, 0.3f + 0.2f * (float)sin, 0.35f); Collar(p, collar, t - 0.2, 46, 34);
        var middle = Mean(p, WaistRing); return Moved(p, new(-middle.X, -middle.Y, -560 + 10 * (float)Math.Sin(4 * Math.PI * t) - middle.Z));
    }

    /// <summary>Fast under water: his horn ahead, the scepter before him.</summary>
    private Vector3[] Diving(double t)
    {
        double wave = Math.Sin(2 * Math.PI * t); var p = Joined(Centred(Between(Charge, t), 0.1f), Own(Leap, 4));
        Arm(p, true, Lean(40));
        Turn(p, Mean(p, WaistRing), Lean(86 + 5 * wave), _ => true); Nod2(p, -44 - 4 * wave); Point(p, 1, 0, 0.1f); Collar(p, 22, t - 0.2, 44, 26, 0.94);
        var middle = Mean(p, WaistRing); return Moved(p, new(-middle.X, -middle.Y, -560 - middle.Z));
    }

    private Vector3[] Climbing(double t)
    {
        var p = Mixed(Centred(Own(Leap, 4)), Centred(Between(Run, t), 0.15f), 0.5); double sin = Math.Sin(2 * Math.PI * t);
        Arm(p, true, Lean(-125 - 28 * sin)); Arm(p, false, Lean(-125 + 28 * sin)); Nod(p, -10); Point(p, -0.5f, 0.5f, -1); Collar(p, 50, t, 24, 24);
        return Standing(p, 20 * Math.Abs(sin));
    }

    /// <summary>He listens crouched and grinning: a talk's camera is set for Spyro's height.</summary>
    private Vector3[] Listening(double t)
    {
        var p = Centred(Own(Roar, 2)); Nod(p, -12 + 2 * Math.Sin(2 * Math.PI * t)); Collar(p, CollarUp + 2, t, 10);
        return Standing(p);
    }

    // ---- When he does what ----
    private const double Pace = 0.42, Rush = 0.5;
    public override IReadOnlyDictionary<int, HunterPlayer.Move> Moves { get; } = new Dictionary<int, HunterPlayer.Move>(HunterPlayer.Moves)
    {
        [0] = new(Clip.Standing, 0.24), [9] = new(Clip.Standing, 0.24), [19] = new(Clip.Standing, 0.24), [20] = new(Clip.Standing, 0.24), [36] = new(Clip.Standing, 0.24),
        [8] = new(Clip.Talking, 0.24), [38] = new(Clip.Talking, 0.24), [56] = new(Clip.Talking, 0.24), [57] = new(Clip.Talking, 0.24), [58] = new(Clip.Talking, 0.24), [59] = new(Clip.Talking, 0.24),
        [1] = new(Clip.Walking, Pace), [2] = new(Clip.Running, Pace), [22] = new(Clip.Running, Pace),
        [7] = new(Clip.Shoot, 0, new(0, Clip.Shoot, 1), new(1, Clip.Shoot, 2), new(2, Clip.Shoot, 3), new(5, Clip.Shoot, 4), new(7, Clip.Shoot, 0)),
        [12] = new(Clip.Gallop, Rush), [25] = new(Clip.Gallop, Rush), [61] = new(Clip.Gallop, Rush),
    };
}
