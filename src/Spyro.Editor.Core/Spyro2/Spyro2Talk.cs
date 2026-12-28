using System.Buffers.Binary;
using System.Text;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A line a person says in a Spyro 2 level: its speaker, where it lies in the level's object file (sub-file 3:
/// <see cref="At"/>, its first byte counting the script bytes before the words, <see cref="Script"/> of them), how many bytes its
/// words take (<see cref="Room"/>, the zero after them not counted) and the words.</summary>
public sealed record Spyro2TalkLine(int Level, IReadOnlyList<int> Objects, string Speaker, int At, int Script, int Room, string Text)
{
    /// <summary>Whether the line's script plays the level's recorded speech of it (its first command, 0x28 n).</summary>
    public bool Voiced { get; init; }
}

/// <summary>A piece of a line's new words: our own <see cref="Words"/>, or (no words) <see cref="Length"/> bytes from
/// <see cref="Start"/> kept from a line of the user's own disc: the rewritten line itself, or (<see cref="LineLength"/> above
/// zero) the level's line of that length and hash (<see cref="Spyro2Talk.Hash"/>; the same speaker's other line).</summary>
public readonly record struct Spyro2TalkPiece(string? Words, int Start = 0, int Length = 0, int LineLength = 0, ulong LineHash = 0)
{
    public static implicit operator Spyro2TalkPiece(string words) => new(words);
}

/// <summary>A line said in other words on a new ground: its level, the release's line (known by its length in bytes and the
/// hash of its bytes, <see cref="Spyro2Talk.Hash"/>: the editor holds none of the game's words), why
/// (<see cref="Spyro2Talk.Place"/>: it points at a place of the old ground; else the progression map's id of the orb or
/// talisman whose task it is about) and the new words: our own words and pieces kept from the disc's lines.</summary>
public sealed record Spyro2TalkRewrite(int Level, int Length, ulong Hash, string Why, IReadOnlyList<Spyro2TalkPiece> Pieces)
{
    public bool IsPlace => Why == Spyro2Talk.Place;

    /// <summary>Other words for when the orb does not lie on the ground but somebody hands it over for a new objective
    /// (<see cref="Spyro2Tasks"/>): nothing "shiny" to look for then. Null: the same words.</summary>
    public IReadOnlyList<Spyro2TalkPiece>? Asked { get; init; }

    /// <summary>Our own words in the new words (the pieces kept from the disc left out).</summary>
    public string OwnWords => string.Concat(Pieces.Concat(Asked ?? []).Select(p => p.Words ?? ""));

    /// <summary>Whether <paramref name="line"/> (a line's words, in the disc's bytes) is the line this rewrite stands for.</summary>
    public bool Matches(int level, ReadOnlySpan<byte> line) => level == Level && line.Length == Length && Spyro2Talk.Hash(line) == Hash;

    /// <summary>The new words, the kept pieces read from <paramref name="line"/> (the release's line) and from
    /// <paramref name="others"/> (the level's lines); <paramref name="asked"/>: somebody hands the orb over (<see cref="Asked"/>).</summary>
    public string Words(string line, IEnumerable<string>? others = null, bool asked = false)
    {
        var text = new StringBuilder();
        foreach (var p in asked && Asked != null ? Asked : Pieces)
        {
            if (p.Words is { } own) { text.Append(own); continue; }
            string from = p.LineLength == 0 ? line : others?.FirstOrDefault(o => Spyro2Talk.Latin1(o) is var b && b.Length == p.LineLength && Spyro2Talk.Hash(b) == p.LineHash)
                ?? throw new InvalidDataException($"Spyro 2 level {Level}: a line kept for new words is not on the disc.");
            if (p.Start < 0 || p.Length <= 0 || p.Start + p.Length > from.Length) throw new InvalidDataException($"Spyro 2 level {Level}: a kept piece lies outside its line.");
            text.Append(from, p.Start, p.Length);
        }
        return text.ToString();
    }
}

/// <summary>What the people of a Spyro 2 level say on a new ground (the owner, 2026-11-30: on an all-new Random Game's
/// grounds "people still say their old lines about the old ground"). Each person's words are in their settings (block 9 of
/// the level's object file): pointers to their name, then to each line (a count byte, the script's bytes, the words,
/// a zero). All 612 lines of the release were measured (2026-11-30: the editor's lab reads them the same way): a line that
/// points at a place of the old ground (a wall, a bridge, a building, a hole in the floor: 65 lines) and a line about a task
/// whose reward an all-new game places on the new ground (Hunter's lesson, the lizard hunt, the towers, the hockey rink…:
/// 109 lines, the givers' asking, hints and thanks) say short neutral words in the game's own way instead
/// (<see cref="Table"/>). The rest stay as they were: every line of a task that still works on a new ground (Bo Peep's
/// cowleks, the Professor's statues, the brothers' doors…), the lessons (the camera, swimming, climbing, the headbash), the
/// story, Elora's portal guide, and the speedways (never made anew).
/// <list type="bullet">
/// <item>The editor holds none of the game's words (2026-12-06, for the public source): a line is known by its length and
/// the hash of its bytes, and where its new words keep some of the line's own words (or of the same speaker's other line),
/// those are read from the user's disc as it is rewritten; the table holds only our own words.</item>
/// <item>Only the words change, in the line's own bytes (never longer: nothing else moves); the line's script stays,
/// questions and their answers too, but for its recorded speech (0x28 n), which would say the old words: such a line is
/// shown without a voice, as the editor's other words are (<see cref="Spyro2Spyro1Import"/>'s talking statues).</item>
/// <item>A place line is said in other words on every new ground; a task's line only when that task's reward was placed
/// on the new ground (<see cref="Spyro2Rewards.Placed"/>), so a line of a task that still works is never changed.</item>
/// <item>A reward laid out on the new ground is handed over by nobody (<see cref="Gives"/>): whoever gave it for reaching
/// them or for their task (Hurricos' Watt gives his orb with his first words) says their line and gives nothing. The game
/// would count it once either way (the talk's giving at 0x8003A1FC and the free orb's own code both look at the saved bit
/// first), but the reward would be had for a chat instead of at the end of its way.</item>
/// <item>Moneybags who sells a piece of the old ground is taken out on a new ground (<see cref="Spyro2GroundGates"/>): his
/// lines are not changed.</item>
/// </list></summary>
public static class Spyro2Talk
{
    /// <summary>The reason of a line that points at a place of the old ground.</summary>
    public const string Place = "place";
    /// <summary>The script command that plays the level's recorded speech of a line: 0x28, then its number.</summary>
    public const byte SpeechCommand = 0x28;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static bool Letter(byte b) => b is >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z';

    /// <summary>The 64-bit FNV-1a hash of a line's bytes (how <see cref="Table"/> knows a line without its words).</summary>
    public static ulong Hash(ReadOnlySpan<byte> bytes)
    {
        ulong h = 0xCBF29CE484222325;
        foreach (byte b in bytes) { h ^= b; h *= 0x100000001B3; }
        return h;
    }

    /// <summary>A line's words as the disc's bytes (Latin-1, one byte a letter).</summary>
    public static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    /// <summary>Every line the people of a level say (its object file, sub-file 3, as <paramref name="logic"/>), each once.</summary>
    public static IReadOnlyList<Spyro2TalkLine> Lines(int level, byte[] logic, string name)
    {
        var file = Spyro2LogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(Spyro2LogicFile.OwnDataBlock);
        int ownEnd = ownAt + ownLength;
        Dictionary<int, List<int>> owners = [];
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int own = I32(logic, objectsAt + 8 + i * Spyro2Object.RecordBytes);
            if (own > ownAt && own < ownEnd) (owners.TryGetValue(own, out var l) ? l : owners[own] = []).Add(i);
        }
        var starts = owners.Keys.Append(ownEnd).Order().ToList();
        var fixups = file.Fixups.Order().ToList();
        List<Spyro2TalkLine> result = [];
        HashSet<int> seen = [];
        foreach (int own in owners.Keys.Order())
        {
            int next = starts.First(s => s > own);
            string? speaker = null;
            List<(int At, int Script, int Room, string Text)> lines = [];
            foreach (int f in fixups.Where(f => f >= own && f < next))
            {
                int t = I32(logic, f);
                if (t <= ownAt || t + 4 >= ownEnd) continue;
                if (speaker is null && Letter(logic[t]) && Letter(logic[t + 1])) { speaker = Text(logic, t, ownEnd); continue; }
                int n = logic[t];
                if (n is < 1 or >= 16 || t + n >= ownEnd) continue;
                byte first = logic[t + n];
                if (!Letter(first) && first is not ((byte)'@' or (byte)'"' or (byte)'\'' or (byte)'(' or (byte)'.')) continue;
                string text = Text(logic, t + n, ownEnd);
                if (text.Length >= 3 && seen.Add(t)) lines.Add((t, n, Encoding.Latin1.GetByteCount(text), text));
            }
            foreach (var l in lines)
                result.Add(new(level, owners[own], speaker ?? "", l.At, l.Script, l.Room, l.Text) { Voiced = l.Script >= 3 && logic[l.At + 1] == SpeechCommand });
        }
        return result;
    }

    private static string Text(byte[] b, int at, int end)
    {
        int e = at;
        while (e < end && b[e] != 0) e++;
        return Encoding.Latin1.GetString(b, at, e - at);
    }

    /// <summary>The rewrite of a line (its words <paramref name="text"/>, the whole line), or null: it stays.</summary>
    public static Spyro2TalkRewrite? RewriteOf(int level, string text) => RewriteOf(level, text, Table);

    internal static Spyro2TalkRewrite? RewriteOf(int level, string text, IReadOnlyList<Spyro2TalkRewrite> table)
    {
        byte[] bytes = Latin1(text);
        ulong hash = Hash(bytes);
        return table.FirstOrDefault(r => r.Level == level && r.Length == bytes.Length && r.Hash == hash);
    }

    /// <summary>Whether a line is said in other words on a new ground whose placed rewards are <paramref name="placed"/>.</summary>
    public static bool Applies(Spyro2TalkRewrite rewrite, IReadOnlySet<string> placed) => rewrite.IsPlace || placed.Contains(rewrite.Why);

    /// <summary>The script command that hands over a level's talisman, and the first and last that hand over its orbs 0 to 7;
    /// after it the class of the thing shown (<see cref="Spyro2ObjectImport.OrbGiver"/> for an orb). It follows the line's
    /// speech in every line of the release that gives something, in one of them (Bartle's, Cloud Temples) after a flag.</summary>
    private const byte GiveTalisman = 1, GiveFirstOrb = 2, GiveLastOrb = 9;

    /// <summary>The bytes a script command takes, itself counted (the game reads them at 0x8003A0D8 and 0x8003A160): two for
    /// most, three for a jump by Spyro's answer (0x23), five for a question with a price or choice (0x25), one for those that
    /// say no more (0x26, 0x2A, 0x2B).</summary>
    private static int CommandBytes(byte command) => command switch { 0x23 => 3, 0x25 => 5, 0x26 or 0x2A or 0x2B => 1, _ => 2 };

    /// <summary>Where in a line's script (the count byte first) the command that hands something over stands, or -1.</summary>
    private static int GivingAt(ReadOnlySpan<byte> script)
    {
        if (script.Length < 5 || script[1] != SpeechCommand) return -1;
        for (int at = 3; at + 1 < script.Length; at += CommandBytes(script[at]))
            if (script[at] == GiveTalisman && script[at + 1] > SpeechCommand ||
                script[at] is >= GiveFirstOrb and <= GiveLastOrb && script[at + 1] == Spyro2ObjectImport.OrbGiver) return at;
        return -1;
    }

    /// <summary>The script command that shows how hard a task is, in stars under the words.</summary>
    private const byte Difficulty = 0x2D;

    /// <summary>Where in a line's script (the count byte first) the stars of its task stand, or -1.</summary>
    internal static int DifficultyAt(ReadOnlySpan<byte> script)
    {
        for (int at = 1; at + 1 < script.Length; at += CommandBytes(script[at])) if (script[at] == Difficulty) return at;
        return -1;
    }

    /// <summary>What a line hands over (its script, the count byte first): -1 the level's talisman, 0 to 7 that orb; null:
    /// nothing.</summary>
    public static int? Gives(ReadOnlySpan<byte> script) =>
        GivingAt(script) is var at and >= 0 ? script[at] == GiveTalisman ? -1 : script[at] - GiveFirstOrb : null;

    /// <summary>The progression map's id of what a line hands over, or null.</summary>
    public static string? GivenId(Spyro2Level level, ReadOnlySpan<byte> script) => Gives(script) switch
    {
        null => null,
        -1 => Spyro2Rewards.TalismanId(level),
        int orb => Spyro2Rewards.OrbId(level, orb),
    };

    /// <summary>What each of a level's people hands over in their lines (the map's ids), by object.</summary>
    public static IReadOnlyDictionary<int, IReadOnlySet<string>> Givers(Spyro2Level level, byte[] logic)
    {
        Dictionary<int, IReadOnlySet<string>> result = [];
        foreach (var line in Lines(level.Index, logic, level.Name))
            if (GivenId(level, logic.AsSpan(line.At, line.Script)) is { } id)
                foreach (int o in line.Objects) ((HashSet<string>)(result.TryGetValue(o, out var had) ? had : result[o] = new HashSet<string>(StringComparer.Ordinal))).Add(id);
        return result;
    }

    /// <summary>The bytes a line takes when it says <paramref name="words"/>: its script (without its recorded speech) and the
    /// words, then a zero.</summary>
    public static byte[] Said(ReadOnlySpan<byte> script, string words)
    {
        byte[] s = script.ToArray();
        if (s.Length >= 3 && s[1] == SpeechCommand) s = [(byte)(s[0] - 2), .. s.AsSpan(3)];
        return [.. s, .. Encoding.Latin1.GetBytes(words), 0];
    }

    /// <summary>The level's lines that a new ground has say other words (<paramref name="placed"/>: the ids of the rewards
    /// placed on it, <paramref name="asked"/> those of them somebody hands over for a new objective), each with its rewrite and its
    /// new words (read from <paramref name="entry"/>, the disc's level).</summary>
    public static IReadOnlyList<(Spyro2TalkLine Line, Spyro2TalkRewrite Rewrite, string Words)> Planned(Spyro2Level level, byte[] entry, IReadOnlySet<string> placed, IReadOnlySet<string>? asked = null)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var lines = Lines(level.Index, logic, level.Name);
        List<(Spyro2TalkLine, Spyro2TalkRewrite, string)> result = [];
        foreach (var line in lines)
            if (RewriteOf(level.Index, line.Text) is { } r && Applies(r, placed)) result.Add((line, r, r.Words(line.Text, lines.Select(l => l.Text), asked?.Contains(r.Why) == true)));
        return result;
    }

    /// <summary>The level's data entry with the lines a new ground has say their new words (<see cref="Planned"/>), each in its
    /// own bytes (never longer; what is left of the old words zeroed); how many lines changed. The same array when none do.</summary>
    public static (byte[] Entry, int Lines) Apply(Spyro2Level level, byte[] entry, IReadOnlySet<string> placed, IReadOnlySet<string>? asked = null)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var (logic, changed) = ApplyToLogic(level.Index, level.Name, entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), placed, of: level, asked: asked);
        if (changed == 0) return (entry, 0);
        byte[] result = (byte[])entry.Clone();
        logic.CopyTo(result, subs[3].Offset);
        return (result, changed);
    }

    /// <summary><see cref="Apply"/> on a level's object file itself (the same array when no line changes); <paramref name="table"/>
    /// in place of <see cref="Table"/> (tests).</summary>
    internal static (byte[] Logic, int Lines) ApplyToLogic(int level, string name, byte[] logic, IReadOnlySet<string> placed, IReadOnlyList<Spyro2TalkRewrite>? table = null, Spyro2Level? of = null, IReadOnlySet<string>? asked = null)
    {
        table ??= Table;
        of ??= Spyro2Levels.All[level];
        if (placed.Count == 0 && !table.Any(r => r.Level == level)) return (logic, 0);
        byte[]? result = null;
        int changed = 0;
        var lines = Lines(level, logic, name);
        foreach (var line in lines)
        {
            var rewrite = RewriteOf(level, line.Text, table) is { } r && Applies(r, placed) ? r : null;
            var script = logic.AsSpan(line.At, line.Script).ToArray();
            bool keeps = GivenId(of, script) is { } given && placed.Contains(given);
            if (rewrite is null && !keeps) continue;
            // (The words as they are keep their voice: the speech command stays before them.)
            if (keeps) { int at = GivingAt(script); script = [(byte)(script[0] - 2), .. script.AsSpan(1, at - 1), .. script.AsSpan(at + 2)]; }
            // A task that is no more has no difficulty: its stars go.
            if (rewrite is { IsPlace: false } && DifficultyAt(script) is var stars and >= 0) script = [(byte)(script[0] - 2), .. script.AsSpan(1, stars - 1), .. script.AsSpan(stars + 2)];
            int old = line.Script + line.Room + 1;
            byte[] said = rewrite is null ? [.. script, .. logic.AsSpan(line.At + line.Script, line.Room), 0]
                : Said(script, rewrite.Words(line.Text, lines.Select(l => l.Text), asked?.Contains(rewrite.Why) == true));
            if (said.Length > old) throw new InvalidDataException($"{name}: {line.Speaker}'s new words are longer than the line's room ({said.Length} of {old} bytes).");
            result ??= (byte[])logic.Clone();
            said.CopyTo(result, line.At);
            result.AsSpan(line.At + said.Length, old - said.Length).Clear();
            changed++;
        }
        return (result ?? logic, changed);
    }

    /// <summary>A piece kept from the rewritten line: <paramref name="length"/> bytes from <paramref name="start"/>.</summary>
    private static Spyro2TalkPiece K(int start, int length) => new(null, start, length);
    /// <summary>A piece kept from the level's line of <paramref name="lineLength"/> bytes and hash <paramref name="lineHash"/>.</summary>
    private static Spyro2TalkPiece K(int lineLength, ulong lineHash, int start, int length) => new(null, start, length, lineLength, lineHash);

    /// <summary>The lines said in other words on a new ground (measured on the USA disc, 2026-11-30; see the class): each
    /// line's level, length and hash, why, and its new words (our own words, and K: bytes kept from the disc's line). The
    /// speakers' names follow as notes; Spyro2ObjectivesSmoke --talk SPYRO2.bin lists each line with its new words.</summary>
    public static IReadOnlyList<Spyro2TalkRewrite> Table { get; } =
    [
        // Summer Forest
        new(0, 165, 0x36EA9855AE59AC76, Place, [K(0, 78), K(117, 48)]), // Hunter
        new(0, 162, 0x7C427953B26E95D4, Place, [K(0, 13), "To make a long ", K(36, 126)]), // Hunter
        new(0, 276, 0xC095D4C93A94B4D0, Place, [K(0, 11), "For ", K(20, 12), "leaps, give it ", K(74, 106), "edge. ", K(202, 74)]), // Hunter
        new(0, 237, 0x0C6B8B259816A83C, Place, ["For a tricky leap, walk ", K(24, 113), "other side. ", K(159, 78)]), // Hunter
        new(0, 138, 0x558C9E90BD51608E, "summerforest.orb1", [K(0, 90), "real."]), // Hunter
        new(0, 166, 0xF883298369A2EBD6, Place, [K(0, 13), "When a gap is too wide to jump, ", K(51, 115)]), // Hunter
        new(0, 168, 0x17E67B005790D8D6, Place, [K(0, 11), K(121, 16), "are ", K(145, 8), "for you ", K(153, 7), "dungeon, but you can only get to them with ", K(57, 26), "@4talismans@0."]), // Elora
        new(0, 71, 0x77878DB6AB9DF3DD, Place, [K(0, 51), "you can face Crush!"]), // Elora
        new(0, 158, 0xF115B4DB2BDE5452, Place, [K(0, 11), "Crush is waiting for you in his dungeon. ", K(79, 31), K(54, 8), "you ", K(127, 31)]), // Elora
        new(0, 94, 0x35F5558F9A9E8A59, Place, ["Spyro, the portal to Ocean Speedway ", K(41, 53)]), // Elora
        new(0, 188, 0x3526A993AA689BEA, Place, [K(0, 60), "the speedway ", K(73, 96), "treasure!"]), // Elora
        new(0, 43, 0x05A378E7E907A75B, Place, ["It's ", K(8, 35)]), // Elora
        new(0, 122, 0x7B1F3E7E2338CD3A, Place, [K(0, 22), "around here somewhere. Keep your eyes open, Spyro!"]), // Elora
        new(0, 85, 0x0C3EECAB464F010F, Place, [K(0, 24), "around here somewhere. ", K(49, 16), "find it?"]), // Elora
        new(0, 55, 0x3DB04F76F0983F4A, Place, [K(0, 24), "walls will ", K(41, 14)]), // Elora
        // Glimmer
        new(1, 141, 0x531F28B1020C51DA, Place, [K(0, 37), "climb... ", K(60, 81)]), // Whiskers the Gemcutter
        new(1, 22, 0x148120C8B9A55B01, Place, ["Happy climbing, Spyro!"]), // Whiskers the Gemcutter
        new(1, 94, 0x9C2DB3C47E124CDF, Place, ["The ", K(5, 13), K(29, 65)]), // Twitchy the Gemcutter
        new(1, 58, 0xB9804E1A9150CF4D, Place, [K(0, 17), "magic portal ", K(35, 23)]), // Twitchy the Gemcutter
        new(1, 258, 0xEDA1E7DAEF22F268, "glimmer.orb1", [K(0, 56), K(120, 0x17C65D471A8EC2A8, 73, 29), "something shiny around here, too. Maybe you can find it?"]) { Asked = [K(0, 56), "I hope they don't like dragons, too!"] }, // Bounsa the Gemcutter
        new(1, 120, 0x17C65D471A8EC2A8, "glimmer.orb1", ["Yay! You found the shiny thing that ", K(78, 16), "dropped! Keep it, Spyro."]) { Asked = ["Yay! The lizards are gone! Thank you, Spyro!"] }, // Bounsa the Gemcutter
        new(1, 78, 0xD28817E4EACA12F6, Place, [K(0, 35), "how far ", K(38, 8), "spit!"]), // Bounsa the Gemcutter
        new(1, 117, 0xE8058CAE8D0E4554, Place, [K(0, 7), "something ", K(19, 98)]), // Bounsa the Gemcutter
        new(1, 305, 0x207E559AF7DB2F13, "glimmer.orb2", [K(0, 35), "active. It ", K(151, 46), "time."]), // Kanga the Gemcutter
        new(1, 165, 0xC3236E32A93DDDFB, "glimmer.orb2", ["Our ", K(117, 10), "are acting up today. A fairy left something shiny around here, though. Maybe you'll find it."]) { Asked = ["Our ", K(117, 10), "are acting up today."] }, // Kanga the Gemcutter
        new(1, 116, 0xC3ABA0E10DF1CD09, "glimmer.orb2", [K(0, 11), "stopping by, ", K(39, 23), "an orb once, ", K(72, 16), "better."]), // Kanga the Gemcutter
        new(1, 149, 0xC6C967FAA236FB60, "glimmer.orb3", [K(0, 28), "around here ", K(41, 44), "Somebody lost something shiny out there, too."]) { Asked = [K(0, 28), "around here ", K(41, 43)] }, // Roo the Gemcutter
        new(1, 119, 0xB242269BCB1C33D3, "glimmer.orb3", [K(0, 51), "Have fun flying!"]), // Roo the Gemcutter
        new(1, 123, 0xE5D3A8A88257FD57, "glimmer.orb3", ["Our ", K(21, 10), "just won't stay lit today."]), // Roo the Gemcutter
        new(1, 180, 0xA6764349BD9FE204, "glimmer.orb3", [K(0, 11), "stopping by, ", K(39, 83), "game."]), // Roo the Gemcutter
        new(1, 92, 0x8AB4225A0D555CD1, Place, [K(0, 75), "around."]), // Zoe
        // Idol Springs
        new(2, 234, 0x46D9FFDE22D8661F, "idolsprings.orb2", [K(0, 32), "The ", K(45, 35), "so ", K(80, 8), "run faster than ever!"]), // Hulagirl Stella
        new(2, 176, 0x1FAF4AD774E7EA23, "idolsprings.orb2", [K(79, 54), "Thanks, Spyro!"]), // Hulagirl Stella
        new(2, 123, 0x28E3794F6FE19948, "idolsprings.orb2", ["Those ", K(11, 15), "never dance when you need them to!"]), // Hulagirl Stella
        new(2, 210, 0x2D3A7D4FEA343186, "idolsprings.orb1", [K(0, 20), "hungry. ", K(81, 66), "him."]), // Foreman Bud
        new(2, 86, 0x911BACD00290DB59, "idolsprings.orb1", [K(0, 18), "hungry..."]), // Foreman Bud
        new(2, 104, 0xC6533717C66A0C87, "idolsprings.orb1", [K(0, 10), "I think that's enough puzzles for today."]), // Foreman Bud
        new(2, 150, 0xE993B8F404A22D8C, "idolsprings.orb1", [K(0, 38), "tools. I lost something shiny in our tool box, too. Maybe it fell out somewhere around here."]) { Asked = [K(0, 38), "tools."] }, // Foreman Bud
        new(2, 210, 0xF50BEF23077E8168, "idolsprings.orb1", [K(53, 7), "find that shiny thing, it's yours. ", K(53, 43), "me."]) { Asked = ["Those idols can wait. Come back any time, Spyro!"] }, // Foreman Bud
        new(2, 100, 0x1EEF0FA54045956A, "idolsprings.orb1", ["Those idol puzzles are too much for me today. ", K(52, 48)]), // Foreman Bud
        new(2, 76, 0x2B5D8A1071064228, "idolsprings.orb1", [K(0, 12), "over."]), // Foreman Bud
        new(2, 104, 0x9FC027F926F8A353, "idolsprings.orb1", [K(0, 53), "it!"]), // Foreman Bud
        new(2, 118, 0x5C4CDB1E086C16FC, "idolsprings.orb1", [K(0, 43), "dragon."]), // Foreman Bud
        new(2, 193, 0xE5F537F36D44E38E, "idolsprings.orb1", ["The idol heads keep their puzzles to themselves today."]), // Foreman Bud
        new(2, 119, 0xB16BD9A742DB0D87, "idolsprings.orb1", ["The idol heads keep their puzzles to themselves today."]), // Foreman Bud
        // Colossus
        new(3, 52, 0x3D796E8183454232, "colossus.orb1", ["Good luck out there, Spyro."]), // Brother Kipp
        new(3, 81, 0x37D9D2467891C1CC, "colossus.orb2", ["Well done. ", K(22, 16), "the ice ", K(41, 40)]), // Brother Kipp
        new(3, 21, 0x9B1055C86F8F0063, "colossus.orb1", [K(0, 11), "Spyro."]), // Brother Kipp
        new(3, 117, 0x8371EB8084AACFB8, "colossus.orb2", ["Good luck out there, Spyro."]), // Brother Kipp
        new(3, 73, 0x62107D09F5D65B27, Place, [K(0, 56), "done ", K(68, 5)]), // Brother Kipp
        // Hurricos
        new(4, 190, 0x4260278B871962C9, "hurricos.orb1", [K(0, 68), "I found something shiny around here, too, but I've lost it again."]) { Asked = [K(0, 67)] }, // Amper the Electroll
        new(4, 107, 0x1CA520958E695920, "hurricos.orb1", [K(0, 18), "You found that shiny thing. It's yours."]) { Asked = [K(0, 17)] }, // Amper the Electroll
        new(4, 104, 0x6BBB97C3FCB3DC8C, "hurricos.orb1", ["Those ", K(46, 8), "are too fast for me."]), // Amper the Electroll
        new(4, 143, 0x0982BBEA61132E89, "hurricos.orb1", [K(0, 43), "thieves."]), // Amper the Electroll
        new(4, 120, 0x67081A81A6A01C54, Place, [K(0, 17), "Gear Grinders are making an awful racket around here..."]), // Spike the Electroll
        new(4, 110, 0x5875AA5501FAAEEE, "hurricos.orb2", [K(0, 11), "stopping by, Spyro. ", K(82, 13), "anything shiny you find."]) { Asked = [K(0, 11), "stopping by, Spyro."] }, // Spike the Electroll
        new(4, 187, 0x556B42D18F1D23A7, Place, ["Spyro, the ", K(52, 18), "stealing ", K(88, 35), "stopping them."]), // Kosmo the Electroll
        new(4, 152, 0xDFCB99F9D1D9FD88, Place, ["If a jump is too far, try a glide, then press } to hover at the end of it."]), // Kosmo the Electroll
        new(4, 151, 0x1272D2E134921DF6, "hurricos.orb3", [K(0, 32), K(80, 32), "gliding, ", K(139, 12)]), // Watt the Electroll
        new(4, 119, 0xEE55E67755A8A640, Place, [K(0, 47), "where you're going, ", K(61, 18), "it."]), // Watt the Electroll
        // Aquaria Towers
        new(5, 169, 0xF8D9C33C739BFE97, "aquariatowers.orb1", [K(0, 23), "been giving us lots of trouble. ", K(103, 0x0BE5ED32554CC472, 38, 32), "orbs. I think I saw one somewhere around here."]) { Asked = [K(0, 23), "been giving us lots of trouble. ", K(103, 0x0BE5ED32554CC472, 38, 32), "orbs. Ask around, somebody here may have one for you."] }, // King Flippy
        new(5, 148, 0x9355D3CEFB868722, "aquariatowers.orb1", [K(0, 7), "find that orb, it's yours."]) { Asked = ["Have a look around, Spyro. Somebody here may need your help."] }, // King Flippy
        new(5, 103, 0x0BE5ED32554CC472, "aquariatowers.orb1", [K(0, 31), "peace!"]), // King Flippy
        new(5, 82, 0x044D75EDFF8EA29B, "aquariatowers.orb1", ["Good luck, Spyro!"]), // King Flippy
        new(5, 197, 0xED24199B650A33DB, "aquariatowers.orb2", [K(0, 27), "see where he takes you. ", K(89, 72), "up."]), // Hunter
        new(5, 107, 0xB270B993E529C7C2, "aquariatowers.orb2", [K(0, 11), "That was some ride."]), // Hunter
        new(5, 121, 0x0C7265DFD7B3FDAB, "aquariatowers.orb3", [K(0, 63), "you."]), // Hunter
        new(5, 48, 0xBBF300C866C7DC14, "aquariatowers.orb3", [K(0, 9), "luck!"]), // Hunter
        new(5, 149, 0x4239C65EFE6607E0, "aquariatowers.talisman", [K(0, 50), "been giving us trouble! Somebody dropped our talisman around here, too."]), // Ripple the Seahorse
        new(5, 98, 0x202A59C79749547F, "aquariatowers.talisman", [K(24, 19), K(83, 9), "us, Spyro! Come back to ", K(65, 15), "any time."]), // Hoppo the Seahorse
        // Sunny Beach
        new(6, 131, 0x52BD1E548CE65347, "sunnybeach.talisman", [K(0, 41), "Our talisman got lost somewhere on the beach. ", K(41, 7), "find it, it's yours."]), // Prince Tortiss
        new(6, 181, 0x7FE52453F36FF4CC, "sunnybeach.talisman", ["Keep an eye on those ", K(4, 13), "for me, Spyro."]), // Prince Tortiss
        new(6, 62, 0x1F61561E21598B0D, Place, ["Some gates ", K(22, 40)]), // Prince Tortiss
        new(6, 82, 0xEB18037D29B011AD, Place, [K(0, 13), "a ", K(17, 8), "turtle, ", K(44, 17), "move."]), // Prince Tortiss
        new(6, 176, 0x7C0BD975266FD658, "sunnybeach.orb2", [K(0, 75), "But ", K(117, 20), "hungry."]), // Master Chef
        new(6, 101, 0xDDD32DBDF54A2DA1, "sunnybeach.orb2", [K(0, 67), "Go away..."]), // Master Chef
        new(6, 122, 0x7130A89BC839C5DD, "sunnybeach.orb3", ["Rats! ", K(59, 12), K(81, 38), "them."]), // Master Chef
        new(6, 105, 0xA98FDC1004F06834, "sunnybeach.orb2", [K(0, 67), "again."]), // Master Chef
        new(6, 118, 0x31D49A92F7331C7A, "sunnybeach.talisman", [K(0, 55), "now."]), // King Fromit
        new(6, 155, 0xF6B42EF5B58D2BAA, Place, [K(0, 15), "around here ", K(41, 55), "see him, stop him!"]), // Advisor Moppet
        new(6, 149, 0x027155DCB74F231C, Place, [K(0, 33), "around here ", K(62, 59), K(140, 9)]), // Advisor Moppet
        // Autumn Plains
        new(9, 164, 0xCEDFADFB2036A87F, Place, [K(0, 75), K(105, 59)]), // Moneybags
        new(9, 144, 0x53F223CD290EF064, Place, [K(0, 68), "climbing can get you, ", K(97, 47)]), // Moneybags
        new(9, 165, 0x9CC6D841FA41ED15, Place, [K(0, 41), "nearby. ", K(75, 90)]), // Elora
        new(9, 194, 0x0B0B581DF093C61D, Place, [K(0, 94), K(106, 88)]), // Elora
        new(9, 233, 0x7EE25CC6DF3BFD71, Place, [K(63, 19), "waiting for you. ", K(91, 142)]), // Elora
        new(9, 155, 0x36B259925B933D59, Place, [K(0, 13), "the way on ", K(23, 132)]), // Professor
        new(9, 179, 0xDC613FB889C12FAC, Place, [K(0, 24), K(29, 20), "a stuck ", K(54, 125)]), // Professor
        new(9, 185, 0x6EA29EA3A45BC567, Place, [K(0, 53), "the ", K(58, 127)]), // Moneybags
        // Skelos Badlands
        new(10, 210, 0x0BF46C00C7EA4D3A, "skelosbadlands.orb1", [K(0, 112), "We lost something shiny around here, too."]) { Asked = [K(0, 53), "Watch your tail out there!"] }, // Lumpy
        new(10, 99, 0x778D20E96E9453B7, "skelosbadlands.orb1", [K(0, 35), "lizards!"]) { Asked = ["Watch out for the lizards!"] }, // Lumpy
        new(10, 81, 0x1174F4DA4D05710C, "skelosbadlands.orb1", [K(0, 24), "May your journey go well!"]), // Lumpy
        new(10, 124, 0x166A2F2F02A7F613, "skelosbadlands.orb2", ["Uh-oh...those lizards are still around here somewhere..."]), // Lumpy
        new(10, 111, 0xA22376FF7276CA3A, "skelosbadlands.orb2", [K(0, 32), "Spyro!"]), // Lumpy
        // Crystal Glacier
        new(11, 157, 0xBAB0CE1CF41DE122, "crystalglacier.orb1", [K(0, 50), "Watch out for them, Spyro!"]), // Shaman Tik
        new(11, 264, 0x939603CED1AF0ADA, "crystalglacier.orb1", [K(0, 29), "around here, ", K(45, 8), "it's ", K(62, 14), K(88, 10), K(166, 98)]), // Shaman Tik
        new(11, 167, 0x38FCCA53422F0D3F, "crystalglacier.orb1", [K(0, 21), K(33, 11), K(48, 8), "or ", K(86, 10), "multiply!"]), // Shaman Tik
        new(11, 98, 0x3DDF66AD88E351C7, "crystalglacier.orb1", [K(0, 42), "Thank you, Spyro..."]), // Shaman Tik
        new(11, 165, 0xAFED610D57B46DAC, "crystalglacier.orb2", ["George, my snow leopard, is out catching fish today."]), // Shaman Tok
        new(11, 199, 0x60B0A8C5C6A93C49, "crystalglacier.orb2", ["George, my snow leopard, is out catching fish today."]), // Shaman Tok
        new(11, 168, 0x20C3667F32A53A1B, "crystalglacier.talisman", [K(0, 28), "caused us lots of trouble. Shaman Tuk lost his crystal somewhere around here. ", K(63, 8), "find it for us?"]), // Kludgie the Icebuilder
        new(11, 60, 0x88BEF1178F210CAF, Place, ["Watch out for those Ice Wizards!"]), // Kludgie the Icebuilder
        new(11, 48, 0x5CE4ACD413D0F42B, Place, ["Watch out for those Ice Wizards!"]), // Iggy the Icebuilder
        new(11, 64, 0xD2339F21C604ECDF, Place, [K(0, 8), "Spyro!"]), // Oggy the Icebuilder
        new(11, 167, 0xD28F15E963895B56, "crystalglacier.talisman", [K(0, 36), "been more careful with that snowball. Thanks for finding my crystal, Spyro."]), // Chief Shaman Tuk
        // Breeze Harbor
        new(12, 167, 0x80D99E9CD46439A6, "breezeharbor.talisman", ["We lost our talisman somewhere around here. ", K(0, 13), "find it, we'd be very grateful."]), // Beaky the Breezebuilder
        new(12, 153, 0x42A3564421F0AC16, "breezeharbor.talisman", [K(0, 11), "your help, ", K(38, 53), "Zephyr."]), // Squawk the Breezebuilder
        new(12, 220, 0x8BC9974DC676F082, "breezeharbor.orb1", [K(0, 66), "something shiny of mine is lost somewhere around here."]) { Asked = [K(0, 60), " again."] }, // Fisher the Breezebuilder
        new(12, 242, 0x74505E97664CE461, "breezeharbor.orb1", ["If you find that shiny thing, it's yours."]) { Asked = ["My machinery won't run today, I'm afraid."] }, // Fisher the Breezebuilder
        new(12, 125, 0xBC6543BAA24D9512, "breezeharbor.orb1", [K(0, 54), "machines."]), // Fisher the Breezebuilder
        new(12, 168, 0x7CA197FE8DCC5D86, "breezeharbor.orb1", ["My machinery is still broken, I'm afraid."]), // Fisher the Breezebuilder
        // Zephyr
        new(13, 202, 0x6AE62125BE3AD489, "zephyr.orb4", [K(0, 38), K(66, 109), "time."]), // Private Romeo
        new(13, 100, 0xE7DB578E82F5BF0E, "zephyr.orb4", ["Juliet, ", K(24, 8), "Someday we'll ", K(43, 57)]), // Private Romeo
        new(13, 103, 0xA5CDA7DD3CE3EF61, "zephyr.orb4", [K(0, 34), "Romeo."]), // Juliet
        new(13, 155, 0x9E43B7A5A893B1D4, "zephyr.orb3", [K(0, 14), "boy."]), // Professor
        new(13, 153, 0x73258CE8599206AC, "zephyr.orb3", [K(0, 81), K(97, 56)]), // Professor
        new(13, 207, 0x18D74A5AA8AA9BCF, "zephyr.orb3", [K(0, 167), "again."]), // Professor
        // Scorch
        new(15, 134, 0xC7450D105AE29584, "scorch.orb2", [K(0, 23), "trees ", K(28, 18), "Follow me."]), // Hunter
        new(15, 74, 0xEE25C0D2C34CD28F, "scorch.orb2", [K(0, 22), "Spyro."]), // Hunter
        // Shady Oasis
        new(16, 131, 0xE5F7844068A37810, "shadyoasis.talisman", [K(0, 38), "We lost our talisman somewhere around here. If you find it, it's yours."]), // Shorty the Hippo
        new(16, 55, 0x9B99EC6FA45127C9, Place, ["Those berry bushes are a long way off."]), // Shorty the Hippo
        new(16, 74, 0x65C0387F3167B2AF, "shadyoasis.talisman", ["Keep looking, Spyro! I'm sure that talisman is around here."]), // Shorty the Hippo
        new(16, 67, 0xBC5FFED582F764ED, Place, [K(0, 15), "look around for the way up."]), // Shorty the Hippo
        new(16, 54, 0xE2B77F2AADAB5B67, Place, [K(0, 10), "saw ", K(17, 16), "around here."]), // Shorty the Hippo
        new(16, 137, 0x60E66B31ADBCA453, "shadyoasis.talisman", [K(0, 19), "us, Spyro. ", K(50, 37), "You're a friend of all ", K(127, 10)]), // Shorty the Hippo
        new(16, 63, 0x21316D49DA85773A, Place, [K(0, 45), "friends around here."]), // Shorty the Hippo
        new(16, 149, 0xE602BD17E745526D, "shadyoasis.orb1", [K(0, 58), "A fairy left an orb with me, too, but I've lost it."]) { Asked = [K(0, 57)] }, // Bruno the Hippo
        new(16, 75, 0x446ADF0223154039, "shadyoasis.orb1", [K(0, 36), "left."]), // Bruno the Hippo
        new(16, 53, 0xBF38B562C7A53531, "shadyoasis.orb1", [K(0, 11), "Just one thief left..."]), // Bruno the Hippo
        new(16, 130, 0xE5525DB08AB05FB0, "shadyoasis.orb1", [K(0, 11), "helping us, Spyro. You found that orb the ", K(74, 11), "me? Keep it."]) { Asked = [K(0, 11), "helping us, Spyro."] }, // Bruno the Hippo
        new(16, 74, 0x3333CCE62A7609AA, "shadyoasis.orb1", ["Those ", K(27, 21), "hiding somewhere around here..."]), // Bruno the Hippo
        new(16, 96, 0x93B8D2831AED4960, "shadyoasis.orb2", [K(0, 19), "us, Spyro!"]), // Grundy the Hippo
        new(16, 117, 0x266B6AFD37A28845, "shadyoasis.orb2", [K(0, 55), "them!"]), // Grundy the Hippo
        new(16, 126, 0xB33CBE6D3E517114, Place, [K(0, 60), "we can't do anything ", K(94, 32)]), // Grundy the Hippo
        // Magma Cone
        new(17, 234, 0x085CA14DADE1558D, Place, [K(0, 11), "let's ", K(51, 47), K(103, 131)]), // Hunter
        new(17, 27, 0xAD15B7EFB1AAAD52, "magmacone.orb1", [K(0, 8), "win."]), // Hunter
        new(17, 119, 0x48DB830345552A6B, "magmacone.orb2", [K(0, 66), "games."]), // Hunter
        new(17, 149, 0xDB1A5A660D5177A2, "magmacone.orb2", [K(52, 97)]), // Hunter
        new(17, 194, 0x03C68E5CA8508FED, "magmacone.talisman", [K(0, 11), "coming to the party, ", K(43, 51), "here."]), // Bippo the Faun
        // Fracture Hills
        new(18, 61, 0x3B4BFE77A456675E, "fracturehills.orb2", [K(0, 20), "better!"]), // Hunter
        new(18, 132, 0x4E78CAD55B3BC0CB, "fracturehills.orb2", [K(0, 46), "me."]), // Alchemist
        // Winter Tundra
        new(21, 181, 0x72B78DA5D489CB2C, Place, [K(0, 65), "my Cloud Temples portal ", K(86, 37), K(132, 49)]), // Professor
        new(21, 121, 0x5A436C7F3ECAF1EF, Place, [K(0, 83), K(88, 33)]), // Professor
        new(21, 141, 0x614C0529D370085B, Place, [K(0, 36), "My other ", K(41, 43), K(94, 47)]), // Professor
        new(21, 137, 0xBCCF80F030029807, Place, [K(0, 50), "My ", K(55, 82)]), // Professor
        new(21, 178, 0x899646E9DB2A9A95, Place, [K(0, 55), "away. ", K(73, 68), "get you to him. ", K(150, 18), "reach Ripto."]), // Elora
        new(21, 141, 0x8A6DF3E2F85A91C1, Place, [K(0, 106), "luck!"]), // Elora
        new(21, 209, 0xAB7338DD4C2D6989, Place, [K(0, 33), "the portal, ", K(45, 164)]), // Moneybags
        // Mystic Marsh
        new(22, 178, 0xB8013D25C86A1967, "mysticmarsh.orb2", [K(0, 66), "my spark plugs, and I've lost something museum quality around here, too."]) { Asked = [K(0, 66), "my spark plugs!"] }, // Basil the Explorer
        new(22, 97, 0x21274AF44072B8AF, "mysticmarsh.orb2", [K(0, 49), "afraid."]), // Basil the Explorer
        new(22, 107, 0xD6138AFEA28C3D98, "mysticmarsh.orb2", ["Wahoo! You found it! ", K(67, 40)]) { Asked = ["Wahoo! My spark plugs are back!"] }, // Basil the Explorer
        // Cloud Temples
        new(23, 165, 0x3E0EDBF10002ACD9, Place, [K(0, 78), K(89, 76)]), // Alaric the Wizard
        new(23, 221, 0x95243E0478684438, "cloudtemples.orb1", [K(0, 101), "there."]), // Agent Zero
        new(23, 175, 0xD87B627ACD192F8B, "cloudtemples.orb1", [K(0, 10), "found ", K(76, 10), "decoder? ", K(52, 45), "all!"]), // Agent Zero
        new(23, 114, 0xF8792E2BC69767F4, "cloudtemples.orb1", ["My ", K(87, 0x742BE41E6AECD148, 59, 28)]), // Agent Zero
        new(23, 181, 0x427A826F4EA765A2, "cloudtemples.orb2", [K(0, 44), "trolls! ", K(128, 13), "trolls."]), // Murgen the Wizard
        new(23, 99, 0x1AACC5287A6376BA, "cloudtemples.orb2", [K(0, 42), "it."]), // Murgen the Wizard
        new(23, 143, 0xDD53D9421FE04493, Place, [K(0, 58), "not."]), // Murgen the Wizard
        new(23, 87, 0x742BE41E6AECD148, "cloudtemples.orb1", [K(0, 44), "around...my ", K(59, 28)]), // Agent Zero
        // Robotica Farms
        new(25, 181, 0x786962AB403993BA, "roboticafarms.orb3", [K(0, 62), "robots got in the way. Watch out for 'em."]), // Farmer Barleycorn
        new(25, 97, 0x719151A27FFDA46B, "roboticafarms.orb3", [K(0, 16), "work ", K(25, 10), "dragon."]), // Farmer Barleycorn
        // Metropolis
        new(26, 122, 0x6A99F830F249EA10, "metropolis.orb4", ["Those ", K(181, 0xA6161720F72FE358, 108, 26), "won't give up easily!"]), // Inventor Droid
        new(26, 122, 0xC744ABE363775FF2, "metropolis.orb4", [K(0, 67), "invention!"]), // Inventor Droid
        new(26, 168, 0xFDC20F021929ED64, Place, [K(0, 26), "everything around here needs ", K(47, 14), K(90, 9), "most of ", K(99, 56), "whack."]), // Maintenance Droid
        new(26, 107, 0x5079D056D135C5DF, Place, [K(0, 56), "something..."]), // Maintenance Droid
    ];
}
