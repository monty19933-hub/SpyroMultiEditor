using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A fly-in for a Year of the Dragon level, like Spyro the Dragon's and the Spyro 2 tab's (<see cref="Spyro2FlyIn"/>;
/// the owner's wish, 2026-11-22): when the level starts playing, Spyro glides down out of the sky beyond the start (as the
/// camera the level starts with sees it) onto the start while the camera stays where the level put it; "Entering &lt;the
/// level's name&gt;..." is written at the top in Year of the Dragon's own lettering (its centred text routine 0x80020300, the
/// one its loading screen writes "Entering" and "Treasure Found" with); a Year of the Dragon basket (the level's own, else
/// its vase or bottle) stands beside the landing spot and every gem already found in the level flies into it, each with its
/// own game's model (Year of the Dragon's gems by colour, Spyro the Dragon's and Spyro 2's brought in as their own), while
/// "Treasure Found" counts them up. Pausing ends it at once (Spyro put on the start).
/// <para>Measured (USA Rev 1, 2026-11-30, Sunny Villa): the level's per-frame function is the overlay header's word +0x18
/// (0x800743C8; the main loop calls it with the frame count); the main area's records lie at the object file's address
/// (0x800723A8) + its object block's offset + 8; the camera's block is 0x8006E0D4-0x8006E1D3 (position at +0x2C, mirrored
/// further on); 0x8006E424 is 4 while the pause menu is up, 0 in play; the load phase 0x8006C5F8 is -1 once loaded.
/// Collected bits: 0x80071B90 + 32 x level (a main area's record index).</para>
/// <para>How: the stand-ins (the basket and six gem slots) are props the writer adds to the main area (copies of its first
/// gem made scenery of classes no level uses), put far below the level and put away in a class nothing knows until they are
/// shown (<see cref="YearOfTheDragonForeign.InertClass"/>); the program (whole sectors after the overlay's
/// end word) runs after the level's per-frame function, copies the model table's entries for the stand-ins' classes when
/// the fly-in starts, and moves them into view.</para></summary>
public static class YearOfTheDragonFlyIn
{
    public const uint Spyro = 0x80070408, SpyroYawByte = 0x80070416, SpyroYaw12 = 0x8007046C, SpyroYaw12b = 0x800704AC;
    public const uint Camera = 0x8006E0D4, LoadPhase = 0x8006C5F8, Paused = 0x8006E424, LevelWord = 0x8006C66C, SubAreaWord = 0x8006C6A8, LogicFile = 0x800723A8;
    public const uint Bits = 0x80071B90, ModelTable = 0x8006EF0C, PlaySound = 0x8003BB74, DrawCentred = 0x80020300, TreasureFoundText = 0x80011080;
    public const uint FrameHook = 0x800743C8;
    public const int FrameHookOffset = 0x18, CameraBytes = 0x100, Sector = 2048;
    public const int GemClass = 1;
    public static readonly IReadOnlyList<int> ChestClasses = [0xC8, 0xC9, 0xD1];
    public static readonly IReadOnlyList<int> GemValues = Spyro2FlyIn.GemValues;
    public const int FlyFrames = 64, FlyShift = 6, GemFrames = 16, GemShift = 4, LaunchEvery = 4, HoldFrames = 45, Slots = 6;
    public const int FromAhead = 5000, UpDistance = 3500, ChestAhead = 600, ChestSide = 900, ChestBelow = 350, GemFrom = 900, GemInto = 250, GemArc = 800;
    public const int TitleY = 24, BottomY = 198, TextColour = 2;
    public const int MaxEntries = 255;
    /// <summary>The most letters of the game's own "Treasure Found" and of the count.</summary>
    private const int FoundLetters = 16, CountLetters = 5;
    internal const int Fly = 1, Chest = 2, Done = 3;
    public const uint Magic = 0x33594C46; // "FLY3"

    /// <summary>Whether a level can have a fly-in: an ordinary level Spyro plays (not a homeworld, a friend's or Sparx's level,
    /// a speedway, a boss or the Super Bonus Round).</summary>
    public static bool Offered(YearOfTheDragonLevel level) => YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Level;

    public static string? Refusal(YearOfTheDragonLevel level) => Offered(level) ? null
        : $"{level.Name} has no fly-in: only Year of the Dragon's ordinary levels get one (not the homeworlds, the friends' and Sparx's levels, the speedways or the bosses).";

    /// <summary>Whether the level's main area edits ask for the fly-in.</summary>
    public static bool Wanted(YotdAreaEdits? main) => main?.FlyIn == true;

    /// <summary>One gem the fly-in can show (as <see cref="Spyro2FlyIn.Entry"/>).</summary>
    public sealed record Entry(int Object, int Part, int Value, int Pair);

    /// <summary>What a level's fly-in was given (read back by <see cref="Read"/>).</summary>
    public sealed record Plan(int Level, int RecordsOffset, int ChestRecord, int FirstSlot, IReadOnlyList<(int Alias, int Source)> Pairs,
        IReadOnlyList<Entry> Entries, string Title, int FromX, int FromY, int ChestX, int ChestY, int Heading)
    {
        public int ForeignEntries => Entries.Count(e => Pairs[e.Pair].Source != GemClass);
    }

    /// <summary>The main area's edits with the stand-ins added (a copy: the given edits are not changed): the basket and the
    /// gem slots, props of free classes (<paramref name="aliases"/>: the basket's first), standing at the start's x and y.</summary>
    public static YotdAreaEdits WithStandIns(YotdAreaEdits main, YearOfTheDragonAreaData data, IReadOnlyList<int> aliases)
    {
        int gem = data.Objects.FirstOrDefault(o => o.Class == GemClass)?.Index ?? throw new InvalidDataException($"{data.Area.Name} has no gem to model the fly-in's on.");
        var start = main.Start?.Position ?? data.Start;
        var copy = new YotdAreaEdits
        {
            Level = main.Level, Area = main.Area, AreaName = main.AreaName, Objects = main.Objects, Start = main.Start, Foreign = main.Foreign,
            NewGround = main.NewGround, FlyIn = main.FlyIn, Added = [.. main.Added],
        };
        int id = copy.Added.Count == 0 ? 1 : copy.Added.Max(a => a.Id) + 1;
        for (int k = 0; k <= Slots; k++)
            copy.Added.Add(new YotdAddedObject
            {
                Id = id++, Source = gem, Position = start with { Z = 0 }, Heading = 0,
                Patch = new YotdRecordPatch(k == 0 ? aliases[0] : aliases[1], Prop: true) { Name = "The fly-in's " + (k == 0 ? "basket" : "gem") },
            });
        return copy;
    }

    /// <summary>The classes the stand-ins take (the basket's, the gems'): free classes the level and the objects of other
    /// games written into it do not use, from the top.</summary>
    public static List<int> FreeAliases(IEnumerable<int> used, int count)
    {
        var taken = used.ToHashSet();
        var free = YearOfTheDragonForeign.FreeClasses.Where(c => !taken.Contains(c)).ToList();
        if (free.Count < count) throw new InvalidDataException("The level has no free kind of object left for its fly-in's basket and gems: bring fewer kinds of other games' objects into it.");
        return free.Take(count).ToList();
    }

    /// <summary>The written level's main logic file: its stand-ins found by their classes, sent far below the level and put away in a class
    /// nothing knows (<see cref="YearOfTheDragonForeign.InertClass"/>; the program gives them theirs), and the fly-in's plan (the gems the level remembers: its own, its baskets', other games' gems).</summary>
    internal static (byte[] Entry, Plan Plan) Finish(YearOfTheDragonLevel level, byte[] entry, string name, int basketAlias, int gemAlias, int chestSource,
        IReadOnlyDictionary<int, int> foreignGems)
    {
        var area = new YearOfTheDragonArea(level, 0);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        int logicAt = subs[area.LogicSubfile].Offset;
        var file = YearOfTheDragonLogicFile.Parse(entry.AsSpan(logicAt, subs[area.LogicSubfile].Size).ToArray(), level.Name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        int count = file.ObjectCount, recordsOffset = objectsAt + 8;
        byte[] result = (byte[])entry.Clone();
        int RecordAt(int i) => logicAt + recordsOffset + i * YotdAreaObject.RecordBytes;
        int ClassOf(int i) => BinaryPrimitives.ReadUInt16LittleEndian(result.AsSpan(RecordAt(i) + 0x36));
        int chest = Enumerable.Range(0, count).FirstOrDefault(i => ClassOf(i) == basketAlias, -1);
        if (chest < 0 || chest + Slots >= count || Enumerable.Range(1, Slots).Any(k => ClassOf(chest + k) != gemAlias))
            throw new InvalidDataException($"{name}'s fly-in basket and gems were not written where the editor expects.");
        for (int k = 0; k <= Slots; k++)
        {
            var r = result.AsSpan(RecordAt(chest + k));
            BinaryPrimitives.WriteInt32LittleEndian(r[0x14..], -0x100000);
            BinaryPrimitives.WriteUInt16LittleEndian(r[0x36..], YearOfTheDragonForeign.InertClass); r[0x48] = YearOfTheDragonLevelWriter.RemovedState;
            r[0x52] = 0xFF; r[0x3C] = 0; r[0x3D] = 0; r[0x3E] = 0; r[0x3F] = 0;
        }
        List<(int Alias, int Source)> pairs = [(basketAlias, chestSource), (gemAlias, GemClass)];
        int PairFor(int source)
        {
            int k = pairs.FindIndex(p => p.Source == source && p.Alias != basketAlias);
            if (k >= 0) return k;
            pairs.Add((source, source));   // another game's gem: its own class shows its own model
            return pairs.Count - 1;
        }
        List<Entry> entries = [];
        for (int i = 0; i < Math.Min(count, YearOfTheDragonLevelWriter.MaxRememberedIndex + 1) && entries.Count < MaxEntries; i++)
        {
            var r = result.AsSpan(RecordAt(i));
            if (r[0x3B] != 125) continue;
            int cls = ClassOf(i), value = r[0x50];
            int part = GemValues.ToList().IndexOf(value);
            if (part < 0) continue;
            if (cls == GemClass || ChestClasses.Contains(cls)) entries.Add(new(i, part, value, PairFor(GemClass)));
            else if (foreignGems.ContainsKey(cls)) entries.Add(new(i, 0, value, PairFor(cls)));
        }
        var header = file.Header;
        int heading = header[0x0E];
        double a = heading / 256.0 * 2 * Math.PI;
        int fx(int d) => (int)Math.Round(Math.Cos(a) * d);
        int fy(int d) => (int)Math.Round(Math.Sin(a) * d);
        var plan = new Plan(level.Index, recordsOffset, chest, chest + 1, pairs, entries, TitleFor(name),
            fx(FromAhead), fy(FromAhead), fx(ChestAhead) + fy(ChestSide), fy(ChestAhead) - fx(ChestSide), heading);
        return (result, plan);
    }

    /// <summary>The words written at the top ("Entering Sunny Villa...").</summary>
    public static string TitleFor(string name) => "Entering " + name + "...";

    /// <summary>The level's code with the program in whole sectors after its end and the header's per-frame word sent through
    /// it (the program calls the level's own function first). Unchanged when it carries the program already.</summary>
    public static byte[] AddToOverlay(byte[] overlay, string name, Plan plan)
    {
        if (Find(overlay) >= 0) return overlay;
        if (overlay.Length % Sector != 0 || overlay.Length < 0x40) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        uint own = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(FrameHookOffset));
        uint at = YearOfTheDragonForeignWriter.OverlayBase + (uint)overlay.Length;
        var (words, labels) = Program(plan, at, own);
        byte[] result = new byte[overlay.Length + (4 * words.Length + Sector - 1) / Sector * Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(FrameHookOffset), labels["Frame"]);
        return result;
    }

    /// <summary>Where the program's data starts in a level's code (its magic word; -1: none).</summary>
    public static int Find(ReadOnlySpan<byte> overlay)
    {
        for (int at = 0; at + 4 <= overlay.Length; at += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay[at..]) == Magic) return at;
        return -1;
    }

    // The data block's words (offsets from its start).
    internal const int OMagic = 0, ORecords = 4, OLevel = 8, OFromX = 12, OFromY = 16, OUp = 20, OChestDX = 24, OChestDY = 28, OChestDZ = 32,
        OChestRec = 36, OSlot0 = 40, OSlots = 44, OEntries = 48, OFoundX = 52, ONumX = 56, OTitleY = 60, OBottomY = 64, OPairs = 68, OPhase = 72,
        OFrame = 76, OSx = 80, OSy = 84, OSz = 88, OHeading = 92, OCounter = 96, OHold = 100, OWait = 104, OColour = 108, OGemDZ = 112, OSrcUp = 116,
        OArc = 120, OObjects = 124, OFace = 128, ONext = 132, OOwn = 136, ONum = 140, OCamera = 148, OSlotTab = OCamera + CameraBytes;
    internal const int DataBytes = OSlotTab + 16 * Slots;

    /// <summary>The fly-in a level's code carries (null: none).</summary>
    public static Plan? Read(byte[] overlay)
    {
        int at = Find(overlay);
        if (at < 0) return null;
        int I(int k) => BinaryPrimitives.ReadInt32LittleEndian(overlay.AsSpan(at + k));
        int pairsAt = at + DataBytes, pairsN = I(OPairs), entriesN = I(OEntries);
        var pairs = Enumerable.Range(0, pairsN).Select(k => ((int)BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(pairsAt + 4 * k)),
            (int)BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(pairsAt + 4 * k + 2)))).ToList();
        int entriesAt = pairsAt + 4 * pairsN;
        var entries = Enumerable.Range(0, entriesN).Select(k => new Entry(overlay[entriesAt + 4 * k], overlay[entriesAt + 4 * k + 1], overlay[entriesAt + 4 * k + 2], overlay[entriesAt + 4 * k + 3])).ToList();
        int titleAt = entriesAt + 4 * entriesN, end = Array.IndexOf(overlay, (byte)0, titleAt);
        return new Plan(I(OLevel), I(ORecords), I(OChestRec), I(OSlot0), pairs, entries, Encoding.ASCII.GetString(overlay, titleAt, Math.Max(0, end - titleAt)),
            I(OFromX), I(OFromY), I(OChestDX), I(OChestDY), I(OHeading));
    }

    /// <summary>The program and its data, to run at <paramref name="at"/> (its data first), and its labels.
    /// <paramref name="own"/>: the level's own per-frame function (0: none).</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(Plan plan, uint at, uint own)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("YotdFlyIn");
        const string D = "s7";
        void Rec(string dest, string index)
        {
            // dest = records + index x 0x58 (uses t9 too).
            c.Sll(dest, index, 6).Sll("t9", index, 4).Addu(dest, dest, "t9").Sll("t9", index, 3).Addu(dest, dest, "t9").Addu(dest, dest, "s6");
        }
        // ---- Data first (Find looks for the magic word).
        c.Label("Data");
        int[] data = new int[DataBytes / 4];
        void Set(int offset, int value) => data[offset / 4] = value;
        Set(OMagic, unchecked((int)Magic)); Set(ORecords, plan.RecordsOffset); Set(OLevel, plan.Level); Set(OFromX, plan.FromX); Set(OFromY, plan.FromY);
        Set(OUp, UpDistance); Set(OChestDX, plan.ChestX); Set(OChestDY, plan.ChestY); Set(OChestDZ, -ChestBelow); Set(OChestRec, plan.ChestRecord);
        Set(OSlot0, plan.FirstSlot); Set(OSlots, Slots); Set(OEntries, plan.Entries.Count); Set(OFoundX, 256 - 40); Set(ONumX, 256 + 90);
        Set(OTitleY, TitleY); Set(OBottomY, BottomY); Set(OPairs, plan.Pairs.Count); Set(OColour, TextColour); Set(OGemDZ, -ChestBelow + GemInto - GemFrom);
        Set(OSrcUp, GemFrom); Set(OArc, GemArc); Set(OHeading, plan.Heading); Set(OFace, (plan.Heading + 128) & 0xFF); Set(OOwn, unchecked((int)own));
        foreach (int w in data) c.Word(unchecked((uint)w));
        c.Label("Pairs");
        foreach (var (alias, source) in plan.Pairs) c.Word((uint)(alias & 0xFFFF) | ((uint)(source & 0xFFFF) << 16));
        c.Label("Entries");
        foreach (var e in plan.Entries) c.Word((uint)e.Object | ((uint)e.Part << 8) | ((uint)e.Value << 16) | ((uint)e.Pair << 24));
        c.Label("Title");
        c.Bytes(Encoding.ASCII.GetBytes(plan.Title + "\0"));

        // ---- Frame: in place of the header's per-frame word: the level's own function (a0 kept), then Show.
        c.Label("Frame");
        c.Addiu("sp", "sp", -32).Sw("ra", 24, "sp").Sw("a0", 20, "sp").Jal("TextFrame").Nop();
        c.LuiHi("t0", "Data", OOwn).LoLoad(0x23, "t0", "t0", "Data", OOwn).Nop().Beqz("t0", "FrameShow").Nop();
        c.Word(0x0100F809).Nop();   // jalr t0
        c.Label("FrameShow");
        c.Jal("Show").Nop();
        c.Lw("ra", 24, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);

        // ---- Show: once a frame.
        c.Label("Show");
        c.Addiu("sp", "sp", -64).Sw("ra", 56, "sp").Sw("s0", 52, "sp").Sw("s1", 48, "sp").Sw("s2", 44, "sp").Sw("s3", 40, "sp")
            .Sw("s6", 36, "sp").Sw("s7", 32, "sp");
        c.La(D, "Data").Lw("t0", OPhase, D).Li("t1", Done).Beq("t0", "t1", "Out").Nop();
        // This level's main area, loaded, not paused.
        c.LuiHi("t2", LevelWord).LoLoad(0x23, "t2", "t2", LevelWord).Lw("t3", OLevel, D).Nop().Bne("t2", "t3", "Out").Nop();
        c.LuiHi("t2", SubAreaWord).LoLoad(0x23, "t2", "t2", SubAreaWord).Nop().Bnez("t2", "Elsewhere").Nop();
        c.LuiHi("t2", LoadPhase).LoLoad(0x23, "t2", "t2", LoadPhase).Li("t3", -1).Bne("t2", "t3", "Out").Nop();
        c.LuiHi("t2", LogicFile).LoLoad(0x23, "s6", "t2", LogicFile).Nop().Beqz("s6", "Out").Nop();
        c.Lw("t2", ORecords, D).Nop().Addu("s6", "s6", "t2");
        c.LuiHi("t2", Paused).LoLoad(0x23, "t2", "t2", Paused).Nop().Bnez("t2", "NotPlaying").Nop();
        c.Bnez("t0", "Running").Nop();
        // Start: where Spyro stands is the start; the stand-ins borrow their models; the camera kept.
        c.La("t6", Spyro).Lw("t7", 0, "t6").Lw("t8", 4, "t6").Lw("t9", 8, "t6").Nop();
        c.Sw("t7", OSx, D).Sw("t8", OSy, D).Sw("t9", OSz, D);
        c.Jal("SetAliases").Nop();
        c.La("t0", Camera).La("t1", "Data", OCamera).Li("t2", CameraBytes / 4);
        c.Label("KeepCamera");
        c.Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t2", "t2", -1).Sw("t3", 0, "t1").Bnez("t2", "KeepCamera").Addiu("t1", "t1", 4);
        c.Jal("FromCamera").Nop();
        c.Li("t0", Fly).Sw("t0", OPhase, D).Sw("zero", OFrame, D);
        c.Jal("ShowChest").Nop();
        c.Label("Running");
        c.Lw("t0", OFrame, D).Nop().Addiu("t0", "t0", 1).Sw("t0", OFrame, D);
        c.La("a0", "Title").Li("a1", 256).Lw("a2", OTitleY, D).Lw("a3", OColour, D).Jal("Text").Nop();
        c.Lw("t0", OPhase, D).Li("t1", Fly).Bne("t0", "t1", "Chest").Nop();
        // The flight: k frames left; x, y = S + ahead x k / FlyFrames, z = S + up x (k / FlyFrames)^2; facing the camera.
        c.Lw("t0", OFrame, D).Li("t1", FlyFrames).Subu("t2", "t1", "t0").Blez("t2", "Landed").Nop();
        c.La("t0", "Data", OCamera).La("t1", Camera).Li("t4", CameraBytes / 4);
        c.Label("HoldCamera");
        c.Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t4", "t4", -1).Sw("t3", 0, "t1").Bnez("t4", "HoldCamera").Addiu("t1", "t1", 4);
        c.Lw("t3", OFace, D).Jal("Face").Nop();
        c.Lw("t3", OFromX, D).Nop().Mult("t3", "t2").Mflo("t3").Sra("t3", "t3", FlyShift).Lw("t4", OSx, D).Nop().Addu("t3", "t3", "t4");
        c.Lw("t5", OFromY, D).Nop().Mult("t5", "t2").Mflo("t5").Sra("t5", "t5", FlyShift).Lw("t4", OSy, D).Nop().Addu("t5", "t5", "t4");
        c.Mult("t2", "t2").Mflo("t6").Lw("t7", OUp, D).Nop().Mult("t6", "t7").Mflo("t6").Sra("t6", "t6", 2 * FlyShift).Lw("t4", OSz, D).Nop().Addu("t6", "t6", "t4");
        c.La("t8", Spyro).Sw("t3", 0, "t8").Sw("t5", 4, "t8").Sw("t6", 8, "t8");
        c.B("Out").Nop();
        c.Label("Landed");
        c.La("t8", Spyro).Lw("t3", OSx, D).Lw("t5", OSy, D).Lw("t6", OSz, D).Sw("t3", 0, "t8").Sw("t5", 4, "t8").Sw("t6", 8, "t8");
        c.Lw("t3", OHeading, D).Jal("Face").Nop();
        c.Li("t0", Chest).Sw("t0", OPhase, D).Sw("zero", OFrame, D);
        c.B("Out").Nop();
        // The basket: "Treasure Found" and the count; a gem every LaunchEvery frames; the end once all are in.
        c.Label("Chest");
        c.La("a0", TreasureFoundText).Lw("a1", OFoundX, D).Lw("a2", OBottomY, D).Lw("a3", OColour, D).Jal("Text").Nop();
        c.La("a0", "Data", ONum).Jal("Number").Lw("a1", OCounter, D);
        c.La("a0", "Data", ONum).Lw("a1", ONumX, D).Lw("a2", OBottomY, D).Lw("a3", OColour, D).Jal("Text").Nop();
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
        // In a sub-area: one under way is over (its people may have the stand-ins' classes; the main area comes from the disc again).
        c.Label("Elsewhere");
        c.Beqz("t0", "Out").Li("t1", Done).B("Out").Sw("t1", OPhase, D);
        // Paused: a fly-in under way ends at once.
        c.Label("NotPlaying");
        c.Beqz("t0", "Out").Nop();
        c.Jal("Finish").Nop();
        c.Label("Out");
        c.Lw("ra", 56, "sp").Lw("s0", 52, "sp").Lw("s1", 48, "sp").Lw("s2", 44, "sp").Lw("s3", 40, "sp").Lw("s6", 36, "sp").Lw("s7", 32, "sp");
        c.Jr("ra").Addiu("sp", "sp", 64);

        // ---- Face: Spyro's heading byte t3 (and its 4,096ths). Leaf.
        c.Label("Face");
        c.Andi("t3", "t3", 0xFF).LuiHi("t4", SpyroYawByte).LoLoad(0x28, "t3", "t4", SpyroYawByte).Sll("t3", "t3", 4)
            .LuiHi("t4", SpyroYaw12).LoLoad(0x2B, "t3", "t4", SpyroYaw12).LuiHi("t4", SpyroYaw12b).LoLoad(0x2B, "t3", "t4", SpyroYaw12b);
        c.Jr("ra").Nop();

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

        // ---- FromCamera: as the Spyro 2 tab's (Spyro2FlyIn): from beyond Spyro as the camera sees him; the basket beyond and to
        // the right. Leaf.
        c.Label("FromCamera");
        c.LuiHi("t0", Camera + 0x2C).LoLoad(0x23, "t0", "t0", Camera + 0x2C).LuiHi("t1", Camera + 0x30).LoLoad(0x23, "t1", "t1", Camera + 0x30);
        c.Lw("t2", OSx, D).Lw("t3", OSy, D).Nop();
        c.Subu("t4", "t2", "t0").Subu("t5", "t3", "t1");
        c.Sra("t8", "t4", 31).Xor("t6", "t4", "t8").Subu("t6", "t6", "t8");
        c.Sra("t8", "t5", 31).Xor("t7", "t5", "t8").Subu("t7", "t7", "t8");
        c.Slt("t8", "t6", "t7").Beqz("t8", "FromCameraOrder").Move("t9", "t6");
        c.Move("t9", "t7").B("FromCameraLength").Move("a0", "t6");
        c.Label("FromCameraOrder");
        c.Move("a0", "t7");
        c.Label("FromCameraLength");
        c.Sra("a0", "a0", 1).Addu("t9", "t9", "a0");
        c.Slti("t8", "t9", 256).Bnez("t8", "FromCameraOut").Nop();
        c.Lw("a1", OFromX, D).Lw("a2", OFromY, D).Nop();
        c.Mult("t4", "a1").Mflo("a1").Lw("a3", OHeading, D).Nop().Mult("t5", "a2").Mflo("a2").Addu("a1", "a1", "a2");
        c.Blez("a1", "FromCameraFace").Nop().Addiu("a3", "a3", 128).Andi("a3", "a3", 0xFF);
        c.Label("FromCameraFace");
        c.Sw("a3", OFace, D);
        c.Li("a2", FromAhead).Mult("t4", "a2").Mflo("a1").Nop().Nop().Div("a1", "t9").Mflo("a1").Sw("a1", OFromX, D).Nop();
        c.Mult("t5", "a2").Mflo("a1").Nop().Nop().Div("a1", "t9").Mflo("a1").Sw("a1", OFromY, D);
        c.Li("a2", ChestAhead).Li("a3", ChestSide).Mult("t4", "a2").Mflo("a1").Nop().Nop().Mult("t5", "a3").Mflo("a0").Addu("a1", "a1", "a0").Nop();
        c.Div("a1", "t9").Mflo("a1").Sw("a1", OChestDX, D).Nop();
        c.Mult("t5", "a2").Mflo("a1").Nop().Nop().Mult("t4", "a3").Mflo("a0").Subu("a1", "a1", "a0").Nop();
        c.Div("a1", "t9").Mflo("a1").Sw("a1", OChestDY, D);
        c.Label("FromCameraOut");
        c.Jr("ra").Nop();

        // ---- ShowChest: beside the landing spot, with its class (the first pair's). Leaf.
        c.Label("ShowChest");
        c.Lw("a0", OChestRec, D).Nop();
        Rec("v0", "a0");
        c.Lw("t0", OSx, D).Lw("t1", OChestDX, D).Nop().Addu("t0", "t0", "t1").Sw("t0", 0x0C, "v0");
        c.Lw("t0", OSy, D).Lw("t1", OChestDY, D).Nop().Addu("t0", "t0", "t1").Sw("t0", 0x10, "v0");
        c.Lw("t0", OSz, D).Lw("t1", OChestDZ, D).Nop().Addu("t0", "t0", "t1").Sw("t0", 0x14, "v0");
        c.La("t0", "Pairs").Lhu("t0", 0, "t0").Nop().Sh("t0", 0x36, "v0");
        c.Jr("ra").Sb("zero", 0x48, "v0");

        // ---- Finish: Spyro on the start if still flying; the basket and gems back far below, put away; done. Leaf.
        c.Label("Finish");
        c.Lw("t0", OPhase, D).Li("t1", Fly).Bne("t0", "t1", "FinishHide").Nop();
        c.La("t8", Spyro).Lw("t3", OSx, D).Lw("t5", OSy, D).Lw("t6", OSz, D).Sw("t3", 0, "t8").Sw("t5", 4, "t8").Sw("t6", 8, "t8");
        c.Label("FinishHide");
        c.Li("t0", Done).Sw("t0", OPhase, D);
        c.Lw("t0", OChestRec, D).Lw("t1", OSlots, D).Lui("t8", 0xFFF0).Addiu("t1", "t1", 1).Li("t6", YearOfTheDragonForeign.InertClass).Li("t7", YearOfTheDragonLevelWriter.RemovedState);
        c.Label("FinishLoop");
        c.Blez("t1", "FinishOut").Nop();
        Rec("t2", "t0");
        c.Sw("t8", 0x14, "t2").Sh("t6", 0x36, "t2").Sb("t7", 0x48, "t2").Addiu("t0", "t0", 1).B("FinishLoop").Addiu("t1", "t1", -1);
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
        Rec("v0", "a3");
        c.Lbu("t3", 3, "t8").La("t4", "Pairs").Sll("t3", "t3", 2).Addu("t4", "t4", "t3").Lhu("t4", 0, "t4").Nop().Sh("t4", 0x36, "v0");
        c.Lbu("t3", 1, "t8").Nop().Sb("t3", 0x3C, "v0").Sb("zero", 0x3D, "v0").Sb("zero", 0x3E, "v0").Sb("zero", 0x3F, "v0");
        c.Sb("zero", 0x48, "v0").Li("t3", LaunchEvery).B("LaunchOut").Sw("t3", OWait, D);
        c.Label("LaunchEnd");
        c.Sw("t5", ONext, D);
        c.Label("LaunchOut");
        c.Jr("ra").Nop();

        // ---- MoveGems -> v0 gems in the air: each from above Spyro to the basket in GemFrames frames, on an arc; one in the
        // basket adds its value, goes back far below and makes the gem's sound.
        c.Label("MoveGems");
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 28, "sp").Sw("s1", 24, "sp").Sw("s2", 20, "sp").Sw("s3", 16, "sp");
        c.Move("s3", "zero").La("s0", "Data", OSlotTab).Move("s1", "zero");
        c.Label("MoveLoop");
        c.Lw("t0", OSlots, D).Nop().Slt("t1", "s1", "t0").Beqz("t1", "MoveOut").Nop();
        c.Lw("t2", 8, "s0").Nop().Beqz("t2", "MoveNext").Nop();
        c.Lw("a3", OSlot0, D).Nop().Addu("a3", "a3", "s1");
        Rec("s2", "a3");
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
        c.Lui("t9", 0xFFF0).Sw("t9", 0x14, "s2").Sw("zero", 8, "s0");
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

        // ---- The words: the title, the game's "Treasure Found" and the count.
        YearOfTheDragonScreenText.Emit(c, YearOfTheDragonScreenText.Bytes(plan.Title, new string('0', FoundLetters), new string('0', CountLetters)));

        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (label, index) in c.Labels) labels[label] = at + 4 * (uint)index;
        return (c.Encode(labels), labels);
    }
}
