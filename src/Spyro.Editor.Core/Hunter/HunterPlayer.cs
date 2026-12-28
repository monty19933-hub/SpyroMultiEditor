using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter written as the player's own file of Spyro 2: Ripto's Rage! and Spyro: Year of the Dragon, in Spyro's place.
/// <list type="bullet">
/// <item>Both games keep the player in WAD entry 0 at 0x800 (62 animation headers, one shared data block) and a level's further
/// animations as pieces of its own data entry, in the same format (<see cref="Spyro2ToSpyro1.Spyro2SpyroModel"/> tells it).
/// The renderer takes the vertex counts from the header, so a figure of up to 255 vertices goes in the same place.</item>
/// <item>Every animation keeps its number, its frames and how long each lasts, so the games' own movement, loops and blending go
/// on as they were; only what is seen changes (<see cref="Moves"/>). All share his faces and colours, and nothing gets longer.</item>
/// <item>The games draw the "head" part from an animation of its own while the rest goes on: his part from the waist up is that
/// head (<see cref="Lower"/> vertices are the rest: legs, tail, wings, quiver), so he shoots over his running legs.</item>
/// </list></summary>
public sealed class HunterPlayer
{
    public const int Ids = 62, DataPointer = 0x38, Headers = 0x3C, HeaderBytes = 0x14, FrameBytes = 20, FaceBytes = 20;
    /// <summary>The vertices of the body part (below the waist, wings, quiver) and all of them.</summary>
    public const int Lower = 77, All = HunterModel.BodyVertices + HunterModel.WingVertices + HunterGear.Count;
    /// <summary>The games draw their player at 3/4 of the file's size.</summary>
    public const double Drawn = 0.75, Size = HunterPackage.Size / Drawn;
    /// <summary>The ground below the player's position, in the file's units (where Spyro's paws stand).</summary>
    public const int Feet = 370;
    public const int Page = 0x1F, PageX = 960, PageY = 256, Tile = 32;

    /// <summary>One pose at a frame of the animation: a movement of his at <paramref name="At"/> (in its own frames).</summary>
    public readonly record struct Key(int Frame, HunterModel.Clip Clip, double At);
    /// <summary>What he does in one of the games' animations: <paramref name="Loop"/> at <paramref name="Speed"/> (its frames a
    /// tick, rounded to whole turns of the animation's own loop; 0: held), until the first of <paramref name="Keys"/>, then from
    /// key to key.</summary>
    public sealed record Move(HunterModel.Clip Loop, double Speed, params Key[] Keys);

    /// <summary>Two rounds of his legs in one of Spyro's: 141 units of ground a tick running and 294 charging, so his feet stay where they stand.</summary>
    private const double Walk = 0.28, Sprint = 0.42;
    /// <summary>Spyro 2's animations (Year of the Dragon's: <see cref="FromYotd"/>).</summary>
    public static readonly IReadOnlyDictionary<int, Move> Moves = new Dictionary<int, Move>
    {
        [0] = new(HunterModel.Clip.Standing, 0.13), [1] = new(HunterModel.Clip.Jogging, Walk), [2] = new(HunterModel.Clip.Running, Walk), [22] = new(HunterModel.Clip.Running, Walk),
        [3] = new(HunterModel.Clip.Stopping, 0, new(0, HunterModel.Clip.Stopping, 0), new(3, HunterModel.Clip.Stopping, 2), new(6, HunterModel.Clip.Stopping, 2), new(9, HunterModel.Clip.Stopping, 3), new(13, HunterModel.Clip.Standing, 0)),
        [4] = new(HunterModel.Clip.Stopping, 0, new(0, HunterModel.Clip.Stopping, 1), new(5, HunterModel.Clip.Stopping, 2), new(11, HunterModel.Clip.Standing, 0)),
        [5] = new(HunterModel.Clip.Jumping, 0, new(0, HunterModel.Clip.Jumping, 0), new(4, HunterModel.Clip.Jumping, 1), new(9, HunterModel.Clip.Falling, 0), new(12, HunterModel.Clip.Falling, 1)),
        [6] = new(HunterModel.Clip.Falling, 0, new(0, HunterModel.Clip.Falling, 0), new(4, HunterModel.Clip.Falling, 1), new(6, HunterModel.Clip.Falling, 0.6), new(8, HunterModel.Clip.Falling, 1), new(11, HunterModel.Clip.Landing, 0)),
        [7] = new(HunterModel.Clip.Shoot, 0, new(0, HunterModel.Clip.Shoot, 2), new(1, HunterModel.Clip.Shoot, 3), new(2, HunterModel.Clip.Shoot, 4), new(5, HunterModel.Clip.Shoot, 4), new(7, HunterModel.Clip.Shoot, 1)),
        [8] = new(HunterModel.Clip.Talking, 0.12), [9] = new(HunterModel.Clip.Standing, 0.13),
        [12] = new(HunterModel.Clip.Gallop, Sprint), [25] = new(HunterModel.Clip.Gallop, 0.55), [61] = new(HunterModel.Clip.Gallop, 0.55),
        [13] = new(HunterModel.Clip.Hurt, 0, new(0, HunterModel.Clip.Hurt, 1), new(3, HunterModel.Clip.Hurt, 2), new(6, HunterModel.Clip.Hurt, 0), new(8, HunterModel.Clip.Standing, 0)),
        [14] = new(HunterModel.Clip.Hurt, 0, new(0, HunterModel.Clip.Hurt, 0), new(5, HunterModel.Clip.Hurt, 2), new(10, HunterModel.Clip.Hurt, 0), new(15, HunterModel.Clip.Standing, 0)),
        [15] = new(HunterModel.Clip.Hurt, 0, new(0, HunterModel.Clip.Hurt, 0), new(2, HunterModel.Clip.Hurt, 2), new(6, HunterModel.Clip.Hurt, 3), new(11, HunterModel.Clip.Hurt, 2), new(18, HunterModel.Clip.Hurt, 0), new(25, HunterModel.Clip.Standing, 0)),
        [16] = new(HunterModel.Clip.WingsGlide, 0.06), [24] = new(HunterModel.Clip.WingsFlap, 0.32), [17] = new(HunterModel.Clip.WingsFlap, 0.4), [18] = new(HunterModel.Clip.WingsFlap, 0.32),
        [49] = new(HunterModel.Clip.WingsFlap, 0.32), [60] = new(HunterModel.Clip.WingsFlap, 0.32),
        [19] = new(HunterModel.Clip.Standing, 0.13), [20] = new(HunterModel.Clip.Standing, 0.13), [38] = new(HunterModel.Clip.Talking, 0.12), [36] = new(HunterModel.Clip.Standing, 0.13),
        [21] = new(HunterModel.Clip.GallopLeap, 0),
        [26] = new(HunterModel.Clip.Flattened, 0, new(0, HunterModel.Clip.Flattened, 0), new(1, HunterModel.Clip.Flattened, 0), new(4, HunterModel.Clip.Jumping, 1)),
        [32] = new(HunterModel.Clip.Flattened, 0),
        [27] = new(HunterModel.Clip.Rolling, 0.3), [28] = new(HunterModel.Clip.Hurt, 0.1),
        [29] = new(HunterModel.Clip.Rolling, 0.35, new(7, HunterModel.Clip.Hurt, 2), new(13, HunterModel.Clip.Hurt, 1), new(18, HunterModel.Clip.Standing, 0)),
        [30] = new(HunterModel.Clip.Treading, 0.3),
        [31] = new(HunterModel.Clip.Dying, 0, new(0, HunterModel.Clip.Dying, 0), new(12, HunterModel.Clip.Dying, 4), new(24, HunterModel.Clip.Dying, 5)),
        [33] = new(HunterModel.Clip.WingsGlide, 0.06), [34] = new(HunterModel.Clip.WingsFlap, 0.32), [35] = new(HunterModel.Clip.WingsGlide, 0.06),
        [40] = new(HunterModel.Clip.Swimming, 0.22), [41] = new(HunterModel.Clip.Drifting, 0.12), [42] = new(HunterModel.Clip.SwimmingFast, 0.28),
        [43] = new(HunterModel.Clip.Paddling, 0.22), [44] = new(HunterModel.Clip.Treading, 0.14),
        [45] = new(HunterModel.Clip.Standing, 0),
        // Spyro's leap onto his head: Hunter turns over in the air and comes down on his feet.
        [46] = new(HunterModel.Clip.Rolling, 0.3, new(9, HunterModel.Clip.Falling, 0), new(10, HunterModel.Clip.Falling, 1), new(17, HunterModel.Clip.Falling, 1), new(18, HunterModel.Clip.Landing, 0),
            new(20, HunterModel.Clip.Landing, 1), new(26, HunterModel.Clip.Standing, 0)),
        [47] = new(HunterModel.Clip.Climbing, 0), [50] = new(HunterModel.Clip.Climbing, 0.18), [51] = new(HunterModel.Clip.Climbing, 0.26), [52] = new(HunterModel.Clip.Climbing, 0.26),
        [53] = new(HunterModel.Clip.Landing, 0, new(0, HunterModel.Clip.Landing, 0), new(3, HunterModel.Clip.Landing, 1), new(7, HunterModel.Clip.Standing, 0)),
        [54] = new(HunterModel.Clip.Standing, 0), [55] = new(HunterModel.Clip.WingsFlap, 0.32), [56] = new(HunterModel.Clip.Talking, 0.12), [57] = new(HunterModel.Clip.Talking, 0.12),
        [58] = new(HunterModel.Clip.Talking, 0.12), [59] = new(HunterModel.Clip.Talking, 0.12),
    };

    /// <summary>The Spyro 2 animation that Year of the Dragon's number shows.</summary>
    public static int FromYotd(int id) => id == 2 ? 22 : id is >= 3 and <= 22 ? id - 1 : id;

    /// <summary>His vertices in the file's order: neighbours follow one another, so that most fit in one byte. The games ask for
    /// three by number: 62 and 63 (Spyro's wing tips; his wings' too) and 187 (Spyro's mouth, where the flame starts; the bow's grip).</summary>
    public static readonly int[] Order =
    [
        4, 7, 154, 155, 3, 2, 150, 11, 12, 148, 10, 149, 13, 14, 157, 1, 145, 19, 143, 142, 17, 141, 16, 18, 140, 130, 20, 146, 69, 131,
        71, 72, 147, 29, 70, 73, 22, 23, 24, 21, 201, 200, 203, 202, 199, 198, 206, 196, 204, 205, 197, 168, 171, 165, 166, 172, 160, 164, 163, 162,
        169, 161, 159, 158, 167, 170, 74, 152, 15, 8, 9, 156, 151, 153, 6, 5, 144, 125, 123, 60, 61, 124, 0, 127, 126, 122, 128, 63, 64, 62,
        59, 65, 121, 120, 25, 67, 68, 66, 54, 55, 92, 35, 91, 41, 89, 42, 180, 104, 88, 43, 107, 106, 49, 109, 110, 111, 112, 115, 114, 113,
        48, 118, 47, 46, 116, 117, 77, 80, 53, 52, 51, 79, 50, 78, 76, 75, 82, 108, 105, 85, 44, 83, 84, 45, 81, 97, 37, 96, 86, 87,
        39, 94, 36, 95, 98, 38, 99, 100, 102, 103, 40, 101, 90, 179, 177, 178, 56, 195, 189, 187, 188, 194, 191, 190, 192, 193, 185, 186, 129, 57,
        58, 119, 184, 183, 182, 181, 174, 173, 175, 176, 33, 34, 93, 32, 31, 30, 26, 134, 133, 132, 137, 139, 138, 27, 28, 136, 135,
    ];

    /// <summary>The same for Year of the Dragon, which asks for the wing tips as 85 and 86 (among the rest of him, so that part
    /// is filled up with ten doubles) and for the flame's start as 193.</summary>
    public static readonly int[] YotdOrder = Yotd();
    public const int YotdLower = Lower + 10;
    private static int[] Yotd()
    {
        int[] order = [.. Order[..Lower], .. Enumerable.Repeat(Order[Lower - 1], YotdLower - Lower - 2), Order[62], Order[63], .. Order[Lower..]];
        int grip = 187 + YotdLower - Lower;
        (order[193], order[grip]) = (order[grip], order[193]);
        return order;
    }

    private readonly int[] _order;
    private readonly int _lower;
    private readonly PlayerFigure _hunter;
    internal PlayerFigure Figure => _hunter;
    private readonly byte[] _source;
    private readonly uint[] _steps;
    private readonly Func<int, (int Start, int End)> _loops;
    private readonly Func<int, int> _move;
    private readonly Dictionary<HunterModel.Clip, Vector3[][]> _clips = [];
    private readonly int _data;
    private readonly byte[] _faces, _colours;
    private readonly int _colourCount;
    private readonly List<(int U, int V)> _tiles;
    private readonly List<int> _cluts;
    private readonly List<((int Page, int U, int V, int Clut) From, int Slot)> _pictures = [];
    private readonly List<(int X, int Y)> _palettes = [];
    private readonly int _plainTile, _plainPalette;

    /// <summary>The player's file with him in it (the same length).</summary>
    public byte[] Package { get; }
    /// <summary>How closely he was written: his poses are kept to one in this many parts of a movement's frame.</summary>
    public int Detail { get; private set; }

    /// <param name="package">The player's file as the release has it (WAD entry 0 from 0x800 to its end word).</param>
    /// <param name="steps">The game's table of vertex steps.</param>
    /// <param name="loops">The frames an animation goes round between (the executable's table).</param>
    /// <param name="move">The Spyro 2 animation an id shows.</param>
    public HunterPlayer(PlayerFigure hunter, byte[] package, uint[] steps, Func<int, (int Start, int End)> loops, Func<int, int> move, bool yearOfTheDragon = false)
    {
        (_order, _lower) = hunter.Order(yearOfTheDragon);
        _hunter = hunter; _source = package; _steps = steps; _loops = loops; _move = move;
        if (package.Length < 0x2000 || I32(package, 0) != Ids) throw new InvalidDataException("The player's file is not laid out as the game's.");
        _data = I32(package, DataPointer);
        int faces = U16(package, _data);
        if (faces % FaceBytes != 0 || _data + 4 + faces > package.Length) throw new InvalidDataException("The player's faces are not laid out as the game's.");
        HashSet<(int, int)> tiles = []; HashSet<int> cluts = [];
        for (int f = _data + 4; f < _data + 4 + faces; f += FaceBytes)
        {
            tiles.Add((Math.Min(Math.Min(package[f + 8], package[f + 12]), Math.Min(package[f + 16], package[f + 18])) & ~31, Math.Min(Math.Min(package[f + 9], package[f + 13]), Math.Min(package[f + 17], package[f + 19])) & ~31));
            cluts.Add(U16(package, f + 10));
            if (package[f + 14] != Page) throw new InvalidDataException("The player's pictures are not where the game keeps them.");
        }
        _tiles = [.. tiles.OrderBy(t => t.Item2).ThenBy(t => t.Item1)]; _cluts = [.. cluts.Order()];
        foreach (var t in hunter.Faces.Where(f => f.Texture != null).Select(f => f.Texture!))
        {
            if (t.Depth != 0) throw new InvalidDataException($"{_hunter.Name}'s pictures are not in 16 colours.");
            var from = Picture(t);
            if (_pictures.All(p => p.From != from)) _pictures.Add((from, _pictures.Count));
            if (!_palettes.Contains((t.ClutX, t.ClutY))) _palettes.Add((t.ClutX, t.ClutY));
        }
        _plainTile = _pictures.Count; _plainPalette = _palettes.Count;
        if (_plainTile >= _tiles.Count || _plainPalette >= _cluts.Count) throw new InvalidDataException($"{_hunter.Name}'s pictures do not fit in the place of Spyro's.");
        (_faces, _colours, _colourCount) = Faces();
        Package = Write();
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    private static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
    private static void Put32(byte[] b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), v);
    private static void Put16(byte[] b, int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(at), (ushort)v);

    // ---- Pictures ----
    /// <summary>Where the colours of his eyes lie in the game's picture memory (the first of sixteen).</summary>
    public (int X, int Y) EyePlace => _cluts[_palettes.IndexOf(_hunter.EyeColours)] is var c ? ((c & 63) * 16, c >> 6) : default;
    private static (int Page, int U, int V, int Clut) Picture(YotdTexture t) => (t.Page & 0x1F, t.Uv.Min(p => p.U) & ~31, t.Uv.Min(p => p.V) & ~31, 0);

    /// <summary>His pictures and palettes over Spyro's in a level's texture memory (its right half, x 512-1023, 512 rows).</summary>
    public void Paint(Span<byte> vram)
    {
        if (vram.Length < 1024 * 512) throw new InvalidDataException("The level's texture memory is too short.");
        static int At(int x, int y) => y * 1024 + (x - 512) * 2;
        void Row(Span<byte> to, int slot, int row, ReadOnlySpan<byte> bytes) => bytes.CopyTo(to[(At(PageX, PageY + _tiles[slot].V + row) + _tiles[slot].U / 2)..]);
        foreach (var (from, slot) in _pictures)
            for (int y = 0; y < Tile; y++)
                Row(vram, slot, y, _hunter.Vram.AsSpan(At((from.Page & 15) * 64, (from.Page >> 4) * 256 + from.V + y) + from.U / 2, Tile / 2));
        Span<byte> plain = stackalloc byte[Tile / 2]; plain.Fill(0x11);
        for (int y = 0; y < Tile; y++) Row(vram, _plainTile, y, plain);
        void Palette(Span<byte> to, int slot, ReadOnlySpan<byte> colours) => colours.CopyTo(to[At((_cluts[slot] & 63) * 16, _cluts[slot] >> 6)..]);
        for (int p = 0; p < _palettes.Count; p++) Palette(vram, p, _hunter.Vram.AsSpan(At(_palettes[p].X, _palettes[p].Y), 32));
        // The gear's plain picture: a half grey, which leaves a corner's colour as it is.
        Span<byte> grey = stackalloc byte[32]; grey.Clear();
        for (int i = 1; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(grey[(2 * i)..], 0x4210);
        Palette(vram, _plainPalette, grey);
    }

    private (byte[] Faces, byte[] Colours, int Count) Faces()
    {
        int[] place = new int[_hunter.Vertices]; for (int k = _order.Length - 1; k >= 0; k--) if (_order[k] >= 0) place[_order[k]] = k;
        var (index, colours) = Fewer(_hunter.Faces.SelectMany(f => f.Colours).ToList(), 128);
        byte[] faces = new byte[4 + FaceBytes * _hunter.Faces.Count];
        Put16(faces, 0, faces.Length - 4);
        for (int i = 0; i < _hunter.Faces.Count; i++)
        {
            var f = _hunter.Faces[i]; int at = 4 + FaceBytes * i;
            // The corners' places in the record (the reader's order backwards; a triangle's first corner twice).
            int[] corner = f.Vertices.Length == 3 ? [2, 1, 0, 0] : [0, 1, 3, 2];
            for (int k = 0; k < 4; k++) faces[at + 3 - k] = (byte)place[f.Vertices[corner[k]]];
            uint C(int k) => (uint)index[f.Colours[corner[k]]];
            // (The top bit: seen from both sides. The lowest three: how much nearer it counts, in steps half as large as an object's.)
            bool both = _hunter.BothSides(f);
            Put32(faces, at + 4, C(2) << 10 | C(1) << 17 | C(0) << 24 | C(3) << 3 | (uint)Math.Clamp(2 * f.Nearer, -4, 3) & 7 | (both ? 1u << 31 : 0));
            var (tile, clut, page, flags) = f.Texture is { } t
                ? (_pictures.First(p => p.From == Picture(t)).Slot, _palettes.IndexOf((t.ClutX, t.ClutY)), Page | t.Page & 0x60, t.Flags & 0x80) : (_plainTile, _plainPalette, Page, 0);
            (int U, int V) Uv(int k) => f.Texture is { } x ? (_tiles[tile].U + (x.Uv[corner[k]].U & 31), _tiles[tile].V + (x.Uv[corner[k]].V & 31)) : (_tiles[tile].U + 8 + 8 * (k & 1), _tiles[tile].V + 8 + 8 * (k >> 1));
            for (int k = 0; k < 4; k++) { int to = at + 8 + new[] { 0, 4, 8, 10 }[k]; faces[to] = (byte)Uv(k).U; faces[to + 1] = (byte)Uv(k).V; }
            Put16(faces, at + 10, _cluts[clut]); faces[at + 14] = (byte)page; faces[at + 15] = (byte)flags;
        }
        byte[] words = new byte[4 * colours.Count];
        for (int i = 0; i < colours.Count; i++) { words[4 * i] = colours[i].R; words[4 * i + 1] = colours[i].G; words[4 * i + 2] = colours[i].B; }
        return (faces, words, colours.Count);
    }

    /// <summary>At most <paramref name="most"/> colours for all of them: the two nearest (by how many corners use them) become one until they fit.</summary>
    private static (Dictionary<(byte, byte, byte), int> Index, List<(byte R, byte G, byte B)> Colours) Fewer(List<(byte R, byte G, byte B)> all, int most)
    {
        var groups = all.GroupBy(c => c).Select(g => (Sum: new Vector3(g.Key.R, g.Key.G, g.Key.B) * g.Count(), Count: g.Count(), Own: new List<(byte, byte, byte)> { g.Key })).ToList();
        while (groups.Count > most)
        {
            (double Cost, int A, int B) best = (double.MaxValue, 0, 0);
            for (int a = 0; a < groups.Count; a++)
                for (int b = a + 1; b < groups.Count; b++)
                {
                    double cost = (groups[a].Sum / groups[a].Count - groups[b].Sum / groups[b].Count).LengthSquared() * ((double)groups[a].Count * groups[b].Count / (groups[a].Count + groups[b].Count));
                    if (cost < best.Cost) best = (cost, a, b);
                }
            groups[best.A] = (groups[best.A].Sum + groups[best.B].Sum, groups[best.A].Count + groups[best.B].Count, [.. groups[best.A].Own, .. groups[best.B].Own]);
            groups.RemoveAt(best.B);
        }
        Dictionary<(byte, byte, byte), int> index = []; List<(byte, byte, byte)> colours = [];
        foreach (var g in groups)
        {
            var m = g.Sum / g.Count; foreach (var c in g.Own) index[c] = colours.Count;
            colours.Add(((byte)Math.Round(m.X), (byte)Math.Round(m.Y), (byte)Math.Round(m.Z)));
        }
        return (index, colours);
    }

    // ---- Poses ----
    /// <summary>A movement's frames in the file's units, set where the game has the player.</summary>
    private Vector3[][] Clip(HunterModel.Clip clip)
    {
        if (_clips.TryGetValue(clip, out var known)) return known;
        var frames = _hunter.Frames(clip);
        // In water the top of his head stays where Spyro's is.
        float down = clip switch
        {
            HunterModel.Clip.WingsFlap or HunterModel.Clip.WingsGlide => _hunter.GlideDown.Sequels,
            HunterModel.Clip.Treading => (float)((TreadingTop - Feet) / Size) - _hunter.Top(frames),
            HunterModel.Clip.Paddling => (float)((PaddlingTop - Feet) / Size) - _hunter.Top(frames),
            HunterModel.Clip.Swimming or HunterModel.Clip.SwimmingFast or HunterModel.Clip.Drifting => (float)((SwimmingTop - Feet) / Size) - _hunter.Top(frames),
            HunterModel.Clip.Climbing => _hunter.Climb.Down,
            _ => 0,
        };
        float ahead = clip == HunterModel.Clip.Climbing ? _hunter.Climb.Ahead : 0;
        return _clips[clip] = [.. frames.Select(f => f.Select(p => new Vector3((float)((p.X + ahead) * Size), (float)(p.Y * Size), (float)((p.Z + down) * Size + Feet))).ToArray())];
    }
    private const int TreadingTop = -190, PaddlingTop = -180, SwimmingTop = -260;

    /// <summary>The poses of an animation's frames, by the parts of a movement they stand for (equal keys: the same pose).</summary>
    private List<(string Key, Vector3[] Pose)> Poses(int id, int[] ticks, int detail, Move? instead = null)
    {
        if ((instead ?? _hunter.Moves.GetValueOrDefault(_move(id))) is not { } move) move = _hunter.Moves[0];
        var (start, end) = _loops(id);
        int count = ticks.Length;
        if (end <= start || end > count) (start, end) = (0, count);
        int[] time = new int[count + 1]; for (int f = 0; f < count; f++) time[f + 1] = time[f] + ticks[f];
        List<(string, Vector3[])> result = [];
        Vector3[] At(HunterModel.Clip clip, double at, bool round)
        {
            var frames = Clip(clip); int n = frames.Length; int a = (int)Math.Floor(at); float share = (float)(at - a);
            int first = round ? (a % n + n) % n : Math.Clamp(a, 0, n - 1), next = round ? (first + 1) % n : Math.Min(first + 1, n - 1);
            return share < 1e-3f || first == next ? frames[first] : [.. frames[first].Select((p, i) => Vector3.Lerp(p, frames[next][i], share))];
        }
        for (int f = 0; f < count; f++)
        {
            if (move.Keys.Length > 0 && f >= move.Keys[0].Frame)
            {
                int k = move.Keys.Length - 1; while (move.Keys[k].Frame > f) k--;
                var from = move.Keys[k]; var to = move.Keys[Math.Min(k + 1, move.Keys.Length - 1)];
                double share = to.Frame > from.Frame ? (double)(f - from.Frame) / (to.Frame - from.Frame) : 0;
                share = Math.Round(share * detail) / detail;
                var a = At(from.Clip, from.At, false); var b = At(to.Clip, to.At, false);
                result.Add(share is 0 or 1 ? ($"{(share == 0 ? from : to).Clip} {(share == 0 ? from : to).At}", share == 0 ? a : b)
                    : ($"{from.Clip} {from.At} {to.Clip} {to.At} {share}", [.. a.Select((p, i) => Vector3.Lerp(p, b[i], (float)share))]));
            }
            else
            {
                int n = Clip(move.Loop).Length; double period = Math.Max(1, time[Math.Min(end, count)] - time[start]);
                double turns = move.Speed == 0 ? 0 : Math.Max(1, Math.Round(period * move.Speed / n));
                double at = turns * n * (time[f] - time[start]) / period; at -= n * Math.Floor(at / n);
                at = Math.Round(at * detail) / detail; if (at >= n) at -= n;
                result.Add(($"{move.Loop} {at}", At(move.Loop, at, true)));
            }
        }
        return result;
    }

    // ---- Coding ----
    private sealed record Coded(byte[] Bases, byte[] Frames, List<uint[]> Words);

    /// <summary>An animation's frames in the games' coding: the base of every vertex, the frames' streams, and each frame's three
    /// words (without its time).</summary>
    private Coded Encode(List<(string Key, Vector3[] Pose)> poses)
    {
        var own = poses.DistinctBy(p => p.Key).ToList(); int n = own.Count;
        byte[] bases = new byte[4 * _order.Length];
        var neck = new (int X, int Y, int Z)[n];
        for (int u = 0; u < n; u++)
        {
            // The waist: the middle of the ring of vertices between hips and back.
            Vector3 m = default; foreach (int v in _hunter.Waist) m += own[u].Pose[v] / _hunter.Waist.Count;
            neck[u] = ((int)MathF.Round(m.X), (int)MathF.Round(m.Y), 2 * (int)MathF.Round(m.Z / 2));
        }
        var parts = new (List<int>[] Codes, List<int>[] Kinds)[2];
        for (int part = 0; part < 2; part++)
        {
            int first = part == 0 ? 0 : _lower, count = part == 0 ? _lower : _order.Length - _lower;
            var at = new (int X, int Y, int Z)[n];
            var codes = new List<int>[n]; var kinds = new List<int>[n]; for (int u = 0; u < n; u++) { codes[u] = []; kinds[u] = []; }
            for (int k = 0; k < count; k++)
            {
                var want = new (int X, int Y, int Z)[n];
                for (int u = 0; u < n; u++)
                {
                    int v = _order[first + k]; var p = own[u].Pose[v < 0 ? ~v : v];
                    want[u] = part == 0 ? (R(p.X), R(p.Y), R(p.Z)) : (R(p.X) - neck[u].X, R(p.Y) - neck[u].Y, R(p.Z) - neck[u].Z);
                }
                var step = want.Select((w, u) => (X: w.X - at[u].X, Y: w.Y - at[u].Y, Z: w.Z - at[u].Z)).ToArray();
                (long Cost, uint Base, (int Kind, int Code, (int, int, int) To)[] Coding) best = (long.MaxValue, 0, []);
                foreach (var (bx, by, bz) in Bases(step))
                {
                    uint word = (uint)Math.Clamp(bx, -1000, 1000) << 21 | ((uint)Math.Clamp(-by, -1000, 1000) & 0x7FF) << 10 | (uint)(Math.Clamp(-bz, -1000, 1000) >> 1) & 0x3FF;
                    long cost = 0; var coding = new (int, int, (int, int, int))[n];
                    for (int u = 0; u < n && cost < best.Cost; u++) { var (kind, code, to, error) = Nearest(word, at[u], want[u]); coding[u] = (kind, code, to); cost += (kind == 0 ? 1 : kind == 1 ? 2 : 4) * 1000 + error + (error > Closer ? 100000L * error : 0); }
                    if (cost < best.Cost) best = (cost, word, coding);
                }
                Put32(bases, 4 * (first + k), best.Base);
                for (int u = 0; u < n; u++) { var c = best.Coding[u]; kinds[u].Add(c.Kind); codes[u].Add(c.Code); at[u] = c.To; }
            }
            parts[part] = (codes, kinds);
        }
        List<byte> stream = []; var words = new uint[n][];
        for (int u = 0; u < n; u++)
        {
            int lo = stream.Count; if (lo > 0xFFFF) throw new InvalidDataException($"{_hunter.Name}'s animation is too long.");
            List<byte>[] wide = [[], []], narrow = [[], []];
            for (int part = 0; part < 2; part++)
            {
                var codes = parts[part].Codes[u]; var kinds = parts[part].Kinds[u];
                for (int k = 0; k < codes.Count; k++)
                {
                    int next = k + 1 < codes.Count && kinds[k + 1] != 0 ? 1 : 0;
                    if (kinds[k] == 0) narrow[part].Add((byte)(codes[k] << 1 | next));
                    else
                    {
                        int d = codes[k] | next; wide[part].Add((byte)d); wide[part].Add((byte)(d >> 8));
                        if (kinds[k] == 2) { wide[part].Add((byte)(d >> 16)); wide[part].Add((byte)(d >> 24)); }
                    }
                }
            }
            int head = wide[0].Count, body = head + wide[1].Count, look = body + narrow[0].Count;
            stream.AddRange(wide[0]); stream.AddRange(wide[1]); stream.AddRange(narrow[0]); stream.AddRange(narrow[1]);
            if ((stream.Count & 1) != 0) stream.Add(0);
            words[u] =
            [
                (uint)lo | (parts[0].Kinds[u][0] != 0 ? 1u << 16 : 0) | (parts[1].Kinds[u][0] != 0 ? 1u << 17 : 0),
                (uint)head | (uint)body << 10 | (uint)look << 20,
                (uint)neck[u].X << 21 | ((uint)-neck[u].Y & 0x7FF) << 10 | (uint)(-neck[u].Z >> 1) & 0x3FF,
                .. Shadow(own[u].Pose),
            ];
        }
        var index = own.Select((p, i) => (p.Key, i)).ToDictionary(p => p.Key, p => p.i);
        return new(bases, [.. stream], [.. poses.Select(p => words[index[p.Key]])]);
        static int R(float v) => (int)MathF.Round(v);
    }
    /// <summary>Bases worth trying for one vertex: the middle, the mean and the median of its steps, and each of the first few.</summary>
    private static IEnumerable<(int X, int Y, int Z)> Bases((int X, int Y, int Z)[] steps)
    {
        int Middle(IEnumerable<int> v) => (v.Min() + v.Max()) / 2;
        int Median(IEnumerable<int> v) { var s = v.Order().ToArray(); return s[s.Length / 2]; }
        yield return (Middle(steps.Select(s => s.X)), Middle(steps.Select(s => s.Y)), Middle(steps.Select(s => s.Z)));
        yield return (Median(steps.Select(s => s.X)), Median(steps.Select(s => s.Y)), Median(steps.Select(s => s.Z)));
        yield return ((int)steps.Average(s => s.X), (int)steps.Average(s => s.Y), (int)steps.Average(s => s.Z));
        for (int i = 0; i < steps.Length; i += Math.Max(1, steps.Length / 6)) yield return steps[i];
    }

    /// <summary>The shortest code that takes a vertex from <paramref name="at"/> to within a hair of <paramref name="want"/>: a step
    /// of the table, a 16-bit step, or its place itself. What it gives is worked out as the game does.</summary>
    private (int Kind, int Code, (int X, int Y, int Z) To, int Error) Nearest(uint word, (int X, int Y, int Z) at, (int X, int Y, int Z) want)
    {
        static int Far((int X, int Y, int Z) a, (int X, int Y, int Z) b) => Math.Max(Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)), Math.Abs(a.Z - b.Z));
        (int Error, int Code, (int, int, int) To) best = (int.MaxValue, 0, default);
        for (int i = 0; i < Steps; i++)
        {
            int t = unchecked((int)(_steps[i] + word));
            var to = (at.X + (t >> 21), at.Y - (t << 11 >> 21), at.Z - (t << 22 >> 21));
            int e = Far(to, want); if (e < best.Error) best = (e, i, to);
        }
        if (best.Error <= Close) return (0, best.Code, best.To, best.Error);
        best.Error = int.MaxValue;
        int b = (int)word; var from = (X: at.X + (b >> 21), Y: at.Y - (b << 11 >> 21), Z: at.Z - (b << 22 >> 21));
        int dx = want.X - from.X, dy = from.Y - want.Y, dz = from.Z - want.Z;
        if (Math.Abs(dx) < 70 && Math.Abs(dy) < 70 && Math.Abs(dz) < 70)
            // The three steps share bits: each one's lowest two are the next one's highest.
            for (int z = -16; z < 16; z += 2)
            {
                if (Math.Abs(4 * z - dz) > 8) continue;
                for (int y = dy - 3; y <= dy + 3; y++)
                {
                    if (y is < -64 or > 63 || (y & 3) != (z >> 3 & 3)) continue;
                    for (int x = dx - 3; x <= dx + 3; x++)
                    {
                        if (x is < -64 or > 63 || (x & 3) != (y >> 5 & 3)) continue;
                        int d = (x & 127) << 9 | (y & 127) << 4 | (z & 31) << 1;
                        var to = (from.X + x, from.Y - y, from.Z - 4 * z);
                        int e = Far(to, want); if (e < best.Error) best = (e, d, to);
                    }
                }
            }
        if (best.Error <= Closer) return (1, best.Code, best.To, best.Error);
        {
            int z = Math.Clamp(want.Z | 1, -1023, 1023), y = Math.Clamp(want.Y & ~1, -1024, 1022), x = Math.Clamp(want.X, -1024, 1023);
            // The place across keeps its lowest bit with the sign of the side.
            x = x & ~1 | (y < 0 ? 1 : 0);
            int d = (z & 0x7FF) << 1 | (y >> 1 & 15) << 12, e = x << 5 | y >> 5 & 63;
            return (2, d & 0xFFFF | (e & 0xFFFF) << 16, (x, y, z), Far((x, y, z), want));
        }
    }
    private const int Steps = 125, Close = 4, Closer = 5;

    /// <summary>How far he reaches in eight directions round him, front first (a quarter of the file's units): the shape of the shadow below him.</summary>
    private uint[] Shadow(Vector3[] pose)
    {
        byte[] far = new byte[8];
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4, most = 150;
            for (int v = 0; v < pose.Length; v++)
            {
                if (!_hunter.OfShadow(v)) continue;
                var p = pose[v];
                double along = p.X * Math.Cos(a) + p.Y * Math.Sin(a), across = Math.Abs(-p.X * Math.Sin(a) + p.Y * Math.Cos(a));
                if (across <= along * 0.45) most = Math.Max(most, along);
            }
            far[i] = (byte)Math.Min(255, most / 4.3);
        }
        return [U32(far, 0), U32(far, 4)];
    }

    // ---- Writing ----
    private static int[] Ticks(byte[] source, int header) => [.. Enumerable.Range(0, source[header]).Select(f => (int)(U32(source, header + HeaderBytes + FrameBytes * f) >> 18 & 15) + 1)];

    /// <summary>A header and its frames' records over the release's (their number and times kept).</summary>
    private void Head(byte[] to, int at, Coded coded, int bases, int stream)
    {
        to[at + 1] = (byte)_colourCount; to[at + 2] = (byte)_lower; to[at + 3] = (byte)_order.Length;
        Put32(to, at + 4, (uint)bases); Put32(to, at + 8, 0); Put32(to, at + 0xC, (uint)_faces.Length); Put32(to, at + 0x10, (uint)stream);
        for (int f = 0; f < to[at]; f++)
        {
            int r = at + HeaderBytes + FrameBytes * f; var w = coded.Words[f];
            Put32(to, r, U32(to, r) & 0xFFFC0000 | w[0]);
            for (int k = 1; k < 5; k++) Put32(to, r + 4 * k, w[k]);
        }
    }

    private static readonly int[] Details = [8, 4, 2, 1];

    private byte[] Write()
    {
        var ids = Enumerable.Range(0, Ids).Where(i => I32(_source, Headers + 4 * i) >= 0).ToList();
        foreach (int detail in Details)
        {
            byte[] to = (byte[])_source.Clone();
            int at = _data + _faces.Length + _colours.Length;
            Array.Clear(to, _data, to.Length - _data);
            _faces.CopyTo(to, _data); _colours.CopyTo(to, _data + _faces.Length);
            bool fits = true;
            foreach (int id in ids)
            {
                int header = I32(_source, Headers + 4 * id);
                var coded = Encode(Poses(id, Ticks(_source, header), detail));
                int end = at + coded.Bases.Length + coded.Frames.Length;
                if (end > to.Length) { fits = false; break; }
                coded.Bases.CopyTo(to, at); coded.Frames.CopyTo(to, at + coded.Bases.Length);
                Head(to, header, coded, at - _data, at + coded.Bases.Length - _data);
                at = end + 3 & ~3;
            }
            if (fits && at + _hunter.Spare <= to.Length) { Detail = detail; Used = at; return to; }
        }
        throw new InvalidDataException($"{_hunter.Name} does not fit in the place of Spyro.");
    }
    /// <summary>How he listens: standing (animation 0) goes over into <see cref="HunterModel.Clip.Sitting"/> in this many steps.</summary>
    public const int Listening = 4;
    /// <summary>Where animation 0's header lies in memory, the file at <paramref name="package"/>.</summary>
    public uint Standing(uint package) => package + U32(_source, Headers);
    /// <summary>Animation 0 again for while somebody talks to him, once for every step of his sitting down, after him in the file.
    /// The bow's program puts them in the table in turn (<see cref="HunterBow"/>), so they hold addresses, as the game's own do
    /// once it has loaded them.</summary>
    /// <param name="package">Where the file lies in memory.</param>
    /// <returns>The headers' addresses, the last one sitting.</returns>
    public IReadOnlyList<uint> SitDown(uint package)
    {
        int source = I32(_source, Headers);
        var ticks = Ticks(_source, source); var stand = Poses(0, ticks, Detail)[0].Pose;
        List<uint> headers = [];
        for (int step = 1; step <= Listening; step++)
        {
            float share = step / (float)Listening; share = share * share * (3 - 2 * share);
            var poses = Poses(0, ticks, Detail, new(HunterModel.Clip.Sitting, step == Listening ? 0.13 : 0));
            if (step < Listening) poses = [.. poses.Select(p => (p.Key, stand.Select((v, i) => Vector3.Lerp(v, p.Pose[i], share)).ToArray()))];
            headers.Add(Put(package, source, _source[source], Encode(poses), "how he listens"));
        }
        return headers;
    }

    /// <summary>What shows his blow (<see cref="HunterModel.Clip.Strike"/>) while he charges, for the bow's program: the numbers of the charge and of the shot, whose
    /// places in the table it borrows, their own headers, the blow's and his legs' in it (none: they run on), and in which animations he charges and a blow may go on.</summary>
    public sealed record Blow(int Charge, int Shot, uint ChargeHeader, uint ShotHeader, uint Strike, IReadOnlyList<uint> Legs, IReadOnlyList<int> Charging, IReadOnlyList<int> GoesOn);
    private const int ChargeMove = 12, ShotMove = 7;
    private static readonly int[] ChargeMoves = [ChargeMove, 21, 25, 61], GroundMoves = [0, 1, 2, 3, 4, 5, 6, 22];

    /// <summary>His blow, after him in the file, which lies at <paramref name="package"/> in memory.</summary>
    public Blow Strikes(uint package)
    {
        var ids = Enumerable.Range(0, Ids).ToList();
        int charge = ids.First(i => _move(i) == ChargeMove), shot = ids.First(i => _move(i) == ShotMove);
        uint Own(int id) => I32(_source, Headers + 4 * id) is >= 0 and var at ? package + (uint)at : throw new InvalidDataException($"The player's animation {id} is not in his file.");
        uint strike = Also(package, charge, HunterModel.StrikeFrames, new(HunterModel.Clip.Strike, 0, [.. Enumerable.Range(0, HunterModel.StrikeFrames).Select(f => new Key(f, HunterModel.Clip.Strike, f))]));
        int legs = _hunter.Frames(HunterModel.Clip.StrikeLegs).Count;
        return new(charge, shot, Own(charge), Own(shot), strike, [.. Enumerable.Range(0, legs).Select(l => Also(package, charge, 0, new(HunterModel.Clip.StrikeLegs, 0, new Key(0, HunterModel.Clip.StrikeLegs, l))))],
            [.. ids.Where(i => ChargeMoves.Contains(_move(i)))], [.. ids.Where(i => ChargeMoves.Contains(_move(i)) || GroundMoves.Contains(_move(i)))]);
    }

    /// <summary>One more header like animation <paramref name="id"/>'s, with its first <paramref name="frames"/> frames (0: all), showing <paramref name="move"/>.</summary>
    private uint Also(uint package, int id, int frames, Move move)
    {
        int source = I32(_source, Headers + 4 * id), count = frames > 0 ? frames : _source[source];
        if (count > _source[source]) throw new InvalidDataException($"The player's animation {id} is shorter than the game's.");
        return Put(package, source, count, Encode(Poses(id, Ticks(_source, source)[..count], Detail, move)), "his blow");
    }
    private uint Put(uint package, int source, int count, Coded coded, string what)
    {
        int length = HeaderBytes + FrameBytes * count, header = Free, bases = header + length + 3 & ~3, stream = bases + coded.Bases.Length, end = stream + coded.Frames.Length;
        if (end > Package.Length) throw new InvalidDataException($"{_hunter.Name}'s file has no room left for {what}.");
        _source.AsSpan(source, length).CopyTo(Package.AsSpan(header)); Package[header] = (byte)count;
        Head(Package, header, coded, bases - _data, stream - _data);
        for (int k = 4; k <= 0x10; k += 4) Put32(Package, header + k, U32(Package, header + k) + package + (uint)_data);
        coded.Bases.CopyTo(Package, bases); coded.Frames.CopyTo(Package, stream);
        Used = end;
        return package + (uint)header;
    }

    /// <summary>Bytes of the file in use.</summary>
    public int Used { get; private set; }

    /// <summary>Something of the editor's own after him, in the part of the file he leaves free (from a word's start).</summary>
    public int Free => (Used + 3) & ~3;
    public void Add(int at, ReadOnlySpan<byte> bytes)
    {
        if (at < Free || at + bytes.Length > Package.Length) throw new InvalidDataException($"{_hunter.Name}'s file has no room left for {bytes.Length:N0} bytes more.");
        bytes.CopyTo(Package.AsSpan(at));
        Used = at + bytes.Length;
    }

    /// <summary>A level's own piece (its header and data, as the release has it) with Hunter's movement for it: the same length.</summary>
    public byte[] Piece(int id, ReadOnlySpan<byte> release)
    {
        byte[] to = release.ToArray();
        int after = HeaderBytes + FrameBytes * to[0];
        if (to.Length < after) throw new InvalidDataException($"The player's piece {id} is not laid out as the game's.");
        int[] ticks = Ticks(to, 0); int least = 0;
        foreach (int detail in Details.Append(0))
        {
            // (With no room at all for a movement: its first pose.)
            var poses = Poses(id, ticks, Math.Max(1, detail));
            if (detail == 0) poses = [.. poses.Select(_ => poses[0])];
            var coded = Encode(poses);
            if (after + (least = coded.Bases.Length + coded.Frames.Length) > to.Length) continue;
            Array.Clear(to, after, to.Length - after);
            coded.Bases.CopyTo(to, after); coded.Frames.CopyTo(to, after + coded.Bases.Length);
            Head(to, 0, coded, 0, coded.Bases.Length);
            return to;
        }
        throw new InvalidDataException($"{_hunter.Name} does not fit in the place of the player's piece {id} ({release.Length - after:N0} bytes, {least:N0} needed).");
    }

    /// <summary>The pieces at the start of <paramref name="block"/> ([id][length][header and data]..., -1), each with Hunter's movement.</summary>
    public int Pieces(Span<byte> block, string where)
    {
        int at = 0, written = 0;
        while (true)
        {
            if (at + 4 > block.Length) throw new InvalidDataException($"The player's pieces in {where} have no end.");
            int id = BinaryPrimitives.ReadInt32LittleEndian(block[at..]);
            if (id == -1) return written;
            int length = at + 8 <= block.Length ? BinaryPrimitives.ReadInt32LittleEndian(block[(at + 4)..]) : 0;
            if (id is < 0 or >= Ids || length < HeaderBytes || at + 8 + length > block.Length) throw new InvalidDataException($"The player's piece {id} in {where} is not laid out as the game's.");
            Piece(id, block.Slice(at + 8, length)).CopyTo(block[(at + 8)..]);
            at += 8 + length; written++;
        }
    }
}
