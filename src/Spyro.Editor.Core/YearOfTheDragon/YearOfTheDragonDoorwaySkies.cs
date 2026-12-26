using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The sky seen in a homeworld's doorways in Year of the Dragon, kept as Spyro 2 keeps it
/// (<see cref="Spyro2DoorwaySkies"/>; measured 2026-12-23): the picture in the arch in the homeworld's own ground file, each
/// level's copy of its own picture, and the sky of the flight into a level in WAD entry 96: 28 equal places, the homeworlds and
/// the levels with an arch of their own in the order of the game, each the level's sky block without its length word. New levels
/// of a game made from now on (<see cref="YotdNewGround.TintWhole"/>) get their own sky there, in its own place and never
/// longer; the executable's checked code is not touched.</summary>
internal static class YearOfTheDragonDoorwaySkies
{
    public const int FlightEntry = 96, FlightBytes = 0xC000, FlightSkyAt = 0xB9C, HomeSkyAt = 0x5A60;

    /// <summary>The levels of WAD entry 96's places, in order.</summary>
    public static readonly IReadOnlyList<int> FlightLevels =
        [0, 1, 2, 3, 4, 5, 6, 9, 10, 11, 12, 13, 14, 15, 18, 19, 20, 21, 22, 23, 24, 27, 28, 29, 30, 31, 32, 33];

    /// <summary>The pictures in a level's doorway table: the level id each leads to, where in the ground file, its room.</summary>
    public static IReadOnlyList<(int LevelId, int At, int Room)> Pictures(byte[] ground, string name)
    {
        var (sky, bytes) = YearOfTheDragonSkies.Locate(ground, name);
        return Spyro2Homeworlds.PortalTable(ground[sky..]) is { } table ? Spyro2DoorwaySkies.Pictures(ground, sky + bytes, table.Count) : [];
    }

    /// <summary>Writes the pictures that show new skies into a level's data entry (in place); how many.</summary>
    public static int Write(byte[] entry, string name, Func<int, Spyro2SkyData?> made, Func<int, (int Heading, int Up)>? look = null)
    {
        var (at, size) = YearOfTheDragonAreaData.Subfiles(entry, name)[1];
        return Spyro2DoorwaySkies.Write(entry, at, Pictures(entry.AsSpan(at, size).ToArray(), name), made, look);
    }

    /// <summary>Writes a level's new sky into its place in WAD entry 96; false when it has none or the sky is too long for it.</summary>
    public static bool WriteFlight(byte[] flights, int level, byte[] release, byte[] block)
    {
        int slot = FlightLevels.ToList().IndexOf(level), at = level % 9 == 0 ? HomeSkyAt : FlightSkyAt;
        return slot >= 0 && Spyro2DoorwaySkies.WriteFlight(flights, slot * FlightBytes + at, FlightBytes - at, release, block);
    }

    /// <summary>The doorways' skies of a built game, in the entries as written so far (<paramref name="replaced"/>).</summary>
    public static (int Pictures, int Flights) Apply(YearOfTheDragonDisc disc, YotdEdits edits, IReadOnlyList<YearOfTheDragonLevel> levels, Dictionary<int, byte[]> replaced)
    {
        Dictionary<int, Spyro2SkyData?> skies = [];
        bool New(YearOfTheDragonLevel level) => edits.OfLevel(level.Index).Any(a => a.Area == 0 && a.NewGround is { IsEmpty: false, TintWhole: true });
        Spyro2SkyData? Made(int index)
        {
            if (skies.TryGetValue(index, out var had)) return had;
            var level = levels[index];
            Spyro2SkyData? sky = null;
            if (New(level) && edits.LookOf(index)?.Sky is { } chosen)
            {
                // The sky as chosen, before its lower half takes the new ground's colour (NativeSkyBelow): a doorway shows no ground.
                byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level), block = YearOfTheDragonSkies.Read(level, YearOfTheDragonSkies.Apply(level, entry, chosen));
                if (!block.AsSpan().SequenceEqual(YearOfTheDragonSkies.Read(level, entry))) sky = Spyro2DoorwaySkies.Outside(Spyro2Sky.Decode(block));
            }
            return skies[index] = sky;
        }
        Spyro2SkyData? Behind(int id) => YearOfTheDragonHomeworlds.IndexOfId(id) is { } index && index < levels.Count ? Made(index) : null;
        int pictures = 0, flights = 0;
        foreach (var level in levels.Where(New))
        {
            if (!replaced.TryGetValue(level.WadEntry, out var entry)) continue;
            byte[] own = (byte[])entry.Clone();
            int n = Write(own, level.Name, Behind);
            if (n > 0) { replaced[level.WadEntry] = own; pictures += n; }
        }
        byte[]? all = null;
        foreach (int index in FlightLevels)
        {
            if (Made(index) is not { } to) continue;
            all ??= (byte[])(replaced.TryGetValue(FlightEntry, out var had) ? had : disc.WadEntry(FlightEntry)).Clone();
            if (WriteFlight(all, index, YearOfTheDragonSkies.Read(levels[index], YearOfTheDragonLevels.ReadEntry(disc, levels[index])), to.Block)) flights++;
        }
        if (flights > 0) replaced[FlightEntry] = all!;
        return (pictures, flights);
    }
}
