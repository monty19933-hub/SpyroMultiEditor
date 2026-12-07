using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

/// <summary>One place of a finished game as the inventory's orb/egg column sees it.</summary>
/// <param name="LevelIndex">The place's level index (0-35: the block of collected bits the game keeps for it).</param>
/// <param name="LevelId">Its level id (65: the New Level).</param>
/// <param name="Listed">The column's entries for it (orbs and Year of the Dragon eggs).</param>
/// <param name="Objects">The orbs and eggs standing in its level.</param>
/// <param name="Mapped">Its rows are saved through a save map the game finds (through the level's update binding).</param>
/// <param name="TakenOver">What runs in front of the level's update besides the map: "swimming", "Spyro's look" (or none).</param>
/// <param name="Problems">What would not be counted, in plain words (none: every orb and egg there counts when collected).</param>
public sealed record ObjectiveColumnPlace(int LevelIndex, int LevelId, int Listed, int Objects, bool Mapped, IReadOnlyList<string> TakenOver,
    IReadOnlyList<string> Problems);

/// <summary>The inventory's orb/egg column checked against the game, place by place, from the tables the game uses: the
/// column's list (level index, saved row, kind: <see cref="ObjectiveTotals.ColumnEntries"/>), each level's rows and the
/// level's save map as the game's gateway finds it (<see cref="NativeMobySaveMap.Rows"/>, through the level's update
/// binding). When Spyro touches an orb or an egg the game sets the collected bit of its physical row passed through that
/// map; the column counts the bits of the rows it lists. Every orb and egg standing in a level must therefore be listed
/// under the row the game will mark, and every listed row must be one of them. (Found 2026-11-22: in Lofty Castle's place
/// the swim controller took over the level's update in front of the map, the game no longer found the map, and the column
/// counted 0 of the orb and eggs collected there.)</summary>
public static class ObjectiveColumnRows
{
    /// <summary>The level id of a level index (0-34: the game's places; 35: the New Level, 65).</summary>
    public static int LevelIdOf(int index) => index == 35 ? 65 : (index / 6 + 1) * 10 + index % 6;
    /// <summary>The WAD entry of a level index's data (its code is the entry before).</summary>
    public static int DataEntryOf(int index) => 10 + 2 * index;

    public static string KindName(int mark) => mark == ObjectiveCollectibles.OrbColumnColour ? "orb" : "Year of the Dragon egg";

    /// <summary>Every place that holds orbs or eggs or that the column lists. Reads only.</summary>
    public static IReadOnlyList<ObjectiveColumnPlace> Check(byte[] exe, Func<int, byte[]> entryBytes)
    {
        var entries = ObjectiveTotals.ColumnEntries(exe);
        List<ObjectiveColumnPlace> places = [];
        for (int index = 0; index < 36; index++)
        {
            int id = LevelIdOf(index);
            var listed = entries.Where(e => (e >> 16 & 0xFF) == index).Select(e => (Row: (int)(e & 0xFFFF), Mark: (int)(e >> 24))).ToList();
            List<(int Row, int Mark)> objects = [];
            byte[] overlay = [];
            try
            {
                overlay = entryBytes(DataEntryOf(index) - 1);
                var data = new UniversalLevelData(entryBytes(DataEntryOf(index)));
                int rows = data.Scene().RowCount;
                for (int i = 0; i < rows; i++)
                {
                    byte[] row = data.Row(i);
                    int cls = BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(0x36));
                    if (!ObjectiveCollectibles.IsClass(cls) || BinaryPrimitives.ReadInt32LittleEndian(row.AsSpan(0x0C)) <= -400000) continue;
                    objects.Add((i, cls == ObjectiveCollectibles.OrbClass ? ObjectiveCollectibles.OrbColumnColour : ObjectiveCollectibles.EggColumnColour));
                }
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException)
            {
                if (listed.Count == 0) continue;                       // a place the game does not use (the New Level's slot)
                places.Add(new(index, id, listed.Count, 0, false, [], [$"its level could not be read ({e.Message})"]));
                continue;
            }
            if (listed.Count == 0 && objects.Count == 0) continue;
            List<string> problems = [];
            var bindings = UniversalExeBindings.Read(exe, id);
            if (!bindings.TryGetValue(UniversalExeBindings.UpdateGlobal, out var update))
            {
                places.Add(new(index, id, listed.Count, objects.Count, false, [], ["the executable sets no update for it"]));
                continue;
            }
            short[]? map = NativeMobySaveMap.Rows(overlay, update.Value);
            if (map == null && HasMapHead(overlay))
                problems.Add("its save map is not where the game looks for it (the level's update), so collected things are saved on their physical rows");
            var unmatched = listed.ToList();
            foreach (var (row, mark) in objects)
            {
                int saved = map == null ? row : row < map.Length ? map[row] : -1;
                if (saved < 0) { problems.Add($"the {KindName(mark)} in row {row} is saved nowhere"); continue; }
                int at = unmatched.IndexOf((saved, mark));
                if (at >= 0) { unmatched.RemoveAt(at); continue; }
                problems.Add($"the {KindName(mark)} in row {row} is saved in row {saved}, which the column does not list" +
                    (listed.Count > 0 ? $" (it lists {string.Join(", ", listed.Select(l => $"{KindName(l.Mark)} {l.Row}"))})" : ""));
            }
            foreach (var (row, mark) in unmatched) problems.Add($"the column lists a {KindName(mark)} in row {row}, which no {KindName(mark)} there is saved in");
            places.Add(new(index, id, listed.Count, objects.Count, map != null, TakenOver(exe, id, overlay, update.Value), problems));
        }
        return places;
    }

    /// <summary>What runs in front of the level's own update (past the map's heads): swimming, Spyro's look.</summary>
    private static IReadOnlyList<string> TakenOver(byte[] exe, int levelId, byte[] overlay, uint update)
    {
        List<string> what = [];
        if (NativeSpyroLook.Carries(exe, levelId, overlay)) what.Add("Spyro's look");
        else if (NativeSwimming.InstalledController(exe, levelId, overlay) != null) what.Add("swimming");
        return what;
    }

    /// <summary>A save map's head anywhere in a level's code (j; nop; tag).</summary>
    public static bool HasMapHead(byte[] overlay)
    {
        for (int o = 8; o + 4 <= overlay.Length; o += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(o)) == NativeMobySaveMap.Tag &&
                BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(o - 4)) == 0 &&
                UniversalMips.Op(BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(o - 8))) == 2) return true;
        return false;
    }

    /// <summary>A finished game image (read only).</summary>
    public static IReadOnlyList<ObjectiveColumnPlace> Check(string imagePath)
    {
        var image = UniversalDiscImage.Read(imagePath);
        return Check(image.Exe, image.EntryBytes);
    }
}
