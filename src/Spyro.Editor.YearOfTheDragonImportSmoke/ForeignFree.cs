using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Source-free checks of objects of Spyro the Dragon and Spyro 2 in Year of the Dragon (<c>--foreign-free</c>, the gate):
/// the kinds offered and refused, the free classes, the edits file, the record patch and the writer's copies with it (class,
/// home, no model check), the overlay's XORed class table, the plain-colour fallback and the frame radius unit.</summary>
static class ForeignFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    public static int Run()
    {
        Kinds();
        HatchPictures();
        SpritePictures();
        Edits();
        Patch();
        ClassTable();
        Writer();
        Plain();
        Radius();
        AddTrial();
        OwnSounds();
        SoundsLast();
        Openings();
        Keys();
        Springs();
        SpringsLast();
        NamedLater();
        Console.WriteLine($"YOTD_FOREIGN_FREE_OK checks={checks}");
        return 0;
    }

    // Spyro the Dragon's chests open as in their own game (ChestGuard): its program run on a small processor, once as Year of
    // the Dragon calls it (from the class table) and once as Spyro 2 does (a pass over the objects).
    static void Openings()
    {
        const uint at = 0x80100000, next = 0x80210000, list = 0x80180000, puff = 0x80220000; const int flame = 0x10000, charge = 0x20000;
        foreach (bool second in new[] { false, true })
        {
            string game = second ? "Spyro 2" : "Year of the Dragon";
            (int Class, ChestOpening Opening, uint Next)[] kinds = [(500, ChestOpening.Charge, next), (501, ChestOpening.Flames, next), (502, ChestOpening.Fuse, next)];
            var host = second ? ChestGuard.Spyro2 : ChestGuard.YearOfTheDragon;
            // The objects: a level's own (499), then two of each kind; the last three-flame chest is gone (state 0xFD).
            int[] classes = [499, 500, 501, 502, 500, 501, 502];
            uint Object(int i) => list + 0x58 * (uint)i;
            ObjectivesCpu cpu = new(); int puffs = 0;
            var program = ChestGuard.Build(at, host, kinds, 6, second ? 0x03E00008u : null);
            for (int i = 0; i < program.Words.Length; i++) cpu.SetWord(at + 4 * (uint)i, program.Words[i]);
            for (int i = 0; i < classes.Length; i++)
            {
                cpu.SetByte(Object(i) + 0x36, (byte)classes[i]); cpu.SetByte(Object(i) + 0x37, (byte)(classes[i] >> 8));
                cpu.SetByte(Object(i) + 0x44, 3); cpu.SetByte(Object(i) + 0x45, 250);
            }
            cpu.SetWord(list - 4, (uint)classes.Length); cpu.SetWord(host.Objects, list); cpu.SetWord(host.ParticleHook, puff);
            cpu.SetByte(Object(5) + 0x48, 0xFD);
            bool above = true; cpu.Handlers[puff] = c => { puffs++; above &= c.Regs[4] == 1 && c.Regs[5] == 2 && c.Word(c.Regs[6] + 8) == c.Word(Object(3) + 0x14) + ChestGuard.PuffHeight; return 0; };
            cpu.Stubs[next] = null;
            // One update with a hit on object i: what its own code then finds in the hit word.
            uint Update(int i, uint hit)
            {
                cpu.SetWord(Object(i) + 0x18, hit); cpu.Regs[4] = Object(i);
                cpu.Call(second ? program.Pass : program.Entries[classes[i]]);
                if (cpu.Regs[29] != ObjectivesCpu.Stack || !second && cpu.Regs[4] != Object(i)) throw new InvalidOperationException($"check failed: {game}: the stack and the object are handed on as they came");
                return cpu.Word(Object(i) + 0x18);
            }
            (byte, byte) Tilt(int i) => (cpu.Byte(Object(i) + 0x44), cpu.Byte(Object(i) + 0x45));
            if (second) Check(Update(0, flame) == flame && Update(5, flame) == flame, "Spyro 2: the level's own objects and the ones gone keep their hits");

            // The charge chest: flames shake it and are used up; it stands still again; a charge opens it.
            Check(Update(1, flame) == 0 && Tilt(1) != (3, 250), $"{game}: a flame only shakes the charge chest");
            for (int i = 0; i < ChestGuard.ShakeUpdates; i++) Update(1, 0);
            Check(Tilt(1) == (3, 250) && Update(1, charge) == charge, $"{game}: a charge opens it, standing as it stood");

            // Three flames: a held flame counts every 32 updates; the third opens it; slow flames never do; a charge does nothing.
            int held = 0; while (Update(2, flame) == 0 && held < 500) held++;
            Check(held == 2 * ChestGuard.FlamePause, $"{game}: a held flame opens the three-flame chest at its third count (update {held})");
            if (!second)
            {
                bool opened = false; for (int k = 0; k < 6; k++) { opened |= Update(5, flame) != 0; for (int i = 0; i < 90; i++) opened |= Update(5, charge) != 0; }
                Check(!opened, "slow flames and charges never open it");
                cpu.SetWord(program.State + 4, 0);
            }

            // The fuse: a flame lights it, it shakes in the second half, smokes, and bursts by itself; another one bursts at once when charged.
            Check(Update(3, flame) == 0 && Tilt(3) == (3, 250), $"{game}: a flame lights the fuse, the chest still stands"); int burned = 1; bool shook = false;
            while (Update(3, charge) == 0 && burned < 500) { burned++; shook |= Tilt(3) != (3, 250); if (burned < ChestGuard.ShakesFrom && shook) throw new InvalidOperationException("check failed: the fuse shakes the chest too early"); }
            Check(burned == ChestGuard.FuseUpdates - 1 && shook && above && puffs == ChestGuard.FuseUpdates / 4 - 1 && Tilt(3) == (3, 250), $"{game}: it bursts after two seconds (update {burned}, {puffs} puffs)");
            Check(Update(6, charge) == charge, $"{game}: a charge bursts it at once");
            if (second) Check(Update(4, 0x100000) == charge && Update(4, 0x100) == 0, "Spyro 2: superflame opens a charge chest, a plain flame does not");
        }
        Check(ChestGuard.Of(0x186) == ChestOpening.Flames && ChestGuard.Of(0x0C2) == ChestOpening.Any && ChestGuard.Of(0x191) == ChestOpening.Any, "which chests open their own way");
        // In a level's code: whole sectors after the end, the class table's entries sent through the program.
        Check(Throws<ArgumentException>(() => ChestGuard.Build(at, ChestGuard.Spyro2, [(500, ChestOpening.Any, 0)], 1)), "a plain chest needs no program");
    }

    // The locked chest and its key, in both games: the key turns, waits, is taken near Spyro, opens one chest; a key too few counts as in hand.
    static void Keys()
    {
        const uint at = 0x80100000, next = 0x80210000, list = 0x80180000; const int charge = 0x20000;
        foreach (bool second in new[] { false, true })
        {
            string game = second ? "Spyro 2" : "Year of the Dragon"; var host = second ? ChestGuard.Spyro2 : ChestGuard.YearOfTheDragon;
            uint Object(int i) => list + 0x58 * (uint)i;
            (ObjectivesCpu, Func<int, uint, uint>) Level(int[] classes, int gone, int keys)
            {
                ObjectivesCpu cpu = new(); var program = ChestGuard.Build(at, host, [(600, ChestOpening.Locked, next), (601, ChestOpening.Key, 0)], classes.Length, second ? 0x03E00008u : null, keys);
                for (int i = 0; i < program.Words.Length; i++) cpu.SetWord(at + 4 * (uint)i, program.Words[i]);
                for (int i = 0; i < classes.Length; i++)
                {
                    cpu.SetByte(Object(i) + 0x36, (byte)classes[i]); cpu.SetByte(Object(i) + 0x37, (byte)(classes[i] >> 8));
                    cpu.SetWord(Object(i) + 0xC, (uint)(20000 * i)); cpu.SetWord(Object(i) + 0x14, 5000);
                }
                if (gone >= 0) cpu.SetByte(Object(gone) + 0x48, 0xFD);
                cpu.SetWord(list - 4, (uint)classes.Length); cpu.SetWord(host.Objects, list); cpu.SetWord(host.Spyro, 0x7000000); cpu.Stubs[next] = null; cpu.Stubs[host.PlaySlot] = 0;
                return (cpu, (i, hit) =>
                {
                    cpu.SetWord(Object(i) + 0x18, hit); cpu.Regs[4] = Object(i); cpu.Call(second ? program.Pass : program.Entries[classes[i]]);
                    if (cpu.Regs[29] != ObjectivesCpu.Stack || !second && cpu.Regs[4] != Object(i)) throw new InvalidOperationException($"check failed: {game}: the stack and the object are handed on as they came");
                    return cpu.Word(Object(i) + 0x18);
                });
            }
            void Spyro(ObjectivesCpu cpu, int x, int z) { cpu.SetWord(host.Spyro, (uint)x); cpu.SetWord(host.Spyro + 8, (uint)z); }
            // A chest, its key, a second chest.
            var (c, update) = Level([600, 601, 600], -1, 1);
            Check(update(0, charge) == charge && update(2, charge) == 0 && c.Byte(Object(2) + 0x44) != 0 | c.Byte(Object(2) + 0x45) != 0, $"{game}: two chests and one key: the first opens by the hit, the second waits for the key and shakes");
            Spyro(c, 20000 + ChestGuard.KeyReach + 1, 5000); update(1, 0); byte turned = c.Byte(Object(1) + 0x46); update(1, 0);
            Check(c.Byte(Object(1) + 0x46) != turned && c.Word(Object(1) + 0x14) == 5000 && !c.Calls.Any(x => x.At == host.PlaySlot), $"{game}: the key turns and waits");
            Spyro(c, 20000 - ChestGuard.KeyReach, 5000 + ChestGuard.KeyReach); update(1, 0); update(1, 0);
            Check((int)c.Word(Object(1) + 0x14) == 5000 - ChestGuard.KeyDrop && c.Calls.Count(x => x.At == host.PlaySlot && x.A0 == Object(1) && x.A1 == 0) == 1 && c.Byte(Object(1) + 0x36) == (601 & 255), $"{game}: Spyro takes it once, with its sound");
            Check(update(2, charge) == charge && update(2, charge) == 0, $"{game}: it opens one chest");
            var (left, visit) = Level([600, 601], 0, 0); visit(1, 0);
            Check((int)left.Word(Object(1) + 0x14) == 5000 - ChestGuard.KeyDrop && !left.Calls.Any(x => x.At == host.PlaySlot), $"{game}: no key where the chest is open already");
        }
    }

    // A level that is refused with the gems its spring chests throw up (an object each) is written without them.
    /// <summary>Creatures named after games were made with this editor: a level that had a known enemy keeps it as the one another
    /// game's creature stands in for (the choice is made anew at every Create BIN), however many of the newly named there are.</summary>
    static void NamedLater()
    {
        const int rhynoc = 0x0FD, scorpion = 0x1F0, hog = 0x01A, hat = 0x013;
        Check(YearOfTheDragonClasses.Find(hog) is { Kind: "enemy", Known: true } && YearOfTheDragonClasses.NamedLater(hog) && !YearOfTheDragonClasses.NamedLater(rhynoc)
            && YearOfTheDragonClasses.Find(0x02E).Kind == "fodder" && YearOfTheDragonNewGroundObjects.Role(new(0, hat, default, 0, 0, 0)) == "enemy", "creatures named later are enemies and animals like the others");
        Check(YearOfTheDragonForeignWriter.Commonest([hog, hog, hog, rhynoc]) == rhynoc && YearOfTheDragonForeignWriter.Commonest([scorpion, hog, rhynoc, rhynoc]) == rhynoc,
            "a level's enemy known before stays the one whose job another game's creature does");
        Check(YearOfTheDragonForeignWriter.Commonest([hat, hog, hog]) == hog && YearOfTheDragonForeignWriter.Commonest([hog, hat]) == hat && YearOfTheDragonForeignWriter.Commonest([]) is null,
            "a level without one takes the commonest of the others; none: none");
    }

    static void SpringsLast()
    {
        List<bool> asked = [];
        string Write(bool springs, bool fits, bool fitsBare)
        {
            asked.Clear();
            try { return YearOfTheDragonExport.SpringsLast(springs, gems => { asked.Add(gems); return gems ? fits ? "gems" : throw new InvalidDataException("full with gems") : fitsBare ? "bare" : throw new InvalidDataException("full"); }); }
            catch (InvalidDataException e) { return e.Message; }
        }
        Check(Write(true, true, true) == "gems" && asked.SequenceEqual([true]), "a level with room has its spring chests' gems");
        Check(Write(true, false, true) == "bare" && asked.SequenceEqual([true, false]), "a level refused with them is written without them");
        Check(Write(true, false, false) == "full" && Write(false, false, true) == "full with gems" && asked.SequenceEqual([true]), "a level refused for another reason says so; one without spring chests is written once");
    }

    // The spring chest, in both games: a hit springs its gem up and opens the lid; taken in the air the chest breaks, else it shuts and can be hit again.
    static void Springs()
    {
        const uint at = 0x80100000, next = 0x80210000, list = 0x80180000, model = 0x80190000; const int flame = 0x10000, charge = 0x20000, foot = 5000;
        foreach (bool second in new[] { false, true })
        {
            string game = second ? "Spyro 2" : "Year of the Dragon"; var host = second ? ChestGuard.Spyro2 : ChestGuard.YearOfTheDragon;
            uint Object(int i) => list + 0x58 * (uint)i;
            (ObjectivesCpu, Func<uint, uint>) Level(bool gem)
            {
                ObjectivesCpu cpu = new(); var program = ChestGuard.Build(at, host, [(600, ChestOpening.Spring, next)], 1, second ? 0x03E00008u : null, 0, gem ? 602 : 0);
                for (int i = 0; i < program.Words.Length; i++) cpu.SetWord(at + 4 * (uint)i, program.Words[i]);
                int[] classes = [600, 602, 602];   // (the first gem belongs to a chest elsewhere)
                for (int i = 0; i < 3; i++)
                {
                    cpu.SetByte(Object(i) + 0x36, (byte)classes[i]); cpu.SetByte(Object(i) + 0x37, (byte)(classes[i] >> 8));
                    cpu.SetWord(Object(i) + 0xC, i == 1 ? 9000u : 3000u); cpu.SetWord(Object(i) + 0x10, 4000); cpu.SetWord(Object(i) + 0x14, i == 0 ? foot : unchecked((uint)(foot - ChestGuard.KeyDrop)));
                }
                cpu.SetByte(Object(0) + ChestGuard.LevelPart, 0x1B); cpu.SetByte(Object(2) + ChestGuard.LevelPart, 0x17);
                cpu.SetByte(Object(0) + 0x3C, 2); cpu.SetByte(Object(0) + 0x3D, 2);   // (its second colour of gem, shut)
                cpu.SetWord(list - 4, 3); cpu.SetWord(host.Objects, list); cpu.SetWord(host.Spyro, 0x7000000); cpu.SetWord(host.Models + 4 * 600, model); cpu.SetWord(model, 3); cpu.Stubs[next] = null; cpu.Stubs[host.PlaySlot] = 0;
                return (cpu, hit =>
                {
                    cpu.SetWord(Object(0) + 0x18, hit); cpu.Regs[4] = Object(0); cpu.Call(second ? program.Pass : program.Entries[600]);
                    if (cpu.Regs[29] != ObjectivesCpu.Stack || !second && cpu.Regs[4] != Object(0)) throw new InvalidOperationException($"check failed: {game}: the stack and the object are handed on as they came");
                    return cpu.Word(Object(0) + 0x18);
                });
            }
            int Up(ObjectivesCpu cpu, int i) => (int)cpu.Word(Object(i) + 0x14) - foot;
            var (c, update) = Level(true);
            Check(update(0) == 0 && Up(c, 2) == -ChestGuard.KeyDrop && c.Byte(Object(0) + 0x3C) == 2, $"{game}: until a hit the gem is out of sight and the lid shut");
            bool still = update(flame) == 0 && c.Byte(Object(2) + ChestGuard.LevelPart) == 0x1B && c.Byte(Object(0) + 0x3C) == 3 && c.Byte(Object(0) + 0x3D) == 3 && Up(c, 2) == ChestGuard.Rise(1) && c.Calls.Count(x => x.At == host.PlaySlot && x.A0 == Object(0) && x.A1 == ChestGuard.SpringSoundSlot) == 1;
            int highest = 0, updates = 1;
            while (updates < 200) { still &= update(charge) == 0; if (Up(c, 2) < 0) break; updates++; highest = Math.Max(highest, Up(c, 2)); }
            Check(still && updates == ChestGuard.SpringUpdates && highest is > 1770 and < 1800 && c.Byte(Object(0) + 0x3C) == 2 && c.Byte(Object(0) + 0x3D) == 2 && Up(c, 1) == -ChestGuard.KeyDrop, $"{game}: the gem springs up for a second and a half, the lid open in its own colour, then the chest shuts ({updates} updates, {highest} high)");
            update(charge); for (int i = 0; i < 20; i++) update(0);
            c.SetWord(host.Spyro, 3000 + ChestGuard.SpringReach + 1); c.SetWord(host.Spyro + 4, 4000); c.SetWord(host.Spyro + 8, (uint)(foot + ChestGuard.Rise(22)));
            bool far = update(0) == 0;
            c.SetWord(host.Spyro, 3000 - ChestGuard.SpringReach);
            Check(far && update(0) == charge && Up(c, 2) == -ChestGuard.KeyDrop, $"{game}: hit again it springs again; Spyro takes the gem in the air and the chest breaks");
            var (_, bare) = Level(false);
            Check(bare(0) == 0 && bare(flame) == charge, $"{game}: a spring chest without its gem opens by the hit");
        }
    }

    // The brought kinds' own sounds are optional: they go when the level's memory refuses them or when a dragon's rescue would
    // be cut for them (2026-12-22, Desert Ruins: the rescue's model one step coarser for 140 bytes of sound settings).
    static void SoundsLast()
    {
        static YotdLevelWriteResult Level(int detail, int scene, bool cut) => new(YearOfTheDragonLevels.All[0], [], [], 0, 0, 0, 0) { RescueDetail = detail, RescueScene = scene, RescueCut = cut };
        List<bool> asked = [];
        YotdLevelWriteResult Try(bool sounds, Func<YotdLevelWriteResult> with, Func<YotdLevelWriteResult> without)
        {
            asked.Clear();
            return YearOfTheDragonExport.SoundsLast(sounds, own => { asked.Add(own); return own ? with() : without(); });
        }
        YotdLevelWriteResult full = Level(0, 5, false), coarse = Level(1, 5, true), coarser = Level(2, 5, true), camera = Level(0, 1, true);
        Check(Try(true, () => full, () => coarse) == full && asked.Count == 1, "a whole rescue keeps the brought sounds, written once");
        Check(Try(true, () => coarser, () => coarse) == coarse, "a rescue's model goes before the brought sounds");
        Check(Try(true, () => camera, () => full) == full, "a rescue's speech goes before the brought sounds");
        Check(Try(true, () => coarse, () => Level(1, 5, true)) == coarse, "sounds that cost the rescue nothing stay");
        Check(Try(false, () => coarse, () => full) == coarse && asked.Count == 1, "a level without loud brought kinds is written once");
        Check(Try(true, () => throw new InvalidDataException("no memory left"), () => coarse) == coarse, "a level is not refused for the memory of sounds");
        Check(Refused(() => Try(true, () => throw new InvalidDataException("no more classes"), () => full), "classes") && asked.Count == 1, "another refusal stays as it is");
    }

    // A level's own sound table, read where Year of the Dragon keeps it (the bank straight after the picture memory), and a
    // brought kind's voice from it.
    static void OwnSounds()
    {
        const int samples = 2, blocks = 2;
        byte[] bank = new byte[samples * 16 * blocks];
        for (int i = 0; i < bank.Length; i += 16) { bank[i] = 0x0C; bank[i + 2] = (byte)(1 + i / 32); }
        for (int i = 0; i < samples; i++) bank[i * 32 + 17] = (byte)(i == 0 ? 1 : 3);   // the second loops
        byte[] table = new byte[0x108 + 20 * samples];
        void P(byte[] b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);
        P(table, 0, table.Length); table.AsSpan(4, 256).Fill(0xFF); P(table, 0x104, samples);
        for (int i = 0; i < samples; i++) { P(table, 0x108 + 20 * i, 32 * i); P(table, 0x108 + 20 * i + 0xC, 0x04000400); P(table, 0x108 + 20 * i + 0x10, 0x8000); }
        int vram = YearOfTheDragonAreaData.VramBytes; byte[] entry = new byte[0x800 + vram + bank.Length + 64 + table.Length];
        P(entry, 0, 0x800); P(entry, 4, vram + bank.Length); P(entry, 8, 0x800 + vram + bank.Length); P(entry, 12, 64 + table.Length);
        bank.CopyTo(entry, 0x800 + vram); table.CopyTo(entry, entry.Length - table.Length);
        var read = YearOfTheDragonForeignWriter.LevelSounds(entry, "test");
        Check(read.Count == samples && read.Sample(0).AsSpan().SequenceEqual(bank.AsSpan(0, 32)) && read.Sample(1)[2] == 2, "a level's sounds: the table after the level's data, the samples after its pictures");
        byte[] still = new byte[0x14]; P(still, 0, -1); still[4] = 0; still[5] = 1; still[6] = still[7] = 0xFF;
        var voice = BroughtSounds.Sequel(still, [], read);
        Check(voice.Sounds[0]!.Sample.AsSpan().SequenceEqual(bank.AsSpan(0, 32)) && voice.Sounds.Skip(1).All(s => s is null) && voice.Animations.Count == 0, "a still model's voice: its own sound, and none that would play for ever");
        Check(BinaryPrimitives.ReadInt32LittleEndian(voice.Sounds[0]!.Descriptor) == 0 && voice.Sounds[0]!.Descriptor[0x11] == 0x80, "a sound keeps its settings, its place comes with the new level");
    }

    // The pictures an object file's header names and only the game's own code draws. Spooky Swamp's places, measured: the
    // sparkles, the round shadow (its corners are blank: a brought texture there showed as torn dark patches) and the sparks.
    static void SpritePictures()
    {
        const int At = 0x100;
        byte[] entry = new byte[At + 0x40];
        uint[] words = [0x03638000, 0x8028FF1F, 0x03A36000, 0x80587F1F, 0x03E36020, 0x80387F27];
        for (int k = 0; k < words.Length; k++) BitConverter.TryWriteBytes(entry.AsSpan(At + 0x18 + 4 * k), words[k]);
        var area = new YearOfTheDragonArea(YearOfTheDragonLevels.All[12], 0);
        (int Offset, int Size)[] subs = [(0, 0), (0, 0), (0, 0), (At, 0x40)];
        var found = YearOfTheDragonForeignWriter.SpritePictures(entry, subs, area);
        Check(found.SequenceEqual([(0, 128, 8, 128), (48, 13, 16, 1), (0, 352, 8, 32), (48, 14, 16, 1), (8, 352, 2, 32), (48, 15, 16, 1)]),
            "the sparkles, the round shadow and the sparks, each with its palette");
        var space = new Spyro2TextureSpace(new byte[YearOfTheDragonAreaData.VramBytes]);
        Check(space.Free(6, 368, 2, 16), "the shadow's blank corner looks free on its own");
        foreach (var (x, y, w, h) in found) space.Mark(x, y, x + w - 1, y + h - 1);
        Check(!space.Free(6, 368, 2, 16) && !space.Free(8, 352, 2, 32) && !space.Free(48, 14, 16, 1), "no brought texture or palette goes there");
        Check(space.Free(10, 352, 2, 32) && space.Free(0, 384, 8, 8), "the places beside them stay free");
        subs[3] = (At, 0x20);
        Check(YearOfTheDragonForeignWriter.SpritePictures(entry, subs, area).Count == 0, "an object file without a whole header names none");
        subs[3] = (At, 0x40); entry.AsSpan(At + 0x18, 24).Clear();
        Check(YearOfTheDragonForeignWriter.SpritePictures(entry, subs, area).Count == 0, "an empty header names none");
    }

    /// <summary>Add Object's list tries each kind at a place of no meaning: on a generated ground, where Create BIN asks for a
    /// way to every object, only what the level can hold is judged, and the project itself is left as it was.</summary>
    static void AddTrial()
    {
        var level = YearOfTheDragonLevels.All[1];
        var edits = new YotdEdits();
        edits.For(new YearOfTheDragonArea(level, 0)).NewGround = new() { Name = "made", Level = level.Index, CheckCompletion = true };
        string saved = edits.ToJson(), kind = YearOfTheDragonForeign.Kinds[0].Key;
        var trial = YearOfTheDragonExport.AddTrial(level, 0, saved, kind);
        var main = trial.OfLevel(level.Index).Single();
        Check(main.NewGround is { CheckCompletion: false, Name: "made" } && main.Foreign.Single().Kind == kind, "the trial holds the object and asks for no way to it");
        Check(edits.ToJson() == saved && YotdEdits.FromJson(saved).OfLevel(level.Index).Single().NewGround!.CheckCompletion, "the project's own ground still asks for every way");
    }

    static void HatchPictures()
    {
        var space = new Spyro2TextureSpace(new byte[YearOfTheDragonAreaData.VramBytes]);
        var saved = space.FreeHalfwords;
        YearOfTheDragonForeignWriter.ReserveRuntimePictures(space);
        Check(saved - space.FreeHalfwords == 64 * 96, "reserve the native hatch upload in the level half");
        Check(!space.Free(384, 256, 1, 1) && !space.Free(447, 351, 1, 1), "both corners of the hatch upload");
        Check(!space.Free(412, 337, 4, 16), "Nestor cannot use the picture overwritten by Miles");
        Check(space.Free(383, 256, 1, 96) && space.Free(448, 256, 1, 96) &&
            space.Free(384, 255, 64, 1) && space.Free(384, 352, 64, 1), "space immediately around the upload is still usable");
    }

    static void Kinds()
    {
        var kinds = YearOfTheDragonForeign.Kinds;
        Check(kinds.Select(k => k.Key).Distinct().Count() == kinds.Count, "every kind has its own key");
        Check(kinds.All(k => k.Key.StartsWith(k.Game == YotdForeignGame.SpyroTheDragon ? "spyro1:" : "spyro2:", StringComparison.Ordinal)), "keys name their game");
        Check(kinds.All(k => k.Name.Length > 0 && k.Description.Length > 20), "every kind has a name and a description in words");
        Check(kinds.Count(k => k.Game == YotdForeignGame.SpyroTheDragon && k.Role == YotdForeignRole.Gem) == 5 &&
              kinds.Where(k => k.Role == YotdForeignRole.Gem).Select(k => k.GemValue).SequenceEqual(new int?[] { 1, 2, 5, 10, 25 }), "Spyro the Dragon's five gems with their values");
        Check(!kinds.Any(k => k.Game == YotdForeignGame.Spyro2 && k.Role == YotdForeignRole.Gem), "Spyro 2's gems are not offered (the same model as Year of the Dragon's)");
        Check(YearOfTheDragonForeign.Refused.Any(r => r.Game == YotdForeignGame.Spyro2 && r.Name == "Gems" && r.Reason.Contains("byte for byte")), "and the window says why");
        foreach (var role in Enum.GetValues<YotdForeignRole>())
            Check(kinds.Any(k => k.Game == YotdForeignGame.SpyroTheDragon && k.Role == role) && kinds.Any(k => k.Game == YotdForeignGame.Spyro2 && k.Role == role) || role is YotdForeignRole.Gem or YotdForeignRole.Objective,
                $"both games offer {role}");
        Check(kinds.Where(k => k.Game == YotdForeignGame.Spyro2).All(k => Spyro2Levels.All.Any(l => l.Name == k.SourceLevel)), "every Spyro 2 kind names a Spyro 2 level");
        // Every tab offers the other two games (2026-11-24): Spyro the Dragon's kinds as the Spyro 2 tab offers them (the same
        // conversion), each in the role its Spyro 2 job names, and Spyro 2's as the Spyro the Dragon tab offers them.
        Check(kinds.Count(k => k.Game == YotdForeignGame.SpyroTheDragon) == 71 && kinds.Count(k => k.Game == YotdForeignGame.Spyro2) == 16,
            "71 of Spyro the Dragon's kinds and 16 of Spyro 2's");
        static YotdForeignRole? RoleOf(Spyro2Spyro1Role r) => r switch
        {
            Spyro2Spyro1Role.Gem => YotdForeignRole.Gem, Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest => YotdForeignRole.Holder,
            Spyro2Spyro1Role.Fodder => YotdForeignRole.Fodder, Spyro2Spyro1Role.Enemy => YotdForeignRole.Enemy, Spyro2Spyro1Role.Prop or Spyro2Spyro1Role.Statue => YotdForeignRole.Prop, _ => null,
        };
        Check(kinds.Where(k => k.Game == YotdForeignGame.SpyroTheDragon).All(k => Spyro2Spyro1Catalog.Find(k.SourceClass) is { } s && RoleOf(s.Role) == k.Role),
            "each Spyro the Dragon kind is one the Spyro 2 tab offers, doing the same sort of job");
        Check(new[] { "spyro1:goat", "spyro1:spear-gnorc", "spyro1:firework-chest", "spyro1:tent", "spyro1:broad-alpine-tree", "spyro2:boulder", "spyro2:caveman" }.All(k => YearOfTheDragonForeign.Find(k) is not null),
            "the goat, the spear gnorc, the firework chest, the tent, the alpine trees, Spyro 2's gem boulder and caveman among them");
        Check(!kinds.Any(k => k.SourceClass is 0x0E2 or 0x11B or 0x1E6 or 0x1A5 && k.Game == YotdForeignGame.SpyroTheDragon)
            && YearOfTheDragonForeign.Refused.Any(r => r.Name.Contains("wavy-shield gnorc") && r.Reason.Contains("frame to frame")) && YearOfTheDragonForeign.Refused.Any(r => r.Name == "Life chests"),
            "the kinds no level could take (their faces change frame to frame) and the life chest are not offered, and the window says why");
        Check(YearOfTheDragonForeign.Find("spyro1:sheep")?.KindWord == "fodder" && YearOfTheDragonForeign.Find("spyro2:pot")?.KindWord == "container" && YearOfTheDragonForeign.Find("nope") is null,
            "kinds are found by key and named as the tab's kinds");
        var free = YearOfTheDragonForeign.FreeClasses;
        Check(free.Distinct().Count() == free.Count && free.All(c => c is > 1 and < 768), "free classes are distinct and below 768 (the game draws 768 and up without a model)");
        Check(free.All(c => !YearOfTheDragonClasses.Find(c).Known), "no free class is one the editor names");
        Check(YearOfTheDragonForeign.InertClass is >= 768 and < YearOfTheDragonForeignWriter.ClassTableEntries && !YearOfTheDragonClasses.Find(YearOfTheDragonForeign.InertClass).Known,
            "what is not there yet has a class the game looks up no model for (768 and up), and one it knows nothing about");
    }

    static void Edits()
    {
        var area = new YotdAreaEdits { Level = 29, Area = 0, AreaName = "Desert Ruins" };
        Check(area.IsEmpty && area.ForeignSaved is null, "no objects of other games: empty, nothing saved for them");
        var gem = area.AddForeign("spyro1:gold-gem", new(100, 200, 300), 10);
        var pot = area.AddForeign("spyro2:pot", new(110, 200, 300), 20, 25);
        Check(!area.IsEmpty && gem.Id == 1 && pot.Id == 2 && pot.GemValue == 25 && YearOfTheDragonForeign.Gems(gem) == 10 && YearOfTheDragonForeign.Gems(pot) == 25, "added with ids, gem values counted");
        area.MoveForeign(1, new(150, 250, 300)); area.TurnForeign(1, 64); area.SetForeignGemValue(1, 25);
        Check(gem.Position == new Vector3f(150, 250, 300) && gem.Heading == 64 && YearOfTheDragonForeign.Gems(gem) == 25, "moved, turned, revalued");
        Check(Throws<ArgumentException>(() => area.AddForeign("spyro1:tree", new(1, 1, 1), 0, 5)), "scenery holds no gems");
        Check(Throws<ArgumentException>(() => area.AddForeign("spyro9:x", new(1, 1, 1), 0)), "an unknown kind is refused");
        var edits = new YotdEdits { Areas = [area] };
        string json = edits.ToJson();
        var back = YotdEdits.FromJson(json);
        Check(json.Contains("\"foreign\"") && back.Areas[0].Foreign.Count == 2 && back.Areas[0].Foreign[1].Kind == "spyro2:pot" && back.ToJson() == json, "saved as \"foreign\" and read back");
        Check(area.RemoveForeign(2) && area.Foreign.Count == 1 && !area.RemoveForeign(2), "taken away by id");
        var plain = new YotdEdits { Areas = [new YotdAreaEdits { Level = 1, Area = 0, Start = new() { Position = new(1, 2, 3) } }] };
        Check(!plain.ToJson().Contains("foreign"), "a file with none says nothing about them (as before)");
        string path = Path.Combine(Directory.CreateTempSubdirectory("yotd-foreign-free-").FullName, "yotd-edits.json");
        try { edits.Write(path); Check(YotdEdits.Read(path).Areas[0].Foreign.Single().Kind == "spyro1:gold-gem", "the edits file keeps them"); }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    static void Patch()
    {
        byte[] r = new byte[0x58];
        r[0x36] = 0x08; r[0x37] = 0x01; r[0x3C] = 3; r[0x3E] = 7; r[0x48] = YearOfTheDragonLevelWriter.RemovedState; r[0x3B] = 125; r[0x50] = 5;
        new YotdRecordPatch(0x2FE, false).ApplyTo(r);
        Check(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)) == 0x2FE && r[0x3C] == 0 && r[0x3E] == 0 && r[0x48] == 0 && r[0x3B] == 125 && r[0x50] == 5,
            "the patch gives the kind's class and starts its animation; a gem's fields stay");
        new YotdRecordPatch(0x2E6, true).ApplyTo(r);
        Check(r[0x3B] == 0x7F && r[0x50] == 0xFF && r[0x41] == 1 && r[0x48] == 0, "scenery: never collected, no gems, animated");
    }

    static void ClassTable()
    {
        const uint Base = YearOfTheDragonForeignWriter.OverlayBase;
        int size = 0x2000 + 4 * YearOfTheDragonForeignWriter.ClassTableEntries + 0x40;
        byte[] overlay = new byte[size];
        uint end = Base + (uint)size - 0x20, table = Base + 0x2000;
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(4), end);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(8), table);
        uint[] functions = new uint[1024]; functions[1] = 0x80075058; functions[200] = 0x80077B3C; functions[0x108] = 0x8007E590;
        for (int c = 0; c < 1024; c++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x2000 + 4 * c), functions[c] ^ end);
        var read = YearOfTheDragonForeignWriter.ClassTable(overlay, "t", out int at);
        Check(at == 0x2000 && read[1] == 0x80075058 && read[200] == 0x80077B3C && read[5] == 0, "the class table is read as the game decodes it (XOR with the overlay's end)");
        byte[] written = YearOfTheDragonForeignWriter.WithClassTable(overlay, "t", new Dictionary<int, uint> { [0x2FE] = read[1], [0x2D7] = read[0x108] });
        var again = YearOfTheDragonForeignWriter.ClassTable(written, "t", out _);
        Check(again[0x2FE] == 0x80075058 && again[0x2D7] == 0x8007E590 && again[1] == read[1], "a new class runs its donor's function");
        int differ = Enumerable.Range(0, size / 4).Count(k => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(4 * k)) != BinaryPrimitives.ReadUInt32LittleEndian(written.AsSpan(4 * k)));
        Check(differ == 2 && written.Length == overlay.Length, "only those two table words change");
        Check(Refused(() => YearOfTheDragonForeignWriter.ClassTable(new byte[0x100], "Tiny", out _), "Tiny's code"), "a short overlay is refused in words");
    }

    static void Writer()
    {
        var villa = YearOfTheDragonLevels.All[1];
        byte[] entry = WriteFree.Level(villa, 2);
        // A frog copy (object 3) given a class of its own, its home moved with it; a vase of sub-area 1 whose model the main
        // area does not hold (only a patched copy may come in: its own model is registered by the foreign writer).
        var e = new YotdAreaEdits { Level = 1, Area = 0 };
        var frog = e.Add(3, new(1500, 2500, 360), 0); frog.Patch = new YotdRecordPatch(0x2D7, false);
        var vase = e.Add(0, new(1300, 2300, 360), 0, fromLevel: 1, fromArea: 1); vase.Patch = new YotdRecordPatch(0x2E6, false);
        var r = YearOfTheDragonLevelWriter.Apply(villa, entry, [e], null);
        var objects = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(villa, 0), r.Entry).Objects;
        Check(objects[6].Class == 0x2D7 && objects[7].Class == 0x2E6 && objects[6].Position == new Vector3f(1500, 2500, 360), "patched copies carry their new classes");
        var subs = YearOfTheDragonAreaData.Subfiles(r.Entry, villa.Name);
        byte[] logic = r.Entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var file = YearOfTheDragonLogicFile.Parse(logic, "t");
        var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        int own = I32(logic, at + 8 + 6 * 0x58), source = I32(logic, at + 8 + 3 * 0x58);
        Check(I32(logic, own) == 1500 * 16 && I32(logic, own + 4) == 2500 * 16 && I32(logic, own + 8) == 360 * 16, "the copy's home is where it stands (not its donor's)");
        Check(I32(logic, source) == 1250 * 16 && I32(logic, source + 4) == 2300 * 16, "the donor keeps its own home");
        Check(r.Gems == r.ReleaseGems, "patched copies count no gems themselves (the foreign writer counts its own)");
        var unpatched = new YotdAreaEdits { Level = 1, Area = 0 }; unpatched.Add(0, new(1300, 2300, 360), 0, fromLevel: 1, fromArea: 1);
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(villa, entry, [unpatched], null), "does not hold its model"), "an ordinary copy still needs the area to hold its model");
        // Objects of other games only in a main area.
        var sub = new YotdAreaEdits { Level = 1, Area = 1 }; sub.AddForeign("spyro1:red-gem", new(5100, 6100, 600), 0);
        Check(Refused(() => YearOfTheDragonForeignWriter.Prepare(villa, entry, new byte[0x3000], new byte[0x60000], [sub], null), "main area"), "a sub-area's are refused in words");
        // The list of a level's models, read as the game reads it (0x8002B5B0: entry after entry until one of 0; the class ids lie
        // right behind the 64): as many as may be listed end in time, one more runs on into the class ids.
        static int GameReads(int models)
        {
            var header = new byte[0x400];
            for (int k = 0; k < models + 2; k++)
            {
                BitConverter.GetBytes(0x9000 + 0x100 * k).CopyTo(header, YearOfTheDragonAreaData.RegistrationOffsets + 4 * k);
                BitConverter.GetBytes((ushort)(k == 0 || k == models + 1 ? 0 : 0x20 + k)).CopyTo(header, YearOfTheDragonAreaData.RegistrationClasses + 2 * k);
            }
            int read = 0;
            while (BitConverter.ToInt32(header, YearOfTheDragonAreaData.RegistrationOffsets + 4 * (read + 1)) > 0) read++;
            return read;
        }
        int most = YearOfTheDragonAreaData.MaxObjectModels;
        Check(GameReads(most) == most + 1 && GameReads(most + 1) > most + 2, $"the game reads a full list of {most} models to its end, and past it with one more ({GameReads(most + 1)})");
        YearOfTheDragonAreaData.CheckModelRoom("Sunny Villa", 57, most - 57);
        Check(Refused(() => YearOfTheDragonAreaData.CheckModelRoom("Sunny Villa", 57, most - 56), "at most 61 models"), "one kind of object more than the level's list holds is refused in words");
        // MoveHome replaces exact triples only.
        byte[] data = new byte[36];
        void P(int at2, int v) => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at2), v);
        P(0, 10); P(4, 20); P(8, 30); P(12, 10); P(16, 20); P(20, 31); P(24, 10); P(28, 20); P(32, 30);
        YearOfTheDragonLevelWriter.MoveHome(data, (10, 20, 30), (1, 2, 3));
        Check(I32(data, 0) == 1 && I32(data, 8) == 3 && I32(data, 12) == 10 && I32(data, 20) == 31 && I32(data, 24) == 1 && I32(data, 32) == 3, "a home is three words in a row, exactly");
    }

    static void Plain()
    {
        // A textured face over a 4-bit picture whose palette's colour 1 is pure red.
        byte[] vram = new byte[512 * 512 * 2];
        int px = 128, py = 0, cx = 256, cy = 300;
        BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan((cy * 512 + cx + 1) * 2), 31);    // red
        for (int y = 0; y < 8; y++) for (int x = 0; x < 2; x++) BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(((py + y) * 512 + px + x) * 2), 0x1111);
        int page = (512 + px) / 64 | (py / 256) << 4, clut = (512 + cx) / 16 | cy << 6;
        Spyro1Corner C(int v, byte u, byte w) => new(v, 128, 128, 128, u, w);
        var face = new Spyro1Face([C(0, 0, 0), C(1, 7, 0), C(2, 0, 7)], false, true, page, clut);
        var model = new Spyro1Model([new Spyro1Animation([[(0, 0, 0), (10, 0, 0), (0, 10, 0)]], [-1], 0, [face])], new byte[16], null, true);
        var flat = YearOfTheDragonForeignWriter.Plain(model, vram).Animations[0].Faces[0];
        Check(!flat.Textured && flat.Corners.All(c => c.R == 248 && c.G == 0 && c.B == 0), "with no room for its picture a face takes the picture's colour");
        // A box in one colour (z down): its top is the lightest, its underside the darkest, its sides between; a face with a colour of its own keeps it.
        (int, int, int)[] box = [(-9, -9, -20), (9, -9, -20), (9, 9, -20), (-9, 9, -20), (-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)];
        Spyro1Face Side(bool flattened, params int[] v) => new([.. v.Select(i => new Spyro1Corner(i, 160, 160, 170, 0, 0))], false, false, 0, 0) { Flattened = flattened };
        var lit = YearOfTheDragonForeignWriter.Lit(new Spyro1Model([new Spyro1Animation([box], [-1], 0,
            [Side(true, 0, 1, 2), Side(true, 4, 5, 6), Side(true, 0, 1, 5), Side(true, 1, 2, 6), Side(false, 0, 1, 2)])], new byte[16], null, true)).Animations[0].Faces;
        Check(lit[0].Corners[0].R > lit[2].Corners[0].R + 20 && lit[0].Corners[0].R > lit[3].Corners[0].R + 10 && lit[1].Corners[0].R < lit[2].Corners[0].R - 20 && lit[2].Corners[0].R != lit[3].Corners[0].R
            && lit[4].Corners[0].R == 160, "an object in plain colours is lit from above, so it keeps its form");
    }

    static void Radius()
    {
        var spec = new Spyro2ModelSpec([new Spyro2ModelAnimation([[(0, 0, 0), (320, 0, 0), (0, 320, 0)]], [2], [-1])],
            [new Spyro2ModelFace([0, 1, 2], [(128, 128, 128), (128, 128, 128), (128, 128, 128)], false, null)], Enumerable.Repeat((byte)0xFF, 16).ToArray(), null);
        uint[] steps = new uint[128];
        byte[] s2 = Spyro2ModelWriter.Write(spec, steps), s3 = Spyro2ModelWriter.Write(spec, steps, YearOfTheDragonForeignWriter.YotdFrameRadiusUnit);
        int h2 = I32(s2, 0x3C), h3 = I32(s3, 0x3C);
        Check(s2[h2 + 0x28 + 3] == 20 && s3[h3 + 0x28 + 3] == 40, "a frame's furthest point: sixteenths for Spyro 2, eighths for Year of the Dragon's flame test");
    }

    static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
    static bool Refused(Action a, string words)
    {
        try { a(); return false; }
        catch (InvalidDataException e) { if (!e.Message.Contains(words, StringComparison.Ordinal)) throw new InvalidOperationException($"refused, but said: {e.Message}"); return true; }
    }
}
