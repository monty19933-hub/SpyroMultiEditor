using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Supercharge in the three games, as measured, and what a supercharge track needs: the one place the editor
/// (supercharge tracks in random levels, metal chests in Add Object, the randomizer's logic) and other features (a
/// permanent supercharge power) ask.
/// <para>Spyro the Dragon (USA, measured 2026-11-22 in the emulator, Haunted Towers and built levels): supercharge is a
/// ground kind (collision kind type 4, the editor's <see cref="Editing.AuthoredSurfaceKind.Supercharge"/>). Charging is
/// movement state 11 (sub-state 0x81 once up to speed); charging down supercharge ground raises the speed word
/// (0x80078B70) past the normal charge's top (about 8,850 on flat ground, 7.66 editor units a frame), and once it is over
/// 0x3000 (12,288; the test is exe 0x800425A8 in state 11's handler) Spyro goes into state 44, sub-state 0xC0, animation 45:
/// supercharged, about 10.8 units a frame and rising to 14,700 (12.7 a frame). He stays supercharged on any ground while
/// the charge is held. A supercharged hit marks an object with hit flag 0x80000 (a normal charge 0x20000, exe 0x800407E8);
/// the metal chest (class 0x191, the decompilation's armored chest; Peace Keepers, Terrace Village, Haunted Towers, Tree
/// Tops) breaks only on 0x80000 and only shakes on a charge or a flame (0x30000). From a standstill at the top of Haunted
/// Towers' ramp (14 to 18 degrees) Spyro was supercharged 640 units down it.</para></summary>
public static class SuperchargeRules
{
    // ---- Spyro the Dragon (USA) ----

    /// <summary>Spyro's movement state word, sub-state word and speed word (USA).</summary>
    public const uint Spyro1StateAddress = 0x80078AD0, Spyro1SubStateAddress = 0x80078AD4, Spyro1SpeedAddress = 0x80078B70;
    /// <summary>Movement state while charging, and while supercharged (with its sub-state and animation).</summary>
    public const int Spyro1ChargeState = 11, Spyro1SuperchargeState = 44, Spyro1SuperchargeSubState = 0xC0, Spyro1SuperchargeAnimation = 45;
    /// <summary>Spyro is supercharged once the speed word is over this while he charges (exe 0x800425A8: slti 0x3001).</summary>
    public const int Spyro1SuperchargeSpeed = 0x3000;
    /// <summary>The exe instruction that tests the speed (state 11's handler); a permanent supercharge would change this
    /// test (it is followed by the jump that enters state 44 with a0 = 0x2C).</summary>
    public const uint Spyro1SpeedTest = 0x800425A8;
    /// <summary>The top speed word of a normal charge on flat ground, and Spyro's top supercharged speed word.</summary>
    public const int Spyro1ChargeTopSpeed = 8850, Spyro1SuperchargeTopSpeed = 14700;
    /// <summary>Hit flags an object's record gets (+0x18): a supercharged hit (or a super flame), and a normal charge.</summary>
    public const int Spyro1SuperHitFlag = 0x80000, Spyro1ChargeHitFlag = 0x20000;
    /// <summary>Spyro the Dragon's metal chest: only a supercharged Spyro (or a super flame) breaks it.</summary>
    public const int Spyro1MetalChestClass = 0x191;

    // ---- a supercharge track ----

    /// <summary>Supercharge ground Spyro charged down from a standstill before he was supercharged (Haunted Towers, the
    /// ramp's first part averaging 14.4 degrees).</summary>
    public const double MeasuredRunUp = 640, MeasuredSlopeDegrees = 14.4;
    /// <summary>The slopes a track is made with (its steepest part): measured to work, and walked back up (Spyro walks
    /// up to 20 degrees easily).</summary>
    public const double TrackSteepestFrom = 16, TrackSteepestTo = 18.5;
    /// <summary>A generated path ramp's steepest part is this many times its average slope (<see cref="TerrainZone.Ramp"/>).</summary>
    public const double RampPeak = 1.18;
    /// <summary>How much more than the measured run-up a track is given (Spyro may come at it slower, or not straight).</summary>
    public const double Margin = 1.2;
    /// <summary>The narrowest a track may be (both sides of its middle), so a charge down it can be steered.</summary>
    public const double TrackHalfWidthLeast = 100;

    /// <summary>How long a slope of supercharge ground (along the ground's run, flat projection) Spyro needs to be
    /// supercharged on, by its average slope in degrees, with <see cref="Margin"/>: the measured run-up, scaled by how
    /// much the slope pulls (gentler: longer). Null outside the measured range of slopes (a gentler slope may never
    /// supercharge him; a steeper one he could not walk back up).</summary>
    public static double? RunUpNeeded(double averageSlopeDegrees)
    {
        if (averageSlopeDegrees < 12 || averageSlopeDegrees > 18) return null;
        return Margin * MeasuredRunUp * Math.Sin(MeasuredSlopeDegrees * Math.PI / 180) / Math.Sin(averageSlopeDegrees * Math.PI / 180);
    }

    /// <summary>Why a straight track from <paramref name="top"/> down to <paramref name="foot"/> (the slope's two ends,
    /// editor units) would not supercharge Spyro, in plain words; null when it works. <paramref name="halfWidth"/> is
    /// the track's half width.</summary>
    public static string? TrackProblem(Vector3f top, Vector3f foot, double halfWidth)
    {
        double run = Math.Sqrt((foot.X - top.X) * (foot.X - top.X) + (foot.Y - top.Y) * (foot.Y - top.Y)), drop = top.Z - foot.Z;
        if (run < 1 || drop <= 0) return "a supercharge track must run downhill: Spyro speeds up only charging down it.";
        double slope = Math.Atan2(drop, run) * 180 / Math.PI;
        if (slope < 12) return $"the track slopes {slope:F0} degrees: too gentle for Spyro to reach supercharge speed (12 to 18 degrees works).";
        if (slope > 18) return $"the track slopes {slope:F0} degrees: Spyro could not walk back up it (12 to 18 degrees works).";
        if (halfWidth < TrackHalfWidthLeast) return $"the track is {2 * halfWidth:F0} units wide: too narrow to steer a charge down ({2 * TrackHalfWidthLeast:F0} at least).";
        double need = RunUpNeeded(slope)!.Value;
        if (run < need) return $"the track is {run:F0} units long: Spyro needs about {need:F0} at {slope:F0} degrees to be supercharged.";
        return null;
    }

    /// <summary>Whether a game has supercharge ground of its own (Spyro the Dragon and Year of the Dragon do; Spyro 2's
    /// executable knows the ground kind only for a flying Spyro: the editor's program supercharges a charging Spyro on it,
    /// <see cref="Spyro2.Spyro2Supercharge"/>).</summary>
    public static bool HasSuperchargeGround(SceneryGame game) => game != SceneryGame.Spyro2;

    /// <summary>The metal chest a game's Add Object offers (only a supercharge breaks it): Spyro the Dragon's own (class
    /// 0x191); in Spyro 2 Sunny Beach's metal box (class 186, brought from Sunny Beach; superflame breaks it too, and the
    /// editor's program a supercharged hit); in Year of the Dragon Spyro the Dragon's metal chest as a basket whose class
    /// is guarded (<see cref="YearOfTheDragon.YearOfTheDragonSupercharge.Guard"/>: given per level).</summary>
    public static int? MetalChestClass(SceneryGame game) => game switch
    {
        SceneryGame.SpyroTheDragon => Spyro1MetalChestClass,
        SceneryGame.Spyro2 => Powers.Spyro2Powers.MetalBoxClass,
        _ => null,
    };

    // ---- Spyro 2 and Year of the Dragon (measured 2026-11-30, the twins: SuperchargeProgram) ----

    /// <summary>Spyro's supercharged run and its jump (states 61 and 25 in both games; the charge is 12 in Spyro 2, 13 in
    /// Year of the Dragon).</summary>
    public const int HostedSuperchargeState = 61, HostedSuperchargeJumpState = 25;

    /// <summary>The randomizer's logic rule in Spyro 2 and Year of the Dragon: whether a metal chest at <paramref name="chest"/>
    /// (editor units) can be broken in a level whose supercharge ground makes <paramref name="runs"/>: it stands at a run's
    /// foot (where Random objects puts it: <see cref="Spyro2.SuperchargeGround.Run.Chest"/>, within 160 units across and 60
    /// in height) and that run is a track Spyro is supercharged on (it drops 100 units or more over 400 or more).</summary>
    public static bool HostedMetalChestBreakable(IEnumerable<Spyro2.SuperchargeGround.Run> runs, Vector3f chest) => runs.Any(r =>
        Flat(r.Chest, chest) <= 160 && Math.Abs(r.Chest.Z - chest.Z) <= 60 && r.Top.Z - r.Foot.Z >= 100 && Flat(r.Top, r.Foot) >= 400);

    /// <summary>Why a Spyro 2 level can't have supercharge tracks (null: it can): in a speedway Spyro flies and never charges.</summary>
    public static string? Spyro2TracksRefusal(Spyro2.Spyro2Level level) => level.Kind == Spyro2.Spyro2LevelKind.Speedway
        ? $"{level.Name} is a speedway: Spyro flies there and never charges, so it has no supercharge tracks." : null;

    /// <summary>Why a Year of the Dragon level can't have supercharge tracks (null: it can): a speedway (Spyro flies), or a
    /// friend's own level (only Spyro charges).</summary>
    public static string? YotdTracksRefusal(YearOfTheDragon.YearOfTheDragonLevel level) =>
        level.Kind == YearOfTheDragon.YearOfTheDragonLevelKind.Speedway ? $"{level.Name} is a speedway: Spyro flies there and never charges, so it has no supercharge tracks."
        : YearOfTheDragon.YearOfTheDragonTerrainCompiler.FriendClass(level) is not null ? $"{level.Name} is played by one of Spyro's friends, who can't charge: it has no supercharge tracks." : null;

    /// <summary>The design-spot kinds a generated level marks a track with (<see cref="Editing.DesignSpot"/>): the top of
    /// the run-in (in the room the track leaves; toward the chest) and the metal chest at its foot (toward the top).</summary>
    public const string TrackSpot = "supercharge", ChestSpot = "metal chest";

    /// <summary>The randomizer's logic rule: whether Spyro can break a metal chest standing at <paramref name="chest"/>
    /// (editor units) in <paramref name="scene"/>. In a level made with supercharge tracks (its design marks them), only
    /// a chest at the foot of a track that works (<see cref="TrackProblem"/>, measured on the level's own supercharge
    /// faces down the track); in any other level (made by hand), when it has supercharge ground at all.</summary>
    public static bool MetalChestBreakable(SceneDocument scene, Vector3f chest)
    {
        var faces = scene.Surfaces.Where(s => s.Kind == AuthoredSurfaceKind.Supercharge && s.Vertices.Length >= 3).Select(s => s.Vertices)
            .Concat((scene.CollisionFaces ?? []).Where(f => f.Kind == AuthoredSurfaceKind.Supercharge && f.Vertices.Length >= 3).Select(f => f.Vertices)).ToList();
        if (faces.Count == 0) return false;
        var design = scene.Design ?? [];
        var tracks = design.Where(d => d.Kind == TrackSpot).ToList();
        if (tracks.Count == 0) return true;
        foreach (var top in tracks)
        {
            if (design.FirstOrDefault(d => d.Kind == ChestSpot && d.Room == top.Room) is not { } foot) continue;
            if (Flat(foot.At, chest) > 60 || Math.Abs(foot.At.Z - chest.Z) > 40) continue;
            if (TrackOf(faces, top.At, foot.At) is { } slope && TrackProblem(slope.Top, slope.Foot, 125) == null) return true;
        }
        return false;
    }

    /// <summary>The supercharge ground down the line from a track's top to its chest, measured on the faces near the line:
    /// its highest and lowest ends (null when there is none).</summary>
    private static (Vector3f Top, Vector3f Foot)? TrackOf(IReadOnlyList<Vector3f[]> faces, Vector3f top, Vector3f foot)
    {
        double dx = foot.X - top.X, dy = foot.Y - top.Y, length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1) return null;
        dx /= length; dy /= length;
        List<(double Along, double Z)> points = [];
        foreach (var f in faces)
            foreach (var v in f)
            {
                double along = (v.X - top.X) * dx + (v.Y - top.Y) * dy, across = Math.Abs(-(v.X - top.X) * dy + (v.Y - top.Y) * dx);
                if (along >= -40 && along <= length + 40 && across <= 160) points.Add((along, v.Z));
            }
        if (points.Count < 3) return null;
        // The slope itself: from where the ground last stands at its top height to where it first reaches its foot's
        // (the flat run-in and run-out either side are not the slope).
        double zTop = points.Max(p => p.Z), zFoot = points.Min(p => p.Z);
        double from = points.Where(p => p.Z >= zTop - 3).Max(p => p.Along), to = points.Where(p => p.Z <= zFoot + 3).Min(p => p.Along);
        if (to <= from) return null;
        Vector3f At(double along, double z) => new((float)(top.X + dx * along), (float)(top.Y + dy * along), (float)z);
        return (At(from, zTop), At(to, zFoot));
    }

    private static double Flat(Vector3f a, Vector3f b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Plain words for a metal chest in a Spyro 2 or Year of the Dragon level with no supercharge ground.</summary>
    public static string NoHostedGroundMessage(string levelName) =>
        $"Only a supercharged Spyro breaks a metal chest (a charge or a flame just bounces off), and {levelName} has no supercharge ground. " +
        "Make it a random level with supercharge tracks (Create › Random Level Here…, Supercharge tracks ticked): a metal chest then waits at the foot of each track.";

    /// <summary>Plain words for a metal chest in a level with no supercharge ground.</summary>
    public static string NoGroundMessage(string levelName) =>
        $"Only a supercharged Spyro breaks a metal chest (a charge or a flame just bounces off), and {levelName} has no supercharge ground. " +
        "Give it a supercharge track first: a straight downhill strip of supercharge ground (Tile Type… › Supercharge ramp), " +
        $"about {RunUpNeeded(15)!.Value:N0} units long at 15 degrees, then add the chest at its foot.";
}
