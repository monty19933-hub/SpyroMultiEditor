using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab modes for the Year of the Dragon write side (a disc needed; not in the gate):
/// <c>--yotd-objects YOTD.bin level area</c> lists an area's objects (index, class, name, position, heading, gems);
/// <c>--yotd-build YOTD.bin edits.json out.bin</c> builds a disc image from an edits file (the disc is only read);
/// <c>--yotd-room YOTD.bin</c> prints every level's memory room.</summary>
static class WriteLab
{
    public static int Objects(string disc, string levelName, int area)
    {
        var d = new YearOfTheDragonDisc(disc);
        var level = YearOfTheDragonLevels.Find(levelName);
        var data = YearOfTheDragonAreaData.Read(d, new YearOfTheDragonArea(level, area));
        Console.WriteLine($"{data.Area.Name}: {data.Objects.Count} objects, start {data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0} heading {data.StartHeading}");
        foreach (var o in data.Objects)
            Console.WriteLine($"{o.Index,4} 0x{o.Class:X3} {YearOfTheDragonClasses.Label(o),-28} {o.Position.X,7:0} {o.Position.Y,7:0} {o.Position.Z,6:0} h{o.Heading,3} gems {YearOfTheDragonClasses.Gems(o)}");
        return 0;
    }

    public static int Build(string disc, string editsPath, string output)
    {
        var edits = YotdEdits.Read(editsPath);
        var problems = YearOfTheDragonExport.Check(new YearOfTheDragonDisc(disc), edits);
        foreach (string p in problems) Console.WriteLine("PROBLEM: " + p);
        if (problems.Count > 0) return 1;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var r = YearOfTheDragonExport.Build(disc, edits, output);
        foreach (var l in r.Levels)
        {
            Console.WriteLine($"{l.Level.Name}: gems {l.Gems}/{l.ReleaseGems}, entry {l.EntryBytes:N0} (release {l.ReleaseEntryBytes:N0}), memory growth {l.MemoryGrowth:N0} of room {l.MemoryRoom:N0}");
            foreach (var a in l.Areas) Console.WriteLine($"  {a.Area.Name}: placed {a.PlacedObjects}, added {a.AddedObjects}, removed {a.RemovedObjects}, gems {a.Gems}/{a.ReleaseGems}, object file {a.StoredBytes:N0} (release {a.ReleaseStoredBytes:N0})");
        }
        Console.WriteLine($"built {r.BinPath}: WAD {r.WadBytes:N0} (release {r.ReleaseWadBytes:N0}), {r.SectorsWritten} sectors written, {r.WadRoomSectors} sectors of room left, {watch.Elapsed.TotalSeconds:0.0}s");
        return 0;
    }

    public static int Room(string disc)
    {
        var d = new YearOfTheDragonDisc(disc);
        byte[] exe = d.Executable(), e0 = d.WadEntry(0);
        foreach (var level in YearOfTheDragonLevels.Read(d))
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(d, level);
            Console.WriteLine($"{level.Index,2} {level.Name,-24} room {YearOfTheDragonMemory.Room(exe, e0, d.WadEntry(level.WadEntry + 1).Length, level, entry),9:N0}");
        }
        return 0;
    }
}

/// <summary><c>--yotd-write-disc YOTD.bin</c>: the write side on every area of the user's disc (no image written): each object
/// file parses into 15 blocks and rebuilds byte for byte; no edits keep every entry byte for byte; a move, a removal and a copy
/// in every area are written and read back; every level has memory room; Add Object's choices list every area's kinds.</summary>
static class WriteDisc
{
    public static int Run(string path)
    {
        var disc = new YearOfTheDragonDisc(path);
        byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
        int checks = 0, areas = 0, copies = 0, refusedCopies = 0;
        void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
        foreach (var level in YearOfTheDragonLevels.Read(disc))
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
            int room = YearOfTheDragonMemory.Room(exe, shared, disc.WadEntry(level.WadEntry + 1).Length, level, entry);
            Check(room > 0, $"{level.Name} leaves memory room ({room:N0})");
            Check(ReferenceEquals(YearOfTheDragonLevelWriter.Apply(level, entry, [], room).Entry, entry), $"{level.Name}: no edits, no change");
            foreach (var area in YearOfTheDragonAreas.Of(level))
            {
                areas++;
                var (o, s) = subs[area.LogicSubfile];
                byte[] logic = entry.AsSpan(o, s).ToArray();
                var file = YearOfTheDragonLogicFile.Parse(logic, area.Name);
                Check(file.Build().AsSpan().SequenceEqual(logic), $"{area.Name}'s object file rebuilds byte for byte");
                if (file.SpareBytes != YearOfTheDragonLogicFile.SpareRoom) Console.WriteLine($"  {area.Name}: {file.SpareBytes:N0} spare bytes after its records");
                var objects = YearOfTheDragonAreaData.Parse(area, entry).Objects;
                // A move of the first object, the removal of the last, a copy of each kind (the copies alone, one at a time).
                var edits = new YotdAreaEdits { Level = level.Index, Area = area.Number };
                edits.Move(0, objects[0].Position with { X = objects[0].Position.X + 1 });
                edits.Remove(objects.Last(x => YearOfTheDragonClasses.Find(x.Class).Kind != "egg").Index);
                var r = YearOfTheDragonLevelWriter.Apply(level, entry, [edits], room);
                var back = YearOfTheDragonAreaData.Parse(area, r.Entry).Objects;
                Check(back[0].Position.X == objects[0].Position.X + 1 && back.Count == objects.Count, $"{area.Name}: a move and a removal are written and read back");
                foreach (var kind in objects.GroupBy(x => x.Class).Select(g => g.First()))
                {
                    var add = new YotdAreaEdits { Level = level.Index, Area = area.Number };
                    add.Add(kind.Index, kind.Position, kind.Heading);
                    try
                    {
                        var c = YearOfTheDragonLevelWriter.Apply(level, entry, [add], room);
                        var readBack = YearOfTheDragonAreaData.Parse(area, c.Entry).Objects;
                        Check(readBack.Count == objects.Count + 1 && readBack[^1].Class == kind.Class, $"{area.Name}: a copy of its {kind.Class:X3} reads back");
                        copies++;
                    }
                    catch (InvalidDataException) { refusedCopies++; }
                }
                var choices = YearOfTheDragonObjectChoices.For(level, entry, area.Number, level, entry, area.Number);
                Check(choices.All(c => (c.Refusal == null) == (c.Kind != "egg")) && choices.Count >= 1, $"{area.Name}: Add Object lists its own kinds (eggs not copied)");
            }
        }
        Console.WriteLine($"YOTD_WRITE_DISC_OK checks={checks} areas={areas} copies={copies} refused={refusedCopies}");
        return 0;
    }
}
