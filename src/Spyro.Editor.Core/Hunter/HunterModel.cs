using System.Numerics;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter the cheetah as somebody to play, read from the user's own Spyro: Year of the Dragon disc.
/// <list type="bullet">
/// <item>His body, standing, talking, two-legged run, skidding to a stop and his leap: Sunrise Spring's Hunter (object class
/// 416, 158 vertices). His wings and his flying: Harbor Speedway's Hunter (class 12), whose flying animations have the
/// same body (its vertices in another order, <see cref="FlyingOrder"/>) and 15 vertices of wings.</item>
/// <item>What neither game has is made here from his standing body: a cheetah's gallop on all fours and drawing a bow. The
/// body is divided into bones (<see cref="Bone"/>, by vertex number; found from which vertices keep their distances in
/// all his animations), and each made frame turns the bones about their joints.</item>
/// <item>The bow, its arrow and the quiver are this editor's own small models: on his back, or in his hands.</item>
/// </list>
/// Axes as the games' object models': x forward, y to his right, z down; the ground at z 0; about 1,540 units tall.</summary>
public sealed partial class HunterModel : PlayerFigure
{
    public const int HomeLevel = 0, HomeClass = 416, FlyingLevel = 32, FlyingClass = 12;
    public const int BodyVertices = 158, WingVertices = 15;
    private const int Bow0 = BodyVertices + WingVertices;

    /// <summary>The flying Hunter's vertices by the standing one's numbers (158 and above: his wings).</summary>
    public static readonly int[] FlyingOrder =
    [
        158, 159, 35, 160, 6, 74, 15, 14, 71, 23, 65, 24, 67, 68, 25, 4, 7, 55, 19, 17, 31, 30, 44, 33, 26, 32, 36, 34, 54, 56,
        39, 40, 41, 42, 161, 5, 18, 28, 27, 10, 162, 60, 61, 163, 47, 49, 43, 48, 51, 53, 52, 50, 46, 45, 38, 37, 22, 58, 57, 66,
        59, 62, 63, 64, 21, 20, 16, 11, 2, 12, 3, 72, 164, 1, 165, 29, 73, 13, 166, 8, 9, 69, 70, 167, 111, 110, 106, 107, 76, 85,
        118, 87, 88, 89, 102, 101, 103, 90, 91, 94, 93, 168, 169, 92, 170, 171, 129, 130, 131, 156, 153, 154, 151, 126, 122, 132, 133, 134, 136, 135,
        137, 139, 138, 128, 123, 125, 127, 124, 0, 152, 140, 141, 142, 145, 143, 144, 172, 146, 147, 148, 149, 150, 155, 157, 120, 121, 119, 104, 83, 81,
        84, 117, 116, 86, 96, 100, 98, 99, 95, 97, 115, 114, 80, 79, 77, 75, 105, 82, 108, 113, 112, 78, 109,
    ];

    // ---- Bones ----
    public enum Bone { Pelvis, Spine, Chest, Head, ArmL, ForeL, HandL, ArmR, ForeR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR, Tail1, Tail2, Tail3 }
    public const int Bones = 19;
    private static readonly Bone[] Parents =
    [
        Bone.Pelvis, Bone.Pelvis, Bone.Spine, Bone.Chest, Bone.Chest, Bone.ArmL, Bone.ForeL, Bone.Chest, Bone.ArmR, Bone.ForeR,
        Bone.Pelvis, Bone.ThighL, Bone.ShinL, Bone.Pelvis, Bone.ThighR, Bone.ShinR, Bone.Pelvis, Bone.Tail1, Bone.Tail2,
    ];
    /// <summary>Where each bone turns, in the standing pose (left: y below 0).</summary>
    private static readonly Vector3[] Joints =
    [
        new(-70, 0, -560), new(-58, 0, -830), new(-10, 0, -1000), new(-60, 0, -1235),
        new(-10, -190, -1090), new(-70, -275, -970), new(5, -272, -808), new(-10, 190, -1090), new(-70, 278, -966), new(10, 264, -806),
        new(-30, -130, -540), new(-75, -185, -255), new(-130, -240, -70), new(-30, 130, -540), new(-75, 185, -255), new(-130, 222, -70),
        new(-235, 0, -590), new(-506, 0, -540), new(-776, 0, -604),
    ];
    /// <summary>Each vertex's bones: (first, second, the second's share in tenths); listed by bone pair.</summary>
    private static readonly (Bone A, Bone B, int Tenths, int[] Vertices)[] Skin =
    [
        (Bone.Head, Bone.Head, 0, [38, 39, 40, 42, 87, 88, 89, 90, 95, 98, 99, 100, 101, 102, 103, 104, 37, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 75, 76, 77,
            78, 79, 80, 81, 82, 83, 84, 85, 86, 96, 97, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117, 118]),
        (Bone.Head, Bone.Chest, 5, [36, 41, 91, 92, 93, 94]),
        (Bone.Chest, Bone.Chest, 0, [34, 35, 54, 55]),
        (Bone.Chest, Bone.ArmL, 3, [33, 68, 25, 67]), (Bone.Chest, Bone.ArmR, 3, [56, 66, 57, 58]),
        (Bone.Spine, Bone.Chest, 6, [65, 119, 120, 121, 129]),
        (Bone.Pelvis, Bone.Spine, 5, [21, 22, 23, 24]),
        (Bone.ArmL, Bone.ForeL, 5, [26, 30, 31, 32]), (Bone.ArmR, Bone.ForeR, 5, [59, 62, 63, 64]),
        (Bone.ForeL, Bone.HandL, 4, [132, 133, 134, 137]), (Bone.ForeR, Bone.HandR, 4, [122, 126, 127, 128]),
        (Bone.HandL, Bone.HandL, 0, [135, 136, 138, 139, 27, 28]), (Bone.HandR, Bone.HandR, 0, [0, 123, 124, 125, 60, 61]),
        (Bone.Pelvis, Bone.Pelvis, 0, [71, 72]), (Bone.Pelvis, Bone.Tail1, 5, [20, 130, 140, 146]),
        (Bone.Pelvis, Bone.ThighL, 4, [69, 70, 131]), (Bone.Pelvis, Bone.ThighR, 4, [29, 73, 147]),
        (Bone.ThighL, Bone.ShinL, 5, [15, 8, 74, 152, 9, 156]), (Bone.ThighR, Bone.ShinR, 5, [13, 14, 1, 157, 10, 148]),
        (Bone.ShinL, Bone.ShinL, 0, [151]), (Bone.ShinR, Bone.ShinR, 0, [149]),
        (Bone.ShinL, Bone.FootL, 5, [153]), (Bone.ShinR, Bone.FootR, 5, [150]),
        (Bone.FootL, Bone.FootL, 0, [4, 5, 6, 7, 154]), (Bone.FootR, Bone.FootR, 0, [2, 3, 11, 12, 155]),
        (Bone.Tail1, Bone.Tail2, 5, [16, 17, 18, 141]), (Bone.Tail2, Bone.Tail3, 5, [19, 142, 143, 145]), (Bone.Tail3, Bone.Tail3, 0, [144]),
    ];

    private readonly Vector3[] _rest;
    private readonly IReadOnlyList<YotdAnimation> _home, _flying;
    private readonly (Bone A, Bone B, float Share)[] _skin = new (Bone, Bone, float)[BodyVertices];
    public override string Name => "Hunter";
    /// <summary>Body and wings, then the bow, arrow and quiver in plain colours.</summary>
    public override int Vertices => Bow0 + HunterGear.Count;
    public override IReadOnlyDictionary<int, HunterPlayer.Move> Moves => HunterPlayer.Moves;
    public override (int[] Order, int Lower) Order(bool yearOfTheDragon) => yearOfTheDragon ? (HunterPlayer.YotdOrder, HunterPlayer.YotdLower) : (HunterPlayer.Order, HunterPlayer.Lower);
    public override IReadOnlyList<int> Waist { get; } = [21, 22, 23, 24];
    public override bool OfBody(int vertex) => vertex < BodyVertices;
    public override bool OfShadow(int vertex) => vertex < BodyVertices + WingVertices;
    /// <summary>A wing is always seen from both sides.</summary>
    public override bool BothSides(YotdFace face) => face.TwoSided || face.Vertices.Any(v => v is >= BodyVertices and < BodyVertices + WingVertices);
    /// <summary>All that turn with his head, and the edge of the neck.</summary>
    public override IReadOnlyList<int> Neck { get; } = [91, 94, 93, 92];
    public override bool OfHead(int vertex) => vertex is >= 36 and <= 53 or >= 75 and <= 118;
    public override IReadOnlyList<int> Eyes { get; } = [76, 81, 83, 107, 108, 109];
    /// <summary>The fur's light brown, and the dark edge of the lashes.</summary>
    // (The picture of his eye lies on its side: its last column is under the brow.)
    internal override double EyeUp(double u, double v) => u / 31;
    internal override bool Spotted => true;
    // The iris, the white in three pieces, and the skin in the four corners.
    internal override HunterHead.EyeShape Eye { get; } = new(
        [new(0, 7), new(9, 0), new(22, 0), new(31, 9), new(31, 21), new(22, 31), new(9, 31), new(0, 26), new(18, 11), new(18, 23), new(0, 0), new(31, 0), new(31, 31), new(0, 31)],
        [(null, [10, 1, 0]), (null, [11, 3, 2]), (null, [12, 5, 4]), (null, [13, 7, 6]),
            (new(26, 15), [0, 1, 2, 8]), (new(26, 15), [8, 2, 3, 4]), (new(26, 15), [8, 4, 5, 9]), (new(26, 15), [9, 5, 6, 7]), (new(3, 11), [0, 8, 9, 7])]);
    public override (int Lid, int Edge) Lids => (26 | 17 << 5 | 8 << 10, 9 | 4 << 5 | 2 << 10);
    public override (double Walk, double Jog, double Run, double Charge) Strides => (WalkStride, JogStride, RunStride, GallopStride);
    /// <summary>The winged Hunter's middle is moved down to where Spyro glides.</summary>
    public override (float First, float Sequels) GlideDown => (330, 444);
    public override (float Down, float Ahead) Climb => (330, 60);
    internal override (Vector3[] Shape, YotdFace[] Faces) Shot => HunterGear.FlyingArrow();
    internal override float ShotMiddle => 260;
    internal override short[] ShotSound(int rate, int room) => HunterSound.Twang(rate, room);
    /// <summary>On all fours: a quarter faster.</summary>
    public override bool FasterCharge => true;

    private HunterModel(IReadOnlyList<YotdAnimation> home, IReadOnlyList<YotdAnimation> flying, YearOfTheDragonModels pictures)
        : base(pictures, [.. flying[2].Faces.Select(f => f with { Vertices = [.. f.Vertices.Select(v => FlyingOrder[v])] }), .. HunterGear.Faces(Bow0)])
    {
        _home = home; _flying = flying;
        _rest = [.. home[0].Frames[0].Select(p => new Vector3(p.X, p.Y, p.Z))];
        foreach (var (a, b, tenths, list) in Skin) foreach (int v in list) _skin[v] = (a, b, tenths / 10f);
        Shooting(1, false, null);                                               // finds the grip
    }

    public static HunterModel Read(YearOfTheDragonDisc disc)
    {
        uint[] shift = YearOfTheDragonModelPictures.ShiftTable(disc.Executable());
        (YearOfTheDragonModels, IReadOnlyList<YotdAnimation>) Object(int level, int cls)
        {
            var data = YearOfTheDragonAreaData.Read(disc, YearOfTheDragonAreas.All.First(a => a.Level.Index == level && a.Number == 0));
            var found = data.FindModel(cls) ?? throw new InvalidDataException("Hunter was not found on this Year of the Dragon disc.");
            var models = YearOfTheDragonModels.FromBlock(data.ModelBlock, data.Vram, shift);
            return (models, models.Animated(found.Offset));
        }
        var (_, home) = Object(HomeLevel, HomeClass);
        var (pictures, flying) = Object(FlyingLevel, FlyingClass);
        if (home.Count < 6 || home.Any(a => a.Frames[0].Length != BodyVertices) || flying.Count < 6 ||
            flying.Skip(2).Any(a => a.Frames[0].Length != BodyVertices + WingVertices))
            throw new InvalidDataException("Hunter on this Year of the Dragon disc is not laid out as the USA release's.");
        return new(home, flying, pictures);
    }

    // ---- Poses ----
    /// <summary>One made frame: where the pelvis is and how each bone is turned (from the standing pose, not from its parent).</summary>
    private sealed class Pose
    {
        public Vector3 Root = Joints[0];
        public readonly Matrix4x4[] Turn = [.. Enumerable.Repeat(Matrix4x4.Identity, Bones)];
        public Matrix4x4 this[Bone b] { get => Turn[(int)b]; set => Turn[(int)b] = value; }
        public void Set(Matrix4x4 m, params Bone[] bones) { foreach (var b in bones) this[b] = m; }
        public Vector3[] Places()
        {
            var at = new Vector3[Bones]; at[0] = Root;
            for (int b = 1; b < Bones; b++) { int p = (int)Parents[b]; at[b] = at[p] + Vector3.TransformNormal(Joints[b] - Joints[p], Turn[p]); }
            return at;
        }
        public Vector3 Place(Bone b) => Places()[(int)b];
    }
    private static Matrix4x4 Rows(Vector3 x, Vector3 y, Vector3 z) => new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
    /// <summary>Turned forward and down by <paramref name="degrees"/> (what was up points ahead at 90).</summary>
    internal static Matrix4x4 Lean(double degrees)
    {
        float c = (float)Math.Cos(degrees * Math.PI / 180), s = (float)Math.Sin(degrees * Math.PI / 180);
        return Rows(new(c, 0, s), Vector3.UnitY, new(-s, 0, c));
    }
    /// <summary>Turned to his right by <paramref name="degrees"/>.</summary>
    internal static Matrix4x4 Turned(double degrees)
    {
        float c = (float)Math.Cos(degrees * Math.PI / 180), s = (float)Math.Sin(degrees * Math.PI / 180);
        return Rows(new(c, s, 0), new(-s, c, 0), Vector3.UnitZ);
    }
    /// <summary>The smallest turn that takes direction <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static Matrix4x4 Toward(Vector3 from, Vector3 to)
    {
        from = Vector3.Normalize(from); to = Vector3.Normalize(to);
        var axis = Vector3.Cross(from, to); float dot = Vector3.Dot(from, to);
        if (axis.Length() < 1e-5f) return dot > 0 ? Matrix4x4.Identity : Matrix4x4.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI);
        return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Atan2(axis.Length(), dot));
    }
    private static Vector3 Along(Bone from, Bone to) => Joints[(int)to] - Joints[(int)from];

    private Vector3[] Skinned(Pose pose)
    {
        var at = pose.Places();
        var result = new Vector3[BodyVertices];
        for (int v = 0; v < BodyVertices; v++)
        {
            var (a, b, share) = _skin[v];
            Vector3 By(Bone k) => at[(int)k] + Vector3.TransformNormal(_rest[v] - Joints[(int)k], pose[k]);
            result[v] = share == 0 ? By(a) : Vector3.Lerp(By(a), By(b), share);
        }
        return result;
    }

    /// <summary>How the vertices of <paramref name="bone"/> moved from the standing pose to a frame: a turn and the place of the
    /// bone's joint (the best rigid fit; by turns of a quaternion).</summary>
    private (Matrix4x4 Turn, Vector3 At) Fit(Vector3[] frame, params Bone[] bones)
    {
        int[] ids = [.. Enumerable.Range(0, BodyVertices).Where(v => bones.Contains(_skin[v].A) && (_skin[v].Share == 0 || bones.Contains(_skin[v].B)))];
        Vector3 c0 = Vector3.Zero, c1 = Vector3.Zero;
        foreach (int v in ids) { c0 += _rest[v]; c1 += frame[v]; }
        c0 /= ids.Length; c1 /= ids.Length;
        // Horn's method: the largest eigenvector of a 4x4 matrix, by repeated multiplication (shifted to be positive).
        double[,] s = new double[3, 3];
        foreach (int v in ids)
        {
            var p = _rest[v] - c0; var q = frame[v] - c1; double[] a = [p.X, p.Y, p.Z], b = [q.X, q.Y, q.Z];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) s[i, j] += a[i] * b[j];
        }
        double[,] n =
        {
            { s[0, 0] + s[1, 1] + s[2, 2], s[1, 2] - s[2, 1], s[2, 0] - s[0, 2], s[0, 1] - s[1, 0] },
            { s[1, 2] - s[2, 1], s[0, 0] - s[1, 1] - s[2, 2], s[0, 1] + s[1, 0], s[2, 0] + s[0, 2] },
            { s[2, 0] - s[0, 2], s[0, 1] + s[1, 0], -s[0, 0] + s[1, 1] - s[2, 2], s[1, 2] + s[2, 1] },
            { s[0, 1] - s[1, 0], s[2, 0] + s[0, 2], s[1, 2] + s[2, 1], -s[0, 0] - s[1, 1] + s[2, 2] },
        };
        double shift = 0; for (int i = 0; i < 4; i++) { double row = 0; for (int j = 0; j < 4; j++) row += Math.Abs(n[i, j]); shift = Math.Max(shift, row); }
        double[] e = [1, 0.01, 0.02, 0.03];
        for (int k = 0; k < 400; k++)
        {
            double[] next = new double[4];
            for (int i = 0; i < 4; i++) { next[i] = shift * e[i]; for (int j = 0; j < 4; j++) next[i] += n[i, j] * e[j]; }
            double length = Math.Sqrt(next.Sum(x => x * x)); for (int i = 0; i < 4; i++) e[i] = next[i] / length;
        }
        var turn = Matrix4x4.CreateFromQuaternion(new Quaternion((float)e[1], (float)e[2], (float)e[3], (float)e[0]));
        return (turn, c1 + Vector3.TransformNormal(Joints[(int)bones[0]] - c0, turn));
    }

    // ---- Frames ----
    private Vector3[] Home(int animation, int frame) => [.. _home[animation].Frames[frame].Select(p => new Vector3(p.X, p.Y, p.Z))];

    /// <summary>A whole frame: the body, the wings folded away inside it (or given), the gear on his back (or in his hands).</summary>
    private Vector3[] Whole(Vector3[] body, Vector3[]? wings = null, HunterGear.Hold? hold = null)
    {
        var (turn, at) = Fit(body, Bone.Chest, Bone.ArmL, Bone.ArmR);
        Vector3 Back(Vector3 p) => at + Vector3.TransformNormal(p - Joints[(int)Bone.Chest], turn);
        var hidden = Back(new(-40, 0, -1060));
        return [.. body, .. wings ?? [.. Enumerable.Repeat(hidden, WingVertices)], .. HunterGear.Place(Back, hold, hidden)];
    }

    public enum Clip
    {
        Standing, Running, Stopping, Jumping, Falling, Landing, Gallop, GallopLeap, WingsFlap, WingsGlide, Shoot, ShootRunning,
        ShootRunningAway, ShootAir, Talking, Hurt, Dying, Rolling, Treading, Paddling, Swimming, Drifting, Climbing, Flattened, Sitting,
        Walking, Jogging, SwimmingFast,
        /// <summary>The blow that opens what a charge opens (<see cref="StrikeHit"/>), and his legs under it.</summary>
        Strike, StrikeLegs,
        /// <summary>The whole of it from the raised bow on, for a game that draws him in one piece.</summary>
        Blow,
    }
    /// <summary>The blow's frames: raised (0), held back (1), on its way (2), the hit (3), through (4) and out of it (5).</summary>
    public const int StrikeHeld = 1, StrikeHit = 3, StrikeFrames = 6;

    public override IReadOnlyList<Vector3[]> Frames(Clip clip)
    {
        IEnumerable<Vector3[]> Homes(int animation, params int[] frames) => frames.Select(f => Whole(Home(animation, f)));
        IEnumerable<Vector3[]> Rounds(int frames, Func<double, Vector3[]> at) => Enumerable.Range(0, frames).Select(i => Whole(at(i / (double)frames)));
        static Vector3[] Mixed(Vector3[] a, Vector3[] b, float share) => [.. a.Select((p, i) => Vector3.Lerp(p, b[i], share))];
        switch (clip)
        {
            case Clip.Standing: return [.. Homes(0, [.. Enumerable.Range(0, _home[0].Frames.Count)])];
            case Clip.Running: return [.. Homes(2, [.. Enumerable.Range(0, _home[2].Frames.Count)])];
            case Clip.Stopping: return [.. Homes(3, 1, 2, 3, 4)];
            case Clip.Jumping: return [.. Homes(5, 1, 2)];
            case Clip.Falling: return [.. Homes(5, 3, 4)];
            case Clip.Landing: return [.. Homes(5, 5, 6)];
            case Clip.Gallop: return [.. Rounds(GallopFrames, Galloping)];
            case Clip.GallopLeap: return [.. Leaping().Select(f => Whole(f))];
            case Clip.WingsFlap: return [.. Flying()];
            case Clip.WingsGlide:
            {
                // Wings held out (the flap's second frame), swaying a little up and down. Behind his arms they hang down: flat
                // out they are a line to the camera behind him.
                var flap = Flying().ToList();
                Vector3[] Between(int a, int b, float share) => [.. flap[a].Select((p, i) => Vector3.Lerp(p, flap[b][i], share))];
                return [Hung(flap[2], 34), Hung(Between(2, 3, 0.3f), 39), Hung(flap[2], 34), Hung(Between(2, 1, 0.3f), 29)];
            }
            case Clip.Shoot: return [.. ShootDraw.Select((d, i) => Shooting(d, ShootReleased(i), null))];
            case Clip.ShootRunning or Clip.ShootRunningAway:
                return [.. Enumerable.Range(0, _home[2].Frames.Count).Select(f => Shooting(clip == Clip.ShootRunning ? 1 : 0, clip == Clip.ShootRunningAway, Home(2, f)))];
            case Clip.ShootAir: return [.. ShootDraw.Select((d, i) => Shooting(d, ShootReleased(i), Home(5, 1)))];
            case Clip.Strike: return [.. Enumerable.Range(0, StrikeFrames).Select(Striking)];
            case Clip.Blow: return [.. Enumerable.Range(StrikeHeld, StrikeFrames - StrikeHeld).Select(Striking)];
            case Clip.StrikeLegs: return [Rising(), Striking(StrikeHeld)];
            case Clip.Talking: return [.. Enumerable.Range(0, _home[1].Frames.Count).Select(f => Whole(Home(1, f)))];
            case Clip.Hurt: return [.. new[] { 8, 20, 26, 18 }.Select(back => Whole(Tipped(Home(5, 0), back)))];
            case Clip.Dying: return [.. new[] { 5, 24, 50, 76, 88, 88 }.Select(back => Whole(Tipped(Home(5, 4), back)))];
            case Clip.Rolling: return [.. Enumerable.Range(0, RollFrames).Select(i => Whole(RolledUp(360.0 * i / RollFrames)))];
            case Clip.Treading: return [.. Rounds(StrokeFrames, t => Treading(t, 12, 1))];
            case Clip.Paddling: return [.. Rounds(StrokeFrames, Crawl)];
            case Clip.Swimming: return [.. Rounds(StrokeFrames, BreastStroke)];
            case Clip.SwimmingFast: return [.. Rounds(SwimFrames, DolphinKick)];
            case Clip.Drifting: return [.. Rounds(StrokeFrames, t => Treading(t, 42, 0.75))];
            case Clip.Walking: return [.. Rounds(WalkFrames, Walking)];
            case Clip.Jogging: return [.. Rounds(JogFrames, t => Mixed(Walking(t), Home(2, (int)Math.Round(t * JogFrames)), 0.5f))];
            case Clip.Climbing: return [.. Enumerable.Range(0, SwimFrames).Select(i => Whole(Skinned(ClimbPose(i / (double)SwimFrames))))];
            case Clip.Sitting: return [.. Enumerable.Range(0, SitFrames).Select(i => Whole(Grounded(Skinned(SitPose(i / (double)SitFrames)))))];
            case Clip.Flattened: return [[.. Whole(Home(0, 0)).Select(p => new Vector3(p.X * 1.3f, p.Y * 1.5f, p.Z * 0.04f))]];
            default: throw new ArgumentOutOfRangeException(nameof(clip));
        }
    }

    /// <summary>A flying frame with each wing turned about the arm that holds it, its back edge down.</summary>
    private Vector3[] Hung(Vector3[] frame, float degrees)
    {
        var result = (Vector3[])frame.Clone();
        foreach (var (upper, hand) in new[] { (Bone.ArmL, Bone.HandL), (Bone.ArmR, Bone.HandR) })
        {
            Vector3 at = Middle(frame, upper), along = Middle(frame, hand) - at;
            float side = Math.Sign(along.Y);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(along) * side, degrees * MathF.PI / 180);
            for (int i = BodyVertices; i < BodyVertices + WingVertices; i++) if (Math.Sign(frame[i].Y) == side) result[i] = at + Vector3.Transform(frame[i] - at, turn);
        }
        return result;
    }

    private IEnumerable<Vector3[]> Flying()
    {
        var frames = _flying[2].Frames.Select(frame =>
        {
            var all = new Vector3[BodyVertices + WingVertices];
            for (int i = 0; i < all.Length; i++) all[FlyingOrder[i]] = new(frame[i].X, frame[i].Y, frame[i].Z);
            return all;
        }).ToList();
        // Turned so that over the whole movement his back points ahead and his shoulders are level.
        Vector3 ahead = Vector3.Zero, across = Vector3.Zero, middle = Vector3.Zero;
        foreach (var f in frames)
        {
            var hips = Middle(f, Bone.Pelvis);
            ahead += Middle(f, Bone.Chest) - hips; across += Middle(f, Bone.ArmR) - Middle(f, Bone.ArmL); middle += hips / frames.Count;
        }
        var standing = Home(0, 0);
        float right = Math.Sign((Middle(standing, Bone.ArmR) - Middle(standing, Bone.ArmL)).Y);
        ahead = Vector3.Normalize(ahead);
        across = Vector3.Normalize(across - Vector3.Dot(across, ahead) * ahead);
        var up = Vector3.Cross(ahead, across);
        double nose = Math.Clamp(Math.Asin(Math.Clamp(-ahead.Z, -1, 1)), 0, 0.3);
        Vector3 toAhead = new((float)Math.Cos(nose), 0, (float)-Math.Sin(nose)), toAcross = new(0, right, 0), toUp = Vector3.Cross(toAhead, toAcross);
        foreach (var f in frames)
        {
            var straight = f.Select(p => p - middle).Select(p => middle with { X = 0, Y = 0 } +
                Vector3.Dot(p, ahead) * toAhead + Vector3.Dot(p, across) * toAcross + Vector3.Dot(p, up) * toUp).ToArray();
            yield return Whole(straight[..BodyVertices], straight[BodyVertices..]);
        }
    }

    /// <summary>The middle of the points that move with one bone most.</summary>
    private Vector3 Middle(Vector3[] body, Bone bone)
    {
        var own = Enumerable.Range(0, BodyVertices).Where(v => _skin[v].A == bone).Select(v => body[v]).ToList();
        return own.Aggregate(Vector3.Zero, (a, b) => a + b) / own.Count;
    }

    // ---- Falling over, rolling, sitting, climbing ----
    /// <summary>A frame tipped over backwards about his heels, its lowest point on the ground.</summary>
    private Vector3[] Tipped(Vector3[] body, double back)
    {
        var turn = Lean(-back);
        var tipped = body.Select(p => Vector3.TransformNormal(p, turn)).ToArray();
        // His tail bends under him rather than holding him up.
        float down = Enumerable.Range(0, BodyVertices).Where(v => _skin[v].A < Bone.Tail1).Max(v => tipped[v].Z);
        return [.. tipped.Select(p => p with { X = p.X + (float)(back * 5), Z = Math.Min(0, p.Z - down) })];
    }

    public const int RollFrames = 8;
    /// <summary>Curled up on all fours and turned about the way he faces.</summary>
    private Vector3[] RolledUp(double degrees)
    {
        var body = Home(5, 6);
        var middle = body.Aggregate(Vector3.Zero, (a, b) => a + b) / body.Length;
        var turn = Matrix4x4.CreateFromAxisAngle(Vector3.UnitX, (float)(degrees * Math.PI / 180));
        var rolled = body.Select(p => middle with { X = 0 } + Vector3.TransformNormal(p - middle, turn)).ToArray();
        float down = rolled.Max(p => p.Z);
        return [.. rolled.Select(p => p with { Z = p.Z - down })];
    }

    public const int SitFrames = 8;
    /// <summary>Sitting as a cat does, leaning on his hands: how he listens to somebody (a talk's camera is set for Spyro's height).</summary>
    private static Pose SitPose(double t)
    {
        double sin = Math.Sin(2 * Math.PI * t), late = Math.Sin(2 * Math.PI * (t - 0.2));
        var pose = new Pose { Root = new(-230, 0, -140) };
        pose[Bone.Pelvis] = Lean(44); pose[Bone.Spine] = Lean(46 - sin); pose[Bone.Chest] = Lean(42 - 2 * sin); pose[Bone.Head] = Lean(-3 + 2 * late);
        pose[Bone.Tail1] = Lean(-10); pose[Bone.Tail2] = Lean(4 + 5 * late); pose[Bone.Tail3] = Lean(24 + 12 * late);
        pose[Bone.ArmL] = Lean(-6); pose[Bone.ForeL] = Lean(-8); pose[Bone.HandL] = Lean(-4);
        pose[Bone.ArmR] = Lean(-8); pose[Bone.ForeR] = Lean(-4); pose[Bone.HandR] = Lean(0);
        pose[Bone.ThighL] = Lean(-104); pose[Bone.ShinL] = Lean(40); pose[Bone.FootL] = Lean(0);
        pose[Bone.ThighR] = Lean(-100); pose[Bone.ShinR] = Lean(44); pose[Bone.FootR] = Lean(0);
        return pose;
    }

    private static Vector3[] Grounded(Vector3[] body) { float down = body.Max(p => p.Z); return [.. body.Select(p => p with { Z = p.Z - down })]; }

    /// <summary>Climbing a wall ahead of him: one hand and the other side's foot reaching up while the others hold.</summary>
    private static Pose ClimbPose(double t)
    {
        double sin = Math.Sin(2 * Math.PI * t), cos = Math.Cos(2 * Math.PI * t);
        var pose = new Pose { Root = new(-30, 0, (float)(-560 - 25 * Math.Abs(sin))) };
        pose[Bone.Pelvis] = Lean(8); pose[Bone.Spine] = Lean(4); pose[Bone.Chest] = Lean(2); pose[Bone.Head] = Lean(-14);
        pose[Bone.Tail1] = Lean(-34); pose[Bone.Tail2] = Lean(-30 + 8 * sin); pose[Bone.Tail3] = Lean(-10 + 12 * cos);
        void Arm(double up, Bone arm, Bone fore, Bone hand) { pose[arm] = Lean(-(112 + 34 * up)); pose[fore] = Lean(-(150 + 14 * up)); pose[hand] = pose[fore]; }
        void Leg(double up, Bone thigh, Bone shin, Bone foot) { pose[thigh] = Lean(-(52 + 28 * up)); pose[shin] = Lean(22 + 18 * up); pose[foot] = Lean(-34); }
        Arm(sin, Bone.ArmL, Bone.ForeL, Bone.HandL); Arm(-sin, Bone.ArmR, Bone.ForeR, Bone.HandR);
        Leg(-sin, Bone.ThighL, Bone.ShinL, Bone.FootL); Leg(sin, Bone.ThighR, Bone.ShinR, Bone.FootR);
        return pose;
    }

    // ---- The bow ----
    /// <summary>How far the string is drawn in each frame of the shot; the arrow is away from <see cref="ShootRelease"/> on.</summary>
    public static readonly double[] ShootDraw = [0.15, 0.7, 1, 0, 0];
    public const int ShootRelease = 3;
    private static bool ShootReleased(int frame) => frame >= ShootRelease;

    /// <summary>Him with the bow raised, the string drawn by <paramref name="draw"/> (0-1): standing side on, or on the legs of
    /// <paramref name="legs"/> (a frame of his running or leaping).</summary>
    private Vector3[] Shooting(double draw, bool released, Vector3[]? legs)
    {
        var pose = new Pose();
        double body = legs == null ? 38 : 0;
        if (legs != null)
        {
            var (hips, at) = Fit(legs, Bone.Pelvis);
            pose[Bone.Pelvis] = hips; pose.Root = at;
        }
        else
        {
            pose.Root = new(-70, 0, -548);
            pose[Bone.Pelvis] = Turned(body);
            // Feet apart, in line with the shot.
            void Leg(Bone thigh, Bone shin, Bone foot, float x, float y)
            {
                var hip = pose.Place(thigh); var ankle = new Vector3(x, y, -70);
                float upper = Along(thigh, shin).Length(), lower = Along(shin, foot).Length();
                var line = ankle - hip; float d = Math.Min(line.Length(), upper + lower - 1);
                float along = (upper * upper - lower * lower + d * d) / (2 * d), off = MathF.Sqrt(Math.Max(0, upper * upper - along * along));
                var knee = hip + Vector3.Normalize(line) * along + new Vector3(off, 0, 0);
                pose[thigh] = Toward(Along(thigh, shin), knee - hip); pose[shin] = Toward(Along(shin, foot), ankle - knee);
                pose[foot] = Turned(thigh == Bone.ThighL ? 12 : 55);
            }
            Leg(Bone.ThighL, Bone.ShinL, Bone.FootL, 120, -130); Leg(Bone.ThighR, Bone.ShinR, Bone.FootR, -300, 170);
            pose.Set(Turned(20) , Bone.Tail1); pose.Set(Turned(10) * Lean(-12), Bone.Tail2); pose.Set(Lean(-20), Bone.Tail3);
        }
        pose[Bone.Spine] = Turned(56); pose[Bone.Chest] = Turned(66) * Lean(-2); pose[Bone.Head] = Turned(6);
        // The left arm straight ahead with the bow, the right hand at the string.
        void Arm(Bone arm, Bone fore, Bone hand, Vector3 grip, Vector3 elbowTo)
        {
            var shoulder = pose.Place(arm); float upper = Along(arm, fore).Length(), lower = Along(fore, hand).Length() + 90;
            var line = grip - shoulder; float d = Math.Clamp(line.Length(), MathF.Abs(upper - lower) + 1, upper + lower - 1); line = Vector3.Normalize(line);
            float along = (upper * upper - lower * lower + d * d) / (2 * d), off = MathF.Sqrt(Math.Max(0, upper * upper - along * along));
            var side = Vector3.Normalize(elbowTo - line * Vector3.Dot(elbowTo, line));
            var elbow = shoulder + line * along + side * off;
            pose[arm] = Toward(Along(arm, fore), elbow - shoulder);
            pose[fore] = Toward(Along(fore, hand), shoulder + line * d - elbow); pose[hand] = pose[fore];
        }
        var left = pose.Place(Bone.ArmL);
        var bow = new Vector3(left.X + 400, left.Y + 40, left.Z - 40);
        Arm(Bone.ArmL, Bone.ForeL, Bone.HandL, bow, new(0, 0.3f, 1));
        float pull = (float)(HunterGear.StringRest + (HunterGear.StringDrawn - HunterGear.StringRest) * draw);
        var nock = bow + new Vector3(-pull, 0, 0);
        var rightHand = released ? nock + new Vector3(-HunterGear.StringDrawn + pull - 60, 60, 30) : nock + new Vector3(-20, 15, 0);
        Arm(Bone.ArmR, Bone.ForeR, Bone.HandR, rightHand, new(-0.6f, 1, -0.2f));
        if (legs == null) Grip = bow;
        var made = Skinned(pose);
        if (legs != null)
            for (int v = 0; v < BodyVertices; v++)
            {
                bool Lower(Bone b) => b is Bone.Pelvis or >= Bone.ThighL;
                if (Lower(_skin[v].A) && (_skin[v].Share == 0 || Lower(_skin[v].B))) made[v] = legs[v];
            }
        return Whole(made, null, new(bow, pull, released));
    }
}
