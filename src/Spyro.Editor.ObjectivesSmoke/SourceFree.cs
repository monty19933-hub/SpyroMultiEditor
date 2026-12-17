using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

/// <summary>Checks that need no disc (the regression gate's).</summary>
static class SourceFree
{
    static int _checks;
    static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("FAILED: " + what);
    }
    static bool Refuses(Action a)
    {
        try { a(); return false; }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or InvalidOperationException) { return true; }
    }
    static uint W(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    static readonly uint[] EggCountsItself = [0x3C058007, 0x8CA55964, 0x3C028007, 0x24426FE8, 0x00052880, 0x00A22821];
    static int Find(byte[] code, uint[] pattern)
    {
        int found = 0;
        for (int o = 0; o + 4 * pattern.Length <= code.Length; o += 4)
            if (Enumerable.Range(0, pattern.Length).All(k => W(code, o + 4 * k) == pattern[k])) found++;
        return found;
    }

    public static int Run()
    {
        Kinds();
        Behaviour();
        OrbGlint();
        HatchClock(CrossoverHatchling.Miles, 181, 196);
        HatchClock(CrossoverHatchling.Vanessa, 157, 170);
        HatchClock(CrossoverHatchling.Sanders, 317, 332);
        HatchClock(CrossoverHatchling.Lucy, 181, 193);
        HatchClock(CrossoverHatchling.Emily, 151, 163);
        HatchClock(CrossoverHatchling.Daisy, 185, 200);
        HatchView();
        Hud();
        Column();
        Cpu();
        Ledger();
        Goal();
        Totals();
        _checks += SaveRows.Run();                 // the column counts through a level's save map after swimming, Return Home and the look
        _checks += OrbLook.Run();                  // Spyro 2's orb: its size, green ball, bounce and turn (Spyro2OrbLook)
        return _checks;
    }

    static void Kinds()
    {
        Check(ObjectiveCollectibles.IsId(ObjectiveCollectibles.OrbId) && ObjectiveCollectibles.IsId(ObjectiveCollectibles.EggId) && !ObjectiveCollectibles.IsId("dragonfly-egg-native") && !ObjectiveCollectibles.IsId(null), "ids");
        Check(ObjectiveCollectibles.IdForClass(ObjectiveCollectibles.OrbClass) == ObjectiveCollectibles.OrbId && ObjectiveCollectibles.IdForClass(ObjectiveCollectibles.EggClass) == ObjectiveCollectibles.EggId, "class -> id");
        Check(ObjectiveCollectibles.KindOf(ObjectiveCollectibles.OrbId) == ObjectiveKind.Orb && ObjectiveCollectibles.KindOf(ObjectiveCollectibles.EggId) == ObjectiveKind.Egg && ObjectiveCollectibles.KindOf("x") == null, "kinds");
        Check(ObjectiveCollectibles.ClassFor(ObjectiveKind.Orb) == ObjectiveCollectibles.OrbClass && ObjectiveCollectibles.IdFor(ObjectiveKind.Egg) == ObjectiveCollectibles.EggId, "kind -> class, id");
        // The classes are no other editor object's.
        int[] taken = [.. UniversalDragonflyEggs.Variants.Select(v => v.Class), UniversalDragonflyEggs.SignClass, UniversalSpecialBehaviors.EggHeaderClass,
            UniversalHighValueGems.TealClass, UniversalHighValueGems.RainbowClass, .. UniversalCrashEnemies.AllClasses, UniversalCrashBoxes.TntClass, UniversalCrashBoxes.Tnt1Class,
            UniversalCrashBoxes.Tnt2Class, UniversalCrashBoxes.Tnt3Class, UniversalCrashBoxes.NitroClass, UniversalCrashBoxes.SwitchClass, UniversalCrashPlayer.BodyClass,
            UniversalCrashPlayer.LegsClass, UniversalMobyComposer.InertClass, .. UniversalCrashBoxes.Crates.Select(c => c.Class)];
        Check(!taken.Contains(ObjectiveCollectibles.OrbClass) && !taken.Contains(ObjectiveCollectibles.EggClass) && ObjectiveCollectibles.OrbClass != ObjectiveCollectibles.EggClass, "classes are the objectives' own");
        Check(UniversalSpecialCatalog.SpecialIdForClass(ObjectiveCollectibles.OrbClass) == ObjectiveCollectibles.OrbId && UniversalSpecialCatalog.SpecialIdForClass(ObjectiveCollectibles.EggClass) == ObjectiveCollectibles.EggId, "the catalogue resolves the classes");
        Check(UniversalSpecialCatalog.DisplayName(ObjectiveCollectibles.OrbClass) == ObjectiveCollectibles.OrbName && UniversalSpecialCatalog.DisplayName(ObjectiveCollectibles.EggClass) == ObjectiveCollectibles.EggName, "names");
        Check(!UniversalSpecialCatalog.RequiresJapaneseSource(ObjectiveCollectibles.OrbId) && !UniversalSpecialCatalog.RequiresJapaneseSource(ObjectiveCollectibles.EggId), "no Japanese disc needed");
        Check(UniversalSpecialCatalog.RequiresYearOfTheDragonSource(ObjectiveCollectibles.EggId) && !UniversalSpecialCatalog.RequiresYearOfTheDragonSource(ObjectiveCollectibles.OrbId), "the egg needs Year of the Dragon");
        Check(UniversalSpecialCatalog.RequiresSpyro2Source(ObjectiveCollectibles.OrbId) && !UniversalSpecialCatalog.RequiresSpyro2Source(ObjectiveCollectibles.EggId), "the orb needs Spyro 2");
        Check(!UniversalSpecialCatalog.RequiresCrashSource(ObjectiveCollectibles.OrbId) && !UniversalSpecialCatalog.RequiresCrashSource(ObjectiveCollectibles.EggId), "no Crash disc needed");
        Check(UniversalSpecialCatalog.InColumn(ObjectiveCollectibles.OrbId) && UniversalSpecialCatalog.InColumn(ObjectiveCollectibles.EggId) && UniversalSpecialCatalog.InColumn("dragonfly-egg-blue") && !UniversalSpecialCatalog.InColumn(null), "the column lists orbs, Year of the Dragon eggs and dragonfly eggs");
        Check(UniversalSpecialCatalog.ColumnColour(ObjectiveCollectibles.OrbId) == ObjectiveCollectibles.OrbColumnColour && UniversalSpecialCatalog.ColumnColour(ObjectiveCollectibles.EggId) == ObjectiveCollectibles.EggColumnColour &&
            UniversalSpecialCatalog.ColumnColour("dragonfly-egg-blue") == 1, "column marks");
        var entries = ObjectiveCollectibles.CatalogEntries(false, false);
        Check(entries.Count == 2 && entries.All(e => e.RestrictionReason != null && e.Category == "Collectibles" && UniversalSpecialCatalog.IsSpecial(e.Default)), "entries need their discs");
        Check(ObjectiveCollectibles.CatalogEntries(true, true).All(e => e.Placeable), "entries placeable with the discs");
        Check(ObjectiveCollectibles.CatalogEntries(true, false).Count(e => e.Placeable) == 1 && ObjectiveCollectibles.CatalogEntries(true, false).Single(e => e.Placeable).ClassId == ObjectiveCollectibles.OrbClass, "the orb with Spyro 2 alone");
        Check(entries.All(e => UniversalSpecialCatalog.SpecialIdForClass(e.ClassId) != null), "each entry places a special");
        var p = ObjectiveCollectibles.Placement(ObjectiveKind.Orb, 160, 320, 480);
        Check(p.SpecialId == ObjectiveCollectibles.OrbId && p.X == 160 && p.Y == 320 && p.Z == 480 && p.SourceLevelKey == ObjectiveCollectibles.SourceKey && p.EditorId != null, "placement");
        Check(ObjectiveCollectibles.Refusal(70, ObjectiveKind.Orb) != null && ObjectiveCollectibles.Refusal(74, ObjectiveKind.Orb) != null && ObjectiveCollectibles.Refusal(70, ObjectiveKind.Egg) == null &&
            ObjectiveCollectibles.Refusal(11, ObjectiveKind.Orb) == null && ObjectiveCollectibles.Refusal(65, ObjectiveKind.Orb) == null, "orbs not in a new world's levels");
        Check(ObjectiveCollectibles.MaxOrbs == UniversalSpecialBehaviors.MaxDragonflyEggs && ObjectiveCollectibles.MaxEggs == NativeEggTotals.MaxTotal, "limits");
    }

    static void Behaviour()
    {
        uint at = 0x80090000;
        byte[] orb = UniversalSpecialBehaviors.ObjectiveUpdateCode([ObjectiveCollectibles.OrbClass], at);
        byte[] egg = UniversalSpecialBehaviors.ObjectiveUpdateCode([ObjectiveCollectibles.EggClass], at);
        byte[] both = UniversalSpecialBehaviors.ObjectiveUpdateCode([ObjectiveCollectibles.OrbClass, ObjectiveCollectibles.EggClass], at, remapSaveRows: true);
        Check(orb.Length > 0 && orb.Length % 4 == 0 && both.Length > egg.Length && both.Length > orb.Length, "the update assembles");
        Check(both.Length <= ObjectiveCollectibles.OrbCodeBytes, $"the update fits its estimate ({both.Length} of {ObjectiveCollectibles.OrbCodeBytes})");
        Check(Find(orb, EggCountsItself) == 0 && Find(egg, EggCountsItself) == 1 && Find(both, EggCountsItself) == 1, "only the egg counts itself, with the game's six words");
        Check(NativeEggTotals.EggCounters(egg) == (1, 0), "the egg's count is one the export can find");
        byte[]? moved = NativeEggTotals.Redirect(egg, 5);
        Check(moved != null && NativeEggTotals.EggCounters(moved) == (0, 1) && NativeEggTotals.Redirect(moved, 5) == null, "and move to a spare place (levels past the first three worlds)");
        // MarkCollected (0x8003B854) with no treasure, FreeMoby (0x80052568), the particle spawn; the save map with remapping.
        uint Jal(uint target) => UniversalMips.EncodeJ(3, target);
        bool Has(byte[] code, uint word) => Enumerable.Range(0, code.Length / 4).Any(i => W(code, 4 * i) == word);
        Check(Has(orb, Jal(0x8003B854)) && Has(orb, Jal(0x80052568)) && Has(egg, Jal(0x8003851C)) &&
            Has(orb, Jal(0x8003851C)) && Has(orb, Jal(NativeSwimming.PlaySound)),
            "collects with the game's own routines; the orb plays a positional landing sound and a centred pickup cue");
        Check(Has(both, Jal(NativeMobySaveMap.MapRowAddress)) && !Has(orb, Jal(NativeMobySaveMap.MapRowAddress)), "save rows mapped only when the level maps them");
        Check(Refuses(() => UniversalSpecialBehaviors.ObjectiveUpdateCode([0x55], at)) && Refuses(() => UniversalSpecialBehaviors.ObjectiveUpdateCode([], at)), "other classes refused");
    }

    static void OrbGlint()
    {
        const uint At = 0x80090000, Object = 0x80104200, Props = 0x80110000, Model = 0x80120000, Particles = 0x80130000;
        const uint Player = 0x80078A58, Pool = 0x80077108, Allocate = 0x8005882C;
        const uint OrbX = 10000, OrbY = 10000, Floor = 1000;
        var (code, _) = UniversalBehaviorBundleBuilder.Assemble([
            UniversalSpecialBehaviors.ObjectiveUpdate([ObjectiveCollectibles.OrbClass], "objective_upd", orbGlints: true)
        ], At);
        Check(code.Length <= ObjectiveCollectibles.CatalogEntries(true, false)[0].Default.BehaviorBytes,
            "the orb's glint and landing sparks fit the editor's code estimate");
        var cpu = new ObjectivesCpu();
        cpu.Put(At, code);
        cpu.SetWord(0x80075828, Object);
        cpu.SetWord(0x80075890, Object + 0x58);
        cpu.SetWord(0x80076378 + 4 * ObjectiveCollectibles.OrbClass, Model);
        cpu.SetWord(0x800758E4, Particles);
        cpu.SetWord(Object, Props);
        cpu.SetByte(Object + 0x36, (byte)ObjectiveCollectibles.OrbClass);
        cpu.Put(Object + 0x0C, [OrbX, OrbY, Floor]);
        cpu.Put(Player, [OrbX - 1000, OrbY, Floor]);
        cpu.SetByte(Model + 4, 41);
        cpu.SetByte(Model + 5, 42);
        cpu.Stubs[Allocate] = 0;
        cpu.Stubs[Particles] = null;
        cpu.Stubs[NativeSwimming.PlaySound] = 0;
        cpu.Stubs[0x8003851C] = 0;
        cpu.Stubs[NativeSwimming.FloorSearch] = 0;
        cpu.Handlers[0x8003B854] = m => { m.SetWord(0x80077908, 1); return 0; };
        cpu.Handlers[0x80052568] = m => { m.SetByte(Object + 0x48, 0xFD); return 0; };

        void Schedule() => cpu.SetByte(Object + 0x46, unchecked((byte)(((Object >> 3) & 0xF8) - 8)));
        uint WorldZ() => cpu.Word(Object + 0x14) + Spyro2OrbLook.Centre;
        void MovePlayer(int offset) => cpu.SetWord(Player, (uint)((int)OrbX + offset));

        Schedule();
        cpu.Call(At);
        Check(cpu.Word(Props + 4) == 1 && cpu.Byte(Pool + 12) == 48 &&
            cpu.Word(Pool) == OrbX && cpu.Word(Pool + 4) == OrbY && cpu.Word(Pool + 8) == WorldZ(),
            "the orb allocates a glint and places it at the ball's centre");
        MovePlayer(-5000);
        cpu.SetByte(Pool + 12, 46);
        cpu.Call(At);
        Check(cpu.Word(Pool + 8) == WorldZ() && cpu.Byte(Pool + 12) == 46 &&
            cpu.Calls.Count(c => c.At == Allocate) == 1,
            "the live glint follows a bounce beyond the allocation range without resetting its lifetime");

        // A native caller may reuse an expired slot and leave its old upper halfword in place.
        uint stamp = cpu.Word(Pool + 20);
        uint nativeStamp = (stamp & 0xFFFF0000) | 0x4020;
        cpu.SetWord(Pool + 20, nativeStamp);
        cpu.SetWord(Pool + 8, 55);
        cpu.Call(At);
        Check(cpu.Word(Props + 4) == 0 && cpu.Word(Pool + 20) == nativeStamp && cpu.Word(Pool + 8) == 55,
            "a reused native slot is left alone even if its previous owner bits remain");

        MovePlayer(-1000);
        foreach (uint slot in new[] { 6u, uint.MaxValue })
        {
            Schedule();
            cpu.Stubs[Allocate] = slot;
            cpu.Call(At);
            Check(cpu.Word(Props + 4) == 0 && cpu.Word(Pool + 6 * 24 + 12) == 0 && cpu.Word(Pool + 8) == 55,
                "the orb leaves the reserve slots and a full pool alone");
        }

        cpu.SetByte(Object + 0x48, Spyro2OrbLook.Landing);
        cpu.SetWord(Object + 0x14, Floor + (uint)Spyro2OrbLook.Lift(Spyro2OrbLook.Landing));
        uint landingZ = 0;
        cpu.Handlers[Particles] = m => { landingZ = m.Word(m.Regs[6] + 8); return 0; };
        cpu.Call(At);
        var landing = cpu.Calls.Last(c => c.At == Particles);
        Check(landing.A0 == 4 && landing.A1 == 0x4D && landingZ == WorldZ() && cpu.Word(Object + 0x14) == Floor,
            "landing emits four sparks at the ball's centre on its contact update");

        var (goldCode, _) = UniversalBehaviorBundleBuilder.Assemble([
            UniversalSpecialBehaviors.ObjectiveUpdate([ObjectiveCollectibles.OrbClass], "objective_upd",
                orbGlints: true, goldOrbLandings: true)
        ], At);
        cpu.Put(At, goldCode);
        cpu.SetByte(Object + 0x48, Spyro2OrbLook.Landing);
        cpu.SetWord(Object + 0x14, Floor + (uint)Spyro2OrbLook.Lift(Spyro2OrbLook.Landing));
        cpu.Handlers[Particles] = m => { landingZ = m.Word(m.Regs[6] + 0x14); return 0; };
        cpu.Call(At);
        landing = cpu.Calls.Last(c => c.At == Particles);
        Check(landing.A0 == 4 && landing.A1 == 12 && landing.A2 == Object && landing.A3 == 0x2C40D8E8 &&
            landingZ == WorldZ() && cpu.Word(Object + 0x14) == Floor,
            "the native landing stars use gold and leave the orb at its authored height");

        cpu.SetWord(Pool + 20, stamp);
        cpu.SetByte(Pool + 12, 27);
        cpu.SetWord(Props + 4, 1);
        cpu.SetWord(Player + 8, WorldZ());
        MovePlayer(0);
        cpu.Call(At);
        Check(cpu.Byte(Pool + 12) == 27 && cpu.Word(Props + 4) == 0 && cpu.Word(0x80077908) == 1 &&
            cpu.Calls.Count(c => c.At == NativeSwimming.PlaySound && c.A0 == 41) == 1,
            "pickup lets the released glint fade and records and sounds the reward once");
    }

    static void HatchClock(CrossoverHatchling hatchling, int departure, int finish)
    {
        using var selection = new CrossoverHatchlingScope(hatchling);
        const uint At = 0x80090000, Object = 0x80100000, Props = 0x80110000, Model = 0x80120000, Particles = 0x80130000;
        const uint Options = 0x800761DC, Hum = 0x80075F30 + 7 * 28, SavedGain = 0x01230321;
        byte[] fallbackCode = UniversalSpecialBehaviors.ObjectiveUpdateCode([ObjectiveCollectibles.EggClass], At);
        var (goldCode, _) = UniversalBehaviorBundleBuilder.Assemble([
            UniversalSpecialBehaviors.ObjectiveUpdate([ObjectiveCollectibles.EggClass], "objective_upd", goldEggStars: true)
        ], At);
        int fullTicks = EggHatchAppearance.FrameTicks;
        int compactTicks = EggHatchAppearance.CompactTicks;
        List<(int SweepTicks, int[] Sections, int BodyTicks)> models =
        [
            (2, [9], fullTicks), (4, [5], compactTicks), (2, [3, 4, 4], fullTicks),
            (1, [6, 1, 2, finish - departure - 9, 1], fullTicks), (1, [finish - departure + 1], fullTicks),
        ];
        if (EggHatchAppearance.UsesLongClock) models.Add((4, [5], EggHatchAppearance.SmallestBodyTicks));
        foreach (var (sweepTicks, sections, bodyTicks) in models)
        {
            bool compact = sweepTicks == 4;
            bool detailed = sweepTicks == 1;
            var cpu = new ObjectivesCpu();
            cpu.Put(At, compact ? fallbackCode : goldCode);
            cpu.SetWord(0x80075828, Object);
            cpu.SetWord(0x80075890, Object + 0x58);
            cpu.SetWord(Object, Props);
            cpu.SetByte(Object + 0x36, (byte)ObjectiveCollectibles.EggClass);
            cpu.SetWord(0x80076378 + 4 * ObjectiveCollectibles.EggClass, Model);
            cpu.SetWord(Model, (uint)(2 + sections.Length));
            cpu.SetWord(Model + 0x3C, bodyTicks == EggHatchAppearance.SmallestBodyTicks ? Model + 0x60 : 0x60);
            cpu.SetWord(Model + 0x60, (uint)EggHatchAppearance.BodyKeyCount(bodyTicks));
            cpu.SetByte(Model + 6, 91);
            for (uint section = 0; section < sections.Length; section++)
            {
                uint header = 0x80 + section * 0x30;
                cpu.SetWord(Model + 0x40 + 4 * section, section == 1 ? Model + header : header);
                cpu.SetWord(Model + header, (uint)sections[section]);
                cpu.SetByte(Model + header + 0xC, detailed ? EggHatchDeparture.DetailedSpeed : (byte)32);
            }
            cpu.SetWord(0x800758E4, Particles);
            cpu.Handlers[0x8003B854] = m => { m.SetWord(0x80077908, 1); return 0; };
            cpu.Handlers[0x80052568] = m => { m.SetByte(Object + 0x48, 0xFD); return 0; };
            cpu.SetWord(Options, 3);
            cpu.SetWord(Options + 0xC, SavedGain);
            cpu.Handlers[0x8003851C] = m =>
            {
                if (m.Regs[5] == 2)
                {
                    Check(m.Word(Options) == 1 && m.Word(Options + 0xC) == 0x00030003,
                        "key-on uses the original low starting gain for the egg hum");
                    m.SetWord(Options, 0);
                    m.SetByte(Object + 0x54, 7);
                    m.SetWord(Hum, Object);
                    m.SetByte(Hum + 0xD, 91);
                    m.SetByte(Hum + 0xE, 0x09);
                    m.SetWord(Hum + 0x10, 0x00030003);
                }
                else m.SetByte(Hum + 0xE, 0x40);
                return 0;
            };
            const uint sparkRandom = 0x8006272C;
            cpu.Stubs[sparkRandom] = 127;
            var starTicks = new List<int>();
            int shellTick = 0;
            cpu.Handlers[Particles] = m =>
            {
                uint origin = compact ? m.Regs[6] : m.Regs[6] + 0xC;
                uint spread = compact ? 0u : (uint)(EggHatchAppearance.ShellStarSpread - 127);
                Check(m.Regs[4] == 1 && m.Regs[5] == (compact ? 0x4Du : EggHatchAppearance.ShellStarKind)
                    && m.Regs[7] == (compact ? 0 : EggHatchAppearance.ShellStarColour)
                    && m.Word(origin) == spread && m.Word(origin + 4) == spread
                    && m.Word(origin + 8) == spread + EggHatchAppearance.ShellStarLift,
                    "the shell releases one star from the original lifted origin and spread");
                starTicks.Add(shellTick);
                return 0;
            };
            const uint spyro = 0x80078A58;
            int angles = 0, turns = 0;
            cpu.SetByte(spyro + 0x0E, compact ? (byte)200 : (byte)64);
            // Spyro's own turn to the egg (SceneFacing) calls the angle routine from its routine; the hatchling's from the
            // egg's update.
            byte[] code = compact ? fallbackCode : goldCode;
            byte[] turnBytes = [.. SceneFacing.TurnWords(SceneFacing.SpyroTheDragon).SelectMany(BitConverter.GetBytes)];
            int turnAt = code.AsSpan().IndexOf(turnBytes);
            Check(turnAt >= 0 && turnAt % 4 == 0, "the egg's update carries Spyro's turn to the hatching egg");
            uint turnStart = At + (uint)turnAt, turnEnd = turnStart + (uint)turnBytes.Length;
            cpu.Handlers[0x80016AB4] = m =>
            {
                if (m.Regs[31] >= turnStart && m.Regs[31] < turnEnd)
                {
                    turns++;
                    return (uint)(int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * 4096 / (2 * Math.PI)) & 4095;
                }
                angles++;
                Check(m.Regs[4] == 0 && m.Regs[5] == 480 && m.Regs[6] == 1,
                    "the reveal uses the collector's position after pickup");
                return 1024;
            };
            cpu.Call(At);
            Check(cpu.Word(Props + 4) == (detailed ? 0 : compact ? 2 : 1) && cpu.Word(0x80075810) == 1,
                "the egg is counted immediately and selects its model's animation speed");
            Check(cpu.Word(Options) == 3 && cpu.Word(Options + 0xC) == SavedGain,
                "the egg restores sound settings queued by other actors");
            List<(int Tick, uint Slot)> sounds = [.. cpu.Calls.Where(c => c.At == 0x8003851C).Select(c => (0, c.A1))];
            bool correct = true, correctHum = true, correctClock = true;
            int humStep = 0;
            for (int tick = 1; tick <= finish; tick++)
            {
                if (!compact && tick == EggHatchAppearance.AppearAt) cpu.SetWord(spyro + 4, 480);
                if (!compact && tick == EggHatchAppearance.AppearAt + 1) cpu.SetWord(spyro + 4, unchecked((uint)-480));
                if (tick == 24) cpu.SetByte(Hum + 0xD, 92);
                if (tick == 25) cpu.SetByte(Hum + 0xD, 91);
                if (tick == 43) cpu.SetWord(Hum, Object + 0x58);
                if (tick == 44) cpu.SetWord(Hum, Object);
                shellTick = tick;
                if (tick == 40) cpu.SetWord(0x800758E4, 0);
                if (tick == 41) cpu.SetWord(0x800758E4, Particles);
                if (tick == 42) cpu.SetWord(0x80075738, 0x2000);
                if (tick == 43) cpu.SetWord(0x80075738, 0);
                uint previousGain = cpu.Word(Hum + 0x10);
                cpu.Calls.Clear();
                cpu.Call(At);
                Check(cpu.Word(Object + 0xC) == 0 && cpu.Word(Object + 0x10) == 0 && cpu.Word(Object + 0x14) == 0,
                    "the star's raised origin never moves the shell");
                foreach (var call in cpu.Calls.Where(c => c.At == 0x8003851C))
                    sounds.Add((tick, call.A1));
                if (++humStep == 64) humStep = 47;
                if (tick < EggHatchAppearance.AppearAt && tick is not (24 or 43))
                    correctHum &= cpu.Word(Hum + 0x10) == 0x10001u * (uint)(0x3CCC * (1 + 64 * humStep) / 4096);
                else correctHum &= cpu.Word(Hum + 0x10) == previousGain;
                if (EggHatchAppearance.UsesLongClock && tick < finish)
                {
                    int age = tick < EggHatchAppearance.AppearAt ? tick : tick - EggHatchAppearance.AppearAt;
                    correctClock &= cpu.Byte(Object + 0x48) == EggHatchAppearance.State &&
                        cpu.Word(Props + EggHatchAppearance.Spyro1AgeProperty) == age;
                }
                if (tick < 90 || tick == finish) continue;
                bool sweep = tick >= departure - 1;
                int elapsed = sweep ? tick - (departure - 1) : tick - 90 + EggHatchAppearance.Lead;
                int interval = sweep ? sweepTicks : bodyTicks;
                int nextFrame = sweep && detailed ? 0 : 1;
                int frame = elapsed / interval;
                int animation = sweep ? 2 : 1;
                if (sweep)
                {
                    foreach (int section in sections)
                    {
                        if (frame < section - nextFrame) break;
                        frame -= section - nextFrame;
                        animation++;
                    }
                }
                correct &= cpu.Byte(Object + 0x46) == (compact ? 72 : 64)
                    && cpu.Byte(Object + 0x3C) == animation && cpu.Byte(Object + 0x3E) == frame
                    && cpu.Byte(Object + 0x3F) == frame + nextFrame && cpu.Byte(Object + 0x40) == (elapsed % interval * 64 / interval);
            }
            Check(angles == (compact ? 0 : 1), "the hatchling chooses its direction once, including the coincident-position fallback");
            // Spyro stood 480 short of the egg (-y) after the reveal: he ends facing it (+y, 1,024), all three headings.
            Check(compact ? turns == 0 && cpu.Word(spyro + 0xCC) == 0
                : turns > 0 && cpu.Word(spyro + 0xCC) is >= 1021 and <= 1024 && cpu.Word(spyro + 0x11C) == cpu.Word(spyro + 0xCC)
                    && cpu.Byte(spyro + 0x0E) == cpu.Word(spyro + 0xCC) >> 4,
                "Spyro standing still turns to the hatching egg and stays turned (the headings the game redraws him from)");
            Check(correct, "hatch and light keep their facing and timing across the current model's animation list");
            Check(correctClock, "a long hatch keeps its full measured age without changing the actor's active state");
            Check(correctHum, "the gain follows the shell through both wraps and leaves a reused voice alone");
            Check(starTicks.SequenceEqual(Enumerable.Range(1, EggHatchAppearance.AppearAt).Where(t => t is not (40 or 42))),
                "only shell updates through the crack spawn stars, with no writes to a missing or full particle pool");
            Check(sounds.SequenceEqual(new[] { (0, 2u), (90, 0u), (departure, 1u) }) && cpu.Byte(Object + 0x48) == 0xFD
                && cpu.Word(0x80075810) == 1, "the three cues keep their measured timing and the egg is counted once");
            if (compact)
            {
                // A shortened animation may lack the endpoint for the final interval.
                cpu.SetWord(Model + 0x80, 4);
                int age = EggHatchDeparture.StartsAt + 11;
                if (EggHatchAppearance.UsesLongClock)
                {
                    cpu.SetByte(Object + 0x48, EggHatchAppearance.State);
                    cpu.SetWord(Props + EggHatchAppearance.Spyro1AgeProperty, (uint)age);
                }
                else
                    cpu.SetByte(Object + 0x48, (byte)(EggHatchAppearance.State + age));
                cpu.SetByte(Object + 0x3C, 2);
                cpu.Call(At);
                Check(cpu.Byte(Object + 0x48) == 0xFD && cpu.Word(0x80075810) == 1,
                    "a missing sweep endpoint retires the egg before reading beyond the animation table");
            }
        }
    }

    static void HatchView()
    {
        const uint at = 0x80090000, egg = 0x80100000, player = 0x80078A58, camera = 0x80076DF8;
        var (code, labels) = UniversalBehaviorBundleBuilder.Assemble([
            UniversalSpecialBehaviors.ObjectiveUpdate([ObjectiveCollectibles.EggClass], "objective_upd", hatchView: true),
            UniversalSpecialBehaviors.HatchView()
        ], at);
        uint start = labels["native_hatch_start"], tick = labels["native_hatch_tick"];
        uint data = labels["native_hatch_view_data"], draw = labels["native_hatch_draw"];
        Check(Find(code, [UniversalMips.EncodeJ(3, start)]) == 1 && Find(code, [UniversalMips.EncodeJ(3, tick)]) == 1,
            "picking up an animated egg starts the render view and the objective update advances it");
        NativeExecutableCaves.RequireDisjoint();
        Check(!NativeHatchView.TryInstall(new byte[0x66000]), "the camera does not replace an unrecognized executable");
        foreach (int blockedSides in new[] { 0, 1, 2, 3, 4, 5 })
        {
            var cpu = new ObjectivesCpu();
            cpu.Put(at, code);
            cpu.Put(NativeHatchView.Cave, NativeHatchView.BuildRouter());
            cpu.Put(player, [45056u, 37937u, 9061u]);
            cpu.Put(camera, [45056u, 35455u, 9682u]);
            cpu.SetWord(camera + 0x24, 160u << 16);
            cpu.SetWord(camera + 0x28, 1024);
            cpu.SetWord(camera + 0x30, 0x80000011);
            cpu.Put(egg + 0x0C, [45056u, 38272u, 8704u]);
            const uint blocker = 0x80101000, capsule = 0x80102000, activeList = 0x800700F4;
            if (blockedSides is 4 or 5)
            {
                cpu.SetWord(activeList, blocker);
                cpu.SetWord(blocker + 8, capsule);
                cpu.SetWord(capsule, 1016);
                cpu.SetWord(capsule + 4, 600u << 16);
                cpu.SetByte(blocker + UniversalSpecialBehaviors.HideByte, 255);
                // A ram-sized actor either starts in the preferred view or enters after the pan.
                cpu.Put(blocker + 0x0C, [blockedSides == 4 ? 46300u : 52000u, 37750u, 8704u]);
            }
            cpu.SetWord(0x80076B80, 0x11223344);
            cpu.SetWord(0x80075808, 0x55667788);
            cpu.Handlers[0x8004AE38] = m =>
            {
                m.SetWord(0x80076B80, 1); m.SetWord(0x80075808, 2);
                bool closeSide = Math.Abs((int)m.Word(m.Regs[4]) - 45056) > 1600 ||
                    Math.Abs((int)m.Word(m.Regs[5]) - 45056) > 1600;
                return blockedSides == 2 || (blockedSides == 1 && m.Word(m.Regs[5]) > 45056) ||
                    (blockedSides == 3 && closeSide) ? 1u : 0u;
            };
            cpu.Handlers[0x80016AB4] = m => (uint)((int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * 4096 / Math.Tau) & 4095);
            cpu.Handlers[0x800171FC] = m =>
            {
                double x = (int)m.Word(m.Regs[4]), y = (int)m.Word(m.Regs[4] + 4);
                return (uint)Math.Sqrt(x * x + y * y);
            };
            List<uint> eyes = [];
            List<uint> facings = [];
            List<uint> bars = [];
            List<uint> barSteps = [];
            cpu.SetWord(UniversalSpecialBehaviors.HatchBarStep, 3);
            int titles = 0;
            const uint facingWord = player + 12;
            const uint facingAway = 192u << 16;
            cpu.SetWord(facingWord, facingAway);
            cpu.Handlers[NativeHatchView.Render] = m =>
            {
                eyes.Add(m.Word(camera));
                bars.Add(m.Word(UniversalSpecialBehaviors.HatchBars));
                barSteps.Add(m.Word(UniversalSpecialBehaviors.HatchBarStep));
                facings.Add(m.Word(facingWord) >> 16 & 0xFF);
                return 0;
            };
            cpu.Handlers[NativeHatchView.DrawWorldAndHud] = _ => 0;
            cpu.Handlers[0x80018880] = _ => 0;
            cpu.Handlers[0x80017FE4] = m =>
            {
                Check(m.Word(m.Regs[4]) == 0x454C494D && m.Word(m.Regs[4] + 4) == 0x53 &&
                    m.Word(m.Regs[5] + 4) == HatchCamera.NameY, "the hatchling name stays above the letterbox");
                titles++;
                return 0;
            };
            cpu.Regs[4] = egg;
            cpu.Call(start);
            void DrawAt(int frame, bool fresh = true)
            {
                cpu.SetWord(NativeHatchView.Frame, (uint)frame);
                cpu.Call(tick);
                if (!fresh) cpu.SetWord(NativeHatchView.Frame, (uint)frame + 1);
                cpu.Call(NativeHatchView.Cave);
                cpu.Call(NativeHatchView.CaptionGate);
            }
            DrawAt(5, fresh: false);
            Check(titles == 0, "a stale request is not drawn as a caption");
            Check(eyes[^1] == 45056 && cpu.Word(data + 20) == 0, "a request from another frame cannot draw into a loaded level");
            for (int frame = 6; frame <= HatchCamera.End + 4; frame++)
            {
                if (blockedSides == 5 && frame == 50) cpu.SetWord(blocker + 0x0C, 46300);
                if (blockedSides == 0 && frame == 121) cpu.SetWord(player + 4, 38607);
                cpu.SetWord(player + 0x78, frame switch { 120 => 39, 122 => 18, 125 => 2, _ => 0 });
                DrawAt(frame);
                if (blockedSides == 0 && frame == 121)
                {
                    Check(facings[^1] == 192, "the hatch view follows Spyro's gaze after he crosses the egg");
                    cpu.SetWord(player + 4, 37937);
                }
                if (blockedSides != 2 && frame is 120 or 122 or 125)
                    Check(frame == 125 ? facings[^1] == 192 : facings[^1] is 64 or 65,
                        "the hatch keeps Spyro's gaze through idle animations and yields when he runs");
            }
            Check(cpu.Word(camera) == 45056 && cpu.Word(camera + 4) == 35455 && cpu.Word(camera + 8) == 9682 &&
                cpu.Word(camera + 0x24) == 160u << 16 && cpu.Word(camera + 0x28) == 1024,
                "a hatch changes the renderer's eye temporarily and restores the gameplay pose");
            Check(cpu.Word(0x80076B80) == 0x11223344 && cpu.Word(0x80075808) == 0x55667788, "terrain probes restore the collision hit fields");
            cpu.Call(NativeHatchView.CaptionGate);
            Check(titles == EggHatchAppearance.FinishAt - 1 && cpu.Word(NativeHatchView.CaptionRequest) == 0,
                "the title accompanies the hatch, including where the camera is blocked, and clears before gameplay");
            Check(eyes.Take(12).All(x => x == 45056), "the camera waits for Spyro's approach to settle");
            int overscan = UniversalSpecialBehaviors.HatchBarOverscan;
            Check(bars[0] == 0 && bars[1] == overscan + 2 && bars[100] == overscan + HatchCamera.BarHeight && bars[^1] == 0
                && bars.Zip(barSteps).All(pair => pair.First == 0 || pair.Second == 0)
                && cpu.Word(UniversalSpecialBehaviors.HatchBars) == 0
                && cpu.Word(UniversalSpecialBehaviors.HatchBarStep) == 3,
                "the hatch eases its bars in and out, even behind an obstructed shot, and restores the host fields");
            int settled = blockedSides == 5 ? 116 : 100;
            Check((blockedSides == 2 ? facings[settled] == 192 : facings[settled] is 64 or 65) &&
                cpu.Word(facingWord) == facingAway, $"the hatch renders Spyro looking toward the egg and restores his gameplay heading (case {blockedSides}, facing {facings[settled]}, camera {eyes[settled]}, state {cpu.Word(data + 20)})");
            uint held = eyes[settled];
            Check((blockedSides == 0 && held > 46656 || blockedSides == 1 && held < 45056 || blockedSides == 2 && held == 45056 ||
                    blockedSides == 3 && held > 45056 && held <= 46656 || blockedSides is 4 or 5 && held < 45056) &&
                eyes[195] == held && eyes[^1] == 45056, "the shot tries an angle clear of terrain and actors, then restores gameplay");
            if (blockedSides == 5)
                Check(eyes[42] > 46000 && eyes.Skip(49).Take(24).Contains(45056u) &&
                    eyes.Zip(eyes.Skip(1)).All(pair => Math.Abs((int)pair.First - (int)pair.Second) <= 256),
                    "a moving ram triggers a gradual return and a new shot before the hatchling appears");
            if (blockedSides == 2) continue;
            cpu.Regs[4] = egg;
            cpu.Call(start);
            for (int frame = 1000; frame <= 1013; frame++) DrawAt(frame);
            Check(cpu.Word(NativeHatchView.Request) == 0 && cpu.Word(data + 20) == 1 && draw != 0, "a render request is consumed once");
            cpu.SetWord(player, 46656);
            DrawAt(1014);
            Check(cpu.Word(data) == 0 && eyes[^1] == 45056, "walking away gives the game its regular view immediately");
            cpu.SetWord(UniversalSpecialBehaviors.HatchBars, 22);
            cpu.SetWord(UniversalSpecialBehaviors.NativeBarsEnabled, 1);
            cpu.SetWord(player, 45056);
            cpu.Regs[4] = egg;
            cpu.Call(start);
            DrawAt(1100);
            Check(bars[^1] == 22 && cpu.Word(UniversalSpecialBehaviors.HatchBars) == 22
                && cpu.Word(UniversalSpecialBehaviors.HatchBarStep) == 3,
                "an existing native letterbox retains its state during the hatch render");
        }

        // The measured Stone Hill approach. Spyro coasts over the egg before the camera picks an angle.
        const int eggX = 149179, eggY = 135229, eyeX = 147029, eyeY = 134102;
        const uint target = 0x80104000, sight = target + 12;
        var crowded = new ObjectivesCpu();
        crowded.Put(at, code);
        crowded.Put(egg + 0x0C, [eggX, eggY, 20480]);
        crowded.Put(camera, [eyeX, eyeY, 21462]);
        crowded.SetWord(camera + 0x28, 241);
        crowded.Stubs[0x8004AE38] = 0;
        crowded.Handlers[0x80016AB4] = m => (uint)((int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * 4096 / Math.Tau) & 4095);
        void Choose(int playerX, int playerY)
        {
            crowded.Put(player, [(uint)playerX, (uint)playerY, 20841]);
            crowded.Regs[4] = egg; crowded.Regs[5] = camera; crowded.Regs[6] = target; crowded.Regs[7] = sight;
            crowded.Call(labels["HatchCameraCandidate"]);
        }
        (int X, int Y) View() => (eyeX + (int)crowded.Word(target) - eggX, eyeY + (int)crowded.Word(target + 4) - eggY);
        Choose(eggX + 140, eggY - 166);
        var open = View();
        double Separation((int X, int Y) eye) => (double)Math.Abs(140 * eye.Y + 166 * eye.X) /
            (eye.X * eye.X + eye.Y * eye.Y);
        Check(crowded.Regs[2] == 1 && 140 * open.X - 166 * open.Y < 0 && Separation(open) > .09,
            "with close silhouettes, the shot keeps the hatchling in front of Spyro");

        // A bank across the other side removes the foreground view from the candidates.
        crowded.Handlers[0x8004AE38] = m =>
        {
            int x = (int)m.Word(m.Regs[5]) - eggX, y = (int)m.Word(m.Regs[5] + 4) - eggY;
            return y > 0 || (Math.Abs(x - open.X) + Math.Abs(y - open.Y) < 64) ? 1u : 0u;
        };
        Choose(eggX + 140, eggY - 166);
        var bank = View();
        Check(crowded.Regs[2] == 1 && bank.Y < 0 && Separation(bank) > .09,
            "an obstructed foreground shot falls back to the best readable clear angle");
        crowded.Stubs[0x8004AE38] = 0;
        crowded.Handlers.Remove(0x8004AE38);
        Choose(eggX, eggY);
        Check(crowded.Regs[2] == 1, "coincident subjects still receive a terrain-checked hatch view");
    }

    static void Hud()
    {
        foreach (var (name, shape, model, address) in new[]
        {
            ("orb", ObjectiveOrbHud.OrbShape(), ObjectiveOrbHud.Model(UniversalSpecialBehaviors.EggModelAddress), UniversalSpecialBehaviors.EggModelAddress),
            ("egg", ObjectiveOrbHud.EggShape(), ObjectiveOrbHud.EggModel(UniversalSpecialBehaviors.EggHudAddress), UniversalSpecialBehaviors.EggHudAddress),
        })
        {
            byte[] m = model;
            Check(m[0] >= shape.Vertices.Count && m[0] <= 127 && m[1] == shape.Faces.Count && m[3] == 0xFF, $"{name} model header ({m[0]} corners, {m[1]} faces, {m.Length} bytes)");
            Check(W(m, 4) > address && W(m, 8) > W(m, 4) && W(m, 12) > W(m, 8) && W(m, 12) + 8 * m[1] == address + m.Length, $"{name}: pointers absolute and in order");
            bool baked = W(m, 4) == address + 0x10;
            Check(baked == (name == "orb"), $"{name}: the orb uses baked colours and the egg keeps the inventory lighting");
            // Every face wound so that cross(b - a, c - a) points into the model (the inventory models' rule).
            int positions = (int)(W(m, 4) - address), faceTable = (int)(W(m, 12) - address);
            (int X, int Y, int Z) P(int i) => ((sbyte)m[positions + 3 * i], (sbyte)m[positions + 3 * i + 1], (sbyte)m[positions + 3 * i + 2]);
            int inward = 0;
            for (int f = 0; f < m[1]; f++)
            {
                uint w = W(m, faceTable + 8 * f);
                var (a, b, c) = (P((int)(w >> 23 & 127)), P((int)(w >> 16 & 127)), P((int)(w >> 9 & 127)));
                var (u, v) = ((b.X - a.X, b.Y - a.Y, b.Z - a.Z), (c.X - a.X, c.Y - a.Y, c.Z - a.Z));
                var n = (u.Item2 * v.Item3 - u.Item3 * v.Item2, u.Item3 * v.Item1 - u.Item1 * v.Item3, u.Item1 * v.Item2 - u.Item2 * v.Item1);
                var o = shape.Faces[f].Outward;
                if (n.Item1 * o.X + n.Item2 * o.Y + n.Item3 * o.Z < 0) inward++;
            }
            Check(inward == m[1], $"{name}: every face turned the inventory's way ({inward} of {m[1]})");
            Check(shape.Vertices.All(p => p.Z <= 0.5 && p.Z >= -64.5 && Math.Abs(p.X) <= 33 && Math.Abs(p.Y) <= 33), $"{name}: stands from 0 to -64, as the column's egg");
            if (baked)
            {
                int colours = (int)(W(m, 8) - address);
                int colourCount = (faceTable - colours) / 4;
                for (int f = 0; f < m[1]; f++)
                {
                    uint shading = W(m, faceTable + 8 * f + 4);
                    int[] corners = [23, 16, 9, 2];
                    bool sphere = f < 3 * ObjectiveOrbHud.BallSides;
                    Check(corners.All(shift =>
                    {
                        uint index = (shading >> shift) & 127;
                        if (index >= colourCount) return false;
                        uint colour = W(m, colours + 4 * (int)index);
                        int red = (int)(colour & 255), green = (int)((colour >> 8) & 255), blue = (int)((colour >> 16) & 255);
                        return sphere ? green > red && green > blue : red > green && green > blue;
                    }), $"orb face {f}: every corner uses the green sphere or gold ring palette");
                }
            }
        }
        // The column's area: models, kinds, select, counter and line fit before the row code, for the most entries.
        foreach (int n in new[] { 1, 2, UniversalSpecialBehaviors.MaxDragonflyEggs })
        {
            var entries = Enumerable.Range(0, n).Select(i => (1 + i % 30, i % 200, i % 2 == 0 ? ObjectiveCollectibles.OrbColumnColour : ObjectiveCollectibles.EggColumnColour)).ToList();
            if (n == 1) entries = [(1, 195, ObjectiveCollectibles.EggColumnColour)];
            var area = UniversalSpecialBehaviors.ObjectiveColumnArea(entries);
            uint rowStart = UniversalSpecialBehaviors.EggModelAddress + (uint)UniversalSpecialBehaviors.InventoryEggModelCapacity(entries);
            uint last = area.Max(a => a.Address + 4 * (uint)a.Words.Length);
            Check(area.Zip(area.Skip(1)).All(p => p.First.Address + 4 * p.First.Words.Length <= p.Second.Address) && last <= rowStart,
                $"{n} entries: the column's area ends at 0x{last:X8}, the row code starts at 0x{rowStart:X8} ({rowStart - last} bytes to spare)");
        }
        uint[] total = UniversalSpecialBehaviors.OrbTotalRoutine();
        Check(total[^2] == 0x252F6425 && total[^1] == 0x64, "the line's format is \"%d/%d\"");
        var kindsOnlyEggs = UniversalSpecialBehaviors.ObjectiveColumnArea([(2, 7, ObjectiveCollectibles.EggColumnColour)]).Single(a => a.Address == UniversalSpecialBehaviors.ObjectiveKindsAddress).Words;
        var kindsBoth = UniversalSpecialBehaviors.ObjectiveColumnArea([(2, 7, ObjectiveCollectibles.EggColumnColour), (1, 3, ObjectiveCollectibles.OrbColumnColour)]).Single(a => a.Address == UniversalSpecialBehaviors.ObjectiveKindsAddress).Words;
        Check(kindsOnlyEggs[0] == 1 && kindsOnlyEggs[1] == ObjectiveCollectibles.EggColumnColour && kindsOnlyEggs[2] == UniversalSpecialBehaviors.EggHudAddress,
            "a game with eggs only shows the egg kind");
        Check(kindsBoth[0] == 2 && kindsBoth[1] == ObjectiveCollectibles.OrbColumnColour && kindsBoth[2] == UniversalSpecialBehaviors.OrbHudModelPointer && kindsBoth[3] == ObjectiveCollectibles.EggColumnColour,
            "a game with both turns from the orbs to the eggs");
        PickupLayout();
    }

    /// <summary>The orb pickup counter as Spyro 2 shows its own (measured on screen: the orb's cage 48 x 32 round a ball
    /// 40 x 27, the orb's middle at x 240, the count ending at x 206, the word from x 272).</summary>
    static void PickupLayout()
    {
        var orb = ObjectiveOrbHud.OrbShape();
        int ballCorners = 2 * ObjectiveOrbHud.BallSides + 2;
        var ball = orb.Vertices.Take(ballCorners).ToList();
        var cage = orb.Vertices.Skip(ballCorners).ToList();
        // The ball's corners lie on its ellipsoid (radius across, Upright times that up), its poles at the top and bottom.
        double ballAcross = 2 * ObjectiveOrbHud.BallRadius, ballHigh = ball.Max(v => v.Z) - ball.Min(v => v.Z);
        Check(ball.All(v => v.X * v.X + v.Y * v.Y <= ObjectiveOrbHud.BallRadius * ObjectiveOrbHud.BallRadius + 0.01),
            "the ball's corners lie within its radius");
        double cageAcross = cage.Max(v => v.X) - cage.Min(v => v.X);
        Check(cageAcross / ballAcross is > 1.1 and < 1.3,
            $"the gold cage hugs the ball as Spyro 2's does (cage {cageAcross:0} across a ball of {ballAcross:0}; Spyro 2: 48 round 40)");
        Check(Math.Abs(ballHigh / ballAcross - ObjectiveOrbHud.Upright) < 0.02 && ObjectiveOrbHud.Upright is > 1.05 and < 1.3,
            "the ball is stretched up to make up for the HUD's flatter drawing, so it comes out about 40 x 27 as Spyro 2's");
        byte[] model = ObjectiveOrbHud.Model(UniversalSpecialBehaviors.EggModelAddress);
        int colours = (int)(W(model, 8) - UniversalSpecialBehaviors.EggModelAddress), faceTable = (int)(W(model, 12) - UniversalSpecialBehaviors.EggModelAddress);
        int Green(uint index) => (int)(W(model, colours + 4 * (int)index) >> 8 & 255);
        // Each side of the ball: its top cap, its band round the middle, its bottom cap.
        int Brightest(int face) => new[] { 23, 16, 9 }.Max(shift => Green(W(model, faceTable + 8 * face + 4) >> shift & 127));
        Check(Enumerable.Range(0, ObjectiveOrbHud.BallSides).All(side => Brightest(3 * side) > Brightest(3 * side + 1) && Brightest(3 * side + 1) > Brightest(3 * side + 2))
            && Brightest(0) >= 150, "the ball is lit from above, the same whichever way it has turned, up to Spyro 2's grey-green highlight");
        var format = System.Text.Encoding.ASCII.GetString(UniversalSpecialBehaviors.OrbPickupHud.Format).TrimEnd('\0');
        int x = UniversalSpecialBehaviors.OrbPickupHud.TextX, step = UniversalSpecialBehaviors.OrbPickupHud.TextStep;
        int lastDigit = x + step * 3, word = x + step * format.IndexOf("ORB", StringComparison.Ordinal);
        Check(format.StartsWith("A%3d", StringComparison.Ordinal) && UniversalSpecialBehaviors.OrbPickupHud.IconX == 240
            && step >= 16 && lastDigit is >= 196 and <= 206 && word is >= 270 and <= 280,
            $"the orb's middle at x 240, the count's last digit at x {lastDigit} (Spyro 2 ends it at 206), the word from x {word} (Spyro 2: 272)");
        Check(UniversalSpecialBehaviors.OrbPickupHud.TextDepth >= 0x1300 && UniversalSpecialBehaviors.OrbPickupHud.IconDepth < 0x400,
            "the word's letters about 9 pixels high and the orb about 32 high, as Spyro 2's (not same-size letters and a small orb)");
    }

    static void Column()
    {
        var mixed = new List<(int, int, int)> { (2, 9, ObjectiveCollectibles.EggColumnColour), (1, 195, ObjectiveCollectibles.OrbColumnColour), (35, 12, ObjectiveCollectibles.OrbColumnColour) };
        var (code, data) = UniversalSpecialBehaviors.DragonflyEggInventoryRoutine(mixed);
        Check(code.Length > 0 && data.Length == 3 && data[0] == (0x7Fu << 24 | 1 << 16 | 195) && data[1] >> 24 == 0x7F && data[2] == (0x7Eu << 24 | 2 << 16 | 9),
            "the column lists the orbs first (the game's counter counts them), then the eggs");
        Check(UniversalSpecialBehaviors.CountedInColumn(mixed) == 2 && UniversalSpecialBehaviors.CountedInColumn([(1, 1, 3), (2, 2, 0)]) == 2,
            "100% and the doorway count the orbs (and dragonfly eggs), not the Year of the Dragon eggs");
        Check(Refuses(() => UniversalSpecialBehaviors.DragonflyEggInventoryRoutine([(1, 1, 8)])) && Refuses(() => UniversalSpecialBehaviors.DragonflyEggInventoryRoutine([(36, 1, ObjectiveCollectibles.OrbColumnColour)])),
            "other marks and a new world's level index refused");
        Check(UniversalSpecialBehaviors.ObjectiveKindsIn(mixed).SequenceEqual([ObjectiveCollectibles.OrbColumnColour, ObjectiveCollectibles.EggColumnColour]) &&
            UniversalSpecialBehaviors.ObjectiveKindsIn([(1, 1, 0)]).Count == 0, "the kinds present, in display order");
    }

    static void Cpu()
    {
        // The column's select and kind counter run on a test CPU over a made-up list and collected bits.
        var entries = new List<(int, int, int)> { (2, 128, ObjectiveCollectibles.EggColumnColour), (1, 195, ObjectiveCollectibles.OrbColumnColour),
            (1, 196, ObjectiveCollectibles.OrbColumnColour), (4, 59, ObjectiveCollectibles.OrbColumnColour), (4, 60, ObjectiveCollectibles.EggColumnColour) };
        var cpu = new ColumnCpu();
        foreach (var (address, words) in UniversalSpecialBehaviors.ObjectiveColumnArea(entries)) cpu.Put(address, words);
        cpu.Put(UniversalSpecialBehaviors.EggInventoryData, UniversalSpecialBehaviors.DragonflyEggInventoryRoutine(entries).Data);
        void Bit(int level, int row) { uint at = 0x80077908 + 32 * (uint)level + 4 * (uint)(row >> 5); cpu.Put(at, cpu.Get(at) | 1u << (row & 31)); }
        Bit(1, 195); Bit(4, 60); Bit(3, 7);
        (uint Found, uint Placed) Count(int level, int kind)
        {
            cpu.Regs[4] = (uint)level; cpu.Regs[5] = (uint)kind;
            cpu.Call(UniversalSpecialBehaviors.ObjectiveCountKindAddress);
            return (cpu.Regs[2], cpu.Regs[3]);
        }
        const int Orb = ObjectiveCollectibles.OrbColumnColour, Egg = ObjectiveCollectibles.EggColumnColour;
        Check(Count(1, Orb) == (1, 2) && Count(4, Orb) == (0, 1) && Count(2, Orb) == (0, 0), "orbs found/placed per level");
        Check(Count(2, Egg) == (0, 1) && Count(4, Egg) == (1, 1) && Count(1, Egg) == (0, 0) && Count(3, Egg) == (0, 0), "Year of the Dragon eggs found/placed per level");
        Check(Count(-1, Orb) == (1, 3) && Count(-1, Egg) == (1, 2), "the whole game's of each kind");
        (uint Mark, uint Model, uint A0) Select(uint spin)
        {
            cpu.Put(0x80077FE4, spin); cpu.Regs[4] = 0x1234;
            cpu.Call(UniversalSpecialBehaviors.ObjectiveSelectAddress);
            return (cpu.Regs[2], cpu.Regs[3], cpu.Regs[4]);
        }
        Check(Select(5) == (Orb, UniversalSpecialBehaviors.OrbHudModelPointer, 0x1234) && Select(200) == (Egg, UniversalSpecialBehaviors.EggHudAddress, 0x1234),
            "the column turns from the orbs to the eggs with the chest's spin (the level kept in a0)");
        var one = new ColumnCpu();
        foreach (var (address, words) in UniversalSpecialBehaviors.ObjectiveColumnArea([(4, 60, Egg)])) one.Put(address, words);
        one.Put(0x80077FE4, 5); one.Call(UniversalSpecialBehaviors.ObjectiveSelectAddress); uint first = one.Regs[2];
        one.Put(0x80077FE4, 200); one.Call(UniversalSpecialBehaviors.ObjectiveSelectAddress);
        Check(first == Egg && one.Regs[2] == Egg, "one kind: always that one");
    }

    static void Ledger()
    {
        static ObjectiveCount C(ObjectiveKindInfo k, int found, int total) => new(k, found, total);
        // Spyro the Dragon as it is: 12,000 treasure (before Gnasty's Loot), 80 dragons, 12 eggs.
        Check(ObjectiveLedger.SpyroTheDragon([C(ObjectiveLedger.Gem, 12000, 14000), C(ObjectiveLedger.Dragon, 80, 80), C(ObjectiveLedger.Egg, 12, 12)]) == 100, "the game's own: everything is 100%");
        Check(ObjectiveLedger.SpyroTheDragon([C(ObjectiveLedger.Gem, 14000, 14000), C(ObjectiveLedger.Dragon, 80, 80), C(ObjectiveLedger.Egg, 12, 12)]) == 120, "Gnasty's Loot's gems: 120%");
        Check(ObjectiveLedger.SpyroTheDragon([C(ObjectiveLedger.Gem, 6000, 14000), C(ObjectiveLedger.Dragon, 40, 80), C(ObjectiveLedger.Egg, 6, 12)]) == 50, "half of each: 50%");
        // With orbs and Year of the Dragon eggs: exactly 100 with all, 99 without the last of any kind.
        ObjectiveCount[] all = [C(ObjectiveLedger.Gem, 12000, 14000), C(ObjectiveLedger.Dragon, 80, 80), C(ObjectiveLedger.Egg, 12, 12), C(ObjectiveLedger.YotdEgg, 2, 2), C(ObjectiveLedger.Orb, 2, 2)];
        Check(ObjectiveLedger.SpyroTheDragon(all) == 100, "with orbs and Year of the Dragon eggs: 100% with everything");
        for (int i = 1; i < all.Length; i++)
        {
            var less = all.ToArray(); less[i] = less[i] with { Found = less[i].Found - 1 };
            Check(ObjectiveLedger.SpyroTheDragon(less) == 99, $"one {all[i].Kind.Name} missing: 99%");
        }
        // The same divisor the game writes: 12,000 + 100 a kind's item past the game's (eggs and orbs) + 60 a dragon past 80.
        int Divisor(int eggs, int orbs, int dragons) => (50 * 12000 + 6000 * dragons + 10000 * (eggs + orbs)) / 100;
        Check(Divisor(14, 2, 80) == NativeDragonTotals.Divisor(14 + 2 - NativeEggTotals.RetailTotal, 80) && Divisor(12, 0, 85) == NativeDragonTotals.Divisor(0, 85),
            "the ledger's divisor is the one the exports write");
        // A kind the game does not hold takes no share; a bonus kind adds its share above 100%.
        Check(ObjectiveLedger.Percent([C(ObjectiveLedger.Dragon, 3, 3), C(ObjectiveLedger.Orb, 0, 0)], ObjectiveLedger.SpyroTheDragonWeight) == 100, "no orbs: not held back by orbs");
        Check(ObjectiveLedger.Percent([C(ObjectiveLedger.Orb, 2, 2), C(ObjectiveLedger.SkillPoint, 1, 2)], k => k.Bonus ? 1000 : 10000) == 105 &&
            ObjectiveLedger.Percent([C(ObjectiveLedger.Orb, 2, 2), C(ObjectiveLedger.SkillPoint, 0, 2)], k => k.Bonus ? 1000 : 10000) == 100, "a bonus kind's share is added above 100%");
        Check(ObjectiveLedger.Present([C(ObjectiveLedger.Orb, 0, 2), C(ObjectiveLedger.YotdEgg, 0, 0), C(ObjectiveLedger.Dragon, 1, 4)]).Select(c => c.Kind.Id).SequenceEqual(["dragon", "orb"]),
            "the kinds present, in the screens' order");
        Check(Refuses(() => ObjectiveLedger.Percent([C(ObjectiveLedger.Orb, 3, 2)], ObjectiveLedger.SpyroTheDragonWeight)), "more found than placed refused");
    }

    static void Goal()
    {
        foreach (bool column in new[] { false, true })
        {
            byte[] total = ObjectiveEndGoals.Gate(ObjectiveEndGoal.Total(90), column);
            Check(total.Length == 72, "the doorway's test is its 18 words");
            // slti v0,v0,90; bne v0,zero -> 0x8008351C; a0 = 2 in its delay slot.
            int s = Enumerable.Range(0, 18).First(i => W(total, 4 * i) == 0x2842005A);
            uint bne = W(total, 4 * s + 4);
            Check(bne >> 26 == 5 && ObjectiveEndGoals.GateAddress + 4 * (uint)(s + 1) + 4 + (uint)((short)(bne & 0xFFFF) << 2) == ObjectiveEndGoals.Refuse && W(total, 4 * s + 8) == 0x24040002, "a short total is refused (branch to the closed doorway), a0 = 2 for the opening");
            Check(column == (W(total, 0) == UniversalMips.EncodeJ(3, UniversalEggProgress.CountAddress)), "orbs counted only when the game has them");
        }
        byte[] percent = ObjectiveEndGoals.Gate(ObjectiveEndGoal.Percent(100), false);
        Check(W(percent, 0) == UniversalMips.EncodeJ(3, ObjectiveEndGoals.Percentage) && W(percent, 8) == 0x28420064, "a percentage goal asks the game's own percentage");
        Check(Refuses(() => ObjectiveEndGoals.Gate(ObjectiveEndGoal.Everything, false)) && Refuses(() => ObjectiveEndGoals.Gate(ObjectiveEndGoal.Total(0), false)) &&
            Refuses(() => ObjectiveEndGoals.Gate(ObjectiveEndGoal.Percent(121), false)) && ObjectiveEndGoal.Total(1000).Refusal() != null, "bad goals refused");
        // Gnasty's World's overlay round the test (USA bytes), a stand-in for the game's own test between: the editor tells
        // the game's test by its first word (lui v0,0x8007), and carries none of the game's code.
        uint[] retail = [0x3C028007, .. Enumerable.Repeat(0xA5A5A5A5u, 17)];
        int at = (int)(ObjectiveEndGoals.GateAddress - UniversalOverlay.Base);
        byte[] overlay = new byte[at + 0x200];
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at - 8), 0x1440072B);
        for (int i = 0; i < 18; i++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at + 4 * i), retail[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at + 72), 0x240500FC);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(at + 76), 0x0C00ACE4);
        Check(ObjectiveEndGoals.HasDoorway(overlay) && ObjectiveEndGoals.Read(overlay) == ObjectiveEndGoal.Everything, "the game's own test reads as everything");
        Check(ObjectiveEndGoals.Apply(overlay, ObjectiveEndGoal.Everything, false) == null, "everything changes nothing");
        byte[] withTotal = ObjectiveEndGoals.Apply(overlay, ObjectiveEndGoal.Total(90), true)!;
        Check(ObjectiveEndGoals.Read(withTotal) == ObjectiveEndGoal.Total(90) && ObjectiveEndGoals.Apply(withTotal, ObjectiveEndGoal.Total(90), true) == null, "a total is written and read back");
        Check(withTotal.AsSpan(0, at).SequenceEqual(overlay.AsSpan(0, at)) && withTotal.AsSpan(at + 72).SequenceEqual(overlay.AsSpan(at + 72)), "only the test's words change");
        byte[] withPercent = ObjectiveEndGoals.Apply(withTotal, ObjectiveEndGoal.Percent(75), false)!;
        Check(ObjectiveEndGoals.Read(withPercent) == ObjectiveEndGoal.Percent(75), "a goal can be changed again");
        byte[] portal = overlay.ToArray(); UniversalEggUnlocks.PortalGate(14).CopyTo(portal, at);
        Check(ObjectiveEndGoals.Read(portal) == ObjectiveEndGoal.Everything, "the column's test (every orb or dragonfly egg too) reads as everything");
        byte[] rebuilt = new byte[overlay.Length];
        Check(!ObjectiveEndGoals.HasDoorway(rebuilt) && Refuses(() => ObjectiveEndGoals.Apply(rebuilt, ObjectiveEndGoal.Total(5), false)), "no doorway (Gnasty's World rebuilt): refused");
        string dir = Path.Combine(Path.GetTempPath(), "spyro-objectives-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Check(ObjectiveEndGoal.Load(dir) == ObjectiveEndGoal.Everything, "no file: everything");
            ObjectiveEndGoal.Save(dir, ObjectiveEndGoal.Total(42));
            Check(ObjectiveEndGoal.Load(dir) == ObjectiveEndGoal.Total(42), "a total is saved");
            ObjectiveEndGoal.Save(dir, ObjectiveEndGoal.Percent(100));
            Check(ObjectiveEndGoal.Load(dir) == ObjectiveEndGoal.Percent(100), "a percentage is saved");
            ObjectiveEndGoal.Save(dir, ObjectiveEndGoal.Everything);
            Check(!File.Exists(ObjectiveEndGoal.PathFor(dir)), "everything removes the file");
            File.WriteAllText(ObjectiveEndGoal.PathFor(dir), "{\"goal\":\"total\",\"value\":0}");
            Check(Refuses(() => ObjectiveEndGoal.Load(dir)), "a bad file refused");
        }
        finally { Directory.Delete(dir, true); }
        Check(ObjectiveEndGoal.Total(3).Describe().Contains("3 dragons, eggs and orbs") && ObjectiveEndGoal.Percent(50).Describe().Contains("50%"), "goals in words");
    }

    static void Totals()
    {
        byte[] exe = new byte[0x66000];
        Check(ObjectiveTotals.ReadColumn(exe).Total == 0, "no column: nothing counted");
        var items = new List<(int Level, int Row, int Colour)> { (1, 195, ObjectiveCollectibles.OrbColumnColour), (1, 196, ObjectiveCollectibles.OrbColumnColour), (35, 7, ObjectiveCollectibles.OrbColumnColour) };
        UniversalEggProgress.CountRoutine(items.Count).CopyTo(exe, (int)(UniversalEggProgress.CountAddress - UniversalExeBindings.ExeBase));
        for (int i = 0; i < items.Count; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan((int)(UniversalSpecialBehaviors.EggInventoryData - UniversalExeBindings.ExeBase) + 4 * i),
                (uint)(items[i].Colour << 24 | items[i].Level << 16 | items[i].Row));
        var (total, orbs, per) = ObjectiveTotals.ReadColumn(exe);
        Check(total == 3 && orbs == 3 && per[1] == 2 && per[35] == 1, "orbs read back by level");
        Check(ObjectiveEndGoals.ColumnInstalled(exe, new byte[exe.Length]) && !ObjectiveEndGoals.ColumnInstalled(exe, exe), "the column's counter seen");
    }
}
