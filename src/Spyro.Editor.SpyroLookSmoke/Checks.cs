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
        }
        finally { File.Delete(disc); }
        Check(NativeSpyroLook.NoRoomNote([]) == "" && NativeSpyroLook.NoRoomNote(["Tree Tops"]).Contains("Tree Tops"), "the note names the levels without room");
        Check(!NativeSpyroLook.Enabled, "off outside an export scope");
        using (NativeSpyroLook.Use(SpyroLook.Spyro2, "x.bin")) Check(NativeSpyroLook.Enabled, "on in a scope with the disc");
        using (NativeSpyroLook.Use(SpyroLook.SpyroTheDragon, "x.bin")) Check(!NativeSpyroLook.Enabled, "off with the game's own look");
        using (NativeSpyroLook.Use(SpyroLook.Hunter, "x.bin", "y.bin"))
            Check(NativeSpyroLook.Enabled && NativeSpyroLook.AsHunter && NativeSpyroLook.NoRoomNote(["Tree Tops"]).Contains("no room for Hunter in Tree Tops"), "playing as Hunter: on, and the notes name him");
        using (NativeSpyroLook.Use(SpyroLook.Hunter, "x.bin")) Check(!NativeSpyroLook.Enabled, "Hunter without his disc: off");
        Check(!NativeSpyroLook.Enabled && !NativeSpyroLook.AsHunter, "the scope closes");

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
            var move = moves.First(m => m.Id == id); const int frames = 10; int parts64 = speed * HunterPackage.Pace(move, frames) >> 8;
            Check(parts64 > HunterPackage.Least(move) && parts64 <= 64, $"movement {id} at {speed} units a tick: {parts64} of 64 parts of a frame");
        }
        Check(moves.Where(m => m.Clip is HunterModel.Clip.Standing or HunterModel.Clip.Treading or HunterModel.Clip.Swimming).All(m => HunterPackage.Pace(m, 12) == 0 && HunterPackage.Least(m) == 0), "standing and swimming keep their own time");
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
    public static int HunterSequels(string yotd, string spyro2) => Sequels.Discs(yotd, spyro2, Check, () => { Console.WriteLine($"SPYRO_LOOK_SEQUELS_OK checks={s_checks}"); return 0; });

    /// <summary>With the Year of the Dragon disc (read only): Hunter, his clips and his package.</summary>
    public static int Hunter(string yotd)
    {
        var hunter = HunterModel.Read(new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd));
        foreach (var clip in Enum.GetValues<HunterModel.Clip>())
        {
            var frames = hunter.Frames(clip);
            Check(frames.Count > 0 && frames.All(f => f.Length == frames[0].Length) && hunter.Faces.All(f => f.Vertices.All(v => v < frames[0].Length)), $"{clip}: whole bodies his faces fit");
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
