using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2 model palettes as the game draws with them: a stack of <see cref="Rows"/> rows, the palette and then
/// the same colours faded step by step towards the level's fog colour; the game draws a far-away object by adding whole
/// rows to its CLUT word (up to seven), so every palette placed for a model needs its whole stack, and a stack must not
/// run past the bottom of texture memory (the game's addition overflows there and stops it).
/// <para>The fade of a level is read from its own model palettes: for each row k, on each colour channel, the line
/// row k = a × row 0 + b (least squares over every colour of every stack the level's models read), so a palette brought
/// from Spyro the Dragon (whose own dimmer rows fade towards black, for its own game) fades the way the level's own
/// things do. A level with no textured models fades straight to black.</para></summary>
public sealed class Spyro2PaletteStacks
{
    public const int Rows = 8;
    private readonly (double A, double B)[,] _fit = new (double, double)[Rows, 3];

    private Spyro2PaletteStacks() { for (int k = 0; k < Rows; k++) for (int c = 0; c < 3; c++) _fit[k, c] = (1 - k / (double)Rows, 0); }

    /// <summary>The fade of the level whose texture memory (its half, 512 x 512 halfwords) is <paramref name="vram"/> and
    /// whose models are <paramref name="models"/>.</summary>
    public static Spyro2PaletteStacks Read(byte[] vram, IEnumerable<byte[]> models)
    {
        var result = new Spyro2PaletteStacks();
        HashSet<(int, int)> seen = [];
        var samples = new List<(int K, int C, double From, double To)>();
        ushort Half(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * Spyro2TextureSpace.Side + x) * 2));
        foreach (var m in models)
        {
            List<Spyro2TextureField> fields;
            try { fields = Spyro2ModelFaces.TextureFields(m); }
            catch (InvalidDataException) { continue; }
            foreach (var f in fields.Where(f => f.Depth == 4 && f.ClutX >= 0 && f.ClutY + Rows <= Spyro2TextureSpace.Side))
            {
                if (!seen.Add((f.ClutX, f.ClutY))) continue;
                for (int i = 0; i < 16; i++)
                {
                    ushort c0 = Half(f.ClutX + i, f.ClutY);
                    if ((c0 & 0x7FFF) == 0) continue;
                    for (int k = 1; k < Rows; k++)
                    {
                        ushort ck = Half(f.ClutX + i, f.ClutY + k);
                        for (int ch = 0; ch < 3; ch++) samples.Add((k, ch, c0 >> (5 * ch) & 31, ck >> (5 * ch) & 31));
                    }
                }
            }
        }
        foreach (var g in samples.GroupBy(s => (s.K, s.C)))
        {
            var list = g.ToList();
            if (list.Count < 8) continue;
            double mx = list.Average(s => s.From), my = list.Average(s => s.To);
            double sxx = list.Sum(s => (s.From - mx) * (s.From - mx)), sxy = list.Sum(s => (s.From - mx) * (s.To - my));
            double a = sxx < 1e-9 ? 1 : sxy / sxx;
            result._fit[g.Key.K, g.Key.C] = (Math.Clamp(a, 0, 1.2), my - Math.Clamp(a, 0, 1.2) * mx);
        }
        for (int c = 0; c < 3; c++) result._fit[0, c] = (1, 0);
        return result;
    }

    /// <summary>The stack for a palette row (its colours as stored): row k of each colour by the level's fade; see-through
    /// (0) stays see-through and a colour never fades to 0 (which would turn see-through); the top bit is kept.</summary>
    public ushort[,] Stack(ReadOnlySpan<ushort> palette)
    {
        var stack = new ushort[Rows, palette.Length];
        for (int i = 0; i < palette.Length; i++)
        {
            ushort c0 = palette[i];
            for (int k = 0; k < Rows; k++)
            {
                if ((c0 & 0x7FFF) == 0 || k == 0) { stack[k, i] = c0; continue; }
                int word = 0;
                for (int ch = 0; ch < 3; ch++)
                {
                    var (a, b) = _fit[k, ch];
                    word |= Math.Clamp((int)Math.Round(a * (c0 >> (5 * ch) & 31) + b), 0, 31) << (5 * ch);
                }
                stack[k, i] = (ushort)((word == 0 ? 1 << 10 : word) | (c0 & 0x8000));
            }
        }
        return stack;
    }

    /// <summary>Marks every model palette's whole stack as used (the release's shared code marks only its first row).</summary>
    public static void MarkModel(Spyro2TextureSpace space, ReadOnlySpan<byte> model)
    {
        foreach (var f in Spyro2ModelFaces.TextureFields(model))
            if (f.Depth != 16 && f.ClutX >= 0) space.Mark(f.ClutX, f.ClutY, f.ClutX + f.ClutWidth - 1, Math.Min(Spyro2TextureSpace.Side - 1, f.ClutY + Rows - 1));
    }

    /// <summary>Where <paramref name="stack"/> already lies in the level's texture memory (x a multiple of 16), or null.</summary>
    public static (int X, int Y)? Find(Spyro2TextureSpace space, ushort[,] stack)
    {
        int width = stack.GetLength(1);
        for (int y = 0; y + Rows <= Spyro2TextureSpace.Side; y++)
            for (int x = 0; x + width <= Spyro2TextureSpace.Side; x += 16)
            {
                bool same = true;
                for (int k = 0; k < Rows && same; k++)
                    for (int i = 0; i < width && same; i++) same = space.Texel(x + i, y + k) == stack[k, i];
                if (same) return (x, y);
            }
        return null;
    }

    /// <summary>Places a stack where the level's texture memory is empty and unread (whole stack inside the memory),
    /// or reuses an equal one already there; null when there is no room.</summary>
    public static (int X, int Y)? Place(Spyro2TextureSpace space, byte[] vram, ushort[,] stack, out bool added)
    {
        added = false;
        if (Find(space, stack) is { } have) return have;
        int width = stack.GetLength(1);
        if (space.Find(width, Rows, 512, 16) is not { } spot) return null;
        for (int k = 0; k < Rows; k++)
            for (int i = 0; i < width; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(((spot.Y + k) * Spyro2TextureSpace.Side + spot.X + i) * 2), stack[k, i]);
        space.Mark(spot.X, spot.Y, spot.X + width - 1, spot.Y + Rows - 1);
        added = true;
        return spot;
    }

    /// <summary>A stack as stored at (x, y) of a texture memory (rows past its bottom repeat the last one).</summary>
    public static ushort[,] Read(byte[] vram, int x, int y, int width)
    {
        var stack = new ushort[Rows, width];
        for (int k = 0; k < Rows; k++)
            for (int i = 0; i < width; i++)
                stack[k, i] = BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan(((Math.Min(y + k, Spyro2TextureSpace.Side - 1)) * Spyro2TextureSpace.Side + x + i) * 2));
        return stack;
    }
}
