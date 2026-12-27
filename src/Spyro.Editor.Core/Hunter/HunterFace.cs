using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter's face for the games' life counters, made from his own model on the player's Year of the Dragon disc: a small
/// picture for Spyro 2 and Year of the Dragon (<see cref="Read"/>).</summary>
public static class HunterFace
{
    /// <summary>His head's vertices: all that turn with it, and the edge of the neck.</summary>
    private static bool OfHead(int v) => v is >= 36 and <= 53 or >= 75 and <= 118 && v < HunterModel.BodyVertices;

    /// <summary>The corners of his two eyes' faces, and his eyelids: the fur's light brown, and the dark edge of the lashes.</summary>
    private static readonly int[] Eyes = [76, 81, 83, 107, 108, 109];
    internal static bool OfEyes(int vertex) => Array.IndexOf(Eyes, vertex) >= 0;
    private const int Lid = 26 | 17 << 5 | 8 << 10, LidEdge = 9 | 4 << 5 | 2 << 10;

    /// <summary>The faces of his head.</summary>
    internal static IReadOnlyList<YotdFace> Faces(HunterModel hunter) => [.. hunter.Faces.Where(f => f.Vertices.All(OfHead))];

    /// <summary>Where he is seen from: degrees round from his right side towards his front, degrees from above, and how far his
    /// head leans back.</summary>
    internal readonly record struct View(double Turn, double Above, double Back = 0);

    // ---- The counters of Spyro 2 and Year of the Dragon ----
    /// <summary>The counter's head, and the pieces over its eyes (open, a little shut, half shut, shut); both games
    /// have Spyro's in these sizes, the pieces 22 texels in and 10 down.</summary>
    public const int Width = 48, Height = 30, EyeWidth = 24, EyeHeight = 12;
    /// <summary>How far the eyes are shut on the four pieces.</summary>
    private static readonly double[] Shut = [0, 0.2, 0.55, 1];
    private const int EyeX = 22;
    /// <summary>He looks to the right as Spyro does, turned a good way towards the player: both his eyes show.</summary>
    private static readonly View CounterView = new(58, 8);
    /// <summary>A pixel's width to its height on the screen (512 x 240 pixels on a 4:3 picture).</summary>
    private const double Squash = 0.625;

    /// <summary>The counter's pictures: a colour number a pixel (0: nothing), and the sixteen colours all of them share.</summary>
    public sealed record Counter(byte[] Head, IReadOnlyList<byte[]> Eyes, ushort[] Colours);

    /// <summary>Where a level's picture memory holds the counter's pictures, in halfwords and rows: the head, the four pieces (each
    /// with the row it starts at on the head) and the rows of sixteen colours they are drawn with.</summary>
    public sealed record Places((int X, int Y) Head, IReadOnlyList<(int X, int Y, int Row)> Eyes, IReadOnlyList<(int X, int Y)> Colours);
    /// <summary>Spyro 2's levels all have them at the same places (the executable's table 0x8006351C, elements 0x1F to 0x23).</summary>
    public static readonly Places InSpyro2 = new((52, 354), [(40, 352, 10), (46, 352, 10), (40, 364, 11), (46, 364, 10)], [(32, 298), (48, 298), (48, 299)]);
    /// <summary>Year of the Dragon's have them somewhere else in every level: here is where they lie in the one they are known by
    /// (<see cref="KnownLevel"/>'s data entry).</summary>
    public static readonly Places InYearOfTheDragon = new((0, 23), [(18, 346, 10), (24, 346, 10), (30, 346, 10), (12, 23, 10)], [(16, 128)]);
    public const int KnownLevel = 107;
    private const int Side = 512, Cell = 4;

    /// <summary>Spyro's own pictures as the user's disc has them, to know them by in a level that is written.</summary>
    public sealed record Spyros(byte[] Head, IReadOnlyList<byte[]> Eyes, IReadOnlyList<byte[]> Colours)
    {
        public static Spyros Read(ReadOnlySpan<byte> vram, Places at)
        {
            byte[] head = Cut(vram, at.Head.X, at.Head.Y, Width / Cell, Height);
            List<byte[]> eyes = [], colours = [];
            foreach (var (x, y, _) in at.Eyes) eyes.Add(Cut(vram, x, y, EyeWidth / Cell, EyeHeight));
            foreach (var (x, y) in at.Colours) colours.Add(Cut(vram, x, y, 16, 1));
            if (eyes.Append(head).Concat(colours).Any(p => p.All(b => b == 0))) throw new InvalidDataException("The disc's levels do not hold the life counter's pictures where the USA game has them.");
            return new(head, eyes, colours);
        }
    }

    private static byte[] Cut(ReadOnlySpan<byte> vram, int x, int y, int w, int h)
    {
        byte[] cut = new byte[2 * w * h];
        for (int row = 0; row < h; row++) vram.Slice(2 * ((y + row) * Side + x), 2 * w).CopyTo(cut.AsSpan(2 * w * row));
        return cut;
    }

    /// <summary>His face over Spyro's in a level's picture memory. A cell that Spyro's pictures leave blank and something else in the
    /// level has taken stays as it is. False: the level does not hold Spyro's counter (nothing changed).</summary>
    public static bool Put(Span<byte> vram, Spyros spyro, Counter hunter)
    {
        if (vram.Length < 2 * Side * Side) throw new InvalidDataException("The level's picture memory is too short to hold the life counter.");
        if (Find(vram, spyro.Head, Width / Cell, Height) is not { } head) return false;
        List<(int X, int Y)> pieces = [];
        foreach (byte[] eye in spyro.Eyes)
        {
            if (Find(vram, eye, EyeWidth / Cell, EyeHeight) is not { } at) return false;
            pieces.Add(at);
        }
        List<(int X, int Y)> rows = [];
        foreach (byte[] row in spyro.Colours)
        {
            int before = rows.Count;
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x += 16)
                    if (vram.Slice(2 * (y * Side + x), 32).SequenceEqual(row)) rows.Add((x, y));
            if (rows.Count == before) return false;
        }
        Paste(vram, head, spyro.Head, Width / Cell, Height, hunter.Head);
        for (int k = 0; k < pieces.Count; k++)
            Paste(vram, pieces[k], spyro.Eyes[k], EyeWidth / Cell, EyeHeight, hunter.Eyes[k]);
        foreach (var (x, y) in rows)
            for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(vram[(2 * (y * Side + x + i))..], hunter.Colours[i]);
        return true;
    }

    /// <summary>Where <paramref name="cut"/> lies in the memory: every cell it fills the same, whatever is in the cells it leaves blank.</summary>
    private static (int X, int Y)? Find(ReadOnlySpan<byte> vram, byte[] cut, int w, int h)
    {
        int anchor = Enumerable.Range(0, h).MaxBy(row => Enumerable.Range(0, w).Count(x => Word(cut, row * w + x) != 0));
        int first = Enumerable.Range(0, w).First(x => Word(cut, anchor * w + x) != 0), last = Enumerable.Range(0, w).Last(x => Word(cut, anchor * w + x) != 0);
        var key = cut.AsSpan(2 * (anchor * w + first), 2 * (last - first + 1));
        for (int from = 0; ;)
        {
            int next = vram[from..].IndexOf(key);
            if (next < 0) return null;
            int at = from + next;
            from = at + 1;
            if ((at & 1) != 0) continue;
            int x = at / 2 % Side - first, y = at / 2 / Side - anchor;
            if (x < 0 || y < 0 || x + w > Side || y + h > Side) continue;
            bool same = true;
            for (int i = 0; same && i < w * h; i++) same = Word(cut, i) is var own && (own == 0 || own == Word(vram, (y + i / w) * Side + x + i % w));
            if (same) return (x, y);
        }
    }

    private static void Paste(Span<byte> vram, (int X, int Y) at, byte[] was, int w, int h, byte[] numbers)
    {
        for (int i = 0; i < w * h; i++)
        {
            int place = (at.Y + i / w) * Side + at.X + i % w, t = i / w * w * Cell + i % w * Cell;
            if (Word(was, i) == 0 && Word(vram, place) != 0) continue;
            BinaryPrimitives.WriteUInt16LittleEndian(vram[(2 * place)..], (ushort)(numbers[t] | numbers[t + 1] << 4 | numbers[t + 2] << 8 | numbers[t + 3] << 12));
        }
    }

    private static ushort Word(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt16LittleEndian(bytes[(2 * at)..]);

    /// <summary>His pictures for the life counter of the game that has the pieces where <paramref name="places"/> says.</summary>
    public static Counter Read(HunterModel hunter, Places places)
    {
        var heads = Shut.Select(shut => Draw(hunter, CounterView, Width, Height, Squash, shut, low: 0.7)).ToArray();
        int[] colours = Sixteen([.. heads.SelectMany(p => p.Pixels).Where(c => c >= 0)]);
        byte Number(int c) => c < 0 ? (byte)0 : (byte)(1 + Enumerable.Range(0, colours.Length).MinBy(k => Apart(colours[k], c)));
        return new([.. heads[0].Pixels.Select(Number)],
            [.. heads.Select((p, k) => (byte[])[.. from y in Enumerable.Range(places.Eyes[k].Row, EyeHeight) from x in Enumerable.Range(EyeX, EyeWidth) select Number(p[x, y])])],
            [0, .. colours.Select(c => (ushort)(c == 0 ? 1 | 1 << 5 | 1 << 10 : c)), .. new ushort[15 - colours.Length]]);
    }

    private static int Apart(int a, int b)
    {
        int r = (a & 31) - (b & 31), g = (a >> 5 & 31) - (b >> 5 & 31), l = (a >> 10 & 31) - (b >> 10 & 31);
        return 3 * r * r + 4 * g * g + 2 * l * l;
    }

    /// <summary>The fifteen colours that serve these pixels best: first the ones farthest apart (the white of his eyes, his nose, his
    /// ears), then each moved to the middle of the pixels nearest to it.</summary>
    private static int[] Sixteen(int[] pixels)
    {
        var counts = pixels.GroupBy(c => c).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => (Colour: g.Key, Count: g.Count())).ToArray();
        List<int> found = [counts[0].Colour];
        while (found.Count < 15 && found.Count < counts.Length)
            found.Add(counts.MaxBy(c => found.Min(f => Apart(f, c.Colour)) * Math.Min(c.Count, 6)).Colour);
        for (int round = 0; round < 12; round++)
            for (int k = 0; k < found.Count; k++)
            {
                int me = k;
                var mine = counts.Where(c => Enumerable.Range(0, found.Count).MinBy(j => Apart(found[j], c.Colour)) == me).ToArray();
                int all = mine.Sum(c => c.Count);
                if (all > 0) found[k] = Mean(0) | Mean(5) << 5 | Mean(10) << 10;
                int Mean(int shift) => (2 * mine.Sum(c => (c.Colour >> shift & 31) * c.Count) + all) / (2 * all);
            }
        return [.. found.Distinct()];
    }

    /// <summary>His head seen from one side, as large as it goes into the picture (<paramref name="squash"/>: how wide a pixel is to its
    /// height on the screen).</summary>
    /// <param name="shut">How far his eyes are shut: 0 open, 1 closed.</param>
    /// <param name="low">Where the rows left over go: 0 all below him, 1 all above.</param>
    internal static HudPicture Draw(HunterModel hunter, View view, int width, int height, double squash, double shut = 0, double low = 0, int finer = 12)
    {
        var points = hunter.Frames(HunterModel.Clip.Standing)[0];
        var faces = Faces(hunter);
        double turn = view.Turn * Math.PI / 180, above = view.Above * Math.PI / 180, back = view.Back * Math.PI / 180;
        Vector3 eye = new((float)(Math.Sin(turn) * Math.Cos(above)), (float)(Math.Cos(turn) * Math.Cos(above)), (float)-Math.Sin(above));
        Vector3 right = Vector3.Normalize(Vector3.Cross(-eye, -Vector3.UnitZ)), up = Vector3.Cross(right, -eye);
        var seen = new Dictionary<int, Vector3>();
        foreach (int v in faces.SelectMany(f => f.Vertices).Distinct())
        {
            float x = Vector3.Dot(points[v], right), y = -Vector3.Dot(points[v], up);
            seen[v] = new((float)(x * Math.Cos(back) + y * Math.Sin(back)), (float)(y * Math.Cos(back) - x * Math.Sin(back)), Vector3.Dot(points[v], eye));
        }
        float left = seen.Values.Min(p => p.X), top = seen.Values.Min(p => p.Y);
        double scale = Math.Min(width * squash / (seen.Values.Max(p => p.X) - left), height / (seen.Values.Max(p => p.Y) - top)) * finer;
        int w = width * finer, h = height * finer;
        double middle = (w - (seen.Values.Max(p => p.X) - left) * scale / squash) / 2;
        double down = (h - (seen.Values.Max(p => p.Y) - top) * scale) * low;
        foreach (int v in seen.Keys.ToArray()) seen[v] = new((float)((seen[v].X - left) * scale / squash + middle), (float)((seen[v].Y - top) * scale + down), seen[v].Z);

        int[] pixels = [.. Enumerable.Repeat(-1, w * h)];
        float[] near = [.. Enumerable.Repeat(float.MinValue, w * h)];
        foreach (var face in faces)
            for (int k = 2; k < face.Vertices.Length; k++) Triangle(face, 0, k - 1, k);
        return new HudPicture(w, h, pixels).Shrunk(width, height);

        void Triangle(YotdFace face, int a, int b, int c)
        {
            Vector3 p = seen[face.Vertices[a]], q = seen[face.Vertices[b]], r = seen[face.Vertices[c]];
            float area = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y);
            if (area == 0) return;
            bool eyes = face.Vertices.All(OfEyes);
            for (int y = Math.Max(0, (int)Math.Min(p.Y, Math.Min(q.Y, r.Y))); y < h && y <= Math.Max(p.Y, Math.Max(q.Y, r.Y)); y++)
                for (int x = Math.Max(0, (int)Math.Min(p.X, Math.Min(q.X, r.X))); x < w && x <= Math.Max(p.X, Math.Max(q.X, r.X)); x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float u = ((q.X - fx) * (r.Y - fy) - (r.X - fx) * (q.Y - fy)) / area, v = ((r.X - fx) * (p.Y - fy) - (p.X - fx) * (r.Y - fy)) / area, t = 1 - u - v;
                    if (u < 0 || v < 0 || t < 0) continue;
                    float depth = u * p.Z + v * q.Z + t * r.Z;
                    if (depth <= near[y * w + x]) continue;
                    float Mix(float i, float j, float l) => u * i + v * j + t * l;
                    int red = (int)Mix(face.Colours[a].R, face.Colours[b].R, face.Colours[c].R), green = (int)Mix(face.Colours[a].G, face.Colours[b].G, face.Colours[c].G),
                        blue = (int)Mix(face.Colours[a].B, face.Colours[b].B, face.Colours[c].B);
                    if (face.Texture is { } texture)
                    {
                        int texel = Spyro2ModelPictures.Texel(hunter.Vram, texture, (int)(Mix(texture.Uv[a].U, texture.Uv[b].U, texture.Uv[c].U) + 0.5f), (int)(Mix(texture.Uv[a].V, texture.Uv[b].V, texture.Uv[c].V) + 0.5f));
                        if (texel == 0) continue;
                        // The lid comes down over the white and the pupil (their picture lies on its side: its last column is under the brow).
                        if (eyes && (texel & 31) < (texel >> 10 & 31) + 6)
                        {
                            double up = (Mix(texture.Uv[a].U, texture.Uv[b].U, texture.Uv[c].U) - texture.Uv.Min(t => t.U)) / 31.0;
                            if (shut > 0 && up > 1 - shut) texel = up > 1 - shut + 0.16 ? Lid : LidEdge;
                        }
                        red = Math.Min(31, (texel & 31) * red / 128); green = Math.Min(31, (texel >> 5 & 31) * green / 128); blue = Math.Min(31, (texel >> 10 & 31) * blue / 128);
                    }
                    else (red, green, blue) = (red >> 3, green >> 3, blue >> 3);
                    near[y * w + x] = depth;
                    pixels[y * w + x] = red | green << 5 | blue << 10;
                }
        }
    }
}

/// <summary>His face for the life counter of one game (<see cref="HunterFace"/>), over the pictures of Spyro's the user's disc has.</summary>
public sealed class HunterCounter(HunterModel hunter, ReadOnlySpan<byte> untouched, HunterFace.Places places)
{
    private readonly HunterFace.Counter _face = HunterFace.Read(hunter, places);
    private readonly HunterFace.Spyros _spyro = HunterFace.Spyros.Read(untouched, places);

    /// <summary>False: this level does not hold Spyro's counter.</summary>
    public bool Put(Span<byte> vram) => HunterFace.Put(vram, _spyro, _face);
}
