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
        Edits();
        Patch();
        ClassTable();
        Writer();
        Plain();
        Radius();
        Console.WriteLine($"YOTD_FOREIGN_FREE_OK checks={checks}");
        return 0;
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
        Check(kinds.Count(k => k.Game == YotdForeignGame.SpyroTheDragon) == 69 && kinds.Count(k => k.Game == YotdForeignGame.Spyro2) == 16,
            "69 of Spyro the Dragon's kinds and 16 of Spyro 2's");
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
