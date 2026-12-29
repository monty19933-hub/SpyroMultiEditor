using System.Buffers.Binary;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;
using C = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonObjectiveCode;

/// <summary>Source-free checks of Spyro the Dragon's dragons and Spyro 2's orbs in Year of the Dragon
/// (<see cref="YearOfTheDragonObjectives"/>, <see cref="YearOfTheDragonObjectiveCode"/>): the kinds and edits, the program and
/// its table in a level's overlay, the Atlas's hooks, and the program run on a small test CPU (collecting, counting, the
/// percentages against the editor's own formula, the contents page's sums, the Atlas's lines). Prints
/// YOTD_OBJECTIVES_FREE_OK checks=N.</summary>
static class ObjectivesFree
{
    static int checks;
    static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) throw new InvalidOperationException("YOTD objectives check failed: " + what);
    }

    static readonly YotdObjectivePlaced[] Placed =
    [
        new(1, 255, YotdObjectiveKind.Dragon), new(1, 254, YotdObjectiveKind.Orb), new(1, 253, YotdObjectiveKind.Orb),
        new(0, 255, YotdObjectiveKind.Dragon), new(0, 254, YotdObjectiveKind.Orb), new(36, 250, YotdObjectiveKind.Orb),
    ];
    const uint Base = C.OverlayBase;
    const int Level = 1, ReleaseOverlay = 0x1F000;
    const uint RecordAt = 0x80140000, ParticleStub = 0x80070000, GemModel = 0x80071000;
    const byte GemSound = 0x2A;

    public static int Run()
    {
        Kinds();
        Overlay();
        Atlas();
        PackedCampaignObjectives();
        Update();
        RescueCamera();
        CompactRescueHud();
        AdultRescueShots();
        ChargingRescueOpening(compact: true);
        ChargingRescueOpening(compact: false);
        ShortRescueTurn(spoken: false);
        ShortRescueTurn(spoken: true);
        StandOff();
        CompactMovingActor();
        CompactAnimatedActor();
        CompactRescueQuads();
        ShrineBesideDragonflyEggs();
        Bounce();
        OrbTrails();
        OrbHud();
        Percentages();
        Sums();
        Lines();
        Ledger();
        Console.WriteLine($"YOTD_OBJECTIVES_FREE_OK checks={checks}");
        return 0;
    }

    static void Kinds()
    {
        Check(YearOfTheDragonForeign.Kinds.All(k => k.Role != YotdForeignRole.Objective), "Add Object's lists of the other games hold no objective (they have a list of their own)");
        Check(YearOfTheDragonForeign.Find("spyro1:dragon") == YearOfTheDragonObjectives.Dragon && YearOfTheDragonForeign.Find("spyro2:orb") == YearOfTheDragonObjectives.Orb, "the dragon and the orb are found by their keys");
        Check(YearOfTheDragonObjectives.KindOf("spyro1:dragon") == YotdObjectiveKind.Dragon && YearOfTheDragonObjectives.KindOf("spyro2:orb") == YotdObjectiveKind.Orb
            && !YearOfTheDragonObjectives.IsObjective("spyro1:red-gem"), "an edits key names its objective kind (a gem is none)");
        Check(YearOfTheDragonObjectives.Dragon.Role == YotdForeignRole.Objective && YearOfTheDragonObjectives.Orb.Role == YotdForeignRole.Objective
            && YearOfTheDragonObjectives.Dragon.Game == YotdForeignGame.SpyroTheDragon && YearOfTheDragonObjectives.Orb.Game == YotdForeignGame.Spyro2, "the dragon comes from Spyro the Dragon, the orb from Spyro 2");
        var edits = new YotdAreaEdits { Level = 4, Area = 0 };
        YearOfTheDragonObjectives.Add(edits, YotdObjectiveKind.Dragon, new(100, 200, 300));
        YearOfTheDragonObjectives.Add(edits, YotdObjectiveKind.Orb, new(110, 200, 300));
        YearOfTheDragonObjectives.Add(edits, YotdObjectiveKind.Orb, new(120, 200, 300));
        edits.AddForeign("spyro1:red-gem", new(130, 200, 300), 0);
        Check(YearOfTheDragonObjectives.In([edits]) == (1, 2), "a level's edits count 1 dragon and 2 orbs (a gem of another game is not one)");
        Check(YearOfTheDragonForeign.Gems(edits.Foreign[0]) == 0 && YearOfTheDragonForeign.Gems(edits.Foreign[1]) == 0, "dragons and orbs give no gems");
        Check(YearOfTheDragonObjectives.Clear([edits]) == 3 && edits.Foreign.Count == 1, "Clear takes the dragons and orbs out and leaves the rest");
        var manual = YearOfTheDragonObjectives.Add(edits, YotdObjectiveKind.Orb, new(150, 200, 300));
        YearOfTheDragonObjectives.Add(edits, YotdObjectiveKind.Dragon, new(200, 250, 300)).Random = true;
        var reopened = edits.Clone();
        Check(YearOfTheDragonObjectives.RandomIn(reopened) == (1, 0) && YearOfTheDragonObjectives.ClearRandom(reopened) == 1
            && reopened.Foreign.Any(f => f.Id == manual.Id), "reroll keeps the hand-placed orb and only clears the generated dragon after reopening");
        // Random Game's deal over the levels made.
        var deal = YearOfTheDragonObjectives.Deal([1, 2, 3, 4], 5, 6, 42);
        Check(deal.Values.Sum(v => v.Dragons) == 5 && deal.Values.Sum(v => v.Orbs) == 6, "Random Game deals the whole game's dragons and orbs");
        Check(deal.Values.All(v => v.Dragons + v.Orbs is >= 2 and <= 3), "each level gets its turn (11 over 4 levels: 2 or 3 each)");
        Check(deal.SequenceEqual(YearOfTheDragonObjectives.Deal([1, 2, 3, 4], 5, 6, 42)) && YearOfTheDragonObjectives.Deal([], 3, 3, 1).Count == 0, "the same seed deals the same way; no level, nothing dealt");
    }

    static byte[] SyntheticOverlay(out uint end, int endOffset = 0x2F00)
    {
        int size = Math.Max(0x3000, (endOffset + C.Sector - 1) & ~(C.Sector - 1));
        byte[] overlay = new byte[size];
        end = Base + (uint)endOffset;
        uint table = Base + 0x1800;
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0), 0x0D);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(4), end);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(8), table);
        for (int k = 0x1000; k < endOffset; k += 4) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(k), (uint)(k * 2654435761u) ^ end);
        for (int c = 0; c < 1024; c++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x1800 + 4 * c), (c == 1 ? 0x80075000u : 0u) ^ end);
        return overlay;
    }

    static void Overlay()
    {
        var (words, labels) = C.Program(Placed, 0x80100000);
        Check(words[0] == C.Magic, "the program's first word is its mark");
        int block = C.BlockBytes(Placed);
        Check(block % C.Sector == 0 && block >= 4 * words.Length && block - 4 * words.Length < C.Sector, $"the program takes whole sectors ({block} bytes for {4 * words.Length})");
        Check(C.BlockBytes([]) == C.Sector && C.BlockBytes(Placed) == C.Sector, $"a game's program fits one sector ({4 * words.Length} bytes with the test table)");
        static IReadOnlyList<YotdObjectivePlaced> Many(int n) => [.. Enumerable.Range(0, n).Select(i => new YotdObjectivePlaced(i % 36, 255 - i / 36, (YotdObjectiveKind)(i % 2)))];
        Check(C.BlockBytes(Many(48)) == C.Sector && C.BlockBytes(Many(C.MaxObjectives)) <= 2 * C.Sector,
            "small games need one sector and the largest objective table fits within two sectors");
        byte[] overlay = SyntheticOverlay(out uint end);
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = 0x2FE, [YotdObjectiveKind.Orb] = 0x2E6 };
        byte[] added = C.AddToOverlay(overlay, "Test", Placed, classes);
        Check(added.Length == overlay.Length + block, "the overlay grows by the program's sectors");
        var tableBefore = YearOfTheDragonForeignWriter.ClassTable(overlay, "Test", out int tableAt);
        var tableAfter = YearOfTheDragonForeignWriter.ClassTable(added, "Test", out _);
        uint program = Base + (uint)overlay.Length;
        var at = C.Program(Placed, program).Labels;
        Check(tableAfter[0x2FE] == at["UpdateDragon"] && tableAfter[0x2E6] == at["UpdateOrb"], "the dragon's and the orb's classes run the program's updates");
        Check(Enumerable.Range(0, 1024).Where(c => c is not (0x2FE or 0x2E6)).All(c => tableAfter[c] == tableBefore[c]), "every other class keeps its function");
        bool same = true;
        for (int k = 0; k < overlay.Length; k++)
            if (added[k] != overlay[k] && !(k >= tableAt + 4 * 0x2E6 && k < tableAt + 4 * 0x2E6 + 4) && !(k >= tableAt + 4 * 0x2FE && k < tableAt + 4 * 0x2FE + 4)) { same = false; break; }
        Check(same, "the overlay's own bytes are kept (the end word too: the game's unscrambling stops before the program)");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(overlay.Length)) == C.Magic, "the program starts the added sectors");
        Check(C.Read(added).SequenceEqual(Placed), "the overlay's table reads back as written");
        Check(C.Read(overlay).Count == 0, "an overlay without the program carries none");
        Check(C.AddToOverlay(overlay, "Test", Placed, new Dictionary<YotdObjectiveKind, int>()).AsSpan(0, overlay.Length).SequenceEqual(overlay), "a level without dragons or orbs keeps its class table");
        Check(C.Refusal(Placed) == null, "the test game is accepted");
        Check(C.Refusal([new(1, 255, YotdObjectiveKind.Dragon), new(1, 255, YotdObjectiveKind.Orb)]) is { } twice && twice.Contains("share"), "two objectives may not share a bit");
        Check(C.Refusal([new(37, 1, YotdObjectiveKind.Dragon)]) != null && C.Refusal([new(1, 256, YotdObjectiveKind.Orb)]) != null, "levels 0-36 and bits 0-255 only");
        Check(C.Refusal([.. Enumerable.Range(0, C.MaxObjectives + 1).Select(i => new YotdObjectivePlaced(i % 37, i / 37, YotdObjectiveKind.Orb))]) != null, $"at most {C.MaxObjectives} in a game");
        bool threw = false;
        try { C.AddToOverlay(overlay.AsSpan(0, 0x2F80).ToArray(), "Test", Placed, classes); } catch (InvalidDataException) { threw = true; }
        Check(threw, "an overlay that is not whole sectors is refused");
    }

    static byte[] SyntheticAtlas()
    {
        byte[] atlas = new byte[0x7000];
        void Put(uint a, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(atlas.AsSpan((int)(a - Base)), w);
        static uint Jal(uint t) => 0x0C000000u | ((t >> 2) & 0x03FFFFFF);
        Put(Base, 0xA); Put(Base + 4, 0x8007B2EC);
        foreach (uint call in C.PercentCalls) Put(call, Jal(C.GamePercent));
        Put(C.ContentsSums, 0x8FA90068); Put(C.ContentsSums + 4, 0x8FA80070);
        Put(C.ContentsComplete, Jal(C.DrawText)); Put(C.LevelComplete, Jal(C.DrawText));
        Put(C.ContentsTotal, Jal(C.DrawText)); Put(C.ContentsTotal + 4, 0x34E720A0);
        return atlas;
    }

    static void Atlas()
    {
        byte[] atlas = SyntheticAtlas();
        Check(C.AtlasRefusal(atlas) == null, "the release Atlas's words are where the editor hooks in");
        int block = C.BlockBytes(Placed);
        byte[] patched = C.PatchAtlas(atlas, block);
        var (tw, tl) = C.Trampolines(block);
        uint Word(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(patched.AsSpan((int)(a - Base)));
        static uint Target(uint jal) => 0x80000000u | ((jal & 0x03FFFFFF) << 2);
        Check(C.PercentCalls.All(c => Word(c) >> 26 == 3 && Target(Word(c)) == tl["TPercent"]), "the four percentage calls go to the trampoline");
        Check(Target(Word(C.ContentsSums)) == tl["TContents"] && Word(C.ContentsSums + 4) == 0x8FA80070, "the contents page's sums call the trampoline (its next load stays, in the delay slot)");
        Check(Target(Word(C.ContentsComplete)) == tl["TContentsLine"] && Target(Word(C.LevelComplete)) == tl["TLevelLine"], "the two \"% complete\" draws go to the trampolines");
        Check(Target(Word(C.ContentsTotal)) == tl["TTotalLine"] && Word(C.ContentsTotal + 4) == 0x34E720A0, "the left-hand page's \"Total\" goes to its trampoline (its colour stays, in the delay slot)");
        Check(C.TrampolineAt + 4 * (uint)tw.Length <= C.TrampolineEnd && tl.Values.All(a => a >= C.TrampolineAt && a < C.TrampolineEnd), "the trampolines fit the Atlas's empty header, before the start the game checks");
        int changed = 0;
        for (int k = 0; k < atlas.Length; k += 4) if (BinaryPrimitives.ReadUInt32LittleEndian(atlas.AsSpan(k)) != BinaryPrimitives.ReadUInt32LittleEndian(patched.AsSpan(k))) changed++;
        int data = Enumerable.Range(0, C.AtlasData.Length / 4).Count(i => BinaryPrimitives.ReadUInt32LittleEndian(C.AtlasData.AsSpan(4 * i)) != 0);
        Check(changed == 8 + tw.Count(w => w != 0) + data, $"only the eight hooks, the trampolines and the counts' form change ({changed} words)");
        Check(C.TrampolineAt + 4 * (uint)tw.Length <= C.AtlasFormat && C.AtlasText + 8 <= C.TrampolineEnd, "the counts' text fits the header after the trampolines");
        Check(C.AtlasRefusal(patched) != null, "an Atlas already hooked is not hooked again");
        byte[] other = SyntheticAtlas(); BinaryPrimitives.WriteUInt32LittleEndian(other.AsSpan((int)(C.ContentsComplete - Base)), 0);
        Check(C.AtlasRefusal(other) is { } why && why.Contains("release"), "another Atlas is refused in words");
    }

    static void PackedCampaignObjectives()
    {
        byte[] stock = SyntheticOverlay(out _, endOffset: 0x8A40);
        foreach (int total in new[] { 64, C.MaxObjectives })
        {
            var placed = Enumerable.Range(0, total).Select(i => new YotdObjectivePlaced(i % 37, i / 37,
                YotdObjectiveKind.Orb)).ToArray();
            int block = C.BlockBytes(placed);
            int table = C.PackedTableAt(stock, total);
            byte[] tight = C.AddToOverlay(stock, "Test", placed, new Dictionary<YotdObjectiveKind, int>(), packedTableAt: table);
            Check(table > 0 && C.BlockBytesFor(stock, total, 3324) == C.Sector && tight.Length == stock.Length + C.Sector
                && C.Read(tight).SequenceEqual(placed),
                "a large campaign preserves every objective in one added sector when the stock tail holds the table");

            var (words, labels) = C.Trampolines(block);
            var cpu = Load();
            cpu.Put(Base, tight);
            // Opening the Atlas overwrites the front of the level overlay, exactly as it does with the stock program.
            cpu.Put(Base, C.PatchAtlas(SyntheticAtlas(), block).AsSpan(0, 0x6F3C).ToArray());
            cpu.Put(C.TrampolineAt, words);
            cpu.SetWord(C.WadSizes + 16 * Level, (uint)tight.Length);
            cpu.SetByte(C.GemHundreds + Level, 3);
            cpu.SetByte(C.EggTotals + Level, 6);
            SetBit(cpu, Level, 0);
            cpu.Regs[4] = Level;
            cpu.Regs[5] = 100;
            cpu.Regs[6] = 2;
            cpu.Call(labels["TPercent"]);
            int here = placed.Count(p => p.Level == Level);
            Check(cpu.Regs[2] == 400 / (9 + here),
                "the Atlas finds a smaller packed overlay and counts the full objective list while its own code is loaded");
        }
    }

    // ---- The test CPU: the program where the game would hold it (level 1's overlay grown by the program).
    static ObjectivesCpu Load(bool magic = true)
    {
        var cpu = new ObjectivesCpu();
        int block = C.BlockBytes(Placed);
        uint program = Base + ReleaseOverlay;
        cpu.Put(program, C.Program(Placed, program).Words);
        cpu.Put(C.PlanarDistance, Spyro2OrbLook.ContactCode(distanceOnly: true));
        if (!magic) cpu.SetWord(program, 0);
        cpu.Put(C.TrampolineAt, C.Trampolines(block).Words);
        cpu.Put(C.AtlasFormat, C.AtlasData);
        cpu.SetWord(C.LevelIndex, Level);
        cpu.SetWord(C.WadSizes + 16 * Level, (uint)(ReleaseOverlay + block));
        cpu.SetWord(C.ParticleHook, ParticleStub);
        cpu.SetWord(C.ModelTable + 4, GemModel);
        cpu.SetByte(GemModel + 4, GemSound);
        foreach (uint f in new[] { ParticleStub, C.PlaySound, C.PlayModelSound, C.PutAway, C.DrawText, C.AddPrimitive }) cpu.Stubs[f] = null;
        cpu.Stubs[C.GamePercent] = 77;
        cpu.Stubs[YearOfTheDragonSinkDeath.Game.FindFloor] = 0;
        cpu.Handlers[C.TextWidth] = c => (uint)(Width * c.Text(c.Regs[4]).Length);
        cpu.Handlers[C.Sprintf] = Sprintf;
        return cpu;
    }
    const int Width = 8;

    /// <summary>The game's sprintf (0x80059814) as the program uses it: %s and %d from a2, a3, then the caller's stack.</summary>
    static uint Sprintf(ObjectivesCpu c)
    {
        string format = c.Text(c.Regs[5]);
        uint[] args = [c.Regs[6], c.Regs[7], c.Word(c.Regs[29] + 16), c.Word(c.Regs[29] + 20)];
        var sb = new System.Text.StringBuilder();
        int n = 0;
        for (int i = 0; i < format.Length; i++)
        {
            if (format[i] != '%') { sb.Append(format[i]); continue; }
            char k = format[++i];
            sb.Append(k == 's' ? c.Text(args[n++]) : k == 'd' ? ((int)args[n++]).ToString() : throw new InvalidOperationException("format " + format));
        }
        c.Put(c.Regs[4], System.Text.Encoding.ASCII.GetBytes(sb.ToString() + "\0"));
        return (uint)sb.Length;
    }
    static IReadOnlyDictionary<string, uint> Labels => C.Program(Placed, Base + ReleaseOverlay).Labels;

    static void SetBit(ObjectivesCpu cpu, int level, int bit)
    {
        uint a = C.Bits + 32u * (uint)level + 4u * (uint)(bit >> 5);
        cpu.SetWord(a, cpu.Word(a) | 1u << (bit & 31));
    }
    static bool BitSet(ObjectivesCpu cpu, int level, int bit) => (cpu.Word(C.Bits + 32u * (uint)level + 4u * (uint)(bit >> 5)) >> (bit & 31) & 1) != 0;

    static void PutRecord(ObjectivesCpu cpu, int bit, int x, int y, int z)
    {
        for (uint k = 0; k < 0x58; k++) cpu.SetByte(RecordAt + k, 0);
        cpu.SetWord(RecordAt + 0x0C, (uint)x); cpu.SetWord(RecordAt + 0x10, (uint)y); cpu.SetWord(RecordAt + 0x14, (uint)z);
        cpu.SetByte(RecordAt + 0x50, (byte)bit); cpu.SetByte(RecordAt + 0x46, 10); cpu.SetByte(RecordAt + C.HideByte, 0x18);
    }
    static void Spyro(ObjectivesCpu cpu, int x, int y, int z) { cpu.SetWord(C.Spyro, (uint)x); cpu.SetWord(C.Spyro + 4, (uint)y); cpu.SetWord(C.Spyro + 8, (uint)z); }

    static readonly List<int> zAtCall = [];
    static void Update()
    {
        var cpu = Load();
        cpu.Handlers[ParticleStub] = c => { zAtCall.Add((int)c.Word(RecordAt + 0x14)); return 0; };
        var l = Labels;
        PutRecord(cpu, 254, 60000, 20000, 12000);
        Spyro(cpu, 60000 + 2000, 20000, 12000);
        cpu.Regs[4] = RecordAt; cpu.Call(l["UpdateOrb"]);
        Check(cpu.Calls.Count == 0 && !BitSet(cpu, Level, 254), "an untouched orb stays and takes off");
        Check(cpu.Byte(RecordAt + 0x46) == 18 && cpu.Byte(RecordAt + 0x48) == 1 && cpu.Word(RecordAt + 0x14) == 12040,
            "the first throw starts at the placed height and keeps its heading");
        cpu.Calls.Clear();
        bool missed = true;
        foreach (var (dx, dy, dz) in new[] { (512, 0, 0), (-500, 32, 0), (32, -500, 0), (0, 0, 512), (0, 0, -512) })
        {
            int centre = (int)cpu.Word(RecordAt + 0x14) + Spyro2OrbLook.Centre;
            Spyro(cpu, 60000 + dx, 20000 + dy, centre + dz);
            cpu.Regs[4] = RecordAt; cpu.Call(l["UpdateOrb"]);
            missed &= !BitSet(cpu, Level, 254);
        }
        Check(missed, "the donor's distance excludes a diagonal or height at exactly 512");
        int contact = 12000;
        PutRecord(cpu, 254, 60000, 20000, contact);
        Spyro(cpu, 60031, 20000 - 500, contact + Spyro2OrbLook.Centre - 511);
        cpu.Regs[4] = RecordAt; cpu.Call(l["UpdateOrb"]);
        Check(BitSet(cpu, Level, 254) && !BitSet(cpu, Level, 255) && !BitSet(cpu, Level, 253), "touched: the orb's bit is set, and only it");
        // Spyro 2's own collect: its sound (its model's first, here none: the gem's), then it goes out of sight and glows a
        // few updates (the level's sparkles thrown from where it was), then is put away.
        Check(cpu.Calls.Count == 2 && cpu.Calls[0].At == C.PlaySound && cpu.Calls[0].A0 == GemSound && cpu.Calls[0].A1 == RecordAt, $"touched: the orb's sound first ({cpu.Calls.Count} calls)");
        Check(cpu.Calls[1].At == ParticleStub && cpu.Calls[1].A0 == C.SparkleKind && cpu.Calls[1].A1 == Spyro2OrbLook.PickupFlashSparks && cpu.Calls[1].A2 == RecordAt && cpu.Calls[1].A3 == C.GlowColour && zAtCall[^1] == contact + Spyro2OrbLook.Centre,
            "then its glow: the level's sparkles from where it was");
        Check(cpu.Byte(RecordAt + C.HideByte) == 0 && (int)cpu.Word(RecordAt + 0x14) == contact + Spyro2OrbLook.Centre && cpu.Byte(RecordAt + 0x48) == Spyro2OrbLook.FlashState + C.GlowFrames, "the orb is hidden where it was and owns a live flash countdown");
        int glows = 1;
        for (int k = 0; k < 20 && cpu.Calls.All(c => c.At != C.PutAway); k++)
        {
            cpu.Calls.Clear(); zAtCall.Clear();
            cpu.Regs[4] = RecordAt; cpu.Call(l["UpdateOrb"]);
            if (cpu.Calls.Any(c => c.At == ParticleStub)) { glows++; Check(zAtCall.All(z => z == contact + Spyro2OrbLook.Centre) && cpu.Calls.All(c => c.At != C.PlaySound), "each glow from where it was, no sound again"); }
        }
        Check(glows == C.GlowFrames + 1 && cpu.Calls.Count == 1 && cpu.Calls[0].At == C.PutAway && cpu.Calls[0].A0 == RecordAt && cpu.Byte(RecordAt + C.HideByte) == 0,
            $"it glows {glows} updates (Spyro 2's orb: a dozen frames), then is put away as a collected gem is");
        // An orb whose model has a sound of its own (the Spyro 2 orb's, added to the level's sounds): that one.
        var cs = Load();
        const uint OrbModel = 0x80072000, OrbClass = 0x1F0;
        cs.SetWord(C.ModelTable + 4 * OrbClass, OrbModel); cs.SetByte(OrbModel + 4, 0x33);
        PutRecord(cs, 254, 60000, 20000, 12000); cs.SetByte(RecordAt + 0x46, 0);
        cs.SetByte(RecordAt + 0x36, unchecked((byte)OrbClass)); cs.SetByte(RecordAt + 0x37, (byte)(OrbClass >> 8));
        Spyro(cs, 60000, 20000, 12000);
        cs.Regs[4] = RecordAt; cs.Call(l["UpdateOrb"]);
        Check(cs.Calls.Count >= 1 && cs.Calls[0] is { At: C.PlaySound, A0: 0x33, A2: 0x80 },
            "an orb plays its own pickup sound with Spyro 2's playback flag");
        // An orb collected on an earlier visit (its record as built) goes at once.
        var cg = Load();
        PutRecord(cg, 254, 60000, 20000, 12000); cg.SetByte(RecordAt + 0x46, 0x40); SetBit(cg, Level, 254);
        cg.Regs[4] = RecordAt; cg.Call(l["UpdateOrb"]);
        Check(cg.Calls.Count == 1 && cg.Calls[0].At == C.PutAway, "an orb collected before is put away when its level loads (no glow)");
        // A dragon already freed (its bit set by an earlier visit or the save): put away at once, nothing else.
        cpu.Calls.Clear();
        PutRecord(cpu, 255, 60000, 20000, 12000);
        SetBit(cpu, Level, 255);
        Spyro(cpu, 0, 0, 0);
        cpu.Regs[4] = RecordAt; cpu.Call(l["UpdateDragon"]);
        Check(cpu.Calls.Count == 1 && cpu.Calls[0].At == C.PutAway && cpu.Calls[0].A0 == RecordAt, "a dragon already freed is put away when its level loads");
        Check(cpu.Byte(RecordAt + 0x46) == 10 && cpu.Word(RecordAt + 0x14) == 12000, "a dragon does not turn or move");
        // Touch boxes: just outside on each axis.
        foreach (var (dx, dy, dz, what) in new[] { (C.TouchHalf, 0, 0, "x"), (0, -C.TouchHalf - 1, 0, "y"), (0, 0, -C.TouchBelow - 1, "below"), (0, 0, C.TouchAbove, "above") })
        {
            var c2 = Load();
            PutRecord(c2, 253, 60000, 20000, 12000);
            Spyro(c2, 60000 + dx, 20000 + dy, 12000 + dz);
            c2.Regs[4] = RecordAt; c2.Call(l["UpdateDragon"]);
            Check(!BitSet(c2, Level, 253) && c2.Calls.Count == 0 && c2.Word(RecordAt + 0x14) == 12000, $"Spyro just outside the dragon's touch box ({what}) does not collect");
        }
        // No particle function (an overlay without one): still collected, with the sound.
        var c3 = Load();
        c3.SetWord(C.ParticleHook, 0);
        PutRecord(c3, 253, 60000, 20000, 12000);
        Spyro(c3, 60000, 20000, 12000);
        c3.Regs[4] = RecordAt; c3.Call(l["UpdateDragon"]);
        Check(BitSet(c3, Level, 253) && c3.Calls.Count == 1 && c3.Calls[0].At == C.PlaySound, "without the level's particle function the dragon is still freed, with the sound");
        c3.Calls.Clear(); c3.Regs[4] = RecordAt; c3.Call(l["UpdateDragon"]);
        Check(c3.Calls.Count == 1 && c3.Calls[0].At == C.PutAway, "and put away the next update");
        // A dragon touched: its sound and one burst where it was, then put away.
        var c4 = Load();
        PutRecord(c4, 252, 60000, 20000, 12000);
        Spyro(c4, 60000, 20000, 12000);
        c4.Regs[4] = RecordAt; c4.Call(l["UpdateDragon"]);
        Check(BitSet(c4, Level, 252) && c4.Calls.Count == 2 && c4.Calls[0].At == C.PlaySound && c4.Calls[0].A0 == GemSound && c4.Calls[1].At == ParticleStub && c4.Calls[1].A3 == C.GlowColour
            && c4.Byte(RecordAt + C.HideByte) == 0, "a dragon touched: its sound, a burst, hidden");
        c4.Calls.Clear(); c4.Regs[4] = RecordAt; c4.Call(l["UpdateDragon"]);
        Check(c4.Calls.Count == 1 && c4.Calls[0].At == C.PutAway, "a dragon without a rescue model is put away the next update");

        var rescue = Load();
        const uint dragonModel = 0x80072000, dragonClass = 0x2FE;
        rescue.SetWord(C.ModelTable + 4 * dragonClass, dragonModel);
        rescue.SetWord(dragonModel, 2);
        rescue.SetByte(dragonModel + 4, 90);
        rescue.SetWord(dragonModel + 0x40, dragonModel + 0x80);
        int longPoseCount = DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.DialoguePoses[0]);
        rescue.SetByte(dragonModel + 0x80, checked((byte)longPoseCount));
        PutRecord(rescue, 252, 60000, 20000, 12000);
        rescue.SetByte(RecordAt + 0x36, unchecked((byte)dragonClass));
        rescue.SetByte(RecordAt + 0x37, (byte)(dragonClass >> 8));
        Spyro(rescue, 60000, 20000, 12000);
        void UpdateRescue() { rescue.Regs[4] = RecordAt; rescue.Call(l["UpdateDragon"]); }
        UpdateRescue();
        Check(BitSet(rescue, Level, 252) && rescue.Byte(RecordAt + C.HideByte) == 0x18
            && rescue.Byte(RecordAt + 0x48) == DragonRescueAppearance.State && rescue.Calls.All(c => c.At != C.PlaySound),
            "the dragon remains visible and delays the sound until the crystal breaks");
        for (int tick = 1; tick < DragonRescueAppearance.FinishAt; tick++)
        {
            UpdateRescue();
            if (tick == DragonRescueAppearance.AppearAt)
                Check(rescue.Byte(RecordAt + 0x3C) == 1 && rescue.Calls.Count(c => c.At == C.PlaySound && c.A0 == 90 && c.A1 == RecordAt) == 1
                    && rescue.Calls.Count(c => c.At == ParticleStub && c.A3 == DragonRescueAppearance.BreakColour && c.A2 == RecordAt) == 1,
                    "the green burst, original crystal break sound and first dragon pose occur together");
            if (tick == DragonRescueAppearance.AppearAt + 2 * DragonRescueAppearance.FrameTicks + 1)
                Check(rescue.Byte(RecordAt + 0x3C) == DragonRescueAppearance.Animation && rescue.Byte(RecordAt + 0x3E) == 2
                    && rescue.Byte(RecordAt + 0x3F) == 3 && rescue.Byte(RecordAt + 0x40) == 4,
                    "the dragon animates after the crystal burst");
            if (tick == DragonRescueAppearance.FinishAt - 6)
                Check(rescue.Byte(RecordAt + 0x3E) == DragonRescueAppearance.ShortFrameCount - 3
                    && rescue.Byte(RecordAt + 0x3F) == DragonRescueAppearance.ShortFrameCount - 2 && rescue.Byte(RecordAt + 0x40) == 8,
                    "a voiced model without an available speech scene still blends to its closing pose");
        }
        UpdateRescue();
        Check(rescue.Calls.Count(c => c.At == C.PutAway) == 1 && rescue.Calls.Count(c => c.At == C.PlaySound) == 1
            && BitSet(rescue, Level, 252), "the rescue ends with a single credited pickup");
    }

    static void OrbTrails()
    {
        const uint previous = 0x80075210, allocate = 0x80050868, pool = 0x800706F0;
        const int velocity = 12, age = 15, handle = 16;
        var (words, labels) = YearOfTheDragonOrbTrails.Program(0x80100000, previous);
        var cpu = new ObjectivesCpu();
        cpu.Put(0x80100000, words);
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
        cpu.SetWord(C.ParticleHook, ParticleStub);
        cpu.Stubs[ParticleStub] = null;
        cpu.Stubs[previous] = null;
        int capacity = 32;
        uint[] slots = [.. Enumerable.Range(0, 32).Select(i => pool + 0x6Cu * (uint)i)];
        cpu.Handlers[allocate] = c =>
        {
            uint slot = slots.Take(capacity).FirstOrDefault(a => c.Word(a) == 0);
            if (slot != 0)
            {
                c.SetWord(slot, c.Regs[4]);
                c.SetWord(slot + 0x68, c.Regs[7] | 0x3E000000);
            }
            return slot;
        };
        cpu.Put(RecordAt + 0xC, new uint[] { 1000, 1500, 2024 });
        void Flash(bool orb, uint record = RecordAt)
        {
            cpu.Regs[4] = 4;
            cpu.Regs[5] = orb ? 4u : 12;
            cpu.Regs[6] = record;
            cpu.Regs[7] = 3;
            cpu.Regs[8] = orb ? 1u : 0;
            cpu.Call(labels["Flash"]);
        }
        Flash(false);
        Check(cpu.Calls.Single() is var spark && spark.At == ParticleStub && spark.A0 == 4 && spark.A1 == 12
            && spark.A2 == RecordAt && spark.A3 == 3, "the dragon still delegates its own burst with the same arguments");
        cpu.Calls.Clear();
        Flash(true);
        var attempted = cpu.Calls.Where(c => c.At == allocate).ToArray();
        Check(cpu.Calls.Count == 4 && attempted.Length == 4 && attempted.All(c => c.A1 == 3 && c.A2 == 6 && c.A3 == 0x40E0E0
            && cpu.Word(c.A0) == 1000 && cpu.Word(c.A0 + 4) == 1500 && cpu.Word(c.A0 + 8) == 2024),
            "the orb starts four native gold trails at its frozen pickup centre");
        uint first = attempted[0].A0;
        cpu.Regs[4] = 2;
        cpu.Call(labels["Frame"]);
        uint[] centre = [1000, 1500, 2024];
        bool AtStep(int steps) => attempted.All(trail =>
            cpu.Byte(trail.A0 + age) == Spyro2OrbLook.CometLife - steps &&
            Enumerable.Range(0, 3).All(axis =>
                cpu.Word(trail.A0 + 4u * (uint)axis) == centre[axis] + (uint)(steps * (sbyte)cpu.Byte(trail.A0 + velocity + (uint)axis))));
        Check(cpu.Calls[^1].At == previous && cpu.Calls[^1].A0 == 2 && AtStep(0),
            "the original frame receives its argument and newborn trails start at the pickup centre");
        cpu.Call(labels["Frame"]);
        Check(AtStep(1), "signed velocities move the trails on the update after pickup");
        cpu.SetWord(YearOfTheDragonFlyIn.Paused, 1);
        cpu.Call(labels["Frame"]);
        Check(AtStep(1), "pausing freezes the trail lifetime and motion");
        cpu.SetWord(YearOfTheDragonFlyIn.Paused, 0);
        for (int i = 1; i < Spyro2OrbLook.CometLife - 2; i++) cpu.Call(labels["Frame"]);
        Check(slots.Take(4).All(a => cpu.Word(a + 0x68) == 0x3E40E0E0),
            "the last updates keep the full gold, as Spyro 2's do, and the trail draw command");
        cpu.Call(labels["Frame"]);
        cpu.Call(labels["Frame"]);
        Check(AtStep(Spyro2OrbLook.CometLife) && slots.Take(4).All(a => cpu.Word(a) != 0 && cpu.Word(a + 0x68) == 0x3E40E0E0),
            "the oldest trails finish their motion before they release the native slot");
        cpu.Call(labels["Frame"]);
        Check(cpu.Word(first + handle) == 0 && slots.All(a => cpu.Word(a) == 0), "expired trails release the host pool");
        for (uint i = 0; i < 3; i++)
        {
            uint record = RecordAt + i * 0x58;
            cpu.Put(record + 0x0C, centre);
            Flash(true, record);
        }
        uint[] starts = [.. slots.Select(cpu.Word).Where(at => at != 0)];
        Check(starts.Length == 12 && starts.Select(at => cpu.Word(at + velocity) & 0xFFFFFF).Distinct().Count() == 12,
            "three same-frame orbs at one position each produce four different directions");
        for (int i = 0; i < 12; i++) Flash(true);
        Check(slots.Count(a => cpu.Word(a) != 0) == Spyro2OrbLook.CometCount,
            "overlapping bursts reach the donor's cap when the whole native pool is available");
        cpu.SetWord(slots[0], 0x80070000);
        cpu.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 1);
        cpu.Call(labels["Frame"]);
        Check(cpu.Word(slots[0]) == 0x80070000 && slots.Skip(1).All(a => cpu.Word(a) == 0),
            "changing areas drops old trails and preserves any native slot already reused by the host");
        cpu.SetWord(slots[0], 0);
        capacity = 2;
        cpu.SetWord(slots[0], 0x80070000);
        cpu.Calls.Clear();
        Flash(true);
        cpu.Call(labels["Frame"]);
        Check(cpu.Word(slots[0]) == 0x80070000 && cpu.Word(slots[1]) == first && cpu.Byte(first + age) == Spyro2OrbLook.CometLife
            && cpu.Calls.All(c => c.At != ParticleStub),
            "a saturated native pool retains other effects and still shows any gold trails it could start");
        cpu.SetWord(slots[0], 0);
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, 0);
        cpu.Call(labels["Frame"]);
        Check(slots.All(a => cpu.Word(a) == 0), "loading clears the trail even if the area number stays the same");

        const uint glint = 0x8006DFD8, glintAllocator = 0x8002F064, frameIndex = 0x8006C720;
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
        cpu.SetWord(frameIndex, 0);
        cpu.SetByte(RecordAt + 0x50, 0);
        cpu.Stubs[C.PlanarDistance] = 0;
        cpu.Handlers[glintAllocator] = c =>
        {
            c.SetByte(glint + 12, 48);
            return glint;
        };
        cpu.Calls.Clear();
        cpu.Regs[4] = RecordAt;
        cpu.Call(labels["Idle"]);
        Check(cpu.Calls[^1] is { At: glintAllocator, A0: 1 }
            && cpu.Word(glint) == 1000 && cpu.Word(glint + 8) == 2024 + Spyro2OrbLook.Centre,
            "the idle orb creates the native glint at the centre of its ball");
        cpu.SetWord(frameIndex, 1);
        cpu.SetByte(glint + 12, 46);
        cpu.SetWord(RecordAt + 0x14, 2064);
        cpu.Regs[4] = RecordAt;
        cpu.Call(labels["Idle"]);
        Check(cpu.Word(glint + 8) == 2064 + Spyro2OrbLook.Centre && cpu.Calls.Count == 2,
            "the same glint follows the bounce without allocating another slot");
        cpu.SetByte(glint + 14, 71);
        cpu.SetWord(glint + 8, 9930);
        cpu.Regs[4] = RecordAt;
        cpu.Call(labels["Idle"]);
        Check(cpu.Word(glint + 8) == 9930 && cpu.Calls.Count == 2, "the orb leaves a reused glint alone");
        uint reusedGlint = cpu.Word(glint + 12);
        Flash(true);
        Check(cpu.Word(glint + 12) == reusedGlint && cpu.Word(glint + 8) == 9930,
            "picking up the orb preserves an idle star reused by another effect");

        cpu.SetWord(glint + 12, 0);
        cpu.SetWord(frameIndex, 0);
        cpu.Regs[4] = RecordAt;
        cpu.Call(labels["Idle"]);
        Check(cpu.Byte(glint + 12) != 0, "the orb can own a fresh idle star");
        int allocatedGlints = cpu.Calls.Count(c => c.At == glintAllocator);
        Flash(true);
        Flash(true);
        Check(cpu.Byte(glint + 12) == 0 && cpu.Calls.Count(c => c.At == glintAllocator) == allocatedGlints,
            "the pickup retires its own idle star and the gold flash never starts another one");

        uint landingHeight = 0;
        cpu.Handlers[ParticleStub] = c => landingHeight = c.Word(RecordAt + 0x14);
        cpu.Regs[6] = RecordAt;
        cpu.Regs[25] = ParticleStub;
        cpu.Call(labels["Landing"]);
        Check(landingHeight == 2064 + Spyro2OrbLook.Centre && cpu.Word(RecordAt + 0x14) == 2064,
            "the landing burst uses the donor's raised centre without changing the orb's own position");
    }

    static void OrbHud()
    {
        const uint hudAt = 0x800F0000, previous = 0x80075210, maker = 0x80075300, primitive = 0x801B1000, cursor = YearOfTheDragonOrbHud.Cursor;
        const uint add = YearOfTheDragonOrbHud.AddPrimitive, read = YearOfTheDragonOrbHud.ReadDisc, busy = YearOfTheDragonOrbHud.DiscBusy;
        const uint upload = YearOfTheDragonOrbHud.LoadImage, sync = YearOfTheDragonOrbHud.DrawSync;
        var (words, labels) = YearOfTheDragonOrbHud.Program(hudAt, previous, maker, 0);
        var cpu = Load();
        cpu.Put(hudAt, words);
        cpu.Put(Base + ReleaseOverlay, C.Program(Placed, Base + ReleaseOverlay, orbFlash: labels["Flash"]).Words);
        foreach (uint stub in new[] { previous, add, read, sync }) cpu.Stubs[stub] = null;
        List<(uint X, uint Y, uint W, uint H, uint From)> uploads = [];
        cpu.Handlers[upload] = c => { uploads.Add((c.Word(c.Regs[4]) & 0xFFFF, c.Word(c.Regs[4]) >> 16, c.Word(c.Regs[4] + 4) & 0xFFFF, c.Word(c.Regs[4] + 4) >> 16, c.Regs[5])); return 0; };
        uint driveBusy = 0;
        cpu.Handlers[busy] = _ => driveBusy;
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
        cpu.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 1);
        SetBit(cpu, 36, 250);
        uint state = labels["State"], age = state, loaded = state + 20;
        uint environment = YearOfTheDragonOrbHud.SecondEnvironment;
        PutRecord(cpu, 254, 12000, 12000, 13000);
        cpu.Put(C.Spyro, new uint[] { 12000, 12000, 13144 });
        const int hold = PickupSprites.PacketBytes;
        List<(int X, int Y, int W, int H, int Page, uint Corner)> drawn = [];
        uint buffer = 0;
        void Frame(bool swap = true)
        {
            cpu.Calls.Clear();
            cpu.SetWord(cursor, primitive);
            if (swap)
                environment = environment == YearOfTheDragonOrbHud.FirstEnvironment
                    ? YearOfTheDragonOrbHud.SecondEnvironment : YearOfTheDragonOrbHud.FirstEnvironment;
            cpu.SetWord(YearOfTheDragonOrbHud.DrawEnvironment, environment);
            cpu.Call(labels["Frame"]);
            Check(cpu.Word(cursor) == primitive && cpu.Calls[0].At == previous, "the level's own frame runs first and the game's packets stay where they were");
            var packets = cpu.Calls.Where(c => c.At == add).Select(c => c.A0).ToList();
            drawn = [.. packets.Select(p => ((int)(short)cpu.Word(p + 12), (int)(short)(cpu.Word(p + 12) >> 16), (int)(cpu.Word(p + 20) & 0xFFFF), (int)(cpu.Word(p + 20) >> 16),
                (int)(cpu.Word(p + 4) & 0x1FF), cpu.Word(p + 16)))];
            if (packets.Count == 0) return;
            buffer = packets[0];
            Check(packets.SequenceEqual(Enumerable.Range(0, packets.Count).Select(i => buffer + (uint)(hold * i))) && (buffer == labels["Packets0"] || buffer == labels["Packets1"])
                && hold * packets.Count <= YearOfTheDragonOrbHud.PacketRoom && packets.All(p => cpu.Word(p) == 0x05000000 && cpu.Word(p + 4) >> 9 == 0xE1000600 >> 9 && cpu.Word(p + 8) == 0x65000000),
                "each picture is a plain sprite with its page, in the counter's own packets");
        }
        bool Shows(int count, int middle, int yaw)
        {
            string digits = count.ToString();
            bool Is(int k, int x, int y, int w, int h, PickupPictures.Place place) => drawn[k] == (x, y, w, h, place.Page, place.Corner);
            return drawn.Count == digits.Length + 2
                && Is(0, 272, middle - 3, count == 1 ? PickupPictures.OrbWordWidth : PickupPictures.WordWidth, 9, PickupPictures.Word)
                && digits.Reverse().Select((d, k) => Is(1 + k, 182 - 24 * k, middle - 6, 24, 16, PickupPictures.Digit(d - '0'))).All(b => b)
                && Is(digits.Length + 1, 214, middle - 16, 50, 31, PickupPictures.Orb((yaw & 255) >> 3));
        }
        void PickUp()
        {
            cpu.Regs[4] = RecordAt;
            cpu.Call(Labels["UpdateOrb"]);
        }

        // The pictures: when the level's load makes Sparx, once; the maker gets what its caller gave it.
        cpu.SetWord(YearOfTheDragonOrbHud.WadSector, 500);
        const uint firstBuffer = 0x80192000, secondBuffer = 0x801AE000;
        cpu.SetWord(YearOfTheDragonOrbHud.FirstEnvironment + YearOfTheDragonOrbHud.DrawingBuffer, firstBuffer);
        cpu.SetWord(YearOfTheDragonOrbHud.SecondEnvironment + YearOfTheDragonOrbHud.DrawingBuffer, secondBuffer);
        cpu.SetWord(YearOfTheDragonOrbHud.DrawEnvironment, YearOfTheDragonOrbHud.FirstEnvironment);
        cpu.SetWord(YearOfTheDragonOrbHud.WadDirectory + 8 * YearOfTheDragonOrbHud.PicturesEntry, 0x4000000);
        cpu.Stubs[maker] = 0x801234;
        void Make()
        {
            cpu.Calls.Clear(); uploads.Clear();
            (cpu.Regs[4], cpu.Regs[5], cpu.Regs[6], cpu.Regs[7]) = (0, 0x78, 0x8010AAAA, 0x8010BBBB);
            cpu.SetWord(ObjectivesCpu.Stack + 16, 77);
            cpu.Call(labels["Spawn"]);
        }
        bool Brought()
        {
            // Through the drawing buffer that is not in use, once nothing is being drawn any more.
            uint free = cpu.Word(YearOfTheDragonOrbHud.DrawEnvironment) == YearOfTheDragonOrbHud.FirstEnvironment ? secondBuffer : firstBuffer;
            var calls = cpu.Calls.Where(c => c.At is read or upload or sync).ToList();
            return calls.Select(c => c.At).SequenceEqual([sync, read, upload, sync])
                && (calls[1].A0, calls[1].A1, calls[1].A2, calls[1].A3) == (500u, free, 0x8000u, 0x4000000u)
                && uploads.SequenceEqual([(0u, 480u, 512u, 32u, free)]) && cpu.Word(loaded) == 1;
        }
        Make();
        Check(Brought() && cpu.Calls[^1] == (maker, 0u, 0x78u, 0x8010AAAAu, 0x8010BBBBu, 77u) && cpu.Regs[2] == 0x801234,
            "the level load's first object brings the pictures in, and is still made as asked");
        Make();
        Check(cpu.Calls.Count == 1 && cpu.Calls[0].At == maker, "every later object is simply made");
        // A load that made nothing: in play, when the drive is free.
        cpu.SetWord(loaded, 0); driveBusy = 1; uploads.Clear();
        Frame();
        Check(uploads.Count == 0 && cpu.Word(loaded) == 0, "while the drive is busy the pictures wait");
        driveBusy = 0;
        Frame();
        Check(Brought() && drawn.Count == 0, "then they come in, once");
        uploads.Clear();
        Frame();
        Check(uploads.Count == 0 && cpu.Calls.Count == 1, "with no orb taken the counter costs a look at its state");

        PickUp();
        Check(cpu.Word(age) == 1 && cpu.Word(state + 4) == 2 && cpu.Word(state + 8) == 1 && BitSet(cpu, Level, 254),
            "the counter starts once with the saved whole-game total, including an orb collected in another level");
        Check(cpu.Byte(state + 16) == Spyro2OrbLook.HudOpeningYaw, "a new orb starts at the donor's heading");
        Frame();
        Check(Shows(1, 228, 36), "the new pickup shows the old total and ORB while it slides in");
        uint first = buffer, shown = cpu.Word(first + 16);
        Frame(swap: false);
        Check(drawn.Count == 0 && cpu.Word(first + 16) == shown, "the renderer can still read the first counter packet when another update runs before a swap");
        Frame();
        Check(buffer != first && cpu.Word(first + 16) == shown && Shows(1, 218, 40), "the next draw uses the other buffer and leaves the preceding counter intact");
        PutRecord(cpu, 253, 12000, 12000, 13000);
        PickUp();
        Check(cpu.Word(age) == 1 && cpu.Word(state + 4) == 3 && cpu.Byte(state + 16) == 40 && BitSet(cpu, Level, 253),
            "a second collected orb restarts the counter without resetting its turn");
        int turn = 40;
        for (int tick = 1; tick < YearOfTheDragonOrbHudEnd; tick++)
        {
            Frame(); turn += Spyro2OrbLook.HudYawPerUpdate;
            int middle = tick < Spyro2OrbLook.HudSlideIn.Length ? 238 - Spyro2OrbLook.HudSlideIn[tick]
                : tick >= Spyro2OrbLook.HudSlideOutAt ? 238 - Spyro2OrbLook.HudSlideOut[tick - Spyro2OrbLook.HudSlideOutAt] : 198;
            Check(Shows(tick < Spyro2OrbLook.HudIncrementAt ? 2 : 3, middle, turn), $"update {tick}: Spyro 2's pictures where Spyro 2 has them");
            if (tick != 50) continue;
            cpu.SetWord(YearOfTheDragonFlyIn.Paused, 1);
            Frame();
            Check(cpu.Word(age) == 51 && cpu.Byte(state + 16) == (turn & 255) && drawn.Count == 0, "the regular frame runs and the counter waits while the game is paused");
            cpu.SetWord(YearOfTheDragonFlyIn.Paused, 0);
        }
        Frame();
        Check(cpu.Word(age) == 0 && drawn.Count == 0, "the counter retires at the donor's end tick");
        for (int count = 0; count <= 180; count++)
        {
            cpu.SetWord(age, 60); cpu.SetWord(state + 4, (uint)count); cpu.SetWord(state + 8, 1); cpu.SetByte(state + 16, 0);
            Frame();
            Check(Shows(count, 198, 4), $"{count}: its own digits");
        }
        cpu.SetWord(age, 1);
        cpu.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 2);
        Frame();
        Check(cpu.Word(age) == 0 && drawn.Count == 0, "the counter does not follow Spyro into a different area");
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, 3); cpu.SetWord(loaded, 0); cpu.SetWord(age, 1); uploads.Clear();
        Frame();
        Check(cpu.Word(age) == 0 && uploads.Count == 0, "nor into a load, where the drive is left to the game");

        const int overlayBytes = 2 * C.Sector, hook = YearOfTheDragonFlyIn.FrameHookOffset, spawn = YearOfTheDragonNewWorld.SpawnWord;
        byte[] original = new byte[overlayBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(original.AsSpan(hook), previous);
        BinaryPrimitives.WriteUInt32LittleEndian(original.AsSpan(spawn), maker);
        var (packed, flash) = YearOfTheDragonOrbHud.AddToOverlay(original, 0);
        byte[] unpacked = YearOfTheDragonOrbHud.Strip(packed, out bool hasHud);
        Check(packed.Length == original.Length + C.Sector && flash >= Base + overlayBytes
            && BinaryPrimitives.ReadUInt32LittleEndian(packed.AsSpan(hook)) == Base + overlayBytes + 12
            && BinaryPrimitives.ReadUInt32LittleEndian(packed.AsSpan(spawn)) > Base + overlayBytes
            && hasHud && unpacked.SequenceEqual(original), "the counter fits in one sector, and taken off it leaves the level's own frame and object maker");
        Check(YearOfTheDragonOrbHud.Strip(original, out bool none) == original && !none, "a level without it stays as it is");
    }

    const int YearOfTheDragonOrbHudEnd = Spyro2OrbLook.HudDuration;

    static void CompactRescueHud()
    {
        const uint drawSync = 0x8005A2FC, drawDigit = 0x8002E994, submit = 0x8004E77C;
        const uint cursor = 0x8006C744, liveCursor = 0x80170000, previousFrame = 0x80075210;
        uint draw = YearOfTheDragonCompactRescueHud.Draw;
        byte[] art = Enumerable.Repeat(new byte[] { 0, 0, 8, 0, 0, 8, 118, 23 }, 48).SelectMany(face => face).ToArray();
        byte[] stock = SyntheticOverlay(out uint tail, endOffset: 0x8A40);
        BinaryPrimitives.WriteUInt32LittleEndian(stock.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), previousFrame);
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = 0x2FE };
        byte[] overlay = C.AddToOverlay(stock, "Test", Placed, classes, rescueCamera: true, compactVoice: true,
            compactHud: true, localDeparture: 100);
        int start = overlay.Length - C.BlockBytes(Placed);
        var (cameraAndSpeech, _, _, _, _) = YearOfTheDragonRescueCamera.AddToOverlay(stock, localDeparture: 100,
            compactVoice: true, compactHud: true);
        Check(start == stock.Length + C.Sector && YearOfTheDragonRescueCamera.CompactHud(overlay, start)
            && YearOfTheDragonRescueCamera.ReadLocalDeparture(overlay, start) == 100
            && YearOfTheDragonRescueCamera.Strip(cameraAndSpeech, cameraAndSpeech.Length, true).SequenceEqual(stock)
            && C.Read(overlay).SequenceEqual(Placed), "the shared HUD keeps the compact overlay and its relocated objective table intact");

        const string title = "RESCUED NESTOR";
        uint[] shared = YearOfTheDragonCompactRescueHud.Program(title, art);
        Check(shared.Length * 4 <= C.Sector, "the full compact title, counter and GPU packets fit in the shared boot reserve");
        var (_, _, labels, _, _) = YearOfTheDragonRescueCamera.CompactProgram(tail, Base + (uint)stock.Length, previousFrame, 100, hud: true);
        var (basicCamera, _, _, _, _) = YearOfTheDragonRescueCamera.CompactProgram(tail, Base + (uint)stock.Length, previousFrame, 100);
        byte[] tight = SyntheticOverlay(out _, endOffset: stock.Length - basicCamera.Length * 4);
        Check(YearOfTheDragonRescueCamera.CompactStorageBytes(tight) == C.Sector
            && YearOfTheDragonRescueCamera.CompactStorageBytes(tight, hud: true) == 2 * C.Sector,
            "the older compact scene can keep full speech when only its smaller frame hook fits");
        uint voice = labels["RescueVoiceData"], count = C.CountAddress(Base + (uint)start);
        var cpu = Load();
        cpu.Put(Base, overlay);
        cpu.Put(draw - 4, shared);
        cpu.SetWord(cursor, liveCursor);
        cpu.SetWord(cursor + 4, liveCursor + 4);
        cpu.SetWord(voice, RecordAt);
        cpu.SetWord(C.Bits + 32 + 28, 0xC0000000); // one dragon and one orb
        cpu.SetWord(C.Bits + 28, 0x80000000); // a dragon in another level
        cpu.Stubs[drawSync] = null;
        cpu.Stubs[YearOfTheDragonFlyIn.DrawCentred] = null;
        cpu.Stubs[submit] = null;
        uint digitPacket = 0;
        cpu.Handlers[drawDigit] = c =>
        {
            digitPacket = c.Word(cursor);
            for (uint off = 8; off <= 32; off += 8) c.SetWord(digitPacket + off, 0x000A0007);
            c.SetWord(digitPacket + 40, 0x12345678);
            c.SetWord(cursor, digitPacket + 40);
            return 0;
        };

        void DrawFrame()
        {
            cpu.Calls.Clear();
            cpu.Regs[4] = voice;
            cpu.Regs[5] = count;
            cpu.Call(draw);
        }

        DrawFrame();
        Check(cpu.Calls.Select(c => c.At).SequenceEqual(new uint[] { drawSync, YearOfTheDragonFlyIn.DrawCentred })
            && cpu.Text(cpu.Calls[1].A0) == title && cpu.Word(cursor) == liveCursor && cpu.Word(cursor + 4) == liveCursor + 4,
            "the opening title waits for GPU retirement and restores the host primitive cursor and limit");

        cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, 0);
        cpu.SetWord(voice + DragonRescueVoiceRuntime.Exit, DragonRescueCounter.IncrementTick - 1);
        DrawFrame();
        uint icon = cpu.Calls.Single(c => c.At == submit).A0;
        uint iconY = cpu.Word(icon + 8) >> 16;
        Check(cpu.Calls[0].At == drawSync && cpu.Text(cpu.Calls.Single(c => c.At == drawDigit).A0) == "1",
            "the compact counter shows the previous dragon total at the beginning of its roll");
        cpu.SetWord(voice + DragonRescueVoiceRuntime.Exit, DragonRescueCounter.IncrementTick);
        DrawFrame();
        Check(cpu.Text(cpu.Calls.Single(c => c.At == drawDigit).A0) == "2" && cpu.Word(cursor) == liveCursor
            && cpu.Word(digitPacket + 40) == 0x12345678, "the compact counter rolls to the whole-game total and transforms exactly four digit vertices");

        cpu.SetWord(voice + DragonRescueVoiceRuntime.Exit, DragonRescueCounter.EndTick - 3);
        DrawFrame();
        Check(cpu.Word(icon + 8) >> 16 == unchecked((ushort)(iconY - 39)), "the shared icon rises with the departing count");
        cpu.SetWord(voice + DragonRescueVoiceRuntime.Ride, 1);
        DrawFrame();
        Check(cpu.Calls.Count == 0, "a host ride keeps the HUD out of the new camera view");
    }

    static void CompactMovingActor()
    {
        const uint active = 0x8006E868, enemy = RecordAt + 0x58, hit = 0x80141000;
        byte[] stock = SyntheticOverlay(out uint tail, endOffset: 0x8A40);
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = 53 };
        byte[] Install(YotdObjectivePlaced[] placed, bool sight) => C.AddToOverlay(stock, "Test", placed, classes,
            rescueCamera: true, compactVoice: true, compactHud: true, compactShots: true, rescueActorSight: sight);

        var placed = Enumerable.Range(0, 64).Select(i => new YotdObjectivePlaced(i % 37, i / 37,
            YotdObjectiveKind.Dragon)).ToArray();
        byte[] installed = Install(placed, true);
        int objectives = installed.Length - C.BlockBytes(placed);
        Check(installed.Length == Install(placed, false).Length && C.Read(installed).SequenceEqual(placed)
            && YearOfTheDragonRescueCamera.CompactHud(installed, objectives)
            && YearOfTheDragonRescueCamera.HasActorSight(installed, objectives),
            "the sight check shares existing campaign space and preserves the full progress table and rescue HUD");
        byte[] sparse = Install(Placed, true);
        Check(sparse.SequenceEqual(Install(Placed, false))
            && !YearOfTheDragonRescueCamera.HasActorSight(sparse, sparse.Length - C.BlockBytes(Placed)),
            "a small objective block preserves the original compact scene if the sight check cannot fit");

        var code = YearOfTheDragonRescueCamera.CompactProgram(tail, Base + (uint)stock.Length + C.Sector, 0,
            hud: true, shots: true, actorAt: Base + (uint)(objectives + C.CompactActorOffset(placed)), sparx: false);
        var cpu = Load();
        cpu.Put(Base, installed);
        uint camera = code.Labels["RescueCameraData"], voice = code.Labels["RescueVoiceData"];
        cpu.SetWord(camera, RecordAt);
        cpu.SetWord(camera + 100, FixedDragonRescueCamera.AdultModel);
        cpu.SetWord(voice, RecordAt);
        cpu.Put(camera + 4, [3200u, 3200, 1500]);
        cpu.Put(camera + 28, [300u, 0, 210]);
        cpu.Put(RecordAt + 0x0C, [5600u, 3200, 800]);
        Spyro(cpu, 5370, 3200, 900);
        cpu.SetByte(RecordAt + 0x46, 128);
        byte[] sine = new byte[320 * 2];
        for (int i = 0; i < 320; i++)
            BinaryPrimitives.WriteInt16LittleEndian(sine.AsSpan(2 * i), (short)Math.Round(4096 * Math.Sin(i * Math.Tau / 256)));
        cpu.Put(0x80065978, sine);
        cpu.SetWord(active, enemy);
        cpu.SetWord(enemy + 8, hit);
        cpu.SetByte(enemy + 0x4C, 32);
        cpu.Put(hit + 4, [0x01A90301u, 0x02980080]);
        cpu.Stubs[0x8001837C] = 0;
        cpu.Stubs[YearOfTheDragonRescueCamera.Angle] = 0;
        cpu.Stubs[YearOfTheDragonRescueCamera.HorizontalLength] = 800;

        int Side(int tick, uint x, uint y, uint z)
        {
            cpu.Put(enemy + 0x0C, [x, y, z]);
            cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, (uint)tick);
            cpu.Call(code.Labels["RescueConversationTravel"]);
            return unchecked((int)cpu.Word(cpu.Regs[2] + 4));
        }

        int clearSide = Side(384, 3500, 6000, 2200);
        int blockedSide = Side(392, 3500, 2310, 2200);
        Check(clearSide < 0 && blockedSide > 0 && Side(400, 3500, 6000, 2200) == blockedSide
            && 3200 + unchecked((int)cpu.Word(cpu.Regs[2])) < 5600,
            "the compact camera changes sides and keeps both close-ups in front of the speaker");
        cpu.SetWord(voice, 0);
        cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.FinishAt - 8);
        Side(0, 3500, 6000, 2200);
        Check(cpu.Regs[2] != camera + 28,
            "the compact wide view continues after the crystal breaks when there is no dialogue");
    }

    static void CompactAnimatedActor()
    {
        const uint active = 0x8006E868, enemy = RecordAt + 0x58, hit = 0x80141000;
        const uint eye = 0x80142000, focus = eye + 12;
        byte[] stock = SyntheticOverlay(out uint tail, endOffset: 0x8A40);
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = 53 };
        byte[] bounds =
        [
            67, 0, 1, 0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0,
            0xFF, 0xFF, 0, 0,
        ];
        (int X, int Y, int Z)[] pose = [(0, -128, 0), (0, 128, 0), (0, 128, -2304), (0, -128, -2304),
            (0, -1024, -1024), (0, 1024, -1024), (0, 1024, -1216), (0, -1024, -1216)];
        var mesh = new YotdAnimation(0, [pose], [new([0, 1, 2, 3], [], true, null), new([4, 5, 6, 7], [], true, null)], []);
        Check(YearOfTheDragonActorBounds.WriteBands(mesh, bounds.AsSpan(4, 18)),
            "the animation's narrow body and wide middle are encoded in three height bands");
        var placed = Enumerable.Range(0, 64).Select(i => new YotdObjectivePlaced(i % 37, i / 37, YotdObjectiveKind.Dragon)).ToArray();
        byte[] installed = C.AddToOverlay(stock, "Test", placed, classes,
            rescueCamera: true, compactVoice: true, compactHud: true, compactShots: true, rescueActorSight: true, actorBounds: bounds);
        int objectives = installed.Length - C.BlockBytes(placed);
        Check(C.ReadActorBounds(installed, objectives).SequenceEqual(bounds) && C.Read(installed).SequenceEqual(placed),
            "the compact camera stores the shapes alongside the full objective table");
        var code = YearOfTheDragonRescueCamera.CompactProgram(tail, Base + (uint)stock.Length + C.Sector, 0,
            hud: true, shots: true, actorAt: Base + (uint)(objectives + C.CompactActorOffset(placed, bounds.Length)),
            actorBounds: bounds, sparx: false);
        var cpu = Load();
        cpu.Put(Base, installed);
        cpu.SetWord(active, enemy);
        cpu.SetWord(enemy + 8, hit);
        cpu.SetByte(enemy + 0x36, 67);
        cpu.SetByte(enemy + 0x4C, 32);
        cpu.Put(enemy + 0x0C, [4200u, 4200, 1000]);
        cpu.Put(hit + 4, [0x01A90301u, 0x02980080]);
        byte[] sine = new byte[320 * 2];
        for (int i = 0; i < 320; i++)
            BinaryPrimitives.WriteInt16LittleEndian(sine.AsSpan(2 * i), (short)Math.Round(4096 * Math.Sin(i * Math.Tau / 256)));
        cpu.Put(0x80065978, sine);
        bool Blocks(uint from, uint to, uint height, byte heading = 0)
        {
            cpu.SetByte(enemy + 0x46, heading);
            cpu.Put(eye, [from, 5000u, height]);
            cpu.Put(focus, [to, 5000u, height]);
            cpu.Regs[4] = eye;
            cpu.Regs[5] = focus;
            cpu.Regs[6] = RecordAt;
            cpu.Call(code.Labels["RescueActorSight"]);
            return cpu.Regs[2] != 0;
        }
        Check(Blocks(2200, 6200, 2100) && Blocks(6200, 2200, 2100),
            "the segment hits a visible arm beyond the physical capsule in both directions");
        Check(!Blocks(2200, 6200, 3000) && !Blocks(2200, 3200, 2100) && !Blocks(2200, 6200, 2100, 64),
            "the sight test respects height, segment length and the actor's yaw");

        uint camera = code.Labels["RescueCameraData"], voice = code.Labels["RescueVoiceData"];
        uint shots = code.Labels["RescueConversationTravel"];
        const uint ray = 0x8001837C;
        cpu.Stubs[YearOfTheDragonRescueCamera.Angle] = 0;
        cpu.Stubs[YearOfTheDragonRescueCamera.HorizontalLength] = 800;
        void BeginPortrait()
        {
            cpu.Put(Base, installed);
            cpu.SetWord(camera, RecordAt);
            cpu.SetWord(camera + 100, FixedDragonRescueCamera.AdultModel);
            cpu.SetWord(voice, RecordAt);
            cpu.Put(camera + 4, [3200u, 3200, 1500]);
            cpu.Put(camera + 28, [300u, 0, 210]);
            cpu.Put(RecordAt + 0x0C, [5600u, 3200, 800]);
            Spyro(cpu, 5370, 3200, 900);
            cpu.SetByte(RecordAt + 0x46, 128);
            cpu.SetByte(enemy + 0x46, 0);
        }
        (int X, int Y, int Z) Shot(uint age, uint enemyY)
        {
            cpu.Put(enemy + 0x0C, [4200u, enemyY, 1550]);
            cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, age);
            cpu.Call(shots);
            uint delta = cpu.Regs[2];
            return (3200 + unchecked((int)cpu.Word(delta)), 3200 + unchecked((int)cpu.Word(delta + 4)),
                1500 + unchecked((int)cpu.Word(delta + 8)));
        }
        cpu.Handlers[ray] = _ => 0;
        BeginPortrait();
        var initial = Shot(384, 6000);
        var raised = Shot(386, 3300);
        Check(initial.Y < 3200 && initial.Z == 2520 && raised.Y > 4600 && raised.Z == 3552 &&
            Shot(388, 3300) == raised,
            "an arm entering the held close-up takes the raised opposite angle directly and holds it");
        cpu.Handlers[ray] = c => Math.Max(c.Word(c.Regs[4] + 8), c.Word(c.Regs[5] + 8)) >= 3440 ? 1u : 0u;
        BeginPortrait();
        Shot(384, 6000);
        var lower = Shot(386, 3300);
        Check(lower.Z == 2520 && lower.Y > 3200,
            "blocking the raised views with terrain still permits the clear lower close-up");
    }

    /// <summary>Spyro turns to the dragon he freed from the rescue's camera (SceneFacing, 2026-12-06): the old short rescue
    /// (caption, no speech) never turned him, so a charge that carried him past the crystal left the dragon behind him.</summary>
    static void ShortRescueTurn(bool spoken)
    {
        const uint previousFrame = 0x80075210, model = 0x80108000, queue = 0x8004F9E4;
        const uint view = YearOfTheDragonFlyIn.Camera, heading = 0x8007046C, copy = 0x800704AC, target = 0x800704B4;
        const int dragonClass = 727;
        string kind = spoken ? "the spoken rescue" : "the short rescue";
        byte[] stock = SyntheticOverlay(out _, endOffset: 0x89C0);
        BinaryPrimitives.WriteUInt32LittleEndian(stock.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), previousFrame);
        const string caption = "RESCUED TEST";
        var scene = YearOfTheDragonRescueCamera.Program(Base + (uint)stock.Length, previousFrame, caption, voiced: spoken).Labels;
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = dragonClass };
        byte[] installed = C.AddToOverlay(stock, "Short rescue", Placed, classes, rescueCamera: true, rescueCaption: caption, voiced: spoken);
        var objectives = C.Program(Placed, Base + (uint)(installed.Length - C.BlockBytes(Placed))).Labels;
        ObjectivesCpu Start()
        {
            var cpu = Load();
            cpu.Put(Base, installed);
            cpu.Stubs[previousFrame] = null;
            cpu.Stubs[queue] = null;
            cpu.Handlers[YearOfTheDragonRescueCamera.Angle] = m =>
            {
                int steps = m.Regs[6] == 1 ? 4096 : 256;
                return (uint)(int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * steps / (2 * Math.PI)) & (uint)(steps - 1);
            };
            cpu.Stubs[YearOfTheDragonRescueCamera.HorizontalLength] = 4000;
            cpu.Stubs[0x8001837C] = 0;
            cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
            cpu.SetWord(view + 0x50, spoken ? 2u : 1u);
            cpu.Put(view + 0x2C, [31826u, 60012, 18865]);
            PutRecord(cpu, 255, 33536, 60160, 18034);
            cpu.SetByte(RecordAt + 0x36, unchecked((byte)dragonClass));
            cpu.SetByte(RecordAt + 0x37, (byte)(dragonClass >> 8));
            cpu.SetWord(C.ModelTable + 4 * dragonClass, model);
            cpu.SetWord(model, 2);
            Spyro(cpu, 33582, 60158, 18390);
            cpu.Regs[4] = RecordAt;
            cpu.Call(objectives["UpdateDragon"]);
            // The short rescue claims the view when the crystal breaks (the spoken one already on the charge).
            cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt - 1);
            cpu.Regs[4] = RecordAt;
            cpu.Call(objectives["UpdateDragon"]);
            Check(cpu.Word(scene["RescueCameraData"]) == RecordAt, $"{kind}: the crystal break takes the camera");
            // The charge carries Spyro 800 past the crystal, still facing the way he ran (+x).
            Spyro(cpu, 34400, 60160, 18390);
            cpu.SetByte(C.Spyro + 0x0E, 0);
            cpu.SetWord(heading, 0);
            cpu.SetWord(copy, 0);
            cpu.SetByte(RecordAt + 0x46, 99);
            cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt + 4);
            return cpu;
        }
        var steering = Start();
        steering.SetWord(target, 4608);
        steering.Call(scene["RescueFrame"]);
        Check(steering.Word(heading) == 0 && steering.Byte(RecordAt + 0x46) == 99, $"{kind}: a Spyro the stick steers keeps his heading");
        var idle = Start();
        idle.Call(scene["RescueFrame"]);
        Check(idle.Word(heading) == 3072 && idle.Word(copy) == 3072 && idle.Byte(C.Spyro + 0x0E) == 192,
            $"{kind}: a Spyro standing still past the crystal starts turning back toward the dragon");
        Check(idle.Byte(RecordAt + 0x46) == 0, $"{kind}: the dragon turns to face Spyro where he stopped");
        for (int i = 0; i < 10; i++) idle.Call(scene["RescueFrame"]);
        Check(idle.Word(heading) is >= 2048 and <= 2051, $"{kind}: Spyro ends facing the dragon");
    }

    /// <summary>Spyro stands off from the dragon he frees (2026-12-21): the crystal is touched where he is already partly in it, and
    /// his run carried him on through it and between the dragon's feet.</summary>
    /// <summary>A power shrine and dragonfly eggs in one level: each remembers itself in a bit of its own.</summary>
    static void ShrineBesideDragonflyEggs()
    {
        var level = YearOfTheDragonLevels.All[1];
        const int shrineClass = 0x3F3;
        var main = new YotdEdits().For(new YearOfTheDragonArea(level, 0));
        YotdPowers.Add(main, new(PowerKind.Superflame, true, 0, 0, new()), new(1200, 2200, 360));
        string kind = YotdPowers.Shrine.Key;
        int Bit(params int[] eggs)
        {
            var written = new YotdLevelWriteResult(level, WriteFree.Level(level, YearOfTheDragonAreas.SubAreaCount(level)), [], 0, 0, 0, 0)
            {
                Foreign = new YotdForeignReport([new(kind, "Shrine", shrineClass, 0, "", 0, [], 1)], 1, 0, 0, 0, 0, []),
                DragonflyBits = eggs,
            };
            var powers = new YotdPowersBuild();
            powers.Level(level, written, [main]);
            return powers.Placed.Single().Bit;
        }
        // A level with no memory left for the program: which may go without it.
        bool[] Without(PowerKind shrine)
        {
            var edits = new YotdAreaEdits { Level = level.Index, Area = 0 };
            YotdPowers.Add(edits, new(shrine, true, 0, 0, new()), new(1200, 2200, 360));
            var build = new YotdPowersBuild();
            build.Level(level, new YotdLevelWriteResult(level, WriteFree.Level(level, YearOfTheDragonAreas.SubAreaCount(level)), [], 0, 0, 0, 0)
            { Foreign = new YotdForeignReport([new(kind, "Shrine", shrineClass, 0, "", 0, [], 1)], 1, 0, 0, 0, 0, []) }, [edits]);
            return [build.MayGoWithout(level.Index), build.MayGoWithout(level.Index + 1)];
        }
        Check(Without(PowerKind.Invincibility) is [false, true] && Without(PowerKind.Superflame) is [false, false] && new YotdPowersBuild().MayGoWithout(1),
            "a full level goes without the power-ups' code, but not while a shrine gives superflame for good");
        int alone = Bit();
        Check(alone == 255 && Bit(255, 254) == 253, "a power shrine keeps off the bits of the level's dragonfly eggs");
    }

    static void StandOff()
    {
        const int dragonClass = 727, orbClass = 742;
        byte[] stock = SyntheticOverlay(out _, endOffset: 0x89C0);
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = dragonClass, [YotdObjectiveKind.Orb] = orbClass };
        int asked = -1;
        byte[] plain = C.AddToOverlay(stock, "Stand-off", Placed, classes);
        byte[] shared = C.AddToOverlay(stock, "Stand-off", Placed, classes, standOff: true, needResidentStandOff: at => asked = at);
        int start = plain.Length - C.BlockBytes(Placed);
        Check(shared.Length == plain.Length && C.Read(shared).SequenceEqual(Placed) && !C.StandsOff(plain, start),
            "the stand-off needs no more room in a level, whose dragons and orbs still read back");
        // A level with room of its own keeps the routine there; the others call the one in the shared sector.
        bool own = C.StandsOff(shared, start);
        Check(own != (asked >= 0), "the routine is in the level's own space, or the shared one is asked for");
        const uint resident = 0x801FF660;
        if (!own) C.StandOffFirst(shared, asked, resident);
        Check(C.StandsOff(shared, start) && C.ReadBlock(shared)?.Start == start, "the dragon's update goes through the stand-off and still reads as the program");
        byte[] stripped = YearOfTheDragonRescueCamera.Strip(shared, start, true);
        Check(own ? stripped.AsSpan(0, stock.Length).SequenceEqual(stock) : true, "taking the program out leaves the level's code as it was");

        ObjectivesCpu Setup(byte[] overlay, int cls, int state, int dx, int dy, Func<int, int, (int Z, int Kind)?> floor)
        {
            var cpu = Load();
            cpu.Put(Base, overlay);
            cpu.Put(resident, YearOfTheDragonStandOff.Words(resident));
            cpu.SetWord(C.WadSizes + 16 * Level, (uint)overlay.Length);
            PutRecord(cpu, 255, 40000, 30000, 8000);
            cpu.SetByte(RecordAt + 0x36, unchecked((byte)cls)); cpu.SetByte(RecordAt + 0x37, (byte)(cls >> 8));
            cpu.SetByte(RecordAt + 0x48, (byte)state);
            Spyro(cpu, 40000 + dx, 30000 + dy, 8356);
            cpu.SetWord(0x800704B4, 4608); cpu.SetWord(0x800704B8, 9000);
            cpu.Handlers[0x8004EE0C] = m => (uint)Math.Sqrt(Math.Pow((int)m.Word(m.Regs[4]), 2) + Math.Pow((int)m.Word(m.Regs[4] + 4), 2));
            cpu.Handlers[0x8001A36C] = m =>
            {
                int z = (int)m.Word(m.Regs[4] + 8);
                if (floor((int)m.Word(m.Regs[4]) - 40000, (int)m.Word(m.Regs[4] + 4) - 30000) is not { } f || f.Z > z || f.Z < z - (int)m.Regs[5]) return 0;
                m.SetWord(0x80071A04, (uint)f.Kind);
                return (uint)f.Z;
            };
            return cpu;
        }
        static (int Z, int Kind)? Flat(int x, int y) => (8000, 0xFF);
        static double Off(ObjectivesCpu cpu) => Math.Sqrt(Math.Pow((int)cpu.Word(C.Spyro) - 40000, 2) + Math.Pow((int)cpu.Word(C.Spyro + 4) - 30000, 2));
        var labels = C.Program(Placed, Base + (uint)start).Labels;
        void Frame(ObjectivesCpu cpu, string kind = "UpdateDragon") { cpu.Regs[4] = RecordAt; cpu.Call(labels[kind]); }

        // Out of a scene the update does just what it does without the stand-off: Spyro far off, touching, and with the bit saved.
        foreach (var (what, dx, saved) in new[] { ("far off", 3000, false), ("touching it", 300, false), ("saved", 300, true) })
        {
            var one = Setup(plain, dragonClass, 0, dx, 0, Flat); var two = Setup(shared, dragonClass, 0, dx, 0, Flat);
            uint bits = C.Bits + 32 * Level + 4 * (255 / 32);
            if (saved) { one.SetWord(bits, 0x80000000); two.SetWord(bits, 0x80000000); }
            Frame(one); Frame(two);
            bool same = Enumerable.Range(0, 0x58).All(k => one.Byte(RecordAt + (uint)k) == two.Byte(RecordAt + (uint)k)) && one.Word(bits) == two.Word(bits);
            Check(same && Off(two) == dx && two.Regs[29] == one.Regs[29], $"a dragon {what} updates as it did before");
        }
        var orb = Setup(shared, orbClass, DragonRescueAppearance.State + 1, 300, 0, Flat);
        Frame(orb, "UpdateOrb");
        Check(Off(orb) == 300, "an orb's update doesn't go through the stand-off");

        int scene = DragonRescueAppearance.State + 1;
        void Hold(ObjectivesCpu cpu, int frames) { for (int i = 0; i < frames; i++) { cpu.SetByte(RecordAt + 0x48, (byte)scene); Frame(cpu); } }
        var freed = Setup(shared, dragonClass, scene, -380, 170, Flat);
        Hold(freed, 1);
        Check(freed.Word(0x800704B4) == 0 && freed.Word(0x800704B8) == 0 && Off(freed) > 420, "Spyro's run no longer carries him into the crystal");
        Hold(freed, 25);
        Check(Off(freed) >= SceneFacing.DragonMark - 34 && Off(freed) <= SceneFacing.DragonMark, $"Spyro steps back to his mark ({Off(freed):0} of {SceneFacing.DragonMark})");
        var ledge = Setup(shared, dragonClass, scene, -400, 0, (x, y) => x < -700 ? null : (8000, 0xFF));
        Hold(ledge, 30);
        Check(Off(ledge) is > 400 and < 700, $"Spyro stops short of an edge ({Off(ledge):0} of 700)");
        var lava = Setup(shared, dragonClass, scene, -400, 0, (x, y) => (8000, x < -600 ? 3 : 0xFF));
        Hold(lava, 30);
        Check(Off(lava) < 600, "never onto ground that is not plain (water, lava)");
        var square = Setup(shared, dragonClass, scene, -400, 0, (x, y) => (8000, 0x3F));
        Hold(square, 30);
        Check(Off(square) >= SceneFacing.DragonMark - 34, $"plain ground without the two flag bits is plain too, as Sunny Villa's square ({Off(square):0})");
        var step = Setup(shared, dragonClass, scene, -400, 0, (x, y) => (x < -600 ? 8600 : 8000, 0xFF));
        Hold(step, 30);
        Check(Off(step) < 600, "nor into a higher step");
    }

    static void ChargingRescueOpening(bool compact)
    {
        const uint previousFrame = 0x80075210, model = 0x80108000, queue = 0x8004F9E4;
        const uint view = YearOfTheDragonFlyIn.Camera, flag = YearOfTheDragonRescueCamera.FixedFlag;
        const uint pose = YearOfTheDragonRescueCamera.FixedPose;
        const int dragonClass = 727;
        byte[] stock = SyntheticOverlay(out uint tail, endOffset: 0x89C0);
        BinaryPrimitives.WriteUInt32LittleEndian(stock.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), previousFrame);
        uint speech = Base + (uint)stock.Length + C.Sector;
        const string caption = "RESCUED TEST";
        var scene = compact ? YearOfTheDragonRescueCamera.CompactProgram(tail, speech, previousFrame, shots: true).Labels
            : YearOfTheDragonRescueCamera.Program(Base + (uint)stock.Length, previousFrame, caption, voiced: true).Labels;
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = dragonClass };
        byte[] installed = C.AddToOverlay(stock, "Charged rescue", Placed, classes,
            rescueCamera: true, rescueCaption: caption, voiced: !compact, compactVoice: compact, compactShots: compact);
        var objectives = C.Program(Placed, Base + (uint)(installed.Length - C.BlockBytes(Placed))).Labels;
        var cpu = Load();
        cpu.Put(Base, installed);
        cpu.Stubs[previousFrame] = null;
        cpu.Stubs[queue] = null;
        cpu.Stubs[YearOfTheDragonRescueCamera.Angle] = 0;
        cpu.Stubs[YearOfTheDragonRescueCamera.HorizontalLength] = 4000;
        cpu.Stubs[0x8001837C] = 0;
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
        uint owner = scene["RescueCameraData"], voice = scene["RescueVoiceData"];
        cpu.SetWord(view + 0x50, 2);
        cpu.Put(view + 0x2C, [31826u, 60012, 18865]);
        cpu.SetWord(pose, 0x12345678);
        byte[] sine = new byte[320 * 2];
        for (int i = 0; i < 320; i++)
            BinaryPrimitives.WriteInt16LittleEndian(sine.AsSpan(2 * i), (short)Math.Round(4096 * Math.Sin(i * Math.Tau / 256)));
        cpu.Put(0x80065978, sine);
        PutRecord(cpu, 255, 33536, 60160, 18034);
        cpu.SetByte(RecordAt + 0x36, unchecked((byte)dragonClass));
        cpu.SetByte(RecordAt + 0x37, (byte)(dragonClass >> 8));
        cpu.SetWord(C.ModelTable + 4 * dragonClass, model);
        cpu.SetWord(model, 2);
        cpu.SetWord(model + 0x40, model + 0x80);
        cpu.SetByte(model + 0x80, DragonRescueAppearance.FullDialogueFrameCount);
        Spyro(cpu, 33582, 60158, 18390);
        cpu.Regs[4] = RecordAt;
        cpu.Call(objectives["UpdateDragon"]);
        Check(BitSet(cpu, Level, 255) && cpu.Word(owner) == RecordAt && cpu.Byte(flag) == 1
            && cpu.Word(voice) == 0 && cpu.Calls.All(c => c.At != queue)
            && Math.Abs((int)cpu.Word(pose) - 33536) + Math.Abs((int)cpu.Word(pose + 4) - 60160) > 2304,
            "charging into a crystal takes a clear opening camera before the first speaking frame");
        Spyro(cpu, 35050, 60154, 18344);
        cpu.SetWord(view + 0x50, 6);
        cpu.Call(scene["RescueFrame"]);
        Check(cpu.Word(owner) == RecordAt && cpu.Byte(flag) == 1,
            "the opening shot stays fixed through the measured charge follow-through");
        const uint voiceStart = 324574, voiceEnd = voiceStart + 3148;
        cpu.Put(scene["RescueVoiceAddress"] + 8, [voiceStart, voiceEnd]);
        cpu.SetWord(0x8006E594, 1);
        cpu.SetByte(C.Spyro + 0x0E, 9);
        cpu.SetWord(0x8007046C, 144);
        cpu.SetWord(0x800704AC, 144);
        cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt - 1);
        cpu.Regs[4] = RecordAt;
        cpu.Call(objectives["UpdateDragon"]);
        Check(cpu.Word(owner) == RecordAt && cpu.Word(voice) == RecordAt
            && cpu.Calls.Single(c => c.At == queue) is { A0: voiceStart, A1: voiceEnd },
            "the original speech begins at the crystal break while the opening view stays owned");
        Check(cpu.Byte(C.Spyro + 0x0E) == 128 && cpu.Word(0x8007046C) == 2048 && cpu.Word(0x800704AC) == 2048,
            "both rescue sizes turn an idle Spyro toward the dragon when the charged approach ends past it");
        cpu.SetWord(view + 0x50, 9);
        cpu.Call(scene["RescueFrame"]);
        Check(cpu.Word(owner) == 0 && cpu.Byte(flag) == 0 && cpu.Word(pose) == 0x12345678,
            "a native scripted camera takes back the charged rescue's view and saved pose");

        cpu.SetWord(C.Bits + 32u * Level + 28, 0);
        cpu.SetWord(view + 0x50, 2);
        cpu.SetWord(YearOfTheDragonFlyIn.Paused, 1);
        cpu.SetByte(RecordAt + 0x48, 0);
        Spyro(cpu, 33582, 60158, 18390);
        cpu.Regs[4] = RecordAt;
        cpu.Call(objectives["UpdateDragon"]);
        Check(BitSet(cpu, Level, 255) && cpu.Word(owner) == 0 && cpu.Byte(flag) == 0,
            "a native conversation keeps its camera even when a dragon's crystal is touched");
    }

    static void AdultRescueShots()
    {
        const uint ray = 0x8001837C, rayHit = 0x800719E0;
        byte[] stock = SyntheticOverlay(out uint tail, endOffset: 0x89C0);
        uint speech = Base + (uint)stock.Length + C.Sector;
        BinaryPrimitives.WriteUInt32LittleEndian(stock.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), 0x80075210);
        var program = YearOfTheDragonRescueCamera.CompactProgram(tail, speech, 0x80075210, shots: true);
        byte[] installed = YearOfTheDragonRescueCamera.AddToOverlay(stock, compactVoice: true, compactShots: true).Overlay;
        Check(YearOfTheDragonRescueCamera.CompactShots(installed, installed.Length)
            && installed.Length == stock.Length + 2 * C.Sector
            && YearOfTheDragonRescueCamera.Strip(installed, installed.Length, true).SequenceEqual(stock),
            "camera shots and speech reuse the stock padding and strip cleanly");
        byte[] narrow = stock.ToArray();
        int originalCamera = YearOfTheDragonRescueCamera.CompactProgram(tail, speech, 0x80075210, shots: true, sparx: false).Camera.Length * 4;
        BinaryPrimitives.WriteUInt32LittleEndian(narrow.AsSpan(4), Base + (uint)(narrow.Length - originalCamera));
        byte[] narrowInstalled = YearOfTheDragonRescueCamera.AddToOverlay(narrow, compactVoice: true, compactShots: true).Overlay;
        Check(YearOfTheDragonRescueCamera.CompactStorageBytes(narrow, shots: true) == 2 * C.Sector
            && YearOfTheDragonRescueCamera.CompactShots(narrowInstalled, narrowInstalled.Length)
            && YearOfTheDragonRescueCamera.Strip(narrowInstalled, narrowInstalled.Length, true).SequenceEqual(narrow),
            "stock padding that fits the original camera preserves every rescue shot within the same two sectors");
        byte[] tighter = SyntheticOverlay(out _, endOffset: 0x8A40);
        byte[] tighterInstalled = YearOfTheDragonRescueCamera.AddToOverlay(tighter, compactVoice: true, compactShots: true).Overlay;
        Check(tighterInstalled.Length == tighter.Length + 2 * C.Sector
            && YearOfTheDragonRescueCamera.CompactShots(tighterInstalled, tighterInstalled.Length),
            "the quiet camera still fits the existing compact shot budget when the follower mask cannot fit");
        var cpu = Load();
        cpu.Put(Base, installed);
        uint state = program.Labels["RescueShotState"], camera = program.Labels["RescueCameraData"];
        uint voice = program.Labels["RescueVoiceData"], shots = program.Labels["RescueConversationTravel"];
        const uint model = 0x80108000, soundStart = 324574, queue = 0x8004F9E4, mode = 0x8006E594, active = 0x8006E5C0;
        var playback = Load();
        playback.Put(Base, installed);
        PutRecord(playback, 255, 7000, 4000, 2000);
        Spyro(playback, 6800, 4000, 2000);
        playback.SetByte(YearOfTheDragonFlyIn.SpyroYawByte, 64);
        playback.SetWord(YearOfTheDragonFlyIn.SpyroYaw12, 1024);
        playback.SetWord(YearOfTheDragonFlyIn.SpyroYaw12b, 1024);
        playback.SetWord(C.ModelTable, model);
        playback.SetWord(model + 0x40, model + 0x80);
        byte[] expanded = DragonRescueAppearance.ExpandedCompactPoses;
        playback.SetByte(model + 0x80, (byte)DragonRescueAppearance.DialogueFrameCount(expanded));
        playback.Put(program.Labels["RescueVoiceAddress"] + 8, new[] { soundStart, soundStart + 3148 });
        playback.Stubs[queue] = null;
        playback.Stubs[YearOfTheDragonRescueCamera.Angle] = 128;
        playback.SetWord(mode, 1);
        playback.Regs[4] = RecordAt;
        playback.Call(program.Labels["RescueVoiceStart"]);
        Check(playback.Byte(YearOfTheDragonFlyIn.SpyroYawByte) == 0
            && playback.Word(YearOfTheDragonFlyIn.SpyroYaw12) == 0
            && playback.Word(YearOfTheDragonFlyIn.SpyroYaw12b) == 0,
            "the compact dialogue cut turns settled Spyro to face the speaker");
        uint keys = playback.Word(voice + 4);
        Check(playback.Calls.Single(c => c.At == queue) is { A0: soundStart }
            && playback.Byte(RecordAt + 0x46) == 128 && playback.Word(voice + 8) == DragonRescueAppearance.DialogueFrameCount(expanded)
            && keys >= speech - C.Sector && keys + expanded.Length <= speech
            && expanded.Select((key, index) => playback.Byte(keys + (uint)index) == key).All(matches => matches),
            "the expanded rescue reads the complete pose table from the camera sector");
        playback.SetWord(0x8006E5D4, soundStart);
        for (int i = 0; i < 10; i++)
        {
            playback.Regs[4] = 1;
            playback.Call(program.Labels["RescueVoiceTick"]);
        }
        Check(playback.Byte(RecordAt + 0x3C) == 0
            && playback.Word(voice + DragonRescueVoiceRuntime.SceneTick) == 0
            && playback.Word(voice + DragonRescueVoiceRuntime.CameraTick) == DragonRescueAppearance.AppearAt + 10,
            "while the voice seeks, the opening camera moves and the crystal stays visible");
        playback.SetWord(mode, 2);
        playback.Put(active, new[] { soundStart, soundStart + 5, soundStart + 3148, 31u });
        playback.Regs[4] = 1;
        playback.Call(program.Labels["RescueVoiceTick"]);
        Check(playback.Byte(RecordAt + 0x3C) == DragonRescueAppearance.Animation
            && playback.Word(voice + DragonRescueVoiceRuntime.SceneTick) == 2
            && playback.Word(voice + DragonRescueVoiceRuntime.CameraTick) == DragonRescueAppearance.AppearAt + 10,
            "the first moving pose reveals the dragon and preserves the opening camera's progress");
        playback.Put(active, new[] { soundStart, soundStart + 1375, soundStart + 3148, 31u });
        playback.Regs[4] = 1;
        playback.Call(program.Labels["RescueVoiceTick"]);
        Check(playback.Word(voice + DragonRescueVoiceRuntime.SceneTick) == 550
            && playback.Byte(RecordAt + 0x3E) == DragonRescueAppearance.ShortFrameCount + 17
            && playback.Byte(RecordAt + 0x3F) == DragonRescueAppearance.ShortFrameCount + 18
            && playback.Byte(RecordAt + 0x40) == 4,
            "the expanded rescue blends the added speech poses on the native audio clock");

        uint[] scratch = [.. Enumerable.Range(53, 14).Select(x => (uint)x)];
        cpu.Put(rayHit, scratch);
        cpu.SetWord(camera, RecordAt);
        cpu.SetWord(camera + 100, FixedDragonRescueCamera.AdultModel);
        cpu.Put(camera + 4, new uint[] { 4000, 4000, 1800, 0, 0, 4095 });
        cpu.Put(camera + 28, new uint[] { 375, 0, 210 });
        cpu.SetWord(voice, RecordAt);
        cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, DragonRescueDialogue.VoiceStartTick);
        cpu.Put(RecordAt + 0x0C, new uint[] { 7000, 4000, 2000 });
        cpu.SetByte(RecordAt + 0x46, 128);
        byte[] sine = new byte[320 * 2];
        for (int i = 0; i < 320; i++)
            BinaryPrimitives.WriteInt16LittleEndian(sine.AsSpan(2 * i), (short)Math.Round(4096 * Math.Sin(i * Math.Tau / 256)));
        cpu.Put(0x80065978, sine);
        cpu.Put(YearOfTheDragonFlyIn.Spyro, new uint[] { 6800, 4000, 2000 });
        cpu.Stubs[YearOfTheDragonRescueCamera.Angle] = 0;
        cpu.Stubs[YearOfTheDragonRescueCamera.HorizontalLength] = 4800;
        bool obstruction = false, blockViewOfSpyro = false, blockNarrowView = false, blockPortraitSide = false;
        List<(uint From, uint To)> rays = [];
        cpu.Handlers[ray] = c =>
        {
            rays.Add((c.Word(c.Regs[4]), c.Word(c.Regs[5])));
            c.Put(rayHit, new uint[14]);
            return obstruction || blockNarrowView && c.Word(c.Regs[4]) < 3500 && c.Word(c.Regs[5]) == 7000
                || blockPortraitSide && c.Word(c.Regs[4] + 4) > 4000 && c.Word(c.Regs[5]) == 7100
                || blockViewOfSpyro && c.Word(c.Regs[4] + 4) > 4000 && c.Word(c.Regs[5]) == 6800 ? 1u : 0u;
        };

        cpu.Call(shots);
        Check(cpu.Regs[2] == state + 8 && unchecked((int)cpu.Word(state + 8)) == -784
            && rays.SequenceEqual(new (uint, uint)[] { (3216, 7000), (7000, 3216), (3216, 6800), (6800, 3216) }),
            "the adult shot frames the dragon's face and tests both actors' lines of sight in both directions");
        Check(scratch.Select((v, i) => cpu.Word(rayHit + 4u * (uint)i) == v).All(ok => ok),
            "the adult shot restores all terrain-query scratch after placing a view");

        blockViewOfSpyro = true;
        rays.Clear();
        cpu.SetWord(state, 0);
        cpu.Call(shots);
        Check(cpu.Regs[2] == state + 8 && unchecked((int)cpu.Word(state + 12)) == -1567 && rays.Count == 7,
            "the opening tries the other side when the dragon is visible and Spyro is behind terrain");
        blockViewOfSpyro = false;
        blockNarrowView = true;
        rays.Clear();
        cpu.SetWord(state, 0);
        cpu.Call(shots);
        Check(cpu.Regs[2] == state + 8 && unchecked((int)cpu.Word(state + 8)) == 104 && rays.Count == 6,
            "walls on both sides of the face lead to the wider opening angle");
        blockNarrowView = false;
        blockPortraitSide = true;
        rays.Clear();
        cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, DragonRescueShots.Portrait);
        cpu.Call(shots);
        Check(cpu.Regs[2] == state + 8 && unchecked((int)cpu.Word(state + 8)) < 3000
            && unchecked((int)cpu.Word(state + 12)) < 0 && cpu.Word(state + 16) == 1920 && rays.Count == 3,
            "the compact portrait moves to the other side in front of the dragon when its first view hits terrain");
        blockPortraitSide = false;
        obstruction = true;
        rays.Clear();
        cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, DragonRescueShots.ReturnToDragon);
        cpu.Call(shots);
        cpu.Call(shots);
        Check(cpu.Regs[2] == state + 32 && rays.Count == 4,
            "a blocked return shot tries both sides before keeping the terrain-checked wide view for the rest of the cut");
        obstruction = false;
        rays.Clear();
        cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, DragonRescueShots.Reaction);
        const uint drawDistance = RecordAt + C.HideByte;
        cpu.SetByte(drawDistance, 76);
        cpu.SetByte(RecordAt + 0x48, DragonRescueVoiceRuntime.State);
        cpu.Call(shots);
        Check(cpu.Regs[2] == state + 8 && rays.SequenceEqual(new (uint, uint)[] { (8112, 6800), (6800, 8112) }),
            "the adult reaction looks back at Spyro along the approach");
        Check(cpu.Byte(drawDistance) == 0 && cpu.Byte(RecordAt + 0x48) == DragonRescueVoiceRuntime.State,
            "the successful close-up hides the speaker's mesh while the rescue keeps running");
        const uint start = 324574;
        cpu.Put(program.Labels["RescueVoiceAddress"] + 8, new[] { start, start + 3148 });
        cpu.SetWord(0x8006E594, 2);
        const uint farewell = start + DragonRescueDialogue.DepartureSector;
        cpu.SetWord(voice + DragonRescueVoiceRuntime.TailSector, farewell);
        cpu.SetWord(0x8006E5D4, farewell);
        cpu.Put(0x8006E5C0, new[] { start, start + 1500, start + 3148, 31u });
        cpu.Regs[4] = 1;
        cpu.Call(program.Labels["RescueVoiceTick"]);
        cpu.Call(shots);
        Check(cpu.Byte(drawDistance) == 76 && cpu.Word(state) == 6
            && cpu.Word(voice + DragonRescueVoiceRuntime.SceneTick) == DragonRescueShots.Reaction,
            "skipping during the close-up returns to the visible dragon while the farewell seeks");

        cpu.SetWord(voice + DragonRescueVoiceRuntime.TailSector, 0);
        cpu.SetWord(0x8006E5D4, 0);
        cpu.Put(0x8006E5C0, new[] { start, start + DragonRescueShots.ReturnToDragon * 5u / 2, start + 3148, 31u });
        cpu.Regs[4] = 1;
        cpu.Call(program.Labels["RescueVoiceTick"]);
        cpu.Call(shots);
        Check(cpu.Byte(drawDistance) == 76 && cpu.Word(voice + DragonRescueVoiceRuntime.SceneTick) == DragonRescueShots.ReturnToDragon,
            "the dragon resumes drawing with its original range at the return cut");
        obstruction = true;
        rays.Clear();
        cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, 0);
        cpu.SetWord(state, 0);
        cpu.Call(shots);
        cpu.Call(shots);
        Check(cpu.Regs[2] == camera + 28 && rays.Count == 4 && cpu.Word(state + 4) == 0,
            "a blocked opening resets the previous rescue's wide view and is not retried every frame");
        rays.Clear();
        cpu.SetWord(camera + 100, 0);
        cpu.Call(shots);
        Check(cpu.Regs[2] == camera + 28 && rays.Count == 0,
            "the earlier small rescue model keeps its existing opening view");

        const uint sparx = 0x80107000, newSparx = sparx + 0x58;
        cpu.SetWord(YearOfTheDragonRescueCamera.SparxMoby, sparx);
        cpu.SetByte(sparx + 0x36, 0x78);
        cpu.SetByte(sparx + 0x4C, 16);
        cpu.Call(shots);
        Check(cpu.Byte(sparx + 0x4C) == 0, "the rescue camera masks its own follower during the conversation");
        cpu.SetByte(sparx + 0x4C, 12);
        cpu.SetWord(voice, 0);
        cpu.Call(shots);
        Check(cpu.Byte(sparx + 0x4C) == 12, "ending the speech retains the draw range supplied by the host");
        cpu.SetWord(voice, RecordAt);
        cpu.Call(shots);
        cpu.SetWord(YearOfTheDragonRescueCamera.SparxMoby, newSparx);
        cpu.SetByte(newSparx + 0x36, 0x78);
        cpu.SetWord(voice, 0);
        cpu.Call(shots);
        Check(cpu.Byte(newSparx + 0x4C) == 0, "ending the speech leaves a new invisible follower's draw range alone");
    }

    static void RescueCamera()
    {
        const uint previousFrame = 0x80075210, dragonModel = 0x80072000;
        const int dragonClass = 0x2FE;
        const uint camera = YearOfTheDragonFlyIn.Camera;
        const uint flag = YearOfTheDragonRescueCamera.FixedFlag, pose = YearOfTheDragonRescueCamera.FixedPose;
        const uint contactCooldown = YearOfTheDragonRescueCamera.ContactCooldown, powerTime = 0x800705D4;
        byte[] overlay = SyntheticOverlay(out _);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), previousFrame);
        var classes = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Dragon] = dragonClass };
        const string caption = "RESCUED TEST";
        byte[] added = C.AddToOverlay(overlay, "Test", Placed, classes, rescueCamera: true, rescueCaption: caption);
        int block = C.BlockBytes(Placed);
        int start = added.Length - block;
        uint frame = BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset));
        var labels = C.Program(Placed, Base + (uint)start).Labels;
        Check(start == overlay.Length + YearOfTheDragonRescueCamera.CaptionBytes && YearOfTheDragonRescueCamera.Precedes(added, start)
            && !YearOfTheDragonRescueCamera.Voiced(added, start)
            && frame == Base + (uint)overlay.Length + 8, "the short rescue wraps the host frame and keeps its own caption buffers");
        Check(C.Read(added).SequenceEqual(Placed) && C.ReadBlock(added)?.Start == start,
            "the objective table remains at the Atlas's expected distance from the end");

        const int cameraTail = 0x8A40;
        byte[] originalPadding = SyntheticOverlay(out _, endOffset: cameraTail);
        BinaryPrimitives.WriteUInt32LittleEndian(originalPadding.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), previousFrame);
        var (bare, inlineEntry, _, _, _) = YearOfTheDragonRescueCamera.AddToOverlay(originalPadding);
        Check(bare.Length == originalPadding.Length && inlineEntry >= Base + cameraTail
            && YearOfTheDragonRescueCamera.Precedes(bare, bare.Length)
            && YearOfTheDragonRescueCamera.ReadCaption(bare, bare.Length) == null
            && !YearOfTheDragonRescueCamera.Voiced(bare, bare.Length)
            && YearOfTheDragonRescueCamera.Strip(bare, bare.Length, true).SequenceEqual(originalPadding),
            "the short camera reuses empty native padding and strips back to the original frame hook and bytes");
        byte[] underBudget = C.AddToOverlay(originalPadding, "Test", Placed, classes, rescueCamera: true);
        Check(underBudget.Length == originalPadding.Length + block && C.Read(underBudget).SequenceEqual(Placed)
            && YearOfTheDragonRescueCamera.Precedes(underBudget, originalPadding.Length),
            "a camera in native padding leaves the space and distance the Atlas needs for its own program");
        const byte compactFarewell = 100;
        byte[] compact = C.AddToOverlay(originalPadding, "Test", Placed, classes,
            rescueCamera: true, compactVoice: true, localDeparture: compactFarewell);
        int compactStart = compact.Length - block;
        var (cameraAndSpeech, _, _, _, _) = YearOfTheDragonRescueCamera.AddToOverlay(originalPadding, localDeparture: compactFarewell, compactVoice: true);
        Check(compactStart == originalPadding.Length + C.Sector
            && YearOfTheDragonRescueCamera.CompactVoice(compact, compactStart)
            && YearOfTheDragonRescueCamera.Voiced(compact, compactStart)
            && YearOfTheDragonRescueCamera.DepartureEffects(compact, compactStart)
            && YearOfTheDragonRescueCamera.ReadLocalDeparture(compact, compactStart) == compactFarewell
            && YearOfTheDragonRescueCamera.Strip(cameraAndSpeech, cameraAndSpeech.Length, true).SequenceEqual(originalPadding)
            && C.Read(compact).SequenceEqual(Placed), "compact speech reuses the native camera padding, preserves the local farewell and keeps the Atlas table last");
        const int legacyCameraEnd = cameraTail + 1288;
        byte[] legacyCompact = (byte[])cameraAndSpeech.Clone();
        "SPCH"u8.CopyTo(legacyCompact.AsSpan(originalPadding.Length));
        legacyCompact.AsSpan(legacyCameraEnd, originalPadding.Length - legacyCameraEnd).Clear();
        legacyCompact[legacyCameraEnd] = 0xA5;
        byte[] legacyStock = (byte[])originalPadding.Clone();
        legacyStock[legacyCameraEnd] = 0xA5;
        Check(YearOfTheDragonRescueCamera.CompactVoice(legacyCompact, legacyCompact.Length)
            && YearOfTheDragonRescueCamera.ReadLocalDeparture(legacyCompact, legacyCompact.Length) == compactFarewell
            && YearOfTheDragonRescueCamera.Strip(legacyCompact, legacyCompact.Length, true).SequenceEqual(legacyStock),
            "removing the previous compact camera preserves native bytes beyond its smaller extent");

        var (_, _, compactLabels, _, _) = YearOfTheDragonRescueCamera.CompactProgram(Base + cameraTail,
            Base + (uint)originalPadding.Length, previousFrame, compactFarewell);
        var compactCpu = Load();
        compactCpu.Put(Base, compact);
        compactCpu.Stubs[previousFrame] = null;
        const uint pressed = 0x8006E61C, queue = 0x8004F9E4, speech = 282656, speechEnd = 285804;
        const uint mode = 0x8006E594, active = 0x8006E5C0, pending = 0x8006E5D4;
        uint compactVoice = compactLabels["RescueVoiceData"];
        uint speechAddress = compactLabels["RescueVoiceAddress"];
        compactCpu.Stubs[queue] = null;
        compactCpu.Stubs[YearOfTheDragonRescueCamera.Angle] = 0;
        compactCpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
        compactCpu.SetWord(speechAddress + 8, speech);
        compactCpu.SetWord(speechAddress + 12, speechEnd);
        compactCpu.SetWord(camera + 0x50, 9);
        compactCpu.SetWord(pose, 0x12345678);
        PutRecord(compactCpu, 255, 60000, 20000, 12000);
        Spyro(compactCpu, 60200, 20000, 12360);
        compactCpu.SetByte(RecordAt + 0x36, unchecked((byte)dragonClass));
        compactCpu.SetByte(RecordAt + 0x37, (byte)(dragonClass >> 8));
        compactCpu.SetWord(C.ModelTable + 4 * dragonClass, dragonModel);
        compactCpu.SetWord(dragonModel + 0x40, dragonModel + 0x80);
        compactCpu.SetByte(dragonModel + 0x80, DragonRescueAppearance.FullDialogueFrameCount);

        compactCpu.SetWord(mode, 2);
        compactCpu.SetWord(active, speech + 8000);
        compactCpu.Regs[4] = RecordAt;
        compactCpu.Call(compactLabels["RescueSceneStart"]);
        Check(compactCpu.Calls.Count == 0 && compactCpu.Word(compactVoice) == 0,
            "a rescue with no camera claim leaves a native conversation's stream alone");

        compactCpu.SetWord(mode, 1);
        compactCpu.Regs[4] = RecordAt;
        compactCpu.Call(compactLabels["RescueSceneStart"]);
        Check(compactCpu.Calls.Single(c => c.At == queue) is { A0: speech, A1: speechEnd, A2: 31 }
            && compactCpu.Word(compactVoice) == RecordAt && compactCpu.Word(compactLabels["RescueCameraData"]) == 0
            && compactCpu.Byte(flag) == 0 && compactCpu.Word(pose) == 0x12345678,
            "a level camera can keep its view while the rescue queues the original speech");

        compactCpu.SetWord(mode, 2);
        compactCpu.SetWord(active, speech);
        compactCpu.SetWord(active + 4, speech + 1200);
        compactCpu.SetWord(active + 8, speechEnd);
        compactCpu.Calls.Clear();
        compactCpu.Call(compactLabels["RescueFrame"]);
        Check(compactCpu.Calls.FirstOrDefault() is { At: previousFrame }
            && compactCpu.Word(compactVoice + DragonRescueVoiceRuntime.SceneTick) == 480
            && compactCpu.Byte(RecordAt + 0x3E) == DragonRescueAppearance.FullSpeechStart + 80
            && compactCpu.Word(camera + 0x50) == 9 && compactCpu.Word(pose) == 0x12345678,
            "the split frame hook keeps the original poses in sync under the level's own camera");

        compactCpu.Calls.Clear();
        compactCpu.SetWord(pressed, 0x40);
        compactCpu.Regs[4] = RecordAt;
        compactCpu.Call(compactLabels["RescueVoicePutAway"]);
        Check(compactCpu.Word(pressed) == 0x40 && compactCpu.Word(active + 8) == speechEnd
            && compactCpu.Calls.Count == 0, "the rescue leaves Cross with the native scripted camera");
        compactCpu.SetWord(camera + 0x50, 0);
        compactCpu.Regs[4] = RecordAt;
        compactCpu.Call(compactLabels["RescueVoicePutAway"]);
        Check(compactCpu.Word(pressed) == 0x40 && compactCpu.Word(active + 8) == speechEnd
            && compactCpu.Calls.Count == 0, "the jump stays available when the gameplay camera is in charge");
        compactCpu.SetWord(pressed, 0);
        uint nativeRide = compactCpu.Word(compactVoice + DragonRescueVoiceRuntime.Ride);
        compactCpu.SetWord(compactVoice + DragonRescueVoiceRuntime.Ride, 0);
        compactCpu.SetWord(compactLabels["RescueCameraData"], RecordAt);
        Spyro(compactCpu, 63000, 20000, 12360);
        compactCpu.Regs[4] = 1;
        compactCpu.Call(compactLabels["RescueVoiceTick"]);
        Check(compactCpu.Word(compactVoice) == RecordAt,
            "the rescue keeps its original dialogue when a fixed shot holds Spyro outside the usual listening range");
        compactCpu.SetWord(compactLabels["RescueCameraData"], 0);
        compactCpu.SetWord(compactVoice + DragonRescueVoiceRuntime.Ride, nativeRide);

        Spyro(compactCpu, 74000, 20000, 12360);
        compactCpu.SetWord(camera + 0x50, 6);
        compactCpu.SetWord(active + 4, speech + 1400);
        compactCpu.Call(compactLabels["RescueFrame"]);
        Check(compactCpu.Word(compactVoice + DragonRescueVoiceRuntime.Ride) == 9 && compactCpu.Word(compactVoice) == RecordAt
            && compactCpu.Word(active + 8) == speechEnd && compactCpu.Byte(flag) == 0,
            "a native throw can carry Spyro away while the dragon finishes the original speech");

        // A new rescue begun on foot gets the ordinary listening range.
        compactCpu.SetWord(compactVoice + DragonRescueVoiceRuntime.Ride, 0);
        Spyro(compactCpu, 61801, 20000, 12360);
        compactCpu.SetWord(pending, speech + 9000);
        compactCpu.Call(compactLabels["RescueFrame"]);
        Check(compactCpu.Word(compactVoice) == 0 && compactCpu.Word(active + 8) == speech
            && compactCpu.Word(pending) == speech + 9000 && compactCpu.Calls.Last() is { At: C.PutAway, A0: RecordAt },
            "walking away ends only the rescued dragon's stream and leaves native speech pending");

        originalPadding[cameraTail] = 1;
        var (appended, _, _, _, _) = YearOfTheDragonRescueCamera.AddToOverlay(originalPadding);
        Check(appended.Length == originalPadding.Length + YearOfTheDragonRescueCamera.Sector
            && appended[cameraTail] == 1, "a camera only borrows zero padding");
        var (compactAppended, _, _, _, _) = YearOfTheDragonRescueCamera.AddToOverlay(originalPadding, compactVoice: true);
        Check(compactAppended.Length == originalPadding.Length + 2 * C.Sector
            && YearOfTheDragonRescueCamera.CompactVoice(compactAppended, compactAppended.Length)
            && YearOfTheDragonRescueCamera.Strip(compactAppended, compactAppended.Length, true).SequenceEqual(originalPadding),
            "compact speech uses two appended sectors when native padding is occupied");
        Check(YearOfTheDragonRescueCamera.BestScene(originalPadding, 2 * C.Sector, true, true)
                == YearOfTheDragonRescueCamera.Scene.CompactSpeech
            && YearOfTheDragonRescueCamera.BestScene(originalPadding, 2 * C.Sector, true, false)
                == YearOfTheDragonRescueCamera.Scene.Named,
            "room for speech only selects it when the model can play the donor dialogue motion");
        BinaryPrimitives.WriteUInt32LittleEndian(originalPadding.AsSpan(4), Base + 0x7220);
        Check(!YearOfTheDragonRescueCamera.CanPlaceCameraTail(originalPadding),
            "the fallback camera does not overwrite the release's checksummed code");
        byte[] voiced = C.AddToOverlay(overlay, "Test", Placed, classes, rescueCamera: true, rescueCaption: caption, voiced: true);
        int voiceStart = voiced.Length - block;
        Check(voiceStart == overlay.Length + YearOfTheDragonRescueCamera.VoicedBytes
            && YearOfTheDragonRescueCamera.Voiced(voiced, voiceStart)
            && !YearOfTheDragonRescueCamera.DepartureEffects(voiced, voiceStart)
            && YearOfTheDragonRescueCamera.ReadCaption(voiced, voiceStart) == caption,
            "the voiced rescue reserves its code, records the optional effects, and preserves the original caption");
        byte[] stripped = YearOfTheDragonRescueCamera.Strip(voiced, voiceStart, true);
        Check(stripped.Length == overlay.Length
            && BinaryPrimitives.ReadUInt32LittleEndian(stripped.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset)) == previousFrame
            && C.Read(voiced).SequenceEqual(Placed), "the extra homeworld can rebind the longer rescue and the Atlas still reads its progress");
        var voiceCpu = Load();
        voiceCpu.Put(Base, voiced);
        var (_, voiceLabels) = YearOfTheDragonRescueCamera.Program(Base + (uint)overlay.Length, previousFrame, caption, true);
        var voiceUpdate = C.Program(Placed, Base + (uint)voiceStart).Labels["UpdateDragon"];
        uint voiceData = voiceLabels["RescueVoiceData"];
        voiceCpu.Stubs[queue] = null;
        voiceCpu.SetWord(C.LevelIndex, Level);
        PutRecord(voiceCpu, 255, 60000, 20000, 12000);
        SetBit(voiceCpu, Level, 255);
        voiceCpu.SetByte(RecordAt + 0x48, DragonRescueVoiceRuntime.State);
        voiceCpu.SetWord(voiceData, RecordAt);
        voiceCpu.SetWord(voiceLabels["RescueCameraData"], RecordAt);
        voiceCpu.SetWord(voiceData + DragonRescueVoiceRuntime.SceneTick, 240);
        voiceCpu.SetWord(voiceLabels["RescueVoiceAddress"] + 8, speech);
        voiceCpu.SetWord(voiceLabels["RescueVoiceAddress"] + 12, speechEnd);
        voiceCpu.SetWord(pressed, 0x450);
        voiceCpu.Regs[4] = RecordAt;
        voiceCpu.Call(voiceUpdate);
        Check(voiceCpu.Word(pressed) == 0x410
            && voiceCpu.Calls.Single() is { At: queue, A0: speech + DragonRescueDialogue.DepartureSector, A1: speechEnd, A2: 31 }
            && voiceCpu.Byte(RecordAt + 0x48) == DragonRescueVoiceRuntime.State,
            "the dragon handles Cross in its object update, before movement, and keeps the other buttons");
        const byte farewell = 70;
        var mixCpu = Load();
        mixCpu.Put(Base, voiced);
        mixCpu.SetWord(voiceData, RecordAt);
        mixCpu.SetWord(voiceLabels["RescueCameraData"], RecordAt);
        mixCpu.SetWord(voiceLabels["RescueVoiceAddress"] + 8, speech);
        mixCpu.SetWord(mode, 2);
        mixCpu.SetWord(active, speech);
        mixCpu.SetWord(active + 4, speech + 800);
        const uint channels = YearOfTheDragonRescueCamera.SoundChannels;
        const uint slotBytes = 0x2C, otherActor = RecordAt + 0x58;
        void QueueVoice(int slot, uint flags, uint actor)
        {
            uint at = channels + (uint)slot * slotBytes;
            mixCpu.SetWord(at, flags | 0x2201);
            mixCpu.SetWord(at + 0x0C, 0x1000);
            mixCpu.SetWord(at + 0x28, actor);
        }
        QueueVoice(0, 0, otherActor);
        QueueVoice(1, 0, RecordAt); // The rescue actor's own sound.
        QueueVoice(2, 0, 0); // The native non-positional cues and menu.
        QueueVoice(3, 1u << 24, otherActor); // Looped descriptor.
        QueueVoice(4, 4u << 16, otherActor); // The caller requests looping.
        QueueVoice(5, 0x80u << 16, otherActor); // The host marks this cue for full volume.
        QueueVoice(6, 0x10u << 16, otherActor); // The owner supplies its own gain.
        QueueVoice(7, 0, otherActor);
        mixCpu.SetByte(channels + 7 * slotBytes, 2); // It is already playing.
        QueueVoice(23, 0, otherActor);
        QueueVoice(24, 0, otherActor); // Outside the native channel table.
        mixCpu.Regs[4] = 1;
        mixCpu.Call(voiceLabels["RescueVoiceTick"]);
        Check(mixCpu.Word(channels + 0x0C) == 0x200 && mixCpu.Byte(channels + 2) == 0x10
            && mixCpu.Word(channels + 23 * slotBytes + 0x0C) == 0x200
            && Enumerable.Range(1, 7).Append(24).All(i => mixCpu.Word(channels + (uint)i * slotBytes + 0x0C) == 0x1000),
            "a spoken rescue lowers newly queued positional one-shots while the host's other effects keep their gain");
        QueueVoice(0, 0, otherActor);
        mixCpu.SetWord(voiceData + DragonRescueVoiceRuntime.Exit, 80);
        mixCpu.SetWord(active + 4, speech + DragonRescueDialogue.DepartureSector + 300);
        mixCpu.Regs[4] = 1;
        mixCpu.Call(voiceLabels["RescueVoiceTick"]);
        Check(mixCpu.Word(channels + 0x0C) == 0x1000, "new effects use their ordinary level during the departure");
        byte[] localVoice = C.AddToOverlay(overlay, "Test", Placed, classes, rescueCamera: true, rescueCaption: caption,
            voiced: true, localDeparture: farewell);
        var (_, localLabels) = YearOfTheDragonRescueCamera.Program(Base + (uint)overlay.Length, previousFrame, caption, true,
            localDeparture: farewell);
        Check(YearOfTheDragonRescueCamera.ReadLocalDeparture(localVoice, voiceStart) == farewell,
            "the resident farewell survives overlay readback for the extra homeworld");
        var localCpu = Load();
        localCpu.Put(Base, localVoice);
        localCpu.Stubs[C.PlaySound] = null;
        localCpu.SetWord(C.LevelIndex, Level);
        PutRecord(localCpu, 255, 60000, 20000, 12000);
        Spyro(localCpu, 60000, 20000, 12000);
        SetBit(localCpu, Level, 255);
        localCpu.SetByte(RecordAt + 0x48, DragonRescueVoiceRuntime.State);
        uint localData = localLabels["RescueVoiceData"];
        localCpu.SetWord(localData, RecordAt);
        localCpu.SetWord(localLabels["RescueCameraData"], RecordAt);
        localCpu.SetWord(localLabels["RescueVoiceAddress"] + 8, speech);
        localCpu.SetWord(mode, 1);
        localCpu.SetWord(0x8006E5D4, speech);
        localCpu.Regs[4] = 1;
        localCpu.Regs[14] = 1; // A caller's old t6 value remains visible during the native load delay.
        localCpu.Call(localLabels["RescueVoiceTick"]);
        Check(localCpu.Word(localData + DragonRescueVoiceRuntime.Exit) == 0
            && localCpu.Word(localData + DragonRescueVoiceRuntime.CameraTick) == DragonRescueAppearance.AppearAt + 1
            && localCpu.Byte(RecordAt + 0x3C) == 0,
            "the queued rescue preserves the crystal while its camera starts moving");
        localCpu.SetWord(0x8006E5D4, 0);
        localCpu.SetWord(localData + DragonRescueVoiceRuntime.SceneTick, 240);
        localCpu.SetWord(mode, 2);
        localCpu.SetWord(active, speech + 120);
        localCpu.SetWord(active + 8, speechEnd);
        localCpu.SetWord(pressed, 0x450);
        localCpu.Regs[4] = RecordAt;
        localCpu.Call(voiceUpdate);
        Check(localCpu.Word(pressed) == 0x450 && localCpu.Calls.Count == 0 && localCpu.Word(active + 8) == speechEnd,
            "the farewell leaves a native scene's active speech and input alone");
        localCpu.SetWord(active, speech);
        localCpu.Regs[4] = RecordAt;
        localCpu.Call(voiceUpdate);
        Check(localCpu.Word(pressed) == 0x410 && localCpu.Word(active + 8) == speech
            && localCpu.Calls.Single() is { At: C.PlaySound, A0: farewell, A1: 0, A2: 0 },
            "the skip releases its speech and starts the original cues without another disc request");
        localCpu.SetWord(YearOfTheDragonSinkDeath.Game.Frames, 4);
        localCpu.Regs[4] = 1;
        localCpu.Call(localLabels["RescueVoiceTick"]);
        Check(localCpu.Word(localData + DragonRescueVoiceRuntime.Exit) == 4,
            "the farewell starts with the sound and accounts for a slow drawing frame while the music returns");
        byte[] effects = C.AddToOverlay(overlay, "Test", Placed, classes, rescueCamera: true, rescueCaption: caption,
            voiced: true, departureEffects: true);
        int effectsStart = effects.Length - block;
        Check(effectsStart == overlay.Length + YearOfTheDragonRescueCamera.VoicedBytes
            && YearOfTheDragonRescueCamera.Voiced(effects, effectsStart)
            && YearOfTheDragonRescueCamera.DepartureEffects(effects, effectsStart)
            && YearOfTheDragonRescueCamera.ReadCaption(effects, effectsStart) == caption
            && C.Read(effects).SequenceEqual(Placed)
            && YearOfTheDragonRescueCamera.Strip(effects, effectsStart, true).Length == overlay.Length,
            "the longer departure is detected and stripped without moving the objective table");
        const uint flash = 0x8006C8A0;
        uint effectBase = Base + (uint)overlay.Length;
        var (_, effectLabels) = YearOfTheDragonRescueCamera.Program(effectBase, previousFrame, caption, true, true);
        var flashCpu = Load();
        flashCpu.Put(Base, effects);
        flashCpu.SetWord(effectLabels["RescueVoiceData"], RecordAt);
        flashCpu.SetWord(effectLabels["RescueVoiceData"] + DragonRescueVoiceRuntime.Exit, DragonRescueDeparture.FlashAt + 2);
        flashCpu.SetWord(flash, 96);
        flashCpu.Call(effectLabels["RescueDepartureDraw"]);
        Check(flashCpu.Word(flash) == 96, "a native effect keeps control of its existing flash");
        flashCpu.SetWord(flash, 0);
        flashCpu.Call(effectLabels["RescueDepartureDraw"]);
        Check(flashCpu.Word(flash) == 31, "the additive native flash starts on the original pulse curve");
        flashCpu.SetWord(effectLabels["RescueVoiceData"] + DragonRescueVoiceRuntime.Ride, 9);
        flashCpu.Call(effectLabels["RescueDepartureDraw"]);
        Check(flashCpu.Word(flash) == 0, "the rescue clears its flash when a ride has carried Spyro out of the scene");
        const int sunnyVillaPadding = 524;
        byte[] padded = SyntheticOverlay(out uint nativeEnd, endOffset: 0x3000 - sunnyVillaPadding);
        byte[] paddedEffects = C.AddToOverlay(padded, "Test", Placed, classes, rescueCamera: true, rescueCaption: caption,
            voiced: true, departureEffects: true, localDeparture: farewell);
        int paddedStart = paddedEffects.Length - block;
        byte[] paddedStripped = YearOfTheDragonRescueCamera.Strip(paddedEffects, paddedStart, true);
        int tail = (int)(nativeEnd - Base);
        Check(paddedStart == padded.Length + YearOfTheDragonRescueCamera.VoicedBytes
            && paddedEffects.AsSpan(tail, 4).SequenceEqual("RFXD"u8)
            && YearOfTheDragonRescueCamera.DepartureEffects(paddedEffects, paddedStart)
            && YearOfTheDragonRescueCamera.ReadLocalDeparture(paddedEffects, paddedStart) == farewell
            && YearOfTheDragonRescueCamera.CanPlaceDepartureTail(paddedStripped)
            && paddedStripped.AsSpan(tail).SequenceEqual(padded.AsSpan(tail)),
            "the native overlay padding carries the full departure within the original memory budget and can be rebound");
        byte[] counterArt = Enumerable.Repeat(new byte[] { 0, 0, 8, 0, 0, 8, 118, 23 }, 126).SelectMany(face => face).ToArray();
        byte[] withCounter = C.AddToOverlay(padded, "Test", Placed, classes, rescueCamera: true, rescueCaption: caption,
            voiced: true, departureEffects: true, counterArt: counterArt);
        int counterStart = withCounter.Length - block;
        Check(counterStart == padded.Length + YearOfTheDragonRescueCamera.VoicedStorage(false, counterArt, caption)
            && YearOfTheDragonRescueCamera.ReadCounter(withCounter, counterStart)?.SequenceEqual(counterArt) == true
            && YearOfTheDragonRescueCamera.ReadCaption(withCounter, counterStart) == caption
            && YearOfTheDragonRescueCamera.DepartureEffects(withCounter, counterStart)
            && YearOfTheDragonRescueCamera.Strip(withCounter, counterStart, true).AsSpan(tail).SequenceEqual(padded.AsSpan(tail))
            && C.Read(withCounter).SequenceEqual(Placed),
            "the rescue counter survives readback and strips without moving the Atlas's fixed table");
        uint counterBase = Base + (uint)padded.Length, countAt = C.CountAddress(Base + (uint)counterStart);
        var (_, counterLabels) = YearOfTheDragonRescueCamera.Program(counterBase, 0, caption, true, false,
            Base + (uint)tail + 4, counterArt, countAt);
        const uint drawDigit = 0x8002E994, submit = 0x8004E77C, display = 0x80170000, graphicsCursor = 0x8006C744, whichHalf = 0x8006C6E0;
        var counterCpu = Load();
        counterCpu.Put(Base, withCounter);
        counterCpu.SetWord(counterLabels["RescueVoiceData"], RecordAt);
        counterCpu.SetWord(counterLabels["RescueVoiceData"] + DragonRescueVoiceRuntime.Exit, 48);
        counterCpu.SetWord(C.Bits + 32 + 28, 0xC0000000); // one dragon and one orb
        counterCpu.SetWord(C.Bits + 28, 0x80000000); // a dragon in another level
        counterCpu.SetWord(graphicsCursor, display);
        counterCpu.SetWord(graphicsCursor + 4, display + 2);
        counterCpu.SetWord(whichHalf, 0x8006FCDC);
        counterCpu.Stubs[submit] = null;
        counterCpu.Stubs[drawDigit] = null;
        counterCpu.Call(counterLabels["RescueCounterDraw"]);
        Check(counterCpu.Calls.Count(c => c.At == submit) == 2
            && counterCpu.Calls.First(c => c.At == submit).A0 == counterLabels["RescueCounterPackets0"]
            && counterCpu.Word(graphicsCursor) == display
            && counterCpu.Text(counterCpu.Calls.Single(c => c.At == drawDigit).A0) == "2",
            "the counter uses private packets for the relocated whole-game dragon total even when the host arena is full");
        counterCpu.Calls.Clear();
        counterCpu.Call(counterLabels["RescueCounterDraw"]);
        Check(counterCpu.Calls.Count == 0, "the counter does not submit the same buffer twice before a flip");
        counterCpu.SetWord(whichHalf, 0x8006FD50);
        counterCpu.Call(counterLabels["RescueCounterDraw"]);
        Check(counterCpu.Calls.First(c => c.At == submit).A0 == counterLabels["RescueCounterPackets1"]
            && counterCpu.Word(graphicsCursor) == display, "the next frame keeps its counter in the other private buffer");
        padded[tail] = 0x66;
        Check(!YearOfTheDragonRescueCamera.CanPlaceDepartureTail(padded), "occupied padding is never overwritten");
        var orbClass = new Dictionary<YotdObjectiveKind, int> { [YotdObjectiveKind.Orb] = 0x2E6 };
        Check(C.AddToOverlay(overlay, "Test", Placed, orbClass, rescueCamera: true).Length == overlay.Length + block,
            "the camera uses no extra memory in an orb-only level");

        var cpu = Load();
        cpu.Put(Base, added);
        cpu.SetWord(C.WadSizes + 16 * Level, (uint)added.Length);
        cpu.SetWord(C.ParticleHook, ParticleStub);
        cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, uint.MaxValue);
        cpu.SetWord(C.ModelTable + 4 * dragonClass, dragonModel);
        cpu.SetWord(dragonModel, 2);
        cpu.SetByte(dragonModel + 4, 90);
        cpu.SetWord(camera + 0x2C, 57600);
        cpu.SetWord(camera + 0x30, 20000);
        cpu.SetWord(camera + 0x34, 13200);
        cpu.SetWord(pose, 1234);
        cpu.SetWord(pose + 16, 0xABCD0000);
        cpu.Stubs[previousFrame] = null;
        const uint drawTitle = YearOfTheDragonFlyIn.DrawCentred, pointer = 0x8006C744, end = 0x8006C748, half = 0x8006C6E0;
        List<uint> drawnFrom = [];
        cpu.Handlers[drawTitle] = c =>
        {
            drawnFrom.Add(c.Word(pointer));
            return 0;
        };
        cpu.SetWord(pointer, 0x801B1000);
        cpu.SetWord(end, 0x801CC000);
        cpu.SetWord(half, 0x8006FCDC);

        const uint angle = YearOfTheDragonRescueCamera.Angle;
        const uint length = YearOfTheDragonRescueCamera.HorizontalLength;
        int precisionCalls = 0;
        cpu.Handlers[angle] = c =>
        {
            if (c.Regs[6] == 1) precisionCalls++;
            c.Regs[6] = 0;
            return (uint)Math.Round(Math.Atan2((int)c.Regs[5], (int)c.Regs[4]) * 4096 / (2 * Math.PI)) & 4095;
        };
        cpu.Handlers[length] = c => (uint)Math.Abs((int)c.Word(c.Regs[4]));

        void Crystal()
        {
            PutRecord(cpu, 252, 60000, 20000, 12000);
            cpu.SetByte(RecordAt + 0x36, unchecked((byte)dragonClass));
            cpu.SetByte(RecordAt + 0x37, (byte)(dragonClass >> 8));
            Spyro(cpu, 60000, 20000, 12000);
            cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt - 1);
            SetBit(cpu, Level, 252);
            cpu.Regs[4] = RecordAt;
            cpu.Call(labels["UpdateDragon"]);
        }
        void Frame(int argument = 0)
        {
            cpu.Regs[4] = (uint)argument;
            cpu.Call(frame);
        }

        cpu.SetWord(contactCooldown, 90);
        cpu.SetWord(powerTime, 540);
        Crystal();
        Check(cpu.Byte(flag) == 1 && cpu.Word(pose) == 57600 && precisionCalls == 2,
            "the shatter submits the gameplay view immediately with both angles at game precision");
        Check(cpu.Word(contactCooldown) == 90 && cpu.Word(powerTime) == 540,
            "the opening preserves the native hurt cooldown and invincibility power");
        cpu.SetWord(contactCooldown, 1); // The host has counted down the existing cooldown.
        cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt + 29);
        Frame(47);
        Check(cpu.Word(contactCooldown) == 5 && cpu.Word(powerTime) == 540,
            "the owned camera protects against queued hits through the longest native frame");
        Check(cpu.Calls.Last(call => call.At == previousFrame).A0 == 47 && cpu.Word(pose) > 57600
            && cpu.Word(pose + 8) > 13200 && cpu.Byte(pose + 14) != 0,
            "the frame hook forwards the host argument and aims the closer view at the dragon");
        var draw = cpu.Calls.Single(call => call.At == drawTitle);
        Check(cpu.Text(draw.A0) == caption && draw.A1 == 256 && draw.A2 == DragonRescueCaption.Vertical
            && draw.A3 == 6 && YearOfTheDragonRescueCamera.ReadCaption(added, start) == caption, "the frame draws and preserves the centered gold rescue title");
        int drawn = cpu.Calls.Count(call => call.At == drawTitle);
        cpu.SetWord(pointer, cpu.Word(end) - 8);
        Frame();
        Check(drawnFrom.Count == drawn && cpu.Word(pointer) == cpu.Word(end) - 8,
            "the nameplate preserves the host cursor and submits only once per frame buffer");
        cpu.SetWord(end, 0x801B1000);
        cpu.SetWord(half, 0x8006FD50);
        cpu.SetWord(pointer, 0x801B1000 - 8);
        cpu.SetByte(RecordAt + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.FinishAt - 1);
        Frame();
        var (_, shortSceneLabels) = YearOfTheDragonRescueCamera.Program(Base + (uint)overlay.Length, previousFrame, caption);
        Check(cpu.Word(pose) == 57600 && cpu.Word(pointer) == 0x801B1000 - 8
            && drawnFrom.SequenceEqual(new[] { shortSceneLabels["RescueCaptionPackets0"], shortSceneLabels["RescueCaptionPackets1"] }),
            "the shot eases back to gameplay and the nameplate alternates private GPU packets while the host arena is full");
        cpu.SetByte(RecordAt + 0x48, 253);
        cpu.SetWord(contactCooldown, 1);
        Frame();
        Check(cpu.Byte(flag) == 0 && cpu.Word(pose) == 1234 && cpu.Word(pose + 16) == 0xABCD0000,
            "the rescue restores the host's fixed-pose storage when the statue retires");
        Check(cpu.Word(contactCooldown) == 1, "retirement lets the host expire the short protection");

        Crystal();
        cpu.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 1);
        cpu.SetWord(contactCooldown, 0);
        Frame();
        Check(cpu.Byte(flag) == 0, "a subarea transition cancels the shot even when the statue stops updating");
        Check(cpu.Word(contactCooldown) == 0, "a transition stops refreshing the cooldown");
        cpu.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 0);
        Crystal();
        Check(cpu.Word(contactCooldown) == 5, "the opening view protects Spyro in its first update");
        cpu.SetWord(YearOfTheDragonFlyIn.Paused, 4);
        Frame();
        Check(cpu.Byte(flag) == 0, "the pause menu releases the shot");
        Check(cpu.Calls.Count(call => call.At == drawTitle) == drawn + 1, "retirement, a subarea transition and a pause stop the title");

        cpu.SetWord(YearOfTheDragonFlyIn.Paused, 0);
        Crystal();
        cpu.SetWord(pose, 9876);
        cpu.SetWord(contactCooldown, 1);
        Frame();
        Check(cpu.Byte(flag) == 1 && cpu.Word(pose) == 9876 && cpu.Word(contactCooldown) == 1,
            "a native camera takeover ends contact protection without disturbing the view");
    }

    /// <summary>Spyro 2's orb bounces and turns as in Spyro 2 (owner 2026-11-29: "the orb doesnt bounce and isnt the green and
    /// gold color is should be"): every update exactly Spyro2OrbLook.Step (a fresh one from where it was put; 29 updates a
    /// bounce, 287 high), a burst of the level's sparkles each time it lands; its model at Spyro 2's size with its middle
    /// 144 up, and its ball lit green.</summary>
    static void CompactRescueQuads()
    {
        (int X, int Y, int Z)[] flat = [(0, 0, 0), (64, 0, 0), (0, 64, 0), (64, 64, 0)];
        (byte R, byte G, byte B)[] colours = [(110, 55, 0), (100, 80, 20), (90, 65, 10), (125, 75, 15)];
        Spyro2FaceTexture texture = new(5, 0, 0x2A27, [(4, 6), (8, 6), (4, 10)]);
        Spyro2ModelFace first = new([0, 1, 2], [colours[0], colours[1], colours[2]], false, texture);
        Spyro2ModelFace second = new([3, 2, 1], [colours[3], colours[2], colours[1]], false,
            texture with { Uv = [(8, 10), (4, 10), (8, 6)] });
        uint[] steps = new uint[128];
        byte[] Write(Spyro2ModelFace face, (int X, int Y, int Z)[] next) =>
            Spyro2ModelWriter.Write(new([new([flat, next], [6, 6], [-1, -1])], [first, face], new byte[16], null)
            { PackQuads = true }, steps);
        (int Near, int Far) Lengths(byte[] model)
        {
            int Word(int at) => BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(at));
            int data = Word(0x38), animation = Word(0x3C);
            int near = data + Word(animation + 0x10), far = data + Word(animation + 0x18);
            return (BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(near)),
                BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(far)));
        }

        byte[] joined = Write(second, flat);
        Check(Lengths(joined) == (20, 8), "packed crystal keeps separate textured near and plain far face lists");
        var quad = YearOfTheDragonModels.FromBlock(joined, [], steps).Animated(0)[0].Faces.Single();
        Check(quad.Vertices.SequenceEqual([0, 1, 3, 2]) && quad.Colours.SequenceEqual([colours[0], colours[1], colours[3], colours[2]])
            && quad.Texture is { Page: 5, Flags: 0, ClutX: 624, ClutY: 168 } packed
            && packed.Uv.SequenceEqual([(4, 6), (8, 6), (8, 10), (4, 10)]),
            "quad retains all four vertex colours and their original texture coordinates");
        var seam = second with { Texture = texture with { Uv = [(8, 10), (4, 11), (8, 6)] } };
        Check(Lengths(Write(seam, flat)) == (40, 8), "a texture seam still uses two textured triangles");
        Check(Lengths(Write(second, [flat[0], flat[1], flat[2], (0, 0, 0)])) == (40, 16),
            "a fold in any animation pose keeps the original triangles");
    }

    static void Bounce()
    {
        var cpu = Load();
        var l = Labels;
        uint findFloor = YearOfTheDragonSinkDeath.Game.FindFloor;
        PutRecord(cpu, 254, 60000, 20000, 12000);
        cpu.SetByte(RecordAt + 0x46, 0x31);
        Spyro(cpu, 0, 0, 0);
        int phase = 0, yaw = cpu.Byte(RecordAt + 0x46), z = 12000, top = 0, bottom = int.MaxValue, landings = 0;
        bool exact = true, landingEffects = true;
        for (int k = 0; k < 95; k++)
        {
            cpu.Calls.Clear();
            cpu.Regs[4] = RecordAt; cpu.Call(l["UpdateOrb"]);
            (phase, yaw, z) = Spyro2OrbLook.Step(phase, yaw, z);
            exact &= cpu.Byte(RecordAt + 0x46) == yaw && (int)cpu.Word(RecordAt + 0x14) == z && cpu.Byte(RecordAt + 0x48) == phase;
            var effects = cpu.Calls.Where(c => c.At != findFloor).ToArray();
            if (phase == Spyro2OrbLook.Resting)
            {
                landings++;
                landingEffects &= effects.Length == 2 && effects[0].At == ParticleStub &&
                    effects[0].A0 == C.SparkleKind && effects[0].A1 == 12 && effects[0].A2 == RecordAt &&
                    effects[0].A3 == 3 && effects[1].At == C.PlayModelSound && effects[1].A0 == RecordAt &&
                    effects[1].A1 == Spyro2OrbLook.LandingSoundSlot && effects[1].A2 == 0;
            }
            else landingEffects &= effects.Length == 0;
            top = Math.Max(top, z); bottom = Math.Min(bottom, z);
        }
        Check(exact, "the orb turns and bounces as Spyro2OrbLook.Step says, update by update");
        Check(bottom == 12000 && top == 12000 + Spyro2OrbLook.Height && landings == 3, $"from where it was put up 287 and back every 29 updates ({bottom}..{top}, {landings} landings)");
        Check(landingEffects, "one landing sound from the dedicated slot on the same update as the ground sparkles");
        Check(!BitSet(cpu, Level, 254) && C.OrbTurn == Spyro2OrbLook.Turn, "untouched it stays; it turns as Spyro 2's");
        // Without the level's particle function it still bounces.
        var c3 = Load();
        c3.SetWord(C.ParticleHook, 0);
        PutRecord(c3, 254, 60000, 20000, 12000);
        Spyro(c3, 0, 0, 0);
        for (int k = 0; k < 40; k++) { c3.Regs[4] = RecordAt; c3.Call(l["UpdateOrb"]); }
        Check(c3.Calls.Count(c => c.At == C.PlayModelSound && c.A1 == Spyro2OrbLook.LandingSoundSlot) == 1 &&
            c3.Byte(RecordAt + 0x46) == ((10 + 40 * Spyro2OrbLook.Turn) & 0xFF) && (int)c3.Word(RecordAt + 0x14) == 12000 + Spyro2OrbLook.Lift(40),
            "without the level's particle function the orb still bounces and plays its landing sound");

        var dropped = Load();
        const int floor = 12000;
        dropped.Stubs[findFloor] = floor;
        PutRecord(dropped, 254, 60000, 20000, floor + 1024);
        Spyro(dropped, 0, 0, 0);
        int firstContact = 0;
        for (int i = 1; i <= 80; i++)
        {
            dropped.Regs[4] = RecordAt;
            dropped.Call(l["UpdateOrb"]);
            if (dropped.Byte(RecordAt + 0x48) == Spyro2OrbLook.Resting) { firstContact = i; break; }
        }
        Check(firstContact > 28 && dropped.Word(RecordAt + 0x14) == floor && !BitSet(dropped, Level, 254) &&
              dropped.Calls.Count(c => c.At == C.PlayModelSound) == 1,
            "an elevated orb keeps falling until it reaches the collision floor and plays one landing cue");
        // The model: Spyro 2's size, its middle OrbCentre up (z down), the ball's lit faces green.
        var frame = new (int X, int Y, int Z)[] { (-157, 0, -150), (157, 0, -150), (0, -157, 154), (0, 157, 154), (0, 0, -150) };
        var model = new Spyro.Editor.Core.Spyro2.Spyro1Model([new Spyro.Editor.Core.Spyro2.Spyro1Animation([frame], [-1], 0, [])], new byte[16], null, true);
        var lifted = YearOfTheDragonObjectives.Lift(model).Animations[0].Frames[0];
        Check(YearOfTheDragonObjectives.OrbScale == 1 && lifted[0].X == -157 && lifted[1].X == 157 && (lifted.Min(v => v.Z) + lifted.Max(v => v.Z)) / 2 == -YearOfTheDragonObjectives.OrbCentre,
            "the orb at Spyro 2's size, its middle 144 above where it is put");
        var tone = YearOfTheDragonForeignWriter.LitColours(frame, [0, 1, 2])[0];
        Check(tone.G > 2 * tone.R && tone.G > 2 * tone.B, "the ball's lit faces are green");
    }

    // The game's own level percentage (0x80038B68).
    static int GamePercent(int gems, int eggs, int gemHundreds, int eggTotal)
    {
        int found = gems + 100 * eggs, total = 100 * gemHundreds + 100 * eggTotal;
        int v = 100 * found / total;
        return v == 0 && found != 0 ? 1 : v;
    }

    static void Percentages()
    {
        var rng = new Random(7);
        var l = Labels;
        var trampoline = C.Trampolines(C.BlockBytes(Placed)).Labels;
        for (int round = 0; round < 60; round++)
        {
            var cpu = Load();
            int level = Placed[rng.Next(Placed.Length)].Level;
            var mine = Placed.Where(p => p.Level == level).ToList();
            foreach (var p in mine) if (rng.Next(2) == 0) SetBit(cpu, level, p.Bit);
            int hundreds = rng.Next(2, 9), eggTotal = rng.Next(1, 7), gems = rng.Next(0, 100 * hundreds + 1), eggs = rng.Next(0, eggTotal + 1);
            cpu.SetByte(C.GemHundreds + (uint)level, (byte)hundreds); cpu.SetByte(C.EggTotals + (uint)level, (byte)eggTotal);
            cpu.SetWord(C.LevelIndex, (uint)level);
            cpu.SetWord(C.WadSizes + 16u * (uint)level, (uint)(ReleaseOverlay + C.BlockBytes(Placed)));
            cpu.Regs[4] = (uint)level; cpu.Regs[5] = (uint)gems; cpu.Regs[6] = (uint)eggs;
            cpu.Call(round % 2 == 0 ? l["Percent"] : trampoline["TPercent"]);
            int d = mine.Count(p => p.Kind == YotdObjectiveKind.Dragon), o = mine.Count(p => p.Kind == YotdObjectiveKind.Orb);
            int df = mine.Count(p => p.Kind == YotdObjectiveKind.Dragon && BitSet(cpu, level, p.Bit)), of = mine.Count(p => p.Kind == YotdObjectiveKind.Orb && BitSet(cpu, level, p.Bit));
            int editor = YearOfTheDragonObjectives.Percent([new(ObjectiveLedger.Gem, gems, 100 * hundreds), new(ObjectiveLedger.YotdEgg, eggs, eggTotal), new(ObjectiveLedger.Dragon, df, d), new(ObjectiveLedger.Orb, of, o)]);
            Check((int)cpu.Regs[2] == editor, $"round {round}: the Atlas's percentage {cpu.Regs[2]} = the editor's {editor}");
        }
        // A level without dragons or orbs: exactly the game's.
        {
            var cpu = Load();
            cpu.SetByte(C.GemHundreds + 5, 4); cpu.SetByte(C.EggTotals + 5, 6);
            cpu.Regs[4] = 5; cpu.Regs[5] = 123; cpu.Regs[6] = 2;
            cpu.Call(l["Percent"]);
            Check((int)cpu.Regs[2] == GamePercent(123, 2, 4, 6), "a level without dragons or orbs: the game's own percentage");
            cpu.Regs[4] = 5; cpu.Regs[5] = 1; cpu.Regs[6] = 0;
            cpu.Call(l["Percent"]);
            Check(cpu.Regs[2] == 1, "one gem found: at least 1%, as the game");
        }
        // No program in the level (its overlay without the mark): the game's function.
        {
            var cpu = Load(magic: false);
            cpu.Regs[4] = 1; cpu.Regs[5] = 10; cpu.Regs[6] = 0;
            cpu.Call(trampoline["TPercent"]);
            Check(cpu.Regs[2] == 77 && cpu.Calls.Count == 1 && cpu.Calls[0].At == C.GamePercent, "without the program the game's percentage runs");
            cpu.SetWord(C.LevelIndex, 99);
            cpu.Calls.Clear(); cpu.Call(trampoline["TPercent"]);
            Check(cpu.Calls.Count == 1 && cpu.Calls[0].At == C.GamePercent, "a level number out of range: the game's percentage");
            cpu.SetWord(C.LevelIndex, (uint)C.Places);
            cpu.Calls.Clear(); cpu.Call(trampoline["TPercent"]);
            Check(cpu.Calls.Count == 1 && cpu.Calls[0].At == C.GamePercent, "the game's 40 places only");
        }
        // The extra homeworld (place 37, YearOfTheDragonNewWorld) carries the program too: the Atlas opened there finds it.
        {
            var cpu = Load();
            cpu.SetWord(C.LevelIndex, 37);
            cpu.SetWord(C.WadSizes + 16 * 37, (uint)(ReleaseOverlay + C.BlockBytes(Placed)));
            cpu.SetByte(C.GemHundreds + 5, 4); cpu.SetByte(C.EggTotals + 5, 6);
            cpu.Regs[4] = 5; cpu.Regs[5] = 123; cpu.Regs[6] = 2;
            cpu.Calls.Clear(); cpu.Call(trampoline["TPercent"]);
            Check(!cpu.Calls.Any(c => c.At == C.GamePercent) && (int)cpu.Regs[2] == GamePercent(123, 2, 4, 6), "in the extra homeworld (place 37) the Atlas runs the program");
        }
    }

    static void Sums()
    {
        var t = C.Trampolines(C.BlockBytes(Placed)).Labels;
        var cpu = Load();
        SetBit(cpu, 1, 255); SetBit(cpu, 0, 254); SetBit(cpu, 36, 250); SetBit(cpu, 1, 100);
        cpu.SetWord(ObjectivesCpu.Stack + 0x68, 7); cpu.SetWord(ObjectivesCpu.Stack + 0x58, 148); cpu.Regs[8] = 0x1234;
        cpu.Call(t["TContents"]);
        Check(cpu.Regs[9] == 7 + 3, $"the contents page's eggs found count the 3 dragons and orbs found ({cpu.Regs[9]})");
        Check(cpu.Word(ObjectivesCpu.Stack + 0x58) == 148 + 6, "its eggs placed count the 6 dragons and orbs placed");
        Check(cpu.Regs[8] == 0x1234, "the game's t0 is kept");
        var none = Load(magic: false);
        none.SetWord(ObjectivesCpu.Stack + 0x68, 7); none.SetWord(ObjectivesCpu.Stack + 0x58, 148); none.Regs[8] = 0x1234;
        none.Call(t["TContents"]);
        Check(none.Regs[9] == 7 && none.Word(ObjectivesCpu.Stack + 0x58) == 148 && none.Regs[8] == 0x1234, "without the program the sums are the game's");
    }

    static void Lines()
    {
        var t = C.Trampolines(C.BlockBytes(Placed)).Labels;
        const uint Complete = 0x80150000, frame = 0x80140000;
        // Where the release draws "Total", and "% complete" below it.
        const int step = C.RowStep, Total = 163, Line = 18;
        var cpu = Load();
        cpu.Put(Complete, "1% complete\0"u8);
        SetBit(cpu, 1, 255); SetBit(cpu, 0, 254);
        // The game's own line, then the row under it: each kind's picture with its count beside it.
        string Draw(string hook, int x, int y, int level = 0, bool room = true)
        {
            cpu.Calls.Clear(); cpu.CallTexts.Clear();
            cpu.SetWord(C.Cursor, frame); cpu.SetWord(C.Cursor + 4, frame + (room ? 4096u : 39u));
            (cpu.Regs[19], cpu.Regs[4], cpu.Regs[5], cpu.Regs[6], cpu.Regs[7]) = ((uint)level, Complete, (uint)x, (uint)y, C.TextColour);
            cpu.Call(t[hook]);
            var first = cpu.Calls[0];
            Check(first == (C.DrawText, Complete, (uint)x, (uint)y, C.TextColour, first.Arg5) && cpu.CallTexts[0] == "1% complete", "the \"% complete\" is drawn as the game gave it");
            return GuidebookRow.Read(cpu.Calls.Select((c, i) => (c.At, c.A0, (int)c.A1, (int)c.A2, cpu.CallTexts[i])).Skip(1), cpu.Word, cpu.Word(C.Cursor), frame, C.AddPrimitive, C.DrawText, C.NumberY);
        }
        string row = Draw("TContentsLine", 320, 185);
        Check(row == GuidebookRow.Text(C.Pictures, C.ContentsCentre - step, 185 + C.LineStep, step, "1/2", "1/4"), "the contents page: the whole game's row under it, in the page's middle: " + row);
        row = Draw("TContentsLine", 320, 185, room: false);
        Check(row.StartsWith($"{C.ContentsCentre - step + GuidebookIcons.NumberX},") && row.EndsWith(":1/4"), "a frame without room for the pictures keeps the counts: " + row);
        Check(Draw("TTotalLine", 200, Total) == "" && cpu.Calls.Count == 1, "without the epilogue hint the left-hand page keeps only its \"Total\"");
        // With the game's epilogue hint shown there: beside "% complete" on the left-hand page, clear of "Total" and the hint.
        cpu.SetByte(C.EpilogueFlag, 1); cpu.SetWord(C.EpilogueCount & ~3u, 12u << 16);
        Check(Draw("TContentsLine", 320, Total + Line) == "" && cpu.Calls.Count == 1, "under \"% complete\" there is only the game's epilogue hint then");
        row = Draw("TTotalLine", 200, Total);
        Check(row == GuidebookRow.Text(C.Pictures, C.TotalCentre - step, Total + C.TotalStep, step, "1/2", "1/4"), "the row stands under \"Total\" while the epilogue hint shows: " + row);
        Check(Total + C.TotalStep + C.NumberY == Total + Line && Total + C.TotalStep + GuidebookIcons.Height < C.HintTop, "its counts are on the line of \"% complete\", its pictures end above the hint");
        // The skill points' hint alone (the count below 10) leaves the row where it is.
        cpu.SetWord(C.EpilogueCount & ~3u, 9u << 16);
        Check(Draw("TTotalLine", 200, Total) == "" && Draw("TContentsLine", 320, 185) == GuidebookRow.Text(C.Pictures, C.ContentsCentre - step, 185 + C.LineStep, step, "1/2", "1/4"), "with only the skill points' hint the row stays under \"% complete\"");
        cpu.SetByte(C.EpilogueFlag, 0);
        // A level page (its level in s3): under "% complete", from the same left edge.
        row = Draw("TLevelLine", 64, 180, 1);
        Check(row == GuidebookRow.Text(C.Pictures, 64, 180 + C.LevelLineStep, step, "1/1", "0/2"), "a level page's row: " + row);
        var texts = cpu.Calls.Where(c => c.At == C.DrawText).ToList();
        Check(texts[1].A3 == C.DoneColour && texts[2].A3 == C.TextColour, "a kind all found is drawn in the Atlas's gold");
        // A level with only orbs, one with none.
        row = Draw("TLevelLine", 292, 180, 36);
        Check(row == GuidebookRow.Text(C.Pictures, 292, 180 + C.LevelLineStep, step, null, "0/1"), "a level with only orbs shows only orbs: " + row);
        Check(Draw("TLevelLine", 64, 180, 5) == "" && cpu.Calls.Count == 1, "a level without dragons or orbs: only the game's own line");

        // The pictures on the Atlas's own sheet.
        byte[] atlas = new byte[C.SheetOffset + 2 * C.SheetWords * C.SheetRows];
        SyntheticAtlas().CopyTo(atlas, 0);
        byte[] block = GuidebookIcons.Block(new HudPicture(2, 1, [0x1F, 0x3E0]), new HudPicture(1, 2, [0x7C00, 0x7FFF]));
        byte[] plain = C.PatchAtlas(atlas, C.BlockBytes(Placed)), drawn = C.PatchAtlas(atlas, C.BlockBytes(Placed), block);
        int at = C.SheetOffset + 2 * (C.Pictures.Y * C.SheetWords + C.Pictures.X - C.SheetX);
        Check(Enumerable.Range(0, GuidebookIcons.BlockRows).All(r => drawn.AsSpan(at + 2 * C.SheetWords * r, 32).SequenceEqual(block.AsSpan(32 * r, 32)))
            && drawn.Zip(plain).Count(b => b.First != b.Second) == block.Count(b => b != 0), "the pictures lie on the sheet's empty corner, and nothing else on it changes");
        // Without the program: the game's draw only.
        var none = Load(magic: false);
        none.Put(Complete, "1% complete\0"u8);
        none.Regs[19] = 1; none.Regs[4] = Complete; none.Regs[5] = 64; none.Regs[6] = 180;
        none.Call(t["TLevelLine"]);
        none.Regs[4] = Complete; none.Regs[5] = 320; none.Regs[6] = 185;
        none.Call(t["TContentsLine"]);
        none.Regs[4] = Complete; none.Regs[5] = 200; none.Regs[6] = Total;
        none.Call(t["TTotalLine"]);
        Check(none.Calls.Count == 3 && none.Calls.All(c => c.At == C.DrawText), "without the program the Atlas draws what the game did");
    }

    static void Ledger()
    {
        static ObjectiveCount N(ObjectiveKindInfo k, int f, int t) => new(k, f, t);
        var g = YearOfTheDragonObjectives.Gems; var e = YearOfTheDragonObjectives.Eggs; var bg = YearOfTheDragonObjectives.BonusGems; var be = YearOfTheDragonObjectives.BonusEggs;
        Check(YearOfTheDragonObjectives.Percent([N(g, 15000, 15000), N(e, 148, 148), N(bg, 5000, 5000), N(be, 1, 1)]) == 117, "the release with everything found: 117%");
        Check(YearOfTheDragonObjectives.Percent([N(g, 15000, 15000), N(e, 148, 148), N(bg, 0, 5000), N(be, 0, 1)]) == 100, "every level but the Super Bonus Round: exactly 100%");
        Check(YearOfTheDragonObjectives.Percent([N(g, 15000, 15000), N(e, 148, 148), N(bg, 0, 5000), N(be, 0, 1), N(ObjectiveLedger.Dragon, 2, 2), N(ObjectiveLedger.Orb, 3, 3)]) == 100, "with 2 dragons and 3 orbs found too: exactly 100%");
        Check(YearOfTheDragonObjectives.Percent([N(g, 15000, 15000), N(e, 148, 148), N(bg, 0, 5000), N(be, 0, 1), N(ObjectiveLedger.Dragon, 2, 2), N(ObjectiveLedger.Orb, 2, 3)]) == 99, "one orb missing: never 100%");
        Check(YearOfTheDragonObjectives.Percent([N(g, 15000, 15000), N(e, 148, 148), N(bg, 5000, 5000), N(be, 1, 1), N(ObjectiveLedger.Dragon, 2, 2), N(ObjectiveLedger.Orb, 3, 3)]) == 116, "everything with 5 dragons and orbs: the bonus above 100% (116%)");
        Check(YearOfTheDragonObjectives.Percent([N(g, 1, 15000), N(e, 0, 148)]) == 1 && YearOfTheDragonObjectives.Percent([N(g, 0, 15000), N(e, 0, 148)]) == 0, "nothing found 0%; one gem 1%");
        Check(YearOfTheDragonObjectives.Weight(ObjectiveLedger.Dragon) == 100 && YearOfTheDragonObjectives.Weight(ObjectiveLedger.Orb) == 100 && YearOfTheDragonObjectives.Weight(g) == 1, "a dragon and an orb weigh as an egg (100 gems)");
    }
}
