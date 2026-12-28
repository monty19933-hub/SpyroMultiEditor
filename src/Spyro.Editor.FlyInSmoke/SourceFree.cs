using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks that need no disc (the regression gate's): which levels are offered, the edits, the overlay hook (and its
/// chaining with the objectives' program), and the program itself run on a test CPU against the game's addresses.</summary>
static class SourceFree
{
    static int _checks;
    static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("FAILED: " + what);
    }

    public static int Run()
    {
        Levels();
        Edits();
        Overlay();
        Flight();
        Skip();
        CameraInFront();
        Interrupted();
        Loading();
        StandInClasses();
        InertStandIns();
        // Year of the Dragon's fly-in (YotdFlyInChecks.cs).
        YotdFlyInChecks.Run(Check);
        LettersOwnAreas();
        return _checks;
    }

    /// <summary>The fly-in's letters go into its own two areas, one per frame buffer, never at the game's primitive pointer
    /// (2026-11-30: seed 4242's Zephyr stopped a second or two at a time with noise along the top of the screen: the game
    /// runs the levels' update after starting the GPU on a frame, with its pointer at the end of that frame's buffer, and
    /// the letters written there were linked into the next frame while the frame after next was built over them; the
    /// GPU's DMA was seen at address 3). DrawText as the game's: writes at the pointer, 40 bytes a letter, moves it on.</summary>
    static void LettersOwnAreas()
    {
        var plan = SamplePlan();
        var game = new Game(plan);
        List<(uint At, string Text, uint A0)> writes = [];
        game.Cpu.Put(Spyro2FlyIn.TreasureFoundText, System.Text.Encoding.ASCII.GetBytes("Treasure Found\0"));
        game.Cpu.Stubs.Remove(Spyro2FlyIn.DrawText);
        game.Cpu.Handlers[Spyro2FlyIn.DrawText] = cpu =>
        {
            uint at = cpu.Word(Spyro2FlyIn.PrimitivePointer);
            string text = cpu.Text(cpu.Regs[4]);
            writes.Add((at, text, cpu.Regs[4]));
            cpu.SetWord(Spyro2FlyIn.PrimitivePointer, at + (uint)(Spyro2FlyIn.LetterBytes * Spyro2FlyIn.Letters(text)));
            return 0;
        };
        const uint TailA = 0x801D6E44, EndA = 0x801DA444, TailB = 0x801BB0FC, EndB = 0x801BE444;
        uint area0 = game.Labels["TextArea0"], area1 = game.Labels["TextArea1"];
        int bytes = Spyro2FlyIn.TextAreaBytes(plan.Title);
        bool In(uint at, uint area) => at >= area && at + Spyro2FlyIn.LetterBytes * Spyro2FlyIn.Letters(plan.Title) <= area + bytes;
        bool kept = true, own = true, inOrder = true; int frames = 0;
        uint longest = 0;
        for (int f = 0; f < 400 && game.Phase != Spyro2FlyIn.Done; f++, frames++)
        {
            var (tail, end) = f % 2 == 0 ? (TailA, EndA) : (TailB, EndB);
            game.Cpu.SetWord(Spyro2FlyIn.PrimitivePointer, tail); game.Cpu.SetWord(Spyro2FlyIn.PrimitiveEnd, end);
            int before = writes.Count;
            game.Frame();
            kept &= game.Cpu.Word(Spyro2FlyIn.PrimitivePointer) == tail;
            var mine = writes.Skip(before).ToList();
            uint area = f % 2 == 0 ? area0 : area1;
            foreach (var w in mine) longest = Math.Max(longest, w.At + (uint)(Spyro2FlyIn.LetterBytes * Spyro2FlyIn.Letters(w.Text)) + Spyro2FlyIn.AfterAt + 2 - area);
            own &= mine.Count > 0 && mine.All(w => w.At >= area && w.At < area + bytes) && mine[0].At == area;
            inOrder &= mine.Zip(mine.Skip(1)).All(p => p.Second.At == p.First.At + (uint)(Spyro2FlyIn.LetterBytes * Spyro2FlyIn.Letters(p.First.Text)));
        }
        Check(kept, $"every frame ({frames}): the game's primitive pointer is left as it was");
        Check(own, "every frame: its letters in its own area for the frame's buffer (the two alternate), from the area's start");
        Check(inOrder, "every frame: the letters one after another");
        Check(writes.All(w => w.At != TailA && w.At != TailB), "never at the end of the frame the GPU is drawing (where they were overwritten)");
        Check(game.Phase == Spyro2FlyIn.Done && writes.Any(w => w.Text == "Entering Colossus...") && writes.Any(w => w.A0 == Spyro2FlyIn.TreasureFoundText) && writes.Any(w => w.Text == "31"), "the title, then \"Treasure Found\" and the count, all in the areas, to the fly-in's end");
        Check(area1 - area0 >= longest && area1 - area0 == bytes + Spyro2FlyIn.AfterLetters, $"room behind the last letter for what the game writes there ({longest} of {area1 - area0} bytes)");
        Check(In(area0, area0) && area1 >= area0 + (uint)bytes, "two areas, each room for a frame's letters and the title again");
        // A frame whose update runs twice: the second title goes on after the first; a third finds no room and draws none.
        var twice = new Game(plan);
        int calls = 0;
        twice.Cpu.Stubs.Remove(Spyro2FlyIn.DrawText);
        twice.Cpu.Handlers[Spyro2FlyIn.DrawText] = cpu => { calls++; uint at = cpu.Word(Spyro2FlyIn.PrimitivePointer); cpu.SetWord(Spyro2FlyIn.PrimitivePointer, at + (uint)(Spyro2FlyIn.LetterBytes * Spyro2FlyIn.Letters(cpu.Text(cpu.Regs[4])))); return 0; };
        twice.Cpu.SetWord(Spyro2FlyIn.PrimitivePointer, TailA); twice.Cpu.SetWord(Spyro2FlyIn.PrimitiveEnd, EndA);
        for (int k = 0; k < 6; k++) twice.Frame();
        Check(calls >= 2 && calls < 6, $"the same buffer's frame again and again: letters while they fit, then none ({calls} of 6 drawn)");
        byte[] overlay = new byte[0x5000];
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x1234), 0x03E00008);
        byte[] withAreas = Spyro2FlyIn.AddToOverlay(overlay, Spyro2Overlay.Base + 0x1234, plan);
        Check(Spyro2FlyIn.Read(withAreas) is { } back && back.Title == plan.Title && withAreas.Length - overlay.Length >= 2 * bytes, "the plan still reads back (the areas after the title), the overlay grown by them");
    }

    /// <summary>The stand-ins never take a class the level has code for (2026-11-29: an all-new game's Idol Springs and
    /// Colossus froze after their first-visit scene: a stand-in had taken a class the level's own code handles, and the
    /// game ran that code for it); nor one its objects or models use; the highest free first.</summary>
    static void StandInClasses()
    {
        var top = Spyro2FlyIn.LastFreeClass - Spyro2Spyro1Import.ShutClasses.Count;
        var free = Spyro2FlyIn.FreeClasses([top - 3], [top, top - 1, top - 4]);
        Check(free.Count > 0 && free.Peek() == top - 2 && !free.Contains(top) && !free.Contains(top - 1) && !free.Contains(top - 3) && !free.Contains(top - 4),
            "the stand-ins' classes: none the level's objects or models use, none its code (or code brought from other levels) handles");
        Check(free.All(c => c >= Spyro2FlyIn.FirstFreeClass && c <= Spyro2FlyIn.LastFreeClass) && free.SequenceEqual(free.OrderBy(Spyro2Spyro1Import.ShutClasses.Contains).ThenByDescending(c => c)),
            "the highest free class first, within the editor's free range, the four of chests no fire opens last");
        // Wired up: the fly-in written into a level passes the level's code classes (read from the editor's sources).
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "spyro-level-catalog.json"))) root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("spyro-level-catalog.json");
        string flyIn = File.ReadAllText(Path.Combine(root, "src", "Spyro.Editor.Core", "Spyro2", "Spyro2FlyIn.cs"));
        Check(flyIn.Contains("own.Update.Cases.Keys, .. own.Spawn.Cases.Keys, .. result.Imported?.CodeClasses") && flyIn.Contains("AddStandIns(level, result.Entry, release, name, spyro1Gems, withCode)"),
            "Create BIN gives the fly-in the level's own update and spawn classes and the code brought from other levels");
    }

    /// <summary>The stand-ins are written, and left when hidden, with a class the game's object setup gives no model
    /// (2026-11-29: an all-options Random Game stopped as Spyro first entered Idol Springs, Colossus, Hurricos or Crystal
    /// Glacier through its doorway, just after the level's first-visit scene. The model table is never cleared between
    /// levels: the stand-ins' alias classes still had the entries Glimmer's fly-in gave them, naming memory the new level
    /// had filled. The setup put the stand-ins in its drawing grid with a "model" read from there, and the grid's drawing
    /// loop read through it: a CPU address error, AdEL at 0x8003EFC4).</summary>
    static void InertStandIns()
    {
        Check(Spyro2FlyIn.InertClass >= 768 && Spyro2FlyIn.InertClass <= short.MaxValue && Spyro2FlyIn.InertClass > Spyro2FlyIn.LastFreeClass,
            "the stand-ins' class in the level file is past the last class the game's object setup gives a model (767), read signed");
        // The model table as Glimmer's fly-in leaves it for the next level: its aliases still name Glimmer's basket and gem.
        uint Stale(int cls) => cls is 246 or 247 or 248 ? 0x0011C4F8u : cls == 1 || cls == 200 ? 0x00134254u : 0u;
        Check(Spyro2FlyIn.SetupGivesModel(247, Stale) && Spyro2FlyIn.SetupGivesModel(246, Stale), "(the cause) a stand-in written with its alias class was given a model from the stale table");
        Check(!Spyro2FlyIn.SetupGivesModel(Spyro2FlyIn.InertClass, Stale) && !Spyro2FlyIn.SetupGivesModel(Spyro2FlyIn.InertClass, _ => 0xFFFFFFFFu),
            "a stand-in of the inert class gets no model and no place in the drawing grid, whatever the model table holds");
        Check(!Spyro2FlyIn.SetupGivesModel(0xFFFF, _ => 0u) && !Spyro2FlyIn.SetupGivesModel(5, _ => 0u) && Spyro2FlyIn.SetupGivesModel(5, _ => 1u), "the setup's rule: signed class below 768 and a model table entry");
        // The records Create BIN writes.
        byte[] gem = new byte[Spyro2Object.RecordBytes];
        BinaryPrimitives.WriteUInt16LittleEndian(gem.AsSpan(0x36), 1);
        gem[0x50] = 5; gem[0x3B] = 125; gem[0x48] = 0; gem[0x52] = 0x15;
        BinaryPrimitives.WriteInt32LittleEndian(gem.AsSpan(0x14), 7000);
        byte[] chest = Spyro2FlyIn.StandIn(gem, Sx, Sy, Sz, 128 + 64), slot = Spyro2FlyIn.StandIn(gem, Sx, Sy, Sz, 0);
        foreach (var r in new[] { chest, slot })
            Check(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)) == Spyro2FlyIn.InertClass && r[0x48] == 0xFD && r[0x3B] == 127 && r[0x50] == 0 && r[0x52] == 0xFF
                && BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(0x14)) == Sz - 0x100000 && BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(0x0C)) == Sx,
                "a stand-in's record: the inert class, hidden far below the start, worth nothing, out of the rooms' lists");
        Check(chest[0x46] == 192 && slot[0x46] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(gem.AsSpan(0x36)) == 1, "the chest faces the landing spot; the level's gem is left as it was");
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "spyro-level-catalog.json"))) root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("spyro-level-catalog.json");
        string flyIn = File.ReadAllText(Path.Combine(root, "src", "Spyro.Editor.Core", "Spyro2", "Spyro2FlyIn.cs"));
        Check(flyIn.Contains("standIns.Add((StandIn(template, sx, sy, sz, ") && !flyIn.Contains("(ushort)(k == 0 ? pairs[0].Alias : pairs[1].Alias)"), "Create BIN writes every stand-in through StandIn");

        // The program: each stand-in takes its alias class only while shown; hidden again, it is back in the inert class.
        bool Inert(Game g) => Enumerable.Range(Chest, 1 + Spyro2FlyIn.Slots).All(i => g.Class(i) == Spyro2FlyIn.InertClass && g.State(i) == 0xFD);
        bool SetupSafe(Game g) => Enumerable.Range(Chest, 1 + Spyro2FlyIn.Slots).All(i => !Spyro2FlyIn.SetupGivesModel(g.Class(i), Stale));
        var game = new Game(SamplePlan());
        Check(Inert(game) && SetupSafe(game), "as the level starts: every stand-in inert, so the setup gives none a model");
        game.Frame();
        Check(game.Class(Chest) == 248 && game.State(Chest) == 0, "shown, the basket has its alias class (drawn with the basket's model)");
        Check(Enumerable.Range(Slot0, Spyro2FlyIn.Slots).All(i => game.Class(i) == Spyro2FlyIn.InertClass), "gem slots not yet launched stay inert");
        bool aliasInFlight = false;
        for (int f = 0; f < 1000 && game.Phase != Spyro2FlyIn.Done; f++)
        {
            game.Frame();
            aliasInFlight |= Enumerable.Range(Slot0, Spyro2FlyIn.Slots).Any(i => game.State(i) == 0 && game.Class(i) is 247 or 246);
        }
        Check(aliasInFlight, "a flying gem has its alias class");
        Check(game.Phase == Spyro2FlyIn.Done && Inert(game) && SetupSafe(game), "done: every stand-in hidden and inert again (a setup after it, after a first-visit scene or a death, gives none a model)");
        var skipped = new Game(SamplePlan());
        for (int f = 0; f < Spyro2FlyIn.FlyFrames + 12; f++) skipped.Frame();
        skipped.Pad(true); skipped.Frame();
        Check(skipped.Phase == Spyro2FlyIn.Done && Inert(skipped), "skipped with gems in the air: all inert again");
        var paused = new Game(SamplePlan());
        for (int f = 0; f < 20; f++) paused.Frame();
        paused.Cpu.SetWord(Spyro2FlyIn.GameState, 6);
        paused.Frame();
        Check(paused.Phase == Spyro2FlyIn.Done && Inert(paused), "a scene or a pause mid-flight: all inert before the scene's setup");
    }

    const int Level = 3, Count = 220, Chest = 213, Slot0 = 214;
    const uint At = 0x80090000, ObjectsAt = 0x80100000;
    const int Sx = 120000, Sy = 96000, Sz = 13600;

    /// <summary>A plan as Create BIN makes one: the chest and a Spyro 2 gem stand-in, a Spyro the Dragon gem's, five gems
    /// (objects 3, 4 and 5 are Spyro 2's red, blue and pink; 6 a Spyro the Dragon gem; 7 a vase's ten).</summary>
    public static Spyro2FlyIn.Plan SamplePlan() => new(Level, Count, Chest, Slot0, [(248, 200), (247, 1), (246, 230)],
        [new(3, 0, 1, 1), new(4, 2, 5, 1), new(5, 4, 25, 1), new(6, 2, 5, 2), new(7, 3, 10, 1)], "Entering Colossus...", 5000, 0, 600, -900, 0);

    static void Levels()
    {
        int[] offered = [.. Enumerable.Range(0, 29).Where(Spyro2FlyIn.Offered)];
        Check(offered.Length == 18, "18 ordinary levels are offered the fly-in");
        foreach (int i in new[] { 0, 9, 21 }) Check(!Spyro2FlyIn.Offered(i), $"homeworld {i} has no fly-in");
        foreach (int i in new[] { 7, 14, 19, 24 }) Check(!Spyro2FlyIn.Offered(i), $"speedway {i} has no fly-in");
        foreach (int i in new[] { 8, 20, 27, 28 }) Check(!Spyro2FlyIn.Offered(i), $"boss arena / Dragon Shores {i} has no fly-in");
        Check(Spyro2FlyIn.Refusal(Spyro2Levels.All[0])!.Contains("homeworld"), "a homeworld's refusal says why");
        Check(Spyro2FlyIn.Refusal(Spyro2Levels.All[7])!.Contains("speedway"), "a speedway's refusal says why");
        Check(Spyro2FlyIn.Refusal(Spyro2Levels.All[2]) is null, "Colossus can have it");
        Check(Spyro2FlyIn.LastFreeClass < 249 && Spyro2FlyIn.FirstFreeClass == Spyro2Spyro1Import.FirstClass, "stand-ins never take the objectives' classes");
        Check(Spyro2FlyIn.ChestClasses.SequenceEqual(new[] { 200, 201, 209 }), "the gems go into the level's own gem basket, else vase, else jar");
        Check(Spyro2FlyIn.GemValues.SequenceEqual(new[] { 1, 2, 5, 10, 25 }), "gem parts in value order");
    }

    static void Edits()
    {
        var all = new Spyro2Edits();
        var colossus = Spyro2Levels.All[2];
        Check(!Spyro2LookEditing.HasFlyIn(all, colossus) && !Spyro2FlyIn.Wanted(all.Levels.FirstOrDefault()), "off unless chosen");
        Spyro2LookEditing.SetFlyIn(all, colossus, true);
        Check(Spyro2LookEditing.HasFlyIn(all, colossus) && Spyro2FlyIn.Wanted(all.For(colossus)), "turned on");
        Check(!all.For(colossus).IsEmpty, "a level with only the fly-in is an edited level (Create BIN writes it)");
        string dir = Path.Combine(Path.GetTempPath(), "flyin-free-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "spyro2-edits.json");
            all.Write(path);
            Check(File.ReadAllText(path).Contains("\"flyIn\": true", StringComparison.OrdinalIgnoreCase), "saved in the project's Spyro 2 edits");
            var back = Spyro2Edits.Read(path);
            Check(Spyro2LookEditing.HasFlyIn(back, colossus), "read back on");
            Spyro2LookEditing.SetFlyIn(back, colossus, false);
            Check(!Spyro2LookEditing.HasFlyIn(back, colossus) && (back.Levels.FirstOrDefault(l => l.Level == 2)?.Look is null), "turned off leaves no look edits behind");
        }
        finally { Directory.Delete(dir, true); }
        bool refused = false;
        try { Spyro2LookEditing.SetFlyIn(all, Spyro2Levels.All[0], true); } catch (InvalidDataException) { refused = true; }
        Check(refused, "a homeworld is refused");
        Spyro2LookEditing.SetFlyIn(all, Spyro2Levels.All[0], false);
        Check(!Spyro2LookEditing.HasFlyIn(all, Spyro2Levels.All[0]), "turning a homeworld's off is allowed");
    }

    static void Overlay()
    {
        // A level's overlay: its update's return (jr ra) somewhere in it.
        byte[] overlay = new byte[0x5000];
        uint ret = Spyro2Overlay.Base + 0x1234;
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x1234), 0x03E00008);
        var plan = SamplePlan();
        byte[] mine = Spyro2FlyIn.AddToOverlay(overlay, ret, plan);
        Check(mine.Length % 2048 == 0 && mine.Length > overlay.Length, "the overlay grows by whole sectors");
        uint routine = Spyro2Overlay.Base + (uint)overlay.Length;
        Check(BinaryPrimitives.ReadUInt32LittleEndian(mine.AsSpan(0x1234)) == (0x08000000u | ((routine >> 2) & 0x03FFFFFF)), "the update returns through the fly-in's routine");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(mine.AsSpan(overlay.Length + 4 * 6)) == 0x03E00008, "the routine ends as the update did (jr ra)");
        Check(mine.AsSpan(0, 0x1234).SequenceEqual(overlay.AsSpan(0, 0x1234)) && mine.AsSpan(0x1238, overlay.Length - 0x1238).SequenceEqual(overlay.AsSpan(0x1238)), "the rest of the overlay is kept");
        var read = Spyro2FlyIn.Read(mine);
        Check(read is not null && read.Title == plan.Title && read.Entries.SequenceEqual(plan.Entries) && read.Pairs.SequenceEqual(plan.Pairs), "the table reads back");
        Check(read!.ObjectCount == Count && read.ChestRecord == Chest && read.FirstSlot == Slot0 && read.ForeignEntries == 1, "counts and records read back");
        Check(Spyro2FlyIn.Read(overlay) is null, "an overlay without it reads as none");

        // The objectives' program after it: their routine ends with the jump into the fly-in's, and both still read.
        var placed = new List<Spyro2ObjectivePlaced> { new(Level, 250, Spyro2ObjectiveKind.Dragon) };
        byte[] both = Spyro2ObjectiveExe.AddToOverlay(mine, ret, placed, Count);
        Check(both.Length % 2048 == 0, "both: whole sectors");
        Check(Spyro2ObjectiveExe.Read(both, ret).Count == 1, "the objectives still read with the fly-in under them");
        Check(Spyro2FlyIn.Read(both) is not null, "the fly-in still reads with the objectives over it");
        uint objectivesRoutine = Spyro2Overlay.Base + (uint)((mine.Length + 3) & ~3);
        Check(BinaryPrimitives.ReadUInt32LittleEndian(both.AsSpan(0x1234)) == (0x08000000u | ((objectivesRoutine >> 2) & 0x03FFFFFF)), "the update goes to the objectives first");
        bool jumpsOn = false;
        for (int i = 0; i < 12; i++) jumpsOn |= BinaryPrimitives.ReadUInt32LittleEndian(both.AsSpan(mine.Length + 4 * i)) == (0x08000000u | ((routine >> 2) & 0x03FFFFFF));
        Check(jumpsOn, "the objectives' routine goes on into the fly-in's");
        // And the other way round (another edit's jump kept at the end of the fly-in's routine).
        byte[] objectivesFirst = Spyro2ObjectiveExe.AddToOverlay(overlay, ret, placed, Count);
        byte[] flyAfter = Spyro2FlyIn.AddToOverlay(objectivesFirst, ret, plan);
        Check(Spyro2FlyIn.Read(flyAfter) is not null && BinaryPrimitives.ReadUInt32LittleEndian(flyAfter.AsSpan(objectivesFirst.Length + 4 * 6)) >> 26 == 2, "a jump left by other code is kept");
        bool threw = false;
        byte[] odd = (byte[])overlay.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(odd.AsSpan(0x1234), 0x27BD0010);
        try { Spyro2FlyIn.AddToOverlay(odd, ret, plan); } catch (InvalidDataException) { threw = true; }
        Check(threw, "an update that doesn't end as expected is refused");
    }

    sealed class Game
    {
        public readonly Cpu Cpu = new();
        public readonly IReadOnlyDictionary<string, uint> Labels;
        public readonly uint Data;
        public Game(Spyro2FlyIn.Plan plan, bool collect = true)
        {
            var (words, labels) = Spyro2FlyIn.Program(plan, At);
            Labels = labels; Data = labels["Data"];
            Cpu.Put(At, words);
            Cpu.Stubs[Spyro2FlyIn.DrawText] = null;
            Cpu.Stubs[Spyro2FlyIn.PlaySound] = null;
            Cpu.SetWord(Spyro2FlyIn.GameState, 0);
            Cpu.SetWord(Spyro2FlyIn.Objects, ObjectsAt);
            Cpu.SetWord(ObjectsAt - 4, Count);
            for (int i = 0; i < Count; i++) Cpu.SetByte(Record(i) + 0x48, i >= Chest ? (byte)0xFD : (byte)0);
            // The stand-ins as Create BIN writes them: the inert class.
            for (int i = Chest; i < Count; i++) Cpu.SetByte(Record(i) + 0x36, Spyro2FlyIn.InertClass & 0xFF);
            for (int i = Chest; i < Count; i++) Cpu.SetByte(Record(i) + 0x37, Spyro2FlyIn.InertClass >> 8);
            Cpu.SetWord(Spyro2FlyIn.Spyro, Sx); Cpu.SetWord(Spyro2FlyIn.Spyro + 4, Sy); Cpu.SetWord(Spyro2FlyIn.Spyro + 8, Sz);
            Cpu.SetWord(Spyro2FlyIn.ModelTable + 4 * 200, 0x00150000);
            Cpu.SetWord(Spyro2FlyIn.ModelTable + 4 * 1, 0x00155000);
            Cpu.SetByte(0x00155004, 0x22);
            Cpu.SetWord(Spyro2FlyIn.ModelTable + 4 * 230, 0x80180000);
            for (uint k = 0; k < Spyro2FlyIn.CameraBytes; k += 4) Cpu.SetWord(Spyro2FlyIn.Camera + k, 0x4F00 + k);
            // The camera where a level starts it: behind Spyro along the start's heading (+x), 2,000 back.
            Cpu.SetWord(Spyro2FlyIn.Camera + 0x2C, unchecked((uint)(Sx - 2000))); Cpu.SetWord(Spyro2FlyIn.Camera + 0x30, Sy);
            Pad(false);
            // Found: objects 3, 5 and 6 (red 1, pink 25, Spyro the Dragon's blue 5); not 4 nor 7.
            if (collect) Cpu.SetWord(Spyro2FlyIn.Bits + 32 * Level, (1u << 3) | (1u << 5) | (1u << 6));
        }
        public uint Record(int i) => ObjectsAt + 0x58 * (uint)i;
        public void Pad(bool cross) { Cpu.SetByte(Spyro2FlyIn.Pad, 0xFF); Cpu.SetByte(Spyro2FlyIn.Pad + 1, cross ? (byte)0xBF : (byte)0xFF); }
        public void Frame() => Cpu.Call(Labels["Show"]);
        public int Phase => (int)Cpu.Word(Data + Spyro2FlyIn.OPhase);
        public (int X, int Y, int Z) Spyro => ((int)Cpu.Word(Spyro2FlyIn.Spyro), (int)Cpu.Word(Spyro2FlyIn.Spyro + 4), (int)Cpu.Word(Spyro2FlyIn.Spyro + 8));
        public byte State(int i) => Cpu.Byte(Record(i) + 0x48);
        public int Class(int i) => (int)(Cpu.Word(Record(i) + 0x36) & 0xFFFF);
        public int Counter => (int)Cpu.Word(Data + Spyro2FlyIn.OCounter);
        public int Calls(uint at) => Cpu.Calls.Count(c => c.At == at);
    }

    static void Flight()
    {
        var plan = SamplePlan();
        var game = new Game(plan);
        game.Frame();
        Check(game.Phase == Spyro2FlyIn.Fly, "the first frame of play starts the flight");
        Check(game.Cpu.Word(Spyro2FlyIn.ModelTable + 4 * 248) == 0x00150000 && game.Cpu.Word(Spyro2FlyIn.ModelTable + 4 * 247) == 0x00155000
            && game.Cpu.Word(Spyro2FlyIn.ModelTable + 4 * 246) == 0x80180000, "the stand-ins borrow the basket's, Spyro 2's gem's and Spyro the Dragon's gem's models");
        Check(game.State(Chest) == 0 && (int)game.Cpu.Word(game.Record(Chest) + 0x0C) == Sx + 600 && (int)game.Cpu.Word(game.Record(Chest) + 0x10) == Sy - 900
            && (int)game.Cpu.Word(game.Record(Chest) + 0x14) == Sz - Spyro2FlyIn.ChestBelow, "the basket stands a little beyond the landing spot and to the right as the camera sees it");
        var s = game.Spyro;
        Check(s.X == Sx + (5000 * 63 >> 6) && s.Y == Sy && s.Z == Sz + (Spyro2FlyIn.UpDistance * 63 * 63 >> 12), $"Spyro starts high ahead of the start ({s})");
        Check(game.Cpu.Byte(Spyro2FlyIn.SpyroYaw) == 128 && game.Cpu.Word(Spyro2FlyIn.SpyroYaw12) == 128 * 16, "he faces the camera (the start's heading turned round)");
        Check(game.Cpu.CallTexts.Contains("Entering Colossus...") && game.Cpu.Calls.Any(c => c.At == Spyro2FlyIn.DrawText && c.Arg5 == 0), "the title is written in the game's lettering");
        int lastZ = s.Z, lastX = s.X; bool down = true, along = true, held = true;
        for (int f = 2; f < Spyro2FlyIn.FlyFrames; f++)
        {
            game.Cpu.SetWord(Spyro2FlyIn.Camera + 0x2C, 12345);
            game.Frame();
            held &= game.Cpu.Word(Spyro2FlyIn.Camera + 0x2C) == Sx - 2000;
            var p = game.Spyro; down &= p.Z <= lastZ; along &= p.X <= lastX; lastZ = p.Z; lastX = p.X;
        }
        Check(down && along, "he glides down towards the start");
        Check(held, "the camera is held as the level put it while he flies");
        game.Frame();
        Check(game.Phase == Spyro2FlyIn.Chest && game.Spyro == (Sx, Sy, Sz), "he lands on the start");
        Check(game.Cpu.Byte(Spyro2FlyIn.SpyroYaw) == 0 && game.Cpu.Word(Spyro2FlyIn.SpyroYaw12) == 0, "landed, he turns to the start's heading (the chest ahead of him)");
        Check(game.Calls(Spyro2FlyIn.PlaySound) == 0 && game.Counter == 0, "no gem in the chest yet");
        var classes = new HashSet<int>();
        var looks = new HashSet<(int, int)>();
        int frames = 0;
        while (game.Phase != Spyro2FlyIn.Done && frames++ < 1000)
        {
            game.Frame();
            for (int k = 0; k < Spyro2FlyIn.Slots; k++) if (game.State(Slot0 + k) == 0) { classes.Add(game.Class(Slot0 + k)); looks.Add((game.Class(Slot0 + k), game.Cpu.Byte(game.Record(Slot0 + k) + 0x3C))); }
        }
        Check(game.Phase == Spyro2FlyIn.Done, "the fly-in ends");
        Check(game.Counter == 1 + 25 + 5, $"the count adds up the gems found ({game.Counter})");
        Check(game.Calls(Spyro2FlyIn.PlaySound) == 3, "each gem landing in the chest makes the gem's sound");
        Check(game.Cpu.Calls.Where(c => c.At == Spyro2FlyIn.PlaySound).All(c => c.A0 == 0x22), "the sound is the gem model's own");
        Check(classes.SetEquals(new[] { 247, 246 }), "Spyro 2's gems and Spyro the Dragon's both flew, each with its own model");
        Check(looks.SetEquals(new[] { (247, 0), (247, 4), (246, 2) }), "each in its own colour: Spyro 2's red and pink, Spyro the Dragon's blue");
        Check(game.Cpu.Calls.Any(c => c.At == Spyro2FlyIn.DrawText && c.A0 == Spyro2FlyIn.TreasureFoundText), "\"Treasure Found\" is the game's own words");
        Check(game.Cpu.CallTexts.Contains("31"), "the count is written");
        Check(Enumerable.Range(Chest, 1 + Spyro2FlyIn.Slots).All(i => game.State(i) == 0xFD), "the chest and the gems are hidden again");
        Check(Enumerable.Range(0, Chest).All(i => game.State(i) == 0), "the level's own objects are untouched");
        int calls = game.Cpu.Calls.Count;
        game.Frame();
        Check(game.Cpu.Calls.Count == calls && game.Spyro == (Sx, Sy, Sz), "afterwards it does nothing");

        // Nothing found: the chest shows 0 and the fly-in still ends.
        var empty = new Game(plan, collect: false);
        int n = 0;
        while (empty.Phase != Spyro2FlyIn.Done && n++ < 1000) empty.Frame();
        Check(empty.Phase == Spyro2FlyIn.Done && empty.Counter == 0 && empty.Calls(Spyro2FlyIn.PlaySound) == 0 && empty.Cpu.CallTexts.Contains("0"), "nothing found: 0, and it ends");
        Check(n < Spyro2FlyIn.FlyFrames + Spyro2FlyIn.HoldFrames + 10, "an empty chest doesn't keep Spyro waiting");
    }

    static void CameraInFront()
    {
        // A level whose camera starts in front of Spyro, looking at his face (Glimmer's): he comes from beyond him as that
        // camera sees it, facing it, and the chest stands beyond him too.
        var game = new Game(SamplePlan());
        game.Cpu.SetWord(Spyro2FlyIn.Camera + 0x2C, Sx + 3000); game.Cpu.SetWord(Spyro2FlyIn.Camera + 0x30, Sy + 10);
        game.Frame();
        var s = game.Spyro;
        Check(s.X < Sx - 4000 && Math.Abs(s.Y - Sy) < 100, $"he comes from beyond him as the camera sees it ({s})");
        Check(game.Cpu.Byte(Spyro2FlyIn.SpyroYaw) == 0, "facing the camera (the start's heading, the camera being in front)");
        Check((int)game.Cpu.Word(game.Record(Chest) + 0x0C) < Sx - 500 && (int)game.Cpu.Word(game.Record(Chest) + 0x10) > Sy + 800, "the basket stands beyond him, to the camera's right");
        // A camera on top of him (nothing to measure by): the start's heading.
        var near = new Game(SamplePlan());
        near.Cpu.SetWord(Spyro2FlyIn.Camera + 0x2C, Sx + 50); near.Cpu.SetWord(Spyro2FlyIn.Camera + 0x30, Sy);
        near.Frame();
        Check(near.Spyro.X == Sx + (5000 * 63 >> 6), "a camera too near to measure by: the start's heading");
    }

    static void Skip()
    {
        var game = new Game(SamplePlan());
        game.Pad(true);
        game.Frame();
        Check(game.Phase == Spyro2FlyIn.Fly, "✕ held as the level starts is not a skip");
        game.Frame(); game.Frame();
        Check(game.Phase == Spyro2FlyIn.Fly, "still held: still flying");
        game.Pad(false); game.Frame();
        game.Pad(true); game.Frame();
        Check(game.Phase == Spyro2FlyIn.Done && game.Spyro == (Sx, Sy, Sz), "a fresh ✕ skips it: Spyro on the start");
        Check(Enumerable.Range(Chest, 1 + Spyro2FlyIn.Slots).All(i => game.State(i) == 0xFD), "skipped: the chest hidden");
        // Skipped while the gems fly.
        var late = new Game(SamplePlan());
        for (int f = 0; f < Spyro2FlyIn.FlyFrames + 12; f++) late.Frame();
        Check(late.Phase == Spyro2FlyIn.Chest && Enumerable.Range(Slot0, Spyro2FlyIn.Slots).Any(i => late.State(i) == 0), "gems in the air");
        late.Pad(true); late.Frame();
        Check(late.Phase == Spyro2FlyIn.Done && Enumerable.Range(Chest, 1 + Spyro2FlyIn.Slots).All(i => late.State(i) == 0xFD), "skipped with gems in the air: all hidden");
    }

    static void Interrupted()
    {
        var game = new Game(SamplePlan());
        for (int f = 0; f < 20; f++) game.Frame();
        Check(game.Spyro != (Sx, Sy, Sz), "in the air");
        game.Cpu.SetWord(Spyro2FlyIn.GameState, 2);
        game.Frame();
        Check(game.Phase == Spyro2FlyIn.Done && game.Spyro == (Sx, Sy, Sz), "paused (or a talk) mid-flight: Spyro on the start, the fly-in over");
        game.Cpu.SetWord(Spyro2FlyIn.GameState, 0);
        game.Frame();
        Check(game.Phase == Spyro2FlyIn.Done, "it doesn't start again");
    }

    static void Loading()
    {
        var game = new Game(SamplePlan());
        game.Cpu.SetWord(Spyro2FlyIn.GameState, 5);
        game.Frame();
        Check(game.Phase == 0 && game.Spyro == (Sx, Sy, Sz), "while the level loads: nothing");
        game.Cpu.SetWord(Spyro2FlyIn.GameState, 0);
        game.Cpu.SetWord(ObjectsAt - 4, Count - 7);
        game.Frame();
        Check(game.Phase == 0 && game.State(Chest) == 0xFD, "another level's object list (the count differs): nothing");
        game.Cpu.SetWord(ObjectsAt - 4, Count);
        game.Frame();
        Check(game.Phase == Spyro2FlyIn.Fly, "its own list: it starts");
    }
}
