using System.Buffers.Binary;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The Year of the Dragon fly-in (<see cref="YearOfTheDragonFlyIn"/>), source-free: which levels have one, the edits'
/// switch, the overlay's header word sent through the program (the level's own per-frame function still called), and the
/// program run frame by frame on the test R3000 over a made-up level: it waits for play (loaded, this level, no words on
/// screen), gives the stand-ins their models, flies Spyro down onto the start with the camera held, writes "Entering ..." and
/// "Treasure Found" with the game's centred text, sends each found gem into the basket (its own game's model), counts them,
/// and puts everything back; words on screen end it at once.</summary>
static class YotdFlyInChecks
{
    public static void Run(Action<bool, string> check)
    {
        check(YearOfTheDragonFlyIn.Offered(YearOfTheDragonLevels.All[1]) && !YearOfTheDragonFlyIn.Offered(YearOfTheDragonLevels.All[0])
            && !YearOfTheDragonFlyIn.Offered(YearOfTheDragonLevels.All[6]) && !YearOfTheDragonFlyIn.Offered(YearOfTheDragonLevels.All[5]) && !YearOfTheDragonFlyIn.Offered(YearOfTheDragonLevels.All[7]),
            "Year of the Dragon: a fly-in in Sunny Villa, none in a homeworld, a friend's level, a speedway or a boss's");
        var edits = new YotdEdits();
        var main = edits.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[1], 0));
        check(edits.Find(1, 0) is null && edits.ToJson().Contains("flyIn") == false, "no fly-in: the area stays empty and the file says nothing");
        main.FlyIn = true;
        check(edits.Find(1, 0) is not null && YotdEdits.FromJson(edits.ToJson()).Find(1, 0)?.FlyIn == true, "the switch is kept in the edits file");

        // A made-up level: records at a logic file, two stand-ins' slots, gems found and not.
        const uint Logic = 0x80180000, RecordsOffset = 0x810, Records = Logic + RecordsOffset, Own = 0x80250000;
        int chestRec = 20, slot0 = 21;
        List<(int Alias, int Source)> pairs = [(0x2FE, 0xC8), (0x2E6, 1), (0x300, 0x300)];
        List<YearOfTheDragonFlyIn.Entry> entries = [new(3, 2, 5, 1), new(4, 0, 1, 1), new(5, 3, 10, 1), new(9, 0, 25, 2)];
        var plan = new YearOfTheDragonFlyIn.Plan(1, (int)RecordsOffset, chestRec, slot0, pairs, entries, YearOfTheDragonFlyIn.TitleFor("Sunny Villa"), 300, -400, 500, 700, 64);
        byte[] overlay = new byte[0x1000];
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset), Own);
        byte[] added = YearOfTheDragonFlyIn.AddToOverlay(overlay, "Sunny Villa", plan);
        uint frame = BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(YearOfTheDragonFlyIn.FrameHookOffset));
        check(added.Length % 2048 == 0 && added.Length > overlay.Length && frame >= YearOfTheDragonForeignWriter.OverlayBase + 0x1000, "the program lies in whole sectors after the code and the header's per-frame word names it");
        var back = YearOfTheDragonFlyIn.Read(added);
        check(back is { Level: 1, ChestRecord: 20, FirstSlot: 21 } && back.Entries.Count == 4 && back.Pairs.Count == 3 && back.Title == "Entering Sunny Villa..." && back.ForeignEntries == 1,
            "the plan reads back from the level's code");
        check(YearOfTheDragonFlyIn.AddToOverlay(added, "Sunny Villa", plan).AsSpan().SequenceEqual(added), "a level carrying it already is left as it is");

        var cpu = new Cpu();
        cpu.Put(YearOfTheDragonForeignWriter.OverlayBase + 0x1000, added.AsSpan(0x1000));
        cpu.Stubs[Own] = null; cpu.Stubs[YearOfTheDragonFlyIn.DrawCentred] = null; cpu.Stubs[YearOfTheDragonFlyIn.PlaySound] = null;
        cpu.SetWord(YearOfTheDragonFlyIn.LevelWord, 1); cpu.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 0); cpu.SetWord(YearOfTheDragonFlyIn.LoadPhase, 0xFFFFFFFF);
        cpu.SetWord(YearOfTheDragonFlyIn.LogicFile, Logic); cpu.SetWord(YearOfTheDragonFlyIn.Paused, 1);
        int sx = 64000, sy = 22000, sz = 12000;
        cpu.SetWord(YearOfTheDragonFlyIn.Spyro, (uint)sx); cpu.SetWord(YearOfTheDragonFlyIn.Spyro + 4, (uint)sy); cpu.SetWord(YearOfTheDragonFlyIn.Spyro + 8, (uint)sz);
        cpu.SetWord(YearOfTheDragonFlyIn.Camera + 0x2C, (uint)(sx - 1800)); cpu.SetWord(YearOfTheDragonFlyIn.Camera + 0x30, (uint)sy);
        foreach (var (cls, model) in new[] { (0xC8, 0x80190000u), (1, 0x80191000u), (0x300, 0x80192000u) }) cpu.SetWord(YearOfTheDragonFlyIn.ModelTable + 4 * (uint)cls, model);
        cpu.SetByte(0x80191004, 0x21);   // the gem's sound
        cpu.Put(YearOfTheDragonFlyIn.TreasureFoundText, System.Text.Encoding.ASCII.GetBytes("Treasure Found\0"));   // (the game's words)
        uint Rec(int i) => Records + 0x58 * (uint)i;
        void AtRest(Cpu c, int k) { uint r = Rec(chestRec + k); c.SetWord(r + 0x14, unchecked((uint)-0x100000)); c.SetByte(r + 0x36, YearOfTheDragonForeign.InertClass & 0xFF); c.SetByte(r + 0x37, YearOfTheDragonForeign.InertClass >> 8); c.SetByte(r + 0x48, 0xFD); }
        int Class(Cpu c, int i) => c.Byte(Rec(i) + 0x36) + (c.Byte(Rec(i) + 0x37) << 8);
        bool Rests(Cpu c, int i) => Class(c, i) == YearOfTheDragonForeign.InertClass && c.Byte(Rec(i) + 0x48) == 0xFD && (int)c.Word(Rec(i) + 0x14) == -0x100000;
        for (int k = 0; k <= YearOfTheDragonFlyIn.Slots; k++) AtRest(cpu, k);
        // Gems 3, 5 and 9 found (the level's bits), 4 not.
        uint bits = YearOfTheDragonFlyIn.Bits + 32 * 1;
        cpu.SetWord(bits, (1u << 3) | (1u << 5) | (1u << 9));
        int Phase() => (int)cpu.Word(back!.Level == 1 ? Data() + 72 : 0);
        uint Data() => YearOfTheDragonForeignWriter.OverlayBase + (uint)YearOfTheDragonFlyIn.Find(added);
        void Frame() { cpu.Regs[4] = 1234; cpu.Call(frame); }

        Frame();
        check(Phase() == 0 && cpu.Calls.Count(c => c.At == Own) == 1 && cpu.Calls.First(c => c.At == Own).A0 == 1234, "while words are on screen it waits; the level's own per-frame function is still called with its argument");
        cpu.SetWord(YearOfTheDragonFlyIn.Paused, 0);
        Frame();
        check(Phase() == 1, "once play starts the fly-in starts");
        check(cpu.Word(YearOfTheDragonFlyIn.ModelTable + 4 * 0x2FE) == 0x80190000 && cpu.Word(YearOfTheDragonFlyIn.ModelTable + 4 * 0x2E6) == 0x80191000,
            "the stand-ins borrow the basket's and the gem's models");
        check((int)cpu.Word(YearOfTheDragonFlyIn.Spyro + 8) > sz + 3000, "Spyro starts high above the start");
        check(cpu.CallTexts.Contains("Entering Sunny Villa...") && cpu.Calls.Any(c => c.At == YearOfTheDragonFlyIn.DrawCentred && c.A1 == 256 && c.A3 == YearOfTheDragonFlyIn.TextColour),
            "\"Entering Sunny Villa...\" is written centred with the game's text routine");
        uint cam = cpu.Word(YearOfTheDragonFlyIn.Camera + 0x2C);
        cpu.SetWord(YearOfTheDragonFlyIn.Camera + 0x2C, cam + 5000);
        Frame();
        check(cpu.Word(YearOfTheDragonFlyIn.Camera + 0x2C) == cam, "the camera is held where the level put it");
        int lastZ = int.MaxValue; bool down = true;
        for (int f = 0; f < YearOfTheDragonFlyIn.FlyFrames && Phase() == 1; f++) { int z = (int)cpu.Word(YearOfTheDragonFlyIn.Spyro + 8); down &= z <= lastZ; lastZ = z; Frame(); }
        check(down && Phase() == 2 && (int)cpu.Word(YearOfTheDragonFlyIn.Spyro + 8) == sz && (int)cpu.Word(YearOfTheDragonFlyIn.Spyro) == sx, "he glides down and lands on the start");
        check(cpu.Byte(YearOfTheDragonFlyIn.SpyroYawByte) == 64 && cpu.Word(YearOfTheDragonFlyIn.SpyroYaw12) == 64 * 16, "then he faces the start's heading");
        check((int)cpu.Word(Rec(chestRec) + 0x14) > sz - 1000 && Class(cpu, chestRec) == 0x2FE && cpu.Byte(Rec(chestRec) + 0x48) == 0, "the basket stands by him, in the class with its model");
        check(Enumerable.Range(slot0, YearOfTheDragonFlyIn.Slots).All(i => Rests(cpu, i)), "gems not yet in the air stay put away in a class without a model");
        cpu.CallTexts.Clear();
        int guard = 0;
        HashSet<int> looks = [];
        while (Phase() == 2 && guard++ < 600)
        {
            Frame();
            if (Phase() == 2 && cpu.Byte(Rec(slot0) + 0x48) == 0) looks.Add(Class(cpu, slot0));
        }
        check(Phase() == 3, "every found gem flies into the basket, then it ends");
        check(cpu.Word(Data() + 96) == 5 + 10 + 25, "\"Treasure Found\" counts the gems found (5 + 10 + 25), not the one still lying there");
        check(cpu.CallTexts.Contains("Treasure Found") && cpu.CallTexts.Contains("40"), "\"Treasure Found\" and the count are written");
        check(cpu.Calls.Count(c => c.At == YearOfTheDragonFlyIn.PlaySound && c.A0 == 0x21) == 3, "each gem in the basket makes the gem's sound");
        check(Enumerable.Range(0, YearOfTheDragonFlyIn.Slots + 1).All(k => Rests(cpu, chestRec + k)), "the basket and gems go back far below, put away in a class without a model");
        check(looks.Count > 0 && looks.All(l => l is 0x2E6 or 0x300), "a gem slot shows its gem's own game's model");
        int before = cpu.Calls.Count;
        Frame();
        check(cpu.Calls.Skip(before).All(c => c.At == Own), "afterwards only the level's own function runs");

        // Words on screen (a talk, the pause menu) end a fly-in under way: Spyro on the start.
        var c2 = new Cpu();
        c2.Put(YearOfTheDragonForeignWriter.OverlayBase + 0x1000, added.AsSpan(0x1000));
        c2.Stubs[Own] = null; c2.Stubs[YearOfTheDragonFlyIn.DrawCentred] = null; c2.Stubs[YearOfTheDragonFlyIn.PlaySound] = null;
        c2.SetWord(YearOfTheDragonFlyIn.LevelWord, 1); c2.SetWord(YearOfTheDragonFlyIn.LoadPhase, 0xFFFFFFFF); c2.SetWord(YearOfTheDragonFlyIn.LogicFile, Logic);
        c2.SetWord(YearOfTheDragonFlyIn.Spyro, (uint)sx); c2.SetWord(YearOfTheDragonFlyIn.Spyro + 4, (uint)sy); c2.SetWord(YearOfTheDragonFlyIn.Spyro + 8, (uint)sz);
        c2.Regs[4] = 0; c2.Call(frame); c2.Call(frame);
        c2.SetWord(YearOfTheDragonFlyIn.Paused, 4); c2.Call(frame);
        check((int)c2.Word(Data() + 72) == 3 && (int)c2.Word(YearOfTheDragonFlyIn.Spyro + 8) == sz, "the pause menu ends it at once, Spyro on the start");
        // Another level, or a sub-area: nothing.
        var c3 = new Cpu();
        c3.Put(YearOfTheDragonForeignWriter.OverlayBase + 0x1000, added.AsSpan(0x1000));
        c3.Stubs[Own] = null;
        c3.SetWord(YearOfTheDragonFlyIn.LevelWord, 1); c3.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 2); c3.SetWord(YearOfTheDragonFlyIn.LoadPhase, 0xFFFFFFFF); c3.SetWord(YearOfTheDragonFlyIn.LogicFile, Logic);
        c3.Call(frame);
        check((int)c3.Word(Data() + 72) == 0, "in a sub-area nothing happens");
        c3.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 0); c3.Stubs[YearOfTheDragonFlyIn.DrawCentred] = null; c3.Stubs[YearOfTheDragonFlyIn.PlaySound] = null;
        c3.SetWord(YearOfTheDragonFlyIn.Spyro + 8, (uint)sz); c3.Call(frame); c3.Call(frame);
        bool under = (int)c3.Word(Data() + 72) == 1;
        c3.SetWord(YearOfTheDragonFlyIn.SubAreaWord, 2); c3.SetWord(YearOfTheDragonFlyIn.Spyro + 8, 777); c3.Call(frame);
        check(under && (int)c3.Word(Data() + 72) == 3 && c3.Word(YearOfTheDragonFlyIn.Spyro + 8) == 777, "one under way as Spyro goes into a sub-area is over, and touches nothing there");
    }
}
