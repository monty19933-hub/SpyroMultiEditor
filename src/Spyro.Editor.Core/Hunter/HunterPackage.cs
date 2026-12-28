using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter as a Spyro the Dragon object package, with every movement he needs in Spyro's place and his arrow as one
/// more animation (with its own few vertices and faces).</summary>
public static class HunterPackage
{
    /// <summary>His size against Year of the Dragon's: about 1,000 units tall beside Spyro the Dragon's doors and enemies.</summary>
    public const double Size = 0.65;
    /// <summary>Spyro's position is this much above the ground he stands on.</summary>
    public const int Feet = 352;
    /// <summary>How far above Spyro's position the top of his head is on the surface: treading water and swimming.</summary>
    private const float TreadingTop = 290, PaddlingTop = 240;
    /// <summary>How much lower he floats under water than he stands, so that his middle is where Spyro's is.</summary>
    private const float DriftingDown = 230;

    /// <summary>How much lower a movement is than its own ground.</summary>
    private static float Down(PlayerFigure who, HunterModel.Clip clip, IReadOnlyList<Vector3[]> frames)
    {
        float ToTop(double above) => (float)((-above - Feet) / Size) - who.Top(frames);
        return clip switch
        {
            HunterModel.Clip.WingsFlap or HunterModel.Clip.WingsGlide => who.GlideDown.First,
            HunterModel.Clip.Treading => ToTop(TreadingTop),
            HunterModel.Clip.Paddling => ToTop(PaddlingTop),
            HunterModel.Clip.Drifting => DriftingDown,
            _ => 0,
        };
    }

    /// <summary>How far he gets in one round of a movement on the ground (units; 0: it keeps its own time).</summary>
    private static double Stride(PlayerFigure who, int id) => Size * id switch
    {
        Walking => who.Strides.Walk, Jogging => who.Strides.Jog, Running or ShootRunning or ShootRunningAway => who.Strides.Run, Gallop => who.Strides.Charge, _ => 0,
    };
    /// <summary>For each unit he gets on: 1/256 of a frame's 64 parts (a movement of <paramref name="frames"/> frames).</summary>
    public static byte Pace(PlayerFigure who, Move move, int frames) => Stride(who, move.Id) is > 0 and var stride ? (byte)Math.Clamp(Math.Round(256 * 64 * frames / stride), 1, 255) : (byte)0;
    /// <summary>The least a movement on the ground goes in a tick: he never freezes in the middle of a step.</summary>
    public static int Least(Move move) => move.Id == Gallop ? 34 : move.Id is Walking or Jogging or Running or ShootRunning or ShootRunningAway ? 12 : 0;

    public enum Timing { WithSpyro = 0, Own = 1 }
    /// <summary>One movement of the package: its id (Spyro 2's numbers for the swims and the hover, so the look's own picking
    /// finds them), the clip, whether it keeps its own time, and its speed (key frames: 64 is one a tick).</summary>
    public sealed record Move(int Id, HunterModel.Clip Clip, Timing Timing = Timing.WithSpyro, int Speed = 32);

    public const int Standing = 100, Running = 101, Stopping = 102, Jumping = 103, Falling = 104, Gallop = 106, GallopLeap = 107, Glide = 108,
        Flap = 109, Shoot = 112, ShootRunning = 113, ShootRunningAway = 114, ShootAir = 115, Hurt = 116, Dying = 117, Rolling = 118, Talking = 119, Walking = 120, Jogging = 121, Blow = 122;
    public static readonly IReadOnlyList<Move> Moves =
    [
        new(Standing, HunterModel.Clip.Standing, Timing.Own, 16), new(Running, HunterModel.Clip.Running, Timing.Own, 36),
        new(Walking, HunterModel.Clip.Walking, Timing.Own, 30), new(Jogging, HunterModel.Clip.Jogging, Timing.Own, 36),
        new(Stopping, HunterModel.Clip.Stopping), new(Jumping, HunterModel.Clip.Jumping), new(Falling, HunterModel.Clip.Falling),
        new(Gallop, HunterModel.Clip.Gallop, Timing.Own, 52), new(GallopLeap, HunterModel.Clip.GallopLeap),
        new(Glide, HunterModel.Clip.WingsGlide, Timing.Own, 8), new(Flap, HunterModel.Clip.WingsFlap, Timing.Own, 40),
        new(Shoot, HunterModel.Clip.Shoot), new(ShootRunning, HunterModel.Clip.ShootRunning, Timing.Own, 36),
        new(ShootRunningAway, HunterModel.Clip.ShootRunningAway, Timing.Own, 36), new(ShootAir, HunterModel.Clip.ShootAir),
        new(Blow, HunterModel.Clip.Blow), new(Hurt, HunterModel.Clip.Hurt), new(Dying, HunterModel.Clip.Dying), new(Rolling, HunterModel.Clip.Rolling),
        new(Talking, HunterModel.Clip.Talking, Timing.Own, 24),
        new(Spyro2SpyroModel.SurfaceIdle, HunterModel.Clip.Treading, Timing.Own, 20), new(Spyro2SpyroModel.SurfaceSwim, HunterModel.Clip.Paddling, Timing.Own, 26),
        new(Spyro2SpyroModel.Dive, HunterModel.Clip.Swimming, Timing.Own, 22), new(Spyro2SpyroModel.UnderwaterIdle, HunterModel.Clip.Drifting, Timing.Own, 16),
        new(Spyro2SpyroModel.Dash, HunterModel.Clip.SwimmingFast, Timing.Own, 34), new(Spyro2SpyroModel.Hover, HunterModel.Clip.WingsFlap, Timing.Own, 64),
    ];

    /// <summary>Spyro the Dragon's animation (his body's) and Hunter's movement for it. Every other one shows him standing, so the
    /// game's Spyro never comes back in the middle of a level. (Standing for a while plays 19 or 40, a steep slope 20: he is on the
    /// ground in them, so they are none of the falls.)</summary>
    public static readonly IReadOnlyDictionary<int, int> ForSpyro = new Dictionary<int, int>
    {
        [0] = Standing, [1] = Running, [2] = Running, [22] = Running, [23] = Hurt, [3] = Stopping, [4] = Stopping, [5] = Jumping, [6] = Falling, [7] = Standing,
        [8] = Hurt, [9] = Standing, [10] = Rolling, [11] = Rolling, [12] = Gallop, [25] = Gallop, [45] = Gallop, [13] = Hurt, [14] = Hurt, [15] = Hurt,
        [16] = Glide, [24] = Glide, [17] = Falling, [18] = Flap, [19] = Standing, [20] = Standing, [21] = GallopLeap, [29] = Hurt, [30] = Falling, [31] = Dying, [32] = Dying,
        [33] = Glide, [34] = Flap, [35] = Glide,
    };

    /// <summary>How large his pictures are: as on the disc, the ones on few faces at half size, or all at half size.</summary>
    public enum Detail { Full, Mixed, Half }

    /// <summary>The package with <paramref name="moves"/> in order, then the arrow; every <paramref name="step"/>-th frame of the longer ones.</summary>
    public static CrashSpyroModel.Result Build(PlayerFigure hunter, IReadOnlyList<Move> moves, int step = 1, Detail detail = Detail.Full)
    {
        var (faces, pictures) = Smaller(hunter, detail);
        var art = new YearOfTheDragonSpyroModel.Art(pictures);
        List<CrashSpyroModel.Triangle> triangles = Triangles(faces, art);
        (double X, double Y, double Z) Put(Vector3 p, float down) => (p.X * Size, p.Y * Size, (p.Z + down) * Size + Feet);
        var clips = moves.Select(m => hunter.Frames(m.Clip)).ToArray();
        var steps = moves.Select((m, i) => StepFor(clips[i].Count, m, step)).ToArray();
        var world = moves.Select((m, i) =>
        {
            float down = Down(hunter, m.Clip, clips[i]);
            return clips[i].Where((_, k) => k % steps[i] == 0).Select(f => f.Select(p => Put(p, down)).ToArray()).ToArray();
        }).ToArray();
        var meta = moves.Select((m, i) => new CrashSpyroModel.Animation($"{hunter.Name} {m.Clip}", true, HidesParts: true)).ToArray();
        var body = CrashSpyroModel.Package(hunter.Name, meta, world, triangles, collision: false, sounds: null, art.Vram, YearOfTheDragonSpyroModel.StoredLimit, shareFrames: true);
        for (int i = 0; i < moves.Count; i++)
        {
            int header = BinaryPrimitives.ReadInt32LittleEndian(body.Package.AsSpan(0x38 + 4 * i));
            body.Package[header + 0xC] = (byte)Math.Max(1, moves[i].Speed / steps[i]);
        }
        var shot = hunter.Shot;
        (double, double, double)[] flying = [.. shot.Shape.Select(p => ((double)((p.X - hunter.ShotMiddle) * Size), (double)(p.Y * Size), (double)(p.Z * Size)))];
        // (Lightning comes apart into small sparks: the same at half the size.)
        (double, double, double)[][][] shots = hunter.Glow == null ? [[flying]] : [[flying], [[.. flying.Select(p => (p.Item1 * HunterBow.SmallShot, p.Item2 * HunterBow.SmallShot, p.Item3 * HunterBow.SmallShot))]]];
        var arrow = CrashSpyroModel.Package("Hunter's arrow", [.. shots.Select(_ => new CrashSpyroModel.Animation("arrow", false, HidesParts: true))], shots, Triangles(shot.Faces, art), false, null, art.Vram);
        return body with { Package = Join(body.Package, arrow.Package) };
    }

    /// <summary>His faces and pictures with the tiles <paramref name="detail"/> names at half size (each in its own old place).</summary>
    private static (IReadOnlyList<YotdFace> Faces, YearOfTheDragonModels Pictures) Smaller(PlayerFigure hunter, Detail detail)
    {
        if (detail == Detail.Full) return (hunter.Faces, hunter.Pictures);
        static (int Page, int Clut, int U, int V) Tile(YotdTexture t) => (t.Page, t.ClutY * 1024 + t.ClutX, t.Uv.Min(p => p.U) & ~31, t.Uv.Min(p => p.V) & ~31);
        var halved = hunter.Faces.Where(f => f.Texture is { Depth: 0 }).GroupBy(f => Tile(f.Texture!))
            .Where(g => detail == Detail.Half || g.Count() < 10).ToDictionary(g => g.Key, g => g.First().Texture!);
        byte[] vram = hunter.Vram.ToArray();
        foreach (var (tile, texture) in halved)
        {
            int left = ((tile.Page & 15) * 64 - 512) * 2, top = (tile.Page >> 4 & 1) * 256;
            int At(int u, int v) => (top + v) * 1024 + left + u / 2;
            int Index(int u, int v) => hunter.Vram[At(u, v)] >> 4 * (u & 1) & 15;
            var palette = Enumerable.Range(0, 16).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(hunter.Vram.AsSpan(texture.ClutY * 1024 + (texture.ClutX - 512 + i) * 2))).ToArray();
            for (int v = 0; v < 16; v++)
                for (int u = 0; u < 16; u++)
                {
                    int[] four = [Index(tile.U + 2 * u, tile.V + 2 * v), Index(tile.U + 2 * u + 1, tile.V + 2 * v), Index(tile.U + 2 * u, tile.V + 2 * v + 1), Index(tile.U + 2 * u + 1, tile.V + 2 * v + 1)];
                    // The one of the four nearest to all of them.
                    int best = four.MinBy(i => four.Sum(j => Apart(palette[i], palette[j])));
                    int at = At(tile.U + u, tile.V + v), shift = 4 * (u & 1);
                    vram[at] = (byte)(vram[at] & ~(15 << shift) | best << shift);
                }
        }
        var faces = hunter.Faces.Select(f => f.Texture is { Depth: 0 } t && halved.ContainsKey(Tile(t))
            ? f with { Texture = t with { Uv = [.. t.Uv.Select(p => ((p.U & ~31) + (p.U & 31) / 2, (p.V & ~31) + (p.V & 31) / 2))] } } : f).ToList();
        return (faces, hunter.Pictures.WithVram(vram));
    }

    private static int Apart(ushort a, ushort b)
    {
        if ((a & 0x7FFF) == 0 != ((b & 0x7FFF) == 0)) return 10000;
        int r = (a & 31) - (b & 31), g = (a >> 5 & 31) - (b >> 5 & 31), l = (a >> 10 & 31) - (b >> 10 & 31);
        return r * r + g * g + l * l;
    }

    /// <summary>The fewest frames he is written with (<see cref="Lean"/>: where the long ones begin to be thinned hard), and the
    /// movements he does without then: another one shows in their place.</summary>
    public const int Leanest = 7, Lean = 5, Thin = 6;
    /// <summary>The movements <paramref name="step"/> has: fewer of them as it gets leaner.</summary>
    public static bool Has(int step, int move) => !(step >= 3 && move is Talking or Jogging || step >= Lean && move == ShootRunningAway || step >= Thin && move is ShootAir or GallopLeap || step >= Leanest && move == Blow);
    /// <summary>Every how many frames of a movement are written: those that go round only by a share that leaves equal steps, those on the ground at every other one at least.</summary>
    private static int StepFor(int frames, Move move, int step)
    {
        if (move.Clip is HunterModel.Clip.Shoot or HunterModel.Clip.ShootAir) return 1;
        if (move.Clip is HunterModel.Clip.GallopLeap or HunterModel.Clip.Dying or HunterModel.Clip.Stopping) return step >= Lean ? 2 : 1;
        if (move.Clip is HunterModel.Clip.Blow) return step >= Lean ? 2 : 1;
        if (move.Clip is HunterModel.Clip.WingsGlide or HunterModel.Clip.Hurt && step >= Thin) return frames % 2 == 0 ? 2 : 1;
        int most = Least(move) > 0 ? step >= 3 ? 2 : 1 : frames > 12 ? Math.Min(step >= Lean ? 6 : 4, 2 * step) : frames > 6 ? step : 1;
        while (move.Timing == Timing.Own && frames % most != 0) most--;
        return most;
    }

    private static List<CrashSpyroModel.Triangle> Triangles(IReadOnlyList<YotdFace> faces, YearOfTheDragonSpyroModel.Art art)
    {
        List<CrashSpyroModel.Triangle> triangles = [];
        foreach (var face in faces)
        {
            int[][] parts = face.Vertices.Length == 3 ? [[0, 1, 2]] : [[0, 1, 2], [0, 2, 3]];
            foreach (var part in parts)
            {
                // Spyro the Dragon's object renderer keeps the other turn as the front: one-sided triangles are reversed.
                int[] k = face.TwoSided ? part : [part[0], part[2], part[1]];
                byte[]? field = null; (byte, byte, byte) average = (128, 128, 128);
                if (face.Texture is { } t) (field, average) = art.Field(t, k);
                triangles.Add(new([.. k.Select(i => face.Vertices[i])], [.. k.Select(i => face.Colours[i])], face.TwoSided, field, average) { Nearer = face.Nearer });
            }
        }
        return triangles;
    }

    /// <summary>Two packages as one: the second's animations after the first's (each animation keeps its own vertices and faces).</summary>
    public static byte[] Join(byte[] first, byte[] second)
    {
        static int Word(byte[] p, int at) => BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(at));
        static void Put(byte[] p, int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(at), value);
        int n1 = Word(first, 0), n2 = Word(second, 0), md1 = Word(first, 0x34), md2 = Word(second, 0x34);
        if (Word(first, 0x14) != 0 || Word(second, 0x14) != 0) throw new InvalidDataException("Packages with a collision block are not joined.");
        int bodyBytes = (first.Length - md1 + 3) & ~3;
        int headers1 = 0x38 + 4 * n1, headers2 = 0x38 + 4 * n2, start = 0x38 + 4 * (n1 + n2);
        int length1 = Word(first, 0x38 + 4 * (n1 - 1)) - headers1 + Bytes(first, n1 - 1), length2 = Word(second, 0x38 + 4 * (n2 - 1)) - headers2 + Bytes(second, n2 - 1);
        int md = (start + length1 + length2 + 7) & ~7;
        byte[] all = new byte[md + bodyBytes + second.Length - md2];
        first.AsSpan(0, 0x38).CopyTo(all);
        Put(all, 0, n1 + n2); Put(all, 0x34, md);
        void Copy(byte[] from, int count, int headers, int length, int firstIndex, int to, int bodyShift)
        {
            from.AsSpan(headers, length).CopyTo(all.AsSpan(to));
            for (int a = 0; a < count; a++)
            {
                int h = Word(from, 0x38 + 4 * a) - headers + to;
                Put(all, 0x38 + 4 * (firstIndex + a), h);
                foreach (int field in new[] { 0x14, 0x18, 0x1C, 0x20 }) Put(all, h + field, Word(all, h + field) + bodyShift);
                int frames = BinaryPrimitives.ReadUInt16LittleEndian(all.AsSpan(h));
                for (int f = 0; f < frames; f++)
                {
                    uint word = BinaryPrimitives.ReadUInt32LittleEndian(all.AsSpan(h + 0x24 + 8 * f));
                    BinaryPrimitives.WriteUInt32LittleEndian(all.AsSpan(h + 0x24 + 8 * f), word & 0xFF000000 | (word & 0xFFFFFF) + (uint)bodyShift);
                }
            }
        }
        static int Bytes(byte[] p, int a) => 0x24 + 8 * BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(Word(p, 0x38 + 4 * a)));
        Copy(first, n1, headers1, length1, 0, start, 0);
        Copy(second, n2, headers2, length2, n1, start + length1, bodyBytes);
        first.AsSpan(md1).CopyTo(all.AsSpan(md));
        second.AsSpan(md2).CopyTo(all.AsSpan(md + bodyBytes));
        return all;
    }

    /// <summary>Where the bow is in his standing shot, from Spyro's position: ahead, to his right and up.</summary>
    public static (int Ahead, int Right, int Up) Bow(PlayerFigure hunter)
    {
        var grip = hunter.Grip;
        return ((int)(grip.X * Size), (int)(grip.Y * Size), (int)(-grip.Z * Size - Feet));
    }
}
