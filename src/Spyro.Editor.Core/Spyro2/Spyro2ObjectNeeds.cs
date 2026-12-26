using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a few Spyro 2 objects need from their own level that does not come along when they are brought into another
/// one, and without which the game stops:
/// <list type="bullet">
/// <item>a move of Spyro's. A level stores only the moves its own objects ask for (its model list's slot 0,
/// <see cref="SinkProgram.Pieces"/>), and the game reads a missing one from an address that is no memory;</item>
/// <item>the level's numbered object lists (the object file's block 10, whose table the game keeps at 0x800670E0). Some code
/// reads "list 2" of whatever level it runs in. Past the last list there are the lists' own numbers, which are no address,
/// and after them nothing (zeros).</item>
/// </list>
/// Only kinds that get there in ordinary play are listed, each played in a level without what it needs. Kinds that need a
/// partner or a task for it are not: they stay allowed.</summary>
internal static class Spyro2ObjectNeeds
{
    /// <summary>A kind of its own level: Spyro's move (state) it puts him in and the highest numbered list its code reads
    /// (-1: none), and whether it does without that list where there is nothing at all in its place.</summary>
    internal readonly record struct Need(int Level, int Class, int Move, int List, bool NothingIsFine = false);

    internal static readonly IReadOnlyList<Need> All =
    [
        new(4, 52, 53, 2),      // Hurricos' Lightning orb
        new(4, 92, -1, 1),      // Hurricos
        new(10, 98, -1, 5),     // Skelos Badlands' Skull-masked warrior (takes every object of list 5 away, wherever it leads)
        new(11, 198, -1, 7, NothingIsFine: true), // Crystal Glacier's Skull-masked warrior
        new(12, 371, 29, -1),   // Breeze Harbor
        new(13, 299, 53, -1),   // Zephyr
    ];

    /// <summary>What a level has in the place of a numbered list.</summary>
    internal enum Place { List, OtherData, Nothing }

    /// <summary>Why a kind of <paramref name="sourceLevel"/> would stop the game in a level that has Spyro's moves
    /// <paramref name="moves"/> and has <paramref name="place"/> where a numbered list is looked for (null: it would not).</summary>
    internal static string? Missing(int sourceLevel, int cls, Func<IReadOnlyCollection<int>> moves, Func<int, Place> place)
    {
        foreach (var need in All)
        {
            if (need.Level != sourceLevel || need.Class != cls) continue;
            if (need.Move >= 0 && !moves().Contains(need.Move)) return "Spyro needs a move for it";
            if (need.List >= 0 && place(need.List) is var there && there != Place.List && !(there == Place.Nothing && need.NothingIsFine)) return "it needs a list of objects";
        }
        return null;
    }

    /// <summary>The same for a kind of level <paramref name="a"/> brought into <paramref name="b"/>.</summary>
    internal static string? Missing(Spyro2SourceLevel a, Spyro2SourceLevel b, int cls) =>
        Missing(a.Level.TemplateIndex, cls, () => Moves(b), n => PlaceOf(b, n));

    /// <summary>Spyro's moves the level stores besides those every level shares.</summary>
    internal static IReadOnlyCollection<int> Moves(Spyro2SourceLevel level)
    {
        int at = level.Registrations.Count > 0 ? level.Registrations[0].EntryOffset : -1;
        return [.. SinkProgram.Pieces(level.Entry, at, level.Entry.Length).Pieces.Select(p => p.Id)];
    }

    /// <summary>What the level has where the game looks for its list <paramref name="n"/>.</summary>
    internal static Place PlaceOf(Spyro2SourceLevel level, int n)
    {
        byte[] lists = level.Logic.Blocks[Spyro2LogicFile.IndexListBlock]; // length, count, offsets, then the lists' numbers
        return n < BinaryPrimitives.ReadInt32LittleEndian(lists.AsSpan(4)) ? Place.List : 8 + 4 * n < lists.Length ? Place.OtherData : Place.Nothing;
    }
}
