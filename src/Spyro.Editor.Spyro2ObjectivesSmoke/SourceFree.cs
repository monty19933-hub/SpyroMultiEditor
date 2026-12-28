using System.Buffers.Binary;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks that need no disc (the regression gate's): the kinds, the percentage rule, and the executable's code run
/// on a test CPU against the game's addresses.</summary>
static class SourceFree
{
    static int _checks;
    static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("FAILED: " + what);
    }

    /// <summary>A talisman placed as a collectible (Spyro2Rewards, an all-new game): touched, the pass writes the game's own
    /// award (the level's byte, the count, "got this visit", "the task is done") with sparkles and the reward's jingle; one
    /// of a level whose talisman is had is hidden; far, it turns.</summary>
    static void TalismanPass()
    {
        List<Spyro2ObjectivePlaced> placed = [.. Placed, new(1, 0, Spyro2ObjectiveKind.Talisman)];
        Check(Spyro2ObjectiveExe.Refusal(Exe(), placed) is null, "a placed talisman is let in beside dragons and eggs (it uses no bit)");
        Check(Spyro2ObjectiveExe.Refusal(Exe(), [.. placed, new(1, 0, Spyro2ObjectiveKind.Talisman)]) is not null, "two placed talismans in one level are refused");
        var labels = Spyro2ObjectiveExe.Program(placed, Spyro2ObjectiveExe.TestBase).Labels;
        Cpu Fresh(byte had)
        {
            var cpu = Load(Spyro2ObjectiveExe.Patch(Exe(), placed), placed);
            const uint objects = 0x80180000, sparkle = 0x80071000, sounds = 0x801A0000;
            cpu.SetWord(Spyro2ObjectiveExe.Objects, objects); cpu.SetWord(objects - 4, 2); cpu.SetWord(Spyro2ObjectiveExe.Level, 1);
            cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, sparkle); cpu.SetWord(Spyro2ObjectiveExe.CommonSounds, sounds); cpu.SetByte(sounds + Spyro2ObjectiveExe.RewardSound, 77);
            cpu.SetWord(Spyro2ObjectiveExe.TalismanCount, 5); cpu.SetByte(Spyro2ObjectiveExe.Talismans + 1, had);
            for (int i = 0; i < 2; i++)
            {
                uint a = objects + 0x58u * (uint)i;
                cpu.SetWord(a + 0x0C, 20000 + 40000u * (uint)i); cpu.SetWord(a + 0x10, 20000); cpu.SetWord(a + 0x14, 1000);
                cpu.SetByte(a + 0x36, (byte)Spyro2Objectives.TalismanClass); cpu.SetByte(a + 0x37, 0); cpu.SetByte(a + 0x46, 10);
            }
            cpu.SetWord(Spyro2ObjectiveExe.Spyro, 30000); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 4, 20000); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000);
            return cpu;
        }
        const uint objs = 0x80180000;
        var c = Fresh(0);
        c.Regs[4] = 2; c.Call(labels["Pass"]);
        Check(c.Byte(Spyro2ObjectiveExe.Talismans + 1) == 0 && c.Word(Spyro2ObjectiveExe.TalismanCount) == 5 && c.Byte(objs + 0x48) == 0 && c.Byte(objs + 0x46) == 10 + Spyro2ObjectiveExe.TalismanTurn,
            "a placed talisman Spyro hasn't reached turns and gives nothing");
        c.SetWord(Spyro2ObjectiveExe.Spyro, 20000 + 300); c.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000 + 500);
        c.Regs[4] = 2; c.Call(labels["Pass"]);
        Check(c.Byte(Spyro2ObjectiveExe.Talismans + 1) == 1 && c.Word(Spyro2ObjectiveExe.TalismanCount) == 6 && c.Byte(Spyro2ObjectiveExe.TalismanThisVisit) == 1 && c.Byte(Spyro2ObjectiveExe.TalismanTaskDone) == 1,
            "touched, the game's own award is written: the level's byte, the count (5 to 6), got this visit, the task done");
        Check(c.Byte(objs + 0x48) == 0xFD && c.Byte(objs + 0x58 + 0x48) == 0xFD, "it is gone, and the level's other placed talisman hides (the level's talisman is had)");
        Check(c.Calls.Any(x => x.At == 0x80071000 && x.A0 == Spyro2ObjectiveExe.SparkleKind && x.A3 == Spyro2ObjectiveExe.TalismanSparkleColour), "it bursts into sparkles");
        Check(c.Calls.Any(x => x.At == Spyro2ObjectiveExe.PlaySound && x.A0 == 77 && x.A1 == 0 && x.A2 == Spyro2ObjectiveExe.RewardSoundVolume), "with the reward's jingle (the common sounds' byte 32)");
        // Far, it twinkles: a few of the reward's sparkles each time its turn comes round (not counted, nothing given).
        var twinkle = Fresh(0);
        twinkle.SetByte(objs + 0x46, (byte)(32 - Spyro2ObjectiveExe.TalismanTurn)); twinkle.Regs[4] = 2; twinkle.Call(labels["Pass"]);
        Check(twinkle.Calls.Count(x => x.At == 0x80071000 && x.A0 == Spyro2ObjectiveExe.SparkleKind && x.A1 == Spyro2ObjectiveExe.TwinkleCount && x.A3 == Spyro2ObjectiveExe.TalismanSparkleColour) == 1
            && twinkle.Word(Spyro2ObjectiveExe.TalismanCount) == 5 && twinkle.Byte(objs + 0x48) == 0, "far away it twinkles every 16 frames and gives nothing");
        twinkle.SetWord(Spyro2ObjectiveExe.Spyro, 20000 + 300); twinkle.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000 + 500);
        twinkle.SetByte(objs + 0x46, (byte)(32 - Spyro2ObjectiveExe.TalismanTurn)); twinkle.Regs[4] = 2; twinkle.Call(labels["Pass"]);
        Check(twinkle.Byte(Spyro2ObjectiveExe.Talismans + 1) == 1 && twinkle.Word(Spyro2ObjectiveExe.TalismanCount) == 6, "touched on a twinkling frame, it still counts (the level's byte, kept through the sparkles' call)");
        var had = Fresh(1);
        had.SetWord(Spyro2ObjectiveExe.Spyro, 20000); had.Regs[4] = 2; had.Call(labels["Pass"]);
        Check(had.Byte(objs + 0x48) == 0xFD && had.Word(Spyro2ObjectiveExe.TalismanCount) == 5 && had.Calls.Count == 0, "a level whose talisman is had hides its placed one at once and counts nothing twice");
        byte[] overlay = new byte[0x10000];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x100), 0x03E00008);
        var read = Spyro2ObjectiveExe.Read(Spyro2ObjectiveExe.AddToOverlay(overlay, Spyro2Overlay.Base + 0x100, placed, 3), Spyro2Overlay.Base + 0x100);
        Check(read.Count == placed.Count && read.Count(p => p.Kind == Spyro2ObjectiveKind.Talisman) == 1 && read.Last() == new Spyro2ObjectivePlaced(1, 0, Spyro2ObjectiveKind.Talisman),
            "the overlay's table keeps the placed talisman's kind");
    }

    public static int Run()
    {
        Kinds();
        Ledger();
        Patching();
        Counting();
        Percent();
        Banner();
        Crowded();
        Rows();
        foreach (var hatchling in Enum.GetValues<CrossoverHatchling>()) Pass(hatchling);
        RescueCamera();
        RescueOpening();
        RescueCounter();
        GameplayRescueVoice();
        RescuePortrait();
        RescueMovingActor();
        ShortRescueCamera();
        HatchCameraScene();
        DemoHatchCamera();
        HatchVoiceMix();
        HatchHumLoop();
        RescueMesh();
        TalismanPass();
        Overlay();
        Pictures();
        Edits();
        CreateBinMeasure();
        return _checks + Talk.Run() + TaskTest.Run();
    }

    static void DemoHatchCamera()
    {
        const uint storage = 0x80180000, demo = 0x80067024, work = 0x80067174;
        var (words, labels) = Spyro2ObjectiveExe.Program(Placed, Spyro2ObjectiveExe.TestBase, gameplayVoice: true,
            hatchAudio: true, demoHatchAddress: storage);
        var (_, stockLabels) = Spyro2ObjectiveExe.Program(Placed, Spyro2ObjectiveExe.TestBase, gameplayVoice: true, hatchAudio: true);
        Check(stockLabels["Percent"] == labels["Percent"] && stockLabels["Table"] == labels["Table"],
            "the hatch camera leaves the Guidebook's shared entry points in place");
        var cpu = new Cpu();
        cpu.Put(Spyro2ObjectiveExe.TestBase, words);
        byte[] view = Spyro2DemoHatchCamera.Build(storage, 240);
        cpu.Put(storage, view);
        uint handler = cpu.Word(storage + 4);
        Check(cpu.Word(storage) == Spyro2DemoHatchCamera.Signature &&
            handler >= (storage | 0x20000000) + 20 && handler < (storage | 0x20000000) + view.Length,
            "the bundled camera entry uses the uncached address of code in the level's own data");
        cpu.Stubs[handler] = null;
        cpu.SetWord(work, storage - Spyro2Memory.WorkAfterFixups);
        cpu.Regs[4] = 0x80110000;
        cpu.Regs[5] = 0;
        cpu.Call(labels["CallDemoHatch"]);
        Check(cpu.Calls.Count == 1 && cpu.Calls[0].At == handler && cpu.Calls[0].A0 == 0x80110000,
            "normal play dispatches to the loaded hatch camera with the egg as its argument");
        cpu.SetWord(demo, 1);
        cpu.Call(labels["CallDemoHatch"]);
        Check(cpu.Calls.Count == 1, "an active attract demo owns the work area even if a camera header is still present");
        cpu.SetWord(demo, 0);
        cpu.SetWord(storage, 554);
        cpu.Call(labels["CallDemoHatch"]);
        Check(cpu.Calls.Count == 1, "the copied demo frame count is never used as a camera header");
        cpu.SetWord(storage, Spyro2DemoHatchCamera.Signature);
        cpu.SetWord(work, storage - Spyro2Memory.WorkAfterFixups + 4);
        cpu.Call(labels["CallDemoHatch"]);
        Check(cpu.Calls.Count == 1, "the previous level's memory is never used as the new level's camera");
    }

    static void HatchHumLoop()
    {
        const int blockBytes = 16, blockSamples = 28, limit = 124 * blockBytes;
        short[] wave = Enumerable.Range(0, 300 * blockSamples)
            .Select(i => (short)Math.Round(18000 * Math.Sin(2 * Math.PI * i / 32))).ToArray();
        byte[] original = Spyro.Editor.Core.Crash.CrashMusic.EncodeOneShot(wave);
        Check(Spyro2HatchAudio.FitHum(original, limit) == null, "a one-shot stays a one-shot even when the sound bank is full");
        for (int i = 1; i < original.Length; i += blockBytes) original[i] = 2;
        original[4 * blockBytes + 1] = 6;
        original[^(blockBytes - 1)] = 3;
        byte[] unchanged = (byte[])original.Clone();
        Check(ReferenceEquals(Spyro2HatchAudio.FitHum(original, original.Length), original),
            "the full native recording is kept when there is room");
        Check(Spyro2HatchAudio.FitHum(original, 95 * blockBytes) == null, "the hum is left out if even a musically useful loop is too large");
        byte[]? compact = Spyro2HatchAudio.FitHum(original, limit);
        Check(compact is { Length: > 0 and <= limit } && compact.Length % blockBytes == 0,
            "the shorter ADPCM recording fits and ends on a block boundary");
        var (pcm, start, looped) = Spyro.Editor.Core.Crash.CrashMusic.DecodeAdpcm(compact!);
        var (source, _, _) = Spyro.Editor.Core.Crash.CrashMusic.DecodeAdpcm(original);
        int starts = Enumerable.Range(0, compact!.Length / blockBytes).Count(i => (compact[i * blockBytes + 1] & 4) != 0);
        Check(looped && starts == 1 && start > 0 && start <= pcm.Length / 2 && pcm.AsSpan().SequenceEqual(source.AsSpan(0, pcm.Length)),
            "the shorter hum plays the original samples up to a single, in-range repeat marker");
        Check(original.AsSpan().SequenceEqual(unchanged), "fitting one sound bank never modifies the sound cached for another");
    }

    static void HatchVoiceMix()
    {
        const uint objects = 0x80180000, model = 0x801A0000, descriptors = 0x801B0000;
        const byte effect = 62;
        const uint pitch = 743;
        const int eggClass = Spyro2Objectives.EggClass;
        const uint egg = objects, secondEgg = objects + 0x58, otherMoby = objects + 2 * 0x58;
        var (words, labels) = Spyro2ObjectiveExe.Program(Placed, Spyro2ObjectiveExe.TestBase, hatchAudio: true);
        var baseLabels = Spyro2ObjectiveExe.Program(Placed, Spyro2ObjectiveExe.TestBase).Labels;
        Check(labels["Percent"] == baseLabels["Percent"] && labels["Table"] == baseLabels["Table"],
            "the local hatch mixer keeps the shared Guidebook entry points");
        var cpu = new Cpu();
        cpu.Put(Spyro2ObjectiveExe.TestBase, words);
        cpu.SetWord(Spyro2ObjectiveExe.Objects, objects);
        cpu.SetWord(objects - 4, 3);
        cpu.SetWord(Spyro2ObjectiveExe.ModelTable + 4u * eggClass, model);
        cpu.SetByte(model + 4 + ObjectiveCollectibles.EggHumSlot, effect);
        cpu.SetWord(Spyro2HatchAudio.SoundDescriptors, descriptors);
        cpu.SetWord(descriptors + 20u * effect + 0x0C, pitch | pitch << 16);
        cpu.SetByte(egg + 0x36, eggClass);
        cpu.SetByte(secondEgg + 0x36, eggClass);

        uint Voice(int index) => Spyro2HatchAudio.Voices + (uint)(index * Spyro2HatchAudio.VoiceBytes);
        void SetVoice(int index, uint source, byte sound, byte state = 2)
        {
            uint at = Voice(index);
            cpu.SetWord(at, (uint)(state | sound << 8 | 4 << 16 | 1 << 24));
            cpu.SetWord(at + Spyro2HatchAudio.VoiceSource, source);
            cpu.SetWord(at + Spyro2HatchAudio.VoiceGain, 4096);
            cpu.SetWord(at + Spyro2HatchAudio.VoicePitch, pitch);
        }
        (uint Gain, uint Pitch, byte Flags) ReadVoice(int index) =>
            (cpu.Word(Voice(index) + Spyro2HatchAudio.VoiceGain), cpu.Word(Voice(index) + Spyro2HatchAudio.VoicePitch),
                cpu.Byte(Voice(index) + Spyro2HatchAudio.VoiceFlags));
        void Apply(bool mute, uint count = 3)
        {
            cpu.Regs[4] = mute ? 1u : 0u;
            cpu.Regs[5] = count;
            cpu.Call(labels["MixEggHums"]);
        }

        SetVoice(0, egg, effect, state: 1);
        SetVoice(1, secondEgg, effect);
        SetVoice(2, egg, effect + 1);
        SetVoice(3, otherMoby, effect);
        SetVoice(4, objects + 3 * 0x58, effect);
        SetVoice(5, egg, effect, state: 3);
        cpu.SetByte(secondEgg + 0x48, EggHatchAppearance.State + 6);
        foreach (var (age, gain) in new[] { (0, 1u), (63, 4033u), (64, 3009u), (80, 4033u), (81, 3009u), (89, 3521u) })
        {
            cpu.SetByte(egg + 0x48, (byte)(EggHatchAppearance.State + age));
            Apply(mute: false);
            Check(ReadVoice(0) == (gain, pitch, 0x14) && ReadVoice(1) == (385u, pitch, 0x14),
                $"the shell's own clock sets its gain at age {age}, independently for each egg");
        }

        cpu.SetWord(Spyro2ObjectiveExe.GameState, Spyro2ObjectiveExe.DialogueState);
        cpu.Regs[4] = 3;
        cpu.Call(labels["Pass"]);
        Check(ReadVoice(0) == (0u, 0u, 0x1C) && ReadVoice(1) == (0u, 0u, 0x1C) &&
            cpu.Byte(egg + 0x48) == EggHatchAppearance.State + 89,
            "a native conversation silences both voices, freezes their pitch and leaves the hatch age alone");
        Check(Enumerable.Range(2, 4).All(i => ReadVoice(i) == (4096u, pitch, 4)),
            "a different cue, another Moby, an old list and a releasing voice retain their mixer settings");

        Apply(mute: false, count: 4);
        Check(ReadVoice(0) == (0u, 0u, 0x1C), "a stale object count leaves the mixer untouched");
        Apply(mute: false);
        Check(ReadVoice(0) == (3521u, pitch, 0x1C) && ReadVoice(1) == (385u, pitch, 0x1C) && cpu.Calls.Count == 0,
            "both voices resume at their own gains without starting a new sound");

        cpu.SetByte(egg + 0x3C, 1);
        cpu.SetByte(secondEgg + 0x48, EggHatchAppearance.State + EggHatchAppearance.AppearAt);
        Apply(mute: true);
        Check(ReadVoice(0) == (3521u, pitch, 0x1C) && ReadVoice(1) == (385u, pitch, 0x1C),
            "a revealed or arriving hatchling's cue belongs to the native playback routine");
    }

    static void RescueCounter()
    {
        const uint program = Spyro2ObjectiveExe.TestBase, graphics = 0x80190000, actor = 0x80180000;
        const uint cursor = Spyro2FlyIn.PrimitivePointer, end = Spyro2FlyIn.PrimitiveEnd, addPrimitive = 0x8001B390;
        byte[] art = [0, 0, 8, 0, 0, 8, 118, 23];
        var placed = Enumerable.Range(0, 100).Select(i => new Spyro2ObjectivePlaced(1 + i / 50, i % 50, Spyro2ObjectiveKind.Dragon))
            .Append(new(1, 52, Spyro2ObjectiveKind.YotdEgg)).ToArray();
        var (words, labels) = Spyro2ObjectiveExe.Program(placed, program, rescueCamera: true,
            rescueCaption: "RESCUED TEST", voiced: true, counterArt: art);
        var cpu = new Cpu();
        cpu.Put(program, words);
        foreach (var p in placed)
        {
            uint saved = Spyro2ObjectiveExe.Bits + (uint)(32 * p.Level + 4 * (p.Bit / 32));
            cpu.SetWord(saved, cpu.Word(saved) | 1u << p.Bit % 32);
        }
        cpu.Stubs[addPrimitive] = null;
        cpu.Handlers[Spyro2FlyIn.DrawText] = m =>
        {
            uint packet = m.Word(cursor);
            m.SetWord(packet + 16, 12);
            m.SetWord(packet + 32, 12);
            m.SetWord(cursor, packet + 40);
            return 0;
        };
        uint voice = labels["RescueVoiceData"];
        cpu.SetWord(voice, actor);
        cpu.SetWord(cursor, graphics);
        string Draw(int tick, uint limit)
        {
            cpu.SetWord(end, limit);
            cpu.SetWord(voice + DragonRescueVoiceRuntime.Exit, (uint)tick);
            cpu.Calls.Clear(); cpu.CallTexts.Clear();
            cpu.Call(labels["RescueCounterDraw"]);
            return string.Concat(cpu.Calls.Select((call, i) => call.At == Spyro2FlyIn.DrawText ? cpu.CallTexts[i] : ""));
        }
        Check(Draw(23, graphics + 0x1000) == "" && cpu.Calls.Count == 0, "the rescue count waits for the first exit cue");
        Check(Draw(24, graphics + 0x1000) == "99" && cpu.Word(cursor) == graphics &&
            cpu.Calls.First().A0 == labels["RescueCounterPackets0"], "the first frame shows the previous whole-game dragon count in its private packet buffer");
        Check(Draw(25, graphics + 0x1000) == "" && cpu.Calls.Count == 0, "the second update of the same frame does not overwrite its counter");
        string after = Draw(48, graphics + 0x2000);
        Check(after == "100" && cpu.Word(cursor) == graphics &&
            cpu.Calls.First().A0 == labels["RescueCounterPackets1"],
            $"the rollover adds a third digit and uses the other frame's packets ({after}, 0x{cpu.Word(cursor):X8})");
        Check(Draw(146, graphics + 0x1000) == "" && cpu.Calls.Count == 0, "the counter retires with the departure flash");
    }

    static void RescueMesh()
    {
        (int X, int Y, int Z)[] rest =
        [
            (0, 0, 0), (120, 0, 0), (0, 120, 0), (120, 120, 0),
            (1, 1, 2), (121, 1, 2), (1, 121, 2),
        ];
        var moved = rest.Select((v, i) => (v.X, v.Y, v.Z + (i < 4 ? 0 : 120))).ToArray();
        Spyro1Face Face(int palette, params int[] vertices) =>
            new(vertices.Select(i => new Spyro1Corner(i, 128, 128, 128, (byte)(i * 8), (byte)(i * 9))).ToArray(),
                false, true, 15, palette);
        var model = new Spyro1Model([new([rest, moved], [-1, -1], 64, [Face(15, 0, 1, 2, 3), Face(16, 4, 5, 6)])], [], null, false);
        double[] weights = [1, 1, 1, 1, 5, 5, 5];
        var reduced = DragonRescueMesh.Reduce(model, 2, weights)?.Animations[0];
        Check(reduced is { VertexCount: 6 } && reduced.Faces.Count == 2, "reduce the quad and retain the independent moving surface");
        Check(reduced!.Faces.Select(f => f.Clut).SequenceEqual([15, 16])
            && reduced.Faces[1].Corners.Select(c => reduced.Frames[1][c.Vertex]).SequenceEqual(moved.Skip(4))
            && reduced.Faces[1].Corners.Select(c => c.U).SequenceEqual(new byte[] { 32, 40, 48 }),
            "the retained mesh keeps the separate surface's motion and texture coordinates");
        Check(DragonRescueMesh.Reduce(model, 1, weights) is null, "a budget below the minimum keeps the general fallback available");

        var texture = new Spyro2FaceTexture(24, 0, 42, [(0, 0), (16, 0), (0, 16)]);
        var face = new Spyro2ModelFace([0, 2, 1], [(180, 95, 61), (181, 95, 61), (182, 95, 61)], false, texture);
        var spec = new Spyro2ModelSpec([new([rest, moved], [4, 8], [-1, 1])], [face], new byte[16], null)
        { FarColours = [(80, 80, 80), (80, 80, 80), (80, 80, 80)] };
        uint[] steps = new uint[128];
        byte[] both = Spyro2ModelWriter.Write(spec, steps);
        byte[] shared = Spyro2ModelWriter.Write(spec with { ShareNearFaces = true }, steps);
        static int Read(byte[] bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
        int header = Read(shared, 0x3C);
        Check(Read(shared, header + 0x18) > 0, "the shared far face list uses a nonzero offset so the game loads it");
        Check(shared.Length < both.Length && shared.AsSpan(header + 0x10, 8).SequenceEqual(shared.AsSpan(header + 0x18, 8))
            && Spyro2ModelWriter.FarFaceUse(shared).Single() == (2, 3), "compact textured models share their faces and palettes within the far vertex limit");
        var previous = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonModels.FromBlock(both, [], steps).Animated(0).Single();
        var packed = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonModels.FromBlock(shared, [], steps).Animated(0).Single();
        Check(packed.Frames.Zip(previous.Frames).All(pair => pair.First.SequenceEqual(pair.Second))
            && packed.FrameSounds.SequenceEqual(previous.FrameSounds)
            && packed.Faces[0].Vertices.SequenceEqual(previous.Faces[0].Vertices)
            && packed.Faces[0].Colours.SequenceEqual(previous.Faces[0].Colours)
            && packed.Faces[0].Texture!.Uv.SequenceEqual(previous.Faces[0].Texture!.Uv),
            "sharing the distant model keeps the near poses, sound slots, faces, and texture coordinates");

        byte[] compact = Spyro2ModelWriter.Write(spec with { ShareNearFaces = true, CompactVertices = true }, steps);
        var reordered = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonModels.FromBlock(compact, [], steps).Animated(0).Single();
        Check(compact.Length < shared.Length && reordered.Frames.Count == packed.Frames.Count
            && reordered.Frames.All(f => f.Length == 3) && reordered.FrameSounds.SequenceEqual(packed.FrameSounds)
            && reordered.Faces[0].Colours.SequenceEqual(packed.Faces[0].Colours)
            && reordered.Faces[0].Texture!.Uv.SequenceEqual(packed.Faces[0].Texture!.Uv)
            && reordered.Frames.Zip(packed.Frames).All(pair =>
                reordered.Faces[0].Vertices.Select(i => pair.First[i]).SequenceEqual(packed.Faces[0].Vertices.Select(i => pair.Second[i]))),
            "render-only packing removes unreachable vertices while preserving the visible triangle and its animation");
    }

    static void HatchCameraScene()
    {
        const uint actor = 0x80100000, position = Spyro2FlyIn.Camera + 0x2C;
        const uint pose = Spyro2RescueCamera.FixedPose, flag = Spyro2RescueCamera.FixedFlag;
        const uint ray = 0x8003CE94, scratch = 0x8006AB70;
        uint[] previous = [612, 613, 614, 0x00100000, 0xBABE0000];
        const uint render = 0x80102000, glyph = 0x80102300;
        byte[] patched = Spyro2ObjectiveExe.Patch(Exe(), [new(1, 200, Spyro2ObjectiveKind.YotdEgg)]);
        bool DrawMoby(Cpu machine, int kind)
        {
            machine.Put(render, [0x03E04821u, 0x0100F821u, 0x08000000u | (Spyro2HatchPrompt.DrawMoby >> 2 & 0x03FFFFFFu), 0u]); // Save the return, then use ra as the renderer's cursor.
            machine.Put(Spyro2HatchPrompt.DrawMoby, patched.AsSpan(Spyro2ObjectiveExe.Offset(Spyro2HatchPrompt.DrawMoby), 8));
            machine.Put(Spyro2HatchPrompt.DrawMoby + 8, [0x01200008u, 0x24020001u]);
            machine.Put(Spyro2HatchPrompt.NextMoby, [0x01200008u, 0x00001021u]);
            machine.SetWord(glyph + 0x36, (uint)kind);
            machine.SetByte(glyph + 0x4D, 1);
            machine.Regs[8] = glyph;
            machine.Regs[4] = 0x3A5;
            machine.Call(render);
            Check(machine.Byte(glyph + 0x4D) == 0, "both render paths clear visibility before considering the object");
            if (machine.Regs[2] != 0)
                Check(machine.Regs[5] == 0x300, "normal rendering keeps the native bounds mask");
            return machine.Regs[2] != 0;
        }
        const int nameX = 238;
        var (code, labels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, hatchCamera: true, hatchNameX: nameX);
        var (_, ordinary) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase);
        Check(new[] { "Percent", "RightRow", "LeftRow", "WorldRow", "Complete", "Mark", "Table" }
            .All(label => labels[label] == ordinary[label]), "the egg camera leaves the Guidebook entries at the same positions");

        Cpu Prepare(Func<Cpu, bool> blocked, uint openingYaw = 0, uint openingX = 3200,
            (uint Address, byte[] View)? external = null, uint spyroY = 3200, uint spyroX = 5370)
        {
            var machine = Load(patched);
            machine.Put(Spyro2ObjectiveExe.TestBase, code);
            machine.Put(pose, previous);
            machine.Put(position, new uint[] { openingX, 3200, 1500 });
            machine.Put(position + 28, new uint[] { 160 << 16, openingYaw });
            machine.Put(actor + 0x0C, new uint[] { 5600, 3200, 800 });
            machine.Put(Spyro2ObjectiveExe.Spyro, new uint[] { spyroX, spyroY, 900 });
            machine.SetWord(scratch + 12, 0x12345678);
            machine.Handlers[ray] = m =>
            {
                m.SetWord(scratch + 12, 0xABCD8765);
                return blocked(m) ? 1u : 0u;
            };
            machine.Handlers[0x8001B4B8] = m =>
                (uint)(int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * 4096 / (2 * Math.PI)) & 0xFFF;
            machine.Handlers[0x8001BA20] = m =>
                (uint)Math.Round(Math.Sqrt(Math.Pow((int)m.Word(m.Regs[4]), 2) + Math.Pow((int)m.Word(m.Regs[4] + 4), 2)));
            uint start = labels["HatchCameraStart"];
            if (external is { } view)
            {
                machine.Put(view.Address, view.View);
                machine.Put(view.Address | 0x20000000, view.View);
                start = machine.Word(view.Address + 4);
            }
            machine.Regs[4] = actor;
            machine.Call(start);
            return machine;
        }
        void Tick(Cpu machine, int state, int animation, uint playing = 1)
        {
            machine.SetByte(actor + 0x48, (byte)state);
            machine.SetByte(actor + 0x3C, (byte)animation);
            machine.Regs[4] = playing;
            machine.Call(labels["RescueCameraTick"]);
        }
        bool Restored(Cpu machine) => machine.Byte(flag) == 0 &&
            Enumerable.Range(0, previous.Length).All(i => machine.Word(pose + (uint)(4 * i)) == previous[i]);
        const uint viewAddress = 0x80180000, originalPacket = 0x801B1000;
        var view = Spyro2DemoHatchCamera.Build(viewAddress, nameX);
        var demoHatch = Prepare(_ => false, external: (viewAddress, view));
        demoHatch.SetWord(Spyro2FlyIn.PrimitivePointer, originalPacket);
        demoHatch.SetWord(Spyro2FlyIn.PrimitiveEnd, 0x801C5000);
        demoHatch.SetByte(actor + 0x48, EggHatchAppearance.State + 20);
        demoHatch.Stubs[0x8004D604] = null;
        uint captionPackets = 0;
        demoHatch.Handlers[Spyro2FlyIn.DrawText] = m => { captionPackets = m.Word(Spyro2FlyIn.PrimitivePointer); return 0; };
        demoHatch.Regs[4] = 1;
        demoHatch.Call(demoHatch.Word(viewAddress + 12));
        Check(captionPackets >= viewAddress && captionPackets < viewAddress + view.Length
            && demoHatch.Word(Spyro2FlyIn.PrimitivePointer) == originalPacket,
            "the hatch camera gives the native GPU writer cached packet addresses and restores its drawing cursor");

        var clear = Prepare(_ => false);
        Tick(clear, EggHatchAppearance.State, 0);
        Check(clear.Byte(flag) == 1 && clear.Word(pose) == 3200 && clear.Calls.Count(x => x.At == ray) == 4
            && clear.Word(scratch + 12) == 0x12345678, "the hatch starts at the gameplay eye after checking and restoring the native ray");
        Tick(clear, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        uint side = clear.Word(pose + 4);
        Check(side == 1705 && clear.Word(pose) == 4694 && clear.Word(pose + 8) == 1629,
            "a clear approach gets a broad side view with room for the jump");
        var offsetSpyro = Prepare(_ => false, spyroY: 2870);
        Tick(offsetSpyro, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(offsetSpyro.Byte(flag) == 1 && offsetSpyro.Word(pose + 4) == 4694,
            "when Spyro approaches off-center, the hatch tries the side that separates both characters");
        var separated = Prepare(_ => false, spyroY: 2500);
        Tick(separated, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(separated.Byte(flag) == 1 && separated.Word(pose) == 3797 && separated.Word(pose + 4) == 3797,
            "when the opening already separates both characters, a gentler turn keeps the separation");
        Check(!DrawMoby(clear, Spyro2HatchPrompt.LetterClass) && DrawMoby(clear, Spyro2Objectives.EggClass),
            "only talk letters are hidden during the shot");
        Tick(clear, EggHatchAppearance.State, 1);
        Tick(clear, EggHatchAppearance.State + EggHatchAppearance.VisibleTicks - 1, 1);
        Check(clear.Byte(flag) == 1 && clear.Word(pose + 4) == side, "the same view holds through hatch and departure");
        Tick(clear, 0xFD, 1);
        Check(Restored(clear) && DrawMoby(clear, Spyro2HatchPrompt.LetterClass),
            "the hatch camera releases its settled view and restores the interaction prompt as the light closes");

        bool firstRay = true;
        var mirrored = Prepare(_ => { bool hit = firstRay; firstRay = false; return hit; });
        Tick(mirrored, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(mirrored.Byte(flag) == 1 && mirrored.Word(pose + 4) == 4694
            && mirrored.Word(scratch + 12) == 0x12345678, "an obstructed side tries the mirror and keeps native ray state intact");
        Tick(mirrored, EggHatchAppearance.State + HatchCamera.SettleTicks + 1, 0, playing: 0);
        Check(Restored(mirrored), "an interrupted hatch releases the camera");
        var aligned = Prepare(_ => false, openingYaw: 4096 - 510);
        Tick(aligned, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(aligned.Byte(flag) == 1 && aligned.Word(pose + 4) == 4694,
            "a preferred view outside the camera turn limit tries the other side");
        var oneSided = Prepare(m => m.Word(m.Regs[5]) == 3200 && m.Word(m.Regs[4] + 4) < 3200);
        Tick(oneSided, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(oneSided.Byte(flag) == 1 && oneSided.Word(pose + 4) == 4694,
            "a face that blocks only the reverse travel ray rules out that side of the hatch");
        var moderate = Prepare(m => Math.Abs((int)m.Word(m.Regs[5] + 4) - 3200) > 1400);
        Tick(moderate, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(moderate.Byte(flag) == 1 && moderate.Word(pose) == 4395 && moderate.Word(pose + 4) == 2004,
            "when both broad sides meet walls the hatch can still use the middle angle");
        var blocked = Prepare(_ => true);
        Check(Restored(blocked) && blocked.Calls.Count(x => x.At == ray) == 6, "an obstructed approach on every side leaves the gameplay view alone");
        var near = Prepare(_ => false, openingX: 3400);
        Tick(near, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(near.Byte(flag) == 1 && near.Word(pose) == 3400 && near.Word(pose + 4) == 1556,
            "a close opening moves out to the side and gives the hatch more room");
        var crowded = Prepare(_ => false, openingX: 3400, spyroX: 5200, spyroY: 3100);
        Tick(crowded, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(crowded.Byte(flag) == 1 && crowded.Word(pose + 4) == 4843 &&
            crowded.Calls.Count(x => x.At == ray) == 8 && crowded.Word(scratch + 12) == 0x12345678,
            "a close pickup that overlays both actors tries the unobstructed mirror and restores the ray fields");
        var behindWall = Prepare(m => m.Word(m.Regs[5]) < 3300 || Math.Abs((int)m.Word(m.Regs[5] + 4) - 3200) > 800, openingX: 3400);
        Tick(behindWall, EggHatchAppearance.State + HatchCamera.SettleTicks, 0);
        Check(behindWall.Byte(flag) == 1 && behindWall.Word(pose) == 3947 && behindWall.Calls.Count(x => x.At == ray) >= 8,
            "nearby walls can still allow the shallower diagonal");
        var walking = Prepare(_ => false);
        walking.SetWord(Spyro2ObjectiveExe.Spyro, 8000);
        Tick(walking, EggHatchAppearance.State + 12, 0);
        Check(Restored(walking), "walking away releases the hatch camera");

        const uint model = 0x80101000;
        const int visibleAge = 20;
        Cpu Hatching()
        {
            var machine = Prepare(_ => false);
            machine.SetWord(Spyro2ObjectiveExe.Objects, actor);
            machine.SetWord(actor - 4, 1);
            machine.SetByte(actor + 0x36, Spyro2Objectives.EggClass);
            machine.SetWord(Spyro2ObjectiveExe.Bits, 1);
            machine.SetWord(Spyro2ObjectiveExe.ModelTable + 4 * Spyro2Objectives.EggClass, model);
            machine.SetWord(model + 0x40, model + 0x80);
            machine.SetByte(model + 0x80, checked((byte)(EggHatchAppearance.FrameCount + EggHatchDeparture.FrameCount)));
            machine.Handlers[Spyro2FlyIn.DrawText] = _ => 0;
            machine.Handlers[0x8004D604] = m =>
            {
                Check(m.Word(0x8006701C) == HatchCamera.BarHeight + 1 && m.Word(0x80067100) == 0,
                    "the native bar routine gets the donor thickness plus its closing step");
                m.SetWord(0x8006701C, HatchCamera.BarHeight);
                m.SetWord(Spyro2FlyIn.PrimitivePointer, m.Word(Spyro2FlyIn.PrimitivePointer) + DragonRescueCaption.HatchBarPacketBytes);
                return 0;
            };
            Tick(machine, EggHatchAppearance.State + visibleAge, 1);
            return machine;
        }
        void Pass(Cpu machine, uint state)
        {
            machine.SetWord(Spyro2ObjectiveExe.GameState, state);
            machine.Regs[4] = 1;
            machine.Call(labels["Pass"]);
        }

        var talking = Hatching();
        talking.SetByte(flag, 2);
        talking.SetWord(pose, 3111);
        Pass(talking, Spyro2ObjectiveExe.DialogueState);
        Pass(talking, Spyro2ObjectiveExe.DialogueState);
        Check(talking.Byte(flag) == 2 && talking.Word(pose) == 3111
            && talking.Byte(actor + 0x48) == EggHatchAppearance.State + visibleAge,
            "Pogo's dialogue keeps its native camera and pauses the active hatch");
        Check(talking.Word(Spyro2HatchPrompt.ShotActive) == 0 && DrawMoby(talking, Spyro2HatchPrompt.LetterClass),
            "dialogue relinquishes the hatch shot's display filter");
        const uint primitive = 0x801B1000, end = 0x801CC000;
        talking.SetWord(Spyro2FlyIn.PrimitivePointer, primitive);
        talking.SetWord(Spyro2FlyIn.PrimitiveEnd, end);
        Check(talking.Calls.All(c => c.At != Spyro2FlyIn.DrawText), "Pogo's dialogue takes priority over the hatchling name");
        talking.SetByte(flag, 0);
        talking.SetWord(0x8006701C, 5);
        talking.SetWord(position, 3400);
        talking.SetWord(Spyro2ObjectiveExe.Spyro + 4, 4320);
        Pass(talking, 0);
        Check(talking.Byte(flag) == 1 && talking.Word(pose) == 3400 && talking.Word(pose + 4) == 3200
            && talking.Byte(actor + 0x48) == EggHatchAppearance.State + visibleAge + 1,
            "play resumes from the new gameplay eye and continues the same hatch");
        var title = talking.Calls.Single(c => c.At == Spyro2FlyIn.DrawText);
        Check(talking.Text(title.A0) == EggHatchAppearance.HatchlingName && title.A1 == nameX && title.A2 == HatchCamera.Spyro2NameY &&
            title.A3 == 2 && talking.Word(Spyro2FlyIn.PrimitivePointer) == primitive
            && talking.Calls.Count(c => c.At == 0x8004D604) == 1 && talking.Word(0x8006701C) == 5,
            "resuming the hatch draws its bars and name in one frame and restores the host fields and packet cursor");
        for (int i = 1; i < HatchCamera.ReturnTicks; i++)
            Pass(talking, 0);
        Check(talking.Byte(flag) == 1 && talking.Word(pose) == 3400 && talking.Word(pose + 4) == 1556,
            "the rebuilt camera eases away from the conversation to frame the hatch and Spyro");
        var framed = Hatching();
        framed.SetWord(Spyro2FlyIn.PrimitivePointer, primitive);
        framed.SetWord(Spyro2FlyIn.PrimitiveEnd, end);
        framed.SetWord(0x8006701C, 8);
        framed.SetWord(0x80067100, 1);
        Pass(framed, 0);
        Check(framed.Calls.All(c => c.At != 0x8004D604) && framed.Word(0x8006701C) == 8
            && framed.Word(0x80067100) == 1,
            "hatch rendering leaves another native scene's bars to that scene");
        var leaving = Hatching();
        Pass(leaving, Spyro2ObjectiveExe.DialogueState);
        Pass(leaving, 5);
        Pass(leaving, 0);
        Check(Restored(leaving), "a level load discards a suspended hatch shot");
    }

    /// <summary>Spyro stands off from the egg or the crystal while its scene plays (2026-12-21): both are touched 420 units off, where
    /// his head is already in them, and his run carried him right through the crystal.</summary>
    static void SceneStandOff()
    {
        const uint actor = 0x80100000, position = Spyro2ObjectiveExe.Spyro, kind = 0x8006AB94;
        var plain = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, sceneTurn: true);
        var (code, labels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, sceneTurn: true, standOff: true);
        Check(!plain.Labels.ContainsKey("SceneTurnSpyroStandOff") && code.Length > plain.Words.Length
            && new[] { "Percent", "RightRow", "LeftRow", "WorldRow", "Complete", "Text", "Table", "PassDragon", "PassHatch" }.All(l => labels[l] == plain.Labels[l]),
            "the stand-off goes after the program, whose entry points stay");
        // The floor: its height at a place (null: none) and its kind there.
        Cpu Setup(int cls, int state, int dx, int dy, Func<int, int, (int Z, int Kind)?> floor)
        {
            var cpu = new Cpu();
            cpu.Put(Spyro2ObjectiveExe.TestBase, code);
            cpu.Put(actor + 0x0C, new uint[] { 40000, 30000, 8000 });
            cpu.SetWord(actor + 0x36, (uint)cls);
            cpu.SetByte(actor + 0x48, (byte)state);
            cpu.Put(position, new uint[] { (uint)(40000 + dx), (uint)(30000 + dy), 8356 });
            cpu.SetWord(Spyro2ObjectiveExe.ForwardSpeed, 9000); cpu.SetWord(Spyro2ObjectiveExe.ForwardSpeedTarget, 4608);
            cpu.Handlers[0x8001BA20] = m => (uint)Math.Sqrt(Math.Pow((int)m.Word(m.Regs[4]), 2) + Math.Pow((int)m.Word(m.Regs[4] + 4), 2));
            cpu.Handlers[0x8003EE84] = m =>
            {
                int z = (int)m.Word(m.Regs[4] + 8);
                if (floor((int)m.Word(m.Regs[4]) - 40000, (int)m.Word(m.Regs[4] + 4) - 30000) is not { } f || f.Z > z || f.Z < z - (int)m.Regs[5]) return 0;
                m.SetWord(kind, (uint)f.Kind);
                return (uint)f.Z;
            };
            return cpu;
        }
        (int X, int Y) At(Cpu cpu) => ((int)cpu.Word(position) - 40000, (int)cpu.Word(position + 4) - 30000);
        static double Off((int X, int Y) p) => Math.Sqrt((double)p.X * p.X + (double)p.Y * p.Y);
        void Frame(Cpu cpu) { cpu.Regs[4] = actor; cpu.Call(labels["SceneTurnSpyro"]); }
        static (int Z, int Kind)? Flat(int x, int y) => (8000, 0xFF);

        foreach (var (name, cls, state, mark) in new[] { ("a hatching egg", Spyro2Objectives.EggClass, EggHatchAppearance.State + 1, SceneFacing.EggMark),
            ("a freed dragon", Spyro2Objectives.DragonClass, DragonRescueAppearance.State + 1, SceneFacing.DragonMark) })
        {
            var cpu = Setup(cls, state, -380, 170, Flat);
            double before = Off(At(cpu)), largest = 0;
            int frames = 0;
            Frame(cpu);
            Check(cpu.Word(Spyro2ObjectiveExe.ForwardSpeed) == 0 && cpu.Word(Spyro2ObjectiveExe.ForwardSpeedTarget) == 0, $"{name}: Spyro's run no longer carries him in");
            for (; frames < 40; frames++)
            {
                double now = Off(At(cpu)); largest = Math.Max(largest, now - before); before = now;
                Frame(cpu);
                if (Off(At(cpu)) == now) break;
            }
            var end = At(cpu);
            Check(Off(end) >= mark - 34 && Off(end) <= mark && frames < 25, $"{name}: Spyro steps back to his mark ({Off(end):0} of {mark} in {frames} frames)");
            Check(largest <= 129 && Math.Abs(Math.Atan2(end.Y, end.X) - Math.Atan2(170, -380)) < 0.03, $"{name}: straight away from it, at most a run's speed ({largest:0})");
            var over = Setup(cls, state, 0, 0, Flat);
            for (int i = 0; i < 40; i++) Frame(over);
            Check(Off(At(over)) >= mark - 34, $"{name}: also from right over it");
            var ledge = Setup(cls, state, -400, 0, (x, y) => x < -700 ? null : (8000, 0xFF));
            for (int i = 0; i < 40; i++) Frame(ledge);
            Check(At(ledge).X is < -400 and > -700, $"{name}: Spyro stops short of an edge ({-At(ledge).X} of 700)");
            ledge.SetWord(Spyro2ObjectiveExe.ForwardSpeedTarget, 4608);
            Frame(ledge);
            Check(ledge.Word(Spyro2ObjectiveExe.ForwardSpeedTarget) == 4608, $"{name}: and can walk there");
            var lava = Setup(cls, state, -400, 0, (x, y) => (8000, x < -600 ? 3 : 0xFF));
            for (int i = 0; i < 40; i++) Frame(lava);
            Check(At(lava).X > -600, $"{name}: never onto ground that is not plain (water, lava)");
            var square = Setup(cls, state, -400, 0, (x, y) => (8000, 0x3F));
            for (int i = 0; i < 40; i++) Frame(square);
            Check(Off(At(square)) >= mark - 34, $"{name}: plain ground without the two flag bits is plain too");
            var step = Setup(cls, state, -400, 0, (x, y) => (x < -600 ? 8600 : 8000, 0xFF));
            for (int i = 0; i < 40; i++) Frame(step);
            Check(At(step).X > -600, $"{name}: nor into a higher step");
        }
        var saved = Setup(Spyro2Objectives.EggClass, 0, -400, 0, Flat);
        Frame(saved);
        var gone = Setup(Spyro2Objectives.EggClass, 0xFD, -400, 0, Flat);
        Frame(gone);
        Check(At(saved).X == -400 && At(gone).X == -400, "Spyro is only moved while a scene plays");
    }

    /// <summary>Spyro turns to the dragon or hatching egg in every scene variant (SceneFacing, 2026-12-06): the old code turned
    /// him only from the full rescue camera's shot, so a short, portrait or voice-only rescue and a hatch without its camera
    /// left him facing the way he ran (often past the crystal, the dragon behind him).</summary>
    static void SceneTurn()
    {
        const uint actor = 0x80100000;
        const uint heading = Spyro2FlyIn.SpyroYaw12, copy = Spyro2ObjectiveExe.Spyro + 0xAC, target = Spyro2ObjectiveExe.ForwardSpeedTarget;
        foreach (var (name, flags) in new (string, Func<(uint[] Words, IReadOnlyDictionary<string, uint> Labels)>)[]
        {
            ("the short rescue", () => Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, shortRescueCamera: true, sceneTurn: true)),
            ("the voice-only rescue", () => Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, gameplayVoice: true, sceneTurn: true)),
            ("a hatch without its camera", () => Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, sceneTurn: true)),
        })
        {
            var (code, labels) = flags();
            var (_, ordinary) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase);
            Check(new[] { "Percent", "RightRow", "LeftRow", "WorldRow", "Complete", "Mark", "Table", "PassDragon", "PassHatch" }
                .All(label => labels[label] == ordinary[label]), $"{name}: the turn keeps the Guidebook entry points");
            Cpu Setup(int cls, int state)
            {
                var cpu = new Cpu();
                cpu.Put(Spyro2ObjectiveExe.TestBase, code);
                cpu.Put(actor + 0x0C, new uint[] { 5600, 3200, 800 });
                cpu.SetWord(actor + 0x36, (uint)cls);
                cpu.SetByte(actor + 0x48, (byte)state);
                cpu.SetByte(actor + 0x46, 7);
                cpu.Put(Spyro2ObjectiveExe.Spyro, new uint[] { 5370, 3200, 900 });
                cpu.SetByte(Spyro2FlyIn.SpyroYaw, 128);
                cpu.SetWord(heading, 2048);
                cpu.SetWord(copy, 2048);
                cpu.Handlers[0x8001B4B8] = m =>
                {
                    uint precision = m.Regs[6]--;
                    int steps = precision == 1 ? 4096 : 256;
                    return (uint)(int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * steps / (2 * Math.PI)) & (uint)(steps - 1);
                };
                return cpu;
            }
            void Turn(Cpu cpu) { cpu.Regs[4] = actor; cpu.Call(labels["SceneTurnSpyro"]); }
            var moving = Setup(Spyro2Objectives.DragonClass, DragonRescueAppearance.State + 53);
            moving.SetWord(target, 4608);
            Turn(moving);
            Check(moving.Word(heading) == 2048 && moving.Byte(Spyro2FlyIn.SpyroYaw) == 128 && moving.Byte(actor + 0x46) == 7,
                $"{name}: Spyro steered by the stick keeps his heading");
            var sliding = Setup(Spyro2Objectives.DragonClass, DragonRescueAppearance.State + 53);
            sliding.SetWord(Spyro2ObjectiveExe.ForwardSpeed, 900);
            Turn(sliding);
            Check(sliding.Word(heading) == 2048, $"{name}: Spyro still sliding keeps his heading");
            var idle = Setup(Spyro2Objectives.DragonClass, DragonRescueAppearance.State + 53);
            idle.SetWord(Spyro2ObjectiveExe.ForwardSpeed, 128);
            Turn(idle);
            Check(idle.Byte(Spyro2FlyIn.SpyroYaw) == 64 && idle.Word(heading) == 1024 && idle.Word(copy) == 1024,
                $"{name}: Spyro standing still starts a wrapped turn toward the dragon behind him");
            Check(idle.Byte(actor + 0x46) == 128, $"{name}: the dragon turns to face Spyro where he stopped");
            for (int i = 0; i < 10; i++) Turn(idle);
            Check(idle.Word(heading) is <= 3 or >= 4093 && idle.Byte(Spyro2FlyIn.SpyroYaw) is 0 or 255,
                $"{name}: Spyro ends facing the dragon");
            var crystal = Setup(Spyro2Objectives.DragonClass, DragonRescueAppearance.State + 3);
            Turn(crystal);
            Check(crystal.Word(heading) == 1024 && crystal.Byte(actor + 0x46) == 7,
                $"{name}: Spyro turns to the crystal, which keeps its own angle until the dragon appears");
            var egg = Setup(Spyro2Objectives.EggClass, EggHatchAppearance.State + 5);
            Turn(egg);
            Check(egg.Word(heading) == 1024 && egg.Byte(actor + 0x46) == 7, $"{name}: Spyro turns to the hatching egg, which keeps its angle");
            var done = Setup(Spyro2Objectives.DragonClass, 0xFD);
            Turn(done);
            var loaded = Setup(Spyro2Objectives.DragonClass, 0);
            Turn(loaded);
            Check(done.Word(heading) == 2048 && loaded.Word(heading) == 2048, $"{name}: no turn outside a scene");
        }
        SceneStandOff();
        Check(!Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase).Labels.ContainsKey("SceneTurnSpyro"),
            "a level without dragons or eggs carries no turn");
    }

    static void RescueCamera()
    {
        const uint actor = 0x80100000, mode = Spyro2FlyIn.Camera + 0x50, position = Spyro2FlyIn.Camera + 0x2C;
        const uint pose = Spyro2RescueCamera.FixedPose, flag = Spyro2RescueCamera.FixedFlag;
        uint[] nativePose = [612, 613, 614, 0x00100000, 0xBABE0000];
        var (code, labels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, rescueCamera: true);
        var (_, ordinary) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase);
        Check(new[] { "Percent", "RightRow", "LeftRow", "WorldRow", "Complete", "Mark", "Table" }
            .All(label => labels[label] == ordinary[label]), "the optional camera preserves the Guidebook and objective table entry points");

        Cpu Setup()
        {
            var cpu = new Cpu();
            cpu.Put(Spyro2ObjectiveExe.TestBase, code);
            cpu.Put(pose, nativePose);
            cpu.Put(position, new uint[] { 3200, 3200, 1500 });
            cpu.Put(position + 28, new uint[] { 160 << 16, 0 });
            cpu.Put(actor + 0x0C, new uint[] { 5600, 3200, 800 });
            cpu.Put(Spyro2ObjectiveExe.Spyro, new uint[] { 5370, 3200, 900 });
            cpu.Handlers[0x8001B4B8] = m =>
            {
                uint precision = m.Regs[6]--;
                int steps = precision == 1 ? 4096 : 256;
                return (uint)(int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * steps / (2 * Math.PI)) & (uint)(steps - 1);
            };
            cpu.Handlers[0x8001BA20] = m =>
            {
                m.Regs[6] = 0;
                return (uint)Math.Round(Math.Sqrt(Math.Pow((int)m.Word(m.Regs[4]), 2) + Math.Pow((int)m.Word(m.Regs[4] + 4), 2)));
            };
            return cpu;
        }
        void Start(Cpu cpu) { cpu.Regs[4] = actor; cpu.Call(labels["RescueCameraStart"]); }
        void Tick(Cpu cpu, int state, uint playing = 1)
        {
            cpu.SetByte(actor + 0x48, (byte)state);
            cpu.Regs[4] = playing;
            cpu.Call(labels["RescueCameraTick"]);
        }
        bool Restored(Cpu cpu) => cpu.Byte(flag) == 0 && Enumerable.Range(0, 5).All(i => cpu.Word(pose + (uint)(4 * i)) == nativePose[i]);
        var regular = Setup();
        Start(regular);
        Tick(regular, DragonRescueAppearance.State);
        Check(regular.Byte(flag) == 1 && regular.Word(pose) == 3200 && regular.Word(pose + 8) == 1500,
            "the rescue starts at the gameplay camera");
        Tick(regular, DragonRescueAppearance.State + 53);
        Check(regular.Word(pose) == 3498 && regular.Word(pose + 8) == 1709 && regular.Word(pose + 16) == nativePose[4]
            && regular.Word(pose + 12) >> 16 is >= 143 and <= 149,
            "the camera moves closer and rises to look at the dragon while preserving the adjacent halfword");
        regular.SetByte(flag, 0);
        regular.SetWord(mode, 6);
        Tick(regular, DragonRescueAppearance.State + 54);
        Check(regular.Byte(flag) == 1 && regular.Word(pose) == 3498,
            "changing between ordinary camera modes keeps a shot whose submitted pose is still intact");
        Tick(regular, DragonRescueAppearance.State + DragonRescueAppearance.FinishAt - 1);
        Check(regular.Word(pose) == 3200 && regular.Word(pose + 8) == 1500, "the camera eases back to its starting position");
        Tick(regular, 0xFD);
        Check(Restored(regular), "when it retires, the rescue releases the camera and restores the previous fixed-camera fields");
        var watcher = Setup();
        Start(watcher);
        watcher.SetByte(Spyro2FlyIn.SpyroYaw, 128);
        watcher.SetWord(Spyro2FlyIn.SpyroYaw12, 2048);
        watcher.SetWord(Spyro2ObjectiveExe.ForwardSpeedTarget, 4608);
        Tick(watcher, DragonRescueAppearance.State + 53);
        Check(watcher.Byte(Spyro2FlyIn.SpyroYaw) == 128, "the rescue leaves a heading the stick is steering alone");
        watcher.SetWord(Spyro2ObjectiveExe.ForwardSpeedTarget, 0);
        Tick(watcher, DragonRescueAppearance.State + 54);
        Check(watcher.Byte(Spyro2FlyIn.SpyroYaw) == 64 && watcher.Word(Spyro2FlyIn.SpyroYaw12) == 1024,
            "idle Spyro starts a wrapped turn toward the rescue from the wrong heading");
        SceneTurn();
        var walking = Setup();
        Start(walking);
        walking.SetWord(Spyro2ObjectiveExe.Spyro, 8000);
        Tick(walking, DragonRescueAppearance.State + 28);
        Check(Restored(walking), "moving away releases the rescue camera");
        var interrupted = Setup();
        Start(interrupted);
        Tick(interrupted, DragonRescueAppearance.State, playing: 0);
        Check(Restored(interrupted), "an interruption releases the rescue camera");
        var other = Setup();
        other.SetWord(mode, 10);
        Start(other);
        Check(Restored(other), "a native cinematic mode has priority");
        other.SetWord(mode, 0);
        Start(other);
        other.SetWord(pose, 4000);
        Tick(other, DragonRescueAppearance.State + 30);
        Check(other.Word(pose) == 4000 && other.Byte(flag) == 1, "a native scene that takes over the view keeps its camera");

        const string caption = "RESCUED TEST";
        const uint primitive = 0x801B1000, end = 0x801CC000;
        var title = Setup();
        var (titleCode, titleLabels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase,
            rescueCamera: true, rescueCaption: caption, captionX: 180);
        title.Put(Spyro2ObjectiveExe.TestBase, titleCode);
        title.SetWord(mode, 10);
        title.SetWord(Spyro2FlyIn.PrimitivePointer, primitive);
        title.SetWord(Spyro2FlyIn.PrimitiveEnd, end);
        List<uint> packets = [];
        title.Handlers[Spyro2FlyIn.DrawText] = cpu =>
        {
            uint at = cpu.Word(Spyro2FlyIn.PrimitivePointer);
            packets.Add(at);
            cpu.SetWord(Spyro2FlyIn.PrimitivePointer, at + 40);
            return 0;
        };
        title.Regs[4] = actor;
        title.Call(titleLabels["RescueSceneStart"]);
        void TitleTick(uint active, int phase)
        {
            title.Regs[4] = active;
            title.SetByte(actor + 0x48, (byte)(DragonRescueAppearance.State + phase));
            title.Call(titleLabels["RescueSceneTick"]);
        }

        TitleTick(1, DragonRescueAppearance.AppearAt);
        var draw = title.Calls.Single(x => x.At == Spyro2FlyIn.DrawText);
        Check(title.Text(draw.A0) == caption && draw.A1 == 180 && draw.A2 == DragonRescueCaption.Vertical
            && draw.A3 == 2 && draw.Arg5 == 0 && title.Byte(flag) == 0, "the name is drawn in the native font even when the camera is occupied");
        Check(title.Word(Spyro2FlyIn.PrimitivePointer) == primitive && packets[0] == titleLabels["RescueCaptionPackets0"],
            "the caption uses private GPU packets and restores the host primitive pointer");
        TitleTick(1, DragonRescueAppearance.AppearAt + 1);
        Check(packets.Count == 1, "a second update for one rendering buffer cannot overwrite queued letters");
        title.SetWord(Spyro2FlyIn.PrimitiveEnd, end + 0x18000);
        TitleTick(1, DragonRescueAppearance.AppearAt + 2);
        Check(packets.Count == 2 && packets[1] == titleLabels["RescueCaptionPackets1"], "the other rendering buffer has its own caption packets");
        TitleTick(0, DragonRescueAppearance.AppearAt + 3);
        title.SetWord(Spyro2FlyIn.PrimitiveEnd, end);
        TitleTick(1, DragonRescueAppearance.AppearAt + 4);
        Check(packets.Count == 2, "an interrupted rescue leaves no lingering caption");

        const uint queue = 0x80012C58, speechMode = 0x8006831C, activeSpeech = 0x80068348, pendingSpeech = 0x8006835C;
        const uint model = 0x80108000, adult = 0x80108100, lba = 240379, endLba = lba + 3148;
        var voice = new Cpu();
        var (voiceCode, voiceLabels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase,
            rescueCamera: true, rescueCaption: caption, voiced: true);
        voice.Put(Spyro2ObjectiveExe.TestBase, voiceCode);
        voice.SetWord(voiceLabels["RescueCameraData"], actor);
        voice.SetWord(voiceLabels["RescueVoiceAddress"] + 8, lba);
        voice.SetWord(voiceLabels["RescueVoiceAddress"] + 12, endLba);
        voice.SetWord(speechMode, 1);
        voice.SetWord(Spyro2ObjectiveExe.ModelTable, model);
        voice.SetWord(model + 0x40, adult);
        voice.SetByte(adult, (byte)DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.DialoguePoses[^1]));
        voice.SetWord(Spyro2ObjectiveExe.Spyro + 4, 600);
        voice.Stubs[Spyro2RescueCamera.WorldAngle] = 64;
        voice.Handlers[queue] = m => { m.SetWord(pendingSpeech, m.Regs[4]); return 0; };
        voice.Regs[4] = actor;
        voice.Call(voiceLabels["RescueVoiceStart"]);
        Check(voice.Calls.Any(call => call.At == queue && call.A0 == lba && call.A1 == endLba && call.A2 == 31)
            && voice.Byte(actor + 0x48) == DragonRescueVoiceRuntime.State,
            "an imported articulated dragon requests the disc's full dialogue and owns the presentation");
        Check(voice.Calls.Any(call => call.At == Spyro2RescueCamera.WorldAngle && call.A0 == 0 && call.A1 == 600 && call.A2 == 0)
            && voice.Byte(actor + 0x46) == 64, "the speaking dragon uses the position of Spyro to set its byte yaw");
        voice.SetWord(speechMode, 2);
        voice.Put(activeSpeech, new[] { lba, lba + 900, endLba, 31u });
        voice.SetWord(pendingSpeech, 0);
        voice.Regs[4] = 1;
        voice.Call(voiceLabels["RescueVoiceTick"]);
        Check(voice.Byte(actor + 0x3E) > 8 && voice.Byte(actor + 0x3F) > voice.Byte(actor + 0x3E),
            "the animation enters its later speaking poses as the drive plays the rescue");
        uint cameraData = voiceLabels["RescueCameraData"], voiceData = voiceLabels["RescueVoiceData"];
        uint exitClock = voiceData + DragonRescueVoiceRuntime.Exit;
        int lastKey = DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.DialoguePoses[^1]) - 1;
        void ExitAt(int age)
        {
            voice.SetWord(activeSpeech + 4, lba + (uint)((DragonRescueDialogue.SceneTicks + age) * 5 / 2));
            voice.Regs[4] = 1;
            voice.Call(voiceLabels["RescueVoiceTick"]);
        }
        ExitAt(DragonRescueVoiceRuntime.DepartureAt + 8);
        Check(voice.Word(exitClock) == 32 && voice.Byte(actor + 0x3E) == lastKey - 1
            && voice.Byte(actor + 0x3F) == lastKey && voice.Byte(actor + 0x40) == 4,
            "the exit catches up to the disc after a delayed update and blends to the narrowing pose");
        ExitAt(32);
        Check(voice.Word(exitClock) == 32, "the exit waits for the audio clock during a short read delay");
        for (int i = 0; i < 15; i++) ExitAt(32);
        Check(voice.Word(exitClock) > 32, "a stalled disc cannot hold the player indefinitely");
        ExitAt(DragonRescueVoiceRuntime.DepartureAt + DragonRescueVoiceRuntime.CollapseTicks);
        Check(voice.Word(exitClock) == 56 && voice.Byte(actor + 0x3E) == lastKey
            && voice.Byte(actor + 0x3F) == lastKey, "the camera holds the narrowed pose when the drive catches up");
        ExitAt(DragonRescueVoiceRuntime.ExitTicks);
        Check(voice.Byte(actor + 0x48) == 253 && voice.Word(voiceLabels["RescueVoiceData"]) == 0 &&
              voice.Word(activeSpeech + 8) == endLba, "the exit releases the scene and lets the last sound finish");

        void BeginRescue(int frameCount)
        {
            voice.SetByte(adult, (byte)frameCount);
            voice.SetWord(speechMode, 1);
            voice.Regs[4] = actor;
            voice.Call(voiceLabels["RescueVoiceStart"]);
            voice.SetWord(speechMode, 2);
            voice.SetWord(pendingSpeech, 0);
        }

        bool PoseAt(int tick, int current, int next, int blend)
        {
            voice.Put(activeSpeech, [lba, lba + (uint)Math.Max(1, (tick * 5 + 1) / 2), endLba, 31]);
            voice.Regs[4] = 1;
            voice.Call(voiceLabels["RescueVoiceTick"]);
            return voice.Byte(actor + 0x3E) == current && voice.Byte(actor + 0x3F) == next
                && voice.Byte(actor + 0x40) == blend && voice.Word(voiceData + DragonRescueVoiceRuntime.SceneTick) == tick;
        }

        BeginRescue(DragonRescueAppearance.FullDialogueFrameCount);
        bool exactTimeline = voice.Byte(actor + 0x48) == DragonRescueVoiceRuntime.State;
        const int interval = DragonRescueAppearance.NativePoseTicks;
        const int lastSpeechPose = DragonRescueAppearance.LastSpeechPose;
        const int firstFullPose = DragonRescueAppearance.FullSpeechStart;
        for (int tick = 0; tick < DragonRescueDialogue.SceneTicks; tick++)
        {
            int authoredPose = tick / interval;
            int nextPose = Math.Min(authoredPose + 1, lastSpeechPose);
            int blend = authoredPose == nextPose ? 0 : tick % interval * 16 / interval;
            exactTimeline &= PoseAt(tick, firstFullPose + authoredPose, firstFullPose + nextPose, blend);
        }
        Check(exactTimeline, "full dialogue follows every authored Artisans pose and holds the final speaking pose until the exit");
        ExitAt(32);
        Check(voice.Byte(actor + 0x3E) == firstFullPose + lastSpeechPose && voice.Byte(actor + 0x3F) == firstFullPose + lastSpeechPose + 1,
            "full dialogue blends to its separate departure pose");
        ExitAt(DragonRescueVoiceRuntime.ExitTicks);

        foreach (var profile in DragonRescueAppearance.DialoguePoses)
        {
            BeginRescue(DragonRescueAppearance.DialogueFrameCount(profile));
            bool matches = voice.Byte(actor + 0x48) == DragonRescueVoiceRuntime.State;
            int frame = 0;
            for (int tick = 0; tick < DragonRescueDialogue.SceneTicks; tick++)
            {
                if (tick == profile[frame + 1] * interval) frame++;
                int start = profile[frame] * interval;
                int intervalEnd = profile[frame + 1] == DragonRescueAppearance.DeparturePose ? ushort.MaxValue : profile[frame + 1] * interval;
                matches &= PoseAt(tick, DragonRescueAppearance.ShortFrameCount + frame,
                    DragonRescueAppearance.ShortFrameCount + frame + 1, (tick - start) * 16 / (intervalEnd - start));
            }
            Check(matches, $"the {profile.Length}-frame compact rescue retains its disc-clock interpolation");
            ExitAt(DragonRescueVoiceRuntime.ExitTicks);
        }

        const uint terrainRay = 0x8003CE94, hit = 0x8006AB70;
        voice.SetWord(voiceData, actor);
        const uint sparks = 0x80080290, spark = 0x8010A000, flash = 0x80067150;
        voice.SetWord(Spyro2ObjectiveExe.ParticleGlobal, sparks);
        voice.Put(actor + 0x0C, new uint[] { 5600, 3200, 800 });
        List<uint[]> points = [];
        voice.Handlers[sparks] = cpu =>
        {
            uint at = cpu.Regs[6];
            points.Add([cpu.Word(at), cpu.Word(at + 4), cpu.Word(at + 8)]);
            return spark;
        };
        voice.SetWord(voiceData + DragonRescueVoiceRuntime.Exit, 56);
        voice.Call(voiceLabels["RescueDepartureDraw"]);
        Check(points.Count == 32 && points[0].SequenceEqual(new uint[] { 5600, 3488, 992 })
            && points[^1][2] == 1612 && voice.Byte(spark + 0x02) == 28,
            "the 32 native white stars follow the Artisans column for one rendered update");
        voice.SetWord(voiceData + DragonRescueVoiceRuntime.Exit, DragonRescueDeparture.FlashAt + 16);
        voice.Call(voiceLabels["RescueDepartureDraw"]);
        Check(voice.Word(flash) == 255, "the rescue gives the native renderer the full white flash at the peak");
        voice.SetWord(voiceData, 0);
        voice.Call(voiceLabels["RescueDepartureDraw"]);
        Check(voice.Word(flash) == 0, "releasing the rescue clears its flash");
        voice.SetWord(voiceData, actor);
        voice.SetWord(voiceData + DragonRescueVoiceRuntime.Exit, 0);
        voice.Put(cameraData + 4, new uint[] { 3200, 3200, 1500 });
        voice.Put(cameraData + 28, new uint[] { 300, 0, 210 });
        voice.Put(actor + 0x0C, new uint[] { 5600, 3200, 800 });
        voice.Put(Spyro2ObjectiveExe.Spyro, new uint[] { 5370, 3200, 900 });
        voice.SetWord(hit, 0x12345678);
        voice.Handlers[0x8001B4B8] = _ => 0;
        voice.Handlers[0x8001BA20] = _ => 800;
        List<uint[]> endpoints = [];
        bool obstructed = false;
        voice.Handlers[terrainRay] = m =>
        {
            endpoints.Add(Enumerable.Range(0, 3).Select(i => m.Word(m.Regs[5] + 4u * (uint)i)).ToArray());
            m.SetWord(hit, 0xABCDE);
            return obstructed ? 1u : 0u;
        };
        uint Shot(int tick)
        {
            voice.SetWord(voiceData + DragonRescueVoiceRuntime.SceneTick, (uint)tick);
            voice.Call(voiceLabels["RescueConversationTravel"]);
            return voice.Regs[2];
        }

        Check(Shot(383) == cameraData + 28 && endpoints.Count == 0, "the original wide shot holds until the first Artisans cut");
        uint close = Shot(384);
        Check(close != cameraData + 28 && voice.Word(close) == 900 && endpoints[0].SequenceEqual(new uint[] { 5600, 3200, 1500 }),
            "the first cut frames the dragon's eye line from a nearer camera position");
        Check(Shot(587) == close && endpoints.Count == 2 && voice.Word(hit) == 0x12345678,
            "the safe portrait is held without taking over the host terrain hit data");
        obstructed = true;
        Check(Shot(588) == cameraData + 28 && endpoints.Count == 3 && endpoints[^1].SequenceEqual(new uint[] { 5370, 3200, 1090 }),
            "the reaction aims at Spyro, keeping the wide shot when terrain blocks the close-up");
        obstructed = false;
        Check(Shot(783) == cameraData + 28 && endpoints.Count == 3 && Shot(784) != cameraData + 28 && endpoints.Count == 5,
            "an obstructed angle stays wide for its shot and the next cut can frame the dragon again");
    }

    static void RescueOpening()
    {
        const uint actor = 0x80120000, model = 0x80128000, motion = 0x80128100;
        const uint position = Spyro2FlyIn.Camera + 0x2C, yaw = Spyro2FlyIn.Camera + 0x4C;
        const uint flag = Spyro2RescueCamera.FixedFlag, fixedPose = Spyro2RescueCamera.FixedPose;
        const uint ray = 0x8003CE94, rayHit = 0x8006AB70, queue = 0x80012C58;
        const uint speechMode = 0x8006831C, pending = 0x8006835C, active = 0x80068348;
        const uint start = 240379, end = start + 3040;
        uint[] saved = [31, 47, 62, 0x00100001, 0xBEEF0000];
        var (code, labels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, rescueCamera: true,
            rescueCaption: "RESCUED NESTOR", voiced: true);
        uint voice = labels["RescueVoiceData"];
        Cpu Opening(uint horizontalGap, uint initialHeading, bool adult, uint playerGap = 220, bool wall = false, bool fixedView = false, uint otherSpeech = 0)
        {
            var cpu = new Cpu();
            cpu.Put(Spyro2ObjectiveExe.TestBase, code);
            cpu.Put(fixedPose, saved);
            cpu.SetByte(flag, fixedView ? (byte)2 : (byte)0);
            cpu.Put(actor + 0x0C, [5600, 4800, 900]);
            cpu.Put(Spyro2ObjectiveExe.Spyro, [5600 - playerGap, 4800 + playerGap / 2, 900]);
            uint viewX = horizontalGap < 5600 ? 5600 - horizontalGap : 5600 + horizontalGap;
            cpu.Put(position, [viewX, 4800, 1900]);
            cpu.SetWord(yaw, initialHeading);
            cpu.SetByte(actor + 0x36, Spyro2Objectives.DragonClass);
            cpu.SetByte(actor + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt - 1);
            cpu.SetWord(Spyro2ObjectiveExe.ModelTable + 4 * Spyro2Objectives.DragonClass, model);
            cpu.SetWord(model + 0x40, motion);
            cpu.SetByte(motion, (byte)DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.DialoguePoses[0]));
            cpu.SetByte(motion + 7, adult ? (byte)FixedDragonRescueCamera.AdultRadius : (byte)24);
            cpu.SetWord(speechMode, 1);
            cpu.SetWord(pending, otherSpeech);
            cpu.Put(labels["RescueVoiceAddress"] + 8, [start, end]);
            cpu.SetWord(rayHit, 0x12345678);
            for (int sample = 0; sample < 256; sample++)
            {
                int value = (int)Math.Round(4096 * Math.Sin(sample * Math.Tau / 256.0));
                uint address = Spyro2RescueCamera.Host.SineTable + (uint)(sample * 2);
                cpu.SetByte(address, unchecked((byte)value));
                cpu.SetByte(address + 1, unchecked((byte)(value >> 8)));
            }
            cpu.Handlers[Spyro2RescueCamera.WorldAngle] = m =>
            {
                int turn = m.Regs[6] == 0 ? 256 : 4096;
                return (uint)(int)Math.Round(Math.Atan2((int)m.Regs[5], (int)m.Regs[4]) * turn / Math.Tau) & (uint)(turn - 1);
            };
            cpu.Handlers[Spyro2RescueCamera.Host.HorizontalLength] = m =>
                (uint)Math.Sqrt(Math.Pow((int)m.Word(m.Regs[4]), 2) + Math.Pow((int)m.Word(m.Regs[4] + 4), 2));
            cpu.Handlers[queue] = m => { m.SetWord(pending, m.Regs[4]); return 0; };
            cpu.Handlers[ray] = m => { m.SetWord(rayHit, 0xABCD); return wall ? 1u : 0u; };
            cpu.Regs[4] = actor;
            cpu.Call(labels["RescueSceneStart"]);
            return cpu;
        }

        foreach (var (distance, heading, adult, playerGap) in new[]
        {
            (760u, 0u, true, 2040u), (1900u, 0u, true, 800u), (0u, 2048u, false, 220u),
            (2400u, 1400u, true, 826u), (12000u, 2048u, true, 800u),
        })
        {
            var cpu = Opening(distance, heading, adult, playerGap);
            Check(cpu.Byte(flag) == 1 && cpu.Word(voice) == actor && cpu.Word(pending) == start,
                "a close, distant or off-axis gameplay eye still opens the recorded rescue on the shatter");
            cpu.Regs[4] = 1;
            cpu.Call(labels["RescueCameraTick"]);
            long dx = (int)cpu.Word(fixedPose) - 5600;
            long dy = (int)cpu.Word(fixedPose + 4) - 4800;
            Check(dx * dx + dy * dy >= 2900L * 2900L && cpu.Word(rayHit) == 0x12345678 &&
                cpu.Calls.Count(call => call.At == ray) == 4, "the opening cuts to a clear wide view of both actors");
            int targetYaw = (int)Math.Round(Math.Atan2(-dy, -dx) * 4096 / Math.Tau);
            int fixedYaw = (int)(cpu.Word(fixedPose + 16) & 0xFFF);
            Check(Math.Abs(((targetYaw - fixedYaw + 2048) & 4095) - 2048) <= 12,
                $"the wide shot aims at the dragon after Spyro has run past it (yaw {fixedYaw}, expected {targetYaw & 4095})");
            uint[] openingPose = Enumerable.Range(0, saved.Length).Select(i => cpu.Word(fixedPose + (uint)(4 * i))).ToArray();
            cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, DragonRescueShots.Reaction + 6);
            cpu.Regs[4] = 1;
            cpu.Call(labels["RescueCameraTick"]);
            Check(Enumerable.Range(0, saved.Length).All(i => cpu.Word(fixedPose + (uint)(4 * i)) == openingPose[i]),
                "a wide entry keeps the validated angle through the conversation instead of reusing the close gameplay eye");
            if (adult)
            {
                cpu.SetWord(voice + DragonRescueVoiceRuntime.SceneTick, DragonRescueShots.Portrait + 6);
                cpu.Regs[4] = 1;
                cpu.Call(labels["RescueCameraTick"]);
                Check(Enumerable.Range(0, saved.Length).Any(i => cpu.Word(fixedPose + (uint)(4 * i)) != openingPose[i]),
                    "the adult has a collision-checked portrait after a wide opening");
            }
            cpu.SetWord(speechMode, 2);
            cpu.Put(active, [start, start + (uint)((DragonRescueDialogue.SceneTicks + DragonRescueVoiceRuntime.ExitTicks) * 5 / 2 + 1), end, 31]);
            cpu.Regs[4] = 1;
            cpu.Call(labels["RescueVoiceTick"]);
            cpu.Regs[4] = 1;
            cpu.Call(labels["RescueCameraTick"]);
            Check(cpu.Byte(flag) == 0 && cpu.Word(voice) == 0 && Enumerable.Range(0, saved.Length)
                .All(i => cpu.Word(fixedPose + (uint)(4 * i)) == saved[i]), "the scene restores the exact host view and releases dialogue");
        }

        var enclosed = Opening(760, 0, adult: true, playerGap: 2040, wall: true);
        enclosed.Regs[4] = 1;
        enclosed.Call(labels["RescueCameraTick"]);
        Check(enclosed.Byte(flag) == 0 && enclosed.Word(rayHit) == 0x12345678 &&
              Enumerable.Range(0, saved.Length).All(i => enclosed.Word(fixedPose + (uint)(4 * i)) == saved[i]),
            "an obstructed wide view releases the camera when every angle is blocked");
        const uint drawDistance = actor + 0x4C;
        enclosed.SetByte(drawDistance, 64);
        enclosed.Regs[4] = 1;
        enclosed.Call(labels["RescueVoiceTick"]);
        Check(enclosed.Word(voice) == actor && enclosed.Word(pending) == start,
            "the blocked camera leaves the original speech request running");
        Check(enclosed.Byte(drawDistance) == 0,
            "the speaker's model cannot fill the gameplay view when the eye is inside its mesh");
        enclosed.SetWord(position, 3000);

        enclosed.SetWord(speechMode, 2);
        enclosed.Put(active, [start, start + 1500, end, 31]);
        enclosed.SetWord(pending, 0);
        enclosed.Regs[4] = 1;
        enclosed.Call(labels["RescueVoiceTick"]);
        Check(enclosed.Byte(actor + 0x48) == DragonRescueVoiceRuntime.State && enclosed.Byte(actor + 0x3E) > 6
            && enclosed.Byte(drawDistance) == 64,
            "the original speaking animation advances beside Spyro with the gameplay camera");
        enclosed.SetWord(voice + DragonRescueVoiceRuntime.Exit, DragonRescueDeparture.FlashAt + 16);
        enclosed.Call(labels["RescueDepartureDraw"]);
        const uint flash = 0x80067150;
        Check(enclosed.Word(flash) == 0, "a gameplay rescue does not flash over other gameplay effects");
        enclosed.SetWord(voice + DragonRescueVoiceRuntime.Exit, 0);
        const uint pressed = 0x800683A4, jump = 0x40;
        enclosed.SetWord(pressed, jump);
        enclosed.Regs[4] = actor;
        enclosed.Call(labels["RescueVoiceSkip"]);
        Check(enclosed.Word(pressed) == jump && enclosed.Word(voice + DragonRescueVoiceRuntime.TailSector) == 0,
            "jump stays available while the rescue speaks without a fixed view");
        enclosed.SetWord(voice + DragonRescueVoiceRuntime.Exit, DragonRescueDeparture.FlashAt + 16);
        enclosed.Call(labels["RescueDepartureDraw"]);
        Check(enclosed.Word(flash) == 0, "a gameplay rescue keeps the normal view visible during departure");
        enclosed.SetWord(Spyro2ObjectiveExe.Spyro, 1000);
        enclosed.Regs[4] = 1;
        enclosed.Call(labels["RescueVoiceTick"]);
        Check(enclosed.Word(voice) == 0 && enclosed.Byte(actor + 0x48) == 0xFD && enclosed.Word(active + 8) == start,
            "walking away retires the speaking dragon and ends just its own stream");

        var native = Opening(760, 0, adult: true, fixedView: true);
        Check(native.Word(voice) == actor && native.Word(pending) == start,
            "a native fixed camera can coexist with the nearby rescue dialogue");
        native.Regs[4] = 1;
        native.Call(labels["RescueSceneTick"]);
        Check(native.Byte(flag) == 2 && Enumerable.Range(0, saved.Length).All(i => native.Word(fixedPose + (uint)(4 * i)) == saved[i]),
            "speech does not move or clear a host-owned fixed camera");

        const uint other = 236120;
        var occupiedSpeech = Opening(760, 0, adult: true, otherSpeech: other);
        occupiedSpeech.Regs[4] = 1;
        occupiedSpeech.Call(labels["RescueSceneTick"]);
        Check(occupiedSpeech.Byte(flag) == 0 && occupiedSpeech.Word(voice) == 0 && occupiedSpeech.Word(pending) == other,
            "a close rescue yields the camera and gives existing native speech priority");
    }

    static void GameplayRescueVoice()
    {
        const uint actor = 0x80180000, model = 0x80108000, adult = 0x80108100;
        const uint pending = 0x8006835C, active = 0x80068348, mode = 0x8006831C, queue = 0x80012C58;
        const uint start = 240379, end = start + 2372;
        uint here = Spyro2ObjectiveExe.TestBase;
        var (words, labels) = Spyro2ObjectiveExe.Program([], here, gameplayVoice: true);
        var baseLabels = Spyro2ObjectiveExe.Program([], here).Labels;
        Check(!labels.ContainsKey("RescueCameraData") && labels["Count"] == baseLabels["Count"] &&
            labels["RightRow"] == baseLabels["RightRow"], "gameplay voice shares the Guidebook entry points without adding a camera");
        var cpu = new Cpu();
        cpu.Put(here, words);
        cpu.Put(labels["RescueVoiceAddress"] + 8, new[] { start, end });
        cpu.SetWord(mode, 1);
        cpu.SetWord(Spyro2ObjectiveExe.ModelTable, model);
        cpu.SetWord(model + 0x40, adult);
        cpu.SetByte(adult, (byte)DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.DialoguePoses[0]));
        cpu.Handlers[queue] = m => { m.SetWord(pending, m.Regs[4]); return 0; };
        cpu.Stubs[Spyro2RescueCamera.WorldAngle] = 0;
        void Start()
        {
            cpu.Regs[4] = actor;
            cpu.Call(labels["RescueVoiceStart"]);
        }
        void Tick(uint gameplay = 1)
        {
            cpu.Regs[4] = gameplay;
            cpu.Call(labels["RescueVoiceTick"]);
        }
        cpu.SetWord(pending, start + 5000);
        Start();
        Check(cpu.Calls.Count == 0 && cpu.Word(pending) == start + 5000, "gameplay voice respects an existing speech request");
        cpu.SetWord(pending, 0);
        Start();
        Tick();
        Check(cpu.Calls.Single(c => c.At == queue).A0 == start && cpu.Byte(actor + 0x48) == DragonRescueVoiceRuntime.State &&
            cpu.Byte(actor + 0x3E) == 0, "the compact dragon holds its first pose while the drive seeks to the original speech");
        cpu.SetWord(mode, 2);
        cpu.Put(active, new[] { start, start + 1500, end, 31u });
        cpu.SetWord(pending, 0);
        Tick();
        Check(cpu.Byte(actor + 0x3E) > 8 && cpu.Byte(actor + 0x3F) > cpu.Byte(actor + 0x3E),
            "gameplay voice reaches the original speaking poses in time with the disc");
        cpu.SetWord(Spyro2ObjectiveExe.Spyro, 1801);
        Tick();
        Check(cpu.Byte(actor + 0x48) == 0xFD && cpu.Word(active + 8) == start && cpu.Word(labels["RescueVoiceData"]) == 0,
            "walking away retires the dragon and releases only its speech");

        cpu.SetWord(Spyro2ObjectiveExe.Spyro, 0);
        cpu.SetWord(mode, 1);
        Start();
        Tick(0);
        Check(cpu.Word(pending) == 0 && cpu.Word(labels["RescueVoiceData"]) == 0, "a menu releases the rescue's pending speech");
        cpu.Handlers[labels["PassNext"]] = _ => 0;
        cpu.Regs[16] = actor;
        cpu.Regs[8] = DragonRescueVoiceRuntime.State - DragonRescueAppearance.State + 1;
        cpu.Call(labels["PassVoiceState"]);
        Check(cpu.Byte(actor + 0x48) == 0xFD, "normal gameplay puts away the cancelled rescue when it next sees the object");

        const uint pressed = 0x800683A4, cross = 0x40, unrelatedButton = 0x10;
        uint voice = labels["RescueVoiceData"], tail = start + DragonRescueDialogue.DepartureSector;
        cpu.SetWord(mode, 1);
        Start();
        cpu.SetWord(mode, 2);
        cpu.Put(active, new[] { start, start + 1500, end, 31u });
        cpu.SetWord(pending, 0);
        Tick();
        cpu.SetWord(pressed, 0x100 | cross | unrelatedButton);
        cpu.Regs[4] = actor;
        cpu.Call(labels["RescueVoiceSkip"]);
        Check(tail == start + 2640 && cpu.Word(voice + DragonRescueVoiceRuntime.TailSector) == tail
            && cpu.Word(pending) == tail && cpu.Word(pressed) == (0x100 | unrelatedButton)
            && cpu.Calls.Last() is { At: queue, A0: var at, A1: end, A2: 31 } && at == tail,
            "Cross queues the aligned departure audio and consumes only the scene's button");
        uint exit = voice + DragonRescueVoiceRuntime.Exit;
        uint pose = cpu.Word(actor + 0x3C);
        cpu.SetWord(mode, 0);
        Tick();
        Check(cpu.Word(exit) == 0 && cpu.Word(actor + 0x3C) == pose && cpu.Word(pending) == tail,
            "the actor waits at its current pose while the engine switches streams");
        cpu.SetWord(mode, 2);
        cpu.Put(active, new[] { tail, start + (uint)((DragonRescueDialogue.SceneTicks + 32) * 5 / 2), end, 31u });
        cpu.SetWord(pending, 0);
        Tick();
        Check(cpu.Word(exit) == 32, "the tail drives the same farewell timeline as the unskipped scene");
        cpu.SetWord(mode, 1);
        Tick();
        Check(cpu.Word(exit) == 34 && cpu.Word(voice) == actor,
            "the farewell animation continues if the music returns before the ending completes");
        cpu.SetWord(mode, 2);
        cpu.SetWord(pending, end + 120);
        Tick(0);
        Check(cpu.Word(active + 8) == tail && cpu.Word(voice) == 0 && cpu.Word(pending) == end + 120,
            "interrupting a skipped rescue stops its own tail and retains any other queued sound");
    }

    static void RescueMovingActor()
    {
        const uint actor = 0x80180000, enemy = actor + 0x58, hit = 0x80182000, active = 0x800685F0;
        const uint programAt = 0x80090000;
        var (words, labels) = Spyro2ObjectiveExe.Program([], programAt,
            rescueCamera: true, rescueCaption: "NESTOR", voiced: true, actorSight: true);
        var cpu = new Cpu();
        cpu.Put(programAt, words);
        uint camera = labels["RescueCameraData"], clock = labels["RescueVoiceData"] + DragonRescueVoiceRuntime.SceneTick;
        cpu.SetWord(camera, actor);
        cpu.SetWord(camera + 100, FixedDragonRescueCamera.AdultModel);
        cpu.SetWord(labels["RescueVoiceData"], actor);
        cpu.Put(camera + 4, [7000, 3200, 1500]);
        cpu.Put(camera + 28, [300, 0, 210]);
        cpu.Put(actor + 0x0C, [5600, 3200, 800]);
        cpu.SetByte(actor + 0x46, 128);
        cpu.Put(Spyro2ObjectiveExe.Spyro, [5370, 3200, 900]);
        byte[] sine = new byte[320 * 2];
        for (int i = 0; i < 320; i++)
            BinaryPrimitives.WriteInt16LittleEndian(sine.AsSpan(2 * i), (short)Math.Round(4096 * Math.Sin(i * Math.Tau / 256)));
        cpu.Put(Spyro2RescueCamera.Host.SineTable, sine);
        cpu.SetWord(active, enemy);
        cpu.SetWord(enemy + 8, hit);
        cpu.SetByte(enemy + 0x4C, 32);
        cpu.Put(hit + 4, [0x01A90301, 0x02980080]); // native draw capsule, radius 425, centres 128 and 664
        cpu.Handlers[0x8003CE94] = _ => 0;
        cpu.Handlers[0x8001B4B8] = _ => 0;
        cpu.Handlers[0x8001BA20] = _ => 800;

        uint[] Shot(int tick, uint x, uint y, uint z)
        {
            cpu.Put(enemy + 0x0C, [x, y, z]);
            cpu.SetWord(clock, (uint)tick);
            cpu.Call(labels["RescueConversationTravel"]);
            uint at = cpu.Regs[2];
            return [cpu.Word(at), cpu.Word(at + 4), cpu.Word(at + 8)];
        }

        const uint sparx = actor + 2 * 0x58;
        cpu.SetWord(Spyro2RescueCamera.SparxMoby, sparx);
        cpu.SetByte(sparx + 0x36, 0x78);
        cpu.SetByte(sparx + 0x4C, 16);
        cpu.SetByte(sparx + 0x4D, 2);
        cpu.SetWord(sparx + 0x0C, 5028);
        uint[] portrait = Shot(384, 5200, 6000, 1900);
        Check(7000 + (int)portrait[0] < 5600 && (int)portrait[1] < 0, "a clear portrait shows the dragon's face even when the incoming camera was behind him");
        Check(cpu.Byte(sparx + 0x4C) == 0 && cpu.Byte(sparx + 0x4D) == 2 && cpu.Word(sparx + 0x0C) == 5028,
            "the voiced camera masks Sparx's mesh and preserves his movement and render state");
        Check(Shot(392, 4200, 2580, 900).SequenceEqual(portrait), "an actor below the sightline does not move the camera");
        Check(Shot(400, 6930, 3000, 1800).SequenceEqual(portrait), "an actor behind the dragon does not steer its portrait");
        uint[] alternate = Shot(408, 4200, 2580, 2180);
        Check((int)alternate[1] > 0,
            "a lizard crossing the held portrait moves the camera to the other side");
        uint[] latest = Shot(416, 5300, 6000, 2050);
        Check(latest.SequenceEqual(alternate)
            && cpu.Word(clock) == 416 && cpu.Byte(enemy + 0x4C) == 32,
            "the rescued scene holds the new angle and leaves dialogue timing and actor visibility intact");
        cpu.SetByte(actor + 0x46, 0);
        uint[] turned = Shot(417, 5300, 6000, 2050);
        Check(7000 + (int)turned[0] > 5600, "the held portrait reframes immediately when the dragon turns");
        cpu.SetByte(actor + 0x46, 128);
        cpu.SetWord(labels["RescueVoiceData"], 0);
        cpu.SetByte(actor + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.FinishAt - 8);
        Shot(0, 5500, 6000, 1900);
        Check(cpu.Regs[2] != camera + 28,
            "a short adult rescue can keep a checked wide view through the closing poses without a speech owner");
        cpu.SetByte(Spyro2RescueCamera.FixedFlag, 2);
        cpu.Regs[4] = 1;
        cpu.Call(labels["RescueCameraTick"]);
        Check(cpu.Byte(sparx + 0x4C) == 16 && cpu.Word(camera) == 0 && cpu.Byte(Spyro2RescueCamera.FixedFlag) == 2,
            "another native camera takes over and Sparx immediately gets his original draw range back");
    }

    static void RescuePortrait()
    {
        const uint actor = 0x80180000, sparx = actor + 0x58, portraitModel = 0x80108000, adult = 0x80108100;
        const uint speech = 240379, speechMode = 0x8006831C, active = 0x80068348, pending = 0x8006835C, queue = 0x80012C58;
        const uint flag = Spyro2RescueCamera.FixedFlag, pose = Spyro2RescueCamera.FixedPose;
        const uint eye = Spyro2FlyIn.Camera + 0x2C, ray = 0x8003CE94, rayHit = 0x8006AB70;
        uint[] saved = [520, 530, 540, 12, 0];
        uint[] scratch = [.. Enumerable.Range(71, 14).Select(x => (uint)x)];
        var (words, labels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase, rescuePortrait: true);
        Check(labels["Count"] == Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase).Labels["Count"],
            "the compact portrait keeps the Guidebook's entry points");
        Cpu Start(bool blocked, bool originalScale = false)
        {
            var cpu = new Cpu();
            cpu.Put(Spyro2ObjectiveExe.TestBase, words);
            cpu.Put(pose, saved);
            cpu.Put(eye, new uint[] { 3000, 2000, 1700 });
            cpu.SetWord(eye + 0x1C, 57);
            cpu.Put(actor + 0x0C, new uint[] { 5000, 2000, 1500 });
            cpu.Put(Spyro2ObjectiveExe.Spyro, new uint[] { 4950, 2000, 1600 });
            cpu.Put(rayHit, scratch);
            cpu.Put(labels["RescueVoiceAddress"] + 8, new[] { speech, speech + 2676 });
            cpu.SetWord(Spyro2RescueCamera.SparxMoby, sparx);
            cpu.SetByte(sparx + 0x36, 0x78);
            cpu.SetByte(sparx + 0x4C, 16);
            cpu.SetWord(speechMode, 1);
            cpu.SetWord(Spyro2ObjectiveExe.ModelTable, portraitModel);
            cpu.SetWord(portraitModel + 0x40, adult);
            cpu.SetByte(adult, (byte)DragonRescueAppearance.DialogueFrameCount(DragonRescueAppearance.DialoguePoses[0]));
            cpu.SetByte(adult + 7, originalScale ? (byte)85 : (byte)26);
            cpu.Handlers[queue] = p => { p.SetWord(pending, p.Regs[4]); return 0; };
            cpu.Handlers[0x8001BA20] = _ => 2000;
            cpu.Handlers[Spyro2RescueCamera.WorldAngle] = p =>
            {
                int second = (int)p.Regs[5];
                if (p.Regs[6] == 0)
                    return (uint)(int)Math.Round(Math.Atan2(second, (int)p.Regs[4]) * 256 / Math.Tau) & 255;
                uint expectedRun = originalScale && second == 0 ? 3000u : 2000u;
                Check(p.Regs[4] == expectedRun && p.Regs[6] == 1, "portrait angles use the native 4,096th-turn scale");
                if (second == 0) return 29;
                Check(second == (originalScale ? -1110 : -410), "the pitch receives the focus's vertical difference after finding yaw");
                return 0;
            };
            cpu.Handlers[ray] = p =>
            {
                uint a = p.Regs[4], b = p.Regs[5];
                Check(p.Word(a) + p.Word(b) == (originalScale ? 7000u : 8000u), "line of sight connects the proposed camera and the dragon");
                p.Put(rayHit, new uint[14]);
                return blocked ? 1u : 0u;
            };
            cpu.Regs[4] = actor;
            cpu.Call(labels["RescueVoiceStart"]);
            cpu.SetWord(speechMode, 2);
            cpu.SetWord(pending, 0);
            cpu.Put(active, new[] { speech, speech + 200, speech + 2676, 31u });
            return cpu;
        }
        void Tick(Cpu cpu, uint playing = 1)
        {
            cpu.Regs[4] = playing;
            cpu.Call(labels["RescuePortraitTick"]);
        }
        bool Restored(Cpu cpu) => cpu.Byte(flag) == 0 &&
            Enumerable.Range(0, saved.Length).All(i => cpu.Word(pose + 4u * (uint)i) == saved[i]);

        var scene = Start(false);
        Tick(scene);
        uint opening = scene.Word(pose);
        Check(scene.Byte(flag) == 1 && opening is > 3000 and < 3500 && scene.Calls.Count(c => c.At == ray) == 2 &&
            Enumerable.Range(0, scratch.Length).All(i => scene.Word(rayHit + 4u * (uint)i) == scratch[i]),
            "the portrait eases into a clear view and restores all of the host's ray scratch");
        Check(scene.Byte(sparx + 0x4C) == 0, "the short voiced camera also leaves Sparx out of the shot");
        scene.SetWord(active + 4, speech + 600);
        Tick(scene);
        Check(scene.Word(pose) == 3500 && scene.Word(pose + 12) == 57 && (scene.Word(pose + 16) & 0xFFFF) == 29,
            "the cut moves toward the dragon, keeps the live roll, and writes the yaw in the native pose");
        Tick(scene, 0);
        Check(Restored(scene) && scene.Word(active + 8) == speech && scene.Byte(sparx + 0x4C) == 16,
            "a menu returns the camera, releases the scene's speech and restores Sparx's native draw range");

        var fullSize = Start(false, originalScale: true);
        Tick(fullSize);
        fullSize.SetWord(active + 4, speech + 600);
        Tick(fullSize);
        Check(fullSize.Word(pose) == 2000 && fullSize.Word(pose + 8) == 2130,
            "the compact camera pulls back and raises its eye to frame the original-size dragon");
        Tick(fullSize, 0);
        Check(Restored(fullSize), "the original-size portrait returns the host view");

        var other = Start(false);
        Tick(other);
        other.SetWord(pose, 8500);
        Tick(other);
        Tick(other, 0);
        Check(other.Word(pose) == 8500 && other.Byte(flag) == 1, "the compact portrait yields to another native view");

        var wall = Start(true);
        Tick(wall);
        Tick(wall);
        Check(Restored(wall) && wall.Calls.Count(c => c.At == ray) == 1 &&
            wall.Byte(actor + 0x48) == DragonRescueVoiceRuntime.State, "an obstructed portrait keeps playing the rescue with the gameplay camera");
    }

    static void ShortRescueCamera()
    {
        const uint actor = 0x80180000, eye = Spyro2FlyIn.Camera + 0x2C, mode = Spyro2FlyIn.Camera + 0x50;
        const uint flag = Spyro2RescueCamera.FixedFlag, pose = Spyro2RescueCamera.FixedPose;
        const uint ray = 0x8003CE94, rayHit = 0x8006AB70, length = 0x8001BA20;
        uint[] saved = [560, 240, 1800, 0x00110022, 0xCAFE1234];
        uint[] scratch = [.. Enumerable.Range(1, 14).Select(i => (uint)(123 * i))];
        var (words, labels) = Spyro2ObjectiveExe.Program(Placed, Spyro2ObjectiveExe.TestBase, hatchAudio: true, shortRescueCamera: true);
        var (_, ordinary) = Spyro2ObjectiveExe.Program(Placed, Spyro2ObjectiveExe.TestBase, hatchAudio: true);
        Check(new[] { "Count", "RightRow", "LeftRow", "WorldRow", "Percent", "Complete", "Mark" }
            .All(key => labels[key] == ordinary[key]), "the short rescue view leaves every Guidebook entry point in place");
        var autumn = Spyro2ObjectiveExe.Program(
            [new(9, 164, Spyro2ObjectiveKind.Dragon), new(9, 165, Spyro2ObjectiveKind.YotdEgg)],
            Spyro2ObjectiveExe.TestBase, hatchAudio: true, shortRescueCamera: true);
        Check(4 * autumn.Words.Length <= 4592,
            "the short rescue and hatch audio fit the available Autumn Plains overlay bytes");

        Cpu Scene(int blockedRay = 0)
        {
            var cpu = new Cpu();
            cpu.Put(Spyro2ObjectiveExe.TestBase, words);
            cpu.Put(pose, saved);
            cpu.Put(eye, new uint[] { 7000, 9000, 2700 });
            cpu.SetWord(eye + 0x1C, 17);
            cpu.Put(actor + 0x0C, new uint[] { 9000, 9000, 2000 });
            cpu.SetByte(actor + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.AppearAt);
            cpu.Put(Spyro2ObjectiveExe.Spyro, new uint[] { 8935, 9000, 2100 });
            cpu.Put(rayHit, scratch);
            cpu.Handlers[length] = p =>
            {
                Check(p.Word(p.Regs[4]) == 2000 && p.Word(p.Regs[4] + 4) == 0 && p.Regs[5] == 0, "the short view measures horizontal distance from the current eye");
                return 2000;
            };
            cpu.Handlers[Spyro2RescueCamera.WorldAngle] = p =>
            {
                Check(p.Regs[6] == 1, "the short view uses the native 4,096th-turn precision");
                Check(p.Regs[4] == 2000 && p.Regs[5] == 0, "the short view looks toward the statue");
                return 0;
            };
            int rayNumber = 0;
            cpu.Handlers[ray] = p =>
            {
                uint a = p.Regs[4], b = p.Regs[5];
                uint focus = rayNumber == 0 ? b : a, candidate = rayNumber == 0 ? a : b;
                Check(p.Word(focus) == 9000 && p.Word(focus + 8) == 3536 && p.Word(candidate) is >= 3432 and <= 3434,
                    "the camera tests both directions between its candidate and the adult's centre");
                p.Put(rayHit, new uint[14]);
                return ++rayNumber == blockedRay ? 1u : 0u;
            };
            return cpu;
        }
        void Start(Cpu cpu)
        {
            cpu.Regs[16] = actor;
            cpu.Call(labels["ShortRescueStart"]);
        }
        void Tick(Cpu cpu, uint playing = 1)
        {
            cpu.Regs[4] = playing;
            cpu.Call(labels["ShortRescueTick"]);
        }
        bool Restored(Cpu cpu) => cpu.Byte(flag) == 0 &&
            Enumerable.Range(0, saved.Length).All(i => cpu.Word(pose + 4u * (uint)i) == saved[i]);

        var clear = Scene();
        Start(clear);
        Check(clear.Byte(flag) == 1 && clear.Word(pose) is >= 3432 and <= 3434 && clear.Word(pose + 8) == 3856 &&
            clear.Word(pose + 12) == (37u << 16 | 17) && clear.Word(pose + 16) == 0xCAFE0000,
            "a clear short rescue uses the wide native view and preserves the pose's roll and padding");
        Check(clear.Calls.Count(c => c.At == ray) == 2 &&
            Enumerable.Range(0, scratch.Length).All(i => clear.Word(rayHit + 4u * (uint)i) == scratch[i]),
            "collision testing restores the host's entire ray result");
        clear.SetByte(flag, 0);
        Tick(clear);
        Check(clear.Byte(flag) == 1, "a chase-camera transition that leaves the submitted pose in place keeps the shot active");
        clear.SetByte(actor + 0x48, DragonRescueAppearance.State + DragonRescueAppearance.FinishAt);
        Tick(clear);
        Check(Restored(clear), "the short shot returns the entire fixed pose on the last rescue frame");

        foreach (int blockedRay in new[] { 1, 2 })
        {
            var wall = Scene(blockedRay);
            Start(wall);
            Check(Restored(wall) && wall.Calls.Count(c => c.At == ray) == blockedRay &&
                Enumerable.Range(0, scratch.Length).All(i => wall.Word(rayHit + 4u * (uint)i) == scratch[i]),
                "a wall hit in either direction leaves gameplay and the collision scratch intact");
        }
        var native = Scene();
        native.SetWord(mode, 2);
        Start(native);
        Check(Restored(native) && native.Calls.Count == 0, "a native special camera is left alone");
        foreach (bool differentFlag in new[] { false, true })
        {
            var takeover = Scene();
            Start(takeover);
            if (differentFlag) takeover.SetByte(flag, 3);
            else takeover.SetWord(pose + 4, 8100);
            Tick(takeover, 0);
            Check(takeover.Byte(flag) == (differentFlag ? 3 : 1) &&
                takeover.Word(pose + 4) == (differentFlag ? 9000u : 8100u), "a takeover keeps the replacement fixed view");
        }
        var apart = Scene();
        Start(apart);
        apart.SetWord(Spyro2ObjectiveExe.Spyro, 12000);
        Tick(apart);
        Check(Restored(apart), "walking away returns the gameplay camera immediately");
        var interrupted = Scene();
        Start(interrupted);
        Tick(interrupted, 0);
        Check(Restored(interrupted), "a native dialogue or an invalid object list returns the camera");
    }

    static void Kinds()
    {
        Check(Spyro2Objectives.DragonClass == 249 && Spyro2Objectives.EggClass == 250, "the objectives' Spyro 2 classes are 249 and 250");
        Check(Spyro2Spyro1Import.LastClass < Spyro2Objectives.DragonClass, "kinds brought from Spyro the Dragon never take the objectives' classes");
        Check(Spyro2Objectives.KindFor(0x0FA) == Spyro2Objectives.Dragon && Spyro2Objectives.KindFor(0x075) == Spyro2Objectives.Egg && Spyro2Objectives.KindFor(0x053) is null, "kinds by class");
        Check(Spyro2Objectives.Kinds.All(k => k.Role == Spyro2Spyro1Role.Objective), "both kinds are objectives");
        Check(Spyro2Objectives.ClassFor(Spyro2Objectives.Dragon) == 249 && Spyro2Objectives.ClassFor(Spyro2Objectives.Egg) == 250, "classes by kind");
        Check(Spyro2Objectives.KindOf(Spyro2Objectives.Egg) == Spyro2ObjectiveKind.YotdEgg && Spyro2Objectives.KindOf(Spyro2Objectives.Dragon) == Spyro2ObjectiveKind.Dragon, "kinds of kinds");
        Check(Spyro2Objectives.IsClass(249) && Spyro2Objectives.IsClass(250) && Spyro2Objectives.IsClass(248) && !Spyro2Objectives.IsClass(247), "IsClass (248: the placed talisman)");
        Check(Spyro2Spyro1Catalog.Find(0x0FA)?.Role == Spyro2Spyro1Role.Talker, "the plain dragon statue still talks (the objective is its own kind)");
        Check(Spyro2Objectives.Ledger(Spyro2ObjectiveKind.Dragon) == ObjectiveLedger.Dragon && Spyro2Objectives.Ledger(Spyro2ObjectiveKind.YotdEgg) == ObjectiveLedger.YotdEgg, "ledger kinds");
    }

    static void Ledger()
    {
        static ObjectiveCount C(ObjectiveKindInfo k, int f, int t) => new(k, f, t);
        Check(Spyro2Objectives.Weight(ObjectiveLedger.Gem) == 1 && Spyro2Objectives.Weight(ObjectiveLedger.Orb) == 200 && Spyro2Objectives.Weight(ObjectiveLedger.Talisman) == 500, "the game's weights");
        Check(Spyro2Objectives.Weight(ObjectiveLedger.Dragon) == 200 && Spyro2Objectives.Weight(ObjectiveLedger.YotdEgg) == 200, "a dragon or egg weighs an orb");
        // Glimmer as released: 400 gems, 3 orbs, the talisman.
        Check(Spyro2Objectives.LevelPercent([C(ObjectiveLedger.Gem, 400, 400), C(ObjectiveLedger.Orb, 3, 3), C(ObjectiveLedger.Talisman, 1, 1)]) == 100, "everything found is 100");
        Check(Spyro2Objectives.LevelPercent([C(ObjectiveLedger.Gem, 200, 400), C(ObjectiveLedger.Orb, 0, 3), C(ObjectiveLedger.Talisman, 0, 1)]) == 13, "the game's own numbers (200 of 1,500)");
        Check(Spyro2Objectives.LevelPercent([C(ObjectiveLedger.Gem, 1, 400), C(ObjectiveLedger.Orb, 0, 3), C(ObjectiveLedger.Talisman, 0, 1)]) == 1, "anything found is at least 1");
        Check(Spyro2Objectives.LevelPercent([C(ObjectiveLedger.Gem, 0, 400)]) == 0, "nothing found is 0");
        var full = new List<ObjectiveCount> { C(ObjectiveLedger.Gem, 400, 400), C(ObjectiveLedger.Orb, 3, 3), C(ObjectiveLedger.Talisman, 1, 1), C(ObjectiveLedger.Dragon, 2, 2), C(ObjectiveLedger.YotdEgg, 1, 1) };
        Check(Spyro2Objectives.LevelPercent(full) == 100, "with dragons and eggs, everything found is exactly 100");
        for (int k = 0; k < full.Count; k++)
        {
            var missing = full.Select((c, i) => i == k ? c with { Found = c.Found - 1 } : c).ToList();
            Check(Spyro2Objectives.LevelPercent(missing) < 100, $"one {full[k].Kind.Name} missing is under 100");
        }
        Check(Spyro2Objectives.LevelPercent([C(ObjectiveLedger.Gem, 400, 400), C(ObjectiveLedger.Orb, 3, 3), C(ObjectiveLedger.Talisman, 1, 1), C(ObjectiveLedger.Dragon, 0, 2)]) == 78, "two dragons left: 1,500 of 1,900 is 78");
        Check(ObjectiveLedger.Present([C(ObjectiveLedger.Talisman, 0, 1), C(ObjectiveLedger.Gem, 0, 400), C(ObjectiveLedger.Dragon, 0, 0)]).Select(c => c.Kind.Id).SequenceEqual(["gem", "talisman"]), "kinds absent stay off; the game's own first");
        bool threw = false;
        try { Spyro2Objectives.LevelPercent([C(ObjectiveLedger.Dragon, 3, 2)]); } catch (ArgumentException) { threw = true; }
        Check(threw, "more found than placed is refused");
    }

    // A release-like executable: zeros, with the words the code hooks into where the game has them.
    static byte[] Exe()
    {
        byte[] exe = new byte[Spyro2ObjectiveExe.Offset(0x80067000)];
        void Put(uint a, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Spyro2ObjectiveExe.Offset(a)), w);
        Put(Spyro2ObjectiveExe.PercentCall, 0x0C00F32D);
        Put(Spyro2ObjectiveExe.LevelRightEnd, 0x03E00008);
        Put(Spyro2ObjectiveExe.LevelLeftEnd, 0x03E00008);
        Put(Spyro2ObjectiveExe.WorldReturnCall, 0x0C01388E);
        Put(Spyro2HatchPrompt.DrawMoby, Spyro2HatchPrompt.ClearVisibility);
        Put(Spyro2HatchPrompt.DrawMoby + 4, Spyro2HatchPrompt.ReadBounds);
        Put(Spyro2ObjectiveExe.GamePercentFunction, 0x27BDFFF8); Put(Spyro2ObjectiveExe.GamePercentFunction + 4, 0x00803021);
        Put(Spyro2ObjectiveExe.GamePercentFunction + 4 * Spyro2ObjectiveExe.GamePercentWords - 8, 0x03E00008);
        // The "Complete!" banner's start as the release has it.
        uint[] complete = [0xACA20000, 0x3C018006, 0xAC2076CC, 0x3C018006, 0xAC2076D0, 0x080147D9];
        for (int i = 0; i < complete.Length; i++) Put(Spyro2ObjectiveExe.CompleteStart + 4u * (uint)i, complete[i]);
        return exe;
    }

    static readonly Spyro2ObjectivePlaced[] Placed =
    [
        new(1, 218, Spyro2ObjectiveKind.Dragon), new(1, 219, Spyro2ObjectiveKind.YotdEgg), new(1, 220, Spyro2ObjectiveKind.Dragon),
        new(0, 200, Spyro2ObjectiveKind.YotdEgg), new(0, 201, Spyro2ObjectiveKind.YotdEgg), new(0, 202, Spyro2ObjectiveKind.Dragon),
        new(28, 255, Spyro2ObjectiveKind.YotdEgg),
    ];

    static void Patching()
    {
        byte[] exe = Exe();
        Check(ReferenceEquals(Spyro2ObjectiveExe.Patch(exe, []), exe), "no objectives: the executable as it was");
        Check(Spyro2ObjectiveExe.Refusal(exe, Placed) is null, "fits");
        byte[] patched = Spyro2ObjectiveExe.Patch(exe, Placed);
        Check(!ReferenceEquals(patched, exe) && BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Spyro2ObjectiveExe.Offset(Spyro2ObjectiveExe.GamePercentFunction))) == 0x27BDFFF8, "the source is not changed");
        var (words, labels) = Spyro2ObjectiveExe.Program([.. Placed], Spyro2ObjectiveExe.TestBase);
        uint mainBytes = labels["HatchCollectorYaw"] - Spyro2ObjectiveExe.TestBase;
        Check(mainBytes <= 3600, $"the main program and table remain small ({mainBytes} bytes)");
        var (tramp, tl) = Spyro2ObjectiveExe.Trampolines();
        Check(tramp.Length <= Spyro2ObjectiveExe.GamePercentWords && Enumerable.Range(0, Spyro2ObjectiveExe.GamePercentWords).All(i => W(patched, Spyro2ObjectiveExe.GamePercentFunction + 4u * (uint)i) == (i < tramp.Length ? tramp[i] : 0)), "the trampolines take the game's percentage function's place");
        var (most, _) = Spyro2ObjectiveExe.Program([.. Enumerable.Range(0, Spyro2ObjectiveExe.MaxObjectives).Select(i => new Spyro2ObjectivePlaced(i % 29, i / 29 + 100, (Spyro2ObjectiveKind)(i % 2)))], Spyro2ObjectiveExe.TestBase);
        Check(Spyro2ObjectiveExe.OverlayBytes([.. Enumerable.Range(0, Spyro2ObjectiveExe.MaxObjectives).Select(i => new Spyro2ObjectivePlaced(i % 29, i / 29 + 100, (Spyro2ObjectiveKind)(i % 2)))]) <= 4096, $"with the most objectives too ({most.Length * 4} bytes in every level: two of the disc's sectors)");
        static uint W(byte[] b, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(Spyro2ObjectiveExe.Offset(a)));
        Check(W(patched, Spyro2ObjectiveExe.PercentCall) == (0x0C000000u | (tl["TPercent"] >> 2 & 0x3FFFFFF)), "the contents list asks the editor's percentage");
        Check(W(patched, Spyro2ObjectiveExe.LevelRightEnd) == (0x08000000u | (tl["TRightRow"] >> 2 & 0x3FFFFFF)), "the level page's right half ends in its row");
        Check(W(patched, Spyro2ObjectiveExe.LevelLeftEnd) == (0x08000000u | (tl["TLeftRow"] >> 2 & 0x3FFFFFF)), "the level page's left half ends in its row");
        Check(W(patched, Spyro2ObjectiveExe.WorldReturnCall) == (0x0C000000u | (tl["TWorldRow"] >> 2 & 0x3FFFFFF)), "the world page's Return is followed by the totals");
        Check(Spyro2ObjectiveExe.Refusal(patched, Placed) is not null, "an executable already patched is refused");
        Check(Spyro2ObjectiveExe.Refusal(exe, [new(1, 256, Spyro2ObjectiveKind.Dragon)]) is not null, "bit 256 is refused (the game saves 256 a level)");
        Check(Spyro2ObjectiveExe.Refusal(exe, [new(1, 5, Spyro2ObjectiveKind.Dragon), new(1, 5, Spyro2ObjectiveKind.YotdEgg)]) is not null, "two sharing a bit are refused");
        Check(Spyro2ObjectiveExe.Refusal(exe, [.. Enumerable.Range(0, 181).Select(i => new Spyro2ObjectivePlaced(1, 10, 0))]) is not null, "more than 180 are refused");
        byte[] other = (byte[])exe.Clone(); other[Spyro2ObjectiveExe.Offset(Spyro2ObjectiveExe.PercentCall)] ^= 1;
        Check(Spyro2ObjectiveExe.Refusal(other, Placed) is not null, "an executable that is not the release's is refused");
        bool threw = false;
        try { Spyro2ObjectiveExe.Patch(other, Placed); } catch (InvalidDataException) { threw = true; }
        Check(threw, "Patch refuses it too");
    }

    static Cpu Load(byte[] patched, IReadOnlyList<Spyro2ObjectivePlaced>? placed = null)
    {
        var cpu = new Cpu();
        cpu.Put(Spyro2ObjectiveExe.TestBase, Spyro2ObjectiveExe.Program(placed ?? Placed, Spyro2ObjectiveExe.TestBase).Words);
        cpu.Put(Spyro2ObjectiveExe.GamePercentFunction, patched.AsSpan(Spyro2ObjectiveExe.Offset(Spyro2ObjectiveExe.GamePercentFunction), 4 * Spyro2ObjectiveExe.GamePercentWords));
        cpu.SetWord(Spyro2ObjectiveExe.Pointer, Spyro2ObjectiveExe.TestBase);
        foreach (uint f in new[] { Spyro2ObjectiveExe.DrawText, Spyro2ObjectiveExe.DrawElement, Spyro2ObjectiveExe.PlaySound, Spyro2ObjectiveExe.AddPrimitive, 0x80070000u, 0x80071000u }) cpu.Stubs[f] = null;
        return cpu;
    }

    static void SetBit(Cpu cpu, int level, int index)
    {
        uint a = Spyro2ObjectiveExe.Bits + 32u * (uint)level + 4u * (uint)(index >> 5);
        cpu.SetWord(a, cpu.Word(a) | 1u << (index & 31));
    }

    static void Counting()
    {
        var cpu = Load(Spyro2ObjectiveExe.Patch(Exe(), Placed));
        var labels = Spyro2ObjectiveExe.Program([.. Placed], Spyro2ObjectiveExe.TestBase).Labels;
        SetBit(cpu, 1, 218); SetBit(cpu, 0, 201); SetBit(cpu, 28, 255); SetBit(cpu, 1, 5);
        (uint, uint) Count(int level, int kind) { cpu.Regs[4] = (uint)level; cpu.Regs[5] = (uint)kind; cpu.Call(labels["Count"]); return (cpu.Regs[2], cpu.Regs[3]); }
        Check(Count(1, 0) == (1, 2), "Glimmer: 1 of 2 dragons");
        Check(Count(1, 1) == (0, 1), "Glimmer: 0 of 1 egg");
        Check(Count(0, 1) == (1, 2), "Summer Forest: 1 of 2 eggs");
        Check(Count(0, 0) == (0, 1), "Summer Forest: 0 of 1 dragon");
        Check(Count(28, 1) == (1, 1), "object 255 counts");
        Check(Count(5, 0) == (0, 0), "a level without any");
        Check(Count(-1, 0) == (1, 3), "the whole game: 1 of 3 dragons");
        Check(Count(-1, 1) == (2, 4), "the whole game: 2 of 4 eggs");
    }

    static void Percent()
    {
        var labels = Spyro2ObjectiveExe.Program([.. Placed], Spyro2ObjectiveExe.TestBase).Labels;
        byte[] patched = Spyro2ObjectiveExe.Patch(Exe(), Placed);
        var rng = new Random(20261122);
        for (int round = 0; round < 60; round++)
        {
            var cpu = Load(patched);
            int level = round % 3 == 0 ? 1 : round % 3 == 1 ? 0 : 28;
            int gemHundreds = rng.Next(0, 5), gems = rng.Next(0, gemHundreds * 100 + 1), orbs = rng.Next(0, 5), orbBits = rng.Next(0, 16) & ((1 << orbs) - 1);
            int kind = level == 1 ? 11 : level == 0 ? 10 : 66, talisman = rng.Next(0, 2);
            cpu.SetWord(Spyro2ObjectiveExe.LevelGems + 4u * (uint)level, (uint)gems);
            cpu.SetByte(Spyro2ObjectiveExe.GemHundreds + (uint)level, (byte)gemHundreds);
            cpu.SetByte(Spyro2ObjectiveExe.OrbCounts + (uint)level, (byte)orbs);
            cpu.SetByte(Spyro2ObjectiveExe.OrbBits + (uint)level, (byte)orbBits);
            cpu.SetByte(Spyro2ObjectiveExe.LevelKinds + (uint)level, (byte)kind);
            cpu.SetByte(Spyro2ObjectiveExe.Talismans + (uint)level, (byte)talisman);
            var mine = Placed.Where(p => p.Level == level).ToList();
            int foundDragons = 0, foundEggs = 0;
            foreach (var p in mine) if (rng.Next(2) == 1) { SetBit(cpu, level, p.Bit); if (p.Kind == Spyro2ObjectiveKind.Dragon) foundDragons++; else foundEggs++; }
            cpu.Regs[4] = (uint)level;
            cpu.Call(round % 2 == 0 ? labels["Percent"] : Spyro2ObjectiveExe.Trampolines().Labels["TPercent"]);
            Check(cpu.Word(Spyro2ObjectiveExe.LevelGems + 4u * (uint)level) == gems && cpu.Byte(Spyro2ObjectiveExe.GemHundreds + (uint)level) == gemHundreds, $"round {round}: the level's gems and total are untouched");
            // The game's rule: the talisman counts where the level's kind % 10 is 1-4 below level 21, or is 6.
            int k = kind % 10;
            bool hasTalisman = (k is >= 1 and <= 4 && level < 21) || k == 6;
            var counts = new List<ObjectiveCount>
            {
                new(ObjectiveLedger.Gem, gems, gemHundreds * 100), new(ObjectiveLedger.Orb, System.Numerics.BitOperations.PopCount((uint)orbBits), orbs),
                new(ObjectiveLedger.Talisman, hasTalisman ? talisman : 0, hasTalisman ? 1 : 0),
                new(ObjectiveLedger.Dragon, foundDragons, mine.Count(p => p.Kind == Spyro2ObjectiveKind.Dragon)),
                new(ObjectiveLedger.YotdEgg, foundEggs, mine.Count(p => p.Kind == Spyro2ObjectiveKind.YotdEgg)),
            };
            Check((int)cpu.Regs[2] == Spyro2Objectives.LevelPercent(counts), $"round {round}: the game's percentage {cpu.Regs[2]} = the editor's {Spyro2Objectives.LevelPercent(counts)}");
        }
        {
            // A level without objectives: the game's own formula exactly (Glimmer-like: 250 gems of 400, 1 orb of 3, no talisman).
            var cpu = Load(patched);
            cpu.SetWord(Spyro2ObjectiveExe.LevelGems + 4 * 7, 250); cpu.SetByte(Spyro2ObjectiveExe.GemHundreds + 7, 4); cpu.SetByte(Spyro2ObjectiveExe.OrbCounts + 7, 3);
            cpu.SetByte(Spyro2ObjectiveExe.OrbBits + 7, 2); cpu.SetByte(Spyro2ObjectiveExe.LevelKinds + 7, 25);
            cpu.Regs[4] = 7;
            cpu.Call(labels["Percent"]);
            Check(cpu.Regs[2] == GamePercent(cpu) && cpu.Regs[2] == 450 * 100 / 1000, "a level without objectives: the game's own percentage (45)");
            // With no program's address kept the trampolines do what the game did.
            cpu.SetWord(Spyro2ObjectiveExe.Pointer, 0);
            var t = Spyro2ObjectiveExe.Trampolines().Labels;
            cpu.Regs[2] = 99; cpu.Regs[4] = 7; cpu.Call(t["TPercent"]);
            Check(cpu.Regs[2] == 0, "no program yet: the percentage is 0");
            cpu.Calls.Clear(); cpu.CallTexts.Clear(); cpu.Call(t["TRightRow"]); cpu.Call(t["TLeftRow"]);
            Check(cpu.Calls.Count == 0, "no program yet: the level page draws no row");
            cpu.Regs[4] = 92; cpu.Regs[5] = 202; cpu.Regs[6] = 4; cpu.Call(t["TWorldRow"]);
            Check(cpu.Calls.Count == 1 && cpu.Calls[0] is { At: Spyro2ObjectiveExe.DrawElement, A0: 92, A1: 202, A2: 4 }, "no program yet: the world page's Return is drawn as the game did");
        }
    }

    /// <summary>The level's "Complete!" banner: where the game starts it (the level's gems, orbs and talisman all had), the
    /// editor's check lets it start only when the level's dragons and eggs are all found too; a level without any starts it
    /// as the game did; before the level's own program has kept its address (its first frame) the banner waits.</summary>
    static void Banner()
    {
        byte[] patched = Spyro2ObjectiveExe.Patch(Exe(), Placed);
        var t = Spyro2ObjectiveExe.Trampolines().Labels;
        static uint W(byte[] b, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(Spyro2ObjectiveExe.Offset(a)));
        Check(W(patched, Spyro2ObjectiveExe.CompleteStart) == (0x08000000u | (t["TComplete"] >> 2 & 0x3FFFFFF)), "the banner's start goes through the editor's check");
        Check(W(patched, Spyro2ObjectiveExe.CompleteStart + 4) == 0x3C018006 && W(patched, Spyro2ObjectiveExe.CompleteStart + 20) == 0x080147D9, "the rest of the game's words stay");
        const uint timer = Spyro2ObjectiveExe.CompleteTimer, wordA = Spyro2ObjectiveExe.CompleteWordA, wordB = Spyro2ObjectiveExe.CompleteWordB;
        bool Start(Cpu cpu, int level)
        {
            cpu.SetWord(timer, 0); cpu.SetWord(wordA, 77); cpu.SetWord(wordB, 88);
            cpu.Regs[2] = 1; cpu.Regs[4] = (uint)level; cpu.Regs[5] = timer; cpu.Calls.Clear();
            cpu.Call(t["TComplete"]);
            Check(cpu.Calls.Count == 1 && cpu.Calls[0].At == Spyro2ObjectiveExe.CompleteAfter && cpu.Regs[29] == Cpu.Stack, $"level {level}: the game goes on where it did, its stack as it was");
            bool started = cpu.Word(timer) == 1;
            Check(started ? cpu.Word(wordA) == 0 && cpu.Word(wordB) == 0 : cpu.Word(timer) == 0 && cpu.Word(wordA) == 77 && cpu.Word(wordB) == 88, $"level {level}: the banner starts whole or not at all");
            return started;
        }
        var cpu = Load(patched);
        cpu.Stubs[Spyro2ObjectiveExe.CompleteAfter] = null;
        Check(!Start(cpu, 1), "Glimmer with none of its 2 dragons and egg found: no banner");
        SetBit(cpu, 1, 218);
        Check(!Start(cpu, 1), "one dragon found: no banner");
        SetBit(cpu, 1, 220);
        Check(!Start(cpu, 1), "both dragons but not the egg: no banner");
        SetBit(cpu, 1, 219);
        Check(Start(cpu, 1), "every dragon and egg found: the banner");
        Check(Start(cpu, 7), "a level with no dragons or eggs: the banner as the game had it");
        Check(!Start(cpu, 0), "Summer Forest with its egg and dragon not found: no banner");
        SetBit(cpu, 0, 200); SetBit(cpu, 0, 201); SetBit(cpu, 0, 202);
        Check(Start(cpu, 0), "Summer Forest with all found: the banner");
        // A placed talisman counts by its own byte (the game's own test), not as a dragon or egg.
        List<Spyro2ObjectivePlaced> withTalisman = [new(5, 0, Spyro2ObjectiveKind.Talisman), new(5, 30, Spyro2ObjectiveKind.YotdEgg)];
        var tal = new Cpu();
        tal.Put(Spyro2ObjectiveExe.TestBase, Spyro2ObjectiveExe.Program(withTalisman, Spyro2ObjectiveExe.TestBase).Words);
        tal.Put(Spyro2ObjectiveExe.GamePercentFunction, Spyro2ObjectiveExe.Patch(Exe(), withTalisman).AsSpan(Spyro2ObjectiveExe.Offset(Spyro2ObjectiveExe.GamePercentFunction), 4 * Spyro2ObjectiveExe.GamePercentWords));
        tal.SetWord(Spyro2ObjectiveExe.Pointer, Spyro2ObjectiveExe.TestBase);
        tal.Stubs[Spyro2ObjectiveExe.CompleteAfter] = null;
        Check(!Start(tal, 5), "a level with a placed talisman and its egg not found: no banner");
        SetBit(tal, 5, 30);
        Check(Start(tal, 5), "its egg found: the banner (the talisman is the game's own test)");
        // The level's first frame: the address kept is another level's (or none yet): the banner waits.
        uint kept = cpu.Word(Spyro2ObjectiveExe.Pointer);
        cpu.SetWord(Spyro2ObjectiveExe.Pointer, kept + 0x40);
        Check(!Start(cpu, 7), "an address that is not the level's program: the banner waits a frame");
        cpu.SetWord(Spyro2ObjectiveExe.Pointer, 0);
        Check(!Start(cpu, 7), "no program yet: the banner waits a frame");
        cpu.SetWord(Spyro2ObjectiveExe.Pointer, kept);
        Check(Start(cpu, 7), "the level's own program again: the banner");
    }

    /// <summary>A crowded level: a picture at half its size (every other texel across and down, colour numbers kept), a
    /// dragon or egg simpler (few triangles, one colour each), the memory kept for the dragons and eggs' code.</summary>
    static void Crowded()
    {
        // A 4-bit picture 8 texels across (2 halfwords), 4 rows, at page x 64: texel (u, v) = (u + 3 v) & 15.
        byte[] vram = new byte[Spyro2TextureSpace.Side * Spyro2TextureSpace.Side * 2];
        void Put(int u, int v, int t) { int o = (v * Spyro2TextureSpace.Side + 64 + u / 4) * 2; ushort h = BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan(o)); BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan(o), (ushort)(h | t << (u % 4 * 4))); }
        for (int v = 0; v < 4; v++) for (int u = 0; u < 8; u++) Put(u, v, (u + 3 * v) & 15);
        byte[] half = Spyro.Editor.Core.Spyro2.Spyro2Spyro1Convert.Shrink(vram, 64, 0, 0, 0, 8, 4, 4, 2, (200, 300));
        int T(byte[] b, int x, int y, int u) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan((y * Spyro2TextureSpace.Side + x + u / 4) * 2)) >> (u % 4 * 4) & 15;
        Check(Enumerable.Range(0, 2).All(j => Enumerable.Range(0, 4).All(i => T(half, 200, 300 + j, i) == ((2 * i + 3 * 2 * j) & 15))), "a picture at half its size: every other texel across and down, at its new place");
        Check(Spyro.Editor.Core.Spyro2.Spyro2Spyro1Convert.Shrunk(8, 2, 4) == 1 && Spyro.Editor.Core.Spyro2.Spyro2Spyro1Convert.Shrunk(40 * 4, 2, 4) == 20, "half the halfwords across");
        const int paletteY = 20;
        for (int i = 1; i < 16; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(vram.AsSpan((paletteY * Spyro2TextureSpace.Side + i) * 2), (ushort)(0x8000 | i * 31));
        byte[] direct = Spyro2Spyro1Convert.Shrink(vram, 64, 0, 0, 0, 8, 4, 4, 2, (200, 300), (0, paletteY));
        Check(Enumerable.Range(0, 2).All(j => Enumerable.Range(0, 4).All(i =>
        {
            int index = 2 * i + 6 * j;
            int offset = ((300 + j) * Spyro2TextureSpace.Side + 200 + i) * 2;
            ushort texel = BinaryPrimitives.ReadUInt16LittleEndian(direct.AsSpan(offset));
            return texel == (index == 0 ? 0 : 0x8000 | index * 31);
        })), "direct-colour shrink resolves the source palette and preserves transparency and the colour high bit");
        // A ball of 192 triangles made simpler.
        List<(int, int, int)> verts = [];
        for (int r = 0; r <= 8; r++) for (int c = 0; c < 12; c++)
        {
            double th = Math.PI * r / 8, ph = 2 * Math.PI * c / 12;
            verts.Add(((int)(200 * Math.Sin(th) * Math.Cos(ph)), (int)(200 * Math.Sin(th) * Math.Sin(ph)), (int)(300 * Math.Cos(th))));
        }
        List<Spyro1Face> faces = [];
        Spyro1Corner C(int i, byte k) => new(i, k, (byte)(255 - k), 64, 0, 0);
        for (int r = 0; r < 8; r++) for (int c = 0; c < 12; c++)
        {
            int a = r * 12 + c, b = r * 12 + (c + 1) % 12, d = a + 12, e = b + 12;
            faces.Add(new([C(a, 10), C(b, 20), C(d, 30)], false, false, 0, 0));
            faces.Add(new([C(b, 40), C(e, 50), C(d, 60)], false, false, 0, 0));
        }
        var ball = new Spyro1Model([new([verts.ToArray()], [-1], 0, faces)], new byte[16], null, true);
        var simpler = Spyro.Editor.Core.Spyro2.Spyro2Spyro1Convert.Simpler(ball, 40);
        var sf = simpler.Animations[0].Faces;
        Check(simpler.Animations.Count == 1 && simpler.Animations[0].Frames.Count == 1 && sf.Count is > 8 and <= 40, $"a ball of {faces.Count} triangles made simpler: {sf.Count}");
        Check(sf.All(f => f.Corners.Length == 3 && f.Corners.Select(k => k.Vertex).Distinct().Count() == 3 && f.Corners.All(k => k.Vertex < simpler.Animations[0].Frames[0].Length)), "every simpler triangle has three vertices of its frame");
        Check(sf.All(f => f.Corners.All(k => k.R == f.Corners[0].R && k.G == f.Corners[0].G && k.B == f.Corners[0].B) && !f.Textured), "one colour a face, no pictures");
        int Height((int X, int Y, int Z)[] fr) => fr.Max(v => v.Z) - fr.Min(v => v.Z);
        Check(Height(simpler.Animations[0].Frames[0]) > Height(verts.ToArray()) * 2 / 3, "its size and shape kept");

        var art = ball.Animations[0] with
        {
            Frames = [verts.ToArray(), [.. verts.Select(v => (v.Item1 + v.Item3 / 8, v.Item2, v.Item3))]],
            FrameSounds = [-1, -1],
            Faces = [.. faces.Select(face => face with
            {
                Textured = true, Page = 9, Clut = 0x3421,
                Corners = [.. face.Corners.Select(corner => corner with { U = (byte)corner.Vertex, V = corner.R })],
            })],
        };
        var reduced = Spyro2Spyro1Convert.Simpler(ball with { Animations = [art] }, 40, keepMotion: true).Animations[0];
        Check(reduced.Frames.Count == 2 && reduced.Faces.Count is > 8 and <= 40
            && reduced.Faces.All(face => face is { Textured: true, Page: 9, Clut: 0x3421 }
                && face.Corners.All(corner => corner.V == corner.R && corner.U < verts.Count)),
            "a reduced animated mesh retains the surviving faces' original material and UVs along with both poses");
        Check(Spyro2Spyro1Import.ObjectivesReserve == 4096 && Spyro2Spyro1Import.ObjectivesReserve >= Spyro2ObjectiveExe.OverlayBytes(Spyro2GameCode.Placeholders(Spyro2ObjectiveExe.MaxObjectives)),
            "the memory kept for the dragons and eggs' code is what it takes in a level (two sectors)");
        Check(Enumerable.Range(1, Spyro2Spyro1Import.LeanSteps - 1).All(k => Spyro2Spyro1Import.LeanTriangles(Spyro2Objectives.Dragon, k) > Spyro2Spyro1Import.LeanTriangles(Spyro2Objectives.Dragon, k + 1)
            && Spyro2Spyro1Import.LeanTriangles(Spyro2Objectives.Egg, k) > Spyro2Spyro1Import.LeanTriangles(Spyro2Objectives.Egg, k + 1)), "each simpler step keeps fewer triangles");
        Check(new[] { Spyro2Spyro1Import.DragonShapes, Spyro2Spyro1Import.EggShapes }.All(shapes => shapes[0].Pictures && shapes.Zip(shapes.Skip(1)).All(p => p.First.Worth > p.Second.Worth && !p.Second.Pictures))
            && Spyro2Spyro1Import.DragonShapes[^1].Worth == Spyro2Spyro1Import.WorthNow(egg: false, 28) && Spyro2Spyro1Import.EggShapes[^1].Worth > Spyro2Spyro1Import.WorthNow(egg: true, 17),
            "the dragon's and the egg's shapes go from the whole one down to what the tightest levels had");
        // An egg of a tip, five rings of six corners and a tip, each face in a colour of its own.
        List<(int X, int Y, int Z)> shell = [(0, 0, -120)];
        foreach (var (z, r) in new[] { (-100, 40), (-60, 80), (0, 100), (50, 80), (90, 40) })
            for (int side = 0; side < 6; side++) shell.Add(((int)Math.Round(r * Math.Cos(side * Math.PI / 3)), (int)Math.Round(r * Math.Sin(side * Math.PI / 3)), z + side % 2));
        shell.Add((0, 0, 110));
        List<Spyro1Face> scales = [];
        void Scale(int a, int b, int c) { byte shade = (byte)(60 + 3 * scales.Count % 150); scales.Add(new([new(a, shade, 90, 200, 0, 0), new(b, shade, 90, 200, 0, 0), new(c, shade, 90, 200, 0, 0)], false, false, 0, 0)); }
        for (int side = 0; side < 6; side++)
        {
            int next = (side + 1) % 6;
            Scale(0, 1 + side, 1 + next); Scale(31, 25 + next, 25 + side);
            for (int ring = 0; ring < 4; ring++) { int p = 1 + 6 * ring + side, q = 1 + 6 * ring + next; Scale(p, p + 6, q); Scale(q, p + 6, q + 6); }
        }
        var whole = new Spyro1Model([new([[.. shell]], [-1], 64, scales)], [], null, false);
        var three = EggMesh.WithRings(whole, [0, 2, 4])?.Animations[0];
        Check(three is { VertexCount: 20, Faces.Count: 36 }
            && three.Faces.SelectMany(f => f.Corners).GroupBy(c => c.Vertex).All(g => g.Select(c => (c.R, c.G, c.B)).Distinct().Count() == 1)
            && three.Faces.SelectMany(f => Enumerable.Range(0, 3).Select(i => (f.Corners[i].Vertex, f.Corners[(i + 1) % 3].Vertex))) is var sides
            && sides.Distinct().Count() == 108 && sides.All(e => sides.Contains((e.Item2, e.Item1))),
            "an egg of fewer rings is still closed all round, with one colour at each corner");
        var five = EggMesh.WithSides(whole, [0, 2, 4], 5)?.Animations[0];
        double Way(Spyro1Animation a, Spyro1Face f)
        {
            var (p, q, t) = (a.Frames[0][f.Corners[0].Vertex], a.Frames[0][f.Corners[1].Vertex], a.Frames[0][f.Corners[2].Vertex]);
            var (u, v) = ((X: q.X - p.X, Y: q.Y - p.Y, Z: q.Z - p.Z), (X: t.X - p.X, Y: t.Y - p.Y, Z: t.Z - p.Z));
            return (u.Y * v.Z - u.Z * v.Y) * (double)p.X + (u.Z * v.X - u.X * v.Z) * (double)p.Y + (u.X * v.Y - u.Y * v.X) * (double)p.Z;
        }
        Check(five is { VertexCount: 17, Faces.Count: 30 } && five.Faces.SelectMany(f => Enumerable.Range(0, 3).Select(i => (f.Corners[i].Vertex, f.Corners[(i + 1) % 3].Vertex))) is var edges
            && edges.Distinct().Count() == 90 && edges.All(e => edges.Contains((e.Item2, e.Item1)))
            && five.Faces.All(f => Way(five, f) > 0 == Way(whole.Animations[0], scales[0]) > 0)
            && five.Frames[0].Skip(6).Take(5).All(v => Math.Abs(Math.Sqrt(v.X * v.X + v.Y * v.Y) - 100) < 3), "an egg of fewer sides is closed, faces out and is as wide as before");
        Check(EggMesh.WithRings(whole)?.Animations[0] is { VertexCount: 32, Faces.Count: 60 } && EggMesh.WithRings(whole, [0, 5]) == null
            && EggMesh.WithRings(whole with { Animations = [whole.Animations[0] with { Frames = [[.. shell.Take(31), (5, 5, 91)]] }] }) == null,
            "an egg that is not made of rings, or of fewer, is left to the other way of making it simpler");
    }

    /// <summary>The game's level percentage (0x8003CCB4) worked out from memory as the game does it.</summary>
    static uint GamePercent(Cpu cpu)
    {
        uint l = cpu.Regs[4];
        long found = (int)cpu.Word(Spyro2ObjectiveExe.LevelGems + 4 * l), total = cpu.Byte(Spyro2ObjectiveExe.GemHundreds + l) * 100;
        int orbs = cpu.Byte(Spyro2ObjectiveExe.OrbCounts + l), bits = cpu.Byte(Spyro2ObjectiveExe.OrbBits + l);
        for (int i = 0; i < orbs; i++) if ((bits >> i & 1) != 0) found += 200;
        total += 200 * orbs;
        int k = cpu.Byte(Spyro2ObjectiveExe.LevelKinds + l) % 10;
        if ((k is >= 1 and <= 4 && l < 21) || k == 6) { total += 500; if (cpu.Byte(Spyro2ObjectiveExe.Talismans + l) != 0) found += 500; }
        long pct = found * 100 / total;
        return (uint)(pct == 0 && found != 0 ? 1 : pct);
    }

    static void Rows()
    {
        const uint frame = 0x80140000;
        var labels = Spyro2ObjectiveExe.Program([.. Placed], Spyro2ObjectiveExe.TestBase).Labels;
        byte[] patched = Spyro2ObjectiveExe.Patch(Exe(), Placed);
        var cpu = Load(patched);
        SetBit(cpu, 1, 218); SetBit(cpu, 0, 201);
        const int step = Spyro2ObjectiveExe.RowStep, left = Spyro2ObjectiveExe.LeftMiddle, right = Spyro2ObjectiveExe.RightMiddle;
        // A row: each kind's picture (its place on the page and on the sheet) with its count beside it.
        string Draw(Cpu c, Action call, bool room = true)
        {
            c.Calls.Clear(); c.CallTexts.Clear();
            c.SetWord(Spyro2FlyIn.PrimitivePointer, frame); c.SetWord(Spyro2FlyIn.PrimitivePointer + 4, frame + (room ? 4096u : 39u));
            call();
            return GuidebookRow.Read(c.Calls.Select((k, i) => (k.At, k.A0, (int)k.A1, (int)k.A2, c.CallTexts[i])), c.Word, c.Word(Spyro2FlyIn.PrimitivePointer), frame,
                Spyro2ObjectiveExe.AddPrimitive, Spyro2ObjectiveExe.DrawText, Spyro2ObjectiveExe.NumberY, Spyro2ObjectiveExe.SmallNumberY);
        }
        string Rows(int level, int middle, int y) => Draw(cpu, () =>
        {
            (cpu.Regs[4], cpu.Regs[5], cpu.Regs[6], cpu.Regs[7]) = ((uint)level, (uint)middle, (uint)y, 0);
            cpu.Call(labels["Rows"]);
        });
        var level0 = Spyro2ObjectiveExe.LevelPictures; var whole = Spyro2ObjectiveExe.WorldPictures;
        Check(Rows(1, 150, 60) == GuidebookRow.Text(level0, 150 - step, 60, step, "1/2", "0/1"), "Glimmer's row: " + Rows(1, 150, 60));
        Check(Rows(28, 150, 60) == GuidebookRow.Text(level0, 150 - step / 2, 60, step, null, "0/1"), "one kind alone stands in the middle: " + Rows(28, 150, 60));
        Check(Rows(5, 150, 60) == "", "a level without any has no row");
        Check(Rows(-1, 150, 60) == GuidebookRow.Text(whole, 150 - step, 60, step, "1/3", "1/4"), "the whole game's row, from the world page's own sheet: " + Rows(-1, 150, 60));
        Check(cpu.Calls.Where(c => c.At == Spyro2ObjectiveExe.DrawText).All(c => c.A3 == Spyro2ObjectiveExe.TextColour && c.Arg5 == 0), "the counts are in the Guidebook's small font and colour");
        string bare = Draw(cpu, () => { (cpu.Regs[4], cpu.Regs[5], cpu.Regs[6], cpu.Regs[7]) = (1, 150, 60, 0); cpu.Call(labels["Rows"]); }, room: false);
        Check(bare == $"{150 - step + GuidebookIcons.NumberX},{60 + Spyro2ObjectiveExe.NumberY}:1/2 {150 + GuidebookIcons.NumberX},{60 + Spyro2ObjectiveExe.NumberY}:0/1", "a frame without room for the pictures keeps the counts: " + bare);

        // Glimmer (3 orbs): its row goes after its orbs on the right.
        void Level(Cpu c, int level, int kind, int orbs) { c.SetWord(Spyro2ObjectiveExe.GuideLevel, (uint)level); c.SetByte(Spyro2ObjectiveExe.LevelKinds + (uint)level, (byte)kind); c.SetByte(Spyro2ObjectiveExe.OrbCounts + (uint)level, (byte)orbs); }
        string Both(Cpu c) => Draw(c, () => { c.Call(labels["RightRow"]); c.Call(labels["LeftRow"]); });
        Level(cpu, 1, 11, 3);
        Check(Both(cpu) == GuidebookRow.Text(level0, right - step, Spyro2ObjectiveExe.RightY0 + 3 * Spyro2ObjectiveExe.RightStep, step, "1/2", "0/1"), "Glimmer's row on the right after its orbs: " + Both(cpu));
        // Summer Forest (4 orbs: no free row on the right): a small row on the left half, under the level's name.
        Level(cpu, 0, 10, 4);
        Check(Both(cpu) == GuidebookRow.Text(level0, left - step, Spyro2ObjectiveExe.LeftY, step, "0/1", "1/2", small: true), "four orbs: a small row under the level's name: " + Both(cpu));
        // Ripto's Arena (no orbs, one kind; the boss's picture fills the right half): on the left too.
        Level(cpu, 28, 66, 0);
        Check(Both(cpu) == GuidebookRow.Text(level0, left - step / 2, Spyro2ObjectiveExe.LeftY, step, null, "0/1", small: true), "a boss: a small row under the level's name: " + Both(cpu));
        // One orb on the right: the row goes after it.
        Level(cpu, 28, 21, 1);
        Check(Both(cpu) == GuidebookRow.Text(level0, right - step / 2, Spyro2ObjectiveExe.RightY0 + Spyro2ObjectiveExe.RightStep, step, null, "0/1"), "one orb: the row after it on the right: " + Both(cpu));
        // A speedway (its right half laid out lower): the left half.
        Level(cpu, 28, 25, 1);
        Check(Both(cpu) == GuidebookRow.Text(level0, left - step / 2, Spyro2ObjectiveExe.LeftY, step, null, "0/1", small: true), "a speedway: a small row under the level's name: " + Both(cpu));
        // A level without objectives (Winter Tundra's first) draws nothing.
        Level(cpu, 21, 51, 3);
        Check(Both(cpu) == "" && cpu.Calls.Count == 0, "a level without objectives draws nothing on either half");
        // The world page: Return drawn as asked, then the whole game's row above Select.
        string World(Cpu c, uint y) => Draw(c, () => { (c.Regs[4], c.Regs[5], c.Regs[6], c.Regs[7]) = (92, y, 4, 0); c.Call(Spyro2ObjectiveExe.Trampolines().Labels["TWorldRow"]); });
        string world = World(cpu, 202);
        Check(cpu.Calls[0] is { At: Spyro2ObjectiveExe.DrawElement, A0: 92, A1: 202, A2: 4, A3: 0 }, "the world page's Return is drawn as the game asked");
        Check(world == GuidebookRow.Text(whole, Spyro2ObjectiveExe.WorldMiddle - step, 202 - Spyro2ObjectiveExe.WorldAbove, step, "1/3", "1/4"), "the whole game's row above Select: " + world);
        // A full game: the counts stay beside their pictures and off the other kind's.
        var many = Enumerable.Range(0, Spyro2ObjectiveExe.MaxObjectives).Select(i => new Spyro2ObjectivePlaced(1 + i / 2 % 20, 10 + i, (Spyro2ObjectiveKind)(i % 2))).ToArray();
        var big = Load(Spyro2ObjectiveExe.Patch(Exe(), many), many);
        foreach (var o in many) SetBit(big, o.Level, o.Bit);
        Check(World(big, 182) == GuidebookRow.Text(whole, Spyro2ObjectiveExe.WorldMiddle - step, 182 - Spyro2ObjectiveExe.WorldAbove, step, $"{many.Length / 2}/{many.Length / 2}", $"{many.Length / 2}/{many.Length / 2}")
            && GuidebookIcons.NumberX + 5 * 10 <= step, "a full game's row: " + World(big, 182));

        // The pages: the pictures go where every page has nothing, and only there.
        byte[] pages = new byte[Spyro2ObjectiveExe.Pages * 2 * Spyro2ObjectiveExe.PageWords * Spyro2ObjectiveExe.PageRows];
        byte[] block = GuidebookIcons.Block(new HudPicture(25, 18, [.. Enumerable.Repeat(0x1F, 450)]), new HudPicture(22, 18, [.. Enumerable.Repeat(0x3E0, 396)]));
        byte[] drawn = Spyro2ObjectiveExe.WithPictures(pages, block);
        int Texel(int page, GuidebookIcons.Place place, int u, int v)
        {
            int word = (place.Y - Spyro2ObjectiveExe.PageY + v) * Spyro2ObjectiveExe.PageWords + place.X - Spyro2ObjectiveExe.PageX + u / 4;
            int index = drawn[page * 2 * Spyro2ObjectiveExe.PageWords * Spyro2ObjectiveExe.PageRows + 2 * word + u % 4 / 2] >> 4 * (u & 1) & 15;
            int row = (place.Y - Spyro2ObjectiveExe.PageY + GuidebookIcons.Height) * Spyro2ObjectiveExe.PageWords + place.X - Spyro2ObjectiveExe.PageX;
            return index == 0 ? -1 : BinaryPrimitives.ReadUInt16LittleEndian(drawn.AsSpan(page * 2 * Spyro2ObjectiveExe.PageWords * Spyro2ObjectiveExe.PageRows + 2 * (row + index)));
        }
        Check(Enumerable.Range(0, 32).All(p => (p == 0 ? whole : level0) is var at && Texel(p, at, 5, 0) == -1 && Texel(p, at, 6, 0) == 0x1F && Texel(p, at, 30, 17) == 0x1F
            && Texel(p, at, 31, 0) == -1 && Texel(p, at, 41, 9) == 0x3E0 && Texel(p, at, 62, 17) == 0x3E0 && Texel(p, at, 63, 17) == -1), "each page holds both pictures against their slots' right edges");
        Check(drawn.Zip(pages).Count(b => b.First != b.Second) == Spyro2ObjectiveExe.Pages * block.Count(b => b != 0), "and nothing else on it changes");
        pages[5 * 2 * 256 * 96 + (level0.Y - 128 + 3) * 512 + 2 * (level0.X - 512)] = 1;
        Check(Throws(() => Spyro2ObjectiveExe.WithPictures(pages, block)), "a page with something there is refused");
    }

    static bool Throws(Action action) { try { action(); return false; } catch (InvalidDataException) { return true; } }

    static void Pass(CrossoverHatchling hatchling)
    {
        using var selection = new CrossoverHatchlingScope(hatchling);
        var labels = Spyro2ObjectiveExe.Program([.. Placed], Spyro2ObjectiveExe.TestBase).Labels;
        var cpu = Load(Spyro2ObjectiveExe.Patch(Exe(), Placed));
        const uint objects = 0x80180000, update = 0x80070000, sparkle = 0x80071000, gemModel = 0x80190000;
        cpu.SetWord(Spyro2ObjectiveExe.Objects, objects);
        cpu.SetWord(objects - 4, 9);                                   // placed objects
        cpu.SetWord(Spyro2ObjectiveExe.Level, 1);
        cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, sparkle);
        cpu.SetWord(Spyro2ObjectiveExe.ModelTable + 4, gemModel);
        cpu.SetByte(gemModel + 4, 1);
        void Obj(int i, int cls, int x, int y, int z, byte state = 0, int bit = 255)
        {
            uint a = objects + 0x58u * (uint)i;
            cpu.SetWord(a + 0x0C, (uint)x); cpu.SetWord(a + 0x10, (uint)y); cpu.SetWord(a + 0x14, (uint)z);
            cpu.SetByte(a + 0x36, (byte)cls); cpu.SetByte(a + 0x37, (byte)(cls >> 8)); cpu.SetByte(a + 0x48, state); cpu.SetByte(a + 0x46, 10); cpu.SetByte(a + 0x50, (byte)bit);
        }
        for (int i = 0; i < 4; i++) Obj(i, 1, 1000 * i, 0, 0);
        Obj(4, Spyro2Objectives.DragonClass, 50000, 50000, 1000, bit: 4);        // far
        Obj(5, Spyro2Objectives.EggClass, 20000, 20000, 1000, bit: 250);         // Spyro here; a borrowed bit
        Obj(6, Spyro2Objectives.EggClass, 60000, 20000, 1000, bit: 6);           // far, turns
        Obj(7, Spyro2Objectives.DragonClass, 20100, 20000, 1500, 0xFD, bit: 7);  // already gone
        Obj(8, Spyro2Objectives.DragonClass, 20000, 20000, 1000, bit: 200);      // collected before (its bit set): hidden
        Obj(9, Spyro2Objectives.EggClass, 20000, 20000, 1000, bit: 9);           // past the placed objects: not looked at
        SetBit(cpu, 1, 200);
        cpu.SetWord(Spyro2ObjectiveExe.Spyro, 20000 + 300); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 4, 20000 - 200); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000 + 500);
        cpu.Stubs[update] = null;
        cpu.Regs[2] = update;
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        uint Bit(int i) => cpu.Word(Spyro2ObjectiveExe.Bits + 32 + 4u * (uint)(i >> 5)) >> (i & 31) & 1;
        byte State(int i) => cpu.Byte(objects + 0x58u * (uint)i + 0x48);
        Check(Bit(250) == 1 && Bit(5) == 0 && Bit(4) == 0 && Bit(6) == 0 && Bit(7) == 0 && Bit(9) == 0, "the egg Spyro touches is collected (its bit +0x50), no other");
        Check(State(5) == 0xFD && State(4) == 0 && State(6) == 0 && State(9) == 0, "it is gone; the others stay");
        Check(State(8) == 0xFD, "one collected before is hidden at once");
        Check(cpu.Calls.Any(c => c.At == sparkle && c.A0 == Spyro2ObjectiveExe.SparkleKind && c.A1 == Spyro2ObjectiveExe.SparkleCount && c.A2 == objects + 0x58 * 5 && c.A3 == Spyro2ObjectiveExe.EggSparkleColour), "it bursts into sparkles");
        Check(cpu.Calls.Any(c => c.At == Spyro2ObjectiveExe.PlaySound && c.A0 == 1 && c.A1 == objects + 0x58 * 5 && c.A2 == 0), "with the gem's sound");
        Check(cpu.Byte(objects + 0x58 * 6 + 0x46) == 10 && cpu.Byte(objects + 0x58 * 4 + 0x46) == 10, "eggs and dragons keep their placed angles");
        Check(cpu.Calls.Count(c => c.At == sparkle) == 1, "one burst (none for the hidden one)");
        // An imported egg uses its donor sound when its model has one, still awarding the same collected bit once.
        const uint importedEggModel = 0x80072000;
        cpu.SetWord(Spyro2ObjectiveExe.ModelTable + 4u * Spyro2Objectives.EggClass, importedEggModel);
        cpu.SetByte(importedEggModel + 4, 88);
        Obj(5, Spyro2Objectives.EggClass, 20000, 20000, 1000, bit: 251);
        cpu.Calls.Clear();
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(251) == 1 && cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound && c.A0 == 88) == 1,
            "the imported egg plays its own pickup sound once");
        cpu.Calls.Clear();
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(!cpu.Calls.Any(c => c.At == Spyro2ObjectiveExe.PlaySound), "a collected egg cannot play its sound again");
        // Spyro on the dragon, just above it.
        cpu.Calls.Clear();
        cpu.SetWord(Spyro2ObjectiveExe.Spyro, 50000 - 400); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 4, 50000 + 400); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000 + 999);
        cpu.Regs[2] = update; cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(4) == 1 && cpu.Calls.Any(c => c.At == sparkle && c.A3 == Spyro2ObjectiveExe.DragonSparkleColour), "the dragon is freed at the box's edge with gold sparkles");
        // Just outside the box: nothing.
        cpu.Calls.Clear();
        Obj(4, Spyro2Objectives.DragonClass, 50000, 50000, 1000, bit: 4);
        cpu.SetWord(Spyro2ObjectiveExe.Bits + 32, 0);
        cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000 + Spyro2ObjectiveExe.TouchAbove);
        cpu.Regs[2] = update; cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(4) == 0 && !cpu.Calls.Any(c => c.At == sparkle), "too high above it: not touched");
        cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000 - Spyro2ObjectiveExe.TouchBelow - 1);
        cpu.Regs[2] = update; cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(4) == 0, "too far below it: not touched");
        // No sparkle function (a level without one): still collected.
        cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, 0);
        cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 1000);
        cpu.Regs[2] = update; cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(4) == 1, "collected without a sparkle function");

        const uint dragonModel = 0x80191000;
        cpu.SetWord(Spyro2ObjectiveExe.ModelTable + 4 * Spyro2Objectives.DragonClass, dragonModel);
        cpu.SetWord(dragonModel, 2);
        cpu.SetByte(dragonModel + 4, 90);
        cpu.SetWord(dragonModel + 0x40, dragonModel + 0x80);
        cpu.SetByte(dragonModel + 0x80, DragonRescueAppearance.ShortFrameCount);
        cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, sparkle);
        Obj(4, Spyro2Objectives.DragonClass, 50000, 50000, 1000, bit: 40);
        cpu.Calls.Clear();
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(40) == 1 && State(4) == DragonRescueAppearance.State && cpu.Calls.All(c => c.At != Spyro2ObjectiveExe.PlaySound),
            "the dragon starts its rescue with the save bit already set and lets the crystal charge before the sound");
        uint dragon = objects + 0x58 * 4;
        for (int tick = 1; tick < DragonRescueAppearance.FinishAt; tick++)
        {
            cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
            if (tick == DragonRescueAppearance.AppearAt)
                Check(cpu.Byte(dragon + 0x3C) == 1 && cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound && c.A0 == 90 && c.A1 == 0) == 1
                    && cpu.Calls.Count(c => c.At == sparkle && c.A3 == DragonRescueAppearance.BreakColour && c.A2 == dragon) == 1,
                    "the crystal sound and green burst are synchronized with the dragon's first pose");
            if (tick == DragonRescueAppearance.AppearAt + 2 * DragonRescueAppearance.FrameTicks + 1)
                Check(cpu.Byte(dragon + 0x3C) == DragonRescueAppearance.Animation && cpu.Byte(dragon + 0x3E) == 2
                    && cpu.Byte(dragon + 0x3F) == 3 && cpu.Byte(dragon + 0x40) == 4,
                    "partway through the rescue the adult is animated");
            if (tick == DragonRescueAppearance.FinishAt - 6)
                Check(cpu.Byte(dragon + 0x3E) == DragonRescueAppearance.ShortFrameCount - 3
                    && cpu.Byte(dragon + 0x3F) == DragonRescueAppearance.ShortFrameCount - 2 && cpu.Byte(dragon + 0x40) == 8,
                    "the short rescue interpolates between the closing poses before returning control");
        }
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(State(4) == 0xFD && Bit(40) == 1 && cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound) == 1,
            "the completed rescue retires the dragon with one collected bit and one pickup sound");
        cpu.SetWord(importedEggModel, 2);
        cpu.SetWord(importedEggModel + 0x40, importedEggModel + 0x80);
        cpu.SetByte(importedEggModel + 0x80, checked((byte)(EggHatchAppearance.FrameCount + EggHatchDeparture.Spyro2FrameCount)));
        cpu.SetByte(importedEggModel + 5, 89);
        cpu.SetByte(importedEggModel + 6, 91);
        cpu.Stubs[Spyro2ObjectiveExe.StopSound] = null;
        cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, sparkle);
        Obj(5, Spyro2Objectives.EggClass, 50000, 50000, 1000, bit: 41);
        uint egg = objects + 0x58 * 5;
        const uint eggProperties = 0x80192000;
        cpu.SetWord(egg, eggProperties);
        cpu.SetWord(eggProperties + EggHatchAppearance.Spyro2AgeProperty, 500);
        cpu.SetWord(Spyro2ObjectiveExe.ForwardSpeedTarget, 1024);
        cpu.SetWord(Spyro2ObjectiveExe.ForwardSpeed, 960);
        cpu.SetWord(Spyro2SinkDeath.Game.Fall, 25);
        cpu.Calls.Clear();
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        Check(Bit(41) == 1 && State(5) == EggHatchAppearance.State && cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound) == 1 &&
            cpu.Calls.Any(c => c.At == Spyro2ObjectiveExe.PlaySound && c.A0 == 91 && c.A1 == egg && c.A2 == 4),
            "egg credit is saved on touch and the original positional hum starts");
        Check(cpu.Word(Spyro2ObjectiveExe.ForwardSpeedTarget) == 0 && cpu.Word(Spyro2ObjectiveExe.ForwardSpeed) == 0
            && cpu.Word(Spyro2SinkDeath.Game.Fall) == 25,
            "the collection settles horizontal momentum while keeping vertical motion under the gameplay camera");
        const uint voices = 0x80069A10;
        cpu.SetWord(voices, 0x01145B02); cpu.SetWord(voices + 0x28, egg + 0x58);
        cpu.SetWord(voices + 44, 0x01145B02); cpu.SetWord(voices + 44 + 0x28, egg);
        var tilts = new List<(sbyte X, sbyte Y)>();
        var starTicks = new List<int>();
        int shellTick = 0;
        Check(cpu.Calls.All(call => call.At != sparkle), "the animated shell starts its own stars on its first update");
        cpu.Handlers[sparkle] = m =>
        {
            Check(m.Regs[4] == 1 && m.Regs[5] == EggHatchAppearance.ShellStarKind && m.Regs[6] == egg
                && m.Regs[7] == EggHatchAppearance.ShellStarPalette && m.Word(egg + 0x14) == 1000 + EggHatchAppearance.ShellStarLift,
                "the native star emitter gets the egg, raised origin, and shell palette");
            starTicks.Add(shellTick);
            return 0;
        };
        cpu.Handlers[Spyro2RescueCamera.WorldAngle] = m =>
        {
            Check(m.Regs[4] == unchecked((uint)-300) && m.Regs[5] == 0 && m.Regs[6] == 1,
                "the host angle reads the player position at reveal");
            return 2048;
        };
        bool correctClock = true;
        for (int tick = 1; tick < EggHatchAppearance.FinishAt; tick++)
        {
            if (tick == EggHatchAppearance.AppearAt)
            {
                cpu.SetWord(Spyro2ObjectiveExe.Spyro, 49700);
                cpu.SetWord(Spyro2ObjectiveExe.Spyro + 4, 50000);
            }
            if (tick == EggHatchAppearance.AppearAt + 1) cpu.SetWord(Spyro2ObjectiveExe.Spyro, 50300);
            shellTick = tick;
            if (tick == 40) cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, 0);
            if (tick == 41) cpu.SetWord(Spyro2ObjectiveExe.ParticleGlobal, sparkle);
            if (tick == 1) cpu.SetWord(Spyro2ObjectiveExe.ForwardSpeed, 200);
            cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
            if (tick == 1) Check(cpu.Word(Spyro2ObjectiveExe.ForwardSpeed) == 200, "the animation leaves subsequent movement alone");
            Check(cpu.Word(egg + 0x14) == 1000, "shell stars preserve the egg's authored height");
            if (EggHatchAppearance.UsesLongClock)
            {
                int age = tick < EggHatchAppearance.AppearAt ? tick : tick - EggHatchAppearance.AppearAt;
                correctClock &= State(5) == EggHatchAppearance.State &&
                    cpu.Word(eggProperties + EggHatchAppearance.Spyro2AgeProperty) == age;
            }
            if (tick < EggHatchAppearance.AppearAt)
                tilts.Add((unchecked((sbyte)cpu.Byte(egg + 0x44)), unchecked((sbyte)cpu.Byte(egg + 0x45))));
            if (tick == EggHatchAppearance.AppearAt)
            {
                var sound = cpu.Calls.Where(c => c.At == Spyro2ObjectiveExe.StopSound || c.At == Spyro2ObjectiveExe.PlaySound).ToArray();
                Check(cpu.Byte(egg + 0x3C) == 1 && sound.Length == 3 &&
                    sound[1].At == Spyro2ObjectiveExe.StopSound && sound[1].A0 == 1 &&
                    sound[2].At == Spyro2ObjectiveExe.PlaySound && sound[2].A0 == 88 && sound[2].A1 == egg && sound[2].A2 == 4,
                    "the crack replaces this egg's hum at the reveal and preserves another actor's copy of the same cue");
            }
            if (tick == EggHatchAppearance.AppearAt)
                Check(cpu.Byte(egg + 0x3C) == 1 && cpu.Byte(egg + 0x44) == 0 && cpu.Byte(egg + 0x45) == 0 && State(5) == EggHatchAppearance.State
                    && cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound) == 2,
                    "the hatchling starts a new phase when the shell opens");
            if (tick == EggHatchAppearance.AppearAt + 3 * EggHatchAppearance.FrameTicks)
            {
                bool everyUpdate = EggHatchAppearance.FrameTicks == 1;
                Check(cpu.Byte(egg + 0x3E) == (everyUpdate ? 4 : 3) && cpu.Byte(egg + 0x3F) == (everyUpdate ? 5 : 4)
                    && cpu.Byte(egg + 0x40) == (everyUpdate ? 0 : 8), "the jump follows the selected hatchling's native cadence");
            }
            if (tick == EggHatchAppearance.AppearAt + EggHatchAppearance.DepartureAt)
                Check(cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound && c.A0 == 89 && c.A1 == egg) == 1,
                    "the native second cue leads the hatchling's departure");
            if (tick == EggHatchAppearance.AppearAt + EggHatchDeparture.ClipAt - 1)
                Check(cpu.Word(egg + 0x54) == 0 && cpu.Byte(egg + 0x3E) == EggHatchAppearance.FrameCount + 1 / EggHatchDeparture.Spyro2FrameTicks,
                    "the light starts before the clipping plane");
            if (tick == EggHatchAppearance.AppearAt + EggHatchDeparture.ClipAt + 4)
                Check(cpu.Word(egg + 0x54) == (0x80000000u | (uint)(1000 + 4 * EggHatchDeparture.Rise))
                    && cpu.Byte(egg + 0x3E) == EggHatchAppearance.FrameCount + 6 / EggHatchDeparture.Spyro2FrameTicks,
                    "the light rises with the native clip through the hatchling");
        }
        Check(cpu.Calls.Count(c => c.At == Spyro2RescueCamera.WorldAngle) == 1 && cpu.Byte(egg + 0x46) == 128,
            "the hatchling keeps the reveal direction throughout the animation");
        Check(starTicks.SequenceEqual(Enumerable.Range(1, EggHatchAppearance.AppearAt).Where(t => t != 40)),
            "the shell emits one star per update through the crack when particles are available");
        Check(tilts.Count == EggHatchAppearance.AppearAt - 1
            && tilts[2 - 1] == (-1, 0) && tilts[21 - 1] == (0, -2) && tilts[38 - 1] == (-3, 0)
            && tilts[53 - 1] == (4, 0) && tilts[61 - 1] == (0, 4) && tilts[85 - 1] == (2, 0),
            "the shell plays the Sunny Villa twitches and alternating tilts before the hatch");
        Check(correctClock && cpu.Byte(egg + 0x3F) == EggHatchAppearance.FrameCount + EggHatchDeparture.Spyro2FrameCount - 1 && State(5) < 0x80,
            "the departure reaches the terminal blend and a long hatch stays active until its clock expires");
        int starsBeforeRetirement = starTicks.Count;
        cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
        bool retired = State(5) == 0xFD && cpu.Word(egg + 0x54) == 0 && starTicks.Count == starsBeforeRetirement
            && cpu.Calls.Count(c => c.At == Spyro2ObjectiveExe.PlaySound) == 3;
        bool compactClock = true;
        List<int> bodyStrides = [EggHatchAppearance.MediumTicks, EggHatchAppearance.CompactTicks];
        if (EggHatchAppearance.HasSmallestSpyro2Variant) bodyStrides.Add(EggHatchAppearance.SmallestBodyTicks);
        foreach (int stride in bodyStrides)
        {
            int bodyKeys = EggHatchAppearance.BodyKeyCount(stride);
            cpu.SetByte(importedEggModel + 0x80, checked((byte)(bodyKeys + EggHatchDeparture.Spyro2FrameCount)));
            for (int age = 1; age < EggHatchAppearance.VisibleTicks; age++)
            {
                if (EggHatchAppearance.UsesLongClock)
                {
                    cpu.SetByte(egg + 0x48, EggHatchAppearance.State);
                    cpu.SetWord(eggProperties + EggHatchAppearance.Spyro2AgeProperty, (uint)(age - 1));
                }
                else
                    cpu.SetByte(egg + 0x48, (byte)(EggHatchAppearance.State + age - 1));
                cpu.Regs[4] = 9; cpu.Call(labels["Pass"]);
                bool sweep = age >= EggHatchDeparture.StartsAt;
                int elapsed = sweep ? age - EggHatchDeparture.StartsAt : age + EggHatchAppearance.Lead;
                int step = sweep ? EggHatchDeparture.Spyro2FrameTicks : stride;
                int key = elapsed / step + (sweep ? bodyKeys : 0);
                compactClock &= cpu.Byte(egg + 0x3E) == key && cpu.Byte(egg + 0x3F) == key + 1
                    && cpu.Byte(egg + 0x40) == elapsed % step * 16 / step;
            }
        }
        Check(retired && compactClock, "all egg models keep the hatch and sweep in step before retiring and clearing the clipping plane");
        // A list whose count is not the level's own (the last level's memory while a new one loads): nothing is looked at.
        var stale = Load(Spyro2ObjectiveExe.Patch(Exe(), Placed));
        stale.SetWord(Spyro2ObjectiveExe.Objects, objects); stale.SetWord(objects - 4, 1); stale.SetWord(Spyro2ObjectiveExe.Level, 1);
        stale.SetByte(objects + 0x36, (byte)Spyro2Objectives.EggClass); stale.SetByte(objects + 0x46, 10); stale.SetByte(objects + 0x50, 9); SetBit(stale, 1, 9);
        stale.Regs[4] = 204; stale.Call(labels["Pass"]);
        Check(stale.Byte(objects + 0x48) == 0 && stale.Byte(objects + 0x46) == 10, "a list that is not the level's own is not touched (nothing hidden, nothing turned)");
        // While a level loads (state 5) the list may be the last level's: nothing is looked at.
        var loading = Load(Spyro2ObjectiveExe.Patch(Exe(), Placed));
        loading.SetWord(Spyro2ObjectiveExe.GameState, 5); loading.SetWord(Spyro2ObjectiveExe.Objects, objects); loading.SetWord(objects - 4, 1);
        loading.SetByte(objects + 0x36, (byte)Spyro2Objectives.DragonClass); loading.SetByte(objects + 0x50, 9); SetBit(loading, 1, 9); loading.SetWord(Spyro2ObjectiveExe.Level, 1);
        loading.Regs[4] = 1; loading.Call(labels["Pass"]);
        Check(loading.Byte(objects + 0x48) == 0 && loading.Calls.Count == 0, "nothing is written while a level loads");
        loading.SetWord(Spyro2ObjectiveExe.GameState, 0); loading.Regs[4] = 1; loading.Call(labels["Pass"]);
        Check(loading.Byte(objects + 0x48) == 0xFD, "once it is played, a collected one is hidden");
        // No objects (the title): nothing.
        var empty = Load(Spyro2ObjectiveExe.Patch(Exe(), Placed));
        empty.Call(labels["Pass"]);
        Check(empty.Calls.Count == 0, "no level loaded: nothing done");
        // Callee-saved registers come back.
        var keep = Load(Spyro2ObjectiveExe.Patch(Exe(), Placed));
        keep.Stubs[update] = null; keep.Regs[16] = 0x1234; keep.Regs[17] = 0x5678; keep.Regs[18] = 0x9ABC; keep.Regs[2] = update;
        keep.SetWord(Spyro2ObjectiveExe.Objects, objects); keep.SetWord(objects - 4, 0);
        keep.Call(labels["Pass"]);
        Check(keep.Regs[16] == 0x1234 && keep.Regs[17] == 0x5678 && keep.Regs[18] == 0x9ABC && keep.Regs[29] == Cpu.Stack, "s0-s2 and sp are kept");
    }

    static void Overlay()
    {
        const uint ret = Spyro2Overlay.Base + 0x100, objects = 0x80180000, chain = 0x80071230;
        byte[] Synthetic(uint last)
        {
            byte[] o = new byte[0x401];   // an odd length: the routine starts on the next word
            BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(0x100), last);
            return o;
        }
        byte[] plain = Synthetic(0x03E00008);
        byte[] added = Spyro2ObjectiveExe.AddToOverlay(plain, ret, Placed, 1);
        uint routine = Spyro2Overlay.Base + 0x404, blob = routine + 48;
        var (words, labels) = Spyro2ObjectiveExe.Program([.. Placed], blob);
        Check(added.Length == (0x404 + 48 + 4 * words.Length + 2047) / 2048 * 2048 && Spyro2ObjectiveExe.OverlayBytes(Placed) > 48 + 4 * words.Length, "the routine (12 words) and the program go after the overlay, from a word boundary; the overlay stays whole sectors");
        Check(Enumerable.Range(0, words.Length).All(i => BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(0x434 + 4 * i)) == words[i])
            && added.AsSpan(0x434 + 4 * words.Length).IndexOfAnyExcept((byte)0) < 0, "the program is assembled at its address, and nothing follows it");
        Check(added.AsSpan(0, 0x100).SequenceEqual(plain.AsSpan(0, 0x100)) && added.AsSpan(0x104, 0x2FD).SequenceEqual(plain.AsSpan(0x104, 0x2FD)), "the rest of the overlay is untouched");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(0x100)) == (0x08000000u | (routine >> 2 & 0x3FFFFFF)), "the update returns through the routine");
        var back = Spyro2ObjectiveExe.Read(added, ret);
        Check(back.Count == Placed.Length && back.ToHashSet().SetEquals(Placed), "the overlay's table reads back");
        Check(Spyro2ObjectiveExe.Read(plain, ret).Count == 0, "an overlay without the program lists none");

        var stock = new byte[0x1800];
        BinaryPrimitives.WriteUInt32LittleEndian(stock.AsSpan(0x100), 0x03E00008);
        BinaryPrimitives.WriteUInt32LittleEndian(stock.AsSpan(0x12BC), 0x03E00008);
        int tight = Spyro2ObjectiveExe.BaseOverlayGrowth(stock, stock, 2, talisman: false);
        int withTalisman = Spyro2ObjectiveExe.BaseOverlayGrowth(stock, stock, 2, talisman: true);
        byte[] edited = (byte[])stock.Clone();
        edited[^1] = 1;
        Check(tight == 2048 && withTalisman == 4096 &&
            Spyro2ObjectiveExe.BaseOverlayGrowth(edited, stock, 2, talisman: false) == 4096,
            "the compact program can use the verified release's padding and preserves another edit's overlay");

        // The routine on the CPU: the program's address kept, the pass run, back to the game.
        var cpu = new Cpu();
        cpu.Put(Spyro2Overlay.Base, added);
        cpu.SetWord(Spyro2ObjectiveExe.Objects, objects); cpu.SetWord(objects - 4, 1); cpu.SetWord(Spyro2ObjectiveExe.Level, 1);
        cpu.SetByte(objects + 0x36, (byte)Spyro2Objectives.EggClass); cpu.SetByte(objects + 0x50, 7);
        cpu.SetWord(objects + 0x0C, 5000); cpu.SetWord(objects + 0x10, 5000); cpu.SetWord(objects + 0x14, 100);
        cpu.SetWord(Spyro2ObjectiveExe.Spyro, 5000); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 4, 5000); cpu.SetWord(Spyro2ObjectiveExe.Spyro + 8, 300);
        cpu.Stubs[Spyro2ObjectiveExe.PlaySound] = null;
        cpu.Regs[16] = 0x1111;
        cpu.Call(ret);   // the update's (changed) return
        Check(cpu.Word(Spyro2ObjectiveExe.Pointer) == blob, "the program's address is kept for the Guidebook");
        Check((cpu.Word(Spyro2ObjectiveExe.Bits + 32) >> 7 & 1) == 1 && cpu.Byte(objects + 0x48) == 0xFD, "its pass ran (the egg Spyro stands on is collected)");
        Check(cpu.Regs[16] == 0x1111 && cpu.Regs[29] == Cpu.Stack, "back to the game with its registers");
        // The Guidebook through the trampoline reaches this level's program.
        byte[] exe = Spyro2ObjectiveExe.Patch(Exe(), Placed);
        cpu.Put(Spyro2ObjectiveExe.GamePercentFunction, exe.AsSpan(Spyro2ObjectiveExe.Offset(Spyro2ObjectiveExe.GamePercentFunction), 4 * Spyro2ObjectiveExe.GamePercentWords));
        Check(cpu.Word(Spyro2ObjectiveExe.Pointer) == 0, "the executable keeps no address until a level's first frame");
        cpu.Call(ret);
        cpu.SetWord(Spyro2ObjectiveExe.GuideLevel, 1); cpu.SetByte(Spyro2ObjectiveExe.LevelKinds + 1, 11); cpu.SetByte(Spyro2ObjectiveExe.OrbCounts + 1, 3);
        cpu.Stubs[Spyro2ObjectiveExe.DrawText] = null;
        cpu.Calls.Clear(); cpu.CallTexts.Clear(); cpu.Call(Spyro2ObjectiveExe.Trampolines().Labels["TRightRow"]);
        Check(cpu.CallTexts.SequenceEqual(["0/2", "0/1"]) && cpu.Calls.All(c => c.At == Spyro2ObjectiveExe.DrawText), "the Guidebook's row comes from the level's own program: " + string.Join(" | ", cpu.CallTexts));

        // An overlay whose update goes on to the code other objects brought: the routine goes there after.
        byte[] chained = Spyro2ObjectiveExe.AddToOverlay(Synthetic(0x08000000u | (chain >> 2 & 0x3FFFFFF)), ret, Placed, 1);
        var cpu2 = new Cpu();
        cpu2.Put(Spyro2Overlay.Base, chained);
        cpu2.Stubs[chain] = null;
        cpu2.Call(ret);
        Check(cpu2.Calls.Count == 1 && cpu2.Calls[0].At == chain, "then on to the brought code, as before");
        bool threw = false;
        try { Spyro2ObjectiveExe.AddToOverlay(Synthetic(0x24020001), ret, Placed, 1); } catch (InvalidDataException) { threw = true; }
        Check(threw, "an update that does not end as expected is refused");
    }

    /// <summary>Texture memory: what the editor writes is used afterwards (pictures and palette stacks).</summary>
    static void Pictures()
    {
        byte[] vram = new byte[Spyro2TextureSpace.Side * Spyro2TextureSpace.Side * 2];
        var space = new Spyro2TextureSpace(vram);
        byte[] source = new byte[vram.Length];
        for (int y = 0; y < 32; y++) for (int x = 0; x < 8; x++) BinaryPrimitives.WriteUInt16LittleEndian(source.AsSpan((y * Spyro2TextureSpace.Side + x) * 2), 0x7FFF);
        Check(space.Free(200, 300, 8, 32), "an empty block is free");
        space.Copy(source, 0, 0, 200, 300, 8, 32);
        Check(!space.Free(200, 300, 8, 32) && space.Free(208, 300, 8, 32), "a copied picture is used, its neighbour free");
        space.Wrote(300, 480, 16, 8);
        Check(!space.Free(300, 480, 16, 8), "a placed palette stack is used");
    }

    /// <summary>A Spyro 2 Random Game is never handed out unbuildable (2026-11-29: all-new games with power-ups and the extra
    /// homeworld passed the logic check and Create BIN refused them: Skelos Badlands' objects numbered past 254 once a
    /// power-up came in, Autumn Plains without the memory for the dragons and eggs' code every level carries). Each level is
    /// made measured with the code the game will put in it: that code is one size whatever the game holds (so one
    /// stands for all), the shrines' code too for as many sets; and the Random Game, its later steps and Create BIN share one
    /// measure (read from the editor's sources: the beta before the fix fails each).</summary>
    static void CreateBinMeasure()
    {
        List<Spyro2ObjectivePlaced> one = [new(1, 255, Spyro2ObjectiveKind.Dragon)];
        foreach (int n in new[] { 1, 14, 26, Spyro2ObjectiveExe.MaxObjectives })
        {
            var held = Enumerable.Range(0, n).Select(i => new Spyro2ObjectivePlaced(i % 29, 100 + i / 29, (i % 3) switch { 0 => Spyro2ObjectiveKind.Dragon, 1 => Spyro2ObjectiveKind.YotdEgg, _ => Spyro2ObjectiveKind.Talisman })).ToList();
            Check(Spyro2ObjectiveExe.OverlayBytes(Spyro2GameCode.Placeholders(n)) == Spyro2ObjectiveExe.OverlayBytes(held) && Spyro2GameCode.Placeholders(n).Count == n,
                $"the dragons and eggs' code a level carries is the same size for {n} stand-ins as for the game's {n} ({Spyro2ObjectiveExe.OverlayBytes(held):N0} bytes)");
        }
        Check(Spyro2ObjectiveExe.OverlayBytes(Spyro2GameCode.Placeholders(Spyro2ObjectiveExe.MaxObjectives)) > Spyro2ObjectiveExe.OverlayBytes(one), "its table grows with them (the game's count is measured, not one)");
        var real = new[]
        {
            new Spyro.Editor.Core.Powers.PowerNeeds { Counts = new() { ["orb"] = 32, ["talisman"] = 7, ["gem"] = 5000 } },
            new Spyro.Editor.Core.Powers.PowerNeeds { Counts = new() { ["orb"] = 48, ["talisman"] = 10, ["gem"] = 7500, ["dragon"] = 3 } },
            new Spyro.Editor.Core.Powers.PowerNeeds { Counts = new() { ["orb"] = 64, ["talisman"] = 14, ["gem"] = 10000, ["dragon"] = 6, ["yotd-egg"] = 6 } },
        };
        Check(Spyro.Editor.Core.Powers.Spyro2Powers.OverlayBytes(Spyro.Editor.Core.Powers.Spyro2Powers.PlaceholderSets(3), one) == Spyro.Editor.Core.Powers.Spyro2Powers.OverlayBytes(real, one)
            && Spyro.Editor.Core.Powers.Spyro2Powers.PlaceholderSets(3).Select(s => s.Of("orb")).Distinct().Count() == 3,
            "the shrines' code a level carries is the same size for three stand-in requirement sets as for the game's three shrines");
        Check(new Spyro2GameCode().IsEmpty && !new Spyro2GameCode(Objectives: 1).IsEmpty && !new Spyro2GameCode(ShrineSets: 1).IsEmpty && !new Spyro2GameCode(FlyIn: true).IsEmpty
            && new Spyro2GameCode(FlyIn: true, Objectives: 3).With(new(Objectives: 20, ShrineSets: 3)) == new Spyro2GameCode(true, 20, 3), "the code a game puts in a level, empty or not, and two together");
        // Wired up (the editor's sources).
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "spyro-level-catalog.json"))) root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("spyro-level-catalog.json");
        string Read(params string[] parts) { string f = Path.Combine([root, "src", .. parts]); return File.Exists(f) ? File.ReadAllText(f) : ""; }
        string export = Read("Spyro.Editor.Core", "Spyro2", "Spyro2Export.cs");
        Check(export.Contains("Spyro2ObjectiveExe.Overlays(disc, written, objectives, (level, why) => Add(level, why), rescueSource: options.Spyro1, shrineBytes: shrineBytes)") && export.Contains("Powers.Spyro2Powers.Overlays(disc, written, powerSets, objectives, (level, why) => Add(level, why))")
            && export.Contains("WadRoomRefusal(disc.ImagePath, written)"),
            "Create BIN's check names the level each problem is about (every level short of memory for the code they all carry), and measures the disc space as Build does");
        string game = Read("Spyro.Editor.App", "Views", "MainWindow.RandomGame.Spyro2.cs");
        int code = game.IndexOf("_spyro2GameCode = Spyro2GameCodeFor(request, keepRewards);", StringComparison.Ordinal), makeAll = game.IndexOf("await MakeSpyro2RandomGameAsync(request,", StringComparison.Ordinal);
        int makeOne = game.IndexOf("private async Task<RandomGameMade> MakeSpyro2RandomGameLevelAsync(", StringComparison.Ordinal);
        Check(code > 0 && makeAll > code && makeOne > 0 && game.IndexOf("Spyro2RefusalCarrying(disc, level, edits)", makeOne, StringComparison.Ordinal) > makeOne,
            "a Random Game makes each level measured with the code the game will put in it (its fly-in, the dragons and eggs', the shrines')");
        // (The extra homeworld is applied before the levels are made: its places are made with them.)
        int extra = game.IndexOf("ApplySpyro2ExtraHomeworldAsked()", StringComparison.Ordinal), fit = game.IndexOf("await FitSpyro2RandomGameAsync(", StringComparison.Ordinal);
        Check(extra > 0 && fit > extra && game.Contains("Create BIN would still stop"), "after its last step the whole game is measured as Create BIN measures it and fixed (and never said to build when it would not)");
        string fitting = Read("Spyro.Editor.App", "Views", "MainWindow.RandomGame.Spyro2Fit.cs"), create = Read("Spyro.Editor.App", "Views", "MainWindow.Spyro2Edit.cs");
        Check(fitting.Contains("Spyro2CreateBinMeasure(source, edits, Spyro2RandomGameRefusal)") && create.Contains("Spyro2CreateBinMeasure(source, edits, Spyro2RandomGameRefusal)"),
            "the Random Game and Create BIN measure the game the same way");
        Check(create.Contains("case Spyro2ProblemsChoice.FixIt:") && create.Contains("await FixSpyro2RandomGameForMeAsync();") && fitting.Contains("await RemakeSpyro2RandomGameLevelAsync(disc, level, fill);"),
            "Create BIN offers Fix It For Me for a Random Game made before, which makes its levels fit (made again where need be)");
        string powers = Read("Spyro.Editor.App", "Views", "MainWindow.Powers.cs");
        // (The gate and the box together, by the same measure that makes room for them.)
        int putIn = powers.IndexOf("Spyro2PowerRoom(disc, level, Spyro2Edits.FromJson(", StringComparison.Ordinal);
        Check(putIn > 0 && powers.Contains("return Spyro2RefusalCarrying(disc, level, edits, new(ShrineSets: 1));") && powers.Contains("Spyro2RefusalCarrying(disc, tundra,"),
            "a power-up, its metal box and the shrines go in only where Create BIN would make the level with them (the whole level measured, not only the kind)");
        string flyIn = fitting[Math.Max(0, fitting.IndexOf("GiveSpyro2FlyInAsync(", StringComparison.Ordinal))..];
        Check(flyIn.Contains("Spyro2RefusalCarrying(disc, level, copy)"), "a fly-in goes in only where Create BIN would make the level with it");
        string deal = Read("Spyro.Editor.App", "Views", "MainWindow.RandomGameDeal.cs");
        Check(fitting.Contains("Spyro2SongsFromSpyro1.Plan(_spyro2Edits).Problem is { } songs") && fitting.Contains("ShareSpyro2Songs()")
            && deal.Contains("if (Spyro2SongsFromSpyro1.Plan(withSong).Problem == null) return (s, null);")
            && deal.Contains("if (Spyro2SongsFromSpyro1.Plan(trial).Problem == null) return (null, track);"),
            "the other games' songs a Random Game deals fit Spyro 2's song list (a Spyro 2 song played again is tried first; at the end levels share them)");
        string ground = Read("Spyro.Editor.App", "Views", "MainWindow.Spyro2NewGround.cs");
        Check(ground.Contains("Spyro2Scatter.TakeOutBrought(edits);") && ground.Contains("Spyro2Rewards.Clear(edits);"),
            "a level that keeps its own ground loses what Random objects brought for its new ground (else its gems add up twice)");
    }

    static void Edits()
    {
        var edits = new Spyro2Spyro1Edits();
        var d = Spyro2Objectives.Add(edits, Spyro2ObjectiveKind.Dragon, "stonehill", new(10, 20, 30), 64);
        var e = Spyro2Objectives.Add(edits, Spyro2ObjectiveKind.YotdEgg, "stonehill", new(11, 21, 31), 0);
        Check(d.Objective == true && d.Class == 0x0FA && d.SourceLevel == "stonehill", "a dragon in the edits");
        Check(e.Objective == true && e.Class == Spyro2Objectives.EggId && e.SourceLevel == Spyro2Objectives.EggSource, "an egg in the edits");
        edits.Add(0x0FA, "stonehill", new(1, 2, 3), 0);
        var level = new Spyro2LevelEdits { Level = 1, LevelName = "Glimmer", FromSpyro1 = edits };
        Check(Spyro2Objectives.In(level) == (1, 1), "a talking statue is not counted");
        string json = System.Text.Json.JsonSerializer.Serialize(edits);
        var back = System.Text.Json.JsonSerializer.Deserialize<Spyro2Spyro1Edits>(json)!;
        Check(back.Objects.Count(o => o.Objective == true) == 2 && !json.Contains("\"Objective\":null"), "saved and read back; ordinary objects write no flag");
        Check(Spyro2Objectives.In(null) == (0, 0), "no edits, none");
    }
}
