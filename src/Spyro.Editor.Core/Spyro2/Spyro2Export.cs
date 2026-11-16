using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Options for <see cref="Spyro2Export.Build"/>.</summary>
public sealed record Spyro2ExportOptions
{
    /// <summary>Let a level's gems add up to something other than the release's total. The game counts a level as
    /// complete (and the game's 10,000) only at exactly its release total, kept in its code; off by default.</summary>
    public bool AllowGemTotalChange { get; init; }

    /// <summary>The user's Spyro the Dragon (USA) disc, for levels holding objects from it (<see cref="Spyro2Spyro1Import"/>).</summary>
    public Universal.UniversalSourceLibrary? Spyro1 { get; init; }
}

/// <summary>One level as written.</summary>
public sealed record Spyro2ExportLevel(Spyro2Level Level, int PlacedObjects, int AddedObjects, int RemovedObjects, int Gems,
    int ReleaseGems, int DynamicSlots, int MemoryGrowth, int MemoryRoom, int EntryBytes, int ReleaseEntryBytes);

/// <summary>What <see cref="Spyro2Export.Build"/> wrote.</summary>
public sealed record Spyro2ExportResult(string BinPath, string CuePath, IReadOnlyList<Spyro2ExportLevel> Levels, int WadBytes,
    int ReleaseWadBytes, int SectorsWritten)
{
    /// <summary>Sectors the WAD may still grow by before SPEECH.STR.</summary>
    public int WadRoomSectors { get; init; }
}

/// <summary>Builds a playable Spyro 2: Ripto's Rage! (USA) disc image from the user's disc and the editor's
/// <see cref="Spyro2Edits"/>:
/// <list type="bullet">
/// <item>each edited level's data entry is rewritten by <see cref="Spyro2LevelWriter"/>; every other WAD entry is kept
/// byte for byte;</item>
/// <item>WAD.WAD keeps its place (sector 500: the executable reads its 197-entry table from there at boot,
/// 0x80011B70, and finds every entry through that table) and its order; entries after a level that grew move up, and the
/// table says where. It may grow into the unused sectors before SPEECH.STR (sector 90,000; 3,116 sectors,
/// 6.4 MB);</item>
/// <item>only sectors whose contents change are written, as Mode 2 Form 1 with fresh EDC and ECC; the ISO directory
/// gives WAD.WAD's new size. With no edits the image is the source image, byte for byte.</item>
/// </list>
/// The source disc is only read. Refusals are <see cref="InvalidDataException"/>s in words for the user.</summary>
public static class Spyro2Export
{
    public const int WadLba = 500, RawSector = 2352, UserOffset = 24, User = 2048;

    /// <summary>The problems Build would refuse with, without writing anything (empty: buildable).</summary>
    public static IReadOnlyList<string> Check(Spyro2Disc disc, Spyro2Edits edits, Spyro2ExportOptions? options = null)
    {
        List<string> problems = [];
        foreach (var level in Spyro2Levels.Read(disc))
        {
            var levelEdits = Spyro2LookWriter.Find(edits, level);
            if (levelEdits is null) continue;
            try { _ = WriteLevel(disc, level, levelEdits, options ?? new()); }
            catch (InvalidDataException e) { problems.Add(e.Message); }
        }
        problems.AddRange(Spyro2LookWriter.Check(disc, edits));
        return problems;
    }

    /// <summary>Writes the edited image to <paramref name="outputBin"/> and a .cue beside it. Refuses an output path
    /// that is the source image.</summary>
    public static Spyro2ExportResult Build(string sourceDisc, Spyro2Edits edits, string outputBin, Spyro2ExportOptions? options = null)
    {
        options ??= new();
        string source = Path.GetFullPath(sourceDisc), output = Path.GetFullPath(outputBin);
        if (string.Equals(source, output, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a new file for the built game; the editor never writes to your Spyro 2 disc.");
        if (!output.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The built game must be saved as a .bin file (a .cue is written beside it).");
        var disc = new Spyro2Disc(source);
        var levels = Spyro2Levels.Read(disc);

        // Rewrite the edited levels' data entries.
        Dictionary<int, byte[]> replaced = [];
        List<Spyro2ExportLevel> written = [];
        foreach (var level in levels)
        {
            var levelEdits = Spyro2LookWriter.Find(edits, level);
            if (levelEdits is null) continue;
            var r = WriteLevel(disc, level, levelEdits, options);
            replaced[level.DataEntry] = r.Entry;
            if (r.Overlay is { } code) replaced[level.OverlayEntry] = code;
            written.Add(new(level, r.PlacedObjects, r.AddedObjects, r.RemovedObjects, r.Gems, r.ReleaseGems, r.DynamicSlots,
                r.MemoryGrowth, r.MemoryRoom, r.Entry.Length, disc.WadEntrySize(level.DataEntry)));
        }
        foreach (var (index, bytes) in Spyro2LookWriter.OtherEntries(disc, edits)) replaced[index] = bytes;

        // The WAD: entries in order, each at the next 2,048-byte boundary (as the release lays them out). Only what
        // changes is written: the table sector when a size or place changes, then every entry from the first one that
        // changes or moves.
        using var input = File.OpenRead(source);
        var layout = DiscImage.DetectLayout(input);
        var (wadLba, wadSize, rootRecord, nextLba) = Locate(input, layout);
        if (wadLba != WadLba) throw new InvalidDataException("This Spyro 2 disc's WAD.WAD is not where the game reads it.");
        byte[] head = DiscImage.ReadFileBytes(input, layout, wadLba, 0, User);
        var old = Table(head);
        var sizes = old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size).ToArray();
        var table = Layout(old, sizes);
        int newSize = table.Where(e => e.Size > 0).Select(e => e.Offset + Align(e.Size)).DefaultIfEmpty(old.Where(e => e.Size > 0).Min(e => e.Offset)).Max();
        // Levels that shrink (a new ground smaller than the level's own) leave the WAD's end where it was: the entries
        // after them move up, and the sectors after the last one keep the release's bytes, which the game never reads (it
        // finds every entry through the table); the file keeps its size and its end-of-file mark.
        if (newSize < wadSize) newSize = wadSize;
        int sectors = (newSize + User - 1) / User, oldSectors = (wadSize + User - 1) / User;
        if (wadLba + sectors > nextLba)
            throw new InvalidDataException($"The edited levels need {(newSize - wadSize) / 1024:N0} KB more disc space than the {((long)(nextLba - wadLba) * User - wadSize) / 1024:N0} KB free before the game's speech and music.");

        string? folder = Path.GetDirectoryName(output);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = output + ".part";
        File.Copy(source, temp, overwrite: true);
        int changed = 0;
        try
        {
            using (var fs = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                byte[] raw = new byte[RawSector];
                // Writes one 2,048-byte sector of the WAD unless it already holds exactly that.
                void Put(int sector, ReadOnlySpan<byte> user)
                {
                    byte sub = (byte)(sector == sectors - 1 ? 0x89 : 0x08);
                    fs.Position = (long)(wadLba + sector) * RawSector;
                    fs.ReadExactly(raw);
                    if (sector < oldSectors && raw.AsSpan(UserOffset, User).SequenceEqual(user) && raw[16] == 0 && raw[17] == 0 && raw[18] == sub && raw[19] == 0 && raw.AsSpan(16, 4).SequenceEqual(raw.AsSpan(20, 4))) return;
                    WriteSector(fs, wadLba + sector, user, sub);
                    changed++;
                }
                byte[] newHead = (byte[])head.Clone();
                for (int i = 0; i < Spyro2Disc.WadEntries; i++)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(newHead.AsSpan(8 * i), table[i].Offset);
                    BinaryPrimitives.WriteInt32LittleEndian(newHead.AsSpan(8 * i + 4), table[i].Size);
                }
                int firstEntrySector = old.Where(e => e.Size > 0).Min(e => e.Offset) / User;
                for (int k = 0; k < firstEntrySector; k++)
                    Put(k, k == 0 ? newHead : DiscImage.ReadFileBytes(input, layout, wadLba + k, 0, User));
                int first = Enumerable.Range(0, Spyro2Disc.WadEntries).FirstOrDefault(i => replaced.ContainsKey(i) || table[i] != old[i], -1);
                byte[] user = new byte[User];
                for (int i = first; i >= 0 && i < Spyro2Disc.WadEntries; i++)
                {
                    if (table[i].Size == 0) continue;
                    byte[] data = replaced.TryGetValue(i, out var r) ? r : DiscImage.ReadFileBytes(input, layout, wadLba, old[i].Offset, old[i].Size);
                    for (int at = 0; at < data.Length; at += User)
                    {
                        Array.Clear(user);
                        data.AsSpan(at, Math.Min(User, data.Length - at)).CopyTo(user);
                        Put((table[i].Offset + at) / User, user);
                    }
                }
                // The release's last WAD sector loses its end-of-file mark when the WAD grew past it.
                if (sectors > oldSectors && first < 0) throw new InvalidOperationException("The WAD grew without a changed entry.");
                if (newSize != wadSize) { PatchSize(fs, rootRecord, newSize); changed++; }
                changed += Spyro2LookWriter.WriteExecutable(fs, disc, edits);
            }
            File.Move(temp, output, overwrite: true);
        }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { }
            throw;
        }
        string cue = Path.ChangeExtension(output, ".cue");
        File.WriteAllText(cue, $"FILE \"{Path.GetFileName(output)}\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n", DiscCueSheet.TextEncoding);
        return new(output, cue, written, newSize, wadSize, changed) { WadRoomSectors = nextLba - wadLba - sectors };
    }

    private static (int Offset, int Size)[] Table(byte[] head) =>
        [.. Enumerable.Range(0, Spyro2Disc.WadEntries).Select(i => (BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8 * i)), BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8 * i + 4))))];

    /// <summary>Where each entry goes: in index order from the first entry's offset, each starting on a 2,048-byte
    /// boundary; an empty entry takes the offset of the one after it (as the release has them).</summary>
    private static (int Offset, int Size)[] Layout((int Offset, int Size)[] old, int[] sizes)
    {
        var table = new (int Offset, int Size)[old.Length];
        long at = old.Where(e => e.Size > 0).Min(e => e.Offset);
        for (int i = 0; i < old.Length; i++)
        {
            if (at > int.MaxValue) throw new InvalidDataException("The edited WAD would be too large.");
            table[i] = ((int)at, sizes[i]);
            at += Align(sizes[i]);
        }
        return table;
    }

    /// <summary>The level as it reads with the edits written (objects, removed ones marked <see cref="Spyro2Object.Removed"/>,
    /// copies after the placed ones, the start), and what writing it costs. Every check but the gem total applies (an
    /// unbalanced total is reported by <see cref="Check"/> and refused by <see cref="Build"/>).</summary>
    public static (Spyro2LevelData Level, Spyro2LevelWriteResult Write) Preview(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits)
    {
        var result = WriteLevel(disc, level, edits, new Spyro2ExportOptions { AllowGemTotalChange = true });
        return (Spyro2LevelData.Parse(level, result.Entry), result);
    }

    /// <summary>A level's edits written into its data entry, with every check.</summary>
    internal static Spyro2LevelWriteResult WriteLevel(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Spyro2ExportOptions options)
    {
        byte[] entry = Spyro2LookWriter.Entry(disc, level, edits);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
        var result = Spyro2Spyro1Import.Write(disc, Spyro2ObjectImport.Write(disc, Spyro2LevelWriter.Apply(level, entry, edits, room), edits), edits, options.Spyro1);
        // This level's colours last, so kinds brought from other levels can be given one too.
        var colours = Spyro2CreatureColours.Colours(edits.Look);
        if (colours.Count > 0) result = result with { Entry = Spyro2CreatureColours.Apply(result.Entry, level.Name, colours) };
        CheckGems(result, options);
        return result;
    }

    /// <summary>Refuses a level whose gems no longer add up to the release's total (unless the options allow it).</summary>
    public static void CheckGems(Spyro2LevelWriteResult result, Spyro2ExportOptions? options = null)
    {
        if (options?.AllowGemTotalChange == true || result.Gems == result.ReleaseGems) return;
        string name = result.Level.Name;
        throw new InvalidDataException(result.ReleaseGems == 0
            ? $"{name}'s gems would add up to {result.Gems}, but the game expects none there: take out the gems added to it."
            : $"{name}'s gems would add up to {result.Gems}, not {result.ReleaseGems}. The game counts a level as finished (and the game's 10,000 gems) only at exactly {result.ReleaseGems}: change gem values, or add or take out gems, until they add up to {result.ReleaseGems} (now {(result.Gems < result.ReleaseGems ? $"{result.ReleaseGems - result.Gems} short" : $"{result.Gems - result.ReleaseGems} too many")}).");
    }

    /// <summary>WAD.WAD rebuilt: the same 2,048-byte table sector (with the entries' new offsets and sizes), then the
    /// entries in order, each starting on a 2,048-byte boundary; an empty entry takes the offset of the one after it.
    /// Unchanged entries come out byte for byte, and with no replacements the WAD is the release's.</summary>
    internal static byte[] RebuildWad(byte[] wad, IReadOnlyDictionary<int, byte[]> replaced)
    {
        var old = Table(wad);
        var table = Layout(old, [.. old.Select((e, i) => replaced.TryGetValue(i, out var r) ? r.Length : e.Size)]);
        int first = old.Where(e => e.Size > 0).Min(e => e.Offset);
        long total = table.Where(e => e.Size > 0).Select(e => (long)e.Offset + Align(e.Size)).DefaultIfEmpty(first).Max();
        byte[] result = new byte[total];
        wad.AsSpan(0, first).CopyTo(result);
        for (int i = 0; i < old.Length; i++)
        {
            ReadOnlySpan<byte> data = replaced.TryGetValue(i, out var r) ? r : wad.AsSpan(old[i].Offset, old[i].Size);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * i), table[i].Offset);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * i + 4), table[i].Size);
            data.CopyTo(result.AsSpan(table[i].Offset));
        }
        return result;
    }

    private static int Align(int n) => (n + User - 1) / User * User;

    /// <summary>WAD.WAD's first sector and size, where its ISO directory record lies (byte offset in the user data of
    /// the directory's sectors, as lba x 2048 + offset), and the first sector of the next file on the disc.</summary>
    private static (int Lba, int Size, long Record, int NextLba) Locate(Stream fs, DiscLayout layout)
    {
        byte[] pvd = DiscImage.ReadFileBytes(fs, layout, 16, 0, User);
        int rootLba = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(156 + 2)), rootLength = BinaryPrimitives.ReadInt32LittleEndian(pvd.AsSpan(156 + 10));
        if (rootLength is <= 0 or > 0x10000) throw new InvalidDataException("This is not the Spyro 2: Ripto's Rage! (USA) disc (SCUS-94425).");
        byte[] root = DiscImage.ReadFileBytes(fs, layout, rootLba, 0, rootLength);
        (int Lba, int Size, long Record)? wad = null;
        List<int> starts = [];
        for (int o = 0; o < root.Length;)
        {
            int length = root[o];
            if (length == 0) { o = (o / User + 1) * User; continue; }
            if (length < 34 || o + length > root.Length) break;
            int lba = BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 2)), size = BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 10));
            string name = Encoding.Latin1.GetString(root, o + 33, root[o + 32]).Split(';')[0];
            if (name.Equals("WAD.WAD", StringComparison.OrdinalIgnoreCase)) wad = (lba, size, (long)rootLba * User + o);
            if (root[o + 32] > 1 || root[o + 33] > 1) starts.Add(lba);
            o += length;
        }
        if (wad is not { } w) throw new InvalidDataException("WAD.WAD is missing from the Spyro 2: Ripto's Rage! disc.");
        int next = starts.Where(s => s > w.Lba).DefaultIfEmpty(int.MaxValue).Min();
        if (next == int.MaxValue) throw new InvalidDataException("This Spyro 2 disc has no file after WAD.WAD; it is not laid out as the release.");
        return (w.Lba, w.Size, w.Record, next);
    }

    private static void WriteSector(FileStream fs, int lba, ReadOnlySpan<byte> user, byte subMode)
    {
        byte[] s = new byte[RawSector];
        for (int k = 1; k < 11; k++) s[k] = 0xFF;
        int abs = lba + 150;
        s[12] = Bcd(abs / 75 / 60); s[13] = Bcd(abs / 75 % 60); s[14] = Bcd(abs % 75); s[15] = 2;
        s[18] = subMode; s[22] = subMode;
        user.CopyTo(s.AsSpan(UserOffset));
        UniversalDiscImage.Mode2Form1.Finish(s);
        fs.Position = (long)lba * RawSector;
        fs.Write(s);
    }

    private static byte Bcd(int v) => (byte)(((v / 10) << 4) | (v % 10));

    private static void PatchSize(FileStream fs, long record, int size)
    {
        int lba = (int)(record / User), at = (int)(record % User) + 10;
        byte[] raw = new byte[RawSector];
        fs.Position = (long)lba * RawSector;
        fs.ReadExactly(raw);
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(UserOffset + at), size);
        BinaryPrimitives.WriteInt32BigEndian(raw.AsSpan(UserOffset + at + 4), size);
        UniversalDiscImage.Mode2Form1.Finish(raw);
        fs.Position = (long)lba * RawSector;
        fs.Write(raw);
    }
}
