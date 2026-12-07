using System.Buffers.Binary;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A kind of object Add Object offers from one area: its class, name and kind, the first object of that class in
/// the area (the one copied), how many the area places, and why it can't come into the open area (null: it can).</summary>
public sealed record YotdAddChoice(int Class, string Name, string Kind, int FirstObject, int Placed, string? Refusal);

/// <summary>What Add Object offers on the Year of the Dragon tab: the kinds an area places (one row per class), each
/// marked with why it can't be copied into the open area. An object comes in as a copy of its record and own data
/// (<see cref="YearOfTheDragonLevelWriter"/>); the game draws it only with a model the open area holds in memory, and runs it
/// only with code its level has (every area of a level shares the level's code overlay, which the game checks and the editor
/// never changes). So a kind from elsewhere can come in when the open level places that kind itself and the open area
/// registers its model (helpers without a model need none). The writer makes the last checks (own data that points
/// elsewhere, numbering, memory) when the edits are written.</summary>
public static class YearOfTheDragonObjectChoices
{
    /// <summary>Kinds the start marker and the game's own controllers of a level: never offered.</summary>
    private static readonly HashSet<int> Never = [YearOfTheDragonAreaData.StartClass];

    public static IReadOnlyList<YotdAddChoice> For(YearOfTheDragonLevel host, byte[] hostEntry, int hostArea, YearOfTheDragonLevel from, byte[] fromEntry, int fromArea)
    {
        var hostAreas = YearOfTheDragonAreas.Read(host, hostEntry);
        var fromAreas = YearOfTheDragonAreas.Read(from, fromEntry);
        if (hostArea < 0 || hostArea >= hostAreas.Count) throw new InvalidDataException($"{host.Name} has no area {hostArea}.");
        if (fromArea < 0 || fromArea >= fromAreas.Count) throw new InvalidDataException($"{from.Name} has no area {fromArea}.");
        var hostSubs = YearOfTheDragonAreaData.Subfiles(hostEntry, host.Name);
        var models = YearOfTheDragonLevelWriter.RegisteredClasses(hostEntry, hostSubs, hostAreas[hostArea]);
        var levelClasses = new HashSet<int>();
        foreach (var a in hostAreas) foreach (var c in Classes(hostEntry, hostSubs, a)) levelClasses.Add(c);
        var fromSubs = YearOfTheDragonAreaData.Subfiles(fromEntry, from.Name);
        var source = Classes(fromEntry, fromSubs, fromAreas[fromArea]);
        bool same = host.Index == from.Index && hostArea == fromArea;
        var here = hostAreas[hostArea].Name;
        List<YotdAddChoice> list = [];
        foreach (var group in source.Select((cls, index) => (cls, index)).GroupBy(p => p.cls))
        {
            int cls = group.Key;
            if (Never.Contains(cls)) continue;
            var c = YearOfTheDragonClasses.Find(cls);
            string? refusal = c.Kind == "egg" ? "The game counts each level's eggs (the totals are in its code), so an egg can be moved but not copied." : null;
            if (refusal == null && !same)
            {
                if (!levelClasses.Contains(cls))
                    refusal = $"{host.Name} has no {c.Name} anywhere, so its code can't run one. Only kinds {host.Name} already has can come from other places for now.";
                else if (!models.Contains(cls) && c.Kind != "controller")
                    refusal = $"{here} doesn't hold the {c.Name}'s model in memory, so the game couldn't draw it there.";
            }
            list.Add(new(cls, c.Name, c.Kind, group.First().index, group.Count(), refusal));
        }
        return list;
    }

    /// <summary>An area's objects' classes, in the area's order.</summary>
    internal static List<int> Classes(byte[] entry, (int Offset, int Size)[] subs, YearOfTheDragonArea area)
    {
        var (o, s) = subs[area.LogicSubfile];
        var file = YearOfTheDragonLogicFile.Parse(entry.AsSpan(o, s).ToArray(), area.Name);
        var block = file.Blocks[YearOfTheDragonLogicFile.ObjectBlock];
        return [.. Enumerable.Range(0, file.ObjectCount).Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(block.AsSpan(8 + i * YotdAreaObject.RecordBytes + 0x36)))];
    }
}
