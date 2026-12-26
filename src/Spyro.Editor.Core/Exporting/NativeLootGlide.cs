using System.Buffers.Binary;

namespace Spyro.Editor.Core.Exporting;

/// <summary>A level made anew in Gnasty's Loot's place: Spyro glides there, as in every other level.
/// <para>The game lets him fly in level 64 by its number. A second press of ✕ in the air starts state 32, which plays
/// animation 33, and only the original level (and the flights) bring the three flight animations, 33 to 35. A level made
/// anew has Town Square's moves (<see cref="NativeSuperchargeAnimations"/>), so the game drew Spyro from an empty pointer
/// and stopped (0x80025010; seen 2026-12-23 in a random game). The original's flight also has a ceiling of its own at
/// 1,000 units (0x80013A58), lower than parts of many new levels.</para>
/// <para>Six places in the movement code ask for the level's number before they let him fly. They ask for a number no
/// level has. The original level keeps its flight, and Fly Anywhere brings its own rules and animations (Create BIN does
/// not take it together with levels made anew).</para></summary>
public static class NativeLootGlide
{
    public const int LevelId = 64;
    private const uint ExeBase = 0x8000F800, CurrentLevel = 0x8007596C;
    // addiu v0, zero, 64: the number the level's own is compared with.
    private const uint Asks = 0x24020040, AsksNobody = 0x24020000;

    /// <summary>Where the game asks: jump, fall, two landings from the air, after a hit, and the leave to fly.</summary>
    public static readonly IReadOnlyList<uint> Sites = Array.AsReadOnly<uint>([0x80041EB8, 0x80041F94, 0x800430D0, 0x800432F4, 0x800434F8, 0x80044048]);

    /// <summary>With level 64 among the levels made anew, the game no longer lets him fly there; else nothing changes.</summary>
    public static bool ApplyForExport(byte[] exe, IEnumerable<int> madeAnew)
    {
        if (!madeAnew.Contains(LevelId)) return false;
        foreach (uint site in Sites) Require(exe, site);
        foreach (uint site in Sites) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan((int)(site - ExeBase)), AsksNobody);
        return true;
    }

    /// <summary>The place is the game's own: the number, the level's number read beside it, and a comparison of the two.</summary>
    private static void Require(byte[] exe, uint site)
    {
        uint Word(uint pc) => pc - ExeBase + 4 <= exe.Length ? BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan((int)(pc - ExeBase))) : 0;
        bool reads = new[] { site - 4, site + 8 }.Any(pc => Word(pc) == (0x8C630000 | (CurrentLevel & 0xFFFF)));   // lw v1, level(v1)
        bool compares = new[] { site + 4, site + 16 }.Any(pc => Word(pc) >> 16 == 0x1462);                          // bne v1, v0, ...
        if (Word(site) != Asks || !reads || !compares)
            throw new InvalidDataException("The game's flying code is not the USA game's, so a level made anew in Gnasty's Loot's place cannot be made safe.");
    }
}
