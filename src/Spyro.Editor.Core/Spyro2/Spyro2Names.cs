using System.Buffers.Binary;
using System.Text;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The level names Spyro 2: Ripto's Rage! (USA) shows, and how a level is renamed.
/// <list type="bullet">
/// <item>The executable keeps one copy of each name: 32 pointers at 0x800649B4 (file offset 0x551B4; the 29 levels in WAD
/// order, then three to an empty string), indexed (language x 32 + level) x 4 with the language word at 0x80067118
/// (0 in the USA game). Every name the game shows comes through this table: the pause screen's Guidebook panel
/// (0x8004EE80), the Guidebook's level pages (0x8004F864), the skill-point list (0x80050094, levels from the byte table
/// 0x80064770), "&lt;name&gt; Talisman" (0x8001447C, format "%s%s" with " Talisman") and "&lt;name&gt; Complete!"
/// (0x80053D74). Each name is referenced only by its own table entry.</item>
/// <item>The strings lie in two pools: 26 names at 0x80010568-0x800106EF (392 bytes, each padded to a word) and
/// "Scorch", "Zephyr", "Glimmer" at 0x80066E90-0x80066EA7 (24 bytes). A rename packs all 29 names (one zero after
/// each) into the two pools and points the table at them: 416 bytes in all.</item>
/// <item>The game draws names with its small font: the width table at 0x800636A4 (one halfword per character: glyph,
/// width in bits 8-11; glyph 0xFF has none and is drawn as a 10-pixel space; 0x8004A7DC measures). A name may use the
/// characters that have a glyph and are not button pictures or the accent escape '@': letters, digits, space and
/// ! ' , - . / : ? %. It may be at most as wide as the widest release name (Canyon Speedway, 151 pixels): the pause
/// panel and the Guidebook centre names in boxes of about 190 pixels.</item>
/// </list>
/// Dialogue that mentions a level (the speech in a level's own data) is not changed.</summary>
public static class Spyro2Names
{
    public const uint ExeLoadAddress = 0x80010000;
    public const int ExeHeaderBytes = 0x800;
    public const uint TableAddress = 0x800649B4, WidthTableAddress = 0x800636A4;
    public const int TableEntries = 32;
    /// <summary>The two string pools the release's names fill (address, bytes).</summary>
    public static readonly IReadOnlyList<(uint Address, int Bytes)> Pools = [(0x80010568, 392), (0x80066E90, 24)];
    public static int PoolBytes => Pools.Sum(p => p.Bytes);
    /// <summary>The widest release name in pixels ("Canyon Speedway"): no name may be wider.</summary>
    public const int MaxWidth = 151;
    /// <summary>Characters a name may use (all drawn by the game's font).</summary>
    public const string AllowedPunctuation = " !',-./:?%";

    public static int Offset(uint address) => (int)(address - ExeLoadAddress) + ExeHeaderBytes;

    /// <summary>The 29 names as the executable holds them.</summary>
    public static IReadOnlyList<string> Read(byte[] exe) => Spyro2Levels.ReadNames(exe);

    /// <summary>True for the characters a name may use.</summary>
    public static bool IsAllowed(char c) => char.IsAsciiLetterOrDigit(c) || AllowedPunctuation.Contains(c);

    /// <summary>The name's width in the game's font (pixels), measured as the game measures it (0x8004A7DC).</summary>
    public static int Width(string name, byte[]? exe = null)
    {
        int width = 0;
        foreach (char c in name)
        {
            if (c > 127) { width += 10; continue; }
            if (exe is null) { width += Widths.TryGetValue(c, out int w) ? w : 10; continue; }
            ushort h = BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(Offset(WidthTableAddress) + 2 * c));
            width += (h & 0xFF) == 0xFF ? 10 : (h >> 8) & 0xF;
        }
        return width;
    }

    /// <summary>Why a name cannot be used, in words for the user; null when it can.</summary>
    public static string? Problem(string? name)
    {
        if (name is null || name.Trim().Length == 0) return "A level needs a name.";
        if (name != name.Trim()) return "A level's name cannot start or end with a space.";
        if (name.Contains("  ", StringComparison.Ordinal)) return "A level's name cannot have two spaces in a row.";
        var bad = name.Where(c => !IsAllowed(c)).Distinct().ToList();
        if (bad.Count > 0)
            return $"Spyro 2's font has no {string.Join(" or ", bad.Select(c => $"'{c}'"))}: use letters, digits, spaces and {string.Join(" ", AllowedPunctuation.Trim().ToCharArray())}.";
        int width = Width(name);
        if (width > MaxWidth)
            return $"\"{name}\" is too wide for the game's menus ({width} pixels; the longest the game shows is {MaxWidth}, as wide as \"Canyon Speedway\"). Use a shorter name.";
        return null;
    }

    /// <summary>Whether <see cref="Write"/> can hold these names (in the order it packs them).</summary>
    public static bool HasRoom(IReadOnlyList<string> names)
    {
        int pool = 0, used = 0;
        foreach (string n in names)
        {
            while (used + n.Length + 1 > Pools[pool].Bytes) { used = 0; if (++pool == Pools.Count) return false; }
            used += n.Length + 1;
        }
        return true;
    }

    /// <summary>The executable with the given names (null entries keep the executable's name). All 29 names are packed
    /// into the two pools and the table points at them; with no change the executable is returned unchanged.
    /// Refused (<see cref="InvalidDataException"/>) when a name cannot be used or all names together do not fit.</summary>
    public static byte[] Write(byte[] exe, IReadOnlyList<string?> names)
    {
        if (names.Count != Spyro2Levels.Count) throw new ArgumentException($"Give {Spyro2Levels.Count} names.", nameof(names));
        var current = Read(exe);
        var wanted = names.Select((n, i) => n ?? current[i]).ToList();
        if (wanted.SequenceEqual(current)) return exe;
        for (int i = 0; i < wanted.Count; i++)
            if (!wanted[i].Equals(current[i], StringComparison.Ordinal) && Problem(wanted[i]) is { } problem)
                throw new InvalidDataException($"{Spyro2Levels.All[i].Name}: {problem}");
        int total = wanted.Sum(n => n.Length + 1);
        if (total > PoolBytes)
            throw new InvalidDataException($"The level names are too long all together: the game has room for {PoolBytes} letters (with one for the end of each name) and these need {total}. Shorten some names.");
        byte[] result = (byte[])exe.Clone();
        foreach (var (address, bytes) in Pools) Array.Clear(result, Offset(address), bytes);
        int pool = 0, used = 0;
        for (int i = 0; i < wanted.Count; i++)
        {
            byte[] text = Encoding.ASCII.GetBytes(wanted[i]);
            while (used + text.Length + 1 > Pools[pool].Bytes) { pool++; used = 0; if (pool == Pools.Count) throw new InvalidDataException($"The level names are too long all together (the game has room for {PoolBytes} letters)."); }
            uint address = Pools[pool].Address + (uint)used;
            text.CopyTo(result, Offset(address));
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Offset(TableAddress) + 4 * i), address);
            used += text.Length + 1;
        }
        return result;
    }

    /// <summary>The font's widths (bits 8-11 of the table at 0x800636A4) for the characters a name may use, so names
    /// can be measured without a disc (checked against the disc's table by the disc test).</summary>
    public static readonly IReadOnlyDictionary<char, int> Widths = new Dictionary<char, int>
    {
        ['!'] = 10, ['%'] = 14, ['\''] = 7, [','] = 8, ['-'] = 10, ['.'] = 8, ['/'] = 11, [':'] = 8, ['?'] = 11, [' '] = 10,
        ['0'] = 12, ['1'] = 12, ['2'] = 12, ['3'] = 12, ['4'] = 12, ['5'] = 12, ['6'] = 12, ['7'] = 12, ['8'] = 12, ['9'] = 12,
        ['A'] = 14, ['B'] = 11, ['C'] = 12, ['D'] = 13, ['E'] = 12, ['F'] = 11, ['G'] = 14, ['H'] = 13, ['I'] = 7, ['J'] = 13,
        ['K'] = 11, ['L'] = 11, ['M'] = 14, ['N'] = 13, ['O'] = 13, ['P'] = 12, ['Q'] = 14, ['R'] = 12, ['S'] = 13, ['T'] = 12,
        ['U'] = 13, ['V'] = 12, ['W'] = 14, ['X'] = 12, ['Y'] = 12, ['Z'] = 13,
        ['a'] = 10, ['b'] = 9, ['c'] = 9, ['d'] = 9, ['e'] = 9, ['f'] = 8, ['g'] = 9, ['h'] = 10, ['i'] = 6, ['j'] = 7,
        ['k'] = 9, ['l'] = 6, ['m'] = 13, ['n'] = 9, ['o'] = 9, ['p'] = 9, ['q'] = 9, ['r'] = 8, ['s'] = 8, ['t'] = 7,
        ['u'] = 9, ['v'] = 10, ['w'] = 13, ['x'] = 9, ['y'] = 10, ['z'] = 8,
    }.ToDictionary(p => p.Key, p => p.Value);
}
