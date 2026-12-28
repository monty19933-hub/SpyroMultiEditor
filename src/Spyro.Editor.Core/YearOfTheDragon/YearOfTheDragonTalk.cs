using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A line said in other words on a new ground: its level, the release's line (known by its length in bytes and the hash of
/// its bytes, <see cref="Spyro2Talk.Hash"/>: the editor holds none of the game's words), the egg whose task it is about (null: it points at
/// a place of the old ground, whatever became of the eggs), and the new words: <see cref="Keep"/> bytes of the line itself, our own
/// <see cref="Words"/>, and the line again from <see cref="From"/> (-1: no more of it).</summary>
internal sealed record YotdTalkRewrite(int Level, int Length, ulong Hash, int? Egg, int Keep, string Words, int From = -1);

/// <summary>What the people of a Year of the Dragon level say on a new ground, as <see cref="Spyro2Talk"/> has it for Spyro 2: a line that
/// points at something the old ground had (the ice across Icy Peak's path, Bamboo Terrace's drawbridge, Frozen Altars' laser, Frederico's
/// whirlwind) says something in the same person's way instead. Everything else stays: the greetings, the lessons, the story, and lines about
/// things that come along (Spooky Swamp's tea lamps can still be lit). Only the words change, in the line's own bytes.
/// <para>The game plays a recording by the speaker's number and the line's (0x800507A0): word 3 of a level's code points at a table, 12
/// bytes each, that 0xFF ends. A changed line's recording would say the old words, so its place in the table gets a number nobody has. The
/// table stands behind the class table, outside what the game adds up (<see cref="YearOfTheDragonExport.CheckCode"/>).</para></summary>
internal static class YearOfTheDragonTalk
{
    /// <summary>The number of a recording nobody asks for (<see cref="YearOfTheDragonTaskProgram.NoRecording"/> is the number of somebody who
    /// has none).</summary>
    internal const byte Muted = 0xFD;
    private const int RecordingsWord = 0x0C, RecordingBytes = 12;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    /// <summary>A person's line: their object, their number, the line's place among theirs, where it lies, its head (its length first) and
    /// how many bytes its words take.</summary>
    internal sealed record Line(int Object, byte Speaker, int Number, int At, int Head, int Room);

    /// <summary>Every line of the people of a main area's object file.</summary>
    internal static List<Line> Lines(byte[] logic, string name)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        int records = file.Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8;
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int end = ownAt + ownLength;
        List<Line> lines = [];
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int own = I32(logic, records + i * YotdAreaObject.RecordBytes);
            if (YearOfTheDragonTalkGround.Front(logic, records + i * YotdAreaObject.RecordBytes, ownAt, end) is null) continue;
            for (int k = 0; k <= Math.Min(logic[own + 3], (byte)11) && own + YearOfTheDragonTaskProgram.LinesAt + 4 * k + 4 <= end; k++)
            {
                int at = I32(logic, own + YearOfTheDragonTaskProgram.LinesAt + 4 * k);
                if (at <= ownAt || at + 1 >= end || logic[at] is < 1 or > 40 || at + logic[at] >= end) break;
                int from = at + logic[at], length = logic.AsSpan(from, end - from).IndexOf((byte)0);
                if (length < 0) break;
                lines.Add(new(i, logic[own], k, at, logic[at], length));
            }
        }
        return lines;
    }

    /// <summary>The new words of a line (its bytes <paramref name="old"/>), never longer than it.</summary>
    internal static byte[] Said(YotdTalkRewrite rewrite, ReadOnlySpan<byte> old, string name)
    {
        byte[] said = [.. old[..rewrite.Keep], .. Encoding.Latin1.GetBytes(rewrite.Words), .. rewrite.From < 0 ? [] : old[rewrite.From..]];
        return said.Length <= old.Length ? said : throw new InvalidDataException($"{name}: new words are longer than the line's room ({said.Length} of {old.Length} bytes).");
    }

    /// <summary>A main area's object file and the level's code with the lines a new ground has say their new words; the same arrays when none
    /// do. <paramref name="eggs"/>: the eggs whose own task stayed behind with the old ground.</summary>
    internal static (byte[] Logic, byte[] Overlay, int Changed) Apply(int level, string name, byte[] logic, byte[] overlay, IReadOnlySet<int> eggs, IReadOnlyList<YotdTalkRewrite>? table = null)
    {
        var rewrites = (table ?? Table).Where(r => r.Level == level && (r.Egg is not int egg || eggs.Contains(egg))).ToList();
        if (rewrites.Count == 0) return (logic, overlay, 0);
        byte[]? words = null, code = null;
        HashSet<int> done = [];
        foreach (var line in Lines(logic, name))
        {
            var old = logic.AsSpan(line.At + line.Head, line.Room);
            ulong hash = Spyro2Talk.Hash(old);
            if (rewrites.Find(r => r.Length == line.Room && r.Hash == hash) is not { } rewrite) continue;
            if (done.Add(line.At))
            {
                words ??= (byte[])logic.Clone();
                var room = words.AsSpan(line.At + line.Head, line.Room);
                room.Clear();
                Said(rewrite, old, name).CopyTo(room);
            }
            code ??= (byte[])overlay.Clone();
            Mute(code, line.Speaker, line.Number);
        }
        return (words ?? logic, code ?? overlay, done.Count);
    }

    /// <summary>A level's recordings: whose and which line, and where that word lies in the level's code (stored scrambled with the word at
    /// +4, as the class table in front of it is).</summary>
    internal static IEnumerable<(byte Speaker, byte Line, int At)> Recordings(byte[] overlay)
    {
        if (overlay.Length < 0x40) yield break;
        uint end = (uint)I32(overlay, 4);
        long at = (uint)I32(overlay, RecordingsWord) - (long)YearOfTheDragonForeignWriter.OverlayBase;
        if (at < YearOfTheDragonForeignWriter.XorStart || (at & 3) != 0) yield break;
        for (; at + RecordingBytes <= overlay.Length && YearOfTheDragonForeignWriter.OverlayBase + at + RecordingBytes <= end; at += RecordingBytes)
        {
            uint word = (uint)I32(overlay, (int)at) ^ end;
            if ((byte)word == 0xFF) yield break;
            yield return ((byte)word, (byte)(word >> 8), (int)at);
        }
    }

    /// <summary>Takes the recording of a speaker's line out of a level's table.</summary>
    internal static void Mute(byte[] overlay, byte speaker, int line)
    {
        foreach (var r in Recordings(overlay).Where(r => r.Speaker == speaker && r.Line == line).ToList()) overlay[r.At] ^= (byte)(speaker ^ Muted);
    }

    /// <summary>A written level with a new ground, its people's words fitting it.</summary>
    internal static YotdLevelWriteResult Write(YearOfTheDragonLevel level, byte[] releaseOverlay, YotdLevelWriteResult result, YotdNewGround ground)
    {
        HashSet<int> eggs = [.. (ground.TaskEggs ?? []).Where(r => r.Length > 0).Select(r => r[0]), .. (ground.Tasks ?? []).Select(t => t.Orb)];
        var subfiles = YearOfTheDragonAreaData.Subfiles(result.Entry, level.Name);
        var (offset, size) = subfiles[new YearOfTheDragonArea(level, 0).LogicSubfile];
        var (logic, overlay, changed) = Apply(level.Index, level.Name, result.Entry.AsSpan(offset, size).ToArray(), result.Overlay ?? releaseOverlay, eggs);
        if (changed == 0) return result;
        byte[] entry = (byte[])result.Entry.Clone();
        logic.CopyTo(entry, offset);
        return result with { Entry = entry, Overlay = overlay };
    }

    /// <summary>The lines said in other words on a new ground (measured on the USA Rev 1 disc, 2026-12-28).</summary>
    internal static IReadOnlyList<YotdTalkRewrite> Table { get; } =
    [
        // Cloud Spires
        new(2, 82, 0x47D524808BE85E2D, 0, 0, "Rhynocs everywhere, and not a rainbow in sight. Keep your eyes open, Spyro!"), // Nimbus
        new(2, 145, 0x70FE5DB712D9F002, null, 44, "I'd glide around all day long. ", 78), // Cirrus
        new(2, 83, 0xADB8F8C47AF88617, 0, 0, "Oh, hello there! I was counting clouds again. I keep losing my place."), // Fluffy
        // Seashell Shore
        new(4, 260, 0x151489035A33CE02, 0, 213, "."), // Sebastian the Seal
        new(4, 128, 0x437063DB63F932FE, 0, 0, "The rhynocs have hidden things all over the place, but I bet you're clever enough to find them."), // Sebastian the Seal
        // Icy Peak
        new(10, 63, 0x80E0068C2666819A, 0, 0, "Lovely day for ice fishing, wouldn't you say?"), // Doug
        new(10, 122, 0xF409916F06AAB991, 0, 55, "but with all these rhynocs about, I'd rather stay right here."), // Bob
        new(10, 140, 0x53467F087F2D2EB1, 0, 0, "You look like a dragon who knows what he's doing. If those rhynocs get too close, give them a good roasting for me."), // Bob
        new(10, 126, 0x8ADD57B3FCCC9F0A, 0, 0, "Come back any time, Spyro. I'll be here until it gets warmer. It never gets warmer."), // Bob
        // Enchanted Towers
        new(11, 112, 0x76DFAC2D65FFD0E5, 0, 21, "big plans for this place, ", 64), // Pablo
        // Bamboo Terrace
        new(13, 90, 0x68B5D40995421CAE, 0, 31, "we'd have all this bamboo in by supper."), // Lei
        new(13, 72, 0x5CCCB89E8449EB25, 0, 0, "If you see Li, please say that I am quite all right."), // Chi Chi
        new(13, 77, 0x968F99142910813C, 0, 0, "If you see Chi Chi, please say that I am quite all right."), // Li
        new(13, 106, 0x3C6B610668981154, 0, 0, "All this running is hard work, but as soon as ", 51), // Chi Chi
        new(13, 115, 0x2C58DFC5EC5CE8B7, 0, 0, "We would gladly offer you some tea, ", 56), // Feng
        new(13, 110, 0x485A22267C206155, 0, 0, "If you could keep the rhynocs away from Chi Chi and Li, we would all be most grateful."), // Ling Ling
        // Frozen Altars
        new(19, 100, 0x0F088204E30E557D, 0, 0, "What if you tried your breath on those snowmen? ", 55), // Ernest
        new(19, 237, 0x0EB84EBCB64FAFB8, 0, 117, " If you see a rhynoc, would you chase it away for us?"), // Alex
        new(19, 61, 0xB567F241892EB308, 0, 0, "Maybe a good snowball fight would cheer us up."), // Alex
        // Lost Fleet
        new(20, 99, 0xB5D0AF5C7EBA0232, null, 24, "round here somewheres... Keep yer eyes peeled, li'l dragon!"), // Crazy Ed
        new(20, 88, 0x8E3BD6A205ECB528, null, 0, "Nope, not here neither! Me memory ain't what it used tuh be."), // Crazy Ed
        // Fireworks Factory
        new(21, 126, 0xFEA92C1E7912EB10, 0, 0, "You go on ahead, Spywo, and watch out for wockets! ", 86), // Greta
        new(21, 118, 0x1C43C0AEC78F267D, 0, 0, "Still no sign of Handel. If you find anything that bewongs to the pwofessor, bwing it here!"), // Greta
        // Crystal Islands
        new(28, 119, 0xE5D26B424E9DF662, null, 46, "Keep your eyes on my left hand, not on my right... ", 107), // The Fantastic Frederico
        new(28, 93, 0xC6C9B52362FFA3D1, null, 30, ". Come back when it's finished!"), // The Fantastic Frederico
        new(28, 89, 0x175291C93EFE8C04, null, 48, "! Nothing has blown up for ages."), // The Great Zamboni
    ];
}
