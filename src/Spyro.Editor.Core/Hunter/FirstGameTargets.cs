namespace Spyro.Editor.Core.Hunter;

/// <summary>What a shot and a blow mean to the things of Spyro the Dragon that can be hit, by class: everything the game answers a flame or
/// a charge with is a target, except what is here.</summary>
internal static class FirstGameTargets
{
    /// <summary>No shot opens them: the chest that wants a charge (a flame only makes it shake), the metal one, and the one with a lock. He
    /// doesn't aim at them, and a shot bounces off.</summary>
    public static IReadOnlySet<int> Shut { get; } = new HashSet<int> { 0x0C3, 0x191, 0x0AE };
    /// <summary>The chests that want three flames: a shot counts though nothing is to be seen of it, so it doesn't bounce off.</summary>
    public static IReadOnlySet<int> Counting { get; } = new HashSet<int> { 0x186, 0x086 };
    /// <summary>What only stands there: he neither aims at it nor strikes it, and a shot ends on it as on a wall.</summary>
    public static IReadOnlySet<int> Idle { get; } = new HashSet<int>
    {
        // the way home, stepping stones, balloons and their people, dragons and what they stand on, fairies
        0x009, 0x012, 0x1A0, 0x0BB, 0x0BC, 0x0BD, 0x0BE, 0x0BF, 0x0C0, 0x0FA, 0x06E, 0x14B, 0x14C, 0x14D, 0x08E, 0x0E3, 0x0F1,
        // trees, flowers, mushrooms, cactuses
        0x0DE, 0x0DF, 0x0E0, 0x162, 0x163, 0x164, 0x1F3, 0x1F7, 0x1F8, 0x050, 0x150, 0x156, 0x0A0, 0x0CE, 0x0EF, 0x0F2,
        // lamps, torches, fires, tents, cages, keys, cannons, levers and what the level itself moves
        0x040, 0x081, 0x192, 0x1E6, 0x0CD, 0x09D, 0x092, 0x03D, 0x1E7, 0x0AD, 0x0B5, 0x05B, 0x0E1, 0x0AB, 0x09A, 0x0CF, 0x069, 0x15F, 0x161, 0x18D,
    };

    /// <summary>A level's classes in the order its program reads them: those shut to shots, those that only stand there, those that count
    /// shots; and where the second and the third begin. <paramref name="kindOf"/>: which class of the game one of the level's stands for.</summary>
    public static (int[] Classes, int Idle, int Counting) Of(IEnumerable<int> classes, Func<int, int> kindOf)
    {
        var all = classes.Distinct().Order().ToList();
        int[] In(IReadOnlySet<int> kinds) => [.. all.Where(c => kinds.Contains(kindOf(c)))];
        int[] shut = In(Shut), idle = In(Idle), counting = In(Counting);
        return ([.. shut, .. idle, .. counting], shut.Length, shut.Length + idle.Length);
    }
}
