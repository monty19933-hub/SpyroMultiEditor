using System.Numerics;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Ripto;

/// <summary>Ripto as somebody to play, read from the user's own Spyro 2: Ripto's Rage! disc: himself as he stands in his last fight
/// (Ripto's Arena, object class 687, 222 vertices, 16 animations).
/// <list type="bullet">
/// <item>Standing, running, leaping, casting with his scepter, crouching and reeling are the game's own poses.</item>
/// <item>What he never does there is made from them: his parts (<see cref="Part"/>, by vertex number) are turned about his waist, neck
/// and shoulders. So he runs with his head down and his horn ahead (<see cref="HunterModel.Clip.Gallop"/>), glides on his collar,
/// swims and climbs.</item>
/// </list>
/// Axes as the games' object models': x forward, y to his right, z down; the ground at z 0; about 1,500 units tall to his horn's tip.</summary>
public sealed partial class RiptoModel : PlayerFigure
{
    public const int HomeLevel = 28, HomeClass = 687, Body = 222;
    /// <summary>His size against the disc's while his movements are made, and what they are drawn at after that: a head shorter than
    /// Hunter, so that he and the collar behind his head leave the way ahead to be seen.</summary>
    public const float Scale = 0.85f, Drawn = 0.74f;

    public enum Part { Head, Skirt, Collar, Chest, LeftArm, RightArm, Scepter, Medallion }
    private static readonly int[] Skirt = Numbers("1-8 11-16 23 24 25 29 31 38 67 69 78 93 94 96 97 99 203-219"), Collar_ = Numbers("50-55 61 62 63 65 100-104 173 182-186"),
        Chest = Numbers("10 34 36 37 39 40 46 89-92 95 190 191 202 220 221"), LeftArm = Numbers("174-176 181 9 17 177-180"), RightArm = Numbers("105-107 126 43 44 108-111"),
        Scepter = Numbers("0 41 42 45 56-59 68 70 76 112-125"), Medallion = Numbers("26 27 28 30 32 33 35 98 192-201"),
        WaistRing = [25, 31, 99, 29, 203, 23, 96, 38, 219], NeckRing = [37, 221, 92, 89, 46, 40, 91, 190], LeftShoulder = [174, 175, 176, 181], RightShoulder = [105, 106, 107, 126];
    /// <summary>The corners of his collar (left, right) and the points of his scepter and his horn.</summary>
    public const int CollarLeft = 184, CollarRight = 100, ScepterTip = 117, HornTip = 83;
    private static readonly Part[] Parts = Assigned();

    private static int[] Numbers(string list) => [.. list.Split(' ').SelectMany(t => t.Split('-') is [var a, var b] ? Enumerable.Range(int.Parse(a), int.Parse(b) - int.Parse(a) + 1) : [int.Parse(t)])];
    private static Part[] Assigned()
    {
        var parts = new Part[Body];                                                 // (what is in no list: his head)
        foreach (var (part, list) in new[] { (Part.Skirt, Skirt), (Part.Collar, Collar_), (Part.Chest, Chest), (Part.LeftArm, LeftArm), (Part.RightArm, RightArm), (Part.Scepter, Scepter), (Part.Medallion, Medallion) })
            foreach (int v in list) parts[v] = part;
        return parts;
    }

    private readonly IReadOnlyList<YotdAnimation> _own;
    private readonly Dictionary<HunterModel.Clip, IReadOnlyList<Vector3[]>> _made = [];

    private RiptoModel(IReadOnlyList<YotdAnimation> own, YearOfTheDragonModels pictures) : base(pictures, Coloured(own[0]))
    {
        _own = own;
        Grip = Shooting(ShotAway)[ScepterTip] * Drawn;
    }

    private static readonly int[] Sockets = [74, 80, 81, 86, 87, 155, 160, 162, 164, 167];
    /// <summary>The points of his robe's hem, which all but touch the ground.</summary>
    private static readonly int[] Hem = [3, 4, 5, 6, 8, 67, 94];
    private static readonly (int R, int G, int B)[] CollarColours = [(34, 17, 42), (66, 36, 76), (96, 53, 107)];
    /// <summary>His faces, with the pitch black of his collar and clothes (which he is seen from behind in all the time) in a dark purple of
    /// his own, lighter where light falls from above and behind.</summary>
    private static IReadOnlyList<YotdFace> Coloured(YotdAnimation standing)
    {
        var p = standing.Frames[0].Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray(); var normal = new Vector3[Body];
        var inside = Mean(p, [.. NeckRing, .. WaistRing]);
        foreach (var f in standing.Faces)
        {
            var n = Vector3.Cross(p[f.Vertices[1]] - p[f.Vertices[0]], p[f.Vertices[2]] - p[f.Vertices[0]]);
            if (Vector3.Dot(n, p[f.Vertices[0]] - inside) < 0) n = -n;                   // (away from his body)
            foreach (int v in f.Vertices) normal[v] += n;
        }
        var light = Vector3.Normalize(new(-0.6f, 0.35f, -0.75f));
        // His collar as in his last fight, almost black at his neck, purple towards its edge and light at its corners, with folds running down it.
        var collar = new Dictionary<int, (byte, byte, byte)>();
        for (int row = 0; row < CollarRows.Length; row++)
            for (int k = 0; k < 7; k++)
            {
                float fold = k % 2 == 0 ? 1.12f : 0.82f; var (r, g, b) = CollarColours[row];
                if (row < 2 || k is > 0 and < 6) collar[CollarRows[row][k]] = ((byte)(r * fold), (byte)(g * fold), (byte)(b * fold));
            }
        (byte, byte, byte) Colour(int v, (byte R, byte G, byte B) c)
        {
            if (collar.TryGetValue(v, out var cloth)) return cloth;
            if (Parts[v] is Part.Head or Part.Scepter or Part.Medallion || c.R + c.G + c.B > 40) return c;
            float lit = normal[v].LengthSquared() > 0 ? Math.Max(0, Vector3.Dot(Vector3.Normalize(normal[v]), light)) : 0, share = 0.5f + 0.1f * MathF.Round(lit * 8);
            return ((byte)(66 * share), (byte)(32 * share), (byte)(80 * share));
        }
        // The skin right behind his eyes counts as a little farther: seen from the side it came in front of them (2026-12-27).
        // The hem of his robe counts as a little nearer: as he stands, his shadow on the ground was drawn over it in Year of the Dragon (2026-12-27).
        // The stone of his scepter is a see-through picture in his fight, which only comes out dull here: a ruby in its own colours instead.
        return [.. standing.Faces.Select(f => f.Texture != null && f.Vertices.All(v => Parts[v] is Part.Scepter) ? f with { Texture = null } : f.Vertices.All(Sockets.Contains) ? f with { Nearer = -1 } : f.TwoSided && f.Vertices.Any(Hem.Contains) ? f with { Nearer = 1 } : f).Select(f => f.Texture != null ? f : f with { Colours = [.. f.Colours.Select((c, k) => Colour(f.Vertices[k], c))] })];
    }

    public static RiptoModel Read(Spyro2Disc disc)
    {
        var models = Spyro2Models.Read(disc, Spyro2Levels.All[HomeLevel]);
        var own = models.Find(HomeClass) is { } entry ? models.Animations(entry) : [];
        if (own.Count != 16 || own.Any(a => a.Frames[0].Length != Body) || own[0].Faces.Count != 256)
            throw new InvalidDataException("Ripto on this Spyro 2 disc is not laid out as the USA release's.");
        return new(own, YearOfTheDragonModels.FromBlock([], models.Vram, Spyro2Models.ShiftTable(disc.Executable())));
    }

    // ---- What the writers ask for ----
    public override string Name => "Ripto";
    public override int Vertices => Body;
    public override IReadOnlyList<int> Waist => WaistRing;
    public override bool OfBody(int vertex) => Parts[vertex] is Part.Head or Part.Chest or Part.Skirt;
    public override bool OfShadow(int vertex) => Parts[vertex] is not Part.Scepter;
    public override IReadOnlyList<int> Neck { get; } = [188, 189, 127, 47, 147, 88, 172, 187];
    public override bool OfHead(int vertex) => Parts[vertex] is Part.Head;
    internal static bool OfCollar(int vertex) => Parts[vertex] is Part.Collar;
    /// <summary>Two faces, one an eye.</summary>
    public override IReadOnlyList<int> Eyes { get; } = [156, 157, 161, 163, 165, 168];
    /// <summary>His skin's orange, and the dark edge of the lid.</summary>
    internal override double CounterTurn => 50;
    internal override double EyeUp(double u, double v) => Math.Clamp((25 - v) / 17, 0, 1);
    // A slanting almond with the iris in its middle, and the skin round it.
    internal override HunterHead.EyeShape Eye { get; } = new(
        [new(0, 8), new(12, 10), new(23, 15), new(31, 24), new(23, 25), new(13, 25), new(5, 22), new(0, 0), new(31, 0), new(31, 31), new(0, 31)],
        [(null, [7, 8, 1, 0]), (null, [8, 2, 1]), (null, [8, 3, 2]), (null, [9, 4, 3]), (null, [9, 10, 5, 4]), (null, [10, 6, 5]), (null, [10, 0, 6]),
            (new(6, 17), [0, 1, 5, 6]), (new(23, 21), [2, 3, 4]), (new(13, 18), [1, 2, 4, 5])]);
    public override (int Lid, int Edge) Lids => (27 | 11 << 5 | 3 << 10, 10 | 3 << 5 | 1 << 10);
    public override (double Walk, double Jog, double Run, double Charge) Strides => (1000 * Drawn, 1900 * Drawn, 2600 * Drawn, 3000 * Drawn);
    public override (float First, float Sequels) GlideDown => (60, 130);
    public override (float Down, float Ahead) Climb => (130, 40);
    internal override (Vector3[] Shape, YotdFace[] Faces) Shot => RiptoLightning.Bolt;
    internal override (int Step, int Updates) ShotFlight => (300, 15);
    internal override bool ShotSinks => false;
    internal override bool ShotCrackles => true;
    internal override short[] ShotSound(int rate, int room) => RiptoLightning.Crack(rate, room);
    internal override GlowingEyes? Glow => _glow ??= GlowingEyes.Of([.. Vram.AsSpan(EyeColours.Y * 1024 + 2 * (EyeColours.X - 512), GlowingEyes.PaletteBytes)]);
    private GlowingEyes? _glow;
    public override int Spare => 23000;

    /// <summary>His skirt and legs go on by themselves below the waist, and with them the far edge of his collar, so that it leans the
    /// way he runs whatever his arms do. The games ask for some vertices by number: two that Spyro's wings end in (his collar's
    /// corners) and one that the flame starts from (his scepter's point); a number after the last real one of that part is a
    /// double (told by its complement), which no face has.</summary>
    public override (int[] Order, int Lower) Order(bool yearOfTheDragon)
    {
        var (wing, mouth) = yearOfTheDragon ? (85, 193) : (62, 187);
        var sway = Sway();
        // (Year of the Dragon keeps a pose for the films in every level's file, with room for 230 vertices: there the whole collar and the
        // chest above his belt stand in the lower part instead of doubles.)
        int[] rim = [.. Collar_.Where(v => v is not (CollarLeft or CollarRight)).OrderByDescending(v => sway[v]).Take(yearOfTheDragon ? Collar_.Length : RimVertices - 2)];
        int[] belly = []; if (yearOfTheDragon) { var p = Own(0, 0); var waist = Mean(p, WaistRing); belly = [.. Chest.Except(Skirt).OrderBy(v => (p[v] - waist).Length()).Take(BellyVertices)]; }
        List<int> lower = Chain([.. Skirt, .. rim, .. belly]);
        int last = lower[^1]; while (lower.Count < wing) lower.Add(~last);
        lower.Add(CollarLeft); lower.Add(CollarRight);
        List<int> upper = Chain([.. Enumerable.Range(0, Body).Where(v => !lower.Contains(v) && v != ScepterTip)]);
        upper.Insert(mouth - lower.Count, ScepterTip);
        return ([.. lower, .. upper], lower.Count);
    }
    private const int RimVertices = 12, BellyVertices = 14;

    /// <summary>How far each vertex of the collar is from his neck, standing.</summary>
    private float[] Sway()
    {
        var p = Own(0, 0); var neck = Mean(p, NeckRing);
        return [.. p.Select(v => (v - neck).Length())];
    }

    /// <summary>An order in which each vertex moves as the one before it does, as far as it can be had: what the files keep of a vertex
    /// is its way from the last one.</summary>
    private List<int> Chain(int[] vertices)
    {
        var frames = _own.SelectMany((a, i) => Enumerable.Range(0, a.Frames.Count).Where(k => k % 3 == 0).Select(k => Own(i, k))).ToArray();
        float Apart(int a, int b)
        {
            Vector3 low = new(float.MaxValue), high = new(float.MinValue);
            foreach (var f in frames) { var d = f[b] - f[a]; low = Vector3.Min(low, d); high = Vector3.Max(high, d); }
            return (high - low).Length();
        }
        List<int> chain = [vertices[0]]; var left = vertices.Skip(1).ToList();
        while (left.Count > 0) { int next = left.MinBy(v => Apart(chain[^1], v)); left.Remove(next); chain.Add(next); }
        return chain;
    }
}
