using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>--source USA.bin: the controller added to every ground level of the original game (read only): the level's
/// update and copy-buffer bindings are the only executable words that change, the level's own code is untouched, the
/// controller sits where its copy buffer was and goes on to the level's own update, the memory check refuses in the owner's
/// words, a level with signs keeps its marker before the new update, and the controller's code moves with its place.</summary>
static class Source
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new InvalidOperationException(what); }
    static void Refuse(Action a, string what) { try { a(); } catch (InvalidDataException) { checks++; return; } throw new InvalidOperationException(what); }

    public static int Run(string usa, string? spyro2)
    {
        var disc = UniversalDiscImage.Read(usa);
        byte[] original = disc.Exe.ToArray();
        int installed = 0, refused = 0;
        for (int i = 0; i < 35; i++)
        {
            int levelId = (i / 6 + 1) * 10 + i % 6, entry = 10 + 2 * i;
            if (levelId % 10 == 5) continue;                                    // flight levels never swim
            byte[] exe = original.ToArray();
            byte[] overlay = disc.EntryBytes(entry - 1), data = disc.EntryBytes(entry);
            var before = UniversalExeBindings.Read(exe, levelId);
            var ov = new UniversalOverlay(overlay, before);
            NativeSwimmingInstall result;
            try { result = NativeSwimming.Install(exe, levelId, overlay, data, $"level {levelId}"); }
            catch (InvalidDataException e)
            {
                Check(e.Message.Contains("no room for swimming") && e.Message.Contains("Take some objects out"), $"level {levelId} is refused in plain words: {e.Message}");
                Check(exe.AsSpan().SequenceEqual(original), $"a refused level {levelId} leaves the executable alone");
                refused++;
                continue;
            }
            installed++;
            var after = UniversalExeBindings.Read(exe, levelId);
            Check(after[UniversalExeBindings.UpdateGlobal].Value == result.Controller, $"level {levelId}'s update is the controller's entry");
            Check(after[UniversalExeBindings.CopyBufferGlobal].Value == result.CopyBuffer && result.CopyBuffer > ov.CopyBuffer, $"level {levelId}'s copy buffer moved past the code");
            foreach (var (global, binding) in before)
                if (global != UniversalExeBindings.UpdateGlobal && global != UniversalExeBindings.CopyBufferGlobal)
                    Check(after[global].Value == binding.Value, $"level {levelId}'s other bindings stay");
            var changed = Enumerable.Range(0, exe.Length / 4).Where(k => BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(4 * k)) != BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(4 * k)))
                .Select(k => UniversalExeBindings.ExeBase + 4 * (uint)k).ToHashSet();
            var bindingWords = new[] { before[UniversalExeBindings.UpdateGlobal], before[UniversalExeBindings.CopyBufferGlobal] }.SelectMany(b => new[] { b.LuiAddress, b.AddiuAddress }).ToHashSet();
            Check(changed.IsSubsetOf(bindingWords) && changed.Count >= 2, $"level {levelId}: only its two bindings' words change in the executable");
            int keep = checked((int)(ov.CopyBuffer - UniversalOverlay.Base));
            Check(result.Overlay.AsSpan(0, keep).SequenceEqual(overlay.AsSpan(0, keep)), $"level {levelId}'s own code is untouched");
            var (code, entryAt, _, _) = NativeSwimming.ControllerParts(result.Controller, ov.Update, 0, schedule: true, cacheGlobals: true);
            Check(entryAt == result.Controller && result.Overlay.AsSpan(checked((int)(result.Controller - UniversalOverlay.Base)), code.Length).SequenceEqual(code),
                $"level {levelId}: the controller sits after the level's code and goes on to its update");
            Check(NativeSwimming.InstalledController(exe, levelId, result.Overlay) is not null &&
                  !NativeSwimming.PlaysLate(exe, levelId, result.Overlay), $"level {levelId}: compact controller recognized as physics only");
            Check(result.Controller - ov.CopyBuffer < 16 && result.Overlay.Length % 0x800 == 0 && result.BytesLeft >= 0, $"level {levelId}: placed at once, whole sectors, within memory");
        }
        // An earlier export used the same layout marker without the dive-floor feature bit.
        {
            const int levelId = 11, entry = 12;
            byte[] exe = original.ToArray();
            byte[] overlay = disc.EntryBytes(entry - 1);
            var old = new UniversalOverlay(overlay, UniversalExeBindings.Read(exe, levelId));
            var installedSwim = NativeSwimming.Install(exe, levelId, overlay, disc.EntryBytes(entry), "Stone Hill");
            var (code, _, data, _) = NativeSwimming.ControllerParts(installedSwim.Controller, old.Update, 0,
                schedule: true, cacheGlobals: true, trackDiveFloor: false);
            code.CopyTo(installedSwim.Overlay, checked((int)(installedSwim.Controller - UniversalOverlay.Base)));
            Check(NativeSwimming.InstalledController(exe, levelId, installedSwim.Overlay) ==
                (data + NativeSwimming.ModeOffset, data + NativeSwimming.FloorOffset),
                "controllers exported before dive-floor tracking keep their original state addresses");
            var prior = NativeSwimming.ControllerParts(installedSwim.Controller, old.Update, 0,
                schedule: true, cacheGlobals: true, swimView: false);
            prior.Code.CopyTo(installedSwim.Overlay, checked((int)(installedSwim.Controller - UniversalOverlay.Base)));
            Check(NativeSwimming.InstalledController(exe, levelId, installedSwim.Overlay) ==
                (prior.Data + NativeSwimming.ModeOffset, prior.Data + NativeSwimming.FloorOffset),
                "controllers with dive-floor tracking and the earlier camera retain their state addresses");
            var before = NativeSwimming.ControllerParts(installedSwim.Controller, old.Update, 0,
                schedule: true, cacheGlobals: true, ownPose: false);
            before.Code.CopyTo(installedSwim.Overlay, checked((int)(installedSwim.Controller - UniversalOverlay.Base)));
            Check(NativeSwimming.InstalledController(exe, levelId, installedSwim.Overlay) ==
                (before.Data + NativeSwimming.ModeOffset, before.Data + NativeSwimming.FloorOffset),
                "controllers exported before the pose shown was kept in step keep their state addresses too");
        }
        Check(installed >= 20, $"most ground levels take it ({installed} did, {refused} have no room)");
        Console.WriteLine($"installed in {installed} ground levels, {refused} without room");

        // A level whose update carries the sign marker keeps it in front of the controller's entry.
        {
            int levelId = 10, entry = 10;
            byte[] exe = original.ToArray();
            byte[] overlay = disc.EntryBytes(entry - 1);
            var ov = new UniversalOverlay(overlay, UniversalExeBindings.Read(exe, levelId));
            int at = checked((int)(ov.Update - UniversalOverlay.Base));
            byte[] signed = overlay.ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(at - 12), UniversalSpecialBehaviors.SignHookMarker);
            BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(at - 8), UniversalMips.EncodeJ(2, ov.Update - 0x40));
            BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(at - 4), 0);
            var result = NativeSwimming.Install(exe, levelId, signed, disc.EntryBytes(entry), "Artisans");
            int e = checked((int)(result.Controller - UniversalOverlay.Base));
            Check(result.Overlay.AsSpan(e - 12, 12).SequenceEqual(signed.AsSpan(at - 12, 12)), "the sign marker and its jump stand before the new update");
        }
        Swims(usa, disc, original, spyro2);
        Polish(disc, original);
        Console.WriteLine($"SWIM_SOURCE_OK checks={checks}");
        return 0;
    }

    /// <summary>The swimming's last gaps (2026-11-30), with the USA game: a world level's controller hooks its late part in at play (every
    /// ground level's start-up sets the particle update again, so the hook never outlives its level), and the liquids' light alone takes
    /// a level's particle update with the materials' kinds in its data.</summary>
    static void Polish(UniversalDiscImage disc, byte[] original)
    {
        int ground = 0;
        for (int i = 0; i < 35; i++)
        {
            int id = (i / 6 + 1) * 10 + i % 6;
            if (id % 10 == 5) continue;
            Check(UniversalExeBindings.Read(original, id).ContainsKey(NativeSwimming.ParticleUpdateGlobal), $"level {id}'s start-up sets the particle update");
            ground++;
        }
        Check(ground == 30, "every ground level's start-up sets the particle update (a world level's hook is undone as the next level loads)");
        int dry = 21, dryEntry = 10 + 2 * ((dry / 10 - 1) * 6 + dry % 10);
        byte[] overlay = disc.EntryBytes(dryEntry - 1), data = disc.EntryBytes(dryEntry);
        var before = UniversalExeBindings.Read(original, dry);
        // A world level's controller binds its update and copy buffer and uses the resident surface motion hook.
        byte[] world = original.ToArray();
        var hooked = NativeSwimming.Install(world, dry, overlay, data, "Dry Canyon", late: true, hooked: true);
        var changed = Enumerable.Range(0, world.Length / 4).Where(k => BinaryPrimitives.ReadUInt32LittleEndian(world.AsSpan(4 * k)) != BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(4 * k)))
            .Select(k => UniversalExeBindings.ExeBase + 4 * (uint)k).ToHashSet();
        var allowed = new[] { before[UniversalExeBindings.UpdateGlobal], before[UniversalExeBindings.CopyBufferGlobal] }.SelectMany(b => new[] { b.LuiAddress, b.AddiuAddress }).ToHashSet();
        allowed.Add(NativeSwimSurfaceMotion.CallSite);
        allowed.UnionWith(NativeSwimBubbleDepth.CallSites);
        allowed.Add(NativeSwimPauseAudio.PauseStopCall);
        allowed.Add(NativeSwimPauseAudio.InventoryStopCall);
        allowed.Add(NativeSwimPauseAudio.MixerCall);
        for (uint word = NativeSwimSurfaceMotion.Stub; word < NativeSwimSurfaceMotion.End; word += 4) allowed.Add(word);
        for (int i = 0; i < NativeIdlePoses.Own.Length; i++) allowed.Add(NativeIdlePoses.Table + 4 * (uint)i);
        for (uint word = NativeSwimBubbleDepth.Stub; word < NativeSwimBubbleDepth.End; word += 4) allowed.Add(word);
        for (uint word = NativeSwimPauseAudio.Stub; word < NativeSwimPauseAudio.End; word += 4) allowed.Add(word);
        Check(changed.IsSubsetOf(allowed) && hooked.Late != 0 && UniversalExeBindings.Read(world, dry)[NativeSwimming.ParticleUpdateGlobal].Value == before[NativeSwimming.ParticleUpdateGlobal].Value,
            "a world level's controller leaves the particle update's binding (the window keeps none): it hooks its late part in at play");
        Check(changed.Contains(NativeSwimSurfaceMotion.CallSite) &&
              BinaryPrimitives.ReadUInt32LittleEndian(world.AsSpan((int)(NativeSwimSurfaceMotion.Callback - UniversalExeBindings.ExeBase))) == 0,
            "the native motion hook starts with no active swimmer");
        Check(NativeSwimBubbleDepth.CallSites.All(changed.Contains) &&
              UniversalExeBindings.Word(world, NativeSwimBubbleDepth.Callback) == 0 &&
              UniversalExeBindings.Word(world, NativeSwimBubbleDepth.ParticleDraw) == UniversalExeBindings.Word(original, NativeSwimBubbleDepth.ParticleDraw),
            "the renderer starts with no registered swimmer, and the native particle code remains unchanged");
        int soundStart = (int)(NativeSwimming.PlaySound - UniversalExeBindings.ExeBase);
        int soundBytes = (int)(0x80057000u - NativeSwimming.PlaySound);
        Check(changed.Contains(NativeSwimPauseAudio.PauseStopCall) && changed.Contains(NativeSwimPauseAudio.InventoryStopCall) &&
              changed.Contains(NativeSwimPauseAudio.MixerCall) &&
              world.AsSpan(soundStart, soundBytes).SequenceEqual(original.AsSpan(soundStart, soundBytes)),
            "swimming binds the pause and mixer calls while keeping the native sound library's certified bytes");
        byte[] alteredPause = original.ToArray();
        alteredPause[(int)(NativeSwimPauseAudio.PauseStopCall - UniversalExeBindings.ExeBase) + 4] ^= 1;
        Refuse(() => NativeSwimPauseAudio.PatchExe(alteredPause), "the swim pause hook rejects a changed pause delay slot");
        NativeExecutableCaves.RequireDisjoint();
        byte[] drawFirst = original.ToArray(), swimFirst = original.ToArray();
        Dictionary<int, int> distances = new() { [dry] = 1536 };
        NativeDrawBufferGuard.PatchExe(drawFirst, distances);
        NativeSwimSurfaceMotion.PatchExe(drawFirst);
        NativeSwimBubbleDepth.PatchExe(drawFirst);
        NativeSwimPauseAudio.PatchExe(drawFirst);
        NativeSwimPauseAudio.PatchExe(swimFirst);
        NativeSwimBubbleDepth.PatchExe(swimFirst);
        NativeSwimSurfaceMotion.PatchExe(swimFirst);
        NativeDrawBufferGuard.PatchExe(swimFirst, distances);
        NativeSwimSurfaceMotion.PatchExe(swimFirst);
        NativeSwimBubbleDepth.PatchExe(swimFirst);
        NativeSwimPauseAudio.PatchExe(swimFirst);
        Check(drawFirst.AsSpan().SequenceEqual(swimFirst), "the swimming movement, draw and audio hooks compose with the draw-buffer guard in either order");
        Check(NativeSwimming.InstalledController(world, dry, hooked.Overlay) is { } found && found.Mode > hooked.Controller && NativeSwimming.PlaysLate(world, dry, hooked.Overlay),
            "it is found again, its late part playing (the look and the swims read it)");
        // The liquids' light alone: the particle update bound to its late part, the kinds in its data.
        byte[] lava = original.ToArray(); byte[] kinds = new byte[NativeSwimming.Materials]; kinds[3] = 2; kinds[5] = 3;
        var light = NativeSwimming.InstallLiquidLight(lava, dry, overlay, data, "Dry Canyon", kinds) ?? throw new InvalidOperationException("no liquids' light");
        var bound = UniversalExeBindings.Read(lava, dry);
        Check(bound[NativeSwimming.ParticleUpdateGlobal].Value == light.Late && light.Late > light.Controller && bound[UniversalExeBindings.UpdateGlobal].Value == light.Update,
            "the liquids' light takes the level's particle update, then goes on to the level's own");
        var parts = NativeSwimming.LiquidLightParts(light.Controller, before[UniversalExeBindings.UpdateGlobal].Value, before[NativeSwimming.ParticleUpdateGlobal].Value);
        int at = checked((int)(parts.Data + NativeSwimming.LiquidKindsOffset - UniversalOverlay.Base));
        Check(light.Overlay.AsSpan(at, NativeSwimming.Materials).SequenceEqual(kinds) && light.Overlay.AsSpan(checked((int)(light.Controller - UniversalOverlay.Base)), (int)(parts.Data - parts.Entry)).SequenceEqual(parts.Code.AsSpan(0, (int)(parts.Data - parts.Entry))),
            "its code after the level's, the materials' kinds in its data");
        Check(light.CodeBytes < NativeSwimming.RoomNeeded / 2 && light.BytesLeft >= 0, "it is small and the level still fits");
    }

    /// <summary>Spyro 2's swims on his own body (2026-11-29), with the USA game: his own animations read and written back as the game
    /// reads them, his model's parts and faces, the five swim ids free in every level, a level that swims taking a stream of them, and
    /// the export step leaving a game without swimming levels alone.</summary>
    static void Swims(string usa, UniversalDiscImage disc, byte[] exe, string? spyro2)
    {
        var source = NativePlayerAnimationSource.CaptureAsync(usa).GetAwaiter().GetResult();
        var steps = NativeSpyroFrames.StepTable(source.Executable);
        Check(steps.Length == 128 && NativeSpyroFrames.StepTable(exe).SequenceEqual(steps), "the step table comes from the executable");
        var package = source.ResidentPackage.ToArray();
        var stand = NativeSwimAnimations.Standing(source).Whole();
        Check(stand.Length == NativeSpyroFrames.Vertices && stand.Max(v => v.Z) is > 340 and < 400 && stand.Min(v => v.Z) < -300,
            "his standing pose: 238 vertices, feet about 368 under his origin, horns over 300 above it");
        var faces = NativeSwimAnimations.SpyroFaces(package, NativePlayerAnimationSource.ResidentGeometryOffset);
        Check(faces.Count == 355 && faces.Count(f => f.Vertices.Length == 4) == 76 && faces.All(f => f.Vertices.All(v => v < NativeSpyroFrames.Vertices)),
            "his model: 355 faces (76 four-cornered), every corner one of his 238 vertices");
        Check(faces.All(f => NativeSpyroColours.Palettes.Contains(f.Palette)), "every face painted with one of his 17 palettes");
        // Every resident animation of his read and written back within the tolerance.
        int worst = 0, records = 0;
        foreach (int id in source.SharedAnimationIds)
        {
            int root = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(package.AsSpan(0x38 + 4 * id)));
            int frames = BinaryPrimitives.ReadInt16LittleEndian(package.AsSpan(root));
            var own = Enumerable.Range(0, frames).Select(f => NativeSpyroFrames.Decode(package, root, f, steps, NativePlayerAnimationSource.ResidentGeometryOffset)).ToList();
            byte[] rec = NativeSpyroFrames.Encode(id, own, package.AsSpan(root, NativeSpyroFrames.HeaderBytes), steps);
            for (int f = 0; f < frames; f++)
            {
                var a = NativeSpyroFrames.Decode(rec, 8, f, steps).Whole(); var b = own[f].Whole();
                for (int v = 0; v < a.Length; v++) worst = Math.Max(worst, Math.Max(Math.Abs(a[v].X - b[v].X), Math.Max(Math.Abs(a[v].Y - b[v].Y), Math.Abs(a[v].Z - b[v].Z))));
            }
            records++;
        }
        Check(records == 22 && worst <= NativeSpyroFrames.Tolerance + 1, $"his 22 resident animations written anew read back within {NativeSpyroFrames.Tolerance} units (worst {worst})");
        // The five ids: no level's stream and nothing resident uses them.
        Check(source.Levels.All(l => l.Stream.Records.All(r => !NativeSwimAnimations.Ids.Contains(r.AnimationId))) &&
              NativeSwimAnimations.Ids.All(i => !source.SharedAnimationIds.Contains(i)), "no level of the game and none of his resident animations use the swims' ids");
        // A stream of five (his own swim-like run, under the swims' ids) into a level that swims (Dry Canyon with the controller).
        int run = 12, runRoot = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(package.AsSpan(0x38 + 4 * run)));
        var runFrames = Enumerable.Range(0, BinaryPrimitives.ReadInt16LittleEndian(package.AsSpan(runRoot)))
            .Select(f => NativeSpyroFrames.Decode(package, runRoot, f, steps, NativePlayerAnimationSource.ResidentGeometryOffset)).ToList();
        var recs = NativeSwimAnimations.Ids.Select(id => NativeSpyroFrames.Encode(id, runFrames, package.AsSpan(runRoot, NativeSpyroFrames.HeaderBytes), steps)).ToList();
        byte[] stream = [.. recs.SelectMany(r => r), .. BitConverter.GetBytes(-1)];
        int dry = 21, dryEntry = 10 + 2 * ((dry / 10 - 1) * 6 + dry % 10);
        byte[] dryExe = exe.ToArray(), dryData = disc.EntryBytes(dryEntry);
        var installed = NativeSwimming.Install(dryExe, dry, disc.EntryBytes(dryEntry - 1), dryData, "Dry Canyon", late: true);
        if (spyro2 != null)
        {
            WaterlineSounds(spyro2, dryExe, dry, dryData, installed);
            var donor = Spyro2SpyroModel.Read(new Spyro2Disc(spyro2), Spyro2SpyroModel.SwimmingLevel);
            byte[] full = NativeSwimAnimations.Stream(source, donor);
            byte[] fullPoseData = NativeSwimAnimations.Merge(source, dryData, installed.CopyBuffer, full)
                ?? throw new InvalidDataException("The source level must hold all the original swim poses.");
            Check(new UniversalLevelData(fullPoseData).Subfiles()[2].Length - new UniversalLevelData(dryData).Subfiles()[2].Length ==
                  NativeSwimAnimations.RoomNeeded, "Random Game reserves the measured model growth for the full swim animation plan");
        }
        Check(NativeSwimming.PlaysLate(dryExe, dry, installed.Overlay) && !NativeSwimming.PlaysLate(exe, dry, disc.EntryBytes(dryEntry - 1)),
            "the controller's late part plays in a level that swims, in no level of the game");
        byte[] plainExe = exe.ToArray();
        var plain = NativeSwimming.Install(plainExe, dry, disc.EntryBytes(dryEntry - 1), dryData, "Dry Canyon");
        Check(!NativeSwimming.PlaysLate(plainExe, dry, plain.Overlay), "without its late part nothing would play them: none are added");
        Check(!NativeSwimAnimations.Carries(dryData), "the game's Dry Canyon has no swims");
        var merged = NativeSwimAnimations.Merge(source, dryData, installed.CopyBuffer, stream);
        Check(merged != null && NativeSwimAnimations.Carries(merged) && merged.Length - dryData.Length <= stream.Length + 2048 && merged.Length % 2048 == 0,
            "a level that swims takes the five swims into its player stream (whole sectors)");
        Check(ReferenceEquals(NativeSwimAnimations.Merge(source, merged!, installed.CopyBuffer, stream), merged), "a level that has them already is left as it is");
        using (GameRam.Use(GameMemoryMode.Emulator8MB))
        {
            var eight = NativeSwimAnimations.Merge(source, dryData, installed.CopyBuffer, stream);
            Check(eight != null && GameRam.FitsPlayStation(new UniversalLevelData(eight), installed.CopyBuffer),
                "in the 8 MB mode a level that fits a PlayStation still fits one with them (they never cost it its place)");
        }
        if (spyro2 != null) ReducedSwims(usa, spyro2, source, disc, dryExe, dry, dryEntry, dryData, installed);
        // The export step with a Spyro 2 disc chosen leaves a game without swimming levels alone (it never reads the disc there).
        var replacements = new Dictionary<int, byte[]>();
        string? top = AppContext.BaseDirectory;
        while (top != null && !File.Exists(Path.Combine(top, "spyro-level-catalog.json"))) top = Path.GetDirectoryName(top);
        var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(top ?? throw new InvalidOperationException("The level catalogue (spyro-level-catalog.json) was not found."));
        using (NativeSwimAnimations.Use(usa))
        {
            Check(NativeSwimAnimations.Enabled, "with a Spyro 2 disc chosen the swims are made");
            NativeSwimAnimations.ApplyForExportAsync(usa, replacements, disc.EntryBytes, exe.ToArray(), catalog.Levels).GetAwaiter().GetResult();
            Check(replacements.Count == 0 && NativeSwimAnimations.CurrentInstalls.Count == 0 && NativeSwimAnimations.CurrentLevelsWithout.Count == 0,
                "the game's own levels (none swims) are byte for byte as they were");
        }
    }

    static void ReducedSwims(string usa, string spyro2, NativePlayerAnimationSource source, UniversalDiscImage disc, byte[] exe,
        int level, int entry, byte[] data, NativeSwimmingInstall swimming)
    {
        var model = Spyro2SpyroModel.Read(new Spyro2Disc(spyro2), Spyro2SpyroModel.SwimmingLevel);
        var half = NativeSwimAnimations.Stream(source, model, NativeSwimAnimations.Plan.Half);
        var withHalf = NativeSwimAnimations.Merge(source, data, swimming.CopyBuffer, half)
            ?? throw new InvalidOperationException("The normal budget could not fit half of Dry Canyon's swim poses.");
        uint halfEnd = UniversalMobyComposer.RuntimeEnd(new UniversalLevelData(withHalf), swimming.CopyBuffer);
        uint tightCopy = swimming.CopyBuffer + (GameRam.LowLimit - halfEnd) + 4;
        var constrainedExe = exe.ToArray();
        UniversalExeBindings.Patch(constrainedExe, UniversalExeBindings.Read(exe, level)[UniversalExeBindings.CopyBufferGlobal], tightCopy);
        var replacements = new Dictionary<int, byte[]> { [entry - 1] = swimming.Overlay };
        using var scope = NativeSwimAnimations.Use(spyro2);
        NativeSwimAnimations.ApplyForExportAsync(usa, replacements, disc.EntryBytes, constrainedExe,
            [new LevelDefinition { LevelId = level, SourceWadEntry = entry, DisplayName = "Dry Canyon" }]).GetAwaiter().GetResult();
        Check(NativeSwimAnimations.CurrentInstalls.Single().Plan == NativeSwimAnimations.Plan.LowMemory &&
            NativeSwimAnimations.Carries(replacements[entry]) && GameRam.FitsPlayStation(new UniversalLevelData(replacements[entry]), tightCopy),
            "a level that cannot take the larger swim streams still gets all five animations within the PlayStation budget");
        int state = (int)(NativeSwimming.InstalledController(constrainedExe, level, replacements[entry - 1])!.Value.Mode - UniversalOverlay.Base);
        int timing = state + NativeSwimming.FramePacketsAt(0) + 2 * NativeSwimming.PrimAreaBytes + NativeSwimAnimations.TimingPlanBytes;
        Check(replacements[entry - 1][state + NativeSwimming.AnimationPlanOffset] == 1 &&
            replacements[entry - 1].AsSpan(timing, NativeSwimAnimations.TimingPlanBytes)
                .SequenceEqual(NativeSwimAnimations.PlaybackTicks(NativeSwimAnimations.Plan.LowMemory)),
            "the level plays the selected poses with its own reduced timing table");
    }

    static void WaterlineSounds(string spyro2, byte[] exe, int level, byte[] data, NativeSwimmingInstall swimming)
    {
        var summer = Spyro2Levels.Find("Summer Forest");
        byte[] entry = Spyro2Levels.ReadEntry(new Spyro2Disc(spyro2), summer);
        var subs = Spyro2LevelData.Subfile(entry, summer.Name);
        var table = Spyro2SoundTable.Read(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(),
            entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray(), summer.Name);
        byte[] waterlineSample = NativeSwimSounds.OneShot(table.Sample(17));
        ushort waterlinePitch = BinaryPrimitives.ReadUInt16LittleEndian(table.Descriptor(17).AsSpan(0xC));
        ushort waterlineLevel = BinaryPrimitives.ReadUInt16LittleEndian(table.Descriptor(17).AsSpan(6));
        var bank = NativeSwimSounds.Source(spyro2);
        var full = NativeSwimSounds.Install(bank, exe, level, swimming.Overlay, data)
            ?? throw new InvalidOperationException("Dry Canyon did not take the full swim sound set");
        var copyBinding = UniversalExeBindings.Read(exe, level)[UniversalExeBindings.CopyBufferGlobal];
        uint baseEnd = UniversalMobyComposer.RuntimeEnd(new UniversalLevelData(data), swimming.CopyBuffer);
        (byte[] Overlay, byte[] Data, int OriginalCues, bool SharedDiveCue)? WithRoom(int descriptors)
        {
            var constrained = exe.ToArray();
            uint copy = swimming.CopyBuffer + (GameRam.LowLimit - baseEnd) - (uint)(20 * descriptors);
            UniversalExeBindings.Patch(constrained, copyBinding, copy);
            var result = NativeSwimSounds.Install(bank, constrained, level, swimming.Overlay, data);
            if (result is { } fitted)
                Check(GameRam.FitsPlayStation(new UniversalLevelData(fitted.Data), copy), "reduced sound sets fit the level");
            return result;
        }

        Check(WithRoom(0) == null, "with no descriptor room the controller retains its built-in sounds");
        Check(WithRoom(1)?.OriginalCues == 1, "a single new descriptor retains the donor waterline splash");
        Check(WithRoom(2)?.OriginalCues == 2, "two new descriptors retain two original sounds");
        var three = WithRoom(3) ?? throw new InvalidOperationException("The three-cue export lost its swim sounds");
        var four = WithRoom(4) ?? throw new InvalidOperationException("The four-cue export lost its swim sounds");
        int state = (int)(NativeSwimming.InstalledController(exe, level, full.Overlay)!.Value.Mode - UniversalOverlay.Base);
        var before = new NativeLevelSoundLayout(data).Sound;
        foreach (var (overlay, updated, count, sharedDiveCue) in new[] { full, three, four })
        {
            var sound = new NativeLevelSoundLayout(updated).Sound;
            int splash = BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(state + NativeSwimming.SplashDescriptorOffset)) - 1;
            int dive = BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(state + NativeSwimming.DiveDescriptorOffset)) - 1;
            ushort mix = BinaryPrimitives.ReadUInt16LittleEndian(overlay.AsSpan(state + NativeSwimming.SplashDescriptorOffset + 2));
            var descriptor = sound.Descriptors[splash];
            Check(descriptor.Sample.CopyBytes().SequenceEqual(waterlineSample) && descriptor.Pitch == waterlinePitch && mix == waterlineLevel,
                "the installed splash uses the donor player's cue and mix");
            Check(BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(state + NativeSwimming.WaterReentryDescriptorOffset)) == 0 &&
                BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(state + NativeSwimming.SplashPitchOffset)) == 0,
                "entry, return and resurfacing share the fixed-pitch waterline cue");
            Check(sound.Map.SequenceEqual(before.Map) && sound.Descriptors.Count == before.Descriptors.Count + count,
                "the swim cues keep the host's sound map and use only the needed slots");
            Check((splash == dive) == sharedDiveCue, "a constrained level reuses the contact cue for the dive");
        }
        Check(full.OriginalCues == 5 && !full.SharedDiveCue && four.OriginalCues == 4 && four.SharedDiveCue &&
            three.OriginalCues == 3 && three.SharedDiveCue, "the export retains as many original cues as can fit");
        var threeDescriptors = new NativeLevelSoundLayout(three.Data).Sound.Descriptors;
        int DescriptorAt(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(three.Overlay.AsSpan(state + offset)) - 1;
        int waterline = DescriptorAt(NativeSwimming.SplashDescriptorOffset);
        Check(waterline == DescriptorAt(NativeSwimming.WaterJumpDescriptorOffset), "water jump shares the donor splash when the takeoff sample does not fit");
        Check(threeDescriptors[DescriptorAt(NativeSwimming.PaddleDescriptorOffset)].Sample.CopyBytes()
            .SequenceEqual(NativeSwimSounds.OneShot(table.Sample(19))), "the three-cue level keeps the donor's surface paddle");
        Check(threeDescriptors[DescriptorAt(NativeSwimming.DashDescriptorOffset)].Sample.CopyBytes()
            .SequenceEqual(table.Sample(16)), "the three-cue level keeps the original dash and plunge loop");

        int bankCeiling = NativeSoundBankCodec.SpuUploadByteLength & ~0x7FF;
        byte[] WithSoundFiller(int bytes)
        {
            byte[] filler = new byte[bytes];
            filler[^15] = 1;
            byte[] descriptor = new byte[0x11C];
            BinaryPrimitives.WriteInt32LittleEndian(descriptor, descriptor.Length);
            BinaryPrimitives.WriteInt32LittleEndian(descriptor.AsSpan(0x104), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0x112), 0x400);
            var fillerBank = NativeSoundBankCodec.Decode(descriptor, filler);
            return new NativeGlobalSoundMergeLayout(data, fillerBank, [], [0]).CopyFinalBytes();
        }

        var sparePlaybackRoom = WithSoundFiller(UniversalSoundBankStorage.MaximumStorageBytes
            - before.BankByteLength - 14 * 0x800 - 1600);
        var originalPacked = new NativeLevelSoundLayout(sparePlaybackRoom).Sound;
        var fittedAll = NativeSwimSounds.Install(bank, exe, level, swimming.Overlay, sparePlaybackRoom);
        Check(fittedAll is { OriginalCues: 5, SharedDiveCue: false },
            $"every swimming cue fits when the export reuses unoccupied sound storage (found {fittedAll?.OriginalCues ?? 0})");
        var fullPacked = new NativeLevelSoundLayout(fittedAll!.Value.Data).Sound;
        Check(fullPacked.BankByteLength == NativeSoundBankCodec.SpuUploadByteLength &&
            fullPacked.Map.SequenceEqual(originalPacked.Map) && originalPacked.Descriptors.Select((old, i) =>
                NativeGlobalSoundMergeLayout.Equivalent(old, fullPacked.Descriptors[i])).All(matches => matches),
            "filling the final DMA sector preserves every original sample and selector");

        // At the tighter limit, reclaim the original guards and the sector gap
        // before choosing the splash, paddle and dash for surface and underwater play.
        const int roomInSpu = 8 * 0x800;
        var crowded = WithSoundFiller(bankCeiling - before.BankByteLength - roomInSpu);
        var crowdedSound = new NativeLevelSoundLayout(crowded).Sound;
        var spuFit = NativeSwimSounds.Install(bank, exe, level, swimming.Overlay, crowded)
            ?? throw new InvalidOperationException("The SPU-limited export lost every donor cue.");
        var spuSound = new NativeLevelSoundLayout(spuFit.Data).Sound;
        int SoundAt(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(spuFit.Overlay.AsSpan(state + offset)) - 1;
        Check(spuFit.OriginalCues == 3 && spuFit.SharedDiveCue && spuSound.Map.SequenceEqual(before.Map) &&
            SoundAt(NativeSwimming.WaterJumpDescriptorOffset) == SoundAt(NativeSwimming.SplashDescriptorOffset) &&
            spuSound.Descriptors[SoundAt(NativeSwimming.PaddleDescriptorOffset)].Sample.CopyBytes()
                .SequenceEqual(NativeSwimSounds.OneShot(table.Sample(19))) &&
            spuSound.Descriptors[SoundAt(NativeSwimming.DashDescriptorOffset)].Sample.CopyBytes().SequenceEqual(table.Sample(16)),
            "the smaller SPU bank keeps the original surface paddle and underwater loop");
        Check(crowdedSound.Descriptors.Select((d, i) => NativeGlobalSoundMergeLayout.Equivalent(d, spuSound.Descriptors[i]))
            .All(matches => matches), "sound storage reclamation preserves the level's existing controls and samples");
    }
}
