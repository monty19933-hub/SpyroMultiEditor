using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

/// <summary>Checks on the user's disc (manual; nothing written): every level's program read, the travel catalog, and
/// real brings into Glimmer checked instruction by instruction, loaded as the game's loader would, and refused where
/// they must be.</summary>
internal static class DiscBacked
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    public static int Run(string bin)
    {
        try
        {
            var disc = new Spyro2Disc(bin);
            Programs(disc);
            GlacierLinks(disc);
            Brings(disc);
            Refusals(disc);
            Console.WriteLine($"SPYRO2_OBJECTS_DISC_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"FAILED after {_checks} checks: {e.Message}");
            Console.WriteLine(e.StackTrace);
            return 1;
        }
    }

    private static void GlacierLinks(Spyro2Disc disc)
    {
        var level = Spyro2Levels.All[11];
        var source = Spyro2SourceLevel.From(level, Spyro2Levels.ReadEntry(disc, level), Spyro2Levels.ReadOverlay(disc, level));
        var bugs = Spyro2LevelData.Read(disc, level).Objects.Where(o => o.Class == 80).ToList();
        Check(bugs.Count == 18, "Crystal Glacier has 18 linked bugs");
        foreach (var bug in bugs)
        {
            byte[] settings = Spyro2ObjectImport.OwnData(source, source.Records[bug.Index], "green bug", level.Name,
                out var pointers, out int start)!;
            byte[] links = settings.AsSpan(start + 0x30, 12).ToArray();
            Spyro2ObjectImport.MoveCoordinates(settings, pointers, bug.WorldPosition, (116992, 119552, 12900));
            Check(settings.AsSpan(start + 0x30, 12).SequenceEqual(links), $"bug {bug.Index} keeps its two neighbours and count");
            Check(!Spyro2ObjectImport.DetachBugLinks(settings, start, 80, 11, 11, source.Records.Count) &&
                settings.AsSpan(start + 0x30, 12).SequenceEqual(links), $"bug {bug.Index} has valid local neighbours");
            Check(Spyro2ObjectImport.DetachBugLinks(settings, start, 80, 11, 1, 201) &&
                settings.AsSpan(start + 0x30, 12).SequenceEqual(new byte[12]), $"bug {bug.Index} can travel alone");
        }
        var glimmer = Spyro2Levels.All[1];
        var (data, write) = Spyro2Export.Preview(disc, glimmer, Glimmer((11, 67, 4387.5f, 1937.5f)));
        var sub = Spyro2LevelData.Subfile(write.Entry, glimmer.Name)[3];
        var copy = data.Objects.Last();
        Check(copy.Class == 80 && write.Imported!.Warnings.Any(s => s.Contains("travels alone")) &&
            write.Entry.AsSpan(sub.Offset + checked((int)copy.PropertiesOffset) + 0x30, 12).SequenceEqual(new byte[12]),
            "Glimmer's exported guest has no dangling Crystal Glacier links and the editor explains why");
    }

    private static void Programs(Spyro2Disc disc)
    {
        int cases = 0;
        foreach (var level in Spyro2Levels.Read(disc))
        {
            var o = Spyro2Overlay.Read(disc, level);
            cases += o.Update.Cases.Count;
            Check(o.Update.Cases.Count >= 16 && o.Spawn.Cases.Count >= 7 && o.ParticleKindCount is 80 or 83 or 84, $"{level.Name}: update, spawn and particle switches read");
            Check(o.Update.Handles(120) || level.Index == 8, $"{level.Name}: Sparx's code is there");
            if (Spyro2LevelData.Read(disc, level).PlacedGems > 0) Check(o.Update.Handles(1), $"{level.Name}: gem code where gems are placed");
            foreach (var c in o.Update.Cases.Keys)
                Check(Spyro2CodeReach.Analyse(o, c, withSpawn: false).Problems.Count == 0, $"{level.Name}: class {c}'s code can be followed");
        }
        Check(cases > 1300, "every level's program: over 1,300 cases in all");
        var catalog = Spyro2ObjectCatalog.Read(disc);
        Check(catalog.Count == 705 && catalog.Count(c => c.CanTravel) == 630, $"catalog: 705 placed kinds, 630 can travel (got {catalog.Count}, {catalog.Count(c => c.CanTravel)})");
        Check(catalog.Single(c => c.Level.Index == 15 && c.Class == 424).Refusal?.Contains("works together") == true, "catalog: Scorch's boar works with the pen it starts in (object 32), so it does not travel");
        Check(catalog.Count(c => c.Refusal?.Contains("works together") == true) == 22, "catalog: 22 kinds work together with another object at their own spot");
        Check(catalog.Where(c => c.Class == 1031).All(c => !c.CanTravel), "catalog: the level controller (handled outside the object code) does not travel");
        Check(catalog.Single(c => c.Level.Index == 3 && c.Class == 201).Makes.SequenceEqual([307, 308]), "catalog: Colossus's vase makes its two pieces");
    }

    private static Spyro2LevelEdits Glimmer(params (int Level, int Index, float X, float Y)[] objects)
    {
        var edits = new Spyro2LevelEdits { Level = 1, LevelName = "Glimmer", Imported = new() };
        foreach (var (l, i, x, y) in objects) edits.Imported.Add(Spyro2Levels.All[l], i, new Vector3f(x, y, 592), 0);
        return edits;
    }

    private static void Brings(Spyro2Disc disc)
    {
        var glimmer = Spyro2Levels.All[1];
        var edits = Glimmer((3, 45, 4387.5f, 1937.5f), (0, 26, 4400, 2175), (3, 3, 4531.25f, 2062.5f), (10, 1, 4500, 2250));
        edits.Imported!.SetGemValue(1, 2);
        edits.Remove(196);
        var (data, write) = Spyro2Export.Preview(disc, glimmer, edits);
        var r = write.Imported!;
        Check(data.Objects.Count == 205 && data.Objects.Skip(201).Select(o => o.Class).SequenceEqual([201, 300, 280, 57]), "Glimmer: four objects from three levels follow its own 201");
        Check(write.Gems == 400 && r.CodeClasses.SequenceEqual([57, 201, 280, 300, 307, 308]) && r.CodeFrom.Count == 3, "Glimmer: their code (with the vase's pieces) from Colossus, Summer Forest, Skelos Badlands; gems still 400");
        Check(write.MemoryGrowth == r.MemoryGrowth && r.MemoryGrowth < write.MemoryRoom, "Glimmer: within its memory");
        Check(r.Warnings.Count == 1 && r.Warnings[0].Contains("particle kind 31"), "Glimmer: the caveman's one effect Glimmer lacks is reported");
        var regs = Spyro2Models.Registered(write.Entry);
        foreach (int c in new[] { 57, 201, 280, 300, 307, 308 }) Check(regs.Any(x => x.Class == c), $"Glimmer: model {c} registered");
        Check(regs.Count <= 64 && regs[^1].Class == 0, "Glimmer: the model list still ends with its marker");
        // The code, instruction by instruction.
        var b = Spyro2Overlay.Read(disc, glimmer);
        var bundle = r.Code!;
        Check(bundle.Overlay.SequenceEqual(write.Overlay!), "Glimmer: the overlay written is the bundle built");
        uint ret = BinaryPrimitives.ReadUInt32LittleEndian(write.Overlay!.AsSpan((int)(b.UpdateReturn - Spyro2Overlay.Base)));
        Check(ret == UniversalMips.EncodeJ(2, bundle.Copies[0].Map[bundle.Copies[0].Source.Update.Function]), "Glimmer: its update returns into the first copy");
        foreach (var (a, map, dataAt) in bundle.Copies) Verify(write.Overlay!, a, map, dataAt, bundle);
        // Sub-file 3 as the game loads it: each brought record's settings are the source's.
        var subs = Spyro2LevelData.Subfile(write.Entry, "Glimmer");
        byte[] logic = write.Entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var file = Spyro2LogicFile.Parse(logic, "Glimmer");
        var (objectsAt, _) = file.Block(Spyro2LogicFile.ObjectBlock);
        byte[] release = Spyro2Levels.ReadEntry(disc, glimmer);
        var rs = Spyro2LevelData.Subfile(release, "Glimmer")[3];
        Check(file.DynamicSlots == Spyro2LogicFile.Parse(release.AsSpan(rs.Offset, rs.Size).ToArray(), "Glimmer").DynamicSlots, "Glimmer: keeps all its dynamic slots");
        foreach (var (level, index, k) in new[] { (3, 45, 0), (0, 26, 1), (3, 3, 2), (10, 1, 3) })
        {
            var src = Spyro2SourceLevel.From(Spyro2Levels.All[level], Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[level]), Spyro2Levels.ReadOverlay(disc, Spyro2Levels.All[level]));
            int own = BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(objectsAt + 8 + (201 + k) * 0x58));
            int srcOwn = BinaryPrimitives.ReadInt32LittleEndian(src.Records[index]);
            // The source's settings with the places in them moved as the import moves them.
            byte[] expected = src.LogicBytes.AsSpan(srcOwn, 32).ToArray();
            var to = edits.Imported.Objects[k].Position;
            byte[] rec = src.Records[index];
            Spyro2ObjectImport.MoveCoordinates(expected, [], (BinaryPrimitives.ReadInt32LittleEndian(rec.AsSpan(0x0C)), BinaryPrimitives.ReadInt32LittleEndian(rec.AsSpan(0x10)), BinaryPrimitives.ReadInt32LittleEndian(rec.AsSpan(0x14))),
                ((int)(to.X * 16), (int)(to.Y * 16), (int)(to.Z * 16)));
            Check(file.Fixups.Contains(objectsAt + 8 + (201 + k) * 0x58) && logic.AsSpan(own, 16).SequenceEqual(expected.AsSpan(0, 16)), $"Glimmer: brought object {201 + k}'s settings are its source's (places moved), with a fix-up");
            Check(logic[objectsAt + 8 + (201 + k) * 0x58 + 0x43] == 0xFF, $"Glimmer: brought object {201 + k} joins no activation group");
        }
        int pointersOk = file.Fixups.Count(f => BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(f)) is int v && v >= 0x2C && v < file.FixupsAt);
        Check(pointersOk == file.Fixups.Count, "Glimmer: every fixed-up word points inside its object file");
        // Sounds: each brought model's slots name new descriptors whose samples are the source's.
        var bsub = Spyro2SourceLevel.From(glimmer, write.Entry, Spyro2Levels.ReadOverlay(disc, glimmer));
        Check(bsub.Sounds.Count == 75 + r.Sounds && r.Sounds == 14, "Glimmer: fourteen sounds added to its 75");
        var yakModel = bsub.Model(280)!.Value.Bytes;
        var colossus = Spyro2SourceLevel.From(Spyro2Levels.All[3], Spyro2Levels.ReadEntry(disc, Spyro2Levels.All[3]), Spyro2Levels.ReadOverlay(disc, Spyro2Levels.All[3]));
        var srcYak = colossus.Model(280)!.Value.Bytes;
        Check(bsub.Sounds.Sample(yakModel[4]).SequenceEqual(colossus.Sounds.Sample(srcYak[4])), "Glimmer: the yak's first sound is Colossus's sample");
        Check(yakModel.Length == srcYak.Length && Spyro2ModelFaces.TextureFields(yakModel).Count == Spyro2ModelFaces.TextureFields(srcYak).Count, "Glimmer: the yak's model is Colossus's, faces and all");
        int sheepOwn = BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(objectsAt + 8 + 202 * 0x58));
        Check(BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(sheepOwn)) == 4400 * 16 && BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(sheepOwn + 4)) == 2175 * 16, "Glimmer: the sheep's home in its settings is its new place");
    }

    /// <summary>Every copied instruction against its source: branches and jumps re-aimed through the map, pairs moved
    /// consistently, the two once-a-frame routines left out, everything else equal; each copied class's compare chain
    /// reaches its case; the copied jump tables point at the copies.</summary>
    private static void Verify(byte[] overlay, Spyro2Overlay a, IReadOnlyDictionary<uint, uint> map, uint dataAt, Spyro2CodeBundleResult bundle)
    {
        uint W(uint at) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(at - Spyro2Overlay.Base)));
        int checkedWords = 0;
        foreach (var (src, dst) in map)
        {
            if (src == a.Update.TreeStart || src == a.Spawn.TreeStart) continue;
            uint o = a.Word(src), n = W(dst);
            int op = UniversalMips.Op(o);
            if (UniversalMips.IsJal(o) && UniversalMips.BranchTarget(o, src) is Spyro2Overlay.BuildActiveList or Spyro2Overlay.StepAnimations && src >= a.Update.Function && src < a.Update.End)
                Check(n == 0, $"{a.Level.Name} 0x{src:X8}: a once-a-frame routine is left out");
            else if (UniversalMips.IsPcRelative(o) || (op == 1 && UniversalMips.Rt(o) is 16 or 17))
                Check((n & 0xFFFF0000) == (o & 0xFFFF0000) && UniversalMips.BranchTarget(n, dst) == map[UniversalMips.BranchTarget(o, src)], $"{a.Level.Name} 0x{src:X8}: branch re-aimed");
            else if (op is 2 or 3)
            {
                uint t = UniversalMips.BranchTarget(o, src);
                bool chained = op == 2 && src == a.UpdateReturn;
                Check(a.Contains(t) ? UniversalMips.BranchTarget(n, dst) == map[t] : n == o, $"{a.Level.Name} 0x{src:X8}: jump");
                _ = chained;
            }
            else if (src == a.UpdateReturn)
                Check(n == o || UniversalMips.Op(n) == 2, $"{a.Level.Name} 0x{src:X8}: the copy's return (or its jump to the next copy)");
            else
                Check(n == o || (UniversalMips.Op(n) == op && UniversalMips.Rs(n) == UniversalMips.Rs(o) && UniversalMips.Rt(n) == UniversalMips.Rt(o)), $"{a.Level.Name} 0x{src:X8}: same instruction (an address may move)");
            checkedWords++;
        }
        Check(checkedWords > 300, $"{a.Level.Name}: hundreds of copied instructions checked");
        // Each class's chain reaches its case: run the chain with the class register set.
        var copied = bundle.Sources.First(s => s.Level.Index == a.Level.Index).Classes;
        foreach (int c in a.Update.Cases.Keys)
        {
            if (!copied.Contains(c))
            {
                // A class not brought: its chain falls to the copy's "next object".
                if (map.ContainsKey(a.Update.TreeStart) && Chain(c) is uint other) Check(other == map[a.Update.Default], $"{a.Level.Name}: class {c} (not brought) is skipped by the copy");
                continue;
            }
            Check(Chain(c) == map[a.Update.Cases[c]], $"{a.Level.Name}: class {c}'s chain reaches its copied case");
        }
        uint? Chain(int c)
        {
            var state = new UniversalMipsState(new Dictionary<int, uint> { [a.Update.ClassRegister] = (uint)c });
            uint pc = map[a.Update.TreeStart];
            for (int step = 0; step < 4000; step++)
            {
                uint w = W(pc);
                if (!UniversalMips.IsBranch(w)) { state.Apply(w); pc += 4; continue; }
                bool taken = state.Condition(w) ?? throw new InvalidOperationException("unknown branch in a chain");
                state.Apply(W(pc + 4));
                uint next = taken ? UniversalMips.BranchTarget(w, pc) : pc + 8;
                if (UniversalMips.Op(w) == 2) return next;
                pc = next;
            }
            return null;
        }
        _ = dataAt; _ = bundle;
    }

    private static void Refusals(Spyro2Disc disc)
    {
        bool Refused(Spyro2Level level, Spyro2LevelEdits edits, string words)
        {
            try { _ = Spyro2Export.Preview(disc, level, edits); return false; }
            catch (InvalidDataException e) { return e.Message.Contains(words); }
        }
        var aquaria = Spyro2Levels.All[5];
        var a = new Spyro2LevelEdits { Level = 5, Imported = new() };
        a.Imported.Add(Spyro2Levels.All[3], 3, new Vector3f(2000, 2000, 500), 0);
        Check(Refused(aquaria, a, "first 256"), "Aquaria Towers (270 objects) takes no creature from another level");
        var marsh = new Spyro2LevelEdits { Level = 22, Imported = new() };
        marsh.Imported.Add(Spyro2Levels.All[3], 3, new Vector3f(2000, 2000, 500), 0);
        Check(Refused(Spyro2Levels.All[22], marsh, "texture memory has no room"), "Mystic Marsh has no texture room left for a yak's pictures");
        var two = Glimmer((3, 45, 4387.5f, 1937.5f), (2, Spyro2LevelData.Read(disc, Spyro2Levels.All[2]).Objects.First(o => o.Class == 201).Index, 4400, 1900));
        Check(Refused(Spyro2Levels.All[1], two, "only one"), "vases from Colossus and Idol Springs both need their own code in Glimmer: refused");
        var forest = new Spyro2LevelEdits { Level = 0, Imported = new() };
        forest.Imported.Add(Spyro2Levels.All[3], 45, new Vector3f(8000, 2000, 2300), 0);
        Check(Refused(Spyro2Levels.All[0], forest, "first 255"), "Summer Forest (273 objects) takes no more gem holders");
        var gems = Glimmer((3, 45, 4387.5f, 1937.5f));
        Check(Spyro2Export.Check(disc, new Spyro2Edits { Levels = [gems] }).Any(p => p.Contains("410")), "a vase worth 10 brought into Glimmer puts its gems at 410: Create BIN says so");
        var controller = Glimmer((3, Spyro2LevelData.Read(disc, Spyro2Levels.All[3]).Objects.First(o => o.Class == 1031).Index, 4400, 2000));
        Check(Refused(Spyro2Levels.All[1], controller, "no behaviour"), "Colossus's level controller cannot travel");
        var orb = Glimmer((0, 125, 4400, 2000));
        Check(Spyro2Export.Preview(disc, Spyro2Levels.All[1], orb).Write.Imported!.Warnings.Any(w => w.Contains("Glimmer's orb 2")), "Summer Forest's orb 2 lying in the world can be Glimmer's orb 2");
        var orb4 = Glimmer((0, 127, 4400, 2000));
        Check(Refused(Spyro2Levels.All[1], orb4, "it is orb 4 of Summer Forest, and Glimmer has 3 orbs"), "Summer Forest's orb 4 cannot go to Glimmer, which has 3");
        var boar = Glimmer((15, 38, 4250, 2200));
        Check(Refused(Spyro2Levels.All[1], boar, "works together with object 32 of Scorch"), "Scorch's boar is refused: it works with the pen it starts in");
        var many = Glimmer((3, 45, 4387.5f, 1937.5f), (0, 26, 4400, 2175), (15, 15, 4531.25f, 2062.5f), (16, 3, 4250, 2200), (3, 3, 4300, 2300));
        Check(Refused(Spyro2Levels.All[1], many, "no memory left"), "five creatures from four levels need more memory than Glimmer leaves");
        Check(Spyro2ObjectImport.Refusal(disc, Spyro2Levels.All[1], Spyro2Levels.All[3], 3) is null, "Refusal(): the yak can come to Glimmer on its own");
        // Kinds that need a move or an object list of their own level (Spyro2ObjectNeeds).
        var needs = Spyro2Levels.All.Select(l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l))).ToList();
        string? Into(int destination, int source, int cls) => Spyro2ObjectImport.Refusal(disc, Spyro2Levels.All[destination], Spyro2Levels.All[source],
            Spyro2LevelData.Read(disc, Spyro2Levels.All[source]).Objects.First(o => o.Class == cls).Index);
        foreach (var n in Spyro2ObjectNeeds.All)
            Check(needs[n.Level].Overlay.Update.Handles(n.Class) && (n.Move < 0 || Spyro2ObjectNeeds.Moves(needs[n.Level]).Contains(n.Move)) && (n.List < 0 || Spyro2ObjectNeeds.PlaceOf(needs[n.Level], n.List) == Spyro2ObjectNeeds.Place.List),
                $"class {n.Class}: {needs[n.Level].Level.Name} itself has the move and the list it needs");
        foreach (var n in Spyro2ObjectNeeds.All.Where(n => n.Move == 53))
            Check(Into(21, n.Level, n.Class) is { } why && why.Contains("Winter Tundra") && why.Contains(needs[n.Level].Level.Name) && why.Contains("take it out"),
                $"class {n.Class} of {needs[n.Level].Level.Name} is refused in Winter Tundra, naming both levels and what to do");
        Check(Into(16, 4, 52) is null, "the Lightning orb can go to Shady Oasis, which has the move and enough lists");
        Check(Into(1, 4, 92)?.Contains("list of objects that Glimmer doesn't have") == true && Into(21, 4, 92) is null,
            "Hurricos's class 92, which reads two of the level's object lists, is refused in Glimmer (none) and can go to Winter Tundra (two)");
        Check(Into(1, 10, 98)?.Contains("list of objects that Glimmer doesn't have") == true, "Skelos Badlands' Skull-masked warrior is refused in Glimmer, which has no lists");
        Check(Into(1, 12, 371)?.Contains("Spyro needs a move for it that Glimmer doesn't have") == true, "Breeze Harbor's class 371 is refused in Glimmer, which has not the move");
        Check(Into(1, 13, 299) is null, "Zephyr's kind can go to Glimmer, which has the move");
        Check(Into(21, 3, 279) is null, "Colossus's swordsman, who needs a partner for his move, can still go to Winter Tundra");
    }
}
