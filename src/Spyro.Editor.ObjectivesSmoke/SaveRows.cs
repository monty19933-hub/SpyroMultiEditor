using System.Buffers.Binary;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>The inventory's orb/egg column counts what Spyro collects in every place a game can remake, after the steps of
/// Create BIN that take over a level's update (swimming, Return Home's route, Spyro 2's Spyro's look). Source-free: each
/// place's start-up in its own form (its own full start-up; a short place in a spare slot or made anew with the shared
/// tail) in a made-up executable, a level's code with a save map as the composer leaves it (new rows after the place's own
/// prefix rows), and the game's own gateway and the column's counter run on the test CPU.
/// <para>Found 2026-11-22 (Lofty Castle's place: the column said 0/1 after the orb was collected): swimming took over the
/// update in front of the save map, the game's gateway no longer found the map, collected bits went to physical rows, and
/// the column (which lists saved rows) counted none.</para></summary>
static class SaveRows
{
    static int _checks;
    /// <summary>Checks that ran the game's own code (read from a disc), not in the total.</summary>
    public static int GameChecks;
    static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("FAILED: " + what);
    }

    const int Orb = ObjectiveCollectibles.OrbColumnColour, Egg = ObjectiveCollectibles.EggColumnColour;
    const int OrbRow = 20, EggRow = 21, NewRows = 30, PrefixRows = 200;
    const uint UpdateWord = 0x80075734, Masks = 0x80077908;

    static int Off(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
    static void Put(byte[] b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(at), v);
    static uint J(uint target) => 0x08000000u | ((target >> 2) & 0x3FFFFFF);
    static uint Lui(uint v) => 0x3C020000u | (uint)UniversalMips.Hi(v);
    static uint Lo(uint v) => 0x24420000u | (uint)UniversalMips.Lo(v);

    // The game's own setter forms (NativeClearedRetailBinding): a full start-up's copy/init/update setters then its common
    // tail; a short place made anew: five setters and a jump to a spare slot's copy's last 72 bytes (Town Square's).
    static uint[] Full(uint copy, uint init, uint update) =>
        [Lui(copy), Lo(copy), 0x3C018008, 0xAC2285D8, Lui(init), Lo(init), 0x3C018007, 0xAC2258CC, Lui(update), Lo(update), 0x3C018007, 0xAC225734, J(0x8005B6E0), 0];
    static uint[] Stub(uint copy, uint init, uint update, uint tail) =>
        [Lui(copy), Lo(copy), 0x3C018008, 0xAC2285D8, Lui(init), Lo(init), 0x3C018007, 0xAC2258CC, Lui(update), Lo(update), 0x3C018007, 0xAC225734,
         Lui(0x80088F68), Lo(0x80088F68), 0xAC2258E4, Lui(0x80087E20), Lo(0x80087E20), 0xAC2256BC, J(tail), 0];
    // Town Square's shared start-up tail, the game's own code: read from the Spyro the Dragon disc (RetailCode).
    static byte[] TownTail() => RetailCode.Spyro1(0x8005A8E8, new RetailBytes(72, 0x6E0F7FCD6C433DBAUL));

    enum Form { Own, SpareSlot, MadeAnew }

    /// <summary>A made-up executable whose level switch enters <paramref name="levelId"/>'s start-up in the given form.</summary>
    static byte[] Exe(int levelId, Form form, uint copy, uint init, uint update)
    {
        var exe = new byte[0x66000];
        uint slot = NativeClearedRetailBinding.RelocationSlots[0], tail = slot + NativeClearedRetailBinding.StubTailOffset;
        uint entry = form switch { Form.Own => 0x8005A500, Form.SpareSlot => slot, _ => 0x8005A848 };
        Put(exe, Off(UniversalExeBindings.LevelInitJumpTable) + 4 * levelId, entry);
        uint[] words = form == Form.MadeAnew ? Stub(copy, init, update, tail) : Full(copy, init, update);
        for (int i = 0; i < words.Length; i++) Put(exe, Off(entry) + 4 * i, words[i]);
        if (form == Form.MadeAnew)
        {
            // The spare slot's copy whose last 72 bytes are the shared tail (another level's, entered from the table).
            Put(exe, Off(UniversalExeBindings.LevelInitJumpTable) + 4 * (levelId == 14 ? 12 : 14), slot);
            TownTail().CopyTo(exe, Off(tail));
        }
        return exe;
    }

    static void Bind(byte[] exe, int levelId, uint update, uint copy)
    {
        UniversalExeBindings.Patch(exe, UniversalExeBindings.Read(exe, levelId)[UniversalExeBindings.UpdateGlobal], update);
        UniversalExeBindings.Patch(exe, UniversalExeBindings.Read(exe, levelId)[UniversalExeBindings.CopyBufferGlobal], copy);
    }

    /// <summary>In the game: Spyro collects the orb (physical row <see cref="OrbRow"/>) and the egg (<see cref="EggRow"/>): the
    /// game's gateway maps each row through the level's map (found through the update the executable sets), the collected
    /// bit of that row is set (as 0x8003B854 does); then the column's counter counts the level's orbs and eggs from the rows
    /// the export lists (the map's saved rows). Returns (orbs found, orbs placed, eggs found, eggs placed) and the rows marked.</summary>
    static (uint OrbsFound, uint Orbs, uint EggsFound, uint Eggs, int OrbMarked, int EggMarked) Collect(byte[] exe, byte[] overlay, int levelId,
        int index, IReadOnlyList<int> map)
    {
        var cpu = new ColumnCpu();
        cpu.Put(NativeMobySaveMap.MapRowAddress, ColumnCpu.Words(NativeMobySaveMap.GatewayRoutine()));
        cpu.Put(UniversalOverlay.Base, ColumnCpu.Words(overlay));
        cpu.Put(UpdateWord, UniversalExeBindings.Read(exe, levelId)[UniversalExeBindings.UpdateGlobal].Value);
        int Mark(int physical)
        {
            cpu.Regs[6] = (uint)physical;
            cpu.Call(NativeMobySaveMap.MapRowAddress);
            int saved = (int)cpu.Regs[6];
            if (saved >= 0) { uint at = Masks + 32 * (uint)index + 4 * (uint)(saved >> 5); cpu.Put(at, cpu.Get(at) | 1u << (saved & 31)); }
            return saved;
        }
        int orb = Mark(OrbRow), egg = Mark(EggRow);
        List<(int, int, int)> entries = [(index, map[OrbRow], Orb), (index, map[EggRow], Egg)];
        foreach (var (address, words) in UniversalSpecialBehaviors.ObjectiveColumnArea(entries)) cpu.Put(address, words);
        cpu.Put(UniversalSpecialBehaviors.EggInventoryData, UniversalSpecialBehaviors.DragonflyEggInventoryRoutine(entries).Data);
        (uint, uint) Count(int level, int kind)
        {
            cpu.Regs[4] = (uint)level; cpu.Regs[5] = (uint)kind;
            cpu.Call(UniversalSpecialBehaviors.ObjectiveCountKindAddress);
            return (cpu.Regs[2], cpu.Regs[3]);
        }
        var (of, op) = Count(index, Orb);
        var (ef, ep) = Count(index, Egg);
        var (wf, _) = Count(-1, Orb);
        if (wf != of) throw new InvalidOperationException("FAILED: the whole game's orbs differ from the only level's");
        return (of, op, ef, ep, orb, egg);
    }

    public static int Run()
    {
        // Random Game remakes 28 places (not the flights, Gnasty's World nor Gnasty Gnorc's level, where the game ends);
        // Gnasty Gnorc's place can still be rebuilt by hand (Random Level Here, New Level), so its rows are checked too.
        Check(RandomGameSlots.SpyroTheDragon.Count(s => RandomGameSlots.Kept(s) == null) == 28 && RandomGameSlots.Kept(RandomGameSlots.Find(63)!) != null,
            "Random Game can remake 28 places (every one but the five flights, Gnasty's World and Gnasty Gnorc's level)");
        var places = RandomGameSlots.SpyroTheDragon.Where(s => RandomGameSlots.Kept(s) == null || s.LevelId == 63).ToList();
        var cube = CubePackage();
        int faultCaught = 0, n = 0, skipped = 0;
        foreach (var slot in places)
        {
            int id = slot.LevelId, index = UniversalMobyExport.CollectedMaskIndex(new LevelDefinition { Key = slot.Key, LevelId = id });
            Check(ObjectiveColumnRows.LevelIdOf(index) == id && index == (id / 10 - 1) * 6 + id % 10,
                $"{slot.Name}: the column's level index is the game's ({index})");
            foreach (var form in RandomGameSlots.ShortStartup.Contains(id) ? new[] { Form.SpareSlot, Form.MadeAnew } : [Form.Own])
            {
                bool signs = n++ % 2 == 1;
                // A short place made anew jumps to the game's own shared tail, read from the Spyro the Dragon disc: without one
                // (SPYRO_EDITOR_RETAIL_IMAGE) that form is skipped, and its checks are counted apart from the total either way.
                if (form == Form.MadeAnew && !RetailCode.LoadFromEnvironment()) { skipped++; continue; }
                int counted = _checks;
                string what = $"{slot.Name} ({form}{(signs ? ", signs" : "")})";
                // The level's code as the composer leaves it: its update, its copy buffer, the sign marker when it has
                // signs, and the save map (its new rows after the place's own rows).
                const uint update = UniversalOverlay.Base + 0x100, init = UniversalOverlay.Base + 0x140, copy = UniversalOverlay.Base + 0x400;
                byte[] exe = Exe(id, form, copy, init, update);
                byte[] code = new byte[0x800];
                Put(code, (int)(update - UniversalOverlay.Base), 0x03E00008);
                if (signs)
                {
                    Put(code, (int)(update - UniversalOverlay.Base) - 12, UniversalSpecialBehaviors.SignHookMarker);
                    Put(code, (int)(update - UniversalOverlay.Base) - 8, J(update - 0x40));
                }
                int[] map = [.. Enumerable.Range(0, NewRows).Select(i => PrefixRows + i)];
                var mapped = NativeMobySaveMap.Append(new UniversalOverlay(code, UniversalExeBindings.Read(exe, id)), code, update, copy, [.. map]);
                byte[] overlay = mapped.Overlay;
                Bind(exe, id, mapped.UpdatePointer, mapped.CopyBuffer);
                void Counted(string step)
                {
                    var c = Collect(exe, overlay, id, index, map);
                    Check(c.OrbMarked == map[OrbRow] && c.EggMarked == map[EggRow], $"{what} {step}: the game marks the orb's and the egg's saved rows");
                    Check(c is { OrbsFound: 1, Orbs: 1, EggsFound: 1, Eggs: 1 }, $"{what} {step}: the column counts the orb 1/1 and the egg 1/1");
                    uint now = UniversalExeBindings.Read(exe, id)[UniversalExeBindings.UpdateGlobal].Value;
                    if (signs) Check(BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(now - UniversalOverlay.Base) - 12)) == UniversalSpecialBehaviors.SignHookMarker,
                        $"{what} {step}: the sign marker stays 12 bytes before the update");
                }
                Counted("as composed");

                // Swimming (a level made for Spyro 2 or Year of the Dragon with swim water).
                var swim = NativeSwimming.Lay(overlay, mapped.UpdatePointer, mapped.CopyBuffer, slot.Name);
                {
                    // The fault this test catches: the update bound straight to the controller (as before the fix).
                    byte[] before = exe.ToArray();
                    Bind(before, id, swim.Entry, swim.CopyBuffer);
                    var old = Collect(before, swim.Overlay, id, index, map);
                    if (old.OrbsFound == 0 && old.EggsFound == 0 && old.OrbMarked == OrbRow) faultCaught++;
                }
                overlay = swim.Overlay;
                Bind(exe, id, swim.Update, swim.CopyBuffer);
                Check(swim.Update != swim.Entry && NativeMobySaveMap.Behind(overlay, swim.Update) == swim.Entry, $"{what}: the map's head stands in front of the swim controller");
                Check(NativeSwimming.InstalledController(exe, id, overlay) is { } controller && controller.Mode > swim.Entry, $"{what}: the swim controller is still found");
                Counted("with swimming");

                // Return Home's route (every place but a homeworld).
                if (id % 10 != 0)
                {
                    var route = NativePortalRouteRuntime.AppendReturnWrapper(overlay, swim.Update, swim.CopyBuffer, id / 10 * 10, id);
                    overlay = route.Overlay;
                    Bind(exe, id, route.UpdatePointer, route.CopyBuffer);
                    Check(NativeSwimming.InstalledController(exe, id, overlay) != null, $"{what}: the swim controller is found behind Return Home's route");
                    Counted("with Return Home");
                }

                // Spyro 2's Spyro's look (every level, when it is on), on top.
                var ov = new UniversalOverlay(overlay, UniversalExeBindings.Read(exe, id));
                var look = NativeSpyroLook.LayCode(overlay, ov.Update, ov.CopyBuffer, cube, [Spyro2SpyroModel.Hover], 0, 0);
                overlay = look.Overlay;
                Bind(exe, id, look.Update, look.CopyBuffer);
                Check(look.Update != look.Entry && NativeSpyroLook.Carries(exe, id, overlay), $"{what}: the look is found behind the map's head");
                Counted("with Spyro's look");
                if (form == Form.MadeAnew) { GameChecks += _checks - counted; _checks = counted; }
            }
        }
        Check(faultCaught == n - skipped, $"without the map's head (before the fix) the column counts none of them in any of the {n} cases ({faultCaught})");

        // A level without a map (its rows saved as they stand) is laid out exactly as before: no head.
        {
            const uint update = UniversalOverlay.Base + 0x100, copy = UniversalOverlay.Base + 0x400;
            byte[] code = new byte[0x800];
            var plain = NativeSwimming.Lay(code, update, copy, "plain");
            Check(plain.Update == plain.Entry && plain.Entry == copy && NativeMobySaveMap.Leaf(plain.Overlay, plain.Update) == null,
                "a level saved as it stands: the controller bound as before, right after the level's code");
            var plainLook = NativeSpyroLook.LayCode(code, update, copy, cube, [Spyro2SpyroModel.Hover], 0, 0);
            Check(plainLook.Update == plainLook.Entry && plainLook.Entry == copy, "and the look as before");
            Check(!ObjectiveColumnRows.HasMapHead(code) && ObjectiveColumnRows.HasMapHead(NativeMobySaveMap.Append(
                new UniversalOverlay(code, UniversalExeBindings.Read(Exe(11, Form.Own, copy, update + 0x40, update), 11)), code, update, copy, [5, 6]).Overlay),
                "a level's code with a map head is told from one without");
        }
        return _checks;
    }

    /// <summary>A small animated package (a cube), as the look's code carries one.</summary>
    static byte[] CubePackage()
    {
        (double, double, double)[] Corners(double s) => [(-s, -s, -s), (s, -s, -s), (s, s, -s), (-s, s, -s), (-s, -s, s), (s, -s, s), (s, s, s), (-s, s, s)];
        int[][] faces = [[0, 1, 2], [0, 2, 3], [4, 6, 5], [4, 7, 6], [0, 4, 5], [0, 5, 1], [1, 5, 6], [1, 6, 2], [2, 6, 7], [2, 7, 3], [3, 7, 4], [3, 4, 0]];
        var triangles = faces.Select(f => new CrashSpyroModel.Triangle(f, [(200, 100, 200), (200, 100, 200), (200, 100, 200)], false, null, (128, 128, 128))).ToList();
        return CrashSpyroModel.Package("cube", [new CrashSpyroModel.Animation("cube", true)], [[Corners(100), Corners(120)]], triangles, false, null, new byte[0x80000]).Package;
    }
}
