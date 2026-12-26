using System.Buffers.Binary;

namespace Spyro.Editor.Core.Objectives;

/// <summary>A sheet of small 16-colour pictures for the PlayStation's texture memory: <see cref="Pages"/> pages side by side,
/// each <see cref="PageWidth"/> pixels wide and <see cref="Height"/> high, with the pictures' colour rows among them.</summary>
public sealed class HudPictureSheet
{
    public const int Pages = 8, PageWidth = 256, Height = 32, WordsPerRow = Pages * PageWidth / 4, Bytes = WordsPerRow * Height * 2;
    /// <summary>The words of a colour row; its first colour is the see-through one.</summary>
    public const int PaletteWords = 16;
    private readonly byte[] _bytes = new byte[Bytes];
    private readonly bool[] _used = new bool[WordsPerRow * Height];

    public byte[] ToArray() => [.. _bytes];

    /// <summary>Puts pictures that share a colour row (at word <paramref name="paletteX"/>, <paramref name="paletteY"/>) at
    /// their places (page, column, row in the page).</summary>
    public void Put(int paletteX, int paletteY, params (HudPicture Picture, int Page, int U, int Row)[] pictures) => Put(false, paletteX, paletteY, pictures);

    /// <summary>Lights (<paramref name="light"/>) are added to what is behind them: the console does that only for colours
    /// with their top bit set.</summary>
    public void Put(bool light, int paletteX, int paletteY, params (HudPicture Picture, int Page, int U, int Row)[] pictures)
    {
        int[] colours = Palette([.. pictures.SelectMany(p => p.Picture.Pixels).Where(c => c >= 0)], PaletteWords - 1);
        for (int i = 0; i < PaletteWords; i++)
        {
            // The first colour is never drawn: nothing need be there, so another picture's empty corner may lie over it.
            if (i > 0 && i <= colours.Length) Claim(paletteX + i, paletteY);
            else if (i > 0 || _used[paletteY * WordsPerRow + paletteX]) continue;
            // A word of 0 is see-through to the console: black is written with its top bit, which a solid picture ignores.
            Write(paletteX + i, paletteY, i == 0 ? 0 : light || colours[i - 1] == 0 ? colours[i - 1] | 0x8000 : colours[i - 1]);
        }
        foreach (var (picture, page, left, top) in pictures)
        {
            if (page < 0 || page >= Pages || left < 0 || top < 0 || left + picture.Width > PageWidth || top + picture.Height > Height)
                throw new InvalidDataException("A picture does not lie on the sheet.");
            for (int y = 0; y < picture.Height; y++)
                for (int x = 0; x < picture.Width; x++)
                {
                    int colour = picture[x, y];
                    if (colour < 0) continue;
                    int at = page * PageWidth + left + x, word = at / 4;
                    Claim(word, top + y, shared: true);
                    int b = (top + y) * WordsPerRow * 2 + at / 2;
                    _bytes[b] |= (byte)(1 + Nearest(colours, colour) << 4 * (at & 1));
                }
        }
    }

    private readonly HashSet<int> _palettes = [];
    private void Claim(int x, int y, bool shared = false)
    {
        int at = y * WordsPerRow + x;
        if (_palettes.Contains(at) || !shared && _used[at]) throw new InvalidDataException("Two parts of the picture sheet overlap.");
        _used[at] = true;
        if (!shared) _palettes.Add(at);
    }

    private void Write(int x, int y, int value) => BinaryPrimitives.WriteUInt16LittleEndian(_bytes.AsSpan((y * WordsPerRow + x) * 2), (ushort)value);

    // ---- Colours ----

    private static (int R, int G, int B) Parts(int c) => (c & 31, c >> 5 & 31, c >> 10 & 31);
    // The eye tells greens apart best and blues least.
    private static int Distance((int R, int G, int B) a, (int R, int G, int B) b) =>
        3 * (a.R - b.R) * (a.R - b.R) + 6 * (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B);
    private static int Nearest(int[] colours, int colour)
    {
        var c = Parts(colour);
        int best = 0;
        for (int i = 1; i < colours.Length; i++)
            if (Distance(Parts(colours[i]), c) < Distance(Parts(colours[best]), c)) best = i;
        return best;
    }

    /// <summary>At most <paramref name="most"/> colours that stand for the given ones: the most spread group is split until
    /// there are enough, then every colour goes to its nearest group and the groups settle on their middles. Whole numbers
    /// only, so the same pictures always give the same colours.</summary>
    internal static int[] Palette(IReadOnlyList<int> pixels, int most)
    {
        var counts = pixels.GroupBy(c => c).Select(g => (Colour: g.Key, Count: g.Count())).OrderBy(c => c.Colour).ToList();
        if (counts.Count <= most) return [.. counts.Select(c => c.Colour)];
        List<List<(int Colour, int Count)>> groups = [counts];
        static int Middle(List<(int Colour, int Count)> group)
        {
            int n = group.Sum(c => c.Count);
            int Of(Func<(int R, int G, int B), int> part) => (2 * group.Sum(c => c.Count * part(Parts(c.Colour))) + n) / (2 * n);
            return Of(p => p.R) | Of(p => p.G) << 5 | Of(p => p.B) << 10;
        }
        static long Spread(List<(int Colour, int Count)> group)
        {
            var m = Parts(Middle(group));
            return group.Sum(c => (long)c.Count * Distance(Parts(c.Colour), m));
        }
        while (groups.Count < most)
        {
            var widest = groups.Where(g => g.Count > 1).OrderByDescending(Spread).First();
            long Along(Func<(int R, int G, int B), int> part) { int m = part(Parts(Middle(widest))); return widest.Sum(c => (long)c.Count * (part(Parts(c.Colour)) - m) * (part(Parts(c.Colour)) - m)); }
            long r = 3 * Along(p => p.R), g = 6 * Along(p => p.G), b = Along(p => p.B);
            Func<int, int> key = g >= r && g >= b ? c => Parts(c).G : r >= b ? c => Parts(c).R : c => Parts(c).B;
            var sorted = widest.OrderBy(c => key(c.Colour)).ThenBy(c => c.Colour).ToList();
            // The split that leaves the least spread in the two halves.
            int cut = Enumerable.Range(1, sorted.Count - 1).OrderBy(k => Spread(sorted[..k]) + Spread(sorted[k..])).ThenBy(k => k).First();
            groups.Remove(widest);
            groups.Add(sorted[..cut]); groups.Add(sorted[cut..]);
        }
        int[] colours = [.. groups.Select(Middle)];
        for (int pass = 0; pass < 8; pass++)
        {
            var next = colours.Select((c, i) => (c, Own: counts.Where(p => Nearest(colours, p.Colour) == i).ToList()))
                .Select(g => g.Own.Count == 0 ? g.c : Middle(g.Own)).ToArray();
            if (next.SequenceEqual(colours)) break;
            colours = next;
        }
        return colours;
    }
}
