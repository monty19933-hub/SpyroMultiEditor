using System.Numerics;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Somebody to play in Spyro's place (<see cref="HunterModel"/>, <see cref="Ripto.RiptoModel"/>): his body, his pictures and
/// a pose for every movement the three games ask for, read from the player's own disc. What writes him into a game
/// (<see cref="HunterPlayer"/>, <see cref="HunterPackage"/>, <see cref="HunterFace"/>) knows him only by this.
/// Axes as the games' object models': x forward, y to his right, z down; the ground at z 0.</summary>
public abstract class PlayerFigure(YearOfTheDragonModels pictures, IReadOnlyList<YotdFace> faces)
{
    public abstract string Name { get; }
    /// <summary>The level his faces' pictures come from (its texture image).</summary>
    public YearOfTheDragonModels Pictures { get; } = pictures;
    /// <summary>The texture memory his pictures lie in (the right half, x 512-1023).</summary>
    public byte[] Vram => Pictures.Vram;
    /// <summary>Every face, in one order for all poses.</summary>
    public IReadOnlyList<YotdFace> Faces { get; } = faces;
    public abstract int Vertices { get; }

    /// <summary>His poses for a movement.</summary>
    public abstract IReadOnlyList<Vector3[]> Frames(HunterModel.Clip clip);
    /// <summary>What he does in each of Spyro 2's animations (Year of the Dragon's: <see cref="HunterPlayer.FromYotd"/>).</summary>
    public abstract IReadOnlyDictionary<int, HunterPlayer.Move> Moves { get; }

    /// <summary>His vertices in the order the sequels' file has them, and how many of them are the part below the waist, which goes on
    /// by itself while the rest does something else. One may stand there twice (the faces take the first); a double that no face
    /// may take is told by its complement (~v).</summary>
    public abstract (int[] Order, int Lower) Order(bool yearOfTheDragon);
    /// <summary>The ring of vertices the upper part turns on.</summary>
    public abstract IReadOnlyList<int> Waist { get; }
    /// <summary>Whether a vertex counts for how tall he is (gear and wings do not), and whether it throws his shadow.</summary>
    public abstract bool OfBody(int vertex);
    public abstract bool OfShadow(int vertex);
    /// <summary>Whether a face is seen from behind too.</summary>
    public virtual bool BothSides(YotdFace face) => face.TwoSided;

    /// <summary>Whether a vertex belongs to his head: the face on the life counter.</summary>
    public abstract bool OfHead(int vertex);
    /// <summary>The corners where the head ends and the neck begins, going round (four or more, an even number).</summary>
    public abstract IReadOnlyList<int> Neck { get; }
    /// <summary>The corners of his eyes' faces, and what covers them when he blinks: the lid and its edge (as the pictures' colours).</summary>
    public abstract IReadOnlyList<int> Eyes { get; }
    public abstract (int Lid, int Edge) Lids { get; }
    /// <summary>How far he turns his face to the player on the sequels' life counter (degrees).</summary>
    internal virtual double CounterTurn => 58;
    /// <summary>How far up on an eye's picture a texel lies: 0 at the lower lid, 1 under the brow.</summary>
    internal abstract double EyeUp(double u, double v);
    /// <summary>An eye in plain faces, for the counter that has no pictures.</summary>
    internal abstract HunterHead.EyeShape Eye { get; }
    /// <summary>Whether the picture most of his head's faces have is a fur with spots.</summary>
    internal virtual bool Spotted => false;

    /// <summary>How far he gets in one round of his steps (walking, jogging, running, charging).</summary>
    public abstract (double Walk, double Jog, double Run, double Charge) Strides { get; }
    /// <summary>How much lower than the ground's own frame he is drawn in a glide (Spyro the Dragon, and the sequels), and climbing: down and ahead.</summary>
    public abstract (float First, float Sequels) GlideDown { get; }
    public abstract (float Down, float Ahead) Climb { get; }

    // ---- His weapon ----
    /// <summary>Where his shot leaves him in the standing shot.</summary>
    public Vector3 Grip { get; protected set; }
    /// <summary>What flies off when he shoots, in plain colours (x ahead), and where along it its middle is.</summary>
    internal abstract (Vector3[] Shape, YotdFace[] Faces) Shot { get; }
    internal virtual float ShotMiddle => 0;
    /// <summary>How far his shot flies in one of an update's two steps, and for how many updates (the sequels).</summary>
    internal virtual (int Step, int Updates) ShotFlight => (HunterBow.Step, HunterBow.Updates);
    /// <summary>Whether it sinks at the end of its way.</summary>
    internal virtual bool ShotSinks => true;
    /// <summary>Whether it is lightning, which crackles as it bounces off.</summary>
    internal virtual bool ShotCrackles => false;
    /// <summary>His shot's sound, which plays in place of the flame's: at most <paramref name="room"/> samples, <paramref name="rate"/> a second.</summary>
    internal abstract short[] ShotSound(int rate, int room);
    /// <summary>His eyes while a fairy's power is on him (null: they stay as they are). Somebody whose eyes glow shoots three at once with it, as hard as a superflame.</summary>
    internal virtual GlowingEyes? Glow => null;
    /// <summary>The colours of his eyes' picture in <see cref="Vram"/>: the place of the first of sixteen (x 512 and more).</summary>
    internal (int X, int Y) EyeColours => Faces.First(f => f.Texture != null && f.Vertices.All(Eyes.Contains)).Texture is { } t ? (t.ClutX, t.ClutY) : default;
    /// <summary>Whether he charges faster than Spyro does.</summary>
    public virtual bool FasterCharge => false;
    /// <summary>Bytes of the player's file (the sequels) to leave for his weapon and how he listens.</summary>
    public virtual int Spare => 0;

    /// <summary>The highest place of his body in any of these frames.</summary>
    internal float Top(IReadOnlyList<Vector3[]> frames)
    {
        float top = float.MaxValue;
        foreach (var frame in frames) for (int v = 0; v < frame.Length; v++) if (OfBody(v)) top = Math.Min(top, frame[v].Z);
        return top;
    }
}
