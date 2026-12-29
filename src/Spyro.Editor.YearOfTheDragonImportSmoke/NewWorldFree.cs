using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Year of the Dragon's extra homeworld (<see cref="YearOfTheDragonNewWorld"/>) without a disc: the plan and its
/// refusals, the edits file, the level ids, and the executable on a synthetic one laid out as the release's (the tables'
/// copies, ids, return slots, names packed into the pool with the boss names' other pointers following, nothing in the
/// checked code changed, a second application refused).</summary>
static class NewWorldFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static int Off(uint a) => (int)(a - 0x80010000) + 0x800;

    /// <summary>The dragonfly eggs of a source level work in its copy too: each place remembers its own, no other's.</summary>
    static void DragonflyEggs(YotdNewWorldPlan plan)
    {
        const int source = 1, bit = 200, records = 0x400;
        byte[] overlay = JapanesePickups.Append(new byte[YearOfTheDragonFlyIn.FrameHookOffset + 64], YearOfTheDragonFlyIn.FrameHookOffset, source, records,
            [new(3, 700, bit, null, 100, 0)]);
        uint entry = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset));
        const uint logic = 0x80120000, egg = logic + records + 3 * 0x58;
        uint Row(int place) => YearOfTheDragonFlyIn.Bits + (uint)(32 * place + bit / 32 * 4);
        int[] Taken(int place)
        {
            var cpu = new ObjectivesCpu();
            cpu.Put(YearOfTheDragonObjectiveCode.OverlayBase, overlay);
            cpu.SetWord(YearOfTheDragonFlyIn.LevelWord, (uint)place);
            cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
            cpu.SetWord(YearOfTheDragonFlyIn.LogicFile, logic);
            for (int k = 0; k < 3; k++) { cpu.SetWord(YearOfTheDragonFlyIn.Spyro + (uint)(4 * k), 20000); cpu.SetWord(egg + 0x0C + (uint)(4 * k), 20000); }
            cpu.SetByte(egg + 0x36, 700 & 255); cpu.SetByte(egg + 0x37, 700 >> 8);
            cpu.SetWord(0x8006C744, 0x80180000); cpu.SetWord(0x8006C748, 0x80190000);
            cpu.Stubs[YearOfTheDragonFlyIn.DrawCentred] = 0;
            cpu.Call(entry);
            int[] rows = [.. Enumerable.Range(0, 40).Where(p => cpu.Word(Row(p)) == 1u << (bit & 31))];
            Check(rows.Length == 0 == (cpu.Byte(egg + 0x48) != 0xFD), "an egg goes away exactly when it is remembered");
            return rows;
        }
        Check(Taken(source).SequenceEqual([source]), "a level's dragonfly egg is collected and remembered in the level's bits");
        foreach (int place in (int[])[YearOfTheDragonNewWorld.HomeIndex, .. YearOfTheDragonNewWorld.LevelIndices])
            Check(Taken(place).SequenceEqual([place]), $"in place {place} of the extra homeworld it is collected too, and remembered in that place's bits");
        Check(Taken(5).Length == 0, "another level does not run it");
        var copied = YearOfTheDragonNewWorld.Copied(plan, [new(plan.Levels[0].Source, bit), new(plan.Home, 7), new(20, 9)]);
        Check(copied.OrderBy(e => e.Level).SequenceEqual([new HuntEgg(37, 7), new(38, bit)]), "the hunt's list has the copies' eggs");
    }

    /// <summary>A sign's words never lie where the game builds its next lists: in Spyro 2 they have two places of their own, in Year of the
    /// Dragon the top of the next half of the drawing memory (<see cref="YearOfTheDragonScreenText"/>).</summary>
    static void SignWords()
    {
        const int level = 2, records = 0x400; const uint objects = 0x80120000;
        foreach (bool third in new[] { false, true })
        {
            uint codeAt = third ? YearOfTheDragonObjectiveCode.OverlayBase : Spyro.Editor.Core.Spyro2.Spyro2Overlay.Base, sign = objects + (third ? (uint)records : 0u) + 3 * 0x58;
            int hook = third ? YearOfTheDragonFlyIn.FrameHookOffset : 0x40;
            byte[] before = new byte[0x80];
            if (!third) BinaryPrimitives.WriteUInt32LittleEndian(before.AsSpan(hook), 0x03E00008);
            byte[] overlay = JapanesePickups.Append(before, hook, level, third ? records : 0, [new(3, 700, -1, "Glide from the tower", 100, CrossoverBonus.Sign)]);
            var cpu = new ObjectivesCpu(); cpu.Put(codeAt, overlay);
            uint entry = codeAt + (uint)before.Length, spyro = third ? YearOfTheDragonFlyIn.Spyro : Spyro.Editor.Core.Spyro2.Spyro2FlyIn.Spyro;
            if (third) { cpu.SetWord(YearOfTheDragonFlyIn.LevelWord, level); cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue); cpu.SetWord(YearOfTheDragonFlyIn.LogicFile, objects); }
            else { cpu.SetWord(Spyro.Editor.Core.Spyro2.Spyro2ObjectiveExe.Level, level); cpu.SetWord(Spyro.Editor.Core.Spyro2.Spyro2FlyIn.Objects, objects); }
            for (int k = 0; k < 3; k++) { cpu.SetWord(spyro + (uint)(4 * k), 20000); cpu.SetWord(sign + 0x0C + (uint)(4 * k), 20000u + (k == 0 ? 600u : 0u)); }
            cpu.SetByte(sign + 0x36, 700 & 255); cpu.SetByte(sign + 0x37, 700 >> 8);
            cpu.Stubs[third ? 0x8004E8A4u : 0x8001B4B8u] = 0;
            uint cursor = third ? 0x8006C744u : Spyro.Editor.Core.Spyro2.Spyro2FlyIn.PrimitivePointer; const uint low = 0x80190000, half = 0x1C000;
            List<(uint From, uint To, string Text)> words = [];
            cpu.Handlers[third ? YearOfTheDragonFlyIn.DrawCentred : Spyro.Editor.Core.Spyro2.Spyro2FlyIn.DrawText] = c =>
            {
                string text = c.Text(c.Regs[4]); uint from = c.Word(cursor), to = from + (uint)((third ? 20 : 40) * text.Count(ch => ch != ' ') + (third ? 12 : 0));
                words.Add((from, to, text)); c.SetWord(cursor, to); return 0;
            };
            if (third) { cpu.SetWord(YearOfTheDragonScreenText.FirstStart, low); cpu.SetWord(YearOfTheDragonScreenText.SecondStart, low + half); cpu.SetWord(YearOfTheDragonScreenText.Size, half); }
            for (int picture = 0; picture < 6; picture++)
            {
                uint start = low + (uint)(picture & 1) * half;
                cpu.SetWord(cursor, start + 0x9000); cpu.SetWord(cursor + 4, start + half);
                if (third) cpu.SetWord(YearOfTheDragonScreenText.Environment, (picture & 1) == 0 ? 0x8006FCDCu : 0x8006FD50u);
                cpu.Call(entry);
                Check(words.Count == picture + 1 && cpu.Word(cursor) == start + 0x9000, "near a sign its words are written once a picture, and the game's own place stays");
            }
            uint end = codeAt + (uint)overlay.Length;
            Check(words.All(w => w.Text == "Flame to read") && words.Skip(1).Zip(words).All(p => p.First.From >= p.Second.To || p.Second.From >= p.First.To), "one picture's words are not written over the last one's");
            Check(third ? words.Select((w, i) => (w, i)).All(p => p.w.From >= low + (uint)(~p.i & 1) * half + cpu.Word(YearOfTheDragonScreenText.Size) && p.w.To <= low + (uint)(~p.i & 1) * half + half)
                : words.All(w => w.From >= entry && w.To <= end), third ? "they lie at the top of the half the next picture is built in" : "they lie in the program's own memory");
        }
    }

    public static int Run()
    {
        try
        {
            SignWords();
            var plan = YearOfTheDragonNewWorld.Default();
            Check(YearOfTheDragonNewWorld.Refusal(plan) == null, "the default plan (Sunrise Spring; Mushroom Speedway's doorway; Sunny Villa and Cloud Spires) is accepted");
            Check(YearOfTheDragonNewWorld.Sources(0).Select(l => l.Name).SequenceEqual(["Sunny Villa", "Cloud Spires", "Molten Crater", "Seashell Shore"]), "Sunrise Spring's ordinary levels are the sources");
            Check(YearOfTheDragonNewWorld.DoorwayLevels(0).Count == 7 && YearOfTheDragonNewWorld.DoorwayLevels(0).All(l => l.Index != 7), "Sunrise Spring's seven doorway levels (the boss is reached another way)");
            Check(YearOfTheDragonNewWorld.Refusal(new YotdNewWorldPlan { Home = 1, Levels = plan.Levels }) != null, "a level is not a homeworld to copy");
            Check(YearOfTheDragonNewWorld.Refusal(new YotdNewWorldPlan { Levels = [.. plan.Levels, new() { Source = 3, Name = "Third" }] }) is { } m && m.Contains("room for 2", StringComparison.Ordinal), "three levels are refused");
            Check(YearOfTheDragonNewWorld.Refusal(new YotdNewWorldPlan { WayBack = 1, Levels = plan.Levels }) is { } w && w.Contains("four different", StringComparison.Ordinal), "the way back on a copied level");
            Check(YearOfTheDragonNewWorld.Refusal(new YotdNewWorldPlan { Levels = [new() { Source = 10, Name = "A" }] }) != null, "a source of another homeworld");
            Check(YearOfTheDragonNewWorld.Refusal(new YotdNewWorldPlan { Name = "", Levels = plan.Levels }) != null, "an empty name");
            Check(YearOfTheDragonNewWorld.Refusal(new YotdNewWorldPlan { Home = 27, Entrance = 32, WayBack = 28, Levels = [new() { Source = 29, Name = "A" }, new() { Source = 30, Name = "B" }] }) == null, "Midnight Mountain with Harbor Speedway's doorway");
            Check(YearOfTheDragonNewWorld.IdOf(0) == 10 && YearOfTheDragonNewWorld.IdOf(1) == 11 && YearOfTheDragonNewWorld.IdOf(9) == 20 && YearOfTheDragonNewWorld.IdOf(35) == 48 && YearOfTheDragonNewWorld.IdOf(36) == 50, "level ids (the game's id table)");
            Check(YearOfTheDragonNewWorld.Rows(37) == (171, 172) && YearOfTheDragonNewWorld.Rows(39) == (175, 176), "the new places' WAD rows are the release's empty 171-176");

            DragonflyEggs(plan);

            // The edits file.
            string dir = Path.Combine(Path.GetTempPath(), "yotd-new-world-" + Guid.NewGuid().ToString("N"));
            try
            {
                var edits = new YotdEdits { NewWorld = plan };
                Check(!edits.IsEmpty, "edits with only a new world are not empty");
                string path = Path.Combine(dir, YotdEdits.FileName);
                edits.Write(path);
                Check(File.ReadAllText(path).Contains("\"newWorld\"", StringComparison.Ordinal), "saved as newWorld");
                Check(YotdEdits.Read(path).NewWorld is { Home: 0, Entrance: 5, WayBack: 4 } back && back.Levels.Select(l => l.Source).SequenceEqual([1, 2]), "read back");
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }

            // A synthetic executable with the release's layout around the tables.
            byte[] exe = new byte[380928];
            foreach (var (address, stride) in YearOfTheDragonNewWorld.Tables)
                for (int i = 0; i < 37; i++) for (int k = 0; k < stride; k++) exe[Off(address) + stride * i + k] = (byte)(i * 5 + k + 1);
            for (int i = 0; i < 40; i++) exe[Off(YearOfTheDragonNewWorld.IndexToId) + i] = i < 37 ? (byte)YearOfTheDragonNewWorld.IdOf(i) : (byte)0xFF;
            for (int id = 0; id < 0x47; id++) exe[Off(YearOfTheDragonNewWorld.IdToIndex) + id] = 0x27;
            for (int i = 0; i < 37; i++) exe[Off(YearOfTheDragonNewWorld.IdToIndex) + YearOfTheDragonNewWorld.IdOf(i)] = (byte)i;
            exe[Off(YearOfTheDragonNewWorld.IdToIndex) + 60] = 37; exe[Off(YearOfTheDragonNewWorld.IdToIndex) + 61] = 38;
            string[] names = [.. Enumerable.Range(0, 37).Select(i => $"Place {i}")];
            uint at = YearOfTheDragonNewWorld.NamePool;
            for (int i = 0; i < 37; i++)
            {
                byte[] t = Encoding.Latin1.GetBytes(names[i]); t.CopyTo(exe, Off(at));
                BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(YearOfTheDragonNewWorld.NameTable) + 4 * i), at);
                at += (uint)((t.Length + 4) & ~3);
            }
            Check(at <= YearOfTheDragonNewWorld.NamePoolEnd, "the synthetic names fit the pool, padded as the release's");
            for (int k = 0; k < 3; k++) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(YearOfTheDragonNewWorld.OtherNamePointers[k])), BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Off(YearOfTheDragonNewWorld.NameTable) + 4 * (7 + 9 * k))));
            byte[] r = YearOfTheDragonNewWorld.Executable(exe, plan);
            int[] sources = [0, 1, 2], places = [37, 38, 39];
            foreach (var (address, stride) in YearOfTheDragonNewWorld.Tables)
                for (int k = 0; k < 3; k++)
                    if (address != YearOfTheDragonNewWorld.ReturnSlots || k > 0)
                        Check(r.AsSpan(Off(address) + stride * places[k], stride).SequenceEqual(exe.AsSpan(Off(address) + stride * sources[k], stride)), $"table {address:X8}: {places[k]} has {sources[k]}'s entry");
            Check(places.All(p => r[Off(YearOfTheDragonNewWorld.HomeworldIds) + p] == 19), "the new places' homeworld id is 19 (Sunrise Spring's tens, never used by the game)");
            Check(YearOfTheDragonNewWorld.IdsOf(plan).SequenceEqual([19, 51, 52]) && Enumerable.Range(0, 3).All(k => r[Off(YearOfTheDragonNewWorld.IndexToId) + places[k]] == YearOfTheDragonNewWorld.IdsOf(plan)[k]), "indices to ids: 19, 51, 52");
            Check(r[Off(YearOfTheDragonNewWorld.IdToIndex) + 19] == 37 && r[Off(YearOfTheDragonNewWorld.IdToIndex) + 51] == 38 && r[Off(YearOfTheDragonNewWorld.IdToIndex) + 52] == 39,
                "ids to indices: the loading overlay's id table leads 19, 51 and 52 to the new places (it looks up ids below 60 only)");
            Check(r[Off(YearOfTheDragonNewWorld.IdToIndex) + 60] == 37 && r[Off(YearOfTheDragonNewWorld.IdToIndex) + 61] == 38 && r[Off(YearOfTheDragonNewWorld.IdToIndex) + 10] == 0 && r[Off(YearOfTheDragonNewWorld.IdToIndex) + 11] == 1,
                "the film ids (60 and up) and the game's own ids are left as they were");
            Check(YearOfTheDragonNewWorld.IdsOf(plan).All(id => id < YearOfTheDragonNewWorld.FirstFilmId && id % 10 is not (0 or 5 or 7 or 8)),
                "no new id is a film's, nor ends in a homeworld's, speedway's, boss's or Sparx level's digit");
            var midnight = new YotdNewWorldPlan { Home = 27, Entrance = 32, WayBack = 28, Levels = [new() { Source = 29, Name = "A" }, new() { Source = 30, Name = "B" }] };
            Check(YearOfTheDragonNewWorld.HomeIdOf(midnight) == 49 && YearOfTheDragonNewWorld.HomeIdOf(new YotdNewWorldPlan { Home = 9 }) == 29, "a copy of Midnight Mountain is 49, of Midday Garden 29");
            byte[] used = (byte[])exe.Clone(); used[Off(YearOfTheDragonNewWorld.IdToIndex) + 51] = 5;
            bool usedRefused = false;
            try { YearOfTheDragonNewWorld.Executable(used, plan); } catch (InvalidDataException) { usedRefused = true; }
            Check(usedRefused, "an id the executable already uses is refused");
            Check(r[Off(YearOfTheDragonNewWorld.ReturnSlots) + 37] == exe[Off(YearOfTheDragonNewWorld.ReturnSlots) + 5] && r[Off(YearOfTheDragonNewWorld.ReturnSlots) + 0] == exe[Off(YearOfTheDragonNewWorld.ReturnSlots) + 4],
                "return slots: back from the new homeworld Spyro walks out of the entrance's doorway (it leads there), into it out of the way back's");
            string Name(byte[] b, uint p) { int o = Off(p), e = Array.IndexOf(b, (byte)0, o); return Encoding.Latin1.GetString(b, o, e - o); }
            uint Ptr(byte[] b, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(Off(a)));
            Check(Enumerable.Range(0, 37).All(i => Name(r, Ptr(r, YearOfTheDragonNewWorld.NameTable + 4 * (uint)i)) == names[i]), "the game's 37 names kept (packed)");
            Check(Name(r, Ptr(r, YearOfTheDragonNewWorld.NameTable + 4 * 37)) == "Crystal Isles Home" && Name(r, Ptr(r, YearOfTheDragonNewWorld.NameTable + 4 * 38)) == "Glass Grotto" && Name(r, Ptr(r, YearOfTheDragonNewWorld.NameTable + 4 * 39)) == "Prism Peaks", "the three new names");
            Check(Enumerable.Range(0, 3).All(k => Name(r, Ptr(r, YearOfTheDragonNewWorld.OtherNamePointers[k])) == names[7 + 9 * k]), "the bosses' other name pointers follow their names");
            Check(Enumerable.Range(0, 40).All(i => Ptr(r, YearOfTheDragonNewWorld.NameTable + 4 * (uint)i) is >= YearOfTheDragonNewWorld.NamePool and < YearOfTheDragonNewWorld.NamePoolEnd), "every name in the pool");
            int checkedStart = Off(0x80012021), checkedEnd = Off(YearOfTheDragonNewWorld.CheckedCodeEnd);
            Check(r.AsSpan(checkedStart, checkedEnd - checkedStart + 1).SequenceEqual(exe.AsSpan(checkedStart, checkedEnd - checkedStart + 1)), "nothing in the code the game checks changes");
            bool refused = false;
            try { YearOfTheDragonNewWorld.Executable(r, plan); } catch (InvalidDataException) { refused = true; }
            Check(refused, "an executable that already has the new world is refused");
            // Random levels are called by their own names in the game (the Atlas, "Entering"), the extra homeworld's beside them.
            var random = new YotdEdits();
            void Made(int level, string name) => random.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[level], 0)).NewGround = new YotdNewGround { Name = $"a random level ({name}, seed 7)", Sectors = [1], Collision = [1] };
            Made(1, "SOGGY FEN"); Made(7, "OLD MINES"); Made(20, "A MUCH TOO LONG NAME"); Made(18, "SILVER COURT");
            byte[] renamed = YearOfTheDragonNewWorld.WithLevelNames(exe, random), withWorld = YearOfTheDragonNewWorld.Executable(renamed, plan);
            foreach (byte[] b in (byte[][])[renamed, withWorld])
                Check(Name(b, Ptr(b, YearOfTheDragonNewWorld.NameTable + 4)) == "Soggy Fen" && Name(b, Ptr(b, YearOfTheDragonNewWorld.OtherNamePointers[0])) == "Old Mines" && Name(b, Ptr(b, YearOfTheDragonNewWorld.NameTable + 4 * 18)) == "Silver Court Home"
                    && Enumerable.Range(0, 37).Where(i => i is not 1 and not 7 and not 18).All(i => Name(b, Ptr(b, YearOfTheDragonNewWorld.NameTable + 4 * (uint)i)) == names[i]), "random levels carry their own names, the others and one that is too long keep the game's");
            Check(Name(withWorld, Ptr(withWorld, YearOfTheDragonNewWorld.NameTable + 4 * 38)) == "Glass Grotto", "the extra homeworld's names go after them");
            Check(ReferenceEquals(YearOfTheDragonNewWorld.WithLevelNames(exe, new YotdEdits()), exe), "without random levels the names are left as they are");
            for (int i = 0; i < 37; i++) Made(i, $"DISTANT FOREST {(char)('A' + i % 26)}{(i > 25 ? "B" : "")}");
            byte[] full = YearOfTheDragonNewWorld.WithLevelNames(exe, random);
            Check(Enumerable.Range(0, 37).Select(i => Name(full, Ptr(full, YearOfTheDragonNewWorld.NameTable + 4 * (uint)i))).Distinct().Count() == 37, "a full list keeps the game's names for the rest, no two alike");
            var longNames = new YotdNewWorldPlan { Name = new string('A', 24), Levels = [new() { Source = 1, Name = new string('B', 24) }, new() { Source = 2, Name = new string('C', 24) }] };
            Check(YearOfTheDragonNewWorld.Refusal(longNames) == null, "24-letter names are allowed by the plan");
            Program_();
            Console.WriteLine($"YOTD_NEW_WORLD_FREE_OK checks={checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    /// <summary>The new homeworld's program: one sector at the end of its code, the doorway marker class sent through it;
    /// run on the test R3000 it marks the place a homeworld and gives it its source's id (only while the id is its own),
    /// then goes on to the marker's code.</summary>
    static void Program_()
    {
        const uint Base = YearOfTheDragonForeignWriter.OverlayBase, Marker = Base + 0x2000, Spawn = Base + 0x2400;
        byte[] overlay = new byte[0x3000];
        uint end = Base + 0x2F00, table = Base + 0x1800;
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(4), end);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(8), table);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(YearOfTheDragonNewWorld.SpawnWord), Spawn);
        for (int c = 0; c < 1024; c++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x1800 + 4 * c), (c == YearOfTheDragonNewWorld.HookClass ? Marker : c == 1 ? 0x80075000u : 0u) ^ end);
        Check(!YearOfTheDragonNewWorld.Carries(overlay), "a homeworld's code carries no new-world program");
        byte[] added = YearOfTheDragonNewWorld.AddProgram(overlay, 19, 10, 0, "Test");
        uint at = Base + (uint)overlay.Length;
        Check(added.Length == overlay.Length + YearOfTheDragonNewWorld.Sector && YearOfTheDragonNewWorld.Carries(added) && added.AsSpan(0x14, 0x1800 - 0x14).SequenceEqual(overlay.AsSpan(0x14, 0x1800 - 0x14))
            && added.AsSpan(0, 0x10).SequenceEqual(overlay.AsSpan(0, 0x10)) && added.AsSpan(0x2800, overlay.Length - 0x2800).SequenceEqual(overlay.AsSpan(0x2800)),
            "one sector added at the end, its mark first; the code before it unchanged but the class table and header word 4");
        var (words, spawnEntry) = YearOfTheDragonNewWorld.Program(at, Marker, Spawn, 19, 10, 0, YearOfTheDragonNewWorld.LevelIds);
        Check(BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(YearOfTheDragonNewWorld.SpawnWord)) == spawnEntry && spawnEntry > at + 4,
            "the object maker (header word 4, which the loader calls before the first frame) runs the program's second entry");
        uint after = YearOfTheDragonForeignWriter.ClassTable(added, "Test", out _)[YearOfTheDragonNewWorld.HookClass];
        Check(after == at + 4, "the doorway marker class runs the program's first entry");
        Check(words.SequenceEqual(added.AsSpan(overlay.Length, 4 * words.Length).ToArray().Chunk(4).Select(b => BinaryPrimitives.ReadUInt32LittleEndian(b))) && 4 * words.Length <= YearOfTheDragonNewWorld.Sector,
            "the program as written, in one sector");
        bool twice = false;
        try { YearOfTheDragonNewWorld.AddProgram(added, 19, 10, 0, "Test"); } catch (InvalidDataException) { twice = true; }
        Check(twice, "a homeworld's code that carries it already is refused");
        bool noMarker = false;
        byte[] bare = (byte[])overlay.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(bare.AsSpan(0x1800 + 4 * YearOfTheDragonNewWorld.HookClass), 0u ^ end);
        try { YearOfTheDragonNewWorld.AddProgram(bare, 19, 10, 0, "Test"); } catch (InvalidDataException) { noMarker = true; }
        Check(noMarker, "a homeworld without doorway marker code is refused");
        ObjectivesCpu Cpu(uint id, uint flag, uint prev)
        {
            var cpu = new ObjectivesCpu();
            cpu.Put(at, words);
            cpu.Stubs[Marker] = null; cpu.Stubs[Spawn] = null;
            cpu.SetWord(YearOfTheDragonNewWorld.LevelId, id);
            cpu.SetWord(YearOfTheDragonNewWorld.HomeworldFlag, flag);
            cpu.SetWord(YearOfTheDragonNewWorld.PreviousId, prev);
            // The return table: Sunny Villa's copy (38) slot 5, Cloud Spires' copy (39) slot 6, Sunrise Spring (0) slot 4.
            cpu.SetByte(YearOfTheDragonNewWorld.ReturnSlots + 38, 5); cpu.SetByte(YearOfTheDragonNewWorld.ReturnSlots + 39, 6); cpu.SetByte(YearOfTheDragonNewWorld.ReturnSlots + 0, 4);
            foreach (var (slot, x, y, z, h) in new[] { (5, 1000, 2000, 300, 0x40), (6, 1500, -100, 350, 0xC0), (4, 900, 800, 310, 0x10) })
            {
                uint place = YearOfTheDragonNewWorld.ReturnPlaces + 8 * (uint)slot;
                cpu.SetByte(place, (byte)x); cpu.SetByte(place + 1, (byte)(x >> 8)); cpu.SetByte(place + 2, (byte)y); cpu.SetByte(place + 3, (byte)(y >> 8));
                cpu.SetByte(place + 4, (byte)z); cpu.SetByte(place + 5, (byte)(z >> 8));
                cpu.SetByte(YearOfTheDragonNewWorld.ReturnHeadings + (uint)slot, (byte)h);
            }
            foreach (uint a in new[] { YearOfTheDragonNewWorld.SpyroPosition, YearOfTheDragonNewWorld.SpyroPositionAgain }) { cpu.SetWord(a, 7); cpu.SetWord(a + 4, 8); cpu.SetWord(a + 8, 9); }
            cpu.Regs[4] = 0x80100000; cpu.Regs[5] = 7;
            return cpu;
        }
        (uint Flag, uint Id, bool Went) Run(ObjectivesCpu cpu, uint entry, uint then)
        {
            int before = cpu.Calls.Count;
            cpu.Call(entry);
            return (cpu.Word(YearOfTheDragonNewWorld.HomeworldFlag), cpu.Word(YearOfTheDragonNewWorld.LevelId), cpu.Calls.Skip(before).Any(c => c.At == then && c.A0 == 0x80100000 && c.A1 == 7));
        }
        (int X, int Y, int Z, uint H, uint H2, byte B) Spyro(ObjectivesCpu cpu) => ((int)cpu.Word(YearOfTheDragonNewWorld.SpyroPosition), (int)cpu.Word(YearOfTheDragonNewWorld.SpyroPosition + 4), (int)cpu.Word(YearOfTheDragonNewWorld.SpyroPosition + 8),
            cpu.Word(YearOfTheDragonNewWorld.SpyroHeadings[0]), cpu.Word(YearOfTheDragonNewWorld.SpyroHeadings[1]), cpu.Byte(YearOfTheDragonNewWorld.SpyroHeadingByte));
        bool Again(ObjectivesCpu cpu) => cpu.Word(YearOfTheDragonNewWorld.SpyroPositionAgain) == cpu.Word(YearOfTheDragonNewWorld.SpyroPosition) && cpu.Word(YearOfTheDragonNewWorld.SpyroPositionAgain + 8) == cpu.Word(YearOfTheDragonNewWorld.SpyroPosition + 8);
        foreach (var (entry, then, what) in new[] { (at + 4, Marker, "the marker's code"), (spawnEntry, Spawn, "the object maker") })
        {
            Check(Run(Cpu(19, 0, 0), entry, then) == (1, 10, true), $"loaded by its own id: a homeworld, with its source's id, and {what} runs (with its arguments)");
            Check(Run(Cpu(10, 1, 0), entry, then) == (1, 10, true), $"{what}: every later call the same");
            Check(Run(Cpu(51, 1, 0), entry, then) == (1, 51, true), $"{what}: a doorway's id written by the game (the way to a new level) is left alone");
            Check(Run(Cpu(52, 0, 0), entry, then) == (1, 52, true), $"{what}: the homeworld word is set whatever it was");
        }
        var fromSv = Cpu(19, 0, 51);
        Run(fromSv, spawnEntry, Spawn);
        Check(Spyro(fromSv) == (4000, 8000, 1200, 0x400, 0x400, 0x40) && Again(fromSv), "back from the first new level (id 51): Spyro stands at its doorway's return place (slot 5, quarters x 4) facing its heading, both position words");
        var fromCs = Cpu(19, 0, 52);
        Run(fromCs, spawnEntry, Spawn);
        Check(Spyro(fromCs) == (6000, -400, 1400, 0xC00, 0xC00, 0xC0), "back from the second (id 52): slot 6, a negative quarter kept negative");
        var fromHome = Cpu(19, 0, 10);
        Run(fromHome, spawnEntry, Spawn);
        Check(Spyro(fromHome) == (3600, 3200, 1240, 0x100, 0x100, 0x10), "in from Sunrise Spring (id 10) by the entrance: the homeworld's own slot (the way back's: its doorway leads home)");
        var other = Cpu(19, 0, 13);
        Run(other, spawnEntry, Spawn);
        Check(Spyro(other) == (7, 8, 9, 0, 0, 0), "from anywhere else (a Load Game, another level): the game's own start");
        Run(fromSv, spawnEntry, Spawn);
        fromSv.SetWord(YearOfTheDragonNewWorld.SpyroPosition, 55);
        Run(fromSv, spawnEntry, Spawn);
        Check(fromSv.Word(YearOfTheDragonNewWorld.SpyroPosition) == 55, "once per load: the object maker's later calls leave Spyro alone");
        var marker = Cpu(19, 0, 51);
        Run(marker, at + 4, Marker);
        Check(Spyro(marker).X == 7, "the marker's entry never moves Spyro");

        // A homeworld whose code carries the dragons' and orbs' program: it stays last (the Atlas finds it at the end).
        YotdObjectivePlaced[] placed = [new(0, 255, YotdObjectiveKind.Dragon), new(1, 254, YotdObjectiveKind.Orb)];
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = 0x2FE, [YotdObjectiveKind.Orb] = 0x2E6 };
        byte[] withObjectives = YearOfTheDragonObjectiveCode.AddToOverlay(overlay, "Test", placed, classes);
        byte[] both = YearOfTheDragonNewWorld.AddProgram(withObjectives, 19, 10, 0, "Test");
        int block = YearOfTheDragonObjectiveCode.BlockBytes(placed);
        Check(both.Length == withObjectives.Length + YearOfTheDragonNewWorld.Sector && BinaryPrimitives.ReadUInt32LittleEndian(both.AsSpan(both.Length - block)) == YearOfTheDragonObjectiveCode.Magic
            && BinaryPrimitives.ReadUInt32LittleEndian(both.AsSpan(overlay.Length)) == YearOfTheDragonNewWorld.Magic, "with the dragons' and orbs' program: this one first, theirs last (where the Atlas finds it)");
        Check(YearOfTheDragonObjectiveCode.Read(both).SequenceEqual(placed), "their table kept");
        var labels = YearOfTheDragonObjectiveCode.Program(placed, Base + (uint)(both.Length - block)).Labels;
        var bothTable = YearOfTheDragonForeignWriter.ClassTable(both, "Test", out _);
        Check(bothTable[0x2FE] == labels["UpdateDragon"] && bothTable[0x2E6] == labels["UpdateOrb"] && bothTable[YearOfTheDragonNewWorld.HookClass] == Base + (uint)overlay.Length + 4,
            "their classes run their program where it now is; the marker class runs this one");
        Check(both.AsSpan(overlay.Length, 4 * words.Length).SequenceEqual(added.AsSpan(overlay.Length, 4 * words.Length)), "this program the same as without theirs");

        const uint previousFrame = 0x80075210;
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), previousFrame);
        const string caption = "RESCUED TEST";
        byte[] withRescue = YearOfTheDragonObjectiveCode.AddToOverlay(overlay, "Test", placed, classes, rescueCamera: true, rescueCaption: caption);
        byte[] transplanted = YearOfTheDragonNewWorld.AddProgram(withRescue, 19, 10, 0, "Test");
        int objectives = transplanted.Length - block;
        Check(transplanted.Length == withRescue.Length + YearOfTheDragonNewWorld.Sector
            && YearOfTheDragonRescueCamera.Precedes(transplanted, objectives), "the rescue camera follows the relocated doorway and still wraps the level");
        int camera = objectives - YearOfTheDragonRescueCamera.CaptionBytes;
        Check(BinaryPrimitives.ReadUInt32LittleEndian(transplanted.AsSpan(camera + 4)) == previousFrame
            && YearOfTheDragonObjectiveCode.Read(transplanted).SequenceEqual(placed)
            && YearOfTheDragonRescueCamera.ReadCaption(transplanted, objectives) == caption,
            "the transplanted rescue keeps the frame hook, its title and the Atlas placements");

        byte[] counterArt = [0, 0, 8, 0, 0, 8, 118, 23];
        byte[] withTrails = YearOfTheDragonObjectiveCode.AddToOverlay(overlay, "Test", placed, classes,
            rescueCamera: true, rescueCaption: caption, voiced: true, orbTrails: true, orbHud: true, departureEffects: true,
            counterArt: counterArt, rescueActorSight: true);
        byte[] movedTrails = YearOfTheDragonNewWorld.AddProgram(withTrails, 19, 10, 0, "Test");
        int movedObjectives = movedTrails.Length - block;
        byte[] cameraStripped = YearOfTheDragonRescueCamera.Strip(movedTrails, movedObjectives, true);
        byte[] hudStripped = YearOfTheDragonOrbHud.Strip(cameraStripped, out bool hadHud);
        byte[] trailsStripped = YearOfTheDragonOrbTrails.Strip(hudStripped, out bool hadTrails);
        int hudStart = cameraStripped.Length - YearOfTheDragonOrbHud.StorageBytes;
        int trailStart = hudStripped.Length - YearOfTheDragonOrbTrails.Sector;
        Check(hadHud && hadTrails && movedTrails.Length == withTrails.Length + YearOfTheDragonNewWorld.Sector
            && YearOfTheDragonObjectiveCode.Read(movedTrails).SequenceEqual(placed)
            && YearOfTheDragonRescueCamera.ReadCaption(movedTrails, movedObjectives) == caption
            && YearOfTheDragonRescueCamera.ReadCounter(movedTrails, movedObjectives)?.SequenceEqual(counterArt) == true
            && YearOfTheDragonRescueCamera.HasActorSight(movedTrails, movedObjectives)
            && BinaryPrimitives.ReadUInt32LittleEndian(cameraStripped.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == Base + (uint)hudStart + 12
            && BinaryPrimitives.ReadUInt32LittleEndian(hudStripped.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == Base + (uint)trailStart + 8
            && BinaryPrimitives.ReadUInt32LittleEndian(trailsStripped.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == previousFrame,
            "the relocated doorway, orb counter and trails, rescue scene and counter, and Atlas retain their hook chain");

        byte[] roomInOriginal = new byte[0x9000];
        overlay.CopyTo(roomInOriginal, 0);
        const int paddingStart = 0x8A40;
        const uint newEnd = Base + paddingStart;
        var nativeTable = YearOfTheDragonForeignWriter.ClassTable(overlay, "Test", out int tableOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(roomInOriginal.AsSpan(4), newEnd);
        for (int i = 0; i < nativeTable.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(roomInOriginal.AsSpan(tableOffset + 4 * i), nativeTable[i] ^ newEnd);
        byte[] pocketRescue = YearOfTheDragonObjectiveCode.AddToOverlay(roomInOriginal, "Test", placed, classes,
            rescueCamera: true, orbHud: true);
        byte[] movedPocket = YearOfTheDragonNewWorld.AddProgram(pocketRescue, 19, 10, 0, "Test");
        int pocketObjectives = movedPocket.Length - block;
        Check(movedPocket.Length == pocketRescue.Length + YearOfTheDragonNewWorld.Sector
            && YearOfTheDragonRescueCamera.Precedes(movedPocket, pocketObjectives)
            && YearOfTheDragonObjectiveCode.Read(movedPocket).SequenceEqual(placed)
            && BinaryPrimitives.ReadUInt32LittleEndian(movedPocket.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == Base + paddingStart + 8,
            "the rescue reuses the same native padding when a new homeworld rebinds its hooks");
        byte[] pocketStripped = YearOfTheDragonRescueCamera.Strip(movedPocket, pocketObjectives, true);
        byte[] pocketHudStripped = YearOfTheDragonOrbHud.Strip(pocketStripped, out bool movedHud);
        Check(movedHud && pocketHudStripped.AsSpan(paddingStart, roomInOriginal.Length - paddingStart).IndexOfAnyExcept((byte)0) < 0
            && BinaryPrimitives.ReadUInt32LittleEndian(pocketHudStripped.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == previousFrame,
            "removing the inline camera and relocated orb counter restores the underlying level frame hook");
        const byte farewell = 83;
        YotdObjectivePlaced[] dense = [.. placed, .. Enumerable.Range(0, 64)
            .Select(i => new YotdObjectivePlaced(11, i, YotdObjectiveKind.Orb))];
        byte[] silhouettes =
        [
            67, 0, 1, 0,
            240, 16, 240, 16, 0, 16,
            240, 16, 224, 32, 16, 32,
            240, 16, 240, 16, 32, 48,
            0xFF, 0xFF, 0, 0,
        ];
        byte[] pocketVoice = YearOfTheDragonObjectiveCode.AddToOverlay(roomInOriginal, "Test", dense, classes,
            rescueCamera: true, orbHud: true, localDeparture: farewell, compactVoice: true, compactHud: true,
            compactShots: true, rescueActorSight: true, actorBounds: silhouettes);
        byte[] movedVoice = YearOfTheDragonNewWorld.AddProgram(pocketVoice, 19, 10, 0, "Test");
        int voiceObjectives = movedVoice.Length - YearOfTheDragonObjectiveCode.BlockBytes(dense);
        byte[] voiceStripped = YearOfTheDragonRescueCamera.Strip(movedVoice, voiceObjectives, true);
        byte[] voiceHudStripped = YearOfTheDragonOrbHud.Strip(voiceStripped, out bool keptHud);
        Check(movedVoice.Length == pocketVoice.Length + YearOfTheDragonNewWorld.Sector && keptHud
            && YearOfTheDragonObjectiveCode.Read(movedVoice).SequenceEqual(dense)
            && YearOfTheDragonRescueCamera.HasActorSight(movedVoice, voiceObjectives)
            && YearOfTheDragonObjectiveCode.ReadActorBounds(movedVoice, voiceObjectives).SequenceEqual(silhouettes)
            && YearOfTheDragonRescueCamera.CompactHud(movedVoice, voiceObjectives)
            && YearOfTheDragonRescueCamera.CompactShots(movedVoice, voiceObjectives)
            && YearOfTheDragonRescueCamera.ReadLocalDeparture(movedVoice, voiceObjectives) == farewell
            && voiceHudStripped.AsSpan(paddingStart, roomInOriginal.Length - paddingStart).IndexOfAnyExcept((byte)0) < 0
            && BinaryPrimitives.ReadUInt32LittleEndian(voiceHudStripped.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == previousFrame,
            "moving a spoken rescue rebinds its shots and silhouettes and preserves both HUDs and the progress table");

        int packedTable = YearOfTheDragonObjectiveCode.PackedTableAt(roomInOriginal, dense.Length);
        byte[] packed = YearOfTheDragonObjectiveCode.AddToOverlay(roomInOriginal, "Test", dense, classes, packedTableAt: packedTable);
        byte[] movedPacked = YearOfTheDragonNewWorld.AddProgram(packed, 19, 10, 0, "Test");
        Check(packedTable > 0 && movedPacked.Length == packed.Length + YearOfTheDragonNewWorld.Sector
            && YearOfTheDragonObjectiveCode.ReadPackedTableAt(movedPacked, movedPacked.Length - YearOfTheDragonObjectiveCode.Sector) == packedTable
            && YearOfTheDragonObjectiveCode.Read(movedPacked).SequenceEqual(dense),
            "relocating an Atlas program keeps the packed campaign table and its one-sector footprint");

        // Spyro's stand-off from a dragon goes along: with a sector of its own, and with the one every level shares.
        int asked = 0;
        byte[] ownStand = YearOfTheDragonObjectiveCode.AddToOverlay(overlay, "Test", placed, classes, rescueCamera: true, rescueCaption: caption,
            standOff: true, standOffSector: true);
        byte[] movedStand = YearOfTheDragonNewWorld.AddProgram(ownStand, 19, 10, 0, "Test");
        uint standAt = Base + (uint)(overlay.Length + YearOfTheDragonNewWorld.Sector) + 4;
        Check(movedStand.Length == ownStand.Length + YearOfTheDragonNewWorld.Sector
            && YearOfTheDragonObjectiveCode.StandsOff(movedStand, movedStand.Length - block, standAt)
            && Enumerable.Range(0, YearOfTheDragonStandOff.Bytes / 4).All(i => BinaryPrimitives.ReadUInt32LittleEndian(movedStand.AsSpan((int)(standAt - Base) + 4 * i)) == YearOfTheDragonStandOff.Words(standAt)[i])
            && YearOfTheDragonObjectiveCode.Read(movedStand).SequenceEqual(placed), "a dragon's stand-off in a sector of its own moves with the level's code");
        byte[] sharedStand = YearOfTheDragonObjectiveCode.AddToOverlay(overlay, "Test", placed, classes,
            standOff: true, needResidentStandOff: at => asked = at);
        Check(asked > 0, "a level without space for the stand-off asks for the shared one");
        YearOfTheDragonObjectiveCode.StandOffFirst(sharedStand, asked, YearOfTheDragonCompactRescueHud.StandOffAddress);
        byte[] movedShared = YearOfTheDragonNewWorld.AddProgram(sharedStand, 19, 10, 0, "Test");
        Check(YearOfTheDragonObjectiveCode.StandsOff(movedShared, movedShared.Length - block, YearOfTheDragonCompactRescueHud.StandOffAddress),
            "a dragon that uses the shared stand-off still does in the extra homeworld");
    }
}
