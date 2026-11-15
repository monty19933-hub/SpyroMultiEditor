using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Spyro's colours in Spyro 2: Ripto's Rage! (USA), for the whole game (the Game tab).
/// <list type="bullet">
/// <item>Spyro's model draws his textured faces from texture page 0x1F (VRAM x 960-1023, y 256-511, 4-bit) with the
/// palettes in VRAM rows 257-262 at x 960-1023: 24 palettes of 16 colours (CLUT words 0x407C-0x41BF), seen in the GPU
/// packets the game builds around Spyro (Glimmer, from behind). Every level's texture memory (sub-file 0 of its data
/// entry, the right half of VRAM) carries the same 24 palettes at the same place (SHA-256 pinned), and so do the eleven
/// cutscene entries 73-93 (the "levels" 29-39 of the intro, the bosses' and the ending's films). Recolouring them there
/// recolours Spyro in that level or film.</item>
/// <item>The palettes follow Spyro the Dragon's own (<see cref="NativeSpyroColours"/>): the same mixes of body purple with
/// belly tan, wing-root brown and eye whites and pupils (0x407D is Spyro the Dragon's wing-root palette colour for colour,
/// 0x40BC its eye palette). Which part each colour belongs to (<see cref="Owners"/>) comes from painting each palette in
/// the running game and from the colours' hues; 0x417D and 0x417E (pinks and greys: his mouth) and 0x41BC (greys) are
/// left alone. 0x41BD, 0x41BE and 0x41BF were not seen on Spyro in the poses painted; they are recoloured with the wing
/// skin and the body as their colours say.</item>
/// <item>A part keeps its shading, as on the Spyro the Dragon side: the part's average lightness becomes the chosen
/// colour's (every colour scaled towards black or white with it) and each colour keeps its saturation difference from
/// the part's average; the hue becomes the chosen one.</item>
/// </list>
/// In the films (<see cref="FilmEntries"/>) every copy of his palettes in a set of at least <see cref="CopySet"/> is
/// recoloured too, with its darker rows. Not recoloured: copies in levels (a level holds at most a few copies of one of
/// his palettes at another place, for something else, except Canyon Speedway's set of 15, whose user is not known).</summary>
public static class Spyro2SpyroColours
{
    /// <summary>A part of Spyro that takes one colour (the same keys as Spyro the Dragon's parts).</summary>
    public sealed record Part(char Code, string Key, string Name, string Description);

    public static readonly IReadOnlyList<Part> Parts =
    [
        new('B', "body", "Body", "His head, back, legs, snout and tail"),
        new('Y', "belly", "Belly", "His chest and belly plates, and under his tail"),
        new('H', "horns", "Horns", "The two horns on his head"),
        new('S', "spikes", "Head spikes", "The spiky crest behind his head"),
        new('W', "wings", "Wing frame", "The bones and edges of his wings, where they join his back"),
        new('M', "wingSkin", "Wing skin", "The skin between the wing bones"),
        new('T', "tailTip", "Tail tip", "The arrowhead at the end of his tail"),
        new('E', "eyes", "Eyes", "The whites of his eyes"),
        new('P', "pupils", "Pupils", "The dark middles of his eyes"),
    ];

    public static Part? FindPart(string key) => Parts.FirstOrDefault(p => p.Key == key);

    public const int PaletteX = 960, FirstRow = 257, Rows = 6, PalettesPerRow = 4, PaletteBytes = 32;
    public static int PaletteCount => Rows * PalettesPerRow;
    /// <summary>SHA-256 of the 24 palettes as the release has them (rows 257-262 at x 960-1023, 768 bytes).</summary>
    public const string ReleasePalettesSha256 = "9964156b623b4e2ae0680b26f982e137f38d9e074f726f222f164d6e96bae973";
    /// <summary>The films' entries (the "levels" 29-39: the intro, the bosses' and the ending's films; entry 95 the title
    /// screen's): they hold the palettes at the levels' place (73-93) and most a full set of copies elsewhere for the
    /// films' own Spyro, each copy with the seven darker rows the game fades him through below it.</summary>
    public static readonly IReadOnlyList<int> FilmEntries = [73, 75, 77, 79, 81, 83, 85, 87, 89, 91, 93, 95];
    /// <summary>Copies of at least this many of his palettes in a film make a set (fewer: something else's colours).</summary>
    public const int CopySet = 6;

    /// <summary>The palette's CLUT word (x / 16 | y &lt;&lt; 6), in order (row by row, four a row).</summary>
    public static ushort Clut(int palette) => (ushort)((PaletteX + 16 * (palette % PalettesPerRow)) / 16 | (FirstRow + palette / PalettesPerRow) << 6);

    /// <summary>The part of each palette colour (a part code; '.' none: transparent colour 0, the mouth, the greys).</summary>
    private static readonly string[] Owners =
    [
        ".TTTTTTTTTTTTTTT", // 0x407C tail arrowhead
        ".WWBWWBBBWWWWBWB", // 0x407D wing roots on his back (Spyro the Dragon's 0x7B3F)
        ".BBBBBBBBBBBBBBB", // 0x407E back
        ".BBBBBBBBBBB....", // 0x407F head, neck, legs (Spyro the Dragon's 0x6B7D)
        ".EEBPBEBBEEBPP.B", // 0x40BC eyes: whites, pupils, lids (Spyro the Dragon's 0x6BBD)
        ".YBYY.YYBYYYY.YY", // 0x40BD under the belly and tail
        ".B.BB.B.BBB.BB.B", // 0x40BE rump and tail (its blue-greys stay)
        ".B.BBB.BBBBBBBB.", // 0x40BF hips
        ".YBYYYBY.BYBYYYY", // 0x40FC chest and belly
        ".WWWWWWWWWWWWWWW", // 0x40FD wing bones
        ".MMMMMMMMMMMMMMM", // 0x40FE wing skin by his back
        ".BBBBBBBBBBBBBBB", // 0x40FF neck and back
        ".MMMMMMMMMMMMMMM", // 0x413C wing tips
        ".MMMMMMMMMMMMMMM", // 0x413D wing skin
        ".HHHHHHHHHHHHHHH", // 0x413E horns
        ".SSSSSSSSSSSSSSS", // 0x413F head spikes
        ".B.BY.BYYBYYYYBB", // 0x417C sides of the belly
        "................", // 0x417D mouth
        "................", // 0x417E mouth
        "..BY.YYBYBYBYYYY", // 0x417F chest
        "................", // 0x41BC greys
        ".MMMMMMMMMMMMMMM", // 0x41BD wing skin (not seen in the poses painted)
        ".B.B..BB.BBB.BB.", // 0x41BE body (not seen in the poses painted)
        ".MMMMMMMMMMMMMMM", // 0x41BF wing skin (not seen in the poses painted)
    ];

    /// <summary>Where palette <paramref name="palette"/> lies in a texture-memory image of VRAM's right half (512 x 512).</summary>
    public static int VramOffset(int palette) => ((FirstRow + palette / PalettesPerRow) * 512 + PaletteX - 512 + 16 * (palette % PalettesPerRow)) * 2;

    /// <summary>The 24 palettes (768 bytes) of a texture-memory image.</summary>
    public static byte[] Read(ReadOnlySpan<byte> vram)
    {
        byte[] result = new byte[PaletteCount * PaletteBytes];
        for (int k = 0; k < PaletteCount; k++) vram.Slice(VramOffset(k), PaletteBytes).CopyTo(result.AsSpan(k * PaletteBytes));
        return result;
    }

    /// <summary>True when the palettes are the release's.</summary>
    public static bool IsRelease(ReadOnlySpan<byte> palettes) => Convert.ToHexStringLower(SHA256.HashData(palettes)) == ReleasePalettesSha256;

    /// <summary>Parses "#RRGGBB" (or "RRGGBB"); throws <see cref="InvalidDataException"/> with words for the user.</summary>
    public static ColorRgba ParseColour(string text)
    {
        string s = text.Trim().TrimStart('#');
        if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
            throw new InvalidDataException($"\"{text}\" is not a colour: write it as #RRGGBB.");
        return new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static string Format(ColorRgba c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>The palettes with the parts in <paramref name="colours"/> (part key → colour) recoloured; parts not
    /// listed keep their colours. Unknown parts are refused.</summary>
    public static byte[] Recolour(ReadOnlySpan<byte> originals, IReadOnlyDictionary<string, ColorRgba> colours)
    {
        if (originals.Length != PaletteCount * PaletteBytes) throw new ArgumentException($"Spyro has {PaletteCount} palettes of {PaletteBytes} bytes.");
        byte[] result = originals.ToArray();
        foreach (var (key, target) in colours)
        {
            var part = FindPart(key) ?? throw new InvalidDataException($"Spyro has no part called \"{key}\" (parts: {string.Join(", ", Parts.Select(p => p.Key))}).");
            var (meanL, meanS) = Average(originals, part.Code);
            var (th, ts, tl) = NativeSpyroColours.ToHsl(target.R / 255.0, target.G / 255.0, target.B / 255.0);
            for (int k = 0; k < PaletteCount; k++)
                for (int i = 0; i < 16; i++)
                {
                    if (Owners[k][i] != part.Code) continue;
                    ushort word = Word(originals, k, i);
                    var (_, s, l) = NativeSpyroColours.ToHsl(Channel(word, 0), Channel(word, 5), Channel(word, 10));
                    double nl = tl <= meanL ? tl * l / Math.Max(meanL, 1e-6) : 1 - (1 - tl) * (1 - l) / Math.Max(1 - meanL, 1e-6);
                    double ns = ts <= 0.001 ? 0 : Math.Clamp(ts + s - meanS, 0, 1);
                    var (r, g, b) = NativeSpyroColours.FromHsl(th, ns, Math.Clamp(nl, 0, 1));
                    int colour = (int)Math.Round(r * 31) | (int)Math.Round(g * 31) << 5 | (int)Math.Round(b * 31) << 10;
                    if (colour == 0) colour = 1 << 10;   // 0 is see-through; the game's darkest blue stands for black
                    BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(k * PaletteBytes + 2 * i), (ushort)(colour | word & 0x8000));
                }
        }
        return result;
    }

    /// <summary>Each part's colour in the game (the average of its colours), for showing beside the choice.</summary>
    public static IReadOnlyDictionary<string, ColorRgba> OriginalColours(ReadOnlySpan<byte> originals)
    {
        Dictionary<string, ColorRgba> result = [];
        foreach (var part in Parts)
        {
            double r = 0, g = 0, b = 0; int n = 0;
            for (int k = 0; k < PaletteCount; k++)
                for (int i = 0; i < 16; i++)
                {
                    if (Owners[k][i] != part.Code) continue;
                    ushort w = Word(originals, k, i);
                    r += Channel(w, 0); g += Channel(w, 5); b += Channel(w, 10); n++;
                }
            if (n > 0) result[part.Key] = new((byte)Math.Round(r / n * 255), (byte)Math.Round(g / n * 255), (byte)Math.Round(b / n * 255));
        }
        return result;
    }

    /// <summary>The colours of the edits (part key → colour), checked; empty when none.</summary>
    public static IReadOnlyDictionary<string, ColorRgba> Colours(Spyro2GameEdits? edits)
    {
        Dictionary<string, ColorRgba> result = [];
        foreach (var (key, text) in edits?.SpyroColours ?? [])
        {
            if (FindPart(key) is null) throw new InvalidDataException($"Spyro has no part called \"{key}\" (parts: {string.Join(", ", Parts.Select(p => p.Key))}).");
            result[key] = ParseColour(text);
        }
        return result;
    }

    /// <summary>His palettes as the release has them, from the user's disc (Glimmer's texture memory, checked).</summary>
    public static byte[] ReleasePalettes(Spyro2Disc disc)
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[1]);
        byte[] palettes = Read(entry.AsSpan(BinaryPrimitives.ReadInt32LittleEndian(entry), Spyro2LevelData.VramBytes));
        return IsRelease(palettes) ? palettes : throw new InvalidDataException("Spyro's palettes on this disc are not the release's.");
    }

    /// <summary>A WAD entry laid out as a level's (sub-file 0 = texture memory at its offset) with Spyro's palettes
    /// recoloured: at the levels' place (a level must have them there, as the release's), and with
    /// <paramref name="copies"/> (the films) every set of copies elsewhere with its darker rows. The entry itself when
    /// there is nothing to change.</summary>
    public static byte[] Apply(byte[] entry, ReadOnlySpan<byte> originals, IReadOnlyDictionary<string, ColorRgba> colours, string what, bool copies = false)
    {
        if (colours.Count == 0) return entry;
        if (!IsRelease(originals)) throw new InvalidDataException("Spyro's palettes to recolour are not the release's.");
        if (entry.Length < 8) throw new InvalidDataException($"{what} is too short.");
        int vram = BinaryPrimitives.ReadInt32LittleEndian(entry);
        int size = BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(4));
        if (vram < 64 || size < Spyro2LevelData.VramBytes || (long)vram + Spyro2LevelData.VramBytes > entry.Length) throw new InvalidDataException($"{what} has no texture memory where the game keeps it.");
        byte[] recoloured = Recolour(originals, colours);
        byte[] original = entry.AsSpan(vram, Spyro2LevelData.VramBytes).ToArray(), memory = (byte[])original.Clone();
        bool atPlace = Read(original).AsSpan().SequenceEqual(originals);
        if (!atPlace && !copies) throw new InvalidDataException($"Spyro's palettes in {what} are not the release's.");
        if (atPlace)
            for (int k = 0; k < PaletteCount; k++) recoloured.AsSpan(k * PaletteBytes, PaletteBytes).CopyTo(memory.AsSpan(VramOffset(k)));
        if (copies)
        {
            var places = Enumerable.Range(0, PaletteCount).Select(VramOffset).ToHashSet();
            List<(int At, int Palette)> found = [];
            for (int at = 0; at + PaletteBytes <= Spyro2LevelData.VramBytes; at += PaletteBytes)
            {
                if (places.Contains(at) || original.AsSpan(at, PaletteBytes).IndexOfAnyExcept((byte)0) < 0) continue;
                for (int k = 0; k < PaletteCount; k++)
                    if (Owners[k].Any(c => c != '.') && original.AsSpan(at, PaletteBytes).SequenceEqual(originals.Slice(k * PaletteBytes, PaletteBytes))) { found.Add((at, k)); break; }
            }
            if (found.Select(f => f.Palette).Distinct().Count() >= CopySet)
                foreach (var (at, k) in found) NativeSpyroColours.RecolourShaded(memory, original, at, recoloured.AsSpan(k * PaletteBytes, PaletteBytes));
        }
        if (memory.AsSpan().SequenceEqual(original)) return entry;
        byte[] result = (byte[])entry.Clone();
        memory.CopyTo(result, vram);
        return result;
    }

    /// <summary>Setting a part's colour in the edits (null: back to his own).</summary>
    public static void Set(Spyro2Edits edits, string part, ColorRgba? colour)
    {
        if (FindPart(part) is null) throw new InvalidDataException($"Spyro has no part called \"{part}\" (parts: {string.Join(", ", Parts.Select(p => p.Key))}).");
        var game = edits.EnsureWholeGame();
        game.SpyroColours ??= [];
        if (colour is { } c) game.SpyroColours[part] = Format(c);
        else game.SpyroColours.Remove(part);
        if (game.SpyroColours.Count == 0) game.SpyroColours = null;
        if (game.IsEmpty) edits.WholeGame = null;
    }

    private static ushort Word(ReadOnlySpan<byte> rows, int palette, int index) => BinaryPrimitives.ReadUInt16LittleEndian(rows[(palette * PaletteBytes + 2 * index)..]);
    private static double Channel(ushort word, int shift) => (word >> shift & 31) / 31.0;

    private static (double L, double S) Average(ReadOnlySpan<byte> rows, char code)
    {
        double l = 0, s = 0; int n = 0;
        for (int k = 0; k < PaletteCount; k++)
            for (int i = 0; i < 16; i++)
            {
                if (Owners[k][i] != code) continue;
                ushort word = Word(rows, k, i);
                var (_, hs, hl) = NativeSpyroColours.ToHsl(Channel(word, 0), Channel(word, 5), Channel(word, 10));
                l += hl; s += hs; n++;
            }
        return n == 0 ? (0.5, 0) : (l / n, s / n);
    }
}
