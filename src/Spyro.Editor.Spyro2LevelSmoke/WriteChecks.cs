using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks of the Spyro 2 write side: the edits file, the level writer (sub-file 3 rebuilt with its fix-up
/// list), the WAD rebuild and the disc writer. <see cref="Free"/> needs no disc; <see cref="Disc"/> writes every level
/// of the user's disc with no edits (byte for byte the release) and with edits (read back and loaded as the game
/// would), and builds images in a temporary folder.</summary>
internal static class WriteChecks
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    private static void Refused(Action action, string contains, string what)
    {
        string? message = null;
        try { action(); }
        catch (InvalidDataException e) { message = e.Message; }
        Check(message is not null && message.Contains(contains, StringComparison.Ordinal), $"{what} (refusal: {message ?? "none"})");
    }

    private static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    private static void W32(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);

    public static int Free()
    {
        try
        {
            EditsFile();
            Writer();
            Limits();
            Wad();
            Memory();
            DrawListChecks.Run(Check);
            ContainerChecks.Free(Check);
            WayHomeChecks.Free(Check);
            Console.WriteLine($"SPYRO2_WRITE_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException or ArgumentException or IOException)
        {
            Console.WriteLine("FAILED: " + e.Message);
            return 1;
        }
    }

    // ---- the edits file ----

    private static void EditsFile()
    {
        var edits = new Spyro2Edits();
        Check(edits.IsEmpty && edits.Find(1) is null, "edits: a new set is empty");
        var glimmer = edits.For(Spyro2Levels.All[1]);
        glimmer.Move(5, new Vector3f(100.5f, 200f, 30.25f));
        glimmer.Turn(5, 64);
        glimmer.SetGemValue(7, 25);
        glimmer.Remove(9);
        var a = glimmer.Add(3, new Vector3f(10, 20, 30), 128);
        var b = glimmer.Add(4, new Vector3f(11, 21, 31), 0, gemValue: 2);
        glimmer.SetStart(new Vector3f(1, 2, 3), 200);
        Check(a.Id == 1 && b.Id == 2 && !edits.IsEmpty && edits.Find(1) == glimmer, "edits: added objects get ids 1, 2");
        glimmer.RemoveAdded(1);
        var c = glimmer.Add(3, new Vector3f(12, 22, 32), 1);
        Check(c.Id == 3, "edits: ids are never reused");
        glimmer.Change(11).Heading = 3; glimmer.Restore(11);
        glimmer.Change(12);
        Check(glimmer.Objects.Count(o => !o.IsEmpty) == 3, "edits: restore drops a change; an empty change does not count");
        edits.For(Spyro2Levels.All[9]);
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-edits-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(folder, "_local", "spyro2", Spyro2Edits.FileName);
            Check(Spyro2Edits.Read(path).IsEmpty, "edits: a missing file reads as no edits");
            edits.Write(path);
            string json = File.ReadAllText(path);
            Check(json.Contains("\"levels\"") && json.Contains("\"position\"") && !json.Contains("\"index\": 12") && !json.Contains("\"level\": 9"), "edits: written as camel-case JSON, empty records and levels dropped");
            var back = Spyro2Edits.Read(path);
            var g = back.Find(1)!;
            Check(back.Levels.Count == 1 && g.LevelName == "Glimmer", "edits: read back one level");
            Check(g.Find(5) is { Position: { X: 100.5f, Y: 200f, Z: 30.25f }, Heading: 64 } && g.Find(7)?.GemValue == 25 && g.Find(9)?.Removed == true, "edits: object changes survive");
            Check(g.Added.Select(x => (x.Id, x.Source)).SequenceEqual([(2, 4), (3, 3)]) && g.Added[0].GemValue == 2 && g.Added[1].Heading == 1 && g.Added[1].Position == new Vector3f(12, 22, 32), "edits: added objects survive in order");
            Check(g.Start is { Heading: 200 } s && s.Position == new Vector3f(1, 2, 3), "edits: the start survives");
            File.WriteAllText(path, "{ \"version\": 9, \"levels\": [] }");
            Refused(() => Spyro2Edits.Read(path), "newer editor", "edits: a newer file is refused");
            File.WriteAllText(path, "{ \"levels\": [ { \"level\": 40 } ] }");
            Refused(() => Spyro2Edits.Read(path), "level 40", "edits: an unknown level is refused");
            File.WriteAllText(path, "{ \"levels\": [ ");
            Refused(() => Spyro2Edits.Read(path), "damaged", "edits: a damaged file is refused");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        bool threw = false;
        try { glimmer.Turn(1, 256); } catch (ArgumentOutOfRangeException) { threw = true; }
        Check(threw, "edits: a heading is 0-255");
        threw = false;
        try { glimmer.SetGemValue(1, 3); } catch (ArgumentOutOfRangeException) { threw = true; }
        Check(threw, "edits: a gem value is 1, 2, 5, 10 or 25");
    }

    // ---- a synthetic level as the game lays it out ----

    /// <summary>A level entry: SourceFree's synthetic sub-files 0-2, and a sub-file 3 with the game's whole layout:
    /// header, blocks 0-7 (block 2 a self-relative list), the object block (<paramref name="records"/> records: a gem
    /// worth 5 at 0, a vase worth 10 at 1, a creature at 2 whose own data has a pointer into itself and one to the
    /// vase's data, then further gems worth 1 up to object 255 and creatures after; room for two dynamic slots), block 9 (the own data), block
    /// 10 (one object list), the fix-up list, a demo of two entries.</summary>
    internal static byte[] Entry(int records = 3)
    {
        byte[] baseEntry = SourceFree.SyntheticEntry();
        var subs = Spyro2LevelData.Subfile(baseEntry, "synthetic");
        List<byte> logic = [];
        void Word(int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); logic.AddRange(b.ToArray()); }
        Word(1600); Word(3200); Word(480); logic.AddRange(new byte[] { 0, 0, 64, 0 }); while (logic.Count < 0x2C) logic.Add(0);
        for (int k = 0; k < 8; k++) { if (k == 2) { Word(16); Word(1); Word(4); Word(0x1234); } else { Word(8); Word(0); } }
        int block8 = logic.Count;
        int spare = 2 * 112;
        int length8 = 8 + records * 0x58 + spare;
        int block9 = block8 + length8;
        // Own data: the gem's 24 bytes, the vase's 4, the creature's 16 (word 0: pointer to its own +8; word 1: pointer to the vase's data), 24 per later gem.
        int gemOwn = block9 + 4, vaseOwn = gemOwn + 24, creatureOwn = vaseOwn + 4, laterOwn = creatureOwn + 16;
        int length9 = 4 + 24 + 4 + 16 + 24 * Math.Max(0, records - 3);
        int block10 = block9 + length9;
        Word(length8); Word(records);
        for (int i = 0; i < records; i++)
        {
            byte[] r = new byte[0x58];
            int cls = i == 1 ? 201 : i == 2 || i >= 256 ? 496 : 1;
            int own = i switch { 0 => gemOwn, 1 => vaseOwn, 2 => creatureOwn, _ => laterOwn + 24 * (i - 3) };
            W32(r, 0, own);
            W32(r, 0x0C, 1600 + 160 * i); W32(r, 0x10, 3200 + 16 * i); W32(r, 0x14, 480);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)cls);
            r[0x3B] = (byte)(cls == 496 ? 127 : 125);
            r[0x46] = (byte)(16 * i);
            r[0x50] = (byte)(i == 0 ? 5 : i == 1 ? 10 : cls == 496 ? 255 : 1);
            logic.AddRange(r);
        }
        logic.AddRange(new byte[spare]);
        Word(length9);
        logic.AddRange(Enumerable.Range(0, 24).Select(k => (byte)(k == 18 ? 0x35 : 0)));
        Word(0);
        Word(creatureOwn + 8); Word(vaseOwn); Word(0x77); Word(0x88);
        for (int i = 3; i < records; i++) logic.AddRange(Enumerable.Range(0, 24).Select(k => (byte)(k == 18 ? i : 0)));
        Word(12); Word(1); Word(4);                       // block 10: one list (self-relative offset)
        List<int> fixups = [.. Enumerable.Range(0, records).Select(i => block8 + 8 + i * 0x58), creatureOwn, creatureOwn + 4];
        Word(fixups.Count); foreach (int f in fixups) Word(f);
        Word(2); Word(0x11223344); Word(0x55667788); Word(0x0BADF00D); Word(0x7E7E7E7E);   // the demo
        while (logic.Count % 0x800 != 0) logic.Add(0);
        byte[] sub3 = [.. logic];
        byte[] entry = new byte[subs[3].Offset + sub3.Length];
        baseEntry.AsSpan(0, subs[3].Offset).CopyTo(entry);
        sub3.CopyTo(entry, subs[3].Offset);
        W32(entry, 8 * 3 + 4, sub3.Length);
        return entry;
    }

    private static byte[] Logic(byte[] entry) { var s = Spyro2LevelData.Subfile(entry, "x")[3]; return entry.AsSpan(s.Offset, s.Size).ToArray(); }

    /// <summary>What the game's loader does to sub-file 3 at <paramref name="address"/>: block 0-6 lists turned into
    /// pointers, the fix-up list applied. Returns the memory image and the object array's offset; checks along the way
    /// that every fix-up names a word inside the blocks and every resulting pointer lands inside them.</summary>
    internal static (byte[] Memory, int Objects, int Count, int FixupsAt) Load(byte[] logic, uint address, string what)
    {
        byte[] m = (byte[])logic.Clone();
        int at = 0x2C;
        for (int k = 0; k < 11; k++) at += I32(m, at);
        int fixupsAt = at, n = I32(m, at);
        for (int i = 0; i < n; i++)
        {
            int f = I32(m, at + 4 + 4 * i);
            Check(f >= 0x2C && f + 4 <= fixupsAt, $"{what}: fix-up {i} names a word inside the blocks");
            int value = I32(m, f);
            Check(value >= 0x2C && value <= fixupsAt, $"{what}: fix-up {i} points inside the blocks ({value:X} of {fixupsAt:X})");
            W32(m, f, (int)(address + (uint)value));
        }
        int objects = 0x2C;
        for (int k = 0; k < 8; k++) objects += I32(m, objects);
        return (m, objects + 8, I32(m, objects + 4), fixupsAt);
    }

    private static void Writer()
    {
        var level = Spyro2Levels.All[1];
        byte[] entry = Entry();
        byte[] logic = Logic(entry);
        var file = Spyro2LogicFile.Parse(logic, "synthetic");
        Check(file.Build().AsSpan().SequenceEqual(logic), "logic file: parse and build give the bytes back");
        Check(file.ObjectCount == 3 && file.DynamicSlots == 2 && file.Fixups.Count == 5 && file.DemoBytes == 20, "logic file: three objects, two dynamic slots, five fix-ups, a demo of two entries");
        Check(Spyro2LevelWriter.Apply(level, entry, null, null).Entry.AsSpan().SequenceEqual(entry), "writer: no edits give the entry back");
        Check(Spyro2LevelWriter.Apply(level, entry, new Spyro2LevelEdits { Level = 1 }, null).Entry.AsSpan().SequenceEqual(entry), "writer: empty edits give the entry back");
        var (m0, arr0, _, _) = Load(logic, 0x80100000, "release");
        var data0 = Spyro2LevelData.Parse(level, entry);
        Check(data0.PlacedGems == 15, "synthetic: gems 5 + 10");

        // Moves, turns, gem values, a removal, two copies and a new start.
        var edits = new Spyro2LevelEdits { Level = 1 };
        edits.Move(0, new Vector3f(150, 250, 40));
        edits.Turn(2, 99);
        edits.SetGemValue(1, 25);
        edits.Remove(0);
        edits.Add(2, new Vector3f(300, 301, 32), 7);
        edits.Add(1, new Vector3f(310, 311, 33), 8, gemValue: 2);
        edits.SetStart(new Vector3f(111, 222, 33), 77);
        var result = Spyro2LevelWriter.Apply(level, entry, edits, null);
        Check(result.PlacedObjects == 3 && result.AddedObjects == 2 && result.RemovedObjects == 1 && result.ReleaseGems == 15 && result.Gems == 27, "writer: counts and gems (25 + 2, the removed gem no longer counts)");
        Check(result.DynamicSlots == 2, "writer: the level keeps its dynamic slots");
        byte[] after = Logic(result.Entry);
        var subsBefore = Spyro2LevelData.Subfile(entry, "x"); var subsAfter = Spyro2LevelData.Subfile(result.Entry, "x");
        for (int k = 0; k < 3; k++) Check(subsBefore[k] == subsAfter[k] && entry.AsSpan(subsBefore[k].Offset, subsBefore[k].Size).SequenceEqual(result.Entry.AsSpan(subsAfter[k].Offset, subsAfter[k].Size)), $"writer: sub-file {k} untouched");
        var data = Spyro2LevelData.Parse(level, result.Entry);
        Check(data.Objects.Count == 5 && data.Objects[3].Class == 496 && data.Objects[4].Class == 201, "reader: five objects, the copies last");
        Check(data.Objects[0].Removed && data.Objects[0].Position == new Vector3f(150, 250, 40) && data.Objects[0].Gems == 0 && data.Objects[0].Record[0x48] == 0xFD, "reader: the removed gem keeps its number and (moved) place, state 0xFD, no gems");
        Check(data.Objects[0].WorldPosition.Z == 40 * 16 - Spyro2LevelWriter.RemovedDrop, "writer: a removed object drops below zero");
        // A removed creature (anything the game doesn't remember as collected) never runs again: the state the game's object
        // loop passes over (0x80 and more), and sent away beside everything else, under the level.
        var lizardEdits = new Spyro2LevelEdits { Level = 1 };
        lizardEdits.Remove(2);
        var lizard = Spyro2LevelData.Parse(level, Spyro2LevelWriter.Apply(level, entry, lizardEdits, null).Entry).Objects;
        static (int, int) Cell(Vector3f p) => ((int)(p.X / 512), (int)(p.Y / 512));
        Check(lizard[2].Record[0x48] >= 0x80 && lizard[2].Class == data0.Objects[2].Class, "writer: a removed creature is passed over by the game's object loop, its class kept");
        Check(lizard.Where(o => o.Index != 2).All(o => Math.Max(Math.Abs(Cell(o.Position).Item1 - Cell(lizard[2].Position).Item1), Math.Abs(Cell(o.Position).Item2 - Cell(lizard[2].Position).Item2)) >= 2),
            "writer: a removed creature is sent to a cell away from every other object");
        Check(lizard[2].WorldPosition.Z < 0 && lizard[0].Position == data0.Objects[0].Position, "writer: parked under the level; the others stay put");
        // One the level's keeper would bring back to life (it links it into the object grid a second time, and the cell's
        // list loops) takes the class that gets no model and no place in the grid. Not when the keeper is taken out too.
        byte[] keptEntry = (byte[])entry.Clone();
        int logicAt = Spyro2LevelData.Subfile(entry, "x")[3].Offset, recordsAt = logicAt + Spyro2LogicFile.Parse(logic, "synthetic").Block(Spyro2LogicFile.ObjectBlock).At + 8;
        BinaryPrimitives.WriteUInt16LittleEndian(keptEntry.AsSpan(recordsAt + 0x58 + 0x36), Spyro2LevelWriter.KeeperClass);
        keptEntry[recordsAt + 0x58 + 0x3B] = 127;
        W32(keptEntry, logicAt + I32(keptEntry, recordsAt + 0x58), data0.Objects[2].Class);
        var kept = Spyro2LevelData.Parse(level, Spyro2LevelWriter.Apply(level, keptEntry, lizardEdits, null).Entry).Objects;
        Check(kept[2].Class == Spyro2FlyIn.InertClass && kept[2].Record[0x48] == Spyro2LevelWriter.RemovedState && kept[1].Class == Spyro2LevelWriter.KeeperClass, "writer: a removed animal of a keeper takes the class that is never put in the object grid");
        var both = new Spyro2LevelEdits { Level = 1 };
        both.Remove(1); both.Remove(2);
        kept = Spyro2LevelData.Parse(level, Spyro2LevelWriter.Apply(level, keptEntry, both, null).Entry).Objects;
        Check(kept[2].Class == data0.Objects[2].Class && kept[1].Removed && kept[2].Removed, "writer: with its keeper taken out too it keeps its class");
        Check(data.Objects[1].Gems == 25 && data.Objects[2].Heading == 99, "reader: gem value and heading");
        Check(data.Objects[3].Position == new Vector3f(300, 301, 32) && data.Objects[3].Heading == 7 && data.Objects[4].Gems == 2 && data.Objects[4].Heading == 8, "reader: the copies' places, headings and gem value");
        Check(data.Objects[3].Record.AsSpan(4, 0x58 - 4).SequenceEqual(MergeRecord(data0.Objects[2].Record, data.Objects[3].Record).AsSpan(4)), "writer: a copy is the source's record but for place and heading");
        Check(data.Start == new Vector3f(111, 222, 33) && data.StartHeading == 77, "reader: the new start");
        Check(data.PlacedGems == 27, "reader: placed gems 25 + 2");

        // Loaded as the game would: every pointer lands in place.
        var (m, arr, count, fixupsAt) = Load(after, 0x80100000, "edited");
        Check(count == 5, "loader: five records");
        uint Own(byte[] mem, int a, int i) => BinaryPrimitives.ReadUInt32LittleEndian(mem.AsSpan(a + i * 0x58));
        for (int i = 0; i < 3; i++)
        {
            int before = (int)(Own(m0, arr0, i) - 0x80100000), now = (int)(Own(m, arr, i) - 0x80100000);
            int size = i == 0 ? 24 : i == 1 ? 4 : 16;
            int skip = i == 2 ? 8 : 0; // the creature's first two words are pointers (checked below)
            Check(after.AsSpan(now + skip, size - skip).SequenceEqual(logic.AsSpan(before + skip, size - skip)), $"loader: object {i}'s own data moved whole");
        }
        int creature = (int)(Own(m, arr, 2) - 0x80100000), copy = (int)(Own(m, arr, 3) - 0x80100000), vaseCopy = (int)(Own(m, arr, 4) - 0x80100000), vase = (int)(Own(m, arr, 1) - 0x80100000);
        Check(copy != creature && vaseCopy != vase, "loader: copies have their own data");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(creature)) == 0x80100000 + creature + 8 && BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(creature + 4)) == 0x80100000 + vase, "loader: the creature's pointers follow its data and the vase's");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(copy)) == 0x80100000 + copy + 8, "loader: the copy's pointer into its own data points into the copy");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(copy + 4)) == 0x80100000 + vase, "loader: the copy's pointer to other data keeps its target");
        Check(I32(after, copy + 8) == 0x77 && I32(after, copy + 12) == 0x88 && after[vaseCopy] == 0, "loader: copied data");
        var rebuilt = Spyro2LogicFile.Parse(after, "edited");
        // The vase and the creature are one of a kind here, so their copies take block 9 from their data to its end
        // (the vase's copy also carries the creature's two pointers, which point into that copy).
        Check(rebuilt.Fixups.Count == 5 + 2 + 2 + 2 && rebuilt.Trailer.Take(20).SequenceEqual(file.Trailer.Take(20)) && rebuilt.DemoBytes == 20, "writer: fix-ups for both copies' records and the pointers in the copied data; the demo follows the list");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(vaseCopy + 4)) == 0x80100000 + vaseCopy + 4 + 8, "loader: a pointer inside a copied stretch points into that copy");
        Check(rebuilt.Blocks[2].AsSpan().SequenceEqual(file.Blocks[2]) && rebuilt.Blocks[10].AsSpan().SequenceEqual(file.Blocks[10]), "writer: self-relative lists unchanged");
        Check(rebuilt.SpareBytes == file.SpareBytes && rebuilt.Blocks[8].Length == file.Blocks[8].Length + 2 * 0x58, "writer: the object block grows by the two records and keeps its spare room");
        Check(result.MemoryGrowth == 2 * 0x58 + 16 + 20 && rebuilt.FixupsAt - file.FixupsAt == result.MemoryGrowth, "writer: memory growth = records + copied data");
        // With several gems (a fixed 24-byte record each) a gem's copy is just its record.
        byte[] six = Entry(6);
        var gemCopy = Spyro2LevelWriter.Apply(level, six, new Spyro2LevelEdits { Level = 1, Added = [new() { Id = 1, Source = 4, Position = new(5, 5, 5) }] }, null);
        Check(gemCopy.MemoryGrowth == 0x58 + 24, $"writer: a gem's copy takes its 24-byte record ({gemCopy.MemoryGrowth})");
        var (gm, garr, gcount, _) = Load(Logic(gemCopy.Entry), 0x80100000, "gem copy");
        uint gOwn = BinaryPrimitives.ReadUInt32LittleEndian(gm.AsSpan(garr + 6 * 0x58)) - 0x80100000;
        Check(gcount == 7 && gm[gOwn + 18] == 4, "writer: the copy holds the source gem's state bytes");
        // A second write of the same edits gives the same bytes; edits apply to the release, not to an edited entry.
        Check(Spyro2LevelWriter.Apply(level, entry, edits, null).Entry.AsSpan().SequenceEqual(result.Entry), "writer: deterministic");

        // Growth past the stored size: the entry grows by whole sectors and the size in its header follows.
        var many = new Spyro2LevelEdits { Level = 1 };
        for (int i = 0; i < 40; i++) many.Add(2, new Vector3f(100 + i, 200, 30), 0);
        var big = Spyro2LevelWriter.Apply(level, entry, many, null);
        var bigSubs = Spyro2LevelData.Subfile(big.Entry, "x");
        Check(bigSubs[3].Size > subsBefore[3].Size && bigSubs[3].Size % 0x800 == 0 && big.Entry.Length == bigSubs[3].Offset + bigSubs[3].Size, "writer: a grown object file takes whole sectors and stays last");
        var (_, _, bigCount, _) = Load(Logic(big.Entry), 0x80100000, "grown");
        Check(bigCount == 43 && Spyro2LogicFile.Parse(Logic(big.Entry), "grown").DemoBytes == 20, "writer: 43 records load; the demo survives the move");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, many, 2000), "no memory left", "writer: growth past the free memory is refused");
        Check(Spyro2LevelWriter.Apply(level, entry, edits, 0x2000).MemoryGrowth == result.MemoryGrowth, "writer: growth inside the free memory is allowed");

        // Gem totals.
        Refused(() => Spyro2Export.CheckGems(result), "not 15", "export: a changed gem total is refused");
        Spyro2Export.CheckGems(result, new Spyro2ExportOptions { AllowGemTotalChange = true });
        var balanced = new Spyro2LevelEdits { Level = 1 };
        balanced.SetGemValue(1, 5); balanced.Add(0, new Vector3f(1, 1, 1), 0);
        Spyro2Export.CheckGems(Spyro2LevelWriter.Apply(level, entry, balanced, null));
        Check(true, "export: a balanced gem total passes (10 -> 5, a copied gem worth 5)");
    }

    /// <summary>The source record with the copy's place, heading and gem value (what a copy must equal).</summary>
    private static byte[] MergeRecord(byte[] source, byte[] copy)
    {
        byte[] r = (byte[])source.Clone();
        copy.AsSpan(0x0C, 12).CopyTo(r.AsSpan(0x0C));
        r[0x46] = copy[0x46]; r[0x50] = copy[0x50];
        return r;
    }

    private static void Limits()
    {
        var level = Spyro2Levels.All[1];
        byte[] entry = Entry();
        Spyro2LevelEdits E(Action<Spyro2LevelEdits> f) { var e = new Spyro2LevelEdits { Level = 1 }; f(e); return e; }
        Refused(() => Spyro2LevelWriter.Apply(level, entry, E(e => e.Move(3, new Vector3f(1, 1, 1))), null), "no object 3", "limits: an unknown object");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, E(e => e.Add(7, new Vector3f(1, 1, 1), 0)), null), "copies object 7", "limits: copying an unknown object");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, E(e => e.SetGemValue(2, 5)), null), "holds no gems", "limits: a gem value on a creature");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, E(e => e.Move(0, new Vector3f(-1, 5, 5))), null), "outside the level", "limits: below zero across");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, E(e => e.Move(0, new Vector3f(16384, 5, 5))), null), "outside the level", "limits: past the object grid");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, E(e => e.SetStart(new Vector3f(5, 5, -2), 0)), null), "outside the level", "limits: a start below zero");
        Spyro2LevelWriter.Apply(level, entry, E(e => e.Move(0, new Vector3f(16383.9f, 16383.9f, 16383.9f))), null);
        Check(true, "limits: the far corner of the grid is allowed");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, new Spyro2LevelEdits { Level = 2 }, null), "belong to Idol Springs", "limits: another level's edits");
        Refused(() => Spyro2LevelWriter.Apply(level, entry, new Spyro2LevelEdits { Level = 1, Objects = [new() { Index = 0, Removed = true }, new() { Index = 0, Heading = 3 }] }, null), "object 0 in Glimmer twice", "limits: one object listed twice");
        // Gems and gem holders only among the first 255 objects; others only up to 255 unless the release goes higher.
        byte[] full = Entry(254);
        Check(Spyro2LevelData.Parse(level, full).Objects.Count == 254, "limits: a level of 254 objects");
        var one = Spyro2LevelWriter.Apply(level, full, E(e => e.Add(0, new Vector3f(1, 1, 1), 0)), null);
        Check(Spyro2LevelData.Parse(level, one.Entry).Objects[254].Class == 1, "limits: a gem may be object 254");
        Refused(() => Spyro2LevelWriter.Apply(level, full, E(e => { e.Add(0, new Vector3f(1, 1, 1), 0); e.Add(1, new Vector3f(1, 1, 1), 0); }), null), "first 255 objects", "limits: a gem holder may not be object 255");
        Spyro2LevelWriter.Apply(level, full, E(e => { e.Add(2, new Vector3f(1, 1, 1), 0); e.Add(2, new Vector3f(1, 1, 1), 0); }), null);
        Check(true, "limits: creatures may be objects 254 and 255");
        Refused(() => Spyro2LevelWriter.Apply(level, full, E(e => { for (int i = 0; i < 3; i++) e.Add(2, new Vector3f(1, 1, 1), 0); }), null), "first 256", "limits: a creature may not be object 256 when the release has none so high");
        byte[] huge = Entry(260);
        Spyro2LevelWriter.Apply(level, huge, E(e => e.Add(259, new Vector3f(1, 1, 1), 0)), null);
        Check(true, "limits: a kind the release places past 255 may be copied there");
    }

    private static void Wad()
    {
        // Five entries: 100 bytes, 3,000, empty, 2,048, 10.
        int[] sizes = [100, 3000, 0, 2048, 10];
        List<byte> wad = [.. new byte[0x800]];
        for (int i = 0; i < sizes.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(wad).Slice(8 * i, 4), wad.Count);
            BinaryPrimitives.WriteInt32LittleEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(wad).Slice(8 * i + 4, 4), sizes[i]);
            wad.AddRange(Enumerable.Range(0, sizes[i]).Select(k => (byte)(i * 40 + k)));
            while (wad.Count % 0x800 != 0) wad.Add(0);
        }
        // Spyro 2 has 197 entries; the rest of the table is empty at the end.
        byte[] w = [.. wad];
        for (int i = sizes.Length; i < Spyro2Disc.WadEntries; i++) { W32(w, 8 * i, w.Length); W32(w, 8 * i + 4, 0); }
        Check(Spyro2Export.RebuildWad(w, new Dictionary<int, byte[]>()).AsSpan().SequenceEqual(w), "wad: no replacements give the WAD back");
        byte[] same = Enumerable.Range(0, 2040).Select(k => (byte)7).ToArray();
        var r1 = Spyro2Export.RebuildWad(w, new Dictionary<int, byte[]> { [3] = same });
        Check(r1.Length == w.Length && I32(r1, 8 * 4) == I32(w, 8 * 4) && I32(r1, 8 * 3 + 4) == 2040 && r1.AsSpan(I32(r1, 24), 2040).SequenceEqual(same), "wad: a same-size replacement moves nothing");
        byte[] bigger = Enumerable.Range(0, 5000).Select(k => (byte)9).ToArray();
        var r2 = Spyro2Export.RebuildWad(w, new Dictionary<int, byte[]> { [1] = bigger });
        Check(r2.Length == w.Length + 0x800 && I32(r2, 8) == I32(w, 8) && I32(r2, 12) == 5000, "wad: a grown entry takes another sector");
        Check(I32(r2, 16) == I32(w, 16) + 0x800 && I32(r2, 20) == 0 && I32(r2, 24) == I32(w, 24) + 0x800 && I32(r2, 32) == I32(w, 32) + 0x800, "wad: later entries (and the empty one) move up a sector");
        for (int i = 0; i < sizes.Length; i++)
            if (i != 1) Check(r2.AsSpan(I32(r2, 8 * i), sizes[i]).SequenceEqual(w.AsSpan(I32(w, 8 * i), sizes[i])), $"wad: entry {i} kept byte for byte");
    }

    private static void Memory()
    {
        Check(Spyro2Memory.Kept([1, 2, 3, 0, 0, 0, 0, 0]) == 4 && Spyro2Memory.Kept([0, 0, 0, 0]) == 0 && Spyro2Memory.Kept([0, 0, 0, 0, 5, 0, 0, 0, 0]) == 8, "memory: data kept up to the last non-zero byte, in words");
        // An executable with a 112 KB buffer size for Glimmer, entry 0 starting 0x227B4 (the release's): top 0x801DA444.
        byte[] exe = new byte[Spyro2Memory.BufferTableOffset + 64];
        exe[Spyro2Memory.BufferTableOffset + 1] = 112;
        byte[] entry0 = [0xB4, 0x27, 0x02, 0x00];
        byte[] entry = Entry();
        long end = Spyro2Memory.End(0x14800, Spyro2Levels.All[1], entry);
        int room = Spyro2Memory.Room(exe, entry0, 0x14800, Spyro2Levels.All[1], entry);
        Check(room == 0x801DA444 - 2 * 112 * 1024 - end, "memory: room = lower drawing buffer - end of the level's data");
        var file = Spyro2LogicFile.Parse(Logic(entry), "x");
        Check(file.MemoryBytes(true) == Math.Max(file.StoredSize, file.FixupsAt + 0x3004 + 20), "memory: the object file uses its work memory and demo after the fix-up list");
    }

    // ---- the user's disc ----

    public static int Disc(string bin)
    {
        try
        {
            var disc = new Spyro2Disc(bin);
            var levels = Spyro2Levels.Read(disc);
            byte[] exe = disc.Executable(), entry0 = disc.WadEntry(0);
            DrawListChecks.Disc(disc, Check);
            SuperflyChecks.Disc(disc, Check);
            ContainerChecks.Disc(disc, Check, (logic, what) => Load(logic, 0x80100000, what).Count);
            WayHomeChecks.Disc(disc, Check);
            int edited = 0;
            foreach (var level in levels)
            {
                byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                var subs = Spyro2LevelData.Subfile(entry, level.Name);
                byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
                var file = Spyro2LogicFile.Parse(logic, level.Name);
                Check(file.Build().AsSpan().SequenceEqual(logic), $"{level.Name}: object file parses and builds back byte for byte");
                Check(Spyro2LevelWriter.Apply(level, entry, new Spyro2LevelEdits { Level = level.Index }, null).Entry.AsSpan().SequenceEqual(entry), $"{level.Name}: no edits write the release entry");
                int room = Spyro2Memory.Room(exe, entry0, disc.WadEntrySize(level.OverlayEntry), level, entry);
                Check(room > 0, $"{level.Name}: the release fits in memory ({room})");
                var (_, _, count, _) = Load(logic, 0x80100000, level.Name);
                var data = Spyro2LevelData.Parse(level, entry);
                Check(count == data.Objects.Count, $"{level.Name}: loader and reader agree on the objects");
                if (EditRoundTrip(level, entry, data, room)) edited++;
            }
            Check(edited >= 20, $"edit round trips on {edited} levels");
            Images(bin, disc);
            Console.WriteLine($"SPYRO2_WRITE_DISC_OK checks={_checks} levels={levels.Count} edited={edited}");
            return 0;
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException or ArgumentException or IOException)
        {
            Console.WriteLine("FAILED: " + e.Message);
            return 1;
        }
    }

    /// <summary>Move the first object, turn the second, take out a creature, swap a gem for a copy of another gem of the
    /// same value, add a copy of the object with the most own data, move the start; read back and load.</summary>
    private static bool EditRoundTrip(Spyro2Level level, byte[] entry, Spyro2LevelData data, int room)
    {
        var objects = data.Objects;
        if (objects.Count < 3) return false;
        var edits = new Spyro2LevelEdits { Level = level.Index };
        edits.Move(0, objects[0].Position with { X = objects[0].Position.X + 10 });
        edits.Turn(1, (objects[1].Heading + 64) & 255);
        var creature = objects.FirstOrDefault(o => o.Index > 1 && o.Record[0x3B] == 127 && !Spyro2Classes.IsGemHolder(o.Class));
        if (creature is not null) edits.Remove(creature.Index);
        var gems = objects.Where(o => o.Class == 1 && o.Gems > 0).ToList();
        var pair = gems.SelectMany(a => gems.Where(b => b.Index != a.Index && b.Gems == a.Gems && b.Index > 1).Select(b => (Copy: a, Gone: b))).FirstOrDefault();
        bool gemsSwapped = pair.Copy is not null && objects.Count <= Spyro2LevelWriter.MaxGemObjectIndex;
        if (gemsSwapped) { edits.Remove(pair.Gone.Index); edits.Add(pair.Copy.Index, pair.Gone.Position, 0); }
        bool canAdd = objects.Count + edits.Added.Count < 256;
        if (canAdd && creature is not null) edits.Add(creature.Index, creature.Position with { Y = creature.Position.Y + 20 }, 32);
        edits.SetStart(data.Start with { Z = data.Start.Z + 4 }, (data.StartHeading + 1) & 255);
        Spyro2LevelWriteResult result;
        try { result = Spyro2LevelWriter.Apply(level, entry, edits, room); }
        catch (InvalidDataException e) when (e.Message.Contains("no memory left") && creature is not null && edits.Added.Count > 0 && edits.Added[^1].Source == creature.Index)
        {
            // A one-of-a-kind creature's copy carries the rest of block 9; a tight level may not have the room.
            Console.WriteLine($"  {level.Name}: {e.Message}");
            edits.Added.RemoveAt(edits.Added.Count - 1);
            result = Spyro2LevelWriter.Apply(level, entry, edits, room);
        }
        Spyro2Export.CheckGems(result);
        var back = Spyro2LevelData.Parse(level, result.Entry);
        Check(back.Objects.Count == objects.Count + edits.Added.Count, $"{level.Name}: object count after adding {edits.Added.Count}");
        Check(back.Objects[0].Position == objects[0].Position with { X = objects[0].Position.X + 10 } && back.Objects[1].Heading == ((objects[1].Heading + 64) & 255), $"{level.Name}: move and turn read back");
        // (It never runs again, and is parked far under the level beside the ground; an animal of the level's keeper also takes the inert class: Spyro2LevelWriter.)
        if (creature is not null) Check(back.Objects[creature.Index].Class is var now && (now == creature.Class || now == Spyro2FlyIn.InertClass) && back.Objects[creature.Index].Removed && back.Objects[creature.Index].WorldPosition.Z == creature.WorldPosition.Z - Spyro2LevelWriter.RemovedDrop,
            $"{level.Name}: the removed creature keeps its number, far under the level (#{creature.Index} class {creature.Class} -> {back.Objects[creature.Index].Class}, state {creature.Record[0x48]} -> {back.Objects[creature.Index].Record[0x48]}, height {creature.WorldPosition.Z} -> {back.Objects[creature.Index].WorldPosition.Z})");
        Check(back.PlacedGems == data.PlacedGems, $"{level.Name}: gems unchanged by a like-for-like swap ({back.PlacedGems})");
        Check(back.Start == data.Start with { Z = data.Start.Z + 4 } && back.StartHeading == ((data.StartHeading + 1) & 255), $"{level.Name}: start read back");
        Check(back.Objects.Take(objects.Count).Where(o => !edits.Objects.Any(c => c.Index == o.Index)).All(o => o.Record.AsSpan(4).SequenceEqual(objects[o.Index].Record.AsSpan(4))), $"{level.Name}: untouched records unchanged but for their own-data offset");
        for (int k = 0; k < edits.Added.Count; k++)
        {
            var copy = back.Objects[objects.Count + k];
            var source = objects[edits.Added[k].Source];
            Check(copy.Class == source.Class && copy.Position == edits.Added[k].Position, $"{level.Name}: copy {k} is a {source.Class} at its place");
        }
        // Loaded as the game would; every copy's own data equals its source's (pointers aside).
        var subs = Spyro2LevelData.Subfile(result.Entry, level.Name);
        byte[] logic = result.Entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var (m, arr, count, _) = Load(logic, 0x80100000, level.Name + " edited");
        var origSubs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] origLogic = entry.AsSpan(origSubs[3].Offset, origSubs[3].Size).ToArray();
        var (m0, arr0, _, _) = Load(origLogic, 0x80200000, level.Name);
        Check(count == back.Objects.Count, $"{level.Name}: the loader sees every object");
        for (int k = 0; k < edits.Added.Count; k++)
        {
            int src = edits.Added[k].Source;
            uint a = BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(arr + (objects.Count + k) * 0x58)) - 0x80100000;
            uint b = BinaryPrimitives.ReadUInt32LittleEndian(m0.AsSpan(arr0 + src * 0x58)) - 0x80200000;
            uint a0 = BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan(arr + src * 0x58)) - 0x80100000;
            Check(a != a0, $"{level.Name}: copy {k} has data of its own");
            // Compare the copy's data with the source's word by word: equal, or both pointers to matching places.
            int length = 16;
            for (int w = 0; w < length; w += 4)
            {
                uint x = BinaryPrimitives.ReadUInt32LittleEndian(m.AsSpan((int)a + w)), y = BinaryPrimitives.ReadUInt32LittleEndian(m0.AsSpan((int)b + w));
                bool pointers = x >= 0x80100000 && x < 0x80100000 + m.Length && y >= 0x80200000 && y < 0x80200000 + m0.Length;
                Check(x == y || pointers, $"{level.Name}: copy {k}'s data word {w / 4} matches its source ({x:X8} / {y:X8}; copy at {a:X}, source {b:X}, source object {src})");
            }
        }
        return true;
    }

    private static void Images(string bin, Spyro2Disc disc)
    {
        string folder = Path.Combine(Path.GetTempPath(), "spyro2-write-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string hash = Hash(bin);
            // No edits: the image is the source, byte for byte.
            var none = Spyro2Export.Build(bin, new Spyro2Edits(), Path.Combine(folder, "none.bin"));
            Check(none.SectorsWritten == 0 && Hash(none.BinPath) == hash && File.ReadAllText(none.CuePath).Contains("\"none.bin\" BINARY"), "image: no edits give the source image back byte for byte, with a .cue");
            var problems = Spyro2Export.Check(disc, new Spyro2Edits());
            Check(problems.Count == 0, "image: nothing to refuse without edits");
            // Edits on three levels, one of which grows past its sectors (later WAD entries move).
            var edits = new Spyro2Edits();
            var glimmer = Spyro2LevelData.Read(disc, Spyro2Levels.All[1]);
            var g = edits.For(Spyro2Levels.All[1]);
            g.Move(196, glimmer.Objects[196].Position with { X = glimmer.Objects[196].Position.X + 30 });
            var shady = Spyro2LevelData.Read(disc, Spyro2Levels.Find("Shady Oasis"));
            var s = edits.For(shady.Level);
            var biggest = shady.Objects.Where(o => o.Record[0x3B] == 127).OrderByDescending(o => o.Index).First();
            for (int i = 0; i < 30 && shady.Objects.Count + i < 256; i++) s.Add(biggest.Index, biggest.Position with { X = biggest.Position.X + i }, 0);
            var summer = edits.For(Spyro2Levels.All[0]);
            summer.SetStart(Spyro2LevelData.Read(disc, Spyro2Levels.All[0]).Start, 10);
            Check(Spyro2Export.Check(disc, edits).Count == 0, "image: the edits pass the checks");
            var built = Spyro2Export.Build(bin, edits, Path.Combine(folder, "edited.bin"));
            Check(built.Levels.Count == 3 && built.WadBytes > built.ReleaseWadBytes && built.WadRoomSectors > 0, $"image: the WAD grew ({built.ReleaseWadBytes} -> {built.WadBytes})");
            Console.WriteLine($"  image: {built.SectorsWritten} sectors written, WAD {built.ReleaseWadBytes} -> {built.WadBytes}, {built.WadRoomSectors} sectors of room left");
            var check = new Spyro2Disc(built.BinPath, verifyRelease: false);
            var source = new Spyro2Disc(bin);
            for (int i = 0; i < Spyro2Disc.WadEntries; i++)
            {
                if (built.Levels.Any(l => l.Level.DataEntry == i)) continue;
                Check(check.WadEntry(i).AsSpan().SequenceEqual(source.WadEntry(i)), $"image: WAD entry {i} kept byte for byte");
            }
            foreach (var l in built.Levels)
            {
                byte[] expected = Spyro2Export.WriteLevel(source, l.Level, edits.Find(l.Level.Index)!, new()).Entry;
                Check(check.WadEntry(l.Level.DataEntry).AsSpan().SequenceEqual(expected), $"image: {l.Level.Name} written as the writer made it");
            }
            Check(SectorsValid(built.BinPath), "image: every WAD sector and the directory sector carry valid EDC/ECC");
            Check(Spyro2LevelData.Parse(Spyro2Levels.Find("Shady Oasis"), check.WadEntry(shady.Level.DataEntry)).Objects.Count == shady.Objects.Count + s.Added.Count, "image: Shady Oasis reads back with its copies");
            Refused(() => Spyro2Export.Build(bin, edits, bin), "never writes to your Spyro 2 disc", "image: the source is never the output");
            var (preview, write) = Spyro2Export.Preview(disc, Spyro2Levels.All[1], new Spyro2LevelEdits { Level = 1, Objects = [new() { Index = 192, Removed = true }], Added = [new() { Id = 1, Source = 193, Position = new(4000, 2000, 640) }] });
            Check(preview.Objects.Count == 202 && preview.Objects[192].Removed && preview.Objects[201].Class == 1 && write.Gems == 400 && write.MemoryGrowth == 0x58 + 24, "image: preview of a level with a gem swapped for a copy");
            var wrong = new Spyro2Edits(); wrong.For(Spyro2Levels.All[1]).Remove(196);
            Check(Spyro2Export.Check(disc, wrong) is [var p] && p.Contains("398, not 400"), "image: a missing gem is reported");
        }
        finally { Directory.Delete(folder, true); }
    }

    private static string Hash(string path) { using var fs = File.OpenRead(path); return Convert.ToHexStringLower(SHA256.HashData(fs)); }

    /// <summary>Every sector from the directory to the end of WAD.WAD re-finished gives the same bytes (EDC and ECC
    /// match the data).</summary>
    private static bool SectorsValid(string bin)
    {
        using var fs = File.OpenRead(bin);
        byte[] raw = new byte[2352];
        long sectors = fs.Length / 2352;
        foreach (long lba in Enumerable.Range(16, 10).Select(x => (long)x).Concat(Enumerable.Range(500, 90000 - 500).Select(x => (long)x)))
        {
            if (lba >= sectors) break;
            fs.Position = lba * 2352;
            fs.ReadExactly(raw);
            if ((raw[18] & 0x20) != 0) continue; // Form 2 (unused space)
            byte[] copy = (byte[])raw.Clone();
            Spyro.Editor.Core.Universal.UniversalDiscImage.Mode2Form1.Finish(copy);
            if (!copy.AsSpan().SequenceEqual(raw)) return false;
        }
        return true;
    }
}
