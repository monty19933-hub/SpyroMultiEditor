using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A fly-in for a Spyro 2 level, "like Spyro the Dragon" (the owner's wish, 2026-11-22). Spyro the Dragon shows,
/// on every way into a level, a flight through the sky with the level's name in its lettering and the treasure found
/// pouring into its gold chest, then Spyro gliding down onto the level's start (outputs/FlyIn-20261122/README.md). Spyro 2
/// keeps its own flying screen (the level's name and "Treasure Found" in its own lettering, beside a spinning gem) but
/// puts Spyro straight down at the start. With the fly-in on, when the level starts playing:
/// <list type="bullet">
/// <item>Spyro glides down out of the sky beyond the start (as the camera the level starts with sees it), towards the
/// camera, and lands on it (<see cref="FlyFrames"/> frames) while the camera stays where the level put it, looking on;
/// then he turns to the start's heading;</item>
/// <item>"Entering &lt;the level's name&gt;..." is written at the top in Spyro 2's own lettering (its text routine,
/// 0x8004A59C, the one its flying screen and Guidebook write with);</item>
/// <item>Spyro 2's "chest" (Spyro 2 has no treasure chest: its gems come in wicker baskets, vases and jars, so it is the
/// level's own gem basket, else its vase, else its gem jar: <see cref="ChestClasses"/>) stands in front of the landing
/// spot, and every gem already found in the level flies from above Spyro into it, each with its own game's model:
/// Spyro 2's gems in their colours, Spyro the Dragon's gems (brought in on the Spyro 2 tab) as Spyro the Dragon's, gems
/// from baskets and vases as Spyro 2's of that value; "Treasure Found" (the game's own words) counts them up;</item>
/// <item>✕ skips it; pausing, a talk or anything else that stops play ends it at once (Spyro put on the start).</item>
/// </list>
/// How: the level's code overlay carries a small program (appended, the overlay grown by whole 2,048-byte sectors) that
/// its update function returns into (as <see cref="Spyro2ObjectiveExe"/>'s does; the two chain). The chest and the
/// flying gems are objects the writer adds to the level (hidden until shown), of classes no level uses, drawn with the
/// model of the class they show: the program copies the model table's entry (0x80068C94 + 4 x class) when the fly-in
/// starts. A class without a case in the level's update switch runs no code, and the executable's object drawing loop
/// (0x800438E8) draws every object whose state is not negative with its class's model, so the copies only look like a
/// chest and gems: nothing can be collected twice. The program keeps its state in the overlay, which every level load
/// brings back fresh: the fly-in plays on each way into the level (as Spyro the Dragon's), not after a death.
/// Until the program shows them, and again once it hides them, the stand-ins have <see cref="InertClass"/>: the class
/// the game's object setup gives no model and no place in its drawing grid, whatever the model table holds.</summary>
public static class Spyro2FlyIn
{
    // Game addresses (USA).
    public const uint GameState = 0x800681C8, Objects = 0x80066F14, Spyro = 0x80069FF0, Bits = 0x8006AC84, ModelTable = 0x80068C94;
    public const uint Pad = 0x8006A95E, DrawText = 0x8004A59C, PlaySound = 0x80050720, TreasureFoundText = 0x80010138;
    /// <summary>The game's primitive pointer (where DrawText writes its letters, 40 bytes each) and the end of the frame
    /// buffer it points into (0x801DA444 or 0x801BE444: the two alternate frame by frame). The game builds a frame, starts
    /// the GPU on it, then runs the levels' update: there the pointer still points at the end of the frame the GPU has just
    /// started, while the letters are drawn with the next frame (the HUD text list 0x80067000). Letters written there were
    /// overwritten as the frame after next was built into that buffer while the GPU still drew them: the GPU followed a
    /// broken link into low memory (its DMA seen at address 3) and drew garbage until the library's DrawSync gave up (a
    /// strip of noise along the top of the screen, a second or two stopped; seed 4242's Zephyr, where the frames are big).
    /// So the program's letters go into two areas of its own, one for each of the two frame buffers.</summary>
    public const uint PrimitivePointer = 0x80067030, PrimitiveEnd = 0x80067034;
    /// <summary>Bytes a letter takes (DrawText's textured quad), and the letters of "Treasure Found" and the count (at most
    /// three digits).</summary>
    public const int LetterBytes = 40, FoundLetters = 13, CountLetters = 3;
    /// <summary>DrawText begins a letter before it knows whether there is one: behind the last it writes a colour table's number
    /// (0x618) 0x16 bytes on. An area is this much longer than its letters; what stood there was spoilt (seen 2026-12-27: the
    /// next program's first instruction, and the game stopped).</summary>
    public const int AfterLetters = 0x18, AfterAt = 0x16, AfterValue = 0x618;

    /// <summary>Bytes of each of the program's two letter areas for a title: one frame's letters (the title, "Treasure Found",
    /// the count) and room for the title again (a frame whose update ran twice).</summary>
    public static int TextAreaBytes(string title) => LetterBytes * (2 * Letters(title) + FoundLetters + CountLetters);

    /// <summary>The letters DrawText draws of a text (spaces draw none).</summary>
    public static int Letters(string text) => text.Count(ch => ch != ' ');
    /// <summary>Spyro's heading (a byte, 0-255) and the same in 4,096ths (a word); the camera's state (position, aim,
    /// angles and their copies: 0x80067E80-0x80067F7F), held as it was while Spyro flies in.</summary>
    public const uint SpyroYaw = 0x80069FFE, SpyroYaw12 = 0x8006A05C, Camera = 0x80067E80;
    public const int CameraBytes = 0x100;
    public const int GemClass = 1;
    /// <summary>What the gems go into, the first the level has: Spyro 2's own gem basket (wicker, class 200; Spyro 2 has
    /// no treasure chest: its gems come in baskets, vases and jars), else its vase (201), else the water levels' gem jar (209).</summary>
    public static readonly IReadOnlyList<int> ChestClasses = [200, 201, 209];
    /// <summary>Holders whose gems are Spyro 2's (their +0x50 is the gem value they give).</summary>
    public static readonly IReadOnlySet<int> HolderClasses = new HashSet<int> { 128, 200, 201, 207, 208, 209 };
    /// <summary>Spyro 2's gem values in the order of the gem model's parts (red, green, blue, gold, pink).</summary>
    public static readonly IReadOnlyList<int> GemValues = [1, 2, 5, 10, 25];
    /// <summary>Classes no Spyro 2 level places, registers or runs (the range the objects of other games are given:
    /// <see cref="Spyro2Spyro1Import"/>, which takes them from the bottom); the fly-in's stand-ins take free ones from the top. Not 249 and 250:
    /// the objectives' program treats every object of those classes in any level as a dragon or an egg.</summary>
    public const int FirstFreeClass = Spyro2Spyro1Import.FirstClass, LastFreeClass = Spyro2Spyro1Import.LastClass;
    /// <summary>The class the stand-ins have in the level's file and whenever they are hidden. The game's object setup
    /// (0x8001D028, as a level starts and again after its first-visit scene) gives an object a model and a place in the
    /// drawing grid only when its class is below 768 (slti at 0x8001D068) and the model table has an entry for it;
    /// otherwise the object gets no model (+8 = 0) and stays out of the grid (+0x34 = -1, 0x80041524). The model table is
    /// never cleared between levels, so the aliases' entries still name the models of the last level whose fly-in played
    /// (Glimmer's basket and gem, in memory the next level has filled). Stand-ins that came with their alias classes were
    /// put in the grid with a "model" read from that memory, and the grid's drawing loops (0x8003D150, 0x8003DF48,
    /// 0x8003EF8C) read through it: a CPU address error just as play started, after the level's first-visit scene, in an
    /// all-options Random Game (seed 777: Idol Springs, Colossus, Hurricos, Crystal Glacier; 2026-11-29). With this class
    /// the setup never looks at the model table for them; the program gives each its alias class as it shows it.</summary>
    public const int InertClass = 768;

    // Timing and placing (world units; frames of the game's update).
    public const int FlyFrames = 64, FlyShift = 6, GemFrames = 16, GemShift = 4, LaunchEvery = 4, HoldFrames = 45, Slots = 6;
    public const int FromAhead = 5000, UpDistance = 3500, ChestAhead = 600, ChestSide = 900, ChestBelow = 350, GemFrom = 900, GemInto = 250, GemArc = 800;
    public const int TitleY = 24, BottomY = 198, TextColour = 2, CharWidth = 9;
    public const int MaxEntries = 255;
    internal const int Fly = 1, Chest = 2, Done = 3;

    /// <summary>The levels a fly-in can be given: the ordinary levels (not the homeworlds, where Spyro walks out of a doorway;
    /// not the speedways, where he flies the whole time; not the boss arenas or Dragon Shores).</summary>
    public static bool Offered(int levelIndex) => levelIndex is (>= 1 and <= 6) or (>= 10 and <= 13) or (>= 15 and <= 18) or 22 or 23 or 25 or 26;

    /// <summary>Why <paramref name="level"/> can't have a fly-in (null: it can).</summary>
    public static string? Refusal(Spyro2Level level) => Offered(level.TemplateIndex) ? null
        : level.IsHomeworld ? $"{level.Name} is a homeworld: Spyro walks out of a level's doorway there, so it has no fly-in."
        : $"{level.Name} has no fly-in: only Spyro 2's ordinary levels get one (not the speedways, where Spyro flies the whole time, nor the boss arenas or Dragon Shores).";

    /// <summary>Whether the edits ask for the fly-in in this level.</summary>
    public static bool Wanted(Spyro2LevelEdits? edits) => edits?.Look?.FlyIn == true;

    /// <summary>One gem the fly-in can show: the placed object whose collected bit says it was found, the stand-in class
    /// pair it is drawn with, the model part (a Spyro 2 gem's colour) and the value it adds to the count.</summary>
    public sealed record Entry(int Object, int Part, int Value, int Pair);

    /// <summary>What a level's fly-in was given (the overlay's table, read back by <see cref="Read"/>).</summary>
    public sealed record Plan(int Level, int ObjectCount, int ChestRecord, int FirstSlot, IReadOnlyList<(int Alias, int Source)> Pairs,
        IReadOnlyList<Entry> Entries, string Title, int FromX, int FromY, int ChestX, int ChestY, int Heading)
    {
        /// <summary>The gems of other games among <see cref="Entries"/> (drawn with a model other than Spyro 2's gem).</summary>
        public int ForeignEntries => Entries.Count(e => Pairs[e.Pair].Source != GemClass);
    }

    /// <summary>The level written with its fly-in: the chest and gem stand-ins added (hidden), the program appended to the
    /// overlay. <paramref name="spyro1Gems"/>: the classes Spyro the
    /// Dragon's gems were given in the level. Refused (<see cref="InvalidDataException"/>) when the level leaves no memory
    /// or no free class for it.</summary>
    public static Spyro2LevelWriteResult Apply(Spyro2Disc disc, Spyro2Level level, Spyro2LevelWriteResult result, string name, IReadOnlyCollection<int> spyro1Gems)
    {
        if (Refusal(level) is { } why) throw new InvalidDataException(why);
        byte[] release = Spyro2Levels.ReadOverlay(disc, level);
        byte[] overlay = result.Overlay ?? release;
        // Classes with code of their own in the level (its overlay's update and spawn switches, and the code objects brought
        // from other levels carry) are never a stand-in's: the game would run that code for the stand-in (Idol Springs and
        // Colossus in an all-new game froze after their first-visit scene: a scene actor's class taken).
        var own = Spyro2Overlay.Parse(level, release);
        HashSet<int> withCode = [.. own.Update.Cases.Keys, .. own.Spawn.Cases.Keys, .. result.Imported?.CodeClasses ?? [], .. result.Imported?.SpawnClasses ?? [], .. result.TaskClasses];
        var (entry, plan) = AddStandIns(level, result.Entry, release, name, spyro1Gems, withCode);
        byte[] added = AddToOverlay(overlay, Spyro2Overlay.Parse(level, release).UpdateReturn, plan);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), added.Length, level, entry);
        if (room < Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{level.Name} has no memory left for its fly-in (the chest, its gems and the code need about {(added.Length - overlay.Length + entry.Length - result.Entry.Length) / 1024 + 1:N0} KB): turn the fly-in off for {level.Name}, or take something out of it.");
        return result with { Entry = entry, Overlay = added };
    }

    /// <summary>The data entry with the stand-ins appended, and the fly-in's plan.</summary>
    internal static (byte[] Entry, Plan Plan) AddStandIns(Spyro2Level level, byte[] entry, byte[] release, string name, IReadOnlyCollection<int> spyro1Gems,
        IReadOnlyCollection<int>? withCode = null)
    {
        var subs = Spyro2LevelData.Subfile(entry, name);
        if (subs[3].Offset + subs[3].Size != entry.Length) throw new InvalidDataException($"{name}'s object file is not the last part of its level file.");
        byte[] sub3 = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var file = Spyro2LogicFile.Parse(sub3, name);
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        int count = file.ObjectCount;
        byte[] Record(int i) => sub3.AsSpan(objectsAt + 8 + i * Spyro2Object.RecordBytes, Spyro2Object.RecordBytes).ToArray();
        int ClassOf(byte[] r) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));

        var records = Enumerable.Range(0, count).Select(Record).ToList();

        // Classes in use: registered models and placed objects.
        var used = new HashSet<int>(records.Select(ClassOf));
        foreach (var r in Spyro2SourceLevel.From(level, entry, release).Registrations) if (r.Slot > 0) used.Add(r.Class);
        // The "chest": the level's own gem basket (else vase, else jar), drawn by a stand-in.
        int chest = ChestClasses.FirstOrDefault(used.Contains, -1);
        if (chest < 0) throw new InvalidDataException($"{name} has no gem basket, vase or jar for its fly-in's gems to go into.");
        var free = FreeClasses(used, withCode ?? []);
        List<(int Alias, int Source)> pairs = [];
        int PairFor(int source)
        {
            int k = pairs.FindIndex(p => p.Source == source);
            if (k >= 0) return k;
            if (free.Count == 0) throw new InvalidDataException($"{name} has no free kind of object left for its fly-in's chest and gems: bring fewer kinds of Spyro the Dragon's objects into it.");
            pairs.Add((free.Dequeue(), source));
            return pairs.Count - 1;
        }
        PairFor(chest);
        PairFor(GemClass);

        // The gems the level remembers (found ones are left out when it loads): Spyro 2's, Spyro the Dragon's, holders' gems.
        List<Entry> entries = [];
        for (int i = 0; i < Math.Min(count, 255) && entries.Count < MaxEntries; i++)
        {
            byte[] r = records[i];
            if (r[0x3B] != 125) continue;
            int cls = ClassOf(r), value = r[0x50];
            if (!GemValues.Contains(value)) continue;
            if (cls == GemClass || HolderClasses.Contains(cls)) entries.Add(new(i, GemValues.ToList().IndexOf(value), value, PairFor(GemClass)));
            // Spyro the Dragon's gems share one class whose model holds the five colours in Spyro 2's order (its gem code
            // picks one by value, as Spyro 2's does): the same part.
            else if (spyro1Gems.Contains(cls)) entries.Add(new(i, GemValues.ToList().IndexOf(value), value, PairFor(cls)));
        }

        // Stand-ins: copies of the level's first gem (a plain object of no code once its class is a stand-in's), hidden
        // far below the level (as the writer hides a removed object) until the program shows them, with the class the
        // game's object setup gives no model (the program gives each its alias class as it shows it).
        byte[] template = records.FirstOrDefault(r => ClassOf(r) == GemClass) ?? throw new InvalidDataException($"{name} has no gem to model the fly-in's on.");
        var header = file.Header;
        int sx = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0)), sy = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4)), sz = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
        int heading = header[0x0E];
        List<(byte[] Record, byte[]? Data, int Start, List<(int Word, int Target)> Inner)> standIns = [];
        for (int k = 0; k <= Slots; k++) standIns.Add((StandIn(template, sx, sy, sz, k == 0 ? heading + 128 : 0), new byte[16], 0, []));
        byte[] newSub3 = Spyro2ObjectImport.AppendObjects(sub3, standIns, name);
        byte[] result = new byte[subs[3].Offset + newSub3.Length];
        entry.AsSpan(0, subs[3].Offset).CopyTo(result);
        newSub3.CopyTo(result, subs[3].Offset);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8 * 3 + 4), newSub3.Length);

        double a = heading / 256.0 * 2 * Math.PI;
        int fx(int d) => (int)Math.Round(Math.Cos(a) * d);
        int fy(int d) => (int)Math.Round(Math.Sin(a) * d);
        string title = "Entering " + name + "...";
        var plan = new Plan(level.Index, count + standIns.Count, count, count + 1, pairs, entries, title,
            fx(FromAhead), fy(FromAhead), fx(ChestAhead) + fy(ChestSide), fy(ChestAhead) - fx(ChestSide), heading);
        return (result, plan);
    }

    /// <summary>One stand-in's record, made from the level's first gem: at the start (<paramref name="x"/>,
    /// <paramref name="y"/>, <paramref name="z"/>) turned to <paramref name="heading"/>, worth nothing, out of the rooms'
    /// lists, hidden far below the level, of <see cref="InertClass"/>.</summary>
    internal static byte[] StandIn(byte[] template, int x, int y, int z, int heading)
    {
        if (template.Length != Spyro2Object.RecordBytes) throw new ArgumentException("A stand-in is made from one object record.", nameof(template));
        byte[] r = (byte[])template.Clone();
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)InertClass);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), x);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), y);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), z);
        r[0x50] = 0; r[0x3C] = 0; r[0x3D] = 0; r[0x3E] = 0; r[0x3F] = 0; r[0x52] = 0xFF;
        r[0x46] = (byte)heading;
        Hide(r);
        return r;
    }

    /// <summary>Whether the game's object setup (0x8001D028) gives an object of class <paramref name="cls"/> a model and
    /// a place in the drawing grid: its class, read signed, below 768 and an entry in the model table (<paramref name="table"/>:
    /// the entry of a class, 0 for none). Stand-ins must never get one: see <see cref="InertClass"/>.</summary>
    public static bool SetupGivesModel(int cls, Func<int, uint> table) => (short)cls < 768 && table((short)cls) != 0;

    /// <summary>The classes a level leaves free for the stand-ins, the highest first: none of its objects or models uses
    /// them, and no code of the level's handles them (<paramref name="withCode"/>: its overlay's update and spawn switches'
    /// classes and those of code brought from other levels).</summary>
    internal static Queue<int> FreeClasses(IReadOnlyCollection<int> used, IReadOnlyCollection<int> withCode) =>
        new(Enumerable.Range(FirstFreeClass, LastFreeClass - FirstFreeClass + 1).Reverse().Where(c => !used.Contains(c) && !withCode.Contains(c)).OrderBy(c => Spyro2Spyro1Import.ShutClasses.Contains(c)));

    /// <summary>Puts a record out of sight and out of play: state "collected", far below the level, not remembered.</summary>
    private static void Hide(Span<byte> r)
    {
        r[0x48] = 0xFD;
        r[0x3B] = 127;
        BinaryPrimitives.WriteInt32LittleEndian(r[0x14..], BinaryPrimitives.ReadInt32LittleEndian(r[0x14..]) - 0x100000);
    }

    private const int RoutineWords = 8;

    /// <summary>The overlay with the program appended (whole sectors) and its update's return (<paramref name="updateReturn"/>:
    /// the release's jr ra, or the jump other edits made of it) sent through the program's routine first.</summary>
    public static byte[] AddToOverlay(byte[] overlay, uint updateReturn, Plan plan) => AddRoutine(overlay, updateReturn, at =>
    {
        var (words, labels) = Program(plan, at);
        return (words, labels["Show"]);
    });

    /// <summary>An overlay with a program appended (whole sectors) that runs once a frame, at the end of the level's update
    /// (<paramref name="updateReturn"/>): <paramref name="build"/> puts it together for an address and says where it is entered.
    /// A later program runs before the earlier ones.</summary>
    internal static byte[] AddRoutine(byte[] overlay, uint updateReturn, Func<uint, (uint[] Words, uint Entry)> build)
    {
        uint Word(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(a - Spyro2Overlay.Base)));
        uint ret = Word(updateReturn);
        bool jump = ret >> 26 == 2;
        if (ret != 0x03E00008 && !jump) throw new InvalidDataException("A level's program does not end its update as the editor expects.");
        int at = (overlay.Length + 3) & ~3;
        uint routine = Spyro2Overlay.Base + (uint)at, program = routine + 4 * RoutineWords;
        var (words, entered) = build(program);
        var asm = new NativeCaveAssembler();
        var c = asm.Code("FlyInRoutine");
        c.Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        c.Jal(entered).Nop();
        c.Lw("ra", 16, "sp").Addiu("sp", "sp", 24);
        if (jump) c.Word(ret); else c.Jr("ra");
        c.Nop();
        c.Address = routine;
        var code = c.Encode(new Dictionary<string, uint>());
        if (code.Length != RoutineWords) throw new InvalidOperationException($"A level program's routine is {code.Length} words.");
        byte[] result = new byte[(at + 4 * (code.Length + words.Length) + 2047) / 2048 * 2048];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < code.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * i), code[i]);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * (code.Length + i)), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan((int)(updateReturn - Spyro2Overlay.Base)), 0x08000000u | ((routine >> 2) & 0x03FFFFFF));
        return result;
    }

    public const uint Magic = 0x31594C46; // "FLY1"

    /// <summary>The fly-in a level's overlay carries (null: none).</summary>
    public static Plan? Read(byte[] overlay)
    {
        for (int at = 0; at + 4 <= overlay.Length; at += 4)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) != Magic) continue;
            int I(int k) => BinaryPrimitives.ReadInt32LittleEndian(overlay.AsSpan(at + k));
            int pairsAt = at + DataBytes, slots = I(OSlots), entriesN = I(OEntries), pairsN = I(OPairs);
            if (slots != Slots || entriesN is < 0 or > MaxEntries || pairsN is < 2 or > 32) continue;
            var pairs = Enumerable.Range(0, pairsN).Select(k => ((int)BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(pairsAt + 4 * k)),
                (int)BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(pairsAt + 4 * k + 2)))).ToList();
            int entriesAt = pairsAt + 4 * pairsN;
            var entries = Enumerable.Range(0, entriesN).Select(k => new Entry(overlay[entriesAt + 4 * k], overlay[entriesAt + 4 * k + 1],
                overlay[entriesAt + 4 * k + 2], overlay[entriesAt + 4 * k + 3])).ToList();
            int titleAt = entriesAt + 4 * entriesN;
            int end = Array.IndexOf(overlay, (byte)0, titleAt);
            string title = Encoding.ASCII.GetString(overlay, titleAt, Math.Max(0, end - titleAt));
            return new Plan(I(OLevel), I(OCount), I(OChestRec), I(OSlot0), pairs, entries, title, I(OFromX), I(OFromY), I(OChestDX), I(OChestDY), I(OHeading));
        }
        return null;
    }

    // The data block's words (offsets from its start).
    internal const int OMagic = 0, OCount = 4, OLevel = 8, OFromX = 12, OFromY = 16, OUp = 20, OChestDX = 24, OChestDY = 28, OChestDZ = 32,
        OChestRec = 36, OSlot0 = 40, OSlots = 44, OEntries = 48, OTitleX = 52, OTitleY = 56, OFoundX = 60, ONumX = 64, OBottomY = 68,
        OPairs = 72, OPhase = 76, OFrame = 80, OSx = 84, OSy = 88, OSz = 92, OHeading = 96, OPrev = 100, ONext = 104, OCounter = 108,
        OHold = 112, OWait = 116, OColour = 120, OGemDZ = 124, OSrcUp = 128, OArc = 132, ONum = 136, OFace = 144, OCamera = 148,
        OSlotTab = OCamera + CameraBytes;
    internal const int DataBytes = OSlotTab + 16 * Slots;

    /// <summary>The program and its data, put together to run at <paramref name="at"/>, and its labels.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(Plan plan, uint at)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("FlyIn");
        const string D = "s7";
        void Rec(string dest, string index, string objects)
        {
            // dest = objects + index x 0x58 (uses t9 too).
            c.Sll(dest, index, 6).Sll("t9", index, 4).Addu(dest, dest, "t9").Sll("t9", index, 3).Addu(dest, dest, "t9").Addu(dest, dest, objects);
        }

        // ---- Show: once a frame at the end of the level's update.
        c.Label("Show");
        c.Addiu("sp", "sp", -64).Sw("ra", 56, "sp").Sw("s0", 52, "sp").Sw("s1", 48, "sp").Sw("s2", 44, "sp").Sw("s3", 40, "sp")
            .Sw("s6", 36, "sp").Sw("s7", 32, "sp");
        c.La(D, "Data").Lw("t0", OPhase, D).Li("t1", Done).Beq("t0", "t1", "Out").Nop();
        c.LuiHi("t2", GameState).LoLoad(0x23, "t2", "t2", GameState).Nop();
        c.Bnez("t2", "NotPlaying").Nop();
        // Only this level's own object list (while a level loads the address may still name memory the new level fills).
        c.LuiHi("t3", Objects).LoLoad(0x23, "s6", "t3", Objects).Nop().Beqz("s6", "Out").Nop();
        c.Lw("t4", -4, "s6").Lw("t5", OCount, D).Nop().Bne("t4", "t5", "Out").Nop();
        c.Bnez("t0", "Running").Nop();
        // Start: where Spyro landed is the start; the stand-ins borrow their models; a held ✕ is not a skip.
        c.La("t6", Spyro).Lw("t7", 0, "t6").Lw("t8", 4, "t6").Lw("t9", 8, "t6").Nop();
        c.Sw("t7", OSx, D).Sw("t8", OSy, D).Sw("t9", OSz, D);
        c.Jal("SetAliases").Nop();
        // The camera as the level put it, kept while he flies in.
        c.La("t0", Camera).La("t1", "Data", OCamera).Li("t2", CameraBytes / 4);
        c.Label("KeepCamera");
        c.Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t2", "t2", -1).Sw("t3", 0, "t1").Bnez("t2", "KeepCamera").Addiu("t1", "t1", 4);
        c.Jal("CrossDown").Nop().Sw("v0", OPrev, D);
        c.Jal("FromCamera").Nop();
        c.Li("t0", Fly).Sw("t0", OPhase, D).Sw("zero", OFrame, D);
        c.Jal("ShowChest").Nop();
        c.Label("Running");
        c.Jal("CrossDown").Nop().Lw("t1", OPrev, D).Sw("v0", OPrev, D);
        c.Beqz("v0", "NoSkip").Nop().Bnez("t1", "NoSkip").Nop();
        c.Jal("Finish").Nop().B("Out").Nop();
        c.Label("NoSkip");
        c.Lw("t0", OFrame, D).Nop().Addiu("t0", "t0", 1).Sw("t0", OFrame, D);
        c.La("a0", "Title").Lw("a1", OTitleX, D).Lw("a2", OTitleY, D).Lw("a3", OColour, D).Jal("Text").Sw("zero", 16, "sp");
        c.Lw("t0", OPhase, D).Li("t1", Fly).Bne("t0", "t1", "Chest").Nop();
        // The flight: k frames left; x, y = S + ahead x k / FlyFrames, z = S + up x (k / FlyFrames)^2; facing the
        // camera, which is held where it was.
        c.Lw("t0", OFrame, D).Li("t1", FlyFrames).Subu("t2", "t1", "t0").Blez("t2", "Landed").Nop();
        c.La("t0", "Data", OCamera).La("t1", Camera).Li("t4", CameraBytes / 4);
        c.Label("HoldCamera");
        c.Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t4", "t4", -1).Sw("t3", 0, "t1").Bnez("t4", "HoldCamera").Addiu("t1", "t1", 4);
        c.Lw("t3", OFace, D).LuiHi("t4", SpyroYaw).LoLoad(0x28, "t3", "t4", SpyroYaw).Sll("t3", "t3", 4).LuiHi("t4", SpyroYaw12).LoLoad(0x2B, "t3", "t4", SpyroYaw12);
        c.Lw("t3", OFromX, D).Nop().Mult("t3", "t2").Mflo("t3").Sra("t3", "t3", FlyShift).Lw("t4", OSx, D).Nop().Addu("t3", "t3", "t4");
        c.Lw("t5", OFromY, D).Nop().Mult("t5", "t2").Mflo("t5").Sra("t5", "t5", FlyShift).Lw("t4", OSy, D).Nop().Addu("t5", "t5", "t4");
        c.Mult("t2", "t2").Mflo("t6").Lw("t7", OUp, D).Nop().Mult("t6", "t7").Mflo("t6").Sra("t6", "t6", 2 * FlyShift).Lw("t4", OSz, D).Nop().Addu("t6", "t6", "t4");
        c.La("t8", Spyro).Sw("t3", 0, "t8").Sw("t5", 4, "t8").Sw("t6", 8, "t8");
        c.B("Out").Nop();
        c.Label("Landed");
        c.La("t8", Spyro).Lw("t3", OSx, D).Lw("t5", OSy, D).Lw("t6", OSz, D).Sw("t3", 0, "t8").Sw("t5", 4, "t8").Sw("t6", 8, "t8");
        // Landed: he turns to the start's heading, his back to the camera (which stays behind him), the chest ahead.
        c.Lw("t3", OHeading, D).LuiHi("t4", SpyroYaw).LoLoad(0x28, "t3", "t4", SpyroYaw).Sll("t3", "t3", 4).LuiHi("t4", SpyroYaw12).LoLoad(0x2B, "t3", "t4", SpyroYaw12);
        c.Li("t0", Chest).Sw("t0", OPhase, D).Sw("zero", OFrame, D);
        c.B("Out").Nop();
        // The chest: "Treasure Found" and the count; a gem every LaunchEvery frames; the end once all are in.
        c.Label("Chest");
        c.La("a0", TreasureFoundText).Lw("a1", OFoundX, D).Lw("a2", OBottomY, D).Lw("a3", OColour, D).Jal("Text").Sw("zero", 16, "sp");
        c.La("a0", "Data", ONum).Jal("Number").Lw("a1", OCounter, D);
        c.La("a0", "Data", ONum).Lw("a1", ONumX, D).Lw("a2", OBottomY, D).Lw("a3", OColour, D).Jal("Text").Sw("zero", 16, "sp");
        c.Lw("t0", OWait, D).Nop().Blez("t0", "TryLaunch").Addiu("t0", "t0", -1);
        c.Sw("t0", OWait, D).B("Move").Nop();
        c.Label("TryLaunch");
        c.Jal("Launch").Nop();
        c.Label("Move");
        c.Jal("MoveGems").Nop();
        c.Lw("t0", ONext, D).Lw("t1", OEntries, D).Nop().Slt("t2", "t0", "t1").Bnez("t2", "Out").Nop();
        c.Bnez("v0", "Out").Nop();
        c.Lw("t0", OHold, D).Nop().Addiu("t0", "t0", 1).Sw("t0", OHold, D).Slti("t1", "t0", HoldFrames).Bnez("t1", "Out").Nop();
        c.Jal("Finish").Nop().B("Out").Nop();
        // Not playing (paused, talking, a death, loading): a fly-in under way ends at once.
        c.Label("NotPlaying");
        c.Beqz("t0", "Out").Nop();
        c.Jal("Finish").Nop();
        c.Label("Out");
        c.Lw("ra", 56, "sp").Lw("s0", 52, "sp").Lw("s1", 48, "sp").Lw("s2", 44, "sp").Lw("s3", 40, "sp").Lw("s6", 36, "sp").Lw("s7", 32, "sp");
        c.Jr("ra").Addiu("sp", "sp", 64);

        // ---- SetAliases: model table[alias] = model table[source] for each pair. Leaf.
        c.Label("SetAliases");
        c.Lw("t0", OPairs, D).La("t1", "Pairs").La("t2", ModelTable);
        c.Label("SetAliasesLoop");
        c.Blez("t0", "SetAliasesDone").Nop();
        c.Lhu("t3", 0, "t1").Lhu("t4", 2, "t1").Nop();
        c.Sll("t4", "t4", 2).Addu("t4", "t4", "t2").Lw("t5", 0, "t4").Sll("t3", "t3", 2).Addu("t3", "t3", "t2").Sw("t5", 0, "t3");
        c.Addiu("t1", "t1", 4).B("SetAliasesLoop").Addiu("t0", "t0", -1);
        c.Label("SetAliasesDone");
        c.Jr("ra").Nop();

        // ---- FromCamera: the way from the camera to Spyro (where the level's start put them) gives where he comes from
        // (beyond him, high up) and where the chest stands (beyond him): length ~ max + min / 2. A level whose camera starts
        // in front of Spyro (Glimmer's looks at his face) is seen the same way. He faces the camera while he flies (the
        // start's heading, turned round when the camera is behind him). Leaf.
        c.Label("FromCamera");
        c.LuiHi("t0", Camera + 0x2C).LoLoad(0x23, "t0", "t0", Camera + 0x2C).LuiHi("t1", Camera + 0x30).LoLoad(0x23, "t1", "t1", Camera + 0x30);
        c.Lw("t2", OSx, D).Lw("t3", OSy, D).Nop();
        c.Subu("t4", "t2", "t0").Subu("t5", "t3", "t1");                                   // t4, t5 = camera to Spyro
        c.Sra("t8", "t4", 31).Xor("t6", "t4", "t8").Subu("t6", "t6", "t8");               // |dx|
        c.Sra("t8", "t5", 31).Xor("t7", "t5", "t8").Subu("t7", "t7", "t8");               // |dy|
        c.Slt("t8", "t6", "t7").Beqz("t8", "FromCameraOrder").Move("t9", "t6");            // t9 = max, a0 = min
        c.Move("t9", "t7").B("FromCameraLength").Move("a0", "t6");
        c.Label("FromCameraOrder");
        c.Move("a0", "t7");
        c.Label("FromCameraLength");
        c.Sra("a0", "a0", 1).Addu("t9", "t9", "a0");                                        // t9 = length
        c.Slti("t8", "t9", 256).Bnez("t8", "FromCameraOut").Nop();                         // too near: the start's heading
        // The camera behind him (the way to him along the start's heading): he faces it turned round.
        c.Lw("a1", OFromX, D).Lw("a2", OFromY, D).Nop();
        c.Mult("t4", "a1").Mflo("a1").Lw("a3", OHeading, D).Nop().Mult("t5", "a2").Mflo("a2").Addu("a1", "a1", "a2");
        c.Blez("a1", "FromCameraFace").Nop().Addiu("a3", "a3", 128).Andi("a3", "a3", 0xFF);
        c.Label("FromCameraFace");
        c.Sw("a3", OFace, D);
        c.Li("a2", FromAhead).Mult("t4", "a2").Mflo("a1").Nop().Nop().Div("a1", "t9").Mflo("a1").Sw("a1", OFromX, D).Nop();
        c.Mult("t5", "a2").Mflo("a1").Nop().Nop().Div("a1", "t9").Mflo("a1").Sw("a1", OFromY, D);
        // The chest: a little beyond him and to the right as the camera sees it (out of his way, in view).
        c.Li("a2", ChestAhead).Li("a3", ChestSide).Mult("t4", "a2").Mflo("a1").Nop().Nop().Mult("t5", "a3").Mflo("a0").Addu("a1", "a1", "a0").Nop();
        c.Div("a1", "t9").Mflo("a1").Sw("a1", OChestDX, D).Nop();
        c.Mult("t5", "a2").Mflo("a1").Nop().Nop().Mult("t4", "a3").Mflo("a0").Subu("a1", "a1", "a0").Nop();
        c.Div("a1", "t9").Mflo("a1").Sw("a1", OChestDY, D);
        c.Label("FromCameraOut");
        c.Jr("ra").Nop();

        // ---- CrossDown -> v0 1 while ✕ is held (the game's pad bytes are active low). Leaf.
        c.Label("CrossDown");
        c.LuiHi("t0", Pad + 1).LoLoad(0x24, "t0", "t0", Pad + 1).Nop().Srl("t0", "t0", 6).Andi("t0", "t0", 1);
        c.Jr("ra").Xori("v0", "t0", 1);

        // ---- ShowChest: in front of the landing spot, facing it, with its alias class (the first pair's). Leaf.
        c.Label("ShowChest");
        c.Lw("a0", OChestRec, D).Nop();
        Rec("v0", "a0", "s6");
        c.La("t0", "Pairs").Lhu("t0", 0, "t0").Nop().Sh("t0", 0x36, "v0");
        c.Lw("t0", OSx, D).Lw("t1", OChestDX, D).Nop().Addu("t0", "t0", "t1").Sw("t0", 0x0C, "v0");
        c.Lw("t0", OSy, D).Lw("t1", OChestDY, D).Nop().Addu("t0", "t0", "t1").Sw("t0", 0x10, "v0");
        c.Lw("t0", OSz, D).Lw("t1", OChestDZ, D).Nop().Addu("t0", "t0", "t1").Sw("t0", 0x14, "v0");
        c.Li("t0", 0xFF).Sb("t0", 0x52, "v0");
        c.Jr("ra").Sb("zero", 0x48, "v0");

        // ---- Finish: Spyro on the start if still flying; the chest and gems hidden, back in the inert class; done. Leaf.
        c.Label("Finish");
        c.Lw("t0", OPhase, D).Li("t1", Fly).Bne("t0", "t1", "FinishHide").Nop();
        c.La("t8", Spyro).Lw("t3", OSx, D).Lw("t5", OSy, D).Lw("t6", OSz, D).Sw("t3", 0, "t8").Sw("t5", 4, "t8").Sw("t6", 8, "t8");
        c.Label("FinishHide");
        c.Li("t0", Done).Sw("t0", OPhase, D);
        c.LuiHi("t3", Objects).LoLoad(0x23, "t3", "t3", Objects).Nop().Beqz("t3", "FinishOut").Nop();
        c.Lw("t4", -4, "t3").Lw("t5", OCount, D).Nop().Bne("t4", "t5", "FinishOut").Nop();
        c.Lw("t0", OChestRec, D).Lw("t1", OSlots, D).Li("t8", 0xFD).Addiu("t1", "t1", 1).Li("t6", InertClass);
        c.Label("FinishLoop");
        c.Blez("t1", "FinishOut").Nop();
        Rec("t2", "t0", "t3");
        c.Sb("t8", 0x48, "t2").Sh("t6", 0x36, "t2").Addiu("t0", "t0", 1).B("FinishLoop").Addiu("t1", "t1", -1);
        c.Label("FinishOut");
        c.Jr("ra").Nop();

        // ---- Launch: the next found gem into a free slot (its stand-in takes the gem's look). Leaf.
        c.Label("Launch");
        c.Lw("t0", OSlots, D).La("t1", "Data", OSlotTab).Move("t2", "zero");
        c.Label("LaunchFree");
        c.Slt("t3", "t2", "t0").Beqz("t3", "LaunchOut").Nop();
        c.Lw("t4", 8, "t1").Nop().Beqz("t4", "LaunchHave").Nop();
        c.Addiu("t1", "t1", 16).B("LaunchFree").Addiu("t2", "t2", 1);
        c.Label("LaunchHave");
        c.Lw("t5", ONext, D).Lw("t6", OEntries, D).La("t7", "Entries");
        c.Label("LaunchScan");
        c.Slt("t3", "t5", "t6").Beqz("t3", "LaunchEnd").Nop();
        c.Sll("t8", "t5", 2).Addu("t8", "t8", "t7").Lbu("a0", 0, "t8").Lw("t9", OLevel, D).Nop();
        c.Sll("t9", "t9", 5).La("a1", Bits).Addu("a1", "a1", "t9").Srl("a2", "a0", 5).Sll("a2", "a2", 2).Addu("a1", "a1", "a2");
        c.Lw("a1", 0, "a1").Andi("a2", "a0", 31).Srlv("a1", "a1", "a2").Andi("a1", "a1", 1);
        c.Beqz("a1", "LaunchScan").Addiu("t5", "t5", 1);
        c.Sw("t5", ONext, D).Addiu("t9", "t5", -1).Sw("t9", 4, "t1").Sw("zero", 0, "t1").Li("t3", 1).Sw("t3", 8, "t1");
        c.Lw("a3", OSlot0, D).Nop().Addu("a3", "a3", "t2");
        Rec("v0", "a3", "s6");
        c.Lbu("t3", 3, "t8").La("t4", "Pairs").Sll("t3", "t3", 2).Addu("t4", "t4", "t3").Lhu("t4", 0, "t4").Nop().Sh("t4", 0x36, "v0");
        c.Lbu("t3", 1, "t8").Nop().Sb("t3", 0x3C, "v0").Sb("zero", 0x3D, "v0").Sb("zero", 0x3E, "v0").Sb("zero", 0x3F, "v0");
        c.Li("t3", 0xFF).Sb("t3", 0x52, "v0");
        c.Sb("zero", 0x48, "v0").Li("t3", LaunchEvery).B("LaunchOut").Sw("t3", OWait, D);
        c.Label("LaunchEnd");
        c.Sw("t5", ONext, D);
        c.Label("LaunchOut");
        c.Jr("ra").Nop();

        // ---- MoveGems -> v0 gems in the air: each from above Spyro to the chest in GemFrames frames, on an arc; one in
        // the chest adds its value, goes out of sight and makes the gem's sound.
        c.Label("MoveGems");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp");
        c.Move("s3", "zero").La("s0", "Data", OSlotTab).Move("s1", "zero");
        c.Label("MoveLoop");
        c.Lw("t0", OSlots, D).Nop().Slt("t1", "s1", "t0").Beqz("t1", "MoveOut").Nop();
        c.Lw("t2", 8, "s0").Nop().Beqz("t2", "MoveNext").Nop();
        c.Lw("a3", OSlot0, D).Nop().Addu("a3", "a3", "s1");
        Rec("s2", "a3", "s6");
        c.Lw("t3", 0, "s0").Nop().Addiu("t3", "t3", 1).Sw("t3", 0, "s0");
        c.Lw("t4", OChestDX, D).Nop().Mult("t4", "t3").Mflo("t4").Sra("t4", "t4", GemShift).Lw("t5", OSx, D).Nop().Addu("t4", "t4", "t5").Sw("t4", 0x0C, "s2");
        c.Lw("t4", OChestDY, D).Nop().Mult("t4", "t3").Mflo("t4").Sra("t4", "t4", GemShift).Lw("t5", OSy, D).Nop().Addu("t4", "t4", "t5").Sw("t4", 0x10, "s2");
        c.Lw("t4", OGemDZ, D).Nop().Mult("t4", "t3").Mflo("t4").Sra("t4", "t4", GemShift).Lw("t5", OSz, D).Lw("t6", OSrcUp, D).Addu("t4", "t4", "t5").Addu("t4", "t4", "t6");
        c.Li("t7", GemFrames).Subu("t7", "t7", "t3").Mult("t7", "t3").Mflo("t7").Lw("t8", OArc, D).Nop().Mult("t7", "t8").Mflo("t7")
            .Sra("t7", "t7", 2 * GemShift - 2).Addu("t4", "t4", "t7").Sw("t4", 0x14, "s2");
        c.Lbu("t9", 0x46, "s2").Nop().Addiu("t9", "t9", 12).Sb("t9", 0x46, "s2");
        c.Addiu("s3", "s3", 1).Slti("t4", "t3", GemFrames).Bnez("t4", "MoveNext").Nop();
        c.Lw("t5", 4, "s0").La("t6", "Entries").Sll("t5", "t5", 2).Addu("t6", "t6", "t5").Lbu("t7", 2, "t6").Lw("t8", OCounter, D).Nop()
            .Addu("t8", "t8", "t7").Sw("t8", OCounter, D);
        c.Li("t9", 0xFD).Sb("t9", 0x48, "s2").Sw("zero", 8, "s0");
        c.LuiHi("t0", ModelTable + 4).LoLoad(0x23, "t0", "t0", ModelTable + 4).Nop().Beqz("t0", "MoveNext").Nop();
        c.Lbu("a0", 4, "t0").Li("t1", 0xFF).Beq("a0", "t1", "MoveNext").Move("a1", "s2");
        c.Jal(PlaySound).Move("a2", "zero");
        c.Label("MoveNext");
        c.Addiu("s0", "s0", 16).B("MoveLoop").Addiu("s1", "s1", 1);
        c.Label("MoveOut");
        c.Move("v0", "s3").Lw("ra", 32, "sp").Lw("s0", 28, "sp").Lw("s1", 24, "sp").Lw("s2", 20, "sp").Lw("s3", 16, "sp");
        c.Jr("ra").Addiu("sp", "sp", 40);

        // ---- Number: a0 buffer (8 bytes), a1 value -> its digits. Leaf.
        c.Label("Number");
        c.Addiu("t0", "a0", 7).Sb("zero", 0, "t0").Li("t1", 10);
        c.Label("NumberLoop");
        c.Divu("a1", "t1").Mflo("a1").Mfhi("t2").Addiu("t2", "t2", 48).Addiu("t0", "t0", -1).Sb("t2", 0, "t0").Bnez("a1", "NumberLoop").Nop();
        c.Label("NumberCopy");
        c.Lbu("t2", 0, "t0").Addiu("t0", "t0", 1).Sb("t2", 0, "a0").Bnez("t2", "NumberCopy").Addiu("a0", "a0", 1);
        c.Jr("ra").Nop();

        int areaBytes = TextAreaBytes(plan.Title);
        EmitText(c, areaBytes, Math.Max(Letters(plan.Title), FoundLetters));

        // ---- Data.
        int titleWidth = CharWidth * plan.Title.Length, foundWidth = CharWidth * 14;
        c.Label("Data");
        int[] data = new int[DataBytes / 4];
        void Set(int offset, int value) => data[offset / 4] = value;
        Set(OMagic, unchecked((int)Magic)); Set(OCount, plan.ObjectCount); Set(OLevel, plan.Level); Set(OFromX, plan.FromX); Set(OFromY, plan.FromY);
        Set(OUp, UpDistance); Set(OChestDX, plan.ChestX); Set(OChestDY, plan.ChestY); Set(OChestDZ, -ChestBelow); Set(OChestRec, plan.ChestRecord);
        Set(OSlot0, plan.FirstSlot); Set(OSlots, Slots); Set(OEntries, plan.Entries.Count); Set(OTitleX, Math.Max(8, 256 - titleWidth / 2));
        Set(OTitleY, TitleY); Set(OFoundX, Math.Max(8, 256 - (foundWidth + 4 * CharWidth) / 2)); Set(ONumX, 256 + foundWidth / 2 - CharWidth);
        Set(OBottomY, BottomY); Set(OPairs, plan.Pairs.Count); Set(OColour, TextColour); Set(OGemDZ, -ChestBelow + GemInto - GemFrom); Set(OSrcUp, GemFrom);
        Set(OArc, GemArc); Set(OHeading, plan.Heading); Set(OFace, (plan.Heading + 128) & 0xFF);
        foreach (int w in data) c.Word(unchecked((uint)w));
        c.Label("Pairs");
        foreach (var (alias, source) in plan.Pairs) c.Word((uint)(alias & 0xFFFF) | ((uint)(source & 0xFFFF) << 16));
        c.Label("Entries");
        foreach (var e in plan.Entries) c.Word((uint)e.Object | ((uint)e.Part << 8) | ((uint)e.Value << 16) | ((uint)e.Pair << 24));
        c.Label("Title");
        c.Bytes(Encoding.ASCII.GetBytes(plan.Title + "\0"));
        EmitTextAreas(c, areaBytes);

        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (label, index) in c.Labels) labels[label] = at + 4 * (uint)index;
        return (c.Encode(labels), labels);
    }

    /// <summary>A program's routine "Text": <paramref name="longest"/> letters at most in one text, and
    /// <paramref name="areaBytes"/> bytes of letters a frame (<see cref="EmitTextAreas"/>).</summary>
    internal static void EmitText(NativeCaveAssembler.Block c, int areaBytes, int longest)
    {
        // ---- Text: the game's DrawText (a0-a3, no fifth argument) with its letters in the program's own area for the
        // frame buffer the game's pointer is in (PrimitivePointer): the area's fill restarts when that frame comes round
        // again (the GPU has drawn it by then: the game waits for it before building into its buffer again). Keeps s0.
        c.Label("Text");
        c.Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("s0", 24, "sp").Sw("zero", 16, "sp");
        c.LuiHi("t0", PrimitivePointer).LoLoad(0x23, "s0", "t0", PrimitivePointer);           // s0 = the game's pointer
        c.LuiHi("t0", PrimitiveEnd).LoLoad(0x23, "t1", "t0", PrimitiveEnd);                   // t1 = its buffer's end
        c.La("t2", "TextState").Lw("t3", 0, "t2").Nop();                                      // t3 = the first buffer's end
        c.Bnez("t3", "TextKnown").Nop();
        c.Sw("t1", 0, "t2").Move("t3", "t1");
        c.Label("TextKnown");
        c.La("t4", "TextArea0").Beq("t1", "t3", "TextArea").Addiu("t5", "t2", 8);             // t5 = this area's fill word
        c.La("t4", "TextArea1").Addiu("t5", "t2", 12);
        c.Label("TextArea");
        c.Lw("t6", 4, "t2").Nop();                                                             // the buffer last written for
        c.Beq("t6", "t1", "TextFill").Nop();
        c.Sw("t1", 4, "t2").Sw("t4", 0, "t5");                                                 // a new frame: its area from the start
        c.Label("TextFill");
        c.Lw("t7", 0, "t5").Nop();
        c.Addiu("t8", "t4", areaBytes - LetterBytes * longest).Slt("t9", "t8", "t7").Bnez("t9", "TextOut").Nop();   // no room: nothing drawn
        c.LuiHi("t0", PrimitivePointer).LoLoad(0x2B, "t7", "t0", PrimitivePointer);
        c.Sw("t5", 20, "sp");
        c.Jal(DrawText).Nop();
        c.Lw("t5", 20, "sp").LuiHi("t0", PrimitivePointer).LoLoad(0x23, "t7", "t0", PrimitivePointer).Nop();
        c.Sw("t7", 0, "t5");
        c.LuiHi("t0", PrimitivePointer).LoLoad(0x2B, "s0", "t0", PrimitivePointer);           // the game's pointer back
        c.Label("TextOut");
        c.Lw("ra", 28, "sp").Lw("s0", 24, "sp").Jr("ra").Addiu("sp", "sp", 32);
    }

    internal static void EmitTextAreas(NativeCaveAssembler.Block c, int areaBytes)
    {
        // The letters' state (the first buffer's end, the buffer last written for, each area's fill) and the two areas.
        c.Label("TextState");
        c.Word(0).Word(1).Word(0).Word(0);   // (the buffer last written for: none yet, 1 being no buffer's end)
        foreach (string area in new[] { "TextArea0", "TextArea1" })
        {
            c.Label(area);
            for (int k = 0; k < (areaBytes + AfterLetters) / 4; k++) c.Word(0);
        }
    }

    /// <summary>The level's name as the fly-in can write it (the game's font: letters, digits, spaces and a few marks).</summary>
    public static string TitleFor(string name) => "Entering " + name + "...";
}

/// <summary>Assembler shorthands the fly-in's program uses.</summary>
internal static class Spyro2FlyInAsm
{
    private static uint R(string rs, string rt, string rd, int sh, int fn) =>
        ((uint)NativeCaveAssembler.Reg[rs] << 21) | ((uint)NativeCaveAssembler.Reg[rt] << 16) | ((uint)NativeCaveAssembler.Reg[rd] << 11) | ((uint)sh << 6) | (uint)fn;
    public static NativeCaveAssembler.Block Slt(this NativeCaveAssembler.Block b, string rd, string rs, string rt) => b.Word(R(rs, rt, rd, 0, 0x2A));
    public static NativeCaveAssembler.Block Srl(this NativeCaveAssembler.Block b, string rd, string rt, int sh) => b.Word(R("zero", rt, rd, sh, 0x02));
    public static NativeCaveAssembler.Block Blez(this NativeCaveAssembler.Block b, string rs, string label)
    {
        b.Items.Add(new NativeCaveAssembler.Item((6u << 26) | ((uint)NativeCaveAssembler.Reg[rs] << 21), NativeCaveAssembler.Fix.Branch, label));
        return b;
    }
    public static NativeCaveAssembler.Block Div(this NativeCaveAssembler.Block b, string rs, string rt) => b.Word(R(rs, rt, "zero", 0, 0x1A));
    public static NativeCaveAssembler.Block Xor(this NativeCaveAssembler.Block b, string rd, string rs, string rt) => b.Word(R(rs, rt, rd, 0, 0x26));
    public static NativeCaveAssembler.Block Divu(this NativeCaveAssembler.Block b, string rs, string rt) => b.Word(R(rs, rt, "zero", 0, 0x1B));
    public static NativeCaveAssembler.Block Xori(this NativeCaveAssembler.Block b, string rt, string rs, int imm) =>
        b.Word((0x0Eu << 26) | ((uint)NativeCaveAssembler.Reg[rs] << 21) | ((uint)NativeCaveAssembler.Reg[rt] << 16) | ((uint)imm & 0xFFFF));
}
