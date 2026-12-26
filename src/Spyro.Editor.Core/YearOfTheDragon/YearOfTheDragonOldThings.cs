namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Things of a Year of the Dragon level that only its own ground gave a reason (USA Rev 1, measured 2026-12-22 on all
/// its levels: how each kind stands over the floor, by a wall, in water): on a new ground they are put away, as
/// <see cref="Spyro2.Spyro2OldThings"/> does for Spyro 2. The rule goes by the kind, never by the level:
/// <list type="bullet">
/// <item><b>Hung</b>: on a wall, from a ceiling or up in the air (a button in a rock face, masks, a lever, birdcages, sails,
/// rocks that fall from a roof): the wall is gone, and on open floor they lie about.</item>
/// <item><b>Shut</b>: doors, bars, planks and hatches that closed an opening of the old ground. A doorway on the new ground keeps
/// its condition in its portal (<see cref="YearOfTheDragonDoorGates"/>), so nobody comes through too early.</item>
/// <item><b>Worked</b>: the parts of a task or a machine laid over the old ground (cannons and what they shot at, catapults,
/// blocks to push, floor switches, a warning about water that is not there). Such a task's egg lies on the new ground to pick
/// up (<see cref="YearOfTheDragonEverythingNew"/>).</item>
/// <item><b>Wet</b>: what grows or lives under water.</item>
/// <item><b>Takes hold</b>: what takes Spyro over once he is inside its reach: a cannon and its seat, a current that pushes him,
/// a stretch where he is held, a camera's stand. Most of them are invisible, and their reach (a box with a width and a heading)
/// was measured for the old ground: on a new one Spyro is caught on open floor and cannot walk on (Seashell Shore's start,
/// Frozen Altars' first person). A whirlwind lifted him to a ledge that is gone. These go in the homeworlds too; what plays only
/// when something else starts it (0x3F4) stays.</item>
/// </list>
/// What holds gems always stays: they are part of the level's total. So do people, eggs, animals and whatever stands on plain
/// floor anywhere (trees, torches, lamps, crates).</summary>
public static class YearOfTheDragonOldThings
{
    public static readonly IReadOnlySet<int> Hung = new HashSet<int>
    {
        0x037, 0x073, 0x07B, 0x0D5, 0x0D6, 0x118, 0x11A, 0x11E, 0x11F, 0x152, 0x15B, 0x210, 0x21E, 0x256, 0x27B,
    };
    public static readonly IReadOnlySet<int> Shut = new HashSet<int> { 0x07F, 0x09E, 0x0A0, 0x0EA, 0x124, 0x15A, 0x18B, 0x1A8, 0x28E };
    public static readonly IReadOnlySet<int> Worked = new HashSet<int>
    {
        0x01B, 0x04B, 0x04C, 0x04F, 0x081, 0x10E, 0x150, 0x15C, 0x1F1, 0x20E, 0x247, 0x282, 0x283, 0x286, 0x299, 0x2AE, 0x2E7,
    };
    public static readonly IReadOnlySet<int> Wet = new HashSet<int> { 0x016, 0x12A, 0x162, 0x2F2 };

    /// <summary>The game's word for what holds Spyro is written by each of these kinds' own programs (0x80070614), or by the
    /// machine it belongs to.</summary>
    public static readonly IReadOnlySet<int> TakesHold = new HashSet<int> { 0x043, 0x3C5, 0x3D0, 0x3D6, 0x3E5, 0x3F1, 0x3F5, 0x3FA, 0x3FF };

    /// <summary>Why an object has no place on a new ground (null: it has).</summary>
    public static string? Why(YotdAreaObject o)
    {
        if (o.Remembered || o.Byte50 is 1 or 2 or 5 or 10 or 25) return null; // its gems are part of the level's total
        return TakesHold.Contains(o.Class) ? "it takes hold of Spyro where the level's own ground had a reason for it"
            : Hung.Contains(o.Class) ? "it hung on a wall or in the air of the level's own ground"
            : Shut.Contains(o.Class) ? "it closed an opening of the level's own ground"
            : Worked.Contains(o.Class) ? "it was laid out for the level's own ground"
            : Wet.Contains(o.Class) ? "it belongs under water" : null;
    }

    /// <summary>A level's things to put away on a new ground (in a homeworld only what takes hold of Spyro: its machines and
    /// doorways move whole, <see cref="YearOfTheDragonEverythingNew.Groups"/>).</summary>
    public static List<YotdTakenOut> On(YearOfTheDragonLevel level, IEnumerable<YotdAreaObject> objects) =>
        [.. objects.Where(o => o.Position.Z > -1000 && (level.Kind != YearOfTheDragonLevelKind.Homeworld || TakesHold.Contains(o.Class))).Select(o => (o, Why: Why(o))).Where(x => x.Why != null).Select(x => new YotdTakenOut(x.o.Index, x.o.Class, "a thing of the old ground", x.Why!))];
}
