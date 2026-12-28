using System.Numerics;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter's bow, arrow and quiver: this editor's own small models, in plain colours, as extra vertices of his model
/// (<see cref="HunterModel"/>). The bow is on his back or in his hands; the arrow is on the string or folded away.</summary>
public static class HunterGear
{
    /// <summary>The bow in his hands: where he grips it (it points ahead), how far back the string is, whether the arrow is away.</summary>
    public sealed record Hold(Vector3 Grip, float String, bool ArrowAway)
    {
        /// <summary>Held like a bat, near the end of one limb (null: upright at its grip): where the other limb points, and what goes before the string.</summary>
        public Vector3? Along { get; init; }
        public Vector3 Ahead { get; init; }
        /// <summary>The bow as it is held: a place of it from (ahead, up, side) of its grip.</summary>
        internal Vector3 Place((float Ahead, float Up, float Side) p) => Along is { } along
            ? Grip + Ahead * p.Ahead + along * (p.Up + BatGrip) + Vector3.Cross(Ahead, along) * p.Side : Grip + new Vector3(p.Ahead, p.Side, -p.Up);
    }
    private const float BatGrip = 270;
    public const float StringRest = 190, StringDrawn = 430;
    private const float Length = 430, Thick = 24;
    // Bow: the grip (4), each limb's middle (3) and tip (1), the string's nock (2). Arrow: tail (3), front (3), tip (1), feathers (2). Quiver: mouth (4), foot (4), arrows (3).
    private const int BowCount = 4 + 2 * 4 + 2, ArrowCount = 9, QuiverCount = 11;
    public const int Count = BowCount + ArrowCount + QuiverCount;

    private static readonly (byte, byte, byte) Wood = (132, 74, 34), WoodLight = (190, 122, 62), WoodDark = (84, 44, 20), Cord = (226, 220, 200), Shaft = (214, 176, 112),
        Steel = (200, 208, 220), Feather = (214, 40, 36), FeatherLight = (250, 120, 96), SteelLight = (244, 248, 255), Streak = (255, 244, 190), StreakEnd = (232, 176, 72), Leather = (112, 62, 34), LeatherDark = (66, 36, 22), LeatherLight = (164, 100, 56);

    /// <summary>The bow's vertices from (ahead, up, side) of its grip.</summary>
    private static IEnumerable<(float Ahead, float Up, float Side)> BowShape(float pull)
    {
        yield return (Thick, 0, 0); yield return (0, 0, Thick); yield return (-Thick, 0, 0); yield return (0, 0, -Thick);
        foreach (int s in new[] { 1, -1 })
        {
            yield return (-22 + Thick, s * Length * 0.55f, 0); yield return (-22 - Thick * 0.6f, s * Length * 0.55f, Thick * 0.8f); yield return (-22 - Thick * 0.6f, s * Length * 0.55f, -Thick * 0.8f);
            yield return (-StringRest, s * Length, 0);
        }
        yield return (-pull, 6, 0); yield return (-pull, -6, 0);
    }

    internal static IEnumerable<Vector3> Place(Func<Vector3, Vector3> back, Hold? hold, Vector3 hidden)
    {
        // On his back: slung from one shoulder to the other hip, its belly away from him.
        Vector3 Slung((float Ahead, float Up, float Side) p)
        {
            const float cos = 0.80f, sin = 0.60f;
            return back(new(-210 - p.Ahead * 0.55f, p.Up * sin + p.Side * cos, -1010 - p.Up * cos + p.Side * sin));
        }
        foreach (var p in BowShape(hold?.String ?? StringRest))
            yield return hold == null ? Slung(p) : hold.Place(p);
        if (hold is { ArrowAway: false })
            foreach (var p in ArrowShape()) yield return hold.Grip + new Vector3(p.X - hold.String, p.Y, p.Z);
        else for (int i = 0; i < ArrowCount; i++) yield return hidden;
        // The quiver, across his back the other way.
        Vector3 Quiver(float along, float across, float deep) => back(new(-150 - deep, -along * 0.45f + across * 0.9f, -1010 - along * 0.9f - across * 0.45f));
        foreach (float along in new[] { 250f, -210f })
        {
            float w = along > 0 ? 62 : 46;
            yield return Quiver(along, -w, -w * 0.5f); yield return Quiver(along, w, -w * 0.5f); yield return Quiver(along, w, w); yield return Quiver(along, -w, w);
        }
        yield return Quiver(370, -50, 0); yield return Quiver(385, 48, 20); yield return Quiver(250, 0, 10);
    }

    /// <summary>The arrow pointing ahead, its nock at the origin.</summary>
    public static IEnumerable<Vector3> ArrowShape()
    {
        const float r = 11, length = 520;
        foreach (float x in new[] { 0f, length - 70 }) { yield return new(x, 0, -r); yield return new(x, r, r * 0.6f); yield return new(x, -r, r * 0.6f); }
        yield return new(length + 20, 0, 0);
        yield return new(-10, 0, -58); yield return new(-10, 50, 32);
    }

    internal static IEnumerable<YotdFace> Faces(int first)
    {
        YotdFace Flat(bool two, params (int V, (byte, byte, byte) C)[] c) => new([.. c.Select(x => first + x.V)], [.. c.Select(x => x.C)], two, null);
        // The bow.
        foreach (int limb in new[] { 4, 8 })
        {
            int tip = limb + 3;
            yield return Flat(true, (0, WoodLight), (1, Wood), (limb + 1, Wood), (limb, WoodLight));
            yield return Flat(true, (0, WoodLight), (3, Wood), (limb + 2, Wood), (limb, WoodLight));
            yield return Flat(true, (1, Wood), (3, Wood), (limb + 2, WoodDark), (limb + 1, WoodDark));
            yield return Flat(true, (limb, WoodLight), (limb + 1, Wood), (tip, WoodDark));
            yield return Flat(true, (limb, WoodLight), (limb + 2, Wood), (tip, WoodDark));
            yield return Flat(true, (limb + 1, WoodDark), (limb + 2, WoodDark), (tip, WoodDark));
            yield return Flat(true, (tip, Cord), (12, Cord), (13, Cord));
        }
        int a = BowCount;
        foreach (var f in ArrowFaces(first + a)) yield return f;
        int q = a + ArrowCount;
        for (int k = 0; k < 4; k++)
        {
            int n = (k + 1) % 4;
            yield return Flat(true, (q + k, LeatherLight), (q + n, Leather), (q + 4 + n, LeatherDark), (q + 4 + k, LeatherDark));
        }
        yield return Flat(true, (q, LeatherDark), (q + 1, LeatherDark), (q + 2, LeatherDark), (q + 3, LeatherDark));
        yield return Flat(true, (q + 8, Feather), (q, Shaft), (q + 10, Feather)); yield return Flat(true, (q + 9, Feather), (q + 1, Shaft), (q + 10, Feather));
    }

    /// <summary>The arrow in the air, which the player sees from behind and far off: twice as thick as the one on the bow, with
    /// a broad head, tall feathers and a short bright streak after it.</summary>
    internal static (Vector3[] Shape, YotdFace[] Faces) FlyingArrow()
    {
        List<Vector3> shape = []; List<YotdFace> faces = [];
        void Face(params (Vector3 P, (byte, byte, byte) C)[] corners)
        {
            int[] at = [.. corners.Select(c => { int k = shape.IndexOf(c.P); if (k < 0) { k = shape.Count; shape.Add(c.P); } return k; })];
            faces.Add(new(at, [.. corners.Select(c => c.C)], true, null));
        }
        Vector3 Round(float x, float r, int third, float turn = 0) => new(x, MathF.Round(r * MathF.Sin(MathF.Tau * (third + turn) / 3)), MathF.Round(-r * MathF.Cos(MathF.Tau * (third + turn) / 3)));
        for (int k = 0; k < 3; k++)
        {
            Face((Round(0, 24, k), Shaft), (Round(0, 24, k + 1), Shaft), (Round(560, 24, k + 1), Shaft), (Round(560, 24, k), Shaft));
            Face((Round(540, 58, k), Steel), (Round(540, 58, k + 1), Steel), (new(760, 0, 0), SteelLight));
            Face((Round(230, 20, k), Feather), (Round(0, 128, k), Feather), (Round(-60, 118, k), FeatherLight), (Round(0, 20, k), Feather));
        }
        Face((new(-40, 34, 0), Streak), (new(-40, -34, 0), Streak), (new(-640, 0, 0), StreakEnd));
        Face((new(-40, 0, 34), Streak), (new(-40, 0, -34), Streak), (new(-640, 0, 0), StreakEnd));
        return ([.. shape], [.. faces]);
    }

    internal static IEnumerable<YotdFace> ArrowFaces(int a)
    {
        YotdFace Flat(params (int V, (byte, byte, byte) C)[] c) => new([.. c.Select(x => a + x.V)], [.. c.Select(x => x.C)], true, null);
        for (int k = 0; k < 3; k++) { int n = (k + 1) % 3; yield return Flat((k, Shaft), (n, Shaft), (3 + n, Shaft), (3 + k, Shaft)); yield return Flat((3 + k, Steel), (3 + n, Steel), (6, Steel)); }
        yield return Flat((0, Feather), (7, Feather), (3, Shaft)); yield return Flat((1, Feather), (8, Feather), (4, Shaft));
    }
}
