using System.Numerics;

namespace Spyro.Editor.Core.Hunter;

/// <summary>The movements made here for Hunter: walking, a cheetah's gallop and leap, and swimming. Paws and feet are put where
/// they belong (on the ground they move back as fast as he moves on), and arms and legs reach for them with their elbows and
/// knees bent the right way.</summary>
public sealed partial class HunterModel
{
    /// <summary>How far he gets in one round of a movement on the ground (model units): what his speed is matched with.</summary>
    public const float WalkStride = 1050, JogStride = 2200, RunStride = 3400, GallopStride = 5200;

    // ---- Reaching ----
    /// <summary>A value that goes round with a movement: smoothly from key to key and from the last to the first.</summary>
    private sealed class Round(params (double At, double Value)[] keys)
    {
        public double this[double t]
        {
            get
            {
                t -= Math.Floor(t); int n = keys.Length;
                (double At, double Value) Key(int i) { int turn = (int)Math.Floor(i / (double)n); var k = keys[i - turn * n]; return (k.At + turn, k.Value); }
                int a = -1; while (a + 1 < n && keys[a + 1].At <= t) a++;
                var (k0, k1, k2, k3) = (Key(a - 1), Key(a), Key(a + 1), Key(a + 2));
                double h = k2.At - k1.At, s = (t - k1.At) / h, m1 = (k2.Value - k0.Value) / (k2.At - k0.At) * h, m2 = (k3.Value - k1.Value) / (k3.At - k1.At) * h;
                double s2 = s * s, s3 = s2 * s;
                return (2 * s3 - 3 * s2 + 1) * k1.Value + (s3 - 2 * s2 + s) * m1 + (3 * s2 - 2 * s3) * k2.Value + (s3 - s2) * m2;
            }
        }
    }

    /// <summary>The turn that takes a bone lying along <paramref name="rest"/> to <paramref name="to"/>, with his right-hand side of it towards <paramref name="side"/>.</summary>
    private static Matrix4x4 Aim(Vector3 rest, Vector3 to, Vector3 side)
    {
        static Matrix4x4 Frame(Vector3 along, Vector3 side)
        {
            along = Vector3.Normalize(along); side = Vector3.Normalize(side - along * Vector3.Dot(side, along));
            return Rows(along, side, Vector3.Cross(along, side));
        }
        return Matrix4x4.Transpose(Frame(rest, Vector3.UnitY)) * Frame(to, side);
    }

    /// <summary>Arm or leg to <paramref name="target"/>, its elbow or knee towards <paramref name="bend"/>.</summary>
    private static void Reach(Pose pose, Bone upper, Bone lower, Bone end, Vector3 target, Vector3 bend, Vector3 side)
    {
        var from = pose.Place(upper); float a = Along(upper, lower).Length(), b = Along(lower, end).Length();
        var line = target - from; float d = Math.Clamp(line.Length(), MathF.Abs(a - b) + 20, a + b - 2); line = Vector3.Normalize(line);
        float along = (a * a - b * b + d * d) / (2 * d), off = MathF.Sqrt(Math.Max(0, a * a - along * along));
        var joint = from + line * along + Vector3.Normalize(bend - line * Vector3.Dot(bend, line)) * off;
        pose[upper] = Aim(Along(upper, lower), joint - from, side); pose[lower] = Aim(Along(lower, end), from + line * d - joint, side);
    }

    private static readonly int[] SoleL = [4, 5, 6, 7, 154], SoleR = [2, 3, 11, 12, 155], PalmL = [135, 136, 138, 139, 27, 28], PalmR = [0, 123, 124, 125, 60, 61];
    /// <summary>The ball of a foot from its ankle, standing.</summary>
    private static readonly Vector3 Ball = new(150, 0, 70);

    /// <summary>A leg with the ball of its foot at (<paramref name="x"/>, <paramref name="y"/>), the foot's lowest point <paramref name="up"/> above the ground.</summary>
    private void Step(Pose pose, bool left, double x, double y, double up, Matrix4x4 foot, Vector3 bend)
    {
        var (thigh, shin, ankle, sole) = left ? (Bone.ThighL, Bone.ShinL, Bone.FootL, SoleL) : (Bone.ThighR, Bone.ShinR, Bone.FootR, SoleR);
        float low = sole.Max(v => Vector3.TransformNormal(_rest[v] - Joints[(int)ankle], foot).Z);
        var ball = Vector3.TransformNormal(Ball, foot);
        Reach(pose, thigh, shin, ankle, new((float)x - ball.X, (float)y - ball.Y, (float)-up - low), bend, Vector3.UnitY);
        pose[ankle] = foot;
    }

    /// <summary>An arm with its wrist at <paramref name="x"/>, <paramref name="y"/> and the hand's lowest point <paramref name="up"/> above the ground.</summary>
    private void Paw(Pose pose, bool left, double x, double y, double up, Matrix4x4 hand, Vector3 bend)
    {
        var (arm, fore, wrist, palm) = left ? (Bone.ArmL, Bone.ForeL, Bone.HandL, PalmL) : (Bone.ArmR, Bone.ForeR, Bone.HandR, PalmR);
        float low = palm.Max(v => Vector3.TransformNormal(_rest[v] - Joints[(int)wrist], hand).Z);
        Reach(pose, arm, fore, wrist, new((float)x, (float)y, (float)-up - low), bend, Vector3.UnitY);
        pose[wrist] = hand;
    }

    private const double Turn = 2 * Math.PI;
    private static Matrix4x4 Rolled(double degrees) => Matrix4x4.CreateFromAxisAngle(Vector3.UnitX, (float)(degrees * Math.PI / 180));

    // ---- Walking ----
    public const int WalkFrames = 10, JogFrames = 10;
    private static readonly Round WalkX = new((0, 285), (0.2, 95), (0.4, -95), (0.6, -285), (0.74, -190), (0.88, 170)), WalkUp = new((0, 0), (0.2, 0), (0.4, 0), (0.6, 0), (0.74, 95), (0.88, 60)),
        WalkFoot = new((0, -20), (0.09, 0), (0.36, 4), (0.5, 24), (0.62, 52), (0.75, 40), (0.9, -14));

    /// <summary>Walking: heel first, over the flat foot and off the toes, hips and shoulders turning against each other.</summary>
    private Vector3[] Walking(double t)
    {
        double cos = Math.Cos(Turn * t), sin = Math.Sin(Turn * t);
        var pose = new Pose { Root = new(-55, (float)(-14 * Math.Sin(Turn * t)), (float)(-552 + 13 * Math.Cos(2 * Turn * t))) };
        var hips = Turned(9 * cos) * Rolled(-3 * sin); var chest = Turned(-10 * cos);
        pose[Bone.Pelvis] = Lean(3) * hips; pose[Bone.Spine] = Lean(4) * Turned(-2 * cos); pose[Bone.Chest] = Lean(4) * chest;
        pose[Bone.Head] = Lean(2 + 1.5 * Math.Cos(2 * Turn * t)) * Turned(-2 * cos);
        pose[Bone.Tail1] = Lean(4) * Turned(9 * cos); pose[Bone.Tail2] = Lean(3) * Turned(4 * cos + 9 * sin); pose[Bone.Tail3] = Lean(-4) * Turned(-8 * cos + 12 * sin);
        void Swing(double forward, Bone arm, Bone fore, Bone hand)
        {
            pose[arm] = Lean(-(4 + 27 * forward)) * chest; pose[fore] = Lean(-(24 + 33 * forward)) * chest; pose[hand] = Lean(-(20 + 33 * forward)) * chest;
        }
        Swing(-cos, Bone.ArmL, Bone.ForeL, Bone.HandL); Swing(cos, Bone.ArmR, Bone.ForeR, Bone.HandR);
        foreach (bool left in new[] { true, false })
        {
            double at = left ? t : t + 0.5; int side = left ? -1 : 1;
            Step(pose, left, WalkX[at] - 20, side * 165, WalkUp[at], Lean(WalkFoot[at]) * Turned(side * 9), new(1, side * 0.18f, 0));
        }
        return Skinned(pose);
    }

    // ---- The gallop ----
    public const int GallopFrames = 10;
    private static readonly Round
        Arch = new((0, -0.55), (0.14, -0.45), (0.3, 0.35), (0.46, 1), (0.6, 0.75), (0.76, 0.05), (0.88, -0.45)),
        Nose = new((0, 9), (0.2, -1), (0.34, -8), (0.5, -5), (0.7, 3), (0.86, 11)),
        High = new((0, 505), (0.12, 470), (0.24, 415), (0.36, 425), (0.47, 465), (0.6, 440), (0.74, 420), (0.88, 465)),
        ForeX = new((0, 400), (0.12, 335), (0.2, 70), (0.28, -195), (0.37, -330), (0.5, -260), (0.65, -40), (0.8, 190), (0.92, 380)),
        ForeUp = new((0, 175), (0.12, 0), (0.2, 0), (0.28, 0), (0.37, 120), (0.5, 170), (0.65, 190), (0.8, 235), (0.92, 260)),
        ForeHand = new((0, -48), (0.12, -62), (0.2, -72), (0.28, -30), (0.37, 45), (0.5, 60), (0.65, 40), (0.8, -5), (0.92, -30)),
        HindX = new((0, -540), (0.12, -470), (0.28, -190), (0.42, 210), (0.52, 385), (0.6, 330), (0.68, 60), (0.76, -210), (0.85, -430), (0.93, -545)),
        HindUp = new((0, 260), (0.12, 330), (0.28, 250), (0.42, 170), (0.52, 90), (0.6, 0), (0.68, 0), (0.76, 0), (0.85, 40), (0.93, 160)),
        HindFoot = new((0, 128), (0.12, 122), (0.28, 78), (0.42, 26), (0.52, -6), (0.6, 4), (0.68, 22), (0.76, 48), (0.85, 88), (0.93, 118));

    /// <summary>A cheetah's gallop at <paramref name="t"/> (0-1): stretched out in the air at 0, on one fore paw and then the
    /// other at a fifth, gathered in the air just before the half, pushing off with one hind paw and then the other at two thirds.</summary>
    private Vector3[] Galloping(double t)
    {
        var pose = GallopPose(t);
        var body = Skinned(pose);
        float deep = body.Take(BodyVertices).Max(p => p.Z);
        return deep <= 0 ? body : [.. body.Select(p => p with { Z = p.Z - deep })];
    }

    private Pose GallopPose(double t)
    {
        double arch = Arch[t], nose = Nose[t];
        var pose = new Pose();
        pose[Bone.Pelvis] = Lean(86 - nose - 27 * arch); pose[Bone.Spine] = Lean(86 - nose - 3 * arch); pose[Bone.Chest] = Lean(85 - nose + 22 * arch);
        pose[Bone.Head] = Lean(6 - 0.3 * nose + 5 * arch);
        pose[Bone.Tail1] = Lean(-6 - 0.5 * nose - 16 * arch); pose[Bone.Tail2] = Lean(-4 + 15 * Math.Cos(Turn * (t - 0.2))) * Turned(5 * Math.Sin(Turn * t));
        pose[Bone.Tail3] = Lean(-6 + 22 * Math.Cos(Turn * (t - 0.34))) * Turned(10 * Math.Sin(Turn * (t - 0.1)));
        // The middle between hips and shoulders goes evenly, at its height.
        pose.Root = Vector3.Zero;
        var middle = (pose.Place(Bone.ThighL) + pose.Place(Bone.ThighR) + pose.Place(Bone.ArmL) + pose.Place(Bone.ArmR)) / 4;
        pose.Root = new((float)(-60 - middle.X), 0, (float)(-High[t] - middle.Z));
        float hips = pose.Place(Bone.ThighL).X, shoulders = pose.Place(Bone.ArmL).X;
        foreach (bool left in new[] { true, false })
        {
            int side = left ? -1 : 1;
            double fore = t + (left ? 0.05 : -0.05), hind = t + (left ? 0.04 : -0.04);
            Paw(pose, left, shoulders + ForeX[fore] * 0.92, side * 135, ForeUp[fore], Lean(ForeHand[fore]), new(-1, side * 0.25f, 0.1f));
            Step(pose, left, hips + 60 + HindX[hind] * 0.9, side * (108 + 80 * Math.Max(0, arch)), HindUp[hind], Lean(HindFoot[hind]), new(1, side * 0.22f, -0.1f));
        }
        return pose;
    }

    /// <summary>The leap out of the gallop: off the hind paws, stretched out, and reaching for the ground.</summary>
    private IEnumerable<Vector3[]> Leaping()
    {
        foreach (var (at, up) in new[] { (0.9, 14.0), (0.98, 6.0), (0.04, -6.0), (0.09, -16.0) })
        {
            var body = Skinned(GallopPose(at)); var turn = Lean(-up); var middle = new Vector3(-60, 0, -470);
            yield return [.. body.Select(p => middle + Vector3.TransformNormal(p - middle, turn))];
        }
    }

    // ---- Swimming ----
    public const int StrokeFrames = 12, SwimFrames = 8;

    /// <summary>A place seen from a joint: <paramref name="ahead"/> along the body (towards the head), <paramref name="aside"/> outwards and <paramref name="under"/> towards the belly.</summary>
    private static Vector3 From(Pose pose, Bone joint, Matrix4x4 body, bool left, double ahead, double aside, double under) =>
        pose.Place(joint) + Vector3.TransformNormal(new((float)under, (float)(left ? -aside : aside), (float)-ahead), body);

    private static void Arm(Pose pose, bool left, Matrix4x4 body, double ahead, double aside, double under, Vector3 elbow, double hand = 0)
    {
        var (arm, fore, wrist) = left ? (Bone.ArmL, Bone.ForeL, Bone.HandL) : (Bone.ArmR, Bone.ForeR, Bone.HandR);
        Vector3 Way(Vector3 v) => Vector3.TransformNormal(new(v.Z, left ? -v.Y : v.Y, -v.X), body);
        Reach(pose, arm, fore, wrist, From(pose, arm, body, left, ahead, aside, under), Way(elbow), Vector3.TransformNormal(Vector3.UnitY, body));
        pose[wrist] = Lean(hand) * pose[fore];
    }

    /// <summary>The same for a leg; <paramref name="toes"/>: how far the foot is stretched from standing (0) to in line with the leg (90).</summary>
    private static void Leg(Pose pose, bool left, Matrix4x4 body, double ahead, double aside, double under, Vector3 knee, double toes, double outward = 0)
    {
        var (thigh, shin, ankle) = left ? (Bone.ThighL, Bone.ShinL, Bone.FootL) : (Bone.ThighR, Bone.ShinR, Bone.FootR);
        Vector3 Way(Vector3 v) => Vector3.TransformNormal(new(v.Z, left ? -v.Y : v.Y, -v.X), body);
        Reach(pose, thigh, shin, ankle, From(pose, thigh, body, left, ahead, aside, under), Way(knee), Vector3.TransformNormal(Vector3.UnitY, body));
        pose[ankle] = Lean(toes) * Turned(left ? -outward : outward) * body;
    }

    private static readonly Round
        PullAhead = new((0, 395), (0.1, 400), (0.22, 330), (0.36, 90), (0.48, -90), (0.58, -20), (0.72, 150), (0.86, 330)),
        PullAside = new((0, -90), (0.1, -80), (0.22, 170), (0.36, 270), (0.48, 120), (0.58, -70), (0.72, -110), (0.86, -100)),
        PullUnder = new((0, 20), (0.1, 25), (0.22, 60), (0.36, 130), (0.48, 190), (0.58, 175), (0.72, 110), (0.86, 45)),
        KickAhead = new((0, -485), (0.3, -485), (0.46, -330), (0.6, -170), (0.7, -230), (0.8, -400), (0.9, -480)),
        KickAside = new((0, -70), (0.3, -70), (0.46, 10), (0.6, 110), (0.7, 250), (0.8, 190), (0.9, 10)),
        KickUnder = new((0, 0), (0.3, 5), (0.46, 60), (0.6, 80), (0.7, 60), (0.8, 25), (0.9, 5)),
        KickToes = new((0, 82), (0.3, 80), (0.46, 60), (0.6, 12), (0.7, 18), (0.8, 55), (0.9, 80)),
        KickOut = new((0, 0), (0.3, 0), (0.46, 15), (0.6, 50), (0.7, 55), (0.8, 30), (0.9, 6)),
        BreastLift = new((0, 3), (0.12, 4), (0.36, -8), (0.5, -13), (0.66, -5), (0.84, 3));

    /// <summary>Swimming under water: a breast stroke. A long glide, the arms sweeping out and back, the legs drawn up and kicked.</summary>
    private Vector3[] BreastStroke(double t)
    {
        double lift = BreastLift[t];
        var pose = new Pose { Root = new(-260, 0, -600) };
        pose[Bone.Pelvis] = Lean(88 + 0.3 * lift); pose[Bone.Spine] = Lean(88 + 0.7 * lift); var chest = pose[Bone.Chest] = Lean(86 + lift);
        pose[Bone.Head] = Lean(14 + 0.8 * lift);
        pose[Bone.Tail1] = Lean(-2 + 7 * Math.Sin(Turn * (t - 0.55))); pose[Bone.Tail2] = Lean(12 * Math.Sin(Turn * (t - 0.7))); pose[Bone.Tail3] = Lean(17 * Math.Sin(Turn * (t - 0.85)));
        foreach (bool left in new[] { true, false })
        {
            Arm(pose, left, chest, PullAhead[t], PullAside[t], PullUnder[t], new(-0.15f, 1, 0.1f));
            Leg(pose, left, pose[Bone.Pelvis], KickAhead[t], KickAside[t], KickUnder[t], new(0.5f, 0.75f, 0.6f), KickToes[t], KickOut[t]);
        }
        return Skinned(pose);
    }

    /// <summary>Swimming fast under water: arms at his sides, a wave running down his whole body to his feet and tail.</summary>
    private Vector3[] DolphinKick(double t)
    {
        double Wave(double late, double size) => size * Math.Sin(Turn * (t - late));
        var pose = new Pose { Root = new(-260, 0, (float)(-600 + Wave(0.35, 34))) };
        pose[Bone.Head] = Lean(20 + Wave(0, 5)); var chest = pose[Bone.Chest] = Lean(88 + Wave(0.02, 10)); pose[Bone.Spine] = Lean(88 + Wave(0.16, 11)); pose[Bone.Pelvis] = Lean(88 + Wave(0.3, 15));
        pose[Bone.Tail1] = Lean(-2 + Wave(0.42, 13)); pose[Bone.Tail2] = Lean(Wave(0.56, 19)); pose[Bone.Tail3] = Lean(Wave(0.7, 25));
        foreach (bool left in new[] { true, false })
        {
            Arm(pose, left, chest, -315, -35, 60 + Wave(0.1, 14), new(0.2f, 1, -0.2f), 0);
            var (thigh, shin, foot) = left ? (Bone.ThighL, Bone.ShinL, Bone.FootL) : (Bone.ThighR, Bone.ShinR, Bone.FootR);
            // The knees bend only one way: the shins trail the thighs, then snap straight.
            double upper = 87 + Wave(0.44, 14), bend = 17 + Wave(0.36, 17);
            var close = Rolled(left ? -14 : 14);
            pose[thigh] = close * Lean(upper); pose[shin] = close * Lean(upper + bend); pose[foot] = Lean(upper + bend + 66 + Wave(0.62, 12));
        }
        return Skinned(pose);
    }

    private static readonly Round
        CrawlAhead = new((0, 385), (0.12, 380), (0.26, 220), (0.38, -20), (0.5, -270), (0.6, -270), (0.72, -60), (0.84, 210), (0.93, 345)),
        CrawlUnder = new((0, -10), (0.12, 70), (0.26, 230), (0.38, 315), (0.5, 170), (0.6, -40), (0.72, -190), (0.84, -200), (0.93, -110)),
        CrawlAside = new((0, -40), (0.12, -40), (0.26, 0), (0.38, -40), (0.5, 40), (0.6, 130), (0.72, 190), (0.84, 110), (0.93, 10));

    /// <summary>Swimming on the surface: a crawl with his head up, arm over arm, his body rolling with each pull and his feet fluttering.</summary>
    private Vector3[] Crawl(double t)
    {
        double roll = 17 * Math.Sin(Turn * (t - 0.02));
        var pose = new Pose { Root = new(-230, 0, (float)(-590 + 8 * Math.Sin(2 * Turn * t))) };
        pose[Bone.Pelvis] = Lean(68) * Rolled(0.5 * roll); pose[Bone.Spine] = Lean(66) * Rolled(0.8 * roll); var chest = pose[Bone.Chest] = Lean(62) * Rolled(roll);
        pose[Bone.Head] = Lean(2) * Rolled(0.25 * roll) * Turned(0.35 * roll);
        pose[Bone.Tail1] = Lean(-2) * Turned(9 * Math.Sin(Turn * t)); pose[Bone.Tail2] = Lean(4) * Turned(16 * Math.Sin(Turn * (t - 0.18))); pose[Bone.Tail3] = Lean(2) * Turned(22 * Math.Sin(Turn * (t - 0.36)));
        foreach (bool left in new[] { true, false })
        {
            double at = left ? t : t + 0.5, over = CrawlUnder[at] < 0 ? 1 : 0;
            Arm(pose, left, chest, CrawlAhead[at], CrawlAside[at], CrawlUnder[at], over > 0 ? new(0.1f, 0.8f, -0.8f) : new(0.2f, 1, -0.2f));
            Flutter(pose, left, 66, 3 * t, 15);
        }
        return Skinned(pose);
    }

    private static void Flutter(Pose pose, bool left, double body, double t, double size)
    {
        var (thigh, shin, foot) = left ? (Bone.ThighL, Bone.ShinL, Bone.FootL) : (Bone.ThighR, Bone.ShinR, Bone.FootR);
        double at = left ? t : t + 0.5, upper = body - 2 + size * Math.Sin(Turn * at), bend = 14 + 0.9 * size * Math.Sin(Turn * (at + 0.12));
        var close = Rolled(left ? -15 : 15);
        pose[thigh] = close * Lean(upper); pose[shin] = close * Lean(upper + bend); pose[foot] = Lean(upper + bend + 58);
    }

    /// <summary>Upright in the water: hands sculling out and in before his chest, feet treading in turn. On the surface
    /// (<paramref name="lean"/> small), or slower and leaning forward under it.</summary>
    private Vector3[] Treading(double t, double lean, double size)
    {
        double sin = Math.Sin(Turn * t), cos = Math.Cos(Turn * t);
        var pose = new Pose { Root = new((float)(-55 - 2.2 * lean), 0, (float)(-560 + 12 * size * Math.Sin(2 * Turn * t))) };
        pose[Bone.Pelvis] = Lean(lean + 6) * Turned(4 * size * sin); pose[Bone.Spine] = Lean(lean + 3); var chest = pose[Bone.Chest] = Lean(lean) * Turned(-4 * size * sin);
        pose[Bone.Head] = Lean(0.25 * lean - 2 + 2 * cos) * Turned(-3 * sin);
        pose[Bone.Tail1] = Lean(14 + 0.3 * lean) * Turned(10 * sin); pose[Bone.Tail2] = Lean(6) * Turned(16 * Math.Sin(Turn * (t - 0.17))); pose[Bone.Tail3] = Lean(-8) * Turned(24 * Math.Sin(Turn * (t - 0.34)));
        foreach (bool left in new[] { true, false })
        {
            double at = left ? t : t + 0.5, scull = Math.Sin(2 * Turn * t);
            Arm(pose, left, chest, -95 + 22 * size * Math.Cos(2 * Turn * t), 95 + 105 * size * scull, 205 - 45 * size * scull, new(-0.7f, 0.9f, -0.35f), -35);
            // Each foot goes round: down in front, back, and up behind.
            double a = Turn * at;
            Leg(pose, left, pose[Bone.Pelvis], -375 + 95 * size * Math.Sin(a), 25 + 20 * size * Math.Cos(a), 20 + 155 * size * Math.Cos(a), new(0.35f, 0.3f, 1), 38 - 26 * Math.Sin(a + 0.6), 12);
        }
        return Skinned(pose);
    }
}
