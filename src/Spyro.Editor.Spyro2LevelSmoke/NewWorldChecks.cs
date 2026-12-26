using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks of Spyro 2's extra homeworld (<see cref="Spyro2NewWorld"/>) without a disc: the plan and its refusals,
/// the edits file, the cave's code run on a small R3000 (delay slots included) for films and the new world's ids, the
/// executable's tables, rows and names on a synthetic executable, and the loading overlay's hook.</summary>
internal static class NewWorldChecks
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    private static int Off(uint a) => (int)(a - 0x80010000) + 0x800;

    public static int Free()
    {
        try
        {
            Plans();
            EditsFile();
            CaveCode();
            FilmLookup();
            Executable();
            Hook();
            Logic();
            // The places as levels of their own (2026-11-30): edited, made new, started, swapped.
            Places();
            CaveSwaps();
            PlaceExecutable();
            LevelCases();
            PlaceLogic();
            Console.WriteLine($"SPYRO2_NEW_WORLD_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private static void Plans()
    {
        var plan = Spyro2NewWorld.Default();
        Check(Spyro2NewWorld.Refusal(plan) == null, "the default plan (Winter Tundra, Dragon Shores' doorway, Mystic Marsh and Cloud Temples) is accepted");
        Check(Spyro2NewWorld.Sources(21).Select(l => l.Name).SequenceEqual(["Mystic Marsh", "Cloud Temples", "Robotica Farms", "Metropolis"]), "Winter Tundra's ordinary levels are the sources");
        Check(Spyro2NewWorld.DoorwayLevels(21).Count == 6, "Winter Tundra has six levels with a doorway in it (bosses have none)");
        Check(Spyro2NewWorld.Sources(0).Count == 6 && Spyro2NewWorld.Sources(9).Count == 8, "Summer Forest and Autumn Plains' ordinary levels");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Home = 1, Levels = plan.Levels }) is { } h && h.Contains("copied from Summer Forest", StringComparison.Ordinal), "a level is not a homeworld to copy");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Levels = [.. plan.Levels, new() { Source = 26, Name = "THIRD" }] }) is { } m && m.Contains("room for 2", StringComparison.Ordinal), "three levels are refused");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Levels = [new() { Source = 22, Name = "A" }, new() { Source = 22, Name = "B" }] }) is { } d && d.Contains("two different", StringComparison.Ordinal), "the same source twice");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Levels = [new() { Source = 1, Name = "A" }] }) is { } s && s.Contains("Mystic Marsh", StringComparison.Ordinal), "a source from another homeworld");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { WayBack = 22, Levels = plan.Levels }) is { } o && o.Contains("four different", StringComparison.Ordinal), "the way back on a copied level's doorway");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Entrance = 28, Levels = plan.Levels }) is { } e && e.Contains("entrance", StringComparison.Ordinal), "Ripto's Arena has no doorway to be the entrance");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Name = "Bad~Name", Levels = plan.Levels }) != null, "a name the game's font can't draw");
        Check(Spyro2NewWorld.Refusal(new Spyro2NewWorldPlan { Home = 0, Entrance = 7, WayBack = 6, Levels = [new() { Source = 1, Name = "A" }, new() { Source = 2, Name = "B" }] }) == null, "Summer Forest with Ocean Speedway's doorway as the entrance");
        Check(Spyro2NewWorld.Ids.SequenceEqual([60, 63, 64]) && Spyro2NewWorld.HomeIndex == 29 && Spyro2NewWorld.LevelIndices.SequenceEqual([30, 31]), "places 29-31, ids 60, 63, 64");
        Check(!Spyro2Homeworlds.LevelIds.Any(Spyro2NewWorld.Ids.Contains), "the new ids are none of the game's levels'");
    }

    private static void EditsFile()
    {
        string dir = Path.Combine(Path.GetTempPath(), "spyro2-new-world-" + Guid.NewGuid().ToString("N"));
        try
        {
            var edits = new Spyro2Edits { NewWorld = Spyro2NewWorld.Default() };
            Check(!edits.IsEmpty, "edits with only a new world are not empty");
            string path = Path.Combine(dir, Spyro2Edits.FileName);
            edits.Write(path);
            string json = File.ReadAllText(path);
            Check(json.Contains("\"newWorld\"", StringComparison.Ordinal) && json.Contains("\"wayBack\": 25", StringComparison.Ordinal), "saved as newWorld in the edits file");
            var back = Spyro2Edits.Read(path);
            Check(back.NewWorld is { Home: 21, Entrance: 27, WayBack: 25 } w && w.Levels.Select(l => l.Source).SequenceEqual([22, 23]) && w.Levels[1].Name == "Prism Peaks", "read back");
            Check(new Spyro2Edits().IsEmpty && !File.ReadAllText(path).Contains("null", StringComparison.Ordinal), "no new world: nothing written for it");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>The cave's code on a small R3000 (registers, delay slots) over a sparse memory.</summary>
    private static void CaveCode()
    {
        uint[] code = Spyro2NewWorld.CaveCode();
        Check(Spyro2NewWorld.Code + 4 * (uint)code.Length <= Spyro2NewWorld.FilmRows, "the code fits before the rows");
        Check(Spyro2NewWorld.NamePool < Spyro2NewWorld.CaveEnd && Spyro2NewWorld.CaveEnd - Spyro2NewWorld.Cave == 504, "the cave is the 504-byte library function");
        foreach (var (index, id, wantNew) in new[] { (29, 70, false), (30, 71, false), (31, 72, false), (29, 60, true), (30, 63, true), (31, 64, true), (30, 60, false), (5, 22, false), (40, 81, false) })
        {
            var mem = new Dictionary<uint, byte>();
            void W(uint a, uint v) { for (int k = 0; k < 4; k++) mem[a + (uint)k] = (byte)(v >> (8 * k)); }
            uint R(uint a) { uint v = 0; for (int k = 0; k < 4; k++) v |= (uint)(mem.TryGetValue(a + (uint)k, out var b) ? b : 0) << (8 * k); return v; }
            for (int k = 0; k < code.Length; k++) W(Spyro2NewWorld.Code + 4 * (uint)k, code[k]);
            for (int k = 0; k < 12; k++) { W(Spyro2NewWorld.FilmRows + 4 * (uint)k, 0x1000u + (uint)k); W(Spyro2NewWorld.NewRows + 4 * (uint)k, 0x2000u + (uint)k); }
            for (int k = 0; k < 3; k++) mem[Spyro2NewWorld.IdBytes + (uint)k] = (byte)Spyro2NewWorld.Ids[k];
            var reg = new uint[32];
            reg[2] = (uint)index; reg[5] = (uint)id; reg[31] = 0xDEAD0000; reg[24] = 77; reg[4] = 0xA0A0;
            uint pc = Spyro2NewWorld.Code; uint? next = null; int steps = 0;
            while (pc != 0xDEAD0000 && steps++ < 400)
            {
                uint w = R(pc), op = w >> 26, rs = (w >> 21) & 31, rt = (w >> 16) & 31, rd = (w >> 11) & 31;
                short imm = (short)(w & 0xFFFF);
                uint target = pc + 4; bool branch = false; uint dest = 0;
                switch (op)
                {
                    case 0 when (w & 63) == 0x21: reg[rd] = reg[rs] + reg[rt]; break;
                    case 0 when (w & 63) == 8: branch = true; dest = reg[rs]; break;
                    case 0 when w == 0: break;
                    case 4: if (reg[rs] == reg[rt]) { branch = true; dest = pc + 4 + (uint)(imm << 2); } break;
                    case 5: if (reg[rs] != reg[rt]) { branch = true; dest = pc + 4 + (uint)(imm << 2); } break;
                    case 9: reg[rt] = reg[rs] + (uint)imm; break;
                    case 11: reg[rt] = reg[rs] < (uint)(int)imm ? 1u : 0u; break;
                    case 15: reg[rt] = (uint)(w & 0xFFFF) << 16; break;
                    case 35: reg[rt] = R(reg[rs] + (uint)imm); break;
                    case 36: reg[rt] = mem.TryGetValue(reg[rs] + (uint)imm, out var bb) ? bb : 0u; break;
                    case 43: W(reg[rs] + (uint)imm, reg[rt]); break;
                    default: throw new InvalidOperationException($"unexpected instruction {w:x8}");
                }
                reg[0] = 0;
                if (next is { } n) { pc = n; next = null; }
                else pc = target;
                if (branch) next = dest;
            }
            Check(steps < 400, "the code returns");
            Check(R(0x80066F54) == (uint)index, $"the index is stored (index {index})");
            uint want = wantNew ? 0x2000u : 0x1000u;
            Check(Enumerable.Range(0, 12).All(k => R(Spyro2NewWorld.RamRows + 4 * (uint)k) == want + (uint)k), $"index {index}, id {id}: the {(wantNew ? "new world's" : "films'")} rows in RAM rows 72-77");
            Check(reg[5] == (uint)id && reg[4] == 0xA0A0 && reg[29] == 0, "a0, a1 and sp kept");
        }
    }

    /// <summary>As much of the loading overlay as the hook looks at: its level store and three words of its film lookup.</summary>
    private static byte[] LoadingOverlay()
    {
        byte[] overlay = new byte[0x7000];
        int film = (int)(Spyro2NewWorld.FilmLookup - Spyro2NewWorld.LoadingOverlayBase);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(film + 12), 0x28420046);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(film + 44), 0xACA20000);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(film + 88), 0x00001021);
        return overlay;
    }

    /// <summary>The film lookup run word by word (delay slots, and no value used in the word after its load): a level's own
    /// films and New Game's opening films keep their numbers, a new level's place among the opening films gives none.</summary>
    private static void FilmLookup()
    {
        uint[] code = Spyro2NewWorld.FilmLookupCode();
        Check(code.Length == 12, "the film lookup fits the game's twelve words");
        foreach (var (id, number, part, want) in new[] { (51, 28, 0, 28), (51, 29, 0, 29), (62, 34, 2, 34), (62, 35, 0, 35), (11, 0, 0, 0), (60, 36, 0, -1), (60, 37, 0, -1), (63, 41, 0, -1), (63, 42, 3, -1), (64, 46, 0, -1), (64, 47, 0, -1), (55, 256, 0, -1),
            (70, 36, 0, 36), (70, 36, 1, 37), (71, 41, 1, 42), (72, 46, 0, 46), (81, 86, 1, 87) })
        {
            var reg = new uint[32];
            reg[2] = (uint)number; reg[5] = 0x80068C3C; reg[17] = 1; reg[4] = 0xA0A0;
            uint kept = (uint)number, loaded = 0; int at = 0, next = -1, steps = 0;
            while (at < code.Length && steps++ < 40)
            {
                uint w = code[at], op = w >> 26, rs = (w >> 21) & 31, rt = (w >> 16) & 31, rd = (w >> 11) & 31, was = loaded;
                short imm = (short)(w & 0xFFFF); int to = -1; loaded = 0;
                if (was != 0) Check(rs != was && !(rt == was && op is 0 or 4 or 5 or 43), $"word {at} does not use what the word before loads");
                switch (op)
                {
                    case 0: if (w != 0) reg[rd] = reg[rs] + reg[rt]; break;
                    case 4: if (reg[rs] == reg[rt]) to = at + 1 + imm; break;
                    case 5: if (reg[rs] != reg[rt]) to = at + 1 + imm; break;
                    case 9: reg[rt] = reg[rs] + (uint)imm; break;
                    case 10: reg[rt] = (int)reg[rs] < imm ? 1u : 0u; break;
                    case 11: reg[rt] = reg[rs] < (uint)(int)imm ? 1u : 0u; break;
                    case 15: reg[rt] = (w & 0xFFFF) << 16; break;
                    case 35: reg[rt] = (reg[rs] + (uint)imm) switch { 0x80066F90 => (uint)id, 0x80067118 => (uint)part, var a => throw new InvalidOperationException($"reads {a:x8}") }; loaded = rt; break;
                    case 43: if (reg[rs] + (uint)imm != 0x80068C3C) throw new InvalidOperationException("writes elsewhere"); kept = reg[rt]; break;
                    default: throw new InvalidOperationException($"unexpected instruction {w:x8}");
                }
                reg[0] = 0;
                (at, next) = next >= 0 ? (next, -1) : (at + 1, to);
            }
            Check(want < 0 ? at == 21 : at == 12 && kept == (uint)want, $"level id {id}, film {number}: {(want < 0 ? "none" : $"film {want}")}");
            Check(reg[4] == 0xA0A0 && reg[5] == 0x80068C3C && reg[17] == 1, $"level id {id}: a0, a1 and s1 kept");
        }
    }

    private static byte[] SyntheticExe()
    {
        byte[] exe = new byte[Spyro2Disc.ExecutableBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(Spyro2NewWorld.Cave)), Spyro2NewWorld.ReleaseCaveFirstWord);
        foreach (var (address, stride) in Spyro2NewWorld.Tables)
            for (int i = 0; i < 29; i++)
                for (int k = 0; k < stride; k++) exe[Off(address) + stride * i + k] = (byte)(i * 7 + k + 1);
        for (int i = 0; i < 29; i++) { exe[Off(Spyro2NewWorld.HomeworldIds) + i] = (byte)(i < 9 ? 10 : i < 21 ? 30 : 50); exe[Off(Spyro2NewWorld.IndexToId) + i] = (byte)Spyro2Homeworlds.LevelIds[i]; }
        for (int i = 0; i < 29; i++) exe[Off(Spyro2NewWorld.IdToIndex) + Spyro2Homeworlds.LevelIds[i]] = (byte)i;
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(Spyro2NewWorld.GuideArrow)), Spyro2NewWorld.GuideArrowWorlds3);
        exe[Off(Spyro2NewWorld.GuideCounts)] = 9; exe[Off(Spyro2NewWorld.GuideCounts) + 1] = 12; exe[Off(Spyro2NewWorld.GuideCounts) + 2] = 7;
        exe[Off(Spyro2NewWorld.GuidePictures) + 2] = 0x47;
        return exe;
    }

    private static void Executable()
    {
        var plan = Spyro2NewWorld.Default();
        byte[] exe = SyntheticExe();
        var films = Enumerable.Range(0, 6).Select(k => (0x100000 * (k + 1), 0x800 * (k + 1))).ToList();
        var rows = Enumerable.Range(0, 6).Select(k => (0x7000000 + 0x10000 * k, 0x1000 + k)).ToList();
        byte[] r = Spyro2NewWorld.Executable(exe, plan, films, rows);
        int[] sources = [21, 22, 23], places = [29, 30, 31];
        foreach (var (address, stride) in Spyro2NewWorld.Tables)
            for (int k = 0; k < 3; k++)
                if (address != Spyro2NewWorld.ReturnSlots || k > 0)
                    Check(r.AsSpan(Off(address) + stride * places[k], stride).SequenceEqual(exe.AsSpan(Off(address) + stride * sources[k], stride)), $"table {address:X8}: place {places[k]} has {sources[k]}'s entry");
        Check(places.All(p => r[Off(Spyro2NewWorld.HomeworldIds) + p] == 60), "the new places' homeworld is the new homeworld (id 60)");
        Check(Enumerable.Range(0, 3).All(k => r[Off(Spyro2NewWorld.IndexToId) + places[k]] == Spyro2NewWorld.Ids[k] && r[Off(Spyro2NewWorld.IdToIndex) + Spyro2NewWorld.Ids[k]] == places[k]), "ids and indices both ways");
        Check(r[Off(Spyro2NewWorld.ReturnSlots) + 29] == exe[Off(Spyro2NewWorld.ReturnSlots) + 27], "leaving the new homeworld: Dragon Shores' doorway place");
        Check(r[Off(Spyro2NewWorld.ReturnSlots) + 21] == exe[Off(Spyro2NewWorld.ReturnSlots) + 25], "arriving from Winter Tundra: Robotica Farms' doorway place");
        Check(Enumerable.Range(0, 6).All(k => BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.FilmRows) + 8 * k)) == films[k].Item1 && BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.NewRows) + 8 * k + 4)) == rows[k].Item2), "the films' and the new world's rows");
        var code = Spyro2NewWorld.CaveCode();
        Check(Enumerable.Range(0, code.Length).All(k => BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.Code) + 4 * k)) == code[k]), "the cave's code");
        string Name(int index)
        {
            uint p = BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.Names) + 4 * index));
            int at = Off(p), end = Array.IndexOf(r, (byte)0, at);
            return p >= Spyro2NewWorld.NamePool && p < Spyro2NewWorld.CaveEnd ? Encoding.Latin1.GetString(r, at, end - at) : "";
        }
        Check(r[Off(Spyro2NewWorld.GuideCounts) + 3] == 3 && r[Off(Spyro2NewWorld.GuideStarts) + 3] == 29 && r[Off(Spyro2NewWorld.GuidePictures) + 3] == 0x47, "the Guidebook's fourth world: three places from 29, Winter Tundra's picture");
        Check(r.AsSpan(Off(Spyro2NewWorld.GuideOrder) + 29, 3).SequenceEqual(new byte[] { 29, 30, 31 }) && BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.GuideArrow))) == Spyro2NewWorld.GuideArrowWorlds4, "the order list and the arrow past Winter Tundra");
        Check(Name(29) == "CRYSTAL ISLES" && Name(30) == "GLASS GROTTO" && Name(31) == "PRISM PEAKS", "names in the cave, in the game's capitals");
        Check(r.AsSpan(0, Off(Spyro2NewWorld.Cave)).SequenceEqual(exe.AsSpan(0, Off(Spyro2NewWorld.Cave))) || Spyro2NewWorld.Tables.Any(), "bytes outside the tables and cave kept");
        bool refused = false;
        try { Spyro2NewWorld.Executable(r, plan, films, rows); } catch (InvalidDataException) { refused = true; }
        Check(refused, "an executable that already has the new world is refused");
        refused = false;
        byte[] other = SyntheticExe(); other[Off(Spyro2NewWorld.Cave)] ^= 1;
        try { Spyro2NewWorld.Executable(other, plan, films, rows); } catch (InvalidDataException) { refused = true; }
        Check(refused, "another version's library code is refused");
        // One level: the second place repeats it (nothing leads there).
        var one = new Spyro2NewWorldPlan { Levels = [new() { Source = 26, Name = "Metro" }] };
        byte[] r1 = Spyro2NewWorld.Executable(exe, one, films, rows);
        Check(r1[Off(0x800647F4) + 30] == exe[Off(0x800647F4) + 26] && r1[Off(0x800647F4) + 31] == exe[Off(0x800647F4) + 26], "one level: both places copy it");
    }

    private static void Hook()
    {
        byte[] overlay = LoadingOverlay();
        int at = (int)(Spyro2NewWorld.LevelStore - Spyro2NewWorld.LoadingOverlayBase);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at), 0x3C018006);       // lui at,0x8006
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at + 4), 0xAC226F54);   // sw v0,0x6F54(at)
        byte[] hooked = Spyro2NewWorld.HookLoadingOverlay(overlay);
        Check(BinaryPrimitives.ReadUInt32LittleEndian(hooked.AsSpan(at)) == 0x0C000000 + (Spyro2NewWorld.Code >> 2 & 0x3FFFFFF) && BinaryPrimitives.ReadUInt32LittleEndian(hooked.AsSpan(at + 4)) == 0, "the loading overlay calls the cave where it stored the index");
        int film = (int)(Spyro2NewWorld.FilmLookup - Spyro2NewWorld.LoadingOverlayBase), after = film + 4 * Spyro2NewWorld.FilmLookupCode().Length;
        Check(hooked.AsSpan(0, at).SequenceEqual(overlay.AsSpan(0, at)) && hooked.AsSpan(at + 8, film - at - 8).SequenceEqual(overlay.AsSpan(at + 8, film - at - 8)) && hooked.AsSpan(after).SequenceEqual(overlay.AsSpan(after)), "nothing else changes");
        Check(Spyro2NewWorld.FilmLookupCode().Select((w, k) => BinaryPrimitives.ReadUInt32LittleEndian(hooked.AsSpan(film + 4 * k)) == w).All(same => same), "a new level looks up no opening film");
        bool refused = false;
        try { Spyro2NewWorld.HookLoadingOverlay(hooked); } catch (InvalidDataException) { refused = true; }
        Check(refused, "a loading overlay that is not the release's is refused");
        refused = false;
        byte[] other = (byte[])overlay.Clone(); other[film + 12] ^= 1;
        try { Spyro2NewWorld.HookLoadingOverlay(other); } catch (InvalidDataException) { refused = true; }
        Check(refused, "one whose film lookup is not the release's too");
    }

    /// <summary>The extra homeworld's places are levels of the editor's own: indices 29-31, their templates' entries, the
    /// plan's names, in the new homeworld; edits for them are read back; none without a plan.</summary>
    private static void Places()
    {
        var plan = Spyro2NewWorld.Default();
        var places = Spyro2NewWorld.Places(plan);
        Check(places.Select(p => p.Index).SequenceEqual([29, 30, 31]) && places.Select(p => p.TemplateIndex).SequenceEqual([21, 22, 23]), "places 29-31 made from Winter Tundra, Mystic Marsh and Cloud Temples");
        Check(places.All(p => p.IsExtraPlace && p.Homeworld == plan.Name) && places[0].IsHomeworld && places[1].Kind == Spyro2LevelKind.Level, "each in the new homeworld, the first its homeworld");
        Check(places.Select(p => p.Name).SequenceEqual([plan.Name, "Glass Grotto", "Prism Peaks"]), "named as the plan names them");
        Check(places.All(p => p.DataEntry == Spyro2Levels.All[p.TemplateIndex].DataEntry && p.OverlayEntry == Spyro2Levels.All[p.TemplateIndex].OverlayEntry && p.DataSha256 == Spyro2Levels.All[p.TemplateIndex].DataSha256), "each reads its template's code and data from the disc");
        Check(Spyro2Levels.All.All(l => !l.IsExtraPlace && l.TemplateIndex == l.Index), "the game's own levels are their own templates");
        Check(Spyro2NewWorld.LevelOf(30, plan).Name == "Glass Grotto" && Spyro2NewWorld.LevelOf(5, plan) == Spyro2Levels.All[5] && Spyro2NewWorld.FindLevel(30, null) == null && Spyro2NewWorld.Places(null).Count == 0, "found by index only with an extra homeworld");
        Check(Spyro2NewWorld.Places(new Spyro2NewWorldPlan { Levels = [new() { Source = 26, Name = "Metro" }] }).Count == 2, "a plan with one level: two places");
        Check(Spyro2Homeworlds.DoorwayCount(places[0]) == 6 && Spyro2Homeworlds.Takes(places[0]) && Spyro2Homeworlds.BossOf(places[0]) == null, "its homeworld has Winter Tundra's six doorways and no boss's door");
        Check(Spyro2FlyIn.Refusal(places[1]) == null && Spyro2FlyIn.Refusal(places[0]) != null, "its levels can have a fly-in, its homeworld not");
        var edits = new Spyro2Edits { NewWorld = plan };
        edits.For(places[1]).Move(3, new(1, 2, 3));
        Spyro2LookEditing.SetName(edits, places[2], "Prism Pass");
        Check(edits.NewWorld!.Levels[1].Name == "Prism Pass" && edits.LevelOf(31).Name == "Prism Pass" && edits.Find(31) is null, "renaming a place renames it in the plan");
        string dir = Path.Combine(Path.GetTempPath(), "spyro2-places-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(dir, Spyro2Edits.FileName);
            edits.Write(path);
            var back = Spyro2Edits.Read(path);
            Check(back.Find(30) is { LevelName: "Glass Grotto" } l && l.Find(3)?.Position is { X: 1 }, "a place's edits saved and read back");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"level\": 30", "\"level\": 32", StringComparison.Ordinal));
            bool refused = false;
            try { Spyro2Edits.Read(path); } catch (InvalidDataException) { refused = true; }
            Check(refused, "a level past the extra homeworld's is refused");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    /// <summary>The cave as a level loads: the places it swaps take the new homeworld's 8 bytes for the new world's places,
    /// the game's for any other (as the game reads them only after the cave has run: proven in the emulator).</summary>
    private static void CaveSwaps()
    {
        uint[] code = Spyro2NewWorld.CaveCode();
        Check(code.Length <= 40 && Spyro2NewWorld.NamePool + 72 <= Spyro2NewWorld.CaveEnd, "the code, rows, swaps and room for three names fit the cave");
        foreach (var (index, id, wantNew) in new[] { (29, 60, true), (30, 63, true), (31, 64, true), (21, 50, false), (22, 51, false), (29, 70, false) })
        {
            var mem = new Dictionary<uint, byte>();
            void W(uint a, uint v) { for (int k = 0; k < 4; k++) mem[a + (uint)k] = (byte)(v >> (8 * k)); }
            uint R(uint a) { uint v = 0; for (int k = 0; k < 4; k++) v |= (uint)(mem.TryGetValue(a + (uint)k, out var b) ? b : 0) << (8 * k); return v; }
            for (int k = 0; k < code.Length; k++) W(Spyro2NewWorld.Code + 4 * (uint)k, code[k]);
            for (int k = 0; k < 3; k++) mem[Spyro2NewWorld.IdBytes + (uint)k] = (byte)Spyro2NewWorld.Ids[k];
            uint[] targets = [0x80064AEC, 0x80064B04, 0x80064B6C];
            for (int k = 0; k < targets.Length; k++)
            {
                W(Spyro2NewWorld.SwapTargets + 4 * (uint)k, targets[k]);
                W(Spyro2NewWorld.SwapNormal + 8 * (uint)k, 0x11110000u + (uint)k); W(Spyro2NewWorld.SwapNormal + 8 * (uint)k + 4, 0x22220000u + (uint)k);
                W(Spyro2NewWorld.SwapNew + 8 * (uint)k, 0x33330000u + (uint)k); W(Spyro2NewWorld.SwapNew + 8 * (uint)k + 4, 0x44440000u + (uint)k);
                W(targets[k], 0xDEADDEAD); W(targets[k] + 4, 0xDEADDEAD);
            }
            W(0x80064B74, 0xBEEFBEEF);
            var reg = new uint[32];
            reg[2] = (uint)index; reg[5] = (uint)id; reg[31] = 0xDEAD0000; reg[4] = 0xA0A0;
            uint pc = Spyro2NewWorld.Code; uint? next = null; int steps = 0;
            while (pc != 0xDEAD0000 && steps++ < 600)
            {
                uint w = R(pc), op = w >> 26, rs = (w >> 21) & 31, rt = (w >> 16) & 31, rd = (w >> 11) & 31;
                short imm = (short)(w & 0xFFFF);
                bool branch = false; uint dest = 0;
                switch (op)
                {
                    case 0 when (w & 63) == 0x21: reg[rd] = reg[rs] + reg[rt]; break;
                    case 0 when (w & 63) == 8: branch = true; dest = reg[rs]; break;
                    case 0 when w == 0: break;
                    case 4: if (reg[rs] == reg[rt]) { branch = true; dest = pc + 4 + (uint)(imm << 2); } break;
                    case 5: if (reg[rs] != reg[rt]) { branch = true; dest = pc + 4 + (uint)(imm << 2); } break;
                    case 9: reg[rt] = reg[rs] + (uint)imm; break;
                    case 11: reg[rt] = reg[rs] < (uint)(int)imm ? 1u : 0u; break;
                    case 15: reg[rt] = (uint)(w & 0xFFFF) << 16; break;
                    case 35: reg[rt] = R(reg[rs] + (uint)imm); break;
                    case 36: reg[rt] = mem.TryGetValue(reg[rs] + (uint)imm, out var bb) ? bb : 0u; break;
                    case 43: W(reg[rs] + (uint)imm, reg[rt]); break;
                    default: throw new InvalidOperationException($"unexpected instruction {w:x8}");
                }
                reg[0] = 0;
                if (next is { } n) { pc = n; next = null; } else pc += 4;
                if (branch) next = dest;
            }
            Check(steps < 600 && R(0x80066F54) == (uint)index, $"index {index}, id {id}: the code returns, the index stored");
            uint a = wantNew ? 0x33330000u : 0x11110000u, b = wantNew ? 0x44440000u : 0x22220000u;
            Check(Enumerable.Range(0, targets.Length).All(k => R(targets[k]) == a + (uint)k && R(targets[k] + 4) == b + (uint)k), $"index {index}, id {id}: each place set to the {(wantNew ? "new homeworld's" : "game's")}");
            Check(R(0x80064B74) == 0xBEEFBEEF && reg[5] == (uint)id && reg[4] == 0xA0A0, $"index {index}: nothing past the places, a0 and a1 kept");
        }
        // Every load's value used two instructions on (the R3000's load delay).
        for (int k = 0; k + 1 < code.Length; k++)
        {
            uint w = code[k], op = w >> 26, rt = (w >> 16) & 31, n = code[k + 1];
            if (op is not (35 or 36) || rt == 0) continue;
            uint nop = n >> 26, nrs = (n >> 21) & 31, nrt = (n >> 16) & 31;
            bool reads = nrs == rt || ((nop == 0 || nop is 4 or 5 || nop >= 40) && nrt == rt);
            Check(!reads, $"the cave's word {k + 1} does not use the value word {k} loads");
        }
    }

    /// <summary>The executable with places of their own: a place's song and fall height (after its template's are copied),
    /// and the swaps from the new homeworld's ground (its return places by doorway, its load places).</summary>
    private static void PlaceExecutable()
    {
        var plan = Spyro2NewWorld.Default();
        byte[] exe = SyntheticExe();
        for (int i = 0; i < 29; i++) exe[Off(Spyro2NewWorld.ReturnSlots) + i] = (byte)(i % 25);
        var films = Enumerable.Range(0, 6).Select(k => (0x100000 * (k + 1), 0x800 * (k + 1))).ToList();
        var rows = Enumerable.Range(0, 6).Select(k => (0x7000000 + 0x10000 * k, 0x1000 + k)).ToList();
        var edits = new Spyro2Edits { NewWorld = plan };
        edits.For(Spyro2NewWorld.LevelOf(30, plan)).EnsureLook().Song = 12;
        var ground = new Spyro2NewGround { Level = 30, Sectors = [1], FallHeight = 777 };
        edits.For(Spyro2NewWorld.LevelOf(30, plan)).NewGround = ground;
        edits.For(Spyro2NewWorld.LevelOf(29, plan)).NewGround = new Spyro2NewGround
        {
            Level = 29, Sectors = [1], FallHeight = 500,
            Returns = [[0, 22, 4000, 8000, 1200, 100], [0, 23, 4400, 8400, 1240, 200], [0, 25, 4800, 8800, 1280, 300], [0, 26, 1, 1, 1, 1], [1, 6, 5200, 9200, 1320, 400], [1, 7, 5600, 9600, 1360, 500]],
        };
        byte[] r = Spyro2NewWorld.Executable(exe, plan, films, rows, edits);
        Check(r[Off(Spyro2Music.LevelSongsAddress) + 30] == 12 && r[Off(Spyro2Music.LevelSongsAddress) + 31] == exe[Off(Spyro2Music.LevelSongsAddress) + 23], "a place's own song; another keeps its template's");
        Check(BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.FallHeightTable) + 4 * 30)) == 777, "a place's new ground gives its own fall height (not its template's)");
        var swaps = Spyro2NewWorld.Swaps(r, plan, edits.Find(29)!.NewGround);
        uint Target(int k) => BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(Off(Spyro2NewWorld.SwapTargets) + 4 * k));
        uint slot22 = Spyro2Homeworlds.PlaceTable + 8u * exe[Off(Spyro2NewWorld.ReturnSlots) + 22];
        Check(Target(0) == slot22 && Target(1) == Spyro2Homeworlds.PlaceTable + 8u * exe[Off(Spyro2NewWorld.ReturnSlots) + 23] && Target(2) == Spyro2Homeworlds.PlaceTable + 8u * exe[Off(Spyro2NewWorld.ReturnSlots) + 25], "swapped: walking out of each new level (its template's slot) and arriving from Winter Tundra (the way back's)");
        Check(Target(3) == Spyro2Homeworlds.LoadPlaceTable + 48 && Target(4) == Spyro2Homeworlds.LoadPlaceTable + 56 && Target(5) == 0 && Target(6) == 0, "and the new homeworld's load places; then the end");
        Check(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(Off(Spyro2NewWorld.SwapNew))) == 1000 && BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(Off(Spyro2NewWorld.SwapNew) + 2)) == 2000 && BinaryPrimitives.ReadInt16LittleEndian(r.AsSpan(Off(Spyro2NewWorld.SwapNew) + 6)) == 100, "the new homeworld's place in the game's layout (quarters, heading)");
        Check(r.AsSpan(Off(Spyro2NewWorld.SwapNormal), 8).SequenceEqual(r.AsSpan((int)(slot22 - 0x80010000) + 0x800, 8)), "the game's own place kept to put back");
        Check(swaps.Count == 5 && Spyro2NewWorld.Swaps(r, plan, null).Count == 0, "five places; none without a ground of its own");
        // The new homeworld kept on its template's own ground while the template has a new one (its places moved): the
        // release's places come back while the new world loads.
        byte[] moved = (byte[])exe.Clone();
        BinaryPrimitives.WriteUInt16LittleEndian(moved.AsSpan((int)(slot22 - 0x80010000) + 0x800), 4321);
        var back = Spyro2NewWorld.Swaps(moved, plan, null, exe);
        Check(back.Count == 1 && back[0].Target == slot22 && back[0].New.AsSpan().SequenceEqual(exe.AsSpan((int)(slot22 - 0x80010000) + 0x800, 8))
            && BinaryPrimitives.ReadUInt16LittleEndian(back[0].Normal) == 4321, "on its template's own ground: the release's places while it loads (the template's new ones otherwise)");
        byte[] plain = Spyro2NewWorld.Executable(exe, plan, films, rows);
        Check(BinaryPrimitives.ReadUInt32LittleEndian(plain.AsSpan(Off(Spyro2NewWorld.SwapTargets))) == 0, "no edits: nothing swapped");
    }

    /// <summary>The loading overlay's level switch: each new place starts its template's code (its case), so its objects,
    /// people and fly-in run; ids without a case (the films') keep none.</summary>
    private static void LevelCases()
    {
        var plan = Spyro2NewWorld.Default();
        byte[] overlay = LoadingOverlay();
        int at = (int)(Spyro2NewWorld.LevelStore - Spyro2NewWorld.LoadingOverlayBase);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at), 0x3C018006);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at + 4), 0xAC226F54);
        int Case(int id) => (int)(Spyro2NewWorld.LevelCases - Spyro2NewWorld.LoadingOverlayBase) + 4 * (id - Spyro2NewWorld.FirstCaseId);
        for (int id = Spyro2NewWorld.FirstCaseId; id < Spyro2NewWorld.FirstCaseId + Spyro2NewWorld.CaseCount; id++)
            BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(Case(id)), Spyro2Homeworlds.LevelIds.Contains(id) ? 0x8006D300u + 16u * (uint)id : Spyro2NewWorld.NoCase);
        byte[] hooked = Spyro2NewWorld.HookLoadingOverlay(overlay, plan);
        uint Of(byte[] b, int id) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(Case(id)));
        Check(Of(hooked, 60) == Of(overlay, 50) && Of(hooked, 63) == Of(overlay, 51) && Of(hooked, 64) == Of(overlay, 52), "the new places start Winter Tundra's, Mystic Marsh's and Cloud Temples' code");
        Check(Enumerable.Range(Spyro2NewWorld.FirstCaseId, Spyro2NewWorld.CaseCount).Where(id => id is not (60 or 63 or 64)).All(id => Of(hooked, id) == Of(overlay, id)), "every other case kept");
        Check(Of(Spyro2NewWorld.HookLoadingOverlay(overlay), 63) == Spyro2NewWorld.NoCase, "(without the plan: no case, as the game had it)");
        var sf = new Spyro2NewWorldPlan { Home = 0, Entrance = 7, WayBack = 6, Levels = [new() { Source = 1, Name = "A" }, new() { Source = 2, Name = "B" }] };
        byte[] s = Spyro2NewWorld.HookLoadingOverlay(overlay, sf);
        Check(Of(s, 60) == Of(overlay, 10) && Of(s, 63) == Of(overlay, 11) && Of(s, 64) == Of(overlay, 12), "made from Summer Forest: its cases");
        var bad = (byte[])overlay.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan(Case(63)), 0x8006D400);
        bool refused = false;
        try { Spyro2NewWorld.HookLoadingOverlay(bad, plan); } catch (InvalidDataException) { refused = true; }
        Check(refused, "a switch that is not the release's is refused");
    }

    /// <summary>The checker with the extra homeworld's places on new grounds: their keys and ids, the orbs a new ground
    /// places (no talisman: a placed talisman is saved for the game's own levels), and the all-new game still finished.</summary>
    private static void PlaceLogic()
    {
        var plan = Spyro2NewWorld.Default();
        var places = Spyro2NewWorld.Places(plan);
        Check(places.Select(Spyro.Editor.Core.Logic.Spyro2GameLogic.Key).SequenceEqual(["newworld", "newworld1", "newworld2"]), "the places' keys in the map");
        Check(Spyro2Rewards.Key(places[1]) == "newworld1.mysticmarsh" && Spyro2NewWorldLogic.Bare("newworld1.mysticmarsh.orb1") == "mysticmarsh.orb1" && Spyro2NewWorldLogic.Bare("newworldly.x") == "newworldly.x", "a place's ids: its template's after its prefix");
        Check(Spyro2Rewards.CanPlace("newworld1.mysticmarsh.orb1") && Spyro2Rewards.OrbId(places[1], Spyro2Rewards.OrbBits["mysticmarsh.orb1"]) == "newworld1.mysticmarsh.orb1", "its orbs are the game's free orb's to place");
        var map = Spyro.Editor.Core.Logic.Spyro2GameLogic.Map(plan);
        var ids = Spyro.Editor.Core.Logic.Spyro2GameLogic.ToPlace(places[1], world: plan);
        Check(ids.Count > 0 && ids.All(i => i.StartsWith("newworld1.mysticmarsh.orb", StringComparison.Ordinal) && map.Location(i) != null), "a level of the new world places its lost orbs, by the map's ids");
        Check(!Spyro.Editor.Core.Logic.Spyro2GameLogic.ToPlace(places[2], world: plan).Any(i => i.EndsWith(".talisman", StringComparison.Ordinal)), "no placed talisman in the new world");
        int[] game = [.. Enumerable.Range(0, 29).Where(i => Spyro2Levels.All[i].Kind == Spyro2LevelKind.Level || Spyro2Homeworlds.Takes(Spyro2Levels.All[i]))];
        var all = Spyro.Editor.Core.Logic.Spyro2GameLogic.ChooseEverything([.. game, 29, 30, 31], world: plan);
        Check(all.Finishable && all.Result.Goal("hundred")?.Met == true, "an all-new game with the new world made new too: finished to 100%");
        Check(all.Result.Reached.Contains("newworld.new") && all.Result.Reached.Contains("newworld1.new") && all.Result.Reached.Contains("newworld2.new"), "the checker reaches the new homeworld and both levels on their new grounds");
        Check(Spyro.Editor.Core.Logic.Spyro2GameLogic.Refusal([30], null, plan) == null && Spyro.Editor.Core.Logic.Spyro2GameLogic.Refusal([30]) == null, "Create BIN's check takes a new place's ground");
    }

    private static void Logic()
    {
        var map = Spyro.Editor.Core.Logic.LogicMap.Load("spyro2");
        var plan = Spyro2NewWorld.Default();
        var with = Spyro2NewWorldLogic.With(map, plan);
        Check(with.Region(Spyro2NewWorldLogic.HomeRegion) is { } h && h.Name == plan.Name, "the map has the new homeworld");
        Check(with.Region("newworld1.mysticmarsh") != null && with.Region("newworld2.cloudtemples") != null, "and its two levels, copies of Mystic Marsh and Cloud Temples");
        Check(with.Locations.Count(l => l.Region.StartsWith("newworld1.", StringComparison.Ordinal)) == map.Locations.Count(l => map.Region(l.Region)?.Level == "mysticmarsh"), "the copy holds every location of Mystic Marsh");
        int orbs(Spyro.Editor.Core.Logic.LogicMap m) => m.Items.First(i => i.Id == "orb").Total ?? 0;
        Check(orbs(with) == orbs(map) + map.Locations.Where(l => map.Region(l.Region)?.Level is "mysticmarsh" or "cloudtemples" or "wintertundra").Sum(l => l.Gives.GetValueOrDefault("orb")), "the orb total grows by the copies' orbs (the homeworld's and both levels')");
        var way = with.Connections.Single(c => c.To == Spyro2NewWorldLogic.HomeRegion);
        Check(way.From == "wintertundra" && way.Needs.Names().Contains("ripto_beaten"), "reached from Winter Tundra as Dragon Shores' doorway is (after Ripto)");
        var result = Spyro.Editor.Core.Logic.LogicChecker.Check(with);
        Check(result.Finishable, "the game is still finishable");
        Check(result.Reached.Contains("newworld") && result.Reached.Contains("newworld1.mysticmarsh") && result.Reached.Contains("newworld2.cloudtemples"), "the checker reaches the new world and both levels");
        var yotd = Spyro2NewWorldLogic.With(Spyro.Editor.Core.Logic.LogicMap.Load("yotd"), Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonNewWorld.Default());
        var ywith = Spyro.Editor.Core.Logic.LogicChecker.Check(yotd);
        Check(yotd.Connections.Single(c => c.To == Spyro2NewWorldLogic.HomeRegion).Needs.Names().Contains("egg"), "Year of the Dragon: reached as Mushroom Speedway's doorway (20 eggs)");
        Check(ywith.Finishable && ywith.Reached.Contains("newworld1.sunnyvilla.main"), "Year of the Dragon: still finishable, the new levels reached");
    }
}
