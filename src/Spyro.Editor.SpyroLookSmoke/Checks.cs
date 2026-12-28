using System.Buffers.Binary;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Spyro's look checks: source-free (settings, refusals, the executable routine, a level's code) and with the USA
/// game (the executable hook, a level's install) and the Spyro 2 disc (his model, read and packaged).</summary>
static class Checks
{
    static int s_checks;
    static void Check(bool ok, string what) { s_checks++; if (!ok) throw new Exception("FAILED: " + what); }
    static void Refuse(Action act, string what)
    {
        try { act(); }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or NativeSpyroLook.NoPictureRoomException) { s_checks++; return; }
        throw new Exception("NOT REFUSED: " + what);
    }
    static uint W(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>A small animated package (a cube that grows), as the look's code carries one.</summary>
    internal static CrashSpyroModel.Result Cube(int animations)
    {
        (double, double, double)[] Corners(double s) => [(-s, -s, -s), (s, -s, -s), (s, s, -s), (-s, s, -s), (-s, -s, s), (s, -s, s), (s, s, s), (-s, s, s)];
        var world = Enumerable.Range(0, animations).Select(a => new[] { Corners(100 + 10 * a), Corners(120 + 10 * a) }).ToArray();
        int[][] faces = [[0, 1, 2], [0, 2, 3], [4, 6, 5], [4, 7, 6], [0, 4, 5], [0, 5, 1], [1, 5, 6], [1, 6, 2], [2, 6, 7], [2, 7, 3], [3, 7, 4], [3, 4, 0]];
        var triangles = faces.Select(f => new CrashSpyroModel.Triangle(f, [(200, 100, 200), (200, 100, 200), (200, 100, 200)], false, null, (128, 128, 128))).ToList();
        var meta = Enumerable.Range(0, animations).Select(a => new CrashSpyroModel.Animation($"cube {a}", a % 2 == 0)).ToArray();
        return CrashSpyroModel.Package("cube", meta, world, triangles, false, null, new byte[0x80000]);
    }

    public static int Free()
    {
        // Settings: no file is the game's own look; Spyro 2 is saved, read back and removed again.
        string root = Path.Combine(Path.GetTempPath(), "spyro-look-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Check(SpyroLookSettings.Load(root) == SpyroLook.SpyroTheDragon, "no file: the game's own Spyro");
            SpyroLookSettings.Save(root, SpyroLook.Spyro2);
            Check(File.ReadAllText(SpyroLookSettings.PathFor(root)).Contains("\"spyro2\"") && SpyroLookSettings.Load(root) == SpyroLook.Spyro2, "Spyro 2 saved and read back");
            SpyroLookSettings.Save(root, SpyroLook.Hunter);
            Check(File.ReadAllText(SpyroLookSettings.PathFor(root)).Contains("\"hunter\"") && SpyroLookSettings.Load(root) == SpyroLook.Hunter, "Hunter saved and read back");
            SpyroLookSettings.Save(root, SpyroLook.Ripto);
            Check(File.ReadAllText(SpyroLookSettings.PathFor(root)).Contains("\"ripto\"") && SpyroLookSettings.Load(root) == SpyroLook.Ripto, "Ripto saved and read back");
            SpyroLookSettings.Save(root, SpyroLook.SpyroTheDragon);
            Check(!File.Exists(SpyroLookSettings.PathFor(root)), "the game's own look removes the file");
            File.WriteAllText(SpyroLookSettings.PathFor(root), "{\"schemaVersion\": 9, \"look\": \"spyro2\"}");
            Refuse(() => SpyroLookSettings.Load(root), "an unknown version");
            File.WriteAllText(SpyroLookSettings.PathFor(root), "{\"schemaVersion\": 1, \"look\": \"crash\"}");
            Refuse(() => SpyroLookSettings.Load(root), "an unknown look");
        }
        finally { Directory.Delete(root, true); }

        // Refusals, in the owner's words.
        string disc = Path.GetTempFileName();
        try
        {
            Check(NativeSpyroLook.WhyNot(SpyroLook.SpyroTheDragon, null, true) == null, "the game's own look is never refused");
            Check(NativeSpyroLook.WhyNot(SpyroLook.Spyro2, null, false)!.Contains("Spyro 2: Ripto's Rage! (USA) disc"), "no Spyro 2 disc");
            Check(NativeSpyroLook.WhyNot(SpyroLook.Spyro2, disc, true)!.Contains("Play as Crash"), "not with Play as Crash");
            Check(NativeSpyroLook.WhyNot(SpyroLook.Spyro2, disc, false) == null, "with the disc: allowed");
            Check(NativeSpyroLook.WhyNot(SpyroLook.Hunter, disc, false)!.Contains("Year of the Dragon (USA) disc"), "Hunter needs the Year of the Dragon disc, not Spyro 2's");
            Check(NativeSpyroLook.WhyNot(SpyroLook.Hunter, null, true, disc)!.Contains("Play as Crash") && NativeSpyroLook.WhyNot(SpyroLook.Hunter, null, false, disc) == null,
                "Hunter not with Play as Crash; with his disc: allowed");
            Check(NativeSpyroLook.WhyNot(SpyroLook.Ripto, null, false, disc)!.Contains("Ripto's Rage! (USA) disc") && NativeSpyroLook.WhyNot(SpyroLook.Ripto, disc, true)!.Contains("Play as Crash")
                && NativeSpyroLook.WhyNot(SpyroLook.Ripto, disc, false) == null, "Ripto needs the Spyro 2 disc, and goes not with Play as Crash");
        }
        finally { File.Delete(disc); }
        Check(NativeSpyroLook.NoRoomNote([]) == "" && NativeSpyroLook.NoRoomNote(["Tree Tops"]).Contains("Tree Tops"), "the note names the levels without room");
        Check(!NativeSpyroLook.Enabled, "off outside an export scope");
        using (NativeSpyroLook.Use(SpyroLook.Spyro2, "x.bin")) Check(NativeSpyroLook.Enabled, "on in a scope with the disc");
        using (NativeSpyroLook.Use(SpyroLook.SpyroTheDragon, "x.bin")) Check(!NativeSpyroLook.Enabled, "off with the game's own look");
        using (NativeSpyroLook.Use(SpyroLook.Hunter, "x.bin", "y.bin"))
            Check(NativeSpyroLook.Enabled && NativeSpyroLook.AsHunter && NativeSpyroLook.NoRoomNote(["Tree Tops"]).Contains("no room for Hunter in Tree Tops"), "playing as Hunter: on, and the notes name him");
        using (NativeSpyroLook.Use(SpyroLook.Hunter, "x.bin")) Check(!NativeSpyroLook.Enabled, "Hunter without his disc: off");
        using (NativeSpyroLook.Use(SpyroLook.Ripto, "x.bin", "y.bin"))
            Check(NativeSpyroLook.Enabled && NativeSpyroLook.AsRipto && NativeSpyroLook.AsSomebody && !NativeSpyroLook.AsHunter && NativeSpyroLook.NoRoomNote(["Tree Tops"]).Contains("no room for Ripto in Tree Tops"),
                "playing as Ripto: on, and the notes name him");
        using (NativeSpyroLook.Use(SpyroLook.Ripto, "", "y.bin")) Check(!NativeSpyroLook.AsHunter, "Ripto is not Hunter, whatever discs there are");
        Check(!NativeSpyroLook.Enabled && !NativeSpyroLook.AsHunter && !NativeSpyroLook.AsRipto, "the scope closes");

        // The executable's routine: the hide flag decides; the puppet's draw from its last word, else Spyro's own drawing.
        uint[] host = NativeSpyroLook.HostCode();
        Check(host.Length == NativeSpyroLook.HostWords && host[^1] == 0, "39 words, the last one the level's draw (0 until a level writes it)");
        Check(host[4] >> 26 == 4 && (short)(host[4] & 0xFFFF) == 5 && host[6] >> 26 == 4 && (short)(host[6] & 0xFFFF) == 3, "both branches go to Spyro's own drawing");
        Check(host[8] == (11u << 21 | 8) && host[10] == UniversalMips.EncodeJ(2, NativeSpyroLook.SpyroDraw), "jr t3 to the puppet, else j 0x80023AC4");
        Check((host[3] & 0xFFFF) == (NativeSpyroLook.HostPointer & 0xFFFF), "the draw word is read from the routine's last word");

        // A level's code (with a stand-in package).
        foreach (bool swims in new[] { true, false })
        {
            int[] ids = swims ? [.. NativeSpyroLook.SwimAnimations, Spyro2SpyroModel.Hover] : [Spyro2SpyroModel.Hover];
            var cube = Cube(ids.Length);
            const uint at = 0x80090000, update = 0x80085000, mode = 0x8008F000, floor = 0x8008F004;
            var (bytes, entry, draw, data, package) = NativeSpyroLook.LevelCode(at, update, cube.Package, ids, swims ? mode : 0, swims ? floor : 0);
            Check(W(bytes, 0) == NativeSpyroLook.EntryMarker, "the look's code starts with its marker (a word that does nothing)");
            Check(entry == at && draw > entry && data > draw && package > data && (package & 7) == 0, $"entry, draw, data, then the package 8-aligned ({(swims ? "swims" : "hover only")})");
            Check(bytes.AsSpan((int)(package - at)).SequenceEqual(cube.Package), "the package follows the code unchanged");
            int entryWords = Enumerable.Range(0, 20).First(i => W(bytes, 4 * i) == UniversalMips.EncodeJ(2, update));
            Check(entryWords < 20, "the entry goes on to the level's own update");
            int row = (int)(data - at) + NativeSpyroLook.RowOffset;
            Check(BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(row + 0x36)) == NativeSpyroLook.PuppetClass && bytes[row + 0x53] == 0xFF && bytes[row + 0x48] == 0,
                "the row: the basket's class, no save slot, alive");
            Check(W(bytes, (int)(data - at) + 32) == data + NativeSpyroLook.RowOffset && W(bytes, (int)(data - at) + 36) == 0, "the list: the row, then the end");
            bool LoadsFrom(uint address) => Enumerable.Range(0, (int)(data - at) / 4 - 1).Any(i =>
                W(bytes, 4 * i) >> 16 == (0x3C01u | 0) && (W(bytes, 4 * i) & 0xFFFF) == (uint)UniversalMips.Hi(address) && (W(bytes, 4 * i + 4) & 0xFFFF) == (address & 0xFFFF));
            Check(LoadsFrom(mode) == swims && LoadsFrom(floor) == swims, swims ? "reads the swim controller's mode and floor" : "a level that does not swim reads no swim words");
            Check(Enumerable.Range(0, (int)(data - at) / 4 - 1).Any(i => W(bytes, 4 * i) == (0x3C040000u | (uint)UniversalMips.Hi(package)) &&
                W(bytes, 4 * i + 4) == (0x24840000u | (package & 0xFFFF))), "the relocation call is given the package");
            Check(Enumerable.Range(0, (int)(data - at) / 4).Any(i => W(bytes, 4 * i) == UniversalMips.EncodeJ(3, NativeSpyroLook.Relocate)) &&
                Enumerable.Range(0, (int)(data - at) / 4).Any(i => W(bytes, 4 * i) == UniversalMips.EncodeJ(3, NativeSpyroLook.Animate)) &&
                Enumerable.Range(0, (int)(data - at) / 4).Any(i => W(bytes, 4 * i) == UniversalMips.EncodeJ(3, NativeSpyroLook.ObjectDraw)), "relocates, animates and draws with the game's own routines");
            Refuse(() => NativeSpyroLook.LevelCode(at + 4, update, cube.Package, ids, 0, 0), "a start that is not 8-aligned");
        }
        // Spyro's colours on his Spyro 2 palettes: only those palettes change.
        {
            var vram = new byte[0x80000];
            var rng = new Random(7);
            for (int k = 0; k < Spyro.Editor.Core.Spyro2.Spyro2SpyroColours.PaletteCount; k++)
                for (int i = 0; i < 16; i++)
                    BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(Spyro.Editor.Core.Spyro2.Spyro2SpyroColours.VramOffset(k) + 2 * i), (ushort)(rng.Next(1, 0x7FFF)));
            Check(ReferenceEquals(NativeSpyroLook.Pictures(vram, new Dictionary<string, (byte, byte, byte)>()), vram), "no colours: his own pictures");
            var red = NativeSpyroLook.Pictures(vram, new Dictionary<string, (byte, byte, byte)> { ["body"] = (220, 30, 30) });
            var palettes = Enumerable.Range(0, Spyro.Editor.Core.Spyro2.Spyro2SpyroColours.PaletteCount)
                .SelectMany(k => Enumerable.Range(Spyro.Editor.Core.Spyro2.Spyro2SpyroColours.VramOffset(k), 32)).ToHashSet();
            var differ = Enumerable.Range(0, vram.Length).Where(i => vram[i] != red[i]).ToList();
            Check(differ.Count > 0 && differ.All(palettes.Contains), "a body colour changes his palettes, nothing else");
        }
        Check(Spyro2SpyroModel.Neck(0x0E0003DF) == (112, 0, 66), "the neck word: x 112, y 0, z 66 (Spyro 2's idle, first frame)");
        StageTwo();
        HunterCode();
        HunterLegs();
        Eyes();
        Blows();
        Sequels.Free(Check);
        Console.WriteLine($"SPYRO_LOOK_FREE_OK checks={s_checks}");
        return 0;
    }

    /// <summary>Playing as Hunter (source-free): his moves, a level's code with his bow, the package with his arrow.</summary>
    static void HunterCode()
    {
        var moves = HunterPackage.Moves;
        var ids = moves.Select(m => m.Id).ToList();
        Check(ids.Distinct().Count() == ids.Count, "each of Hunter's movements once");
        Check(HunterPackage.ForSpyro.Values.All(ids.Contains) && NativeSpyroLook.SwimAnimations.All(ids.Contains) && ids.Contains(Spyro2SpyroModel.Hover), "every animation of Spyro's that he stands in for has a movement, and he swims and hovers");
        Check(new[] { 8, 13, 14, 15, 23, 29 }.All(a => HunterPackage.ForSpyro[a] == HunterPackage.Hurt) && HunterPackage.ForSpyro[12] == HunterPackage.Gallop && HunterPackage.ForSpyro[16] == HunterPackage.Glide,
            "hit: hurt; the charge: on all fours; the glide: on his wings");
        // Standing still for a while the game plays 19 or 40; he hung in the air while it did (2026-12-26).
        Check(new[] { 0, 9, 19, 20 }.All(a => HunterPackage.ForSpyro[a] == HunterPackage.Standing) && !HunterPackage.ForSpyro.ContainsKey(40), "waiting, and sliding down a slope: his feet on the ground");
        // How he gets on: one round of his legs covers the ground he really covers, and no step lets him freeze or race.
        Check(new[] { HunterPackage.Walking, HunterPackage.Jogging, HunterPackage.Running, HunterPackage.Gallop }.All(ids.Contains) && NativeSpyroLook.WalkTop < NativeSpyroLook.JogTop && NativeSpyroLook.JogTop + NativeSpyroLook.PaceKeep < 143,
            "he walks, jogs, runs (Spyro's run: 143 units a tick) and gallops by how far he gets");
        foreach (var (id, speed) in new[] { (HunterPackage.Walking, 40), (HunterPackage.Jogging, 90), (HunterPackage.Running, 143), (HunterPackage.Gallop, 306) })
        {
            var move = moves.First(m => m.Id == id); const int frames = 10; int parts64 = speed * HunterPackage.Pace(new Stand(false), move, frames) >> 8;
            Check(parts64 > HunterPackage.Least(move) && parts64 <= 64, $"movement {id} at {speed} units a tick: {parts64} of 64 parts of a frame");
        }
        Check(moves.Where(m => m.Clip is HunterModel.Clip.Standing or HunterModel.Clip.Treading or HunterModel.Clip.Swimming).All(m => HunterPackage.Pace(new Stand(false), m, 12) == 0 && HunterPackage.Least(m) == 0), "standing and swimming keep their own time");
        Check(moves.First(m => m.Id == Spyro2SpyroModel.Dash).Clip == HunterModel.Clip.SwimmingFast && moves.First(m => m.Id == Spyro2SpyroModel.Dive).Clip == HunterModel.Clip.Swimming, "a stroke of its own for swimming fast");
        var body = Cube(3); var arrow = Cube(1);
        byte[] both = HunterPackage.Join(body.Package, arrow.Package);
        Check(BinaryPrimitives.ReadInt32LittleEndian(both) == 4 && both.Length > body.Package.Length, "the arrow's shape is the package's last animation");
        byte[] map = new byte[NativeSpyroLook.MapBytes];
        var parts = new NativeSpyroLook.HunterParts(0, 0, 1, 1, 2, 2, 0, 3, [0, 1, 1], (10, 20, 30));
        const uint at = 0x80090000, update = 0x80085000;
        var (bytes, entry, draw, data, package) = NativeSpyroLook.LevelCode(at, update, both, [100, 112, 113], 0, 0, map, parts);
        int words = (int)(data - at) / 4;
        bool Has(uint word) => Enumerable.Range(0, words).Any(i => W(bytes, 4 * i) == word);
        Check(W(bytes, 0) == NativeSpyroLook.EntryMarker && entry == at && draw > entry && data > draw && package > data && (package & 7) == 0, "Hunter's code is laid out as the look's");
        Check(Has(UniversalMips.EncodeJ(3, update)) && !Has(UniversalMips.EncodeJ(2, update)), "the level's own update runs first, then the bow (what is near is known only then)");
        Check(Has(UniversalMips.EncodeJ(3, NativeSpyroLook.ObjectPass)) && Has(UniversalMips.EncodeJ(3, NativeSpyroLook.ObjectDraw)), "he and his arrows are drawn by the game's own object drawing");
        Check(bytes.AsSpan((int)(package - at)).SequenceEqual(both), "the package follows the code unchanged");
        Check(NativeSpyroLook.ReleaseTick < NativeSpyroLook.NextShotTick && NativeSpyroLook.NextShotTick < NativeSpyroLook.ShotTicks.Length, "an arrow leaves before the next can be drawn");
    }

    /// <summary>A power of a fairy's (source-free): a level's code is run through a shot, with the power and without; his eyes glow with it, and no longer.</summary>
    static void Eyes()
    {
        int[] frames = [4, 10, 5, 6];
        byte[] package = new byte[0x38 + 4 * frames.Length + 0x40 * frames.Length];
        BinaryPrimitives.WriteInt32LittleEndian(package, frames.Length);
        for (int i = 0; i < frames.Length; i++)
        {
            int header = 0x38 + 4 * frames.Length + 0x40 * i;
            BinaryPrimitives.WriteInt32LittleEndian(package.AsSpan(0x38 + 4 * i), header); package[header] = (byte)frames[i];
        }
        const uint at = 0x80090000, end = 0x80010000, stack = 0x801FF000, power = 0x80078768, pressed = 0x80077378; const int shotClip = 4;
        foreach (bool glows in new[] { true, false })
            foreach (bool powered in new[] { true, false })
            {
                var parts = new NativeSpyroLook.HunterParts(0, 1, 2, 2, 3, 3, 0, shotClip, [1, 1, 1, 0], (10, 20, 30)) { Paces = new byte[4], Least = new byte[4], Glow = glows ? Stand.Eyes_ : null, EyePlace = (640, 480), ShotSpeed = 840, ShotTicks = 20 };
                var (bytes, entry, _, _, _) = NativeSpyroLook.LevelCode(at, 0x80085000, package, [100, 101, 102, 103], 0, 0, new byte[NativeSpyroLook.MapBytes], parts);
                var cpu = new TinyR3000();
                cpu.Copy(at, bytes);
                foreach (uint call in new uint[] { 0x80085000, 0x8004BE4C, 0x800171FC, 0x800175B8, 0x80016AB4 }) { cpu.Put(call, UniversalMips.JrRa); cpu.Put(call + 4, 0x24020000); }
                // (The game's copy to picture memory: here it notes what goes where, and how often.)
                const uint copy = 0x8005FA28, note = 0x80120000; uint[] noting = [0x3C088012, 0xAD040000, 0xAD050004, 0x8D090008, 0, 0x25290001, UniversalMips.JrRa, 0xAD090008];
                for (int i = 0; i < noting.Length; i++) cpu.Put(copy + 4 * (uint)i, noting[i]);
                for (uint i = 0; i < 12; i += 4) cpu.Put(note + i, 0);
                byte[] Copied(int bytes_, uint from) => [.. Enumerable.Range(0, bytes_).Select(i => (byte)cpu.Get(from + (uint)i, 1))];
                cpu.Put(0x800700F4, 0x80100000); cpu.Put(0x80100000, 0);                 // nothing near him
                cpu.Put(power, powered ? 600u : 0); cpu.Put(0x800758E4, 0x80016AB4);   // (sparks are thrown by nobody here)
                int most = 0;
                for (int tick = 0; tick < 12; tick++)
                {
                    cpu.Put(pressed, tick == 0 ? 0x20u : 0);
                    cpu.Regs[29] = stack; cpu.Regs[31] = end; cpu.Writes.Clear(); cpu.Run(entry, end);
                    // His rows: every place in the code that is the puppet's row with the shot's animation.
                    int Flying(int clip) => Enumerable.Range(0, bytes.Length / 4 - 0x1A).Count(i => cpu.Get(at + 4 * (uint)i + 0x36, 2) == NativeSpyroLook.PuppetClass
                        && cpu.Get(at + 4 * (uint)i + 0x3C, 1) == clip && cpu.Get(at + 4 * (uint)i + 0x64) is > 0 and < 100);
                    most = Math.Max(most, Flying(shotClip));
                }
                Check(most == (glows && powered ? 3 : 1), $"a shot {(powered ? "with" : "without")} a fairy's power, {(glows ? "Ripto" : "Hunter")}: {most} in the air");
                Check(cpu.Get(note + 8) == (glows && powered ? 3 : 0), $"his eyes' colours change {cpu.Get(note + 8)} times in twelve ticks {(powered ? "with" : "without")} a power ({(glows ? "Ripto" : "Hunter")})");
                if (glows && powered)
                {
                    Check(Copied(8, cpu.Get(note)).SequenceEqual(Stand.Eyes_.Bytes(640, 480)[..8]) && Copied(32, cpu.Get(note + 4)).SequenceEqual(Stand.Eyes_.Steps[2]), "his eyes glow: the third step's colours go where the level has them");
                    HashSet<string> seen = [];
                    void Ticks(int n) { for (int tick = 0; tick < n; tick++) { cpu.Regs[29] = stack; cpu.Regs[31] = end; cpu.Run(entry, end); seen.Add(Convert.ToHexString(Copied(32, cpu.Get(note + 4)))); } }
                    Ticks(2 * GlowingEyes.StepCount * GlowingEyes.Hold);
                    Check(seen.SetEquals(Stand.Eyes_.Steps.Select(Convert.ToHexString)), "they pulse through all their steps and back");
                    cpu.Put(power, 0); uint before = cpu.Get(note + 8); seen.Clear(); Ticks(9);
                    Check(seen.SetEquals([Convert.ToHexString(Stand.Eyes_.Own)]) && cpu.Get(note + 8) == before + 1, "the power is over: once his own colours come back, and nothing more is copied");
                    cpu.Put(power, 600);
                }
                // Something that can be hit, right where the shot leaves: a flame's hit, or with the power a superflame's.
                cpu.Put(0x80100008, 0x80101000); cpu.Put(0x80101000, 0x00400040); cpu.Put(0x80101004, 0x00400040);
                for (int tick = 0; tick < 16; tick++) { cpu.Regs[29] = stack; cpu.Regs[31] = end; cpu.Put(pressed, tick == 0 ? 0x20u : 0); cpu.Run(entry, end); }
                Check(cpu.Get(0x80100018) == (glows && powered ? 0x90000 : 0x10000), $"the hit {(powered ? "with" : "without")} a power, {(glows ? "Ripto" : "Hunter")}: {cpu.Get(0x80100018):X}");
            }
    }

    /// <summary>The blow and the shots that bounce (source-free): a level's code is run past made-up things of the game's classes.</summary>
    static void Blows()
    {
        int[] frames = [4, 10, 10, 10, 10, 5, 6, 4, 5, 2, 2];                          // standing, walking, jogging, running, gallop, three shots, the blow, the shot and a small one
        const int gallop = 4, blow = 8, shot = 9;
        byte[] package = new byte[0x38 + 4 * frames.Length + 0x40 * frames.Length];
        BinaryPrimitives.WriteInt32LittleEndian(package, frames.Length);
        for (int i = 0; i < frames.Length; i++)
        {
            int header = 0x38 + 4 * frames.Length + 0x40 * i;
            BinaryPrimitives.WriteInt32LittleEndian(package.AsSpan(0x38 + 4 * i), header); package[header] = (byte)frames[i];
        }
        byte[] map = new byte[NativeSpyroLook.MapBytes]; map[12] = gallop;
        const uint at = 0x80090000, end = 0x80010000, stack = 0x801FF000, thing = 0x80100000, box = 0x80101000, list = 0x800700F4, pressed = 0x80077378, sounds = 0x80130000, sines = 0x8006CBF8;
        foreach (bool lightning in new[] { false, true })
        {
            string who = lightning ? "Ripto" : "Hunter";
            var parts = new NativeSpyroLook.HunterParts(0, 3, 6, 6, 5, 7, 0, shot, [1, 1, 1, 1, 1, 0, 0, 0, 0], (0, 0, 0))
            {
                Walking = 1, Jogging = 2, Gallop = gallop, InTheAir = gallop + 1, Blow = blow, BlowLast = 4, Paces = new byte[9], Least = new byte[9], ShotSpeed = 700, ShotTicks = 12, Clinks = true, Sinks = !lightning,
                Glow = lightning ? Stand.Eyes_ : null, EyePlace = (640, 480), Kinds = FirstGameTargets.Of([0x012, 0x0C3, 0x0C2, 0x186, 0x079], c => c)
            };
            var (bytes, entry, draw, data, _) = NativeSpyroLook.LevelCode(at, 0x80085000, package, [100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110], 0, 0, map, parts);
            TinyR3000 Level(int wall = 0, bool aims = false)
            {
                var cpu = new TinyR3000();
                cpu.Copy(at, bytes);
                foreach (uint call in new uint[] { 0x80085000, 0x8004BE4C, 0x800171FC, 0x800175B8, 0x80016AB4, 0x8005FA28, NativeSpyroLook.ObjectPass, NativeSpyroLook.ObjectDraw, NativeSpyroLook.ListClear, NativeSpyroLook.SpyroDraw })
                { cpu.Put(call, UniversalMips.JrRa); cpu.Put(call + 4, 0x24020000); }
                cpu.Put(0x8004BE50, 0x24020000 | (uint)wall);
                if (!aims) foreach (var (i, word) in new uint[] { 0xAC800000, 0xAC800004, UniversalMips.JrRa, 0xAC800008 }.Index()) cpu.Put(0x800175B8 + 4 * (uint)i, word);   // (the shot stays where it is)
                foreach (var (i, word) in new uint[] { 0x3C088013, 0x8D09008C, 0x8D0A0404, 0, 0x000A5880, 0x01685821, 0xAD690408, 0x254A0001, UniversalMips.JrRa, 0xAD0A0404 }.Index()) cpu.Put(NativeSwimming.PlaySound + 4 * (uint)i, word);   // (notes which samples are heard)
                cpu.Put(0x800761D0, sounds); cpu.Put(sounds + 140, 0x3000); cpu.Put(0x800758E4, 0x80016AB4);
                for (uint i = 0; i < 320; i++) cpu.Put(sines + 2 * i, (uint)(short)Math.Round(4096 * Math.Sin(i * Math.PI / 128)) & 0xFFFF, 2);
                cpu.Put(data + NativeSpyroLook.DRelocated, 1); cpu.Put(list, 0);
                return cpu;
            }
            void Thing(TinyR3000 cpu, int kind, int x, uint n = 0)
            {
                uint o = thing + 0x58 * n;
                cpu.Put(list + 4 * n, o); cpu.Put(list + 4 * n + 4, 0); cpu.Put(o + 8, box); cpu.Put(o + 0xC, (uint)x); cpu.Put(o + 0x36, (uint)kind, 2);
                cpu.Put(box, 0x02000200); cpu.Put(box + 4, 0x02000200);
            }
            void Tick(TinyR3000 cpu) { cpu.Regs[29] = stack; cpu.Regs[31] = end; cpu.Run(entry, end); }
            uint row = data + NativeSpyroLook.DRow;

            // He charges past or at one thing: when the blow is seen, and what of it as the game's charge opens the thing.
            (int Seen, double AtHit, bool After) Charge(int kind, int step, int wall = 0)
            {
                var cpu = Level(wall); Thing(cpu, kind, 20000); cpu.Put(NativeSpyroLook.SpyroAnimation + 1, 12, 1);
                int seen = 0; double hit = -1; bool after = false;
                for (int x = 12000 + step / 3; x < 24000; x += step)
                {
                    cpu.Put(NativeSpyroLook.SpyroPosition, (uint)x);
                    int edge = 20000 - x - 0x200; if (edge <= NativeSpyroLook.BlowReach) cpu.Put(thing + 0x48, 0xFD, 1);
                    Tick(cpu); cpu.Regs[29] = stack; cpu.Regs[31] = end; cpu.Run(draw, end);
                    bool strikes = cpu.Get(row + 0x3D, 1) == blow; if (strikes) seen++;
                    if (hit < 0 && edge <= NativeSpyroLook.BlowReach) hit = strikes ? cpu.Get(row + 0x3E, 1) + cpu.Get(row + 0x40, 1) / 64.0 : 99;
                    after = strikes;
                }
                return (seen, hit, after);
            }
            foreach (int step in new[] { 244, 300 })
            {
                var (seen, hit, after) = Charge(0x0C3, step);
                Check(seen >= 6 && hit is >= 1 and <= 2.5 && !after, $"{who} strikes as the charge opens the chest, {step} units a tick (seen {seen} ticks, at the hit frame {hit:0.0}), and runs on");
            }
            Check(Charge(0x012, 300).Seen == 0 && Charge(0x0C3, 300, wall: 1).Seen == 0, $"{who} doesn't strike at what only stands there, nor through a wall");

            // A shot meets one thing.
            (bool Bounced, int Left, bool Away, string Heard) Shoot(int kind, bool beaten = false)
            {
                var cpu = Level(); Thing(cpu, kind, 0); bool bounced = false, away = true; int left = 0;
                for (int tick = 0; tick < 40; tick++)
                {
                    cpu.Put(pressed, tick == 0 ? 0x20u : 0); Tick(cpu);
                    if (beaten && cpu.Get(thing + 0x18) != 0) cpu.Put(thing + 0x48, 0xFD, 1);
                    left = 0;
                    for (uint r = entry; r < data + 0x100; r += 4)
                        if (cpu.Get(r + 0x36, 2) == NativeSpyroLook.PuppetClass && cpu.Get(r + 0x3C, 1) >= shot && cpu.Get(r + 0x64) is > 0 and < 100)
                        { left++; if (cpu.Get(r + 0x68) == 2) { bounced = true; away &= (int)cpu.Get(r + 0x58) < 0; } }
                }
                Check(cpu.Get(sounds + 140) == 0x3000, $"{who}: the shot's sound is itself again");
                return (bounced, left, away, string.Join(" ", Enumerable.Range(0, (int)cpu.Get(sounds + 0x404)).Select(i => cpu.Get(sounds + 0x408 + 4 * (uint)i) is var s && s == 0x3000 ? "shot" : s == 0x3000 + HunterSound.FirstGameClinkAt ? "clink" : s.ToString("X"))));
            }
            Check(Shoot(0x0C3) is (true, 0, true, "shot clink") && Shoot(0x079) is (true, 0, true, "shot clink"), $"{who}: a shot is heard; at a chest that wants a charge, or at a creature it can't hurt, it bounces off with a clink, away from it, and is gone ({Shoot(0x0C3)}, {Shoot(0x079)})");
            Check(Shoot(0x0C2, beaten: true) is (false, 0, _, "shot") && Shoot(0x186) is (false, 0, _, "shot") && Shoot(0x012) is (false, 0, _, "shot"), $"{who}: no bounce off what the shot opens, a chest that counts it, or a stone ({Shoot(0x0C2, beaten: true)}, {Shoot(0x186)}, {Shoot(0x012)})");

            // He aims past the chest a shot can't open.
            {
                var cpu = Level(aims: true); Thing(cpu, 0x0C3, 1500); Thing(cpu, 0x0C2, 4000, 1); int aimed = 0;
                for (int tick = 0; tick < 12 && aimed == 0; tick++)
                {
                    cpu.Put(pressed, tick == 0 ? 0x20u : 0); Tick(cpu);
                    for (uint r = entry; r < data + 0x100; r += 4) if (cpu.Get(r + 0x36, 2) == NativeSpyroLook.PuppetClass && cpu.Get(r + 0x3C, 1) == shot && cpu.Get(r + 0x64) is > 0 and < 100) aimed = (int)cpu.Get(r + 0x58);
                }
                Check(aimed is > 3500 and < 4500, $"{who} aims at the basket, not at the chest in front of it that wants a charge ({aimed})");
            }
        }
        var (kinds, idle, counting) = FirstGameTargets.Of([0x012, 0x0C3, 0x0C2, 0x186, 0x300], c => c == 0x300 ? 0x191 : c);
        Check(kinds.SequenceEqual([0x0C3, 0x300, 0x012, 0x186]) && idle == 2 && counting == 3 && !FirstGameTargets.Shut.Intersect(FirstGameTargets.Idle).Any(), "a brought chest counts as the one it stands for");
    }

    /// <summary>His legs from walking to jogging to running and back, at every moment of a step: a level's code is run tick by
    /// tick (the game's own step between two frames as the game does it), and each frame it shows is one the movement has.
    /// The game crashed where a movement was taken over at its last frame (Stone Hill, 2026-12-27).</summary>
    static void HunterLegs()
    {
        int[] frames = [4, 10, 10, 10, 5, 6]; const byte speed = 24;                 // standing, walking, jogging, running, shooting, a shorter run with the bow
        byte[] package = new byte[0x38 + 4 * frames.Length + 0x40 * frames.Length];
        BinaryPrimitives.WriteInt32LittleEndian(package, frames.Length);
        for (int i = 0; i < frames.Length; i++)
        {
            int header = 0x38 + 4 * frames.Length + 0x40 * i;
            BinaryPrimitives.WriteInt32LittleEndian(package.AsSpan(0x38 + 4 * i), header);
            package[header] = (byte)frames[i]; package[header + 0xC] = speed;
        }
        const uint at = 0x80090000, end = 0x80010000, stack = 0x801FF000;
        var parts = new NativeSpyroLook.HunterParts(0, 3, 5, 5, 4, 4, 0, 0, [1, 1, 1, 1, 0, 1], (10, 20, 30))
            { Walking = 1, Jogging = 2, Running = 3, Stopping = 0, Gallop = 3, Paces = [0, 90, 90, 90, 0, 90], Least = [0, 8, 8, 8, 0, 8] };
        var (bytes, _, draw, data, _) = NativeSpyroLook.LevelCode(at, 0x80085000, package, [100, 101, 102, 103, 104, 105], 0, 0, new byte[NativeSpyroLook.MapBytes], parts);
        var cpu = new TinyR3000();
        cpu.Copy(at, bytes);
        foreach (uint call in new[] { NativeSpyroLook.ObjectPass, NativeSpyroLook.ObjectDraw, NativeSpyroLook.ListClear, NativeSpyroLook.SpyroDraw }) cpu.Put(call, UniversalMips.JrRa);
        cpu.Put(data + NativeSpyroLook.DRelocated, 1);
        cpu.Put(NativeSpyroLook.SpyroAnimation + 1, 1, 1);
        uint row = data + NativeSpyroLook.DRow; int x = 100000, stepNow = 0, left = 0, changes = 0, outside = 0; var shown = new HashSet<int>(); var random = new Random(20261227);
        for (int tick = 0; tick < 6000; tick++)
        {
            if (left-- <= 0) { stepNow = random.Next(0, 170); left = random.Next(1, 14); }
            cpu.Put(NativeSpyroLook.SpyroPosition, (uint)(x += stepNow));
            int before = (int)cpu.Get(row + 0x3D, 1);
            cpu.Regs[29] = stack; cpu.Regs[31] = end; cpu.Run(draw, NativeSpyroLook.Animate);
            int R(uint offset) => (int)cpu.Get(row + offset, 1); void P(uint offset, int value) => cpu.Put(row + offset, (uint)value, 1);
            int part = R(0x40) + R(0x41);
            if (part < 64) P(0x40, part);
            else if (R(0x3C) != R(0x3D)) { P(0x40, 0); P(0x41, speed); P(0x3C, R(0x3D)); P(0x3E, R(0x3F)); P(0x3F, R(0x3F) + 1); }   // without asking for the last frame
            else { P(0x40, part & 63); P(0x3E, R(0x3F)); P(0x3F, R(0x3F) + 1 >= frames[R(0x3D)] ? 0 : R(0x3F) + 1); }
            cpu.Writes.Clear(); cpu.Run(cpu.Regs[31], end);
            if (R(0x3D) != before) changes++;
            shown.Add(R(0x3C));
            if (R(0x3E) >= frames[R(0x3C)] || R(0x3F) >= frames[R(0x3D)]) outside++;
        }
        Check(changes > 300 && shown.IsSupersetOf([1, 2, 3]), $"he walks, jogs and runs by how far he gets ({changes} changes)");
        Check(outside == 0, $"every frame of his legs is one the movement has ({outside} were not)");
    }

    /// <summary>With both sequels' discs (read only): every level of theirs as Create BIN writes it with Hunter.</summary>
    public static int HunterSequels(string yotd, string spyro2, PlayAs who = PlayAs.Hunter) => Sequels.Discs(yotd, spyro2, who, Check, () => { Console.WriteLine($"SPYRO_LOOK_SEQUELS_OK checks={s_checks}"); return 0; });

    /// <summary>The life counter's head in one piece: a corner is three signed bytes, and one too far out would come back on the other side (Ripto's horn did).</summary>
    static void Whole(byte[] head)
    {
        int corners = head[0], shape = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(12));
        System.Numerics.Vector3 At(uint k) => new((sbyte)head[0x10 + 3 * k], (sbyte)head[0x11 + 3 * k], (sbyte)head[0x12 + 3 * k]);
        float longest = 0;
        for (int f = 0; f < head[1]; f++)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(shape + 8 * f)); uint[] k = [w >> 23 & 127, w >> 16 & 127, w >> 9 & 127, w >> 2 & 127];
            longest = Math.Max(longest, k.Max(a => k.Max(b => System.Numerics.Vector3.Distance(At(a), At(b)))));
        }
        Check(longest is > 10 and < 90 && corners > 60, $"the life counter's head is in one piece ({corners} corners, the longest edge {longest:0})");
    }

    /// <summary>The face on the sequels' life counter blinks with its eyes, and all of it lies in the piece of the picture the games change for that.</summary>
    static void Blinks(PlayerFigure who)
    {
        var Face = (double shut) => HunterFace.Draw(who, HunterFace.CounterView(who), HunterFace.Width, HunterFace.Height, HunterFace.Squash, shut, low: 0.7);
        var (open, closed) = (Face(0), Face(1));
        int inside = 0, outside = 0;
        for (int y = 0; y < HunterFace.Height; y++)
            for (int x = 0; x < HunterFace.Width; x++)
                if (open[x, y] != closed[x, y])
                    if (x >= HunterFace.EyeX && x < HunterFace.EyeX + HunterFace.EyeWidth && y >= 11 && y < 10 + HunterFace.EyeHeight) inside++; else outside++;
        Check(inside > 12 && outside == 0, $"the face on the life counter blinks with its eyes ({inside} points change, {outside} outside the games' piece)");
    }

    /// <summary>With the Spyro 2 disc (read only): Ripto, his clips, his package and his head on the life counter.</summary>
    public static int Ripto(string spyro2)
    {
        var ripto = Spyro.Editor.Core.Ripto.RiptoModel.Read(new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2));
        foreach (var clip in Enum.GetValues<HunterModel.Clip>())
        {
            var frames = ripto.Frames(clip);
            if (clip == HunterModel.Clip.StrikeLegs) { Check(frames.Count == 0, "Ripto strikes as he runs: no leap"); continue; }
            Check(frames.Count > 0 && frames.All(f => f.Length == ripto.Vertices) && ripto.Faces.All(f => f.Vertices.All(v => v < ripto.Vertices)), $"Ripto {clip}: whole bodies his faces fit");
            Check(frames.All(f => f.Max(p => p.Z) - f.Min(p => p.Z) < 2600 && f.All(p => p.Length() < 2600)), $"Ripto {clip}: nothing of him flies off");
        }
        // His collar stands behind his head like a cobra's hood, narrow at his neck and wide at its edge, in every pose: it is no cloak down his back (2026-12-27).
        // It leans back whenever he moves fast, so that his head and the way ahead can be seen.
        // Seen from behind as he stands: his shadow is not drawn over the hem of his robe, and the lower end of his scepter does not come out of its back.
        var robe = ripto.Faces.Where(f => f.TwoSided && f.Vertices.Any(v => ripto.Frames(HunterModel.Clip.Standing)[0][v].Z > -40)).ToArray(); Check(robe.Length == 12 && robe.All(f => f.Nearer == 1), $"Ripto: the hem of his robe ({robe.Length} faces) comes before his shadow");
        Check(ripto.Frames(HunterModel.Clip.Standing).All(p => { var hand = (p[43] + p[44] + p[108] + p[109] + p[110] + p[111]) / 6; return new[] { 41, 42, 70 }.All(v => (p[v] - hand).Length() < 150); }), "Ripto: his scepter ends below his hand");
        var stands = Spyro.Editor.Core.Ripto.RiptoModel.CollarOf(ripto.Frames(HunterModel.Clip.Standing)[0]);
        Check(stands.Up is > 50 and < 66 && stands.Wide > 1.3 * stands.Narrow, $"Ripto stands with his collar up behind his head ({stands})");
        foreach (var clip in Enum.GetValues<HunterModel.Clip>().Except([HunterModel.Clip.StrikeLegs, HunterModel.Clip.Rolling, HunterModel.Clip.Dying, HunterModel.Clip.Flattened, HunterModel.Clip.Hurt]))
        {
            var collars = ripto.Frames(clip).Select(Spyro.Editor.Core.Ripto.RiptoModel.CollarOf).ToArray();
            Check(collars.All(c => c.Up is > 8 and < 85 && c.Far > 0.85 * stands.Far && c.Far < 1.45 * stands.Far && c.Wide > 1.15 * c.Narrow), $"Ripto {clip}: his collar is a collar ({collars.MinBy(c => c.Up)} to {collars.MaxBy(c => c.Up)})");
        }
        foreach (var clip in new[] { HunterModel.Clip.Running, HunterModel.Clip.Gallop, HunterModel.Clip.GallopLeap, HunterModel.Clip.WingsGlide, HunterModel.Clip.WingsFlap, HunterModel.Clip.ShootRunning, HunterModel.Clip.SwimmingFast })
            Check(ripto.Frames(clip).All(f => Spyro.Editor.Core.Ripto.RiptoModel.CollarOf(f).Up < 52), $"Ripto {clip}: the wind lays his collar back");
        Check((ripto.Grip - ripto.Frames(HunterModel.Clip.Shoot)[Spyro.Editor.Core.Ripto.RiptoModel.ShotAway][43]).Length() > 900, "his scepter is longer than half of him");
        // His blow: the scepter's ball goes up over his head and comes down before him, seen beside his collar as it lands.
        {
            var blow = ripto.Frames(HunterModel.Clip.Strike); var hit = blow[HunterModel.StrikeHit]; int ball = Enumerable.Range(0, hit.Length).MaxBy(v => hit[v].X); float top = blow[HunterModel.StrikeHeld].Where((_, v) => ripto.OfHead(v)).Min(p => p.Z);  // (his horn's tip)
            Check(blow.Count == HunterModel.StrikeFrames && blow[HunterModel.StrikeHeld][ball].Z < top + 300 && blow[HunterModel.StrikeHit][ball].Z > blow[HunterModel.StrikeHeld][ball].Z + 900 && blow[HunterModel.StrikeHit][ball].X > 700, $"Ripto's scepter comes down before him ({blow[HunterModel.StrikeHeld][ball]} to {blow[HunterModel.StrikeHit][ball]})");
        }
        Check(ripto.Glow is { } glow && glow.Steps.Count == GlowingEyes.StepCount && ripto.Faces.Count(f => f.Texture is { } t && (t.ClutX, t.ClutY) == ripto.EyeColours) == 2, "nothing but his two eyes has the colours that glow");
        // His eyes lie on his skin: from wherever they are seen, they come in front of it in the later games' order (one went missing from the side, 2026-12-27).
        var skin = ripto.Faces.Where(f => f.Texture == null && f.Vertices.All(ripto.OfHead) && f.Colours[0].R > 150).ToArray(); var eyes = ripto.Faces.Where(f => f.Texture != null && f.Vertices.All(ripto.Eyes.Contains)).ToArray();
        foreach (var pose in ripto.Frames(HunterModel.Clip.Running))
            for (int yaw = -70; yaw <= 70; yaw += 10)
            {
                float a = yaw * MathF.PI / 180; System.Numerics.Vector2 Flat(int v) => new(-pose[v].X * MathF.Sin(a) + pose[v].Y * MathF.Cos(a), pose[v].Z);
                float Far(Spyro.Editor.Core.YearOfTheDragon.YotdFace f) => (f.Vertices.Length == 4 ? f.Vertices : [.. f.Vertices, f.Vertices[0]]).Sum(v => -(pose[v].X * MathF.Cos(a) + pose[v].Y * MathF.Sin(a))) * (float)HunterPlayer.Size - 128 * Math.Clamp(2 * f.Nearer, -4, 3);
                float Turn(Spyro.Editor.Core.YearOfTheDragon.YotdFace f) { var p = f.Vertices.Select(Flat).ToArray(); return Enumerable.Range(0, p.Length).Sum(i => p[i].X * p[(i + 1) % p.Length].Y - p[(i + 1) % p.Length].X * p[i].Y); }
                bool Over(Spyro.Editor.Core.YearOfTheDragon.YotdFace f, System.Numerics.Vector2 q)
                {
                    bool within = false; var p = f.Vertices.Select(Flat).ToArray();
                    for (int i = 0; i < p.Length; i++) { var (m, n) = (p[i], p[(i + 1) % p.Length]); if (m.Y > q.Y != n.Y > q.Y && q.X < (n.X - m.X) * (q.Y - m.Y) / (n.Y - m.Y) + m.X) within = !within; }
                    return within;
                }
                foreach (var eye in eyes.Where(e => Math.Abs(Turn(e)) > 4000))
                {
                    var middle = eye.Vertices.Select(Flat).Aggregate((p, q) => p + q) / eye.Vertices.Length;
                    foreach (var f in skin.Where(f => Turn(f) * Turn(eye) > 0 && Over(f, middle))) Check(Far(eye) < Far(f), $"Ripto's eye shows on his skin from {yaw} degrees");
                }
            }
        int[] sizes = [.. new[] { 1, HunterPackage.Lean, HunterPackage.Leanest }.Select(step => HunterPackage.Build(ripto, [.. HunterPackage.Moves.Where(m => HunterPackage.Has(step, m.Id))], step).Package.Length)];
        Check(sizes[0] < 110000 && sizes[1] < sizes[0] && sizes[2] < sizes[1] - 2000, $"Ripto's package: {string.Join(", ", sizes.Select(s => s.ToString("N0")))} bytes");
        byte[] own = new byte[1732]; own[2] = 22; own[3] = 0xFF;
        byte[] head = HunterHead.Build(ripto, own);
        Check(head.Length == own.Length, "Ripto's head is as long as the one it replaces");
        Whole(head);
        
        Blinks(ripto);
        Console.WriteLine($"SPYRO_LOOK_RIPTO_OK checks={s_checks}");
        return 0;
    }

    /// <summary>With the Year of the Dragon disc (read only): Hunter, his clips and his package.</summary>
    public static int Hunter(string yotd)
    {
        var hunter = HunterModel.Read(new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd));
        foreach (var clip in Enum.GetValues<HunterModel.Clip>())
        {
            var frames = hunter.Frames(clip);
            Check(frames.Count > 0 && frames.All(f => f.Length == frames[0].Length) && hunter.Faces.All(f => f.Vertices.All(v => v < frames[0].Length)), $"{clip}: whole bodies his faces fit");
        }
        // His blow: out of the run with a spring, the bow from his right across to his left, never so high that the camera loses his head.
        {
            var blow = hunter.Frames(HunterModel.Clip.Strike); int[] bow = [.. Enumerable.Range(hunter.Vertices - HunterGear.Count, 14)];
            float Aside(int f) => bow.Average(v => blow[f][v].Y);
            Check(blow.Count == HunterModel.StrikeFrames && Aside(HunterModel.StrikeHeld) * Aside(HunterModel.StrikeHit + 1) < 0 && Math.Abs(Aside(HunterModel.StrikeHeld) - Aside(HunterModel.StrikeHit + 1)) > 500 && hunter.Frames(HunterModel.Clip.StrikeLegs).Count > 0, $"Hunter's bow swings across ({Aside(HunterModel.StrikeHeld):0} to {Aside(HunterModel.StrikeHit + 1):0})");
            Check(blow.All(f => f.Min(p => p.Z) > -1500), $"and his head stays in the picture ({blow.Min(f => f.Min(p => p.Z)):0})");
        }
        // The wings spread level and evenly on both sides, his body ahead.
        foreach (var f in hunter.Frames(HunterModel.Clip.WingsGlide))
        {
            float left = -f.Min(p => p.Y), right = f.Max(p => p.Y);
            Check(left > 900 && right > 900 && Math.Abs(left - right) < 0.2f * (left + right), $"the glide is straight: wings {left:0} and {right:0} to the sides");
        }
        var built = HunterPackage.Build(hunter, HunterPackage.Moves);
        var half = HunterPackage.Build(hunter, HunterPackage.Moves, HunterPackage.Leanest, HunterPackage.Detail.Half);
        Check(BinaryPrimitives.ReadInt32LittleEndian(built.Package) == HunterPackage.Moves.Count + 1 && BinaryPrimitives.ReadInt32LittleEndian(half.Package) == HunterPackage.Moves.Count + 1, "every movement and the arrow");
        Check(built.Package.Length is > 40000 and < 110000 && half.Package.Length < 0.8 * built.Package.Length, $"the package {built.Package.Length:N0} bytes, the leanest {half.Package.Length:N0}");
        // His head on Spyro the Dragon's life counter: in the bytes of Spyro's, in colours, whole.
        byte[] own = new byte[1732]; own[2] = 22; own[3] = 0xFF;
        byte[] head = HunterHead.Build(hunter, own);
        int corners = head[0], faces = head[1], paint = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(8)), shape = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(12)), paints = (shape - paint) / 4;
        Check(head.Length == own.Length && BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4)) == 0x10 && corners is > 60 and < 128 && paint == 0x10 + (3 * corners + 3 & ~3) && shape + 8 * faces <= head.Length,
            $"the life counter's head: {corners} corners, {faces} faces, {paints} colours in the room of Spyro's");
        int[] Of(int at) { uint w = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(at)); return [(int)(w >> 23 & 127), (int)(w >> 16 & 127), (int)(w >> 9 & 127), (int)(w >> 2 & 127)]; }
        var parts = Enumerable.Range(0, faces).Select(f => (At: Of(shape + 8 * f), Paint: Of(shape + 8 * f + 4))).ToArray();
        Whole(head);
        Blinks(hunter);
        Check(parts.All(f => f.At.All(k => k < corners) && f.Paint.All(k => k < paints) && f.At.Distinct().Count() == (f.At[2] == f.At[3] ? 3 : 4)), "the life counter's head: every face has its corners and colours");
        (int R, int G, int B) Colour(int k) => (head[paint + 4 * k], head[paint + 4 * k + 1], head[paint + 4 * k + 2]);
        double Side((int[] At, int[] Paint) f) => f.At.Average(k => (double)(sbyte)head[0x11 + 3 * k]);
        bool White((int[] At, int[] Paint) f) => f.Paint.All(k => Colour(k) is { R: > 190, G: > 190, B: > 190 });
        bool Iris((int[] At, int[] Paint) f) => f.Paint.All(k => Colour(k) is var c && c.G > c.R + 40 && c.B > c.R + 40);
        Check(new Func<(int[], int[]), bool>[] { White, Iris }.All(eye => parts.Any(f => eye(f) && Side(f) < -3) && parts.Any(f => eye(f) && Side(f) > 3)), "the life counter's head: the white and the iris of both eyes");
        Console.WriteLine($"SPYRO_LOOK_HUNTER_OK checks={s_checks}");
        return 0;
    }

    /// <summary>Stage 2 (source-free): the moves, a level's moves and plans, the level's animations, the code's map and timing.</summary>
    static void StageTwo()
    {
        var moves = NativeSpyroLook.Moves;
        Check(moves.All(m => m.Spyro1 is >= 0 and < NativeSpyroLook.MapBytes) && moves.Select(m => m.Spyro1).Distinct().Count() == moves.Count,
            "each of Spyro the Dragon's animations has one move at most");
        Check(new[] { 0, 1, 2, 3, 5, 6, 12, 15, 16, 31 }.All(a => moves.Single(m => m.Spyro1 == a).Spyro2 == a), "the moves both games number alike keep their number");
        Check(moves.Single(m => m.Spyro1 == 40).Spyro2 == 38, "waiting: Spyro 2's sit-and-look-round (38), not his swim (40)");
        var all = Enumerable.Range(0, 62).ToHashSet();
        HashSet<int> shared = [.. NativeSpyroLook.SharedAnimations];
        var (ids, map) = NativeSpyroLook.LevelMoves(shared, all, swims: true, hover: true);
        Check(ids.Take(6).SequenceEqual([.. NativeSpyroLook.SwimAnimations, Spyro2SpyroModel.Hover]), "the swims, then the hover, come first");
        Check(ids[map[0]] == 0 && ids[map[2]] == 2 && ids[map[17]] == Spyro2SpyroModel.Hover && map[10] == map[2], "standing, running, the drop (the hover's animation), a roll runs");
        Check(map[33] == 0xFF && map[34] == 0xFF && map[19] == 0xFF, "no flight where he does not fly; none of a level's own animations it lacks");
        Check(ids.Distinct().Count() == ids.Count, "each Spyro 2 animation once");
        var flying = new HashSet<int>(shared) { 33, 34, 35 };
        var (fids, fmap) = NativeSpyroLook.LevelMoves(flying, all, false, false);
        Check(fids[fmap[33]] == 33 && fids[fmap[34]] == 34 && fids[fmap[35]] == 35, "a flight level flies with Spyro 2's flight");
        var flap = new HashSet<int>(shared) { 34 };
        Check(NativeSpyroLook.LevelMoves(flap, all, false, true).Map[34] == 0xFF, "the hover's flap (34 without flight) is not flight");
        var (mids, mmap) = NativeSpyroLook.LevelMoves(new HashSet<int>(shared) { 18, 19, 40 }, all, false, false, NativeSpyroLook.LookPlan.Main);
        Check(NativeSpyroLook.ExtraMoves.All(a => mmap[a] == 0xFF) && mmap[0] != 0xFF && mmap[12] != 0xFF, "main moves only: the extras show the game's own Spyro");
        var (sids, smap) = NativeSpyroLook.LevelMoves(shared, all, true, false, NativeSpyroLook.LookPlan.SwimsAndHover);
        Check(sids.SequenceEqual(NativeSpyroLook.SwimAnimations) && smap.All(b => b == 0xFF), "swims and hover only: stage 1");
        Check(NativeSpyroLook.LevelMoves(shared, all, false, false, NativeSpyroLook.LookPlan.SwimsAndHover).Ids.Count == 0, "nothing to show: nothing installed");
        Check(NativeSpyroLook.PlanStep(NativeSpyroLook.LookPlan.Smooth, 22) == 2 && NativeSpyroLook.PlanStep(NativeSpyroLook.LookPlan.Smooth, 9) == 1 &&
            NativeSpyroLook.PlanStep(NativeSpyroLook.LookPlan.Lighter, 22) == 3 && NativeSpyroLook.PlanStep(NativeSpyroLook.LookPlan.Main, 22) == 4 &&
            NativeSpyroLook.PlanStep(NativeSpyroLook.LookPlan.Lightest, 4) == 1, "each plan's frame steps");
        // A level's own animations: its data's player stream (header +0x50).
        byte[] data = new byte[0x200];
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x50), 0x100);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x100), 18); BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x104), 0x28);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x130), 40); BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x134), 0x28);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x160), -1);
        var level = NativeSpyroLook.LevelAnimations(data);
        Check(level.Contains(18) && level.Contains(40) && shared.All(level.Contains) && !level.Contains(19), "a level's animations: the shared ones and its stream's");
        Check(NativeSpyroLook.LevelAnimations(new byte[0x40]).SetEquals(shared), "no stream: the shared ones");
        // The code with a map.
        var cube = Cube(3);
        byte[] m = Enumerable.Repeat((byte)0xFF, NativeSpyroLook.MapBytes).ToArray(); m[0] = 1; m[2] = 2; m[7] = 1;
        const uint at = 0x80090000, update = 0x80085000;
        var (bytes, entry, draw, codeData, package) = NativeSpyroLook.LevelCode(at, update, cube.Package, [Spyro2SpyroModel.Hover, 0, 2], 0, 0, m);
        int words = (int)(codeData - at) / 4;
        Check(Enumerable.Range(0, words).Any(i => W(bytes, 4 * i) == UniversalMips.EncodeJ(2, NativeSpyroLook.SpyroDraw)), "the draw goes on to Spyro's own drawing where nothing shows");
        int mapAt = Enumerable.Range(0, words - 15).Select(i => 4 * i).First(o => bytes.AsSpan(o, NativeSpyroLook.MapBytes).SequenceEqual(m));
        Check(mapAt > 0 && mapAt + NativeSpyroLook.MapBytes <= codeData - at, "the map is in the code, before the data");
        Check(bytes.AsSpan(mapAt - 4, 3).SequenceEqual(cube.FrameCounts.Select(c => (byte)c).ToArray()), "the frame counts it scales by are the package's");
        Check(Enumerable.Range(0, words).Count(i => W(bytes, 4 * i) is var w && w >> 26 == 0 && (w & 63) == 0x1B) >= 3, "frames are scaled by division (divu)");
        Refuse(() => NativeSpyroLook.LevelCode(at, update, cube.Package, [0, 2], 0, 0, m), "a map naming an animation the package lacks");
        Refuse(() => NativeSpyroLook.LevelCode(at, update, cube.Package, [Spyro2SpyroModel.Hover, 0, 2], 0, 0, new byte[10]), "a map of the wrong size");
    }

    /// <summary>With the USA game (read only): the executable hook and a level's install.</summary>
    public static int Source(string usa)
    {
        var disc = UniversalDiscImage.Read(usa);
        byte[] exe = disc.Exe.ToArray(), original = disc.Exe.ToArray();
        NativeSpyroLook.PatchExe(exe);
        var changed = Enumerable.Range(0, exe.Length / 4).Where(i => W(exe, 4 * i) != W(original, 4 * i)).Select(i => 0x8000F800u + 4 * (uint)i).ToArray();
        Check(changed.All(a => a == NativeSpyroLook.RendererCheck || a == NativeSpyroLook.RendererCall || a >= NativeSpyroLook.Host && a < NativeSpyroLook.Host + 4 * NativeSpyroLook.HostWords),
            "the hook changes only the renderer's two words and the routine");
        Check(changed.Contains(NativeSpyroLook.RendererCheck) && changed.Contains(NativeSpyroLook.RendererCall) && NativeSpyroLook.IsInstalled(exe), "the renderer is hooked");
        var again = exe.ToArray(); NativeSpyroLook.PatchExe(again);
        Check(again.AsSpan().SequenceEqual(exe), "hooking again changes nothing");
        var crash = original.ToArray(); UniversalCrashPlayer.PatchExe(crash);
        var before = crash.ToArray();
        Refuse(() => NativeSpyroLook.PatchExe(crash), "a game with Play as Crash");
        Check(crash.AsSpan().SequenceEqual(before), "the refusal changes nothing");
        var other = original.ToArray(); BinaryPrimitives.WriteUInt32LittleEndian(other.AsSpan((int)(NativeSpyroLook.RendererCall - 0x8000F800)), 0);
        Refuse(() => NativeSpyroLook.PatchExe(other), "a renderer that differs from the USA game's");

        // Playing as Hunter: the same hook, the charge's push, and the rescue scene's own drawings of Spyro.
        using (NativeSpyroLook.UseHunter("y.bin"))
        {
            var cheetah = original.ToArray(); NativeSpyroLook.PatchExe(cheetah);
            var more = Enumerable.Range(0, cheetah.Length / 4).Where(i => W(cheetah, 4 * i) != W(exe, 4 * i)).Select(i => 0x8000F800u + 4 * (uint)i).ToArray();
            Check(NativeSpyroLook.IsInstalled(cheetah) && more.Contains(0x80044FE0u) && more.Contains(0x8001D28Cu) &&
                more.All(a => a == 0x80044FE0 || a is >= 0x8001CD00 and < 0x8001D600 || a >= NativeSpyroLook.Host && a < NativeSpyroLook.HostPointer),
                "Hunter changes only the charge's push, the rescue's calls and the look's own routine");
            var twice = cheetah.ToArray(); NativeSpyroLook.PatchExe(twice);
            Check(twice.AsSpan().SequenceEqual(cheetah), "again: nothing changes");
            using (NativeSpyroLook.UseRipto("x.bin"))
            {
                var ripto = original.ToArray(); NativeSpyroLook.PatchExe(ripto);
                Check(W(ripto, 0x357E0) == W(original, 0x357E0) && Enumerable.Range(0, ripto.Length / 4).Count(i => W(ripto, 4 * i) != W(cheetah, 4 * i)) == 1,
                    "Ripto changes the same but for the charge: he runs as fast as Spyro does");
            }
        }

        // The look off: an export step changes nothing.
        var replacements = new Dictionary<int, byte[]>();
        var untouched = original.ToArray();
        NativeSpyroLook.ApplyForExportAsync(usa, replacements, disc.EntryBytes, untouched, []).GetAwaiter().GetResult();
        Check(replacements.Count == 0 && untouched.AsSpan().SequenceEqual(original), "off: nothing changes");

        // A level's install (a stand-in package without pictures): Dark Hollow, the original game's.
        const int dark = 12, entry = 14;
        var cube = Cube(1);
        var package = new NativeSpyroLook.CrashSpyroModelPackage(cube.Package, cube.Vram, [Spyro2SpyroModel.Hover], 0, 0);
        byte[] lexe = original.ToArray(), overlay = disc.EntryBytes(entry - 1), data = disc.EntryBytes(entry);
        var bindings = UniversalExeBindings.Read(original, dark);
        var ov = new UniversalOverlay(overlay, bindings);
        var installed = NativeSpyroLook.Install(lexe, dark, overlay, data, "Dark Hollow", package, []);
        var after = UniversalExeBindings.Read(lexe, dark);
        Check(after[UniversalExeBindings.UpdateGlobal].Value == installed.Addresses.Entry && after[UniversalExeBindings.CopyBufferGlobal].Value > installed.Addresses.Package,
            "the update binding goes to the look's entry; the copy buffer moves past the package");
        int keep = (int)(ov.CopyBuffer - UniversalOverlay.Base);
        Check(installed.Overlay.AsSpan(0, keep).SequenceEqual(overlay.AsSpan(0, keep)), "the level's own code is kept as it was");
        int codeAt = (int)(installed.Addresses.Entry - UniversalOverlay.Base);
        Check(Enumerable.Range(0, 20).Any(i => W(installed.Overlay, codeAt + 4 * i) == UniversalMips.EncodeJ(2, ov.Update)), "the look's entry goes on to the level's own update");
        Check(installed.LevelData.AsSpan().SequenceEqual(data), "no pictures to place: the level data is unchanged");
        Check(NativeSpyroLook.Carries(lexe, dark, installed.Overlay) && !NativeSpyroLook.Carries(original, dark, overlay), "the level is known to carry the look (and the original not)");
        // His weapon's sounds lie in the finished level: the shot's where the flame's began, silence, then the clink; nothing else of the level changes.
        foreach (bool lightning in new[] { false, true })
        {
            string who = lightning ? "Ripto" : "Hunter";
            var heard = NativeSpyroLook.WithSounds(new Stand(lightning), installed with { LevelData = installed.LevelData.ToArray() }).LevelData;
            var layout = new NativeLevelSoundLayout(data); var bank = heard.AsSpan(layout.BankOffset, layout.Sound.BankByteLength).ToArray();
            int flame = (int)W(data, layout.SoundOffset + 0x108 + 20 * HunterSound.FirstGameFlame), clink = flame + HunterSound.FirstGameClinkAt, end = clink;
            do end += 16; while ((bank[end - 15] & 1) == 0);
            int hiss = flame; do hiss += 16; while ((data[layout.BankOffset + hiss - 15] & 1) == 0);
            int Loud(int from, int to) => Enumerable.Range(from / 16, (to - from) / 16).Count(i => bank.AsSpan(16 * i + 2, 14).IndexOfAnyExcept((byte)0) >= 0);
            Check(Loud(flame, clink) is > 200 and < 900 && Loud(clink - 0x100, clink) == 0 && Loud(clink, end) > 200, $"{who}: the shot's sound, silence and the clink in the finished level ({Loud(flame, clink)}, {Loud(clink - 0x100, clink)}, {Loud(clink, end)} parts)");
            var differs = Enumerable.Range(0, data.Length).Where(i => heard[i] != data[i]).ToArray();
            Check(differs.Length > 0 && differs[0] >= layout.BankOffset + flame && differs[^1] < layout.BankOffset + hiss, $"{who}: only the flame's sound changes in the level");
        }
        var lchanged = Enumerable.Range(0, lexe.Length / 4).Count(i => W(lexe, 4 * i) != W(original, 4 * i));
        Check(lchanged <= 4, "only the level's update and copy-buffer bindings change in the executable");
        // Twilight Harbor ships fuller than the editor's margin: no room for even a small model, refused in words.
        const int harbor = 62, harborEntry = 74;
        using (GameRam.Use(GameMemoryMode.PlayStation2MB))
            try
            {
                NativeSpyroLook.Install(original.ToArray(), harbor, disc.EntryBytes(harborEntry - 1), disc.EntryBytes(harborEntry), "Twilight Harbor", package, []);
                Check(false, "a level without room is refused");
            }
            catch (InvalidDataException e)
            { Check(e.Message.StartsWith("Twilight Harbor has no room for Spyro 2's Spyro") && e.Message.Contains("PlayStation's memory"), "no room: refused in words: " + e.Message); }
        Console.WriteLine($"SPYRO_LOOK_SOURCE_OK checks={s_checks}");
        return 0;
    }

    /// <summary>Manual, with the user's Spyro 2 disc: his model read and packaged.</summary>
    public static int Spyro2(string spyro2)
    {
        var model = Spyro2SpyroModel.Read(new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2), Spyro2SpyroModel.SwimmingLevel);
        Check(model.Faces.Count == 295 && model.Faces.All(f => f.Texture != null), "295 faces, all with pictures");
        foreach (int id in model.Available)
        {
            var frames = model.Frames(id);
            Check(frames.Count > 0 && frames.All(f => f.Length == Spyro2SpyroModel.Vertices), $"animation {id}: {frames.Count} frames of 230 vertices");
            Check(frames.All(f => f.All(v => Math.Abs(v.X) < 2048 && Math.Abs(v.Y) < 2048 && Math.Abs(v.Z) < 2048)), $"animation {id} stays within his size");
        }
        Check(model.Available.Contains(Spyro2SpyroModel.Hover) && NativeSpyroLook.SwimAnimations.All(model.Available.Contains), "the hover and the swims are read");
        var textured = model.Package([.. NativeSpyroLook.SwimAnimations.Append(Spyro2SpyroModel.Hover).Select(id => new Spyro2SpyroModel.Pick(id))]);
        var painted = model.Package([new Spyro2SpyroModel.Pick(Spyro2SpyroModel.Hover)], textured: false);
        Check(textured.VertexCount == 230 && textured.FaceCount == 413 && UniversalAssetImport.TextureDescriptorOffsets(textured.Package).Count == 413, "the swims and the hover: 413 textured triangles");
        Check(UniversalAssetImport.TextureDescriptorOffsets(painted.Package).Count == 0 && painted.Package.Length < textured.Package.Length, "painted: no pictures");
        var moves = Spyro2SpyroModel.Read(new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2), Spyro2SpyroModel.MoveLevels);
        Check(NativeSpyroLook.Moves.All(mv => moves.Available.Contains(mv.Spyro2)), "every move's Spyro 2 animation is read (his own and the move levels' pieces)");
        Console.WriteLine($"SPYRO_LOOK_SPYRO2_OK checks={s_checks} package {textured.Package.Length:N0} bytes (swims and hover), painted hover {painted.Package.Length:N0}");
        return 0;
    }
}
