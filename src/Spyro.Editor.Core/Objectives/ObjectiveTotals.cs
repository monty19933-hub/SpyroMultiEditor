using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

/// <summary>What a finished game holds of each kind of objective, as its executable and Gnasty's World say (the numbers the
/// inventory, 100% and the doorway to Gnasty's Loot use).</summary>
/// <param name="Dragons">Dragons in the game's 36 places (the inventory's table; a new world's are counted in its records).</param>
/// <param name="Eggs">Eggs: the egg thieves' and the Year of the Dragon eggs (the inventory's egg row).</param>
/// <param name="YotdEggs">Of them, Year of the Dragon eggs in the game's 36 places (listed in the inventory's column).</param>
/// <param name="Orbs">Spyro 2 orbs (the inventory's column).</param>
/// <param name="DragonflyEggs">Dragonfly eggs (the inventory's column).</param>
/// <param name="Treasure">The gems of the game's 36 places (Gnasty's Loot's 2,000 included).</param>
/// <param name="OrbsPerLevel">Orbs by level index (0-35).</param>
/// <param name="Divisor">What the completion percentage divides by (12,000 in the game's own).</param>
/// <param name="Goal">What the doorway to Gnasty's Loot asks for (null: a test this editor does not know).</param>
public sealed record ObjectiveTotalsReport(int Dragons, int Eggs, int Orbs, int DragonflyEggs, int Treasure,
    IReadOnlyList<int> OrbsPerLevel, int Divisor, ObjectiveEndGoal? Goal)
{
    public int YotdEggs { get; init; }
    /// <summary>The whole-game total of objectives: dragons + eggs + orbs (+ dragonfly eggs).</summary>
    public int WholeGame => Dragons + Eggs + Orbs + DragonflyEggs;

    public string Describe() =>
        $"This game holds {N(Dragons, "dragon")}, {N(Eggs, "egg")}{(YotdEggs > 0 ? $" ({YotdEggs} from Year of the Dragon)" : "")}, {N(Orbs, "orb")}{(DragonflyEggs > 0 ? $", {N(DragonflyEggs, "dragonfly egg")}" : "")} and {Treasure:N0} treasure " +
        $"({WholeGame} objectives in all); 100% is every one of them with 12,000 treasure; {(Goal ?? ObjectiveEndGoal.Everything).Describe()}.";

    private static string N(int count, string one) => $"{count} {one}{(count == 1 ? "" : "s")}";
}

public static class ObjectiveTotals
{
    /// <summary>The column's items: the counter's total and the orbs among them (by level index), from the executable.</summary>
    public static (int Total, int Orbs, int[] OrbsPerLevel) ReadColumn(ReadOnlySpan<byte> exe)
    {
        int at = (int)(UniversalEggProgress.CountAddress - UniversalExeBindings.ExeBase);
        int[] per = new int[36];
        // CountRoutine: la t0; la t1; addiu t2, zero, total; ...
        uint word = BinaryPrimitives.ReadUInt32LittleEndian(exe[(at + 16)..]);
        if ((word & 0xFFFF0000) != 0x240A0000) return (0, 0, per);
        int total = (int)(word & 0xFFFF);
        if (total < 1 || total > UniversalSpecialBehaviors.MaxDragonflyEggs) return (0, 0, per);
        byte[] expected = UniversalEggProgress.CountRoutine(total);
        if (!exe.Slice(at, expected.Length).SequenceEqual(expected)) return (0, 0, per);
        int orbs = 0;
        for (int i = 0; i < total; i++)
        {
            uint entry = BinaryPrimitives.ReadUInt32LittleEndian(exe[(int)(UniversalSpecialBehaviors.EggInventoryData - UniversalExeBindings.ExeBase + 4 * i)..]);
            if ((int)(entry >> 24) != ObjectiveCollectibles.OrbColumnColour) continue;
            orbs++;
            int level = (int)(entry >> 16 & 0xFF);
            if (level < per.Length) per[level]++;
        }
        return (total, orbs, per);
    }

    /// <summary>Every entry of the column's list when the other games' objectives are in it (the kind counter's length:
    /// its third instruction after the two address loads), else none.</summary>
    public static IReadOnlyList<uint> ColumnEntries(ReadOnlySpan<byte> exe)
    {
        int Off(uint a) => (int)(a - UniversalExeBindings.ExeBase);
        int kinds = BinaryPrimitives.ReadInt32LittleEndian(exe[Off(UniversalSpecialBehaviors.ObjectiveKindsAddress)..]);
        uint count = BinaryPrimitives.ReadUInt32LittleEndian(exe[(Off(UniversalSpecialBehaviors.ObjectiveCountKindAddress) + 16)..]);
        if (kinds is < 1 or > UniversalSpecialBehaviors.ObjectiveMaxKinds || (count & 0xFFFF0000) != 0x240A0000) return [];
        int n = (int)(count & 0xFFFF);
        if (n < 1 || n > UniversalSpecialBehaviors.MaxDragonflyEggs) return [];
        List<uint> result = [];
        for (int i = 0; i < n; i++)
        {
            uint e = BinaryPrimitives.ReadUInt32LittleEndian(exe[(Off(UniversalSpecialBehaviors.EggInventoryData) + 4 * i)..]);
            if (!ObjectiveCollectibles.IsColumnMark((int)(e >> 24))) return [];
            result.Add(e);
        }
        return result;
    }

    public static ObjectiveTotalsReport Read(byte[] exe, byte[] gnastysWorldOverlay)
    {
        var (column, orbs, perLevel) = ReadColumn(exe);
        var dragons = NativeDragonTotals.Read(exe, gnastysWorldOverlay);
        var eggs = NativeEggTotals.Read(exe, gnastysWorldOverlay);
        int treasure = 0;
        for (int i = 0; i < 36; i++)
            treasure += BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan((int)(UniversalMobyComposer.TreasureTableAddress - UniversalExeBindings.ExeBase) + 2 * i));
        return new(dragons.PerLevel.Sum(b => b), eggs.Row, orbs, column - orbs, treasure, perLevel, dragons.Divisor, ObjectiveEndGoals.Read(gnastysWorldOverlay))
            { YotdEggs = ColumnEntries(exe).Count(e => e >> 24 == ObjectiveCollectibles.EggColumnColour) };
    }

    /// <summary>The totals of a finished game image (read only).</summary>
    public static ObjectiveTotalsReport Read(string imagePath)
    {
        var image = UniversalDiscImage.Read(imagePath);
        return Read(image.Exe, image.EntryBytes(NativeEggTotals.OverlayEntry(ObjectiveEndGoals.GnastysWorldIndex)));
    }
}
