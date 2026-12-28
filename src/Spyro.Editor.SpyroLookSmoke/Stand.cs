using System.Numerics;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Somebody made up, for what only asks about his weapon and his steps (source-free): with or without eyes that glow.</summary>
sealed class Stand(bool glows) : PlayerFigure(YearOfTheDragonModels.FromBlock([], new byte[0x80000], new uint[128]), [])
{
    public override string Name => glows ? "Stand with glowing eyes" : "Stand";
    public override int Vertices => 0;
    public override IReadOnlyList<Vector3[]> Frames(HunterModel.Clip clip) => [];
    public override IReadOnlyDictionary<int, HunterPlayer.Move> Moves { get; } = new Dictionary<int, HunterPlayer.Move>();
    public override (int[] Order, int Lower) Order(bool yearOfTheDragon) => ([], 0);
    public override IReadOnlyList<int> Waist => [];
    public override bool OfBody(int vertex) => true;
    public override bool OfShadow(int vertex) => true;
    public override bool OfHead(int vertex) => true;
    public override IReadOnlyList<int> Neck => [];
    internal override double EyeUp(double u, double v) => 0;
    internal override HunterHead.EyeShape Eye => new([], []);
    public override IReadOnlyList<int> Eyes => [];
    public override (int Lid, int Edge) Lids => (1, 2);
    public override (double Walk, double Jog, double Run, double Charge) Strides => (HunterModel.WalkStride, HunterModel.JogStride, HunterModel.RunStride, HunterModel.GallopStride);
    public override (float First, float Sequels) GlideDown => (0, 0);
    public override (float Down, float Ahead) Climb => (0, 0);
    internal override (Vector3[] Shape, YotdFace[] Faces) Shot => glows ? Spyro.Editor.Core.Ripto.RiptoLightning.Bolt : HunterGear.FlyingArrow();
    internal override short[] ShotSound(int rate, int room) => glows ? Spyro.Editor.Core.Ripto.RiptoLightning.Crack(rate, room) : HunterSound.Twang(rate, room);
    internal override GlowingEyes? Glow => glows ? Eyes_ : null;
    /// <summary>An eye's colours: nothing, white, grey, a pupil, and a reddish rim.</summary>
    internal static readonly GlowingEyes Eyes_ = GlowingEyes.Of([0, 0, 0xFF, 0x7F, 0x10, 0x42, 0x41, 0x08, 0xC9, 0x18, .. Enumerable.Range(0, 11).SelectMany(i => new byte[] { (byte)(i + 1), 0x20 })]);
    public override bool FasterCharge => !glows;
}
