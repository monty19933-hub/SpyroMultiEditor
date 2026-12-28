using System.Numerics;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter's blow: he comes up out of his gallop, both hands on the lower limb of his bow, and swings it like a bat.</summary>
public sealed partial class HunterModel
{
    /// <summary>One moment of the swing: how far his chest is turned to his right and leans ahead, where his hands are (from the middle of
    /// his shoulders: ahead, to his right, down), and where the bow points (degrees to his right of straight ahead, and up).</summary>
    private readonly record struct Swing(double Chest, double Lean, Vector3 Hands, double Aside, double Up);
    private static readonly Swing[] Swings =
    [
        new(20, 20, new(170, 60, 210), 100, 60),        // the bow comes off his back
        new(56, 10, new(40, 170, 40), 158, 40),        // over his right shoulder
        new(24, 22, new(230, 130, 130), 62, 16),        // round
        new(-14, 30, new(330, -10, 230), 0, -14),      // the hit
        new(-48, 26, new(190, -170, 170), -98, 6),     // through
        new(-40, 26, new(90, -160, 130), -140, 36),    // and out
    ];

    /// <summary>His legs under it: pushing off out of the gallop (0), and in the leap (1).</summary>
    private Pose Leap(int step, double turned)
    {
        bool rising = step == 0;
        var pose = new Pose { Root = rising ? new(-90, 0, -560) : new(-90, 0, -555) };
        pose[Bone.Pelvis] = Lean(rising ? 52 : 34) * Turned(turned);
        pose[Bone.Tail1] = Lean(rising ? 4 : 22) * Turned(0.5 * turned); pose[Bone.Tail2] = Lean(rising ? 2 : 30); pose[Bone.Tail3] = Lean(rising ? -6 : 12);
        foreach (bool left in new[] { true, false })
            if (rising) Leg(pose, left, pose[Bone.Pelvis], -430, 10, left ? 40 : -120, new(0.4f, 0.1f, 1), left ? 30 : 60);
            else Leg(pose, left, pose[Bone.Pelvis], left ? -235 : -215, 25, left ? 270 : -300, left ? new(0.5f, 0.1f, 1) : new(0.1f, 0.1f, 1), left ? 8 : 84);
        return pose;
    }

    private Vector3[] Rising() { var pose = Leap(0, 0); pose[Bone.Spine] = Lean(40); pose[Bone.Chest] = Lean(34); pose[Bone.Head] = Lean(2); return Batting(pose, Swings[0] with { Lean = 34 }); }
    private Vector3[] Striking(int step) => Batting(Leap(1, 0.35 * Swings[step].Chest), Swings[step]);

    private Vector3[] Batting(Pose pose, Swing now)
    {
        pose[Bone.Spine] = Lean(0.7 * now.Lean) * Turned(0.7 * now.Chest); pose[Bone.Chest] = Lean(now.Lean) * Turned(now.Chest); pose[Bone.Head] = Lean(0.3 * now.Lean) * Turned(0.12 * now.Chest);
        double aside = now.Aside * Math.PI / 180, up = now.Up * Math.PI / 180;
        // The belly of the bow goes first, turned half down: from behind him its curve is seen all the way round.
        Vector3 along = new((float)(Math.Cos(aside) * Math.Cos(up)), (float)(Math.Sin(aside) * Math.Cos(up)), (float)-Math.Sin(up)), level = new((float)Math.Sin(aside), (float)-Math.Cos(aside), 0);
        var ahead = Vector3.Normalize(0.62f * level - 0.78f * Vector3.Cross(level, along));
        var hands = (pose.Place(Bone.ArmL) + pose.Place(Bone.ArmR)) / 2 + now.Hands;
        foreach (bool left in new[] { true, false })
        {
            var (arm, fore, wrist) = left ? (Bone.ArmL, Bone.ForeL, Bone.HandL) : (Bone.ArmR, Bone.ForeR, Bone.HandR);
            Reach(pose, arm, fore, wrist, hands + along * (left ? -10 : 90) - ahead * 20, new(-0.35f, left ? -0.8f : 0.8f, 0.6f), Vector3.UnitY);
            pose[wrist] = pose[fore];
        }
        return Whole(Skinned(pose), null, new(hands, HunterGear.StringRest, true) { Along = along, Ahead = ahead });
    }
}
