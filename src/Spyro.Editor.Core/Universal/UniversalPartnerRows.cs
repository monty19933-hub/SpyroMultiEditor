using System.Buffers.Binary;

namespace Spyro.Editor.Core.Universal;

/// <summary>Creatures that name another object of their level by its row number and have no rule of their own
/// (<see cref="UniversalIndexedRows"/>): a Cannon Gnorc its cannon, a gnorc the one it stands with, a druid the platform it
/// lifts. In another level that number is some other object. Found 2026-12-23: a Cannon Gnorc in a random homeworld took a
/// dragon's pedestal for its cannon and gave it a movement it does not have, and the game stopped (0x8009131C).
/// <para>The links were read out of the 35 levels' own programs: every place where an object's program multiplies a word of
/// its data by the size of a row. Not among them: the flights, the bosses' levels, and the families with rules of their own.</para></summary>
public static class UniversalPartnerRows
{
    /// <summary>One such word: the creature's class, where the word is, and whether the program takes -1 for "nobody": it looks
    /// for it, and never writes to a partner without looking.</summary>
    public readonly record struct Word(int Class, int Offset, bool TakesNobody);

    public static readonly IReadOnlyDictionary<string, Word[]> Words = new Dictionary<string, Word[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["artisans"] = [new(0x012, 0x04, false), new(0x031, 0x08, false), new(0x072, 0x08, true), new(0x153, 0x10, true), new(0x153, 0x14, true)],
        ["darkhollow"] = [new(0x0A5, 0x28, false)],
        ["townsquare"] = [new(0x017, 0x40, false), new(0x18B, 0x10, false)],
        ["toasty"] = [new(0x13A, 0x20, false), new(0x13A, 0x28, true)],
        ["peacekeepers"] = [new(0x0D6, 0x44, false), new(0x0D6, 0x48, false), new(0x0D8, 0x44, false)],
        ["clifftown"] = [new(0x0DA, 0x08, true), new(0x0E5, 0x18, true), new(0x192, 0x00, false)],
        ["icecavern"] = [new(0x0CD, 0x00, false)],
        ["doctorshemp"] = [new(0x172, 0x28, true), new(0x172, 0x2C, true), new(0x173, 0x3C, true), new(0x174, 0x18, true)],
        ["magiccrafters"] = [new(0x10E, 0x08, false), new(0x11B, 0x18, false)],
        ["wizardpeak"] = [new(0x042, 0x0C, true), new(0x042, 0x10, false), new(0x11B, 0x18, false), new(0x11C, 0x0C, true), new(0x11D, 0x08, true)],
        ["blowhard"] = [new(0x11B, 0x18, false), new(0x1EF, 0x64, true), new(0x1F1, 0x30, false)],
        ["terracevillage"] = [new(0x023, 0x28, true), new(0x192, 0x00, false), new(0x1D2, 0x20, false), new(0x1D2, 0x24, false)],
        ["mistybog"] = [new(0x01C, 0x04, false), new(0x1D2, 0x20, false)],
        ["treetops"] = [new(0x064, 0x00, false), new(0x065, 0x00, true), new(0x125, 0x18, false), new(0x126, 0x18, false)],
        ["metalhead"] = [new(0x041, 0x1C, false), new(0x066, 0x00, false), new(0x066, 0x04, false), new(0x0AA, 0x00, true), new(0x0AA, 0x04, false), new(0x0AA, 0x7C, false)],
        ["dreamweavers"] = [new(0x07E, 0x44, false)],
        ["darkpassage"] = [new(0x032, 0x24, true), new(0x192, 0x00, false)],
        ["loftycastle"] = [new(0x128, 0x00, false), new(0x12A, 0x00, false)],
        ["hauntedtowers"] = [new(0x086, 0x38, false), new(0x086, 0x40, true), new(0x08E, 0x34, true)],
        ["jacques"] = [new(0x07E, 0x44, false)],
        ["gnorccove"] = [new(0x0C8, 0x00, false)],
    };

    /// <summary>The partners a row names: where, and which row.</summary>
    public static IReadOnlyList<(Word Word, int Row)> Of(UniversalLevelData source, UniversalRowTemplate t)
    {
        if (!Words.TryGetValue(t.SourceLevelKey, out var words)) return [];
        int rows = source.Scene().RowCount;
        List<(Word, int)> found = [];
        foreach (var word in words)
            if (word.Class == t.ClassId && word.Offset + 4 <= t.Properties.Length && !t.SourceRowIndices.Any(l => l.Offset == word.Offset)
                && !t.OwnRowIndexOffsets.Contains(word.Offset) && !t.InternalPointers.Any(l => l.Offset == word.Offset)
                && BinaryPrimitives.ReadInt32LittleEndian(t.Properties.AsSpan(word.Offset)) is int row and >= 0 && row < rows)
                found.Add((word, row));
        return found;
    }

    /// <summary>A creature that is nothing without the partner it names: a random level leaves it out.</summary>
    public static bool NeedsPartner(string? level, int classId) => string.Equals(level, "peacekeepers", StringComparison.OrdinalIgnoreCase) && classId == 0x0D6;

    /// <summary>Keeps a partner that came along (once, in the same linked group), or the level's own where the copy stands in
    /// its own level; else the word says nobody, or, where the program does not look for that, the creature itself.</summary>
    /// <param name="ownRowsStay">The level still has the original's objects at their rows.</param>
    public static UniversalRowTemplate Bind(UniversalRowTemplate t, UniversalMobyPlacement placement, IReadOnlyList<UniversalMobyPlacement> placements,
        UniversalLevelData source, string destinationKey, UniversalLevelData destination, bool ownRowsStay, IReadOnlySet<int> removed)
    {
        if (placement.SpecialId != null) return t;
        var partners = Of(source, t);
        if (partners.Count == 0) return t;
        byte[] props = t.Properties.ToArray();
        List<UniversalSourceRowIndex> links = [.. t.SourceRowIndices];
        List<int> own = [.. t.OwnRowIndexOffsets];
        foreach (var (word, row) in partners)
        {
            int kind = BinaryPrimitives.ReadUInt16LittleEndian(source.Row(row).AsSpan(0x36));
            int along = placements.Count(p => p.SpecialId == null && !p.Retired && p.SourceRowIndex == row
                && string.Equals(p.SourceLevelKey, t.SourceLevelKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(p.LinkGroupId ?? "", placement.LinkGroupId ?? "", StringComparison.Ordinal));
            if (along == 1) links.Add(new(word.Offset, row, kind));
            else if (ownRowsStay && string.Equals(destinationKey, t.SourceLevelKey, StringComparison.OrdinalIgnoreCase) && !removed.Contains(row)
                && row < destination.Scene().RowCount && BinaryPrimitives.ReadUInt16LittleEndian(destination.Row(row).AsSpan(0x36)) == kind) continue;
            else if (word.TakesNobody) BinaryPrimitives.WriteInt32LittleEndian(props.AsSpan(word.Offset), -1);
            else own.Add(word.Offset);
        }
        return t with { Properties = props, SourceRowIndices = links, OwnRowIndexOffsets = own };
    }
}
