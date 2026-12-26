using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

/// <summary>Checks without any disc: the swim-water kind, which levels swim, the scene Create BIN compiles (swim floors on,
/// deadly water off, byte for byte the old water), the importer's marking and the controller's code.</summary>
static class SourceFree
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) throw new InvalidOperationException(what); }
    static void Refuse(Action a, string what) { try { a(); } catch (InvalidDataException) { checks++; return; } throw new InvalidOperationException(what); }

    public static int Run()
    {
        Kind();
        Rule();
        Prepare();
        Mark();
        Compile();
        Controller();
        Clear();
        WaterLighting();
        ShimmerStorage();
        Late();
        Swims();
        DiveAndDashStarts();
        SurfaceButtonHandoff();
        BubbleDepthPackets();
        WaterlinePackets();
        BreathingBubbles();
        DiveFloorContinuity();
        UnderwaterCamera();
        SwimFollowCamera();
        Sounds();
        SwimLoopEnvelope();
        SwimPauseRelease();
        SwimHurt();
        OwnPoseOutOfTheWater();
        Polish();
        Console.WriteLine($"SWIM_FREE_OK checks={checks}");
        return 0;
    }

    static void ShimmerStorage()
    {
        const uint program = 0x80089000, sector = 0x80110000, list = 0x80110100;
        const int files = 0x800, environment = files + 4, sectorAt = environment + 12;
        const int colours = 44, faces = 68, sectorSize = 84;
        byte[] level = new byte[sectorAt + sectorSize];
        void Word(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(level.AsSpan(offset), value);
        Word(0, 0x400); Word(4, 0x400);
        Word(8, files); Word(12, (uint)(level.Length - files));
        Word(files, 4);
        Word(environment, 12 + sectorSize); Word(environment + 4, 1); Word(environment + 8, 8);
        level[sectorAt + 20] = 4; level[sectorAt + 21] = 3; level[sectorAt + 22] = 1;
        uint[] initial = [0x603320, 0x123456, 0x507040, 0x70332A, 0xAB4567, 0x405060];
        for (int i = 0; i < initial.Length; i++) Word(sectorAt + colours + 4 * i, initial[i]);
        Word(sectorAt + faces + 4, 0x02000200);
        level[sectorAt + faces + 8] = 0x81;
        byte[] materials = [0, NativeSwimming.SwimLight];
        int slots = NativeSwimming.SwimShimmerSlots(level, materials);
        Check(slots == 4 && NativeSwimming.SwimShimmerSlots(level, null) == 0,
            "the cache counts each referenced native colour once per table and skips unmarked materials");
        int reserved = NativeSwimming.RoomNeededFor(level, materials);
        Check(reserved == NativeSwimming.RoomNeeded - 8 * (NativeSwimming.MaxShimmer - slots) &&
              NativeSwimming.RoomNeededFor(level, null) < reserved - 8 * slots,
            "campaigns reserve the measured colour cache and skip the light pass when no liquid colours are marked");

        Dictionary<string, uint> oldLabels = [], newLabels = [];
        var old = NativeSwimming.ControllerParts(program, 0x8007B000, 0x8007C100, schedule: false, oldLabels);
        var compact = NativeSwimming.ControllerParts(program, 0x8007B000, 0x8007C100,
            schedule: true, newLabels, shimmerSlots: slots);
        Check(old.Code.Length - compact.Code.Length >= 6000, "scheduling and exact cache allocation reclaim 6 KB for a sparse pool");
        ObjectivesCpu Start(byte[] code, uint data, int size)
        {
            var cpu = new ObjectivesCpu();
            cpu.Put(program, code);
            cpu.Put(sector, level.AsSpan(sectorAt, sectorSize));
            cpu.SetWord(NativeSwimming.SectorList, list);
            cpu.SetWord(NativeSwimming.SectorList + 4, 1);
            cpu.SetWord(list, sector);
            cpu.Put(data + (uint)(NativeSwimming.FramePacketsAt(size) - NativeSwimming.Materials), materials);
            return cpu;
        }
        var reference = Start(old.Code, old.Data, NativeSwimming.MaxShimmer);
        var packed = Start(compact.Code, compact.Data, slots);
        bool same = true, changed = false;
        for (int frame = 0; frame < 64; frame++)
        {
            reference.Call(oldLabels["shimmer"]);
            packed.Call(newLabels["shimmer"]);
            for (uint colour = 0; colour < initial.Length; colour++)
            {
                uint address = sector + colours + 4 * colour;
                same &= reference.Word(address) == packed.Word(address);
                changed |= packed.Word(address) != initial[colour];
            }
        }
        Check(same, "the packed native controller preserves the original colour wave");
        Check(changed && packed.Word(compact.Data + NativeSwimming.ShimmerCountOffset) == 4 &&
            packed.Word(sector + colours + 4) == initial[1] && packed.Word(sector + colours + 16) == initial[4],
            "each table animates its marked colours and keeps the other colours untouched");
    }

    static void SwimLoopEnvelope()
    {
        const uint at = 0x80089000, selector = 52, level = 4914;
        uint owner = NativeSwimPauseAudio.VoiceOwner;
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels);
        uint loop = labels["swim_loop"];
        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        cpu.Regs[16] = data;
        cpu.SetWord(data + NativeSwimming.DashDescriptorOffset, level << 16 | selector + 1);
        uint Voice(uint index) => NativeSwimming.SoundVoices + 28 * index;
        void SetVoice(uint index, uint source, uint volume)
        {
            uint row = Voice(index);
            cpu.SetWord(row, source);
            cpu.SetWord(row + 4, volume | volume << 16);
            cpu.SetByte(row + 13, (byte)selector);
            cpu.SetByte(row + 14, 17);
        }
        uint Gain(uint voice) => cpu.Word(Voice(voice) + 4) & 0xffff;
        uint Owner(uint voice) => cpu.Word(Voice(voice));
        var starts = new List<(uint Voice, uint Source, uint Level, uint Pitch)>();
        var stopped = new List<uint>();
        cpu.Handlers[NativeSwimming.PlaySound] = c =>
        {
            Check(c.Regs[4] == selector && c.Regs[6] == 16, "each swim loop uses the donor sample and level-preserving mixer mode");
            uint voice = (uint)Enumerable.Range(0, 24).First(i => Owner((uint)i) == 0);
            uint volume = c.Word(NativeSwimming.SoundVolume) & 0xffff;
            uint pitch = (c.Word(NativeSwimming.SoundOverride) & 2) != 0 ? c.Word(NativeSwimming.SoundPitch) & 0xffff : 743;
            SetVoice(voice, c.Regs[5], volume);
            starts.Add((voice, c.Regs[5], volume, pitch));
            return 0;
        };
        cpu.Handlers[NativeSwimming.StopSound] = c =>
        {
            uint voice = c.Regs[4];
            stopped.Add(voice);
            cpu.SetWord(Voice(voice), 0);
            cpu.SetByte(Voice(voice) + 14, 0);
            return 0;
        };
        void Tick(uint wants, int count = 1)
        {
            cpu.SetWord(data + NativeSwimming.SwimLoopWantedOffset, wants);
            for (int i = 0; i < count; i++) cpu.Call(loop);
        }
        const uint plunge = NativeSwimming.PlungeLoopBit, dash = NativeSwimming.DashLoopBit;
        Tick(plunge);
        Check(starts.Count == 0, "the plunge loop waits for the next update after entering the water");
        Tick(plunge);
        Check(starts.SequenceEqual(new[] {(0u, owner, level, 743u)}), "the original pitch and level begin the swim bed");
        Tick(plunge | dash);
        Tick(plunge);
        Check(starts.Count == 1, "a tap released before the dash starts leaves only the swim bed audible");
        Tick(plunge | dash, 2);
        Check(starts[1] == (1u, owner + 4, 719u, 997u) && Gain(0) == level,
            "the dash begins with a separate higher-pitched voice over the unchanged swim bed");
        Tick(plunge | dash, 24);
        Check(Gain(1) == 6238 && starts.Count == 2, "holding Square raises one dash voice to the donor's sustained level");
        Tick(plunge);
        Check(Owner(1) == owner + 8 && Gain(1) == 5214 && Gain(0) == level,
            "releasing Square begins the fade and keeps the swim bed playing");
        Tick(plunge | dash, 2);
        Check(Gain(1) == 3166 && starts[2] == (2u, owner + 4, 719u, 997u),
            "a quick re-press starts a new attack alongside the outgoing tail");
        SetVoice(1, 0x80079000, 500);
        Tick(plunge, 8);
        Check(Owner(1) == 0x80079000 && Gain(1) == 500 && stopped.SequenceEqual(new[] { 2u }),
            "a stolen voice is untouched while the new dash tail expires");
        Tick(0, 8);
        Check(Owner(0) == 0 && stopped.SequenceEqual(new[] { 2u, 0u }), "surfacing fades the swim bed before stopping it");

        starts.Clear();
        Tick(plunge | dash);
        Check(starts.Count == 0, "an interrupted dash waits one update before playing again");
        Tick(plunge | dash, 4);
        Check(starts.SequenceEqual(new[] { (0u, owner + 4, 719u, 997u) }),
            "resuming a held dash after the mixer clears starts just the dash voice");
        SetVoice(0, 0, 0);
        Tick(plunge | dash);
        Check(starts.Count == 1, "a held dash still waits when its previously playing voice is cleared");
        Tick(plunge | dash);
        Check(starts.Count == 2 && starts[1] == (0u, owner + 4, 719u, 997u),
            "the lost dash restarts from its native attack level");
        Tick(plunge);
        Check(starts.Count == 2, "the swim bed waits one update after Square is released");
        Tick(plunge);
        Check(starts.Count == 3 && starts[2].Source == owner && starts[2].Level == level && starts[2].Pitch == 743,
            "releasing the restarted dash reacquires the underwater bed at its original level");
    }

    static void SwimPauseRelease()
    {
        var cpu = new ObjectivesCpu();
        cpu.Put(NativeSwimPauseAudio.Stub, NativeSwimPauseAudio.Program());
        cpu.Stubs[NativeSwimPauseAudio.StopEffectsExcept] = null;
        cpu.Stubs[NativeSwimPauseAudio.MixVoices] = null;
        uint owner = NativeSwimPauseAudio.VoiceOwner;
        uint Voice(uint index) => NativeSwimming.SoundVoices + NativeSwimming.SoundVoiceBytes * index;
        void SetVoice(uint index, uint source, uint gain, uint pitch, byte mode = NativeSwimming.ActiveSwimVoiceMode)
        {
            uint row = Voice(index);
            cpu.SetWord(row, source);
            cpu.SetWord(row + 4, gain | gain << 16);
            cpu.SetWord(row + 8, pitch);
            cpu.SetByte(row + 14, mode);
        }
        bool Has(uint index, uint source, uint gain, uint pitch) =>
            cpu.Word(Voice(index)) == source && cpu.Word(Voice(index) + 4) == (gain | gain << 16) &&
            cpu.Word(Voice(index) + 8) == pitch;

        uint fading = owner + NativeSwimming.FadingVoiceDelta, dashing = owner + NativeSwimming.DashVoiceDelta;
        SetVoice(0, owner, 4914, 743);
        SetVoice(4, dashing, 1800, 997, 19);
        SetVoice(6, fading, 1500, 997);
        SetVoice(7, NativeSwimming.SpyroX, 9800, 1200);
        SetVoice(9, owner, 300, 900, 5);
        SetVoice(18, dashing, 719, 997);
        SetVoice(23, fading, 110, 743);
        const uint spu = 0x1F801C00, mix = 0xC00;
        cpu.SetWord(NativeSwimPauseAudio.SpuRegisters, spu);
        cpu.SetWord(NativeSwimPauseAudio.EffectsGain, mix);
        cpu.SetWord(NativeSwimPauseAudio.PendingKeyOn, 1u << 18);
        cpu.SetWord(NativeSwimPauseAudio.PendingKeyOff, 1u << 23);
        cpu.Regs[4] = 0;
        cpu.Call(NativeSwimPauseAudio.Preserve);
        Check(cpu.Calls.Single().At == NativeSwimPauseAudio.StopEffectsExcept && cpu.Regs[4] == ((1u << 6) | (1u << 4) | 1),
            "pause keeps only active swim effects that have reached the SPU and are still playing");
        Check(Has(0, fading, 3890, 743) && Has(4, fading, 776, 997) && Has(6, fading, 476, 997) &&
              Has(7, NativeSwimming.SpyroX, 9800, 1200) && Has(9, owner, 300, 900) && Has(18, dashing, 719, 997),
            "pause lowers the tagged tails immediately and keeps them on their original channels at their original pitches");
        uint Stereo(uint gain)
        {
            uint scaled = gain * mix >> 12;
            return scaled | scaled << 16;
        }
        Check(cpu.Word(spu) == Stereo(3890) && cpu.Word(spu + 4 * 16) == Stereo(776) &&
              cpu.Word(spu + 6 * 16) == Stereo(476) && cpu.Word(spu + 7 * 16) == 0 && cpu.Word(spu + 18 * 16) == 0,
            "the first fade step reaches both SPU volume registers with the current effect gain before the menu draws");

        SetVoice(18, 0, 0, 0, 0);
        SetVoice(23, 0, 0, 0, 0);
        cpu.Call(NativeSwimPauseAudio.Update);
        Check(cpu.Calls.Last().At == NativeSwimPauseAudio.MixVoices && Has(0, fading, 3890, 743),
            "outside the pause menu the native mixer runs without changing the swim envelope");
        cpu.SetWord(NativeSwimming.GameState, 2);
        cpu.Call(NativeSwimPauseAudio.Update);
        Check(Has(0, fading, 2866, 743) && Has(4, fading, 0, 997) && Has(6, fading, 0, 997) &&
              Has(7, NativeSwimming.SpyroX, 9800, 1200) && Has(9, owner, 300, 900),
            "the paused mixer lowers both stereo channels by the donor's release step at their current pitches");

        SetVoice(6, 0, 1100, 800);
        cpu.SetWord(NativeSwimming.GameState, 3);
        var stopped = new List<uint>();
        cpu.Handlers[NativeSwimming.StopSound] = c =>
        {
            stopped.Add(c.Regs[4]);
            Check(c.Regs[5] == 4, "finishing a tail uses the stock per-voice stop and slot retirement");
            SetVoice(c.Regs[4], 0, 0, 0, 0);
            return 0;
        };
        for (int i = 0; i < 5; i++) cpu.Call(NativeSwimPauseAudio.Update);
        Check(stopped.SequenceEqual(new uint[] { 4, 0 }) && cpu.Calls.Last().At == NativeSwimPauseAudio.MixVoices &&
              Has(0, 0, 0, 0) && Has(4, 0, 0, 0) && Has(6, 0, 1100, 800),
            "the paused mixer retires the two quiet swim loops and leaves a slot reused by the menu alone");
    }

    /// <summary>Out of the water while the game still counts the fall that took him in as the pose shown: with his own animation put
    /// back, the pose shown and how it changes are his state's too. Else the game ends the fall on another animation: it asked for
    /// frame 29 of the yawn's 29 (0-28) and stopped (2026-12-23).</summary>
    static void OwnPoseOutOfTheWater()
    {
        const uint at = 0x80089000, package = 0x80110000, materials = 0x80120000, record = 0x80120020;
        const int yawnState = 39, yawn = 40, fallState = 6;
        foreach (bool ownPose in new[] { false, true })
        {
            Dictionary<string, uint> labels = [];
            var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels, ownPose: ownPose);
            var cpu = new ObjectivesCpu();
            cpu.Put(at, code);
            cpu.SetWord(NativeSwimming.PlayerPackage, package);
            cpu.SetWord(NativeSwimming.SpecialTable, materials);
            cpu.SetWord(materials, record);
            cpu.Stubs[NativeSwimming.FloorSearch] = 9500;
            cpu.Stubs[NativeSwimming.SetState] = null;
            cpu.SetWord(NativeSwimming.MovementState, yawnState);
            cpu.SetByte(NativeSwimming.StateAnimations + yawnState, yawn);
            cpu.SetByte(NativeSwimming.AnimationRecords + 4 * yawn + 3, 2);
            cpu.SetWord(NativeSwimming.SpyroX, 84200); cpu.SetWord(NativeSwimming.SpyroX + 4, 48800); cpu.SetWord(NativeSwimming.SpyroZ, 12000);
            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeSurface);
            for (uint part = 0; part < 6; part++) { cpu.SetByte(NativeSwimming.AnimationNow + part, NativeSwimming.TreadAnimation); cpu.SetByte(NativeSwimming.FrameNow + part, 9); }
            cpu.SetWord(NativeSwimming.PoseShown, fallState); cpu.SetWord(NativeSwimming.PoseChange, 4);
            cpu.Call(labels["swim"]);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == 0 && Enumerable.Range(0, 6).All(part =>
                    cpu.Byte(NativeSwimming.AnimationNow + (uint)part) == yawn && cpu.Byte(NativeSwimming.FrameNow + (uint)part) == 0) &&
                  cpu.Word(NativeSwimming.AnimationSpeed) == 2, "out of the water his own animation is back from its start");
            Check(ownPose ? cpu.Word(NativeSwimming.PoseShown) == yawnState && cpu.Word(NativeSwimming.PoseChange) == 0
                    : cpu.Word(NativeSwimming.PoseShown) == fallState && cpu.Word(NativeSwimming.PoseChange) == 4,
                "the pose shown is his state's own (a controller made before keeps its code)");
            // His own animation already on its way in: the game's change to it goes on.
            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeSurface);
            cpu.SetByte(NativeSwimming.AnimationNext, 3); cpu.SetWord(NativeSwimming.PoseShown, fallState); cpu.SetWord(NativeSwimming.PoseChange, 1);
            cpu.Call(labels["swim"]);
            Check(cpu.Byte(NativeSwimming.AnimationNext) == 3 && cpu.Word(NativeSwimming.PoseShown) == fallState && cpu.Word(NativeSwimming.PoseChange) == 1,
                "a change of his to another pose is left alone");
            // A swim of Spyro 2's left in his fields (a jump out of the water).
            cpu.SetWord(NativeSwimming.MovementState, 3); cpu.SetByte(NativeSwimming.StateAnimations + 3, 3);
            cpu.SetWord(data + NativeSwimming.ModeOffset, 0); cpu.SetWord(data + NativeSwimming.WantOffset, 0);
            for (uint part = 0; part < 6; part++) cpu.SetByte(NativeSwimming.AnimationNow + part, NativeSwimAnimations.SurfaceIdle);
            cpu.SetWord(NativeSwimming.PoseShown, fallState); cpu.SetWord(NativeSwimming.PoseChange, 3);
            cpu.Call(labels["swim"]);
            Check(Enumerable.Range(0, 6).All(part => cpu.Byte(NativeSwimming.AnimationNow + (uint)part) == 3) &&
                  cpu.Word(NativeSwimming.PoseShown) == (ownPose ? 3u : fallState) && cpu.Word(NativeSwimming.PoseChange) == (ownPose ? 0u : 3u),
                "a swim left in his fields goes, and the pose shown with it");
        }

        // The waiting poses: round the nine places, only the two states whose animations are his own.
        byte[] exe = new byte[0x60000];
        var table = exe.AsSpan((int)(NativeIdlePoses.Table - UniversalExeBindings.ExeBase));
        for (int i = 0; i < NativeIdlePoses.Stock.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(table[(4 * i)..], NativeIdlePoses.Stock[i]);
        NativeIdlePoses.PatchExe(exe);
        byte[] once = [.. exe];
        NativeIdlePoses.PatchExe(exe);
        Check(exe.AsSpan().SequenceEqual(once), "the waiting poses are set once");
        int[] animations = [19, 37, 38, 39, 40, 41, 42, 43, 44], states = [.. NativeIdlePoses.Stock];
        int[] level = [18, 19, 29, 40, .. NativeSwimAnimations.Ids];
        List<int> taken = [];
        foreach (int state in NativeIdlePoses.Own) if (level.Contains(animations[Array.IndexOf(states, state)])) taken.Add(animations[Array.IndexOf(states, state)]);
        Check(taken.Count > 1 && taken.All(a => a is 19 or 40) && Enumerable.Range(0, taken.Count).All(i => taken[i] != taken[(i + 1) % taken.Count]),
            "Spyro looks about and yawns in turn, never in a stroke");
        BinaryPrimitives.WriteInt32LittleEndian(table, 1);
        bool refused = false;
        try { NativeIdlePoses.PatchExe(exe); } catch (InvalidDataException) { refused = true; }
        Check(refused, "another program's table is not written over");
    }

    static void SwimHurt()
    {
        const uint at = 0x80089000, floor = 9500, package = 0x80110000;
        const uint materials = 0x80120000, record = 0x80120020;
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels);
        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        cpu.SetWord(NativeSwimming.PlayerPackage, package);
        cpu.SetWord(package + 0x38 + 4 * NativeSwimAnimations.SurfaceSwim, 0x80110100);
        cpu.SetWord(NativeSwimming.SpecialTable, materials);
        cpu.SetWord(materials, record);
        cpu.SetByte(record, NativeSwimming.SwimRecordType);
        cpu.Stubs[NativeSwimming.FloorSearch] = floor;
        cpu.Stubs[NativeSwimming.SetState] = null;

        cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.HurtState);
        cpu.SetWord(NativeSwimming.SpyroX, 84200);
        cpu.SetWord(NativeSwimming.SpyroX + 4, 48800);
        cpu.SetWord(NativeSwimming.SpyroZ, 8700);
        cpu.SetWord(data + NativeSwimming.LastXOffset, 84000);
        cpu.SetWord(data + NativeSwimming.LastXOffset + 4, 48800);
        cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeDive);
        cpu.SetWord(data + NativeSwimming.FloorOffset, floor);
        cpu.SetWord(data + NativeSwimming.TimerOffset, 40);
        cpu.SetWord(data + NativeSwimming.DashTicksOffset, 8);
        cpu.SetWord(data + NativeSwimming.DiveVoiceOffset, NativeSwimming.PlungeLoopBit);
        cpu.Call(labels["swim"]);
        Check(cpu.Calls.All(call => call.At != NativeSwimming.SetState) &&
              cpu.Word(NativeSwimming.SpyroX) == 84200 && cpu.Word(data + NativeSwimming.LastXOffset) == 84200
              && cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeDive &&
              cpu.Word(data + NativeSwimming.DashTicksOffset) == 0 &&
              cpu.Word(data + NativeSwimming.SwimLoopWantedOffset) == NativeSwimming.PlungeLoopBit,
            "the underwater hit keeps its knockback and underwater bed while ending the dash");

        byte[] hurt = [15, 15, 15, 15, 15, 15, 2, 3, 2, 3, 2, 3];
        cpu.Put(NativeSwimming.AnimationNow, hurt);
        cpu.SetWord(NativeSwimming.AnimationSpeed, 4);
        cpu.SetWord(data + NativeSwimming.WantOffset, NativeSwimAnimations.Dash);
        cpu.SetWord(data + NativeSwimming.PlayOffset, NativeSwimAnimations.Dash);
        cpu.SetWord(data + NativeSwimming.ShoreKindOffset, 2);
        cpu.Call(labels["pose"]);
        cpu.Call(labels["shore_pose"]);
        Check(Enumerable.Range(0, hurt.Length).All(i => cpu.Byte(NativeSwimming.AnimationNow + (uint)i) == hurt[i])
              && cpu.Word(NativeSwimming.AnimationSpeed) == 4 && cpu.Word(data + NativeSwimming.PlayOffset) == 0
              && cpu.Word(data + NativeSwimming.ShoreKindOffset) == 0,
            "damage arriving during the update paints the native hurt pose; the previous swim pose cannot crossfade over it");
        cpu.SetByte(NativeSwimming.StateAnimations + NativeSwimming.HurtState, 15);
        for (uint part = 0; part < 6; part++)
            cpu.SetByte(NativeSwimming.AnimationNow + part, NativeSwimAnimations.Dash);
        cpu.Call(labels["pose"]);
        Check(Enumerable.Range(0, 6).All(part => cpu.Byte(NativeSwimming.AnimationNow + (uint)part) == 15
                && cpu.Byte(NativeSwimming.FrameNow + (uint)part) == 0),
            "if the hit arrives while a dive pose is still in the render fields, the draw switches to the first native hurt frame");

        cpu.Calls.Clear();
        cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.StandState);
        cpu.Call(labels["swim"]);
        Check(cpu.Calls.Any(call => call.At == NativeSwimming.SetState && call.A0 == NativeSwimming.GlideState),
            "the controller restores the underwater glide when the host finishes the hit");

        cpu.Calls.Clear();
        cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.HurtState);
        cpu.SetWord(NativeSwimming.FloorZ, floor);
        cpu.SetWord(NativeSwimming.SpyroZ, floor + NativeSwimming.StandHeight);
        cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeSurface);
        cpu.SetWord(NativeSwimming.Held, 0x80);
        cpu.SetWord(NativeSwimming.Pressed, 0x80);
        cpu.Call(labels["swim"]);
        Check(cpu.Calls.All(call => call.At != NativeSwimming.SetState) &&
              cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
              cpu.Word(data + NativeSwimming.WantOffset) == 0,
            "a hit at the surface owns its animation even if the player presses Square");
    }

    static void DiveAndDashStarts()
    {
        const uint at = 0x80089000, package = 0x80100000, animation = 0x80102000;
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels);
        uint play = labels["play_swim"];

        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        cpu.SetWord(NativeSwimming.PlayerPackage, package);
        cpu.SetWord(animation, 10);  // Keyframe count of the destination swim.
        foreach (int id in NativeSwimAnimations.Ids) cpu.SetWord(package + 0x38 + (uint)(4 * id), animation);

        void Set(int offset, int value) => cpu.SetByte(data + (uint)offset, (byte)value);
        byte Get(int offset) => cpu.Byte(data + (uint)offset);
        void Start(int previous, int wanted, int frame, int elapsed, bool passive = false, bool half = false)
        {
            cpu.Regs[15] = data;
            cpu.SetWord(data + NativeSwimming.WantOffset, (uint)wanted);
            cpu.SetWord(data + NativeSwimming.EntryOffset, passive ? 1u : 0u);
            cpu.SetWord(data + NativeSwimming.DashTicksOffset, NativeSwimming.FirstDashUpdates);
            Set(NativeSwimming.AnimationPlanOffset, half ? 1 : 0);
            Set(NativeSwimming.PlayCur, previous);
            Set(NativeSwimming.PlayNext, previous);
            Set(NativeSwimming.PlayCurFrame, frame);
            Set(NativeSwimming.PlayNextFrame, frame + 1);
            Set(NativeSwimming.PlayElapsed, elapsed);
            cpu.Call(play);
        }

        int idle = NativeSwimAnimations.SurfaceIdle, dive = NativeSwimAnimations.Dive, dash = NativeSwimAnimations.Dash;
        Start(idle, dive, 2, 1);
        Check(Get(NativeSwimming.PlayCur) == idle && Get(NativeSwimming.PlayCurFrame) == 2 &&
              Get(NativeSwimming.PlayNext) == dive && Get(NativeSwimming.PlayNextFrame) == 0 &&
              Get(NativeSwimming.PlayPhase) == 8, "a deliberate dive blends a quarter of the way on the input update");
        for (int tick = 0; tick < 3; tick++) cpu.Call(play);
        Check(Get(NativeSwimming.PlayCur) == dive && Get(NativeSwimming.PlayCurFrame) == 0,
            "the deliberate dive reaches its first full keyframe three updates after input");
        Start(idle, dive, 2, 4);
        Check(Get(NativeSwimming.PlayCurFrame) == 3 && Get(NativeSwimming.PlayPhase) == 8,
            "a dive uses the next surface keyframe if its interval ends on the input update");
        Start(NativeSwimAnimations.UnderIdle, dash, 2, 1, half: true);
        Check(Get(NativeSwimming.PlayCurFrame) == 2 && Get(NativeSwimming.PlayNext) == dash && Get(NativeSwimming.PlayPhase) == 8,
            "the compact animation blends into the first dash pose on the input update");
        Start(idle, dive, 2, 1, passive: true);
        Check(Get(NativeSwimming.PlayNext) == idle && Get(NativeSwimming.PlayCurFrame) == 2,
            "an airborne entry follows the regular transition clock");
    }

    static void SurfaceButtonHandoff()
    {
        const uint at = 0x80089000, levelUpdate = 0x8007B000, floor = 9000, table = 0x80180000, record = 0x80180200;
        const uint square = NativeSwimming.DiveButton, cross = 0x40, circle = 0x20;
        foreach (uint particles in new[] { 0u, 0x8007C100u })
        {
            var (code, _, data, _) = NativeSwimming.ControllerParts(at, levelUpdate, particles, schedule: true, cacheGlobals: true);
            var cpu = new ObjectivesCpu();
            cpu.Put(at, code);
            cpu.Stubs[levelUpdate] = null;
            cpu.Stubs[NativeSwimming.PlaySound] = 0;
            cpu.Stubs[0x80016C58] = 0;
            cpu.Stubs[0x80016CB0] = 4096;
            cpu.Handlers[NativeSwimming.SetState] = c =>
            {
                c.SetWord(NativeSwimming.MovementState, c.Regs[4]);
                return 0;
            };
            cpu.Handlers[NativeSwimming.FloorSearch] = c => c.Word(c.Regs[4] + 8) >= floor ? floor : floor - 2000;
            cpu.SetWord(NativeSwimming.SpecialTable, table);
            cpu.SetWord(table, record);
            cpu.SetByte(record, NativeSwimming.SwimRecordType);
            cpu.SetWord(NativeSwimming.FloorZ, floor);
            cpu.SetWord(NativeSwimming.SpyroZ, floor);
            cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.GlideState);
            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeDive);
            cpu.SetWord(data + NativeSwimming.FloorOffset, floor);

            void Update(uint held, uint pressed)
            {
                cpu.SetWord(NativeSwimming.Held, held);
                cpu.SetWord(NativeSwimming.Pressed, pressed);
                cpu.Regs[22] = 0x12345678;
                cpu.Regs[23] = 0x76543210;
                cpu.Call(at);
                Check(cpu.Regs[22] == 0x12345678 && cpu.Regs[23] == 0x76543210,
                    "the swimming update preserves its caller's saved registers");
            }

            Update(cross | square | circle, cross | square | circle);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
                  cpu.Word(data + NativeSwimming.LockOffset) == (cross | square) &&
                  cpu.Word(NativeSwimming.Held) == cross && cpu.Word(NativeSwimming.Pressed) == 0,
                "surfacing with Cross held suppresses the native jump press and keeps the raw held button");

            Update(cross | square, cross | square);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
                  cpu.Word(NativeSwimming.Held) == cross && cpu.Word(NativeSwimming.Pressed) == 0,
                "the surface keeps blocking jump presses until Cross is released");

            Update(square, square);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
                  cpu.Word(data + NativeSwimming.LockOffset) == square && cpu.Word(NativeSwimming.Held) == 0,
                "a square press synthesized while the button is still held cannot start another dive");

            Update(square | cross, cross);
            Check(cpu.Word(NativeSwimming.Pressed) == cross,
                "a new Cross press after release reaches the native player update");
            cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.JumpState);
            Update(square | cross, cross);
            Check(cpu.Word(data + NativeSwimming.WaterJumpPendingOffset) == 1,
                "the square latch still allows a new surface jump");
            cpu.SetWord(data + NativeSwimming.WaterJumpPendingOffset, 0);
            cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.StandState);

            Update(0, square);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
                  cpu.Word(data + NativeSwimming.LockOffset) == 0,
                "releasing square clears its latch without starting a dive");
            Update(square, square);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeDive &&
                  cpu.Word(NativeSwimming.Held) == 0,
                "pressing square again starts the deliberate dive");

            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeSurface);
            cpu.SetWord(data + NativeSwimming.LockOffset, square);
            cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.StandState);
            cpu.SetWord(NativeSwimming.FloorFlag, 0x3f);
            cpu.SetWord(NativeSwimming.SpyroZ, floor + 2000);
            Update(square, square);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == 0 &&
                  cpu.Word(data + NativeSwimming.LockOffset) == 0 &&
                  cpu.Word(NativeSwimming.Held) == square && cpu.Word(NativeSwimming.Pressed) == square,
                "leaving the pool restores the stock charge controls");

            const uint floorNormal = 0x80077368;
            var originalSearch = cpu.Handlers[NativeSwimming.FloorSearch];
            cpu.SetWord(NativeSwimming.SpyroZ, floor + NativeSwimming.StandHeight);
            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeSurface);
            cpu.Handlers[NativeSwimming.FloorSearch] = c =>
            {
                c.SetWord(NativeSwimming.FloorFlag, 0x3f);
                c.SetWord(floorNormal, 0x1111);
                return floor;
            };
            cpu.SetWord(floorNormal, 0x2222);
            Update(square, square);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeDry &&
                  cpu.Word(NativeSwimming.Held) == square && cpu.Word(floorNormal) == 0x2222,
                "walking onto a bank level with the pool floor exits swimming and keeps the stock floor result");

            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeSurface);
            cpu.Handlers[NativeSwimming.FloorSearch] = c =>
            {
                c.SetWord(NativeSwimming.FloorFlag, 0);
                c.SetWord(floorNormal, 0x1111);
                return floor;
            };
            Update(0, 0);
            Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
                  cpu.Word(NativeSwimming.FloorFlag) == 0x3f && cpu.Word(floorNormal) == 0x2222,
                "the shoreline retains swimming when the center is still over the pool");
            cpu.Handlers[NativeSwimming.FloorSearch] = originalSearch;
            cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeDry);

            if (particles != 0)
            {
                const uint splashCue = 76, contactCue = 81, volume = 3276;
                cpu.SetWord(data + NativeSwimming.SplashDescriptorOffset, (volume << 16) | (splashCue + 1));
                cpu.SetWord(data + NativeSwimming.WaterReentryDescriptorOffset, (volume << 16) | (contactCue + 1));
                cpu.SetWord(NativeSwimming.FloorFlag, 0);
                cpu.SetWord(NativeSwimming.SpyroX, 13200);
                cpu.SetWord(NativeSwimming.SpyroX + 4, 10800);
                cpu.SetWord(NativeSwimming.SpyroZ, floor + NativeSwimming.StandHeight);
                cpu.Calls.Clear();
                Update(0, 0);
                Update(0, 0);
                var cues = cpu.Calls.Where(c => c.At == NativeSwimming.PlaySound).ToArray();
                Check(cues.Length == 1 && cues[0].A0 == contactCue && cues[0].A2 == 16 &&
                      cpu.Word(NativeSwimming.SoundVolume) == (volume << 16 | volume),
                    "walking onto the swim floor plays the player contact cue once at its authored gain");
                Check(cpu.Word(data + NativeSwimming.ModeOffset) == NativeSwimming.ModeSurface &&
                      cpu.Word(data + NativeSwimming.SprayKindOffset) == NativeSwimming.LandingSpray &&
                      cpu.Word(data + NativeSwimming.DiveSprayAge) == 1 &&
                      cpu.Word(data + NativeSwimming.DiveSprayOrigin) == 13200 &&
                      cpu.Word(data + NativeSwimming.DiveSprayOrigin + 4) == 10800 &&
                      cpu.Word(data + NativeSwimming.DiveSprayOrigin + 8) == floor + NativeSwimming.WaterOverFloor,
                    "the grounded contact starts the landing spray at the visible waterline");

                const uint soundMap = 0x80181000, stockSplash = 27;
                cpu.SetWord(data + NativeSwimming.ModeOffset, 0);
                cpu.SetWord(data + NativeSwimming.SplashDescriptorOffset, 0);
                cpu.SetWord(data + NativeSwimming.WaterReentryDescriptorOffset, 0);
                cpu.SetWord(NativeSwimming.SoundMap, soundMap);
                cpu.SetByte(soundMap + NativeSwimming.SplashSound, (byte)stockSplash);
                cpu.Calls.Clear();
                Update(0, 0);
                Check(cpu.Calls.Count(call => call.At == NativeSwimming.PlaySound && call.A0 == stockSplash) == 1,
                    "the grounded contact falls back to Spyro the Dragon's own splash without imported audio");
            }
        }
    }

    static void BubbleDepthPackets()
    {
        const uint at = 0x80089000, cursor = 0x80190000, end = 0x801A3BB0, buckets = 0x801BFBB8;
        var (code, _, data, late) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100);
        const uint bucketShift = 0x000529C2; // srl a1, a1, 7
        uint lowerBound = UniversalMips.EncodeI(11, 5, 8, 3);
        uint packet = Enumerable.Range((int)((late - at) / 4), (int)((data - late) / 4) - 1)
            .Where(i => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan(4 * i)) == bucketShift
                && BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan(4 * (i + 1))) == lowerBound)
            .Select(i => at + (uint)(4 * i)).Single();

        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        cpu.SetWord(NativeSwimBubbleDepth.DrawCursor, cursor);
        cpu.SetWord(NativeSwimBubbleDepth.DrawEnd, end);
        cpu.SetWord(NativeSwimBubbleDepth.DepthBuckets, buckets);
        uint Bucket(uint depth) => buckets + (depth >> NativeSwimBubbleDepth.DepthShift) * 8;
        uint Allocate(uint count, uint depth)
        {
            cpu.Regs[4] = count;
            cpu.Regs[5] = depth;
            cpu.Call(packet);
            return cpu.Regs[4];
        }

        const uint opaque = cursor - 64, near = 2048, far = 4096;
        cpu.SetWord(Bucket(near), opaque);
        cpu.SetWord(Bucket(near) + 4, opaque);
        cpu.SetWord(opaque, 0x09000000);
        Check(Allocate(8, far) == cursor && cpu.Word(Bucket(far)) == cursor &&
              cpu.Word(Bucket(far) + 4) == cursor && cpu.Word(cursor) == 0x07000000 &&
              cpu.Word(Bucket(near)) == opaque, "a bubble behind the foreground enters its own depth bucket");
        Check(Allocate(35, near) == cursor + 32 && cpu.Word(Bucket(near) + 4) == opaque &&
              cpu.Word(opaque) == (0x09000000 | ((cursor + 32) & 0xFFFFFF)) &&
              cpu.Word(cursor + 32) == 0x22000000, "the companion bubble links after the scene packet without changing its word count");

        uint almostFull = end - NativeSwimBubbleDepth.PacketReserve - 16;
        cpu.SetWord(NativeSwimBubbleDepth.DrawCursor, almostFull);
        Check(Allocate(8, far) == 0 && cpu.Word(NativeSwimBubbleDepth.DrawCursor) == almostFull &&
              cpu.Word(Bucket(far)) == cursor, "the scene keeps its own buffer reserve when a bubble would run into it");
        Check(Allocate(8, 256) == 0 && Allocate(8, 32768) == 0, "bubbles outside the depth table are culled");

        const uint draw = 0x80092000;
        cpu.Put(NativeSwimBubbleDepth.Stub, NativeSwimBubbleDepth.Program());
        cpu.Stubs[draw] = null;
        cpu.Stubs[NativeSwimBubbleDepth.ParticleDraw] = null;
        cpu.SetWord(NativeSwimBubbleDepth.Callback, draw);
        cpu.SetWord(NativeSwimBubbleDepth.OwnerLevel, 71);
        cpu.SetWord(NativeSwimBubbleDepth.CurrentLevel, 11);
        cpu.Call(NativeSwimBubbleDepth.Stub);
        Check(cpu.Calls.Select(call => call.At).SequenceEqual(new[] { NativeSwimBubbleDepth.ParticleDraw }),
            "a different level cannot call the swimmer's draw routine");
        cpu.Calls.Clear();
        cpu.SetWord(NativeSwimBubbleDepth.CurrentLevel, 71);
        cpu.Call(NativeSwimBubbleDepth.Stub);
        Check(cpu.Calls.Select(call => call.At).SequenceEqual(new[] { draw, NativeSwimBubbleDepth.ParticleDraw }),
            "a live swimming level draws its bubbles before the native particle pass");
        cpu.Calls.Clear();
        cpu.SetWord(NativeSwimming.GameState, 1);
        cpu.Call(NativeSwimBubbleDepth.Stub);
        Check(cpu.Calls.Select(call => call.At).SequenceEqual(new[] { NativeSwimBubbleDepth.ParticleDraw }),
            "a suspended game uses the stock renderer");
    }

    static void WaterlinePackets()
    {
        const uint at = 0x80089000, arena = 0x80100400, floor = 10000;
        const uint end = arena + NativeSwimming.PrimAreaBytes;
        uint[] Run(bool schedule)
        {
            Dictionary<string, uint> labels = [];
            var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule, labels);
            var cpu = new ObjectivesCpu();
            cpu.Put(at, code);
            cpu.SetWord(end, 0x12345678);
            cpu.SetWord(data + NativeSwimming.PrimCursorOffset, arena);
            cpu.SetWord(data + NativeSwimming.FloorOffset, floor);
            cpu.Regs[16] = data;
            cpu.Regs[17] = NativeSwimming.ModeSurface;
            cpu.SetWord(NativeSwimming.MovementState, NativeSwimming.JumpState);
            cpu.SetWord(NativeSwimming.CameraZ, floor + NativeSwimming.WaterOverFloor + 128);
            cpu.SetWord(data + NativeSwimming.DiveSprayOrigin + 8, floor + NativeSwimming.WaterOverFloor);
            cpu.SetWord(data + NativeSwimming.DiveSprayAge, 3);
            cpu.SetWord(data + NativeSwimming.DiveSprayCos, 4096);
            cpu.SetWord(data + NativeSwimming.SprayKindOffset, NativeSwimming.LandingSpray);
            cpu.SetWord(data + NativeSwimming.SprayTexturePaletteOffset, 0x1E000000);
            cpu.SetWord(data + NativeSwimming.SprayTexturePageOffset, 0x00800000);
            for (uint i = 0; i < NativeSwimming.Ripples; i++)
            {
                uint record = data + NativeSwimming.RipplesOffset + i * 16;
                cpu.SetWord(record, i * 96); cpu.SetWord(record + 4, i * 64);
                cpu.SetWord(record + 12, 25 - 13 * i);
            }
            cpu.Handlers[NativeSwimming.Project] = state =>
            {
                uint point = state.Regs[5], result = state.Regs[4];
                int x = (int)state.Word(point), y = (int)state.Word(point + 4);
                state.SetWord(result, (uint)(250 + x / 30 + y / 55));
                state.SetWord(result + 4, (uint)(105 + x / 89 - y / 32));
                state.SetWord(result + 8, 2048);
                return 0;
            };
            cpu.Call(labels["ripples"]);
            cpu.Call(labels["spray"]);

            uint cursor = cpu.Word(data + NativeSwimming.PrimCursorOffset);
            if (schedule)
                Check(cursor <= end && cpu.Word(end) == 0x12345678,
                    "two fully drawn wakes and the largest textured spray fit the next-frame buffer");
            uint packet = cpu.Word(data + NativeSwimming.PrimFirstOffset);
            var commands = new List<uint>();
            while (packet != 0)
            {
                uint tag = cpu.Word(packet), count = tag >> 24, next = tag & 0xFFFFFF;
                uint after = packet + 4 + count * 4;
                Check(after <= cursor && (next == 0 ? after == cursor : next == (after & 0xFFFFFF)),
                    "the packet links preserve the GPU command count and terminate at the drawing cursor");
                for (uint i = 1; i <= count; i++) commands.Add(cpu.Word(packet + i * 4));
                packet = next == 0 ? 0 : 0x80000000 | next;
            }
            return commands.ToArray();
        }
        var previous = Run(false);
        var compact = Run(true);
        Check(compact.SequenceEqual(previous) &&
              compact.Length == 1 + NativeSwimming.Ripples * NativeSwimming.RippleSides * (NativeSwimming.RipplePacketWords - 1)
                + NativeSwimming.LandingSprayCount * (NativeSwimSpray.PacketWords - 1),
            "the compact renderer submits identical wake segments and spray commands in draw order");
    }

    static void DiveFloorContinuity()
    {
        const uint at = 0x80089000, floor = 9000, x = 84000, y = 70000;
        const uint specialTable = 0x80180000, swimRecord = 0x80180200, dryRecord = 0x80180210;
        uint[] floorResults = [0x80077368, 0x8007736C, 0x80077370, 0x800757E4, 0x80075808, NativeSwimming.FloorFlag, 0x80076B88];
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels);
        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        cpu.Regs[16] = data;
        cpu.SetWord(NativeSwimming.SpecialTable, specialTable);
        cpu.SetWord(specialTable, swimRecord);
        cpu.SetWord(specialTable + 4, dryRecord);
        cpu.SetByte(swimRecord, NativeSwimming.SwimRecordType);
        cpu.SetByte(dryRecord, 0);

        uint height = 0, flag = 0;
        Func<uint, uint, (uint Height, uint Flag)> ground = (_, _) => (height, flag);
        var samples = new List<(uint X, uint Y, uint Z, uint Range)>();
        cpu.Handlers[NativeSwimming.FloorSearch] = state =>
        {
            uint point = state.Regs[4];
            (uint a, uint b) = (state.Word(point), state.Word(point + 4));
            samples.Add((a, b, state.Word(point + 8), state.Regs[5]));
            foreach (uint field in floorResults) state.SetWord(field, 0);
            var result = ground(a, b);
            state.SetWord(NativeSwimming.FloorFlag, result.Flag);
            state.Regs[10] = 0xFFFFFFFF; // A native query may clobber the caller's temporaries.
            return result.Height;
        };
        cpu.Handlers[labels["kept"]] = state =>
        {
            state.Regs[31] = ObjectivesCpu.Return;
            return 0;
        };
        cpu.SetWord(data + NativeSwimming.FloorOffset, floor);
        cpu.SetWord(data + NativeSwimming.LastXOffset, x);
        cpu.SetWord(data + NativeSwimming.LastXOffset + 4, y);

        (uint X, uint Y, uint Floor) Move(uint newX, uint newY)
        {
            samples.Clear();
            cpu.SetWord(NativeSwimming.SpyroX, newX);
            cpu.SetWord(NativeSwimming.SpyroX + 4, newY);
            for (int i = 0; i < floorResults.Length; i++) cpu.SetWord(floorResults[i], (uint)(53 + i));
            cpu.Call(labels["nodrift"]);
            return (cpu.Word(NativeSwimming.SpyroX), cpu.Word(NativeSwimming.SpyroX + 4),
                cpu.Word(data + NativeSwimming.FloorOffset));
        }

        height = floor + 24;
        Check(Move(x + 64, y) == (x + 64, y, height),
            "a small uphill step stays submerged in the connected pool and follows the new swim floor");
        Check(samples.SequenceEqual(new[] { (x + 64, y, floor + 64, 128u) }),
            "an underwater step samples the native collision at its destination within the previous floor's layer");
        Check(floorResults.Select((field, i) => cpu.Word(field) == 53 + (uint)i).All(kept => kept),
            "water steps preserve the native collision results");

        height = floor + 48;
        Check(Move(x + 128, y) == (x + 128, y, height) &&
            samples.SequenceEqual(new[] { (x + 128, y, floor + 24 + 64, 128u) }),
            "successive steps use the last accepted water height");
        height = floor - 8;
        Check(Move(x + 192, y) == (x + 192, y, height),
            "a downhill step can remain in the same pool");

        ground = (a, b) => b == y ? (floor, 0u) : (floor, 1u);
        Check(Move(x + 256, y + 64) == (x + 256, y, floor) &&
            cpu.Word(data + NativeSwimming.LastXOffset) == x + 256 &&
            cpu.Word(data + NativeSwimming.LastXOffset + 4) == y,
            "a dry diagonal still slides along the wet bank and updates its accepted position and floor");

        ground = (a, b) => a == x + 256 ? (floor - 36, 0u) : (0u, 0x3Fu);
        Check(Move(x + 320, y + 64) == (x + 256, y + 64, floor - 36),
            "the other slide axis follows the connected floor when it is the only wet route");

        ground = (_, _) => (floor + 60, 0u);
        cpu.SetWord(NativeSwimming.Speed, 1234);
        Check(Move(x + 320, y + 128) == (x + 256, y + 64, floor - 36) &&
            cpu.Word(NativeSwimming.Speed) == 0 && samples.Count == 3,
            "an isolated higher water layer still blocks an underwater crossing");
    }

    static void UnderwaterCamera()
    {
        const uint at = 0x80089000, floor = 9000, eyeX = NativeSwimming.CameraZ - 8;
        const uint specialTable = 0x80180000, swimRecord = 0x80180200;
        uint[] floorResults = [0x80077368, 0x8007736C, 0x80077370, 0x800757E4, 0x80075808, NativeSwimming.FloorFlag, 0x80076B88];
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels, swimView: false);
        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        uint camera = labels["clear_swim_camera"];

        cpu.Regs[16] = data;
        cpu.SetWord(data + NativeSwimming.FloorOffset, floor);
        cpu.SetWord(NativeSwimming.SpyroX, 84000); cpu.SetWord(NativeSwimming.SpyroX + 4, 70000);
        cpu.SetWord(NativeSwimming.SpecialTable, specialTable);
        cpu.SetWord(specialTable, swimRecord);
        cpu.SetByte(swimRecord, NativeSwimming.SwimRecordType);
        cpu.SetWord(NativeSwimming.CameraWorkZ, 8123);
        cpu.SetWord(NativeSwimming.CameraPitchNow, 91);
        bool bank = false, empty = false, grade = false, dryBetween = false;
        var samples = new List<(uint X, uint Y, uint Z, uint Range)>();
        cpu.Handlers[NativeSwimming.FloorSearch] = state =>
        {
            uint point = state.Regs[4];
            uint x = state.Word(point);
            uint z = state.Word(point + 8);
            samples.Add((x, state.Word(point + 4), z, state.Regs[5]));
            foreach (uint field in floorResults) state.SetWord(field, 0);
            if (z == floor + 320)
            {
                if (empty || ((bank || dryBetween) && x == 82000)) return 0;
                return grade ? floor - (84000 - x) * 48 / 1000 : floor;
            }
            if (grade) return 8500;
            return bank ? x == 80000 ? 8965u : 8600u : 8750u;
        };

        (uint X, uint Y, uint Z) View(uint mode, uint z)
        {
            samples.Clear();
            cpu.Regs[17] = mode;
            cpu.SetWord(eyeX, 80000); cpu.SetWord(eyeX + 4, 72000); cpu.SetWord(eyeX + 8, z);
            for (int i = 0; i < floorResults.Length; i++) cpu.SetWord(floorResults[i], (uint)(45 + i));
            cpu.Call(camera);
            Check(floorResults.Select((field, i) => cpu.Word(field) == 45 + (uint)i).All(kept => kept),
                "the camera queries preserve the stock collision results");
            Check(cpu.Word(NativeSwimming.CameraWorkZ) == 8123 && cpu.Word(NativeSwimming.CameraPitchNow) == 91,
                "clearance preserves the stock camera target and orientation");
            return (cpu.Word(eyeX), cpu.Word(eyeX + 4), cpu.Word(eyeX + 8));
        }

        Check(View(NativeSwimming.ModeSurface, 8500) == (80000u, 72000u, 8500u) && samples.Count == 0,
            "surface swimming keeps the stock view");
        Check(View(NativeSwimming.ModeDive, 9390) == (80000u, 72000u, 9390u) && samples.Count == 0,
            "the dive camera can follow across the waterline");
        Check(View(NativeSwimming.ModeDive, 9150) == (80000u, 72000u, 9150u), "an unobstructed underwater view is kept");
        Check(View(NativeSwimming.ModeDive, 8500) == (80000u, 72000u, 8750u + NativeSwimming.CameraBedClearance) &&
            samples.SequenceEqual(new[] { (80000u, 72000u, floor + 320, 640u), (80000u, 72000u, floor - 32, (uint)NativeSwimming.DeepSearch) }),
            "a low camera lifts from the solid bed under the artificial swim floor");
        bank = true;
        Check(View(NativeSwimming.ModeDive, 8500) == (83000u, 70500u, 8600u + NativeSwimming.CameraBedClearance) &&
            samples.Select(sample => sample.X).SequenceEqual(new[] { 80000u, 80000u, 82000u, 83000u, 83000u }),
            "a shelf and dry bank retract the camera toward the swimmer until it has room");
        empty = true;
        Check(View(NativeSwimming.ModeDive, 8500) == (84000u, 70000u, floor + NativeSwimming.WaterOverFloor + NativeSwimming.CameraOverWater) &&
            samples.Select(sample => sample.X).SequenceEqual(new[] { 80000u, 82000u, 83000u, 84000u }),
            "the camera falls back above the water after four obstructed positions");
        bank = empty = false;
        grade = true;
        Check(View(NativeSwimming.ModeDive, 8500) == (80000u, 72000u, 8500u + NativeSwimming.CameraBedClearance) &&
            samples.Last().Z == floor - 192 - 32,
            "the camera keeps its position over the connected grade and samples the bed below its local water height");
        dryBetween = true;
        Check(View(NativeSwimming.ModeDive, 8500).X == 83000 &&
            samples.Any(sample => sample.X == 82000),
            "a dry midpoint keeps the camera on Spyro's side of a gap between the water columns");
    }

    static void SwimFollowCamera()
    {
        const uint at = 0x80089000, floor = 9000, eye = NativeSwimming.CameraZ - 8, work = NativeSwimming.CameraWorkZ - 8;
        const uint x = 84000, y = 70000, table = 0x80180000, record = 0x80180200;
        uint[] collision = [0x80077368, 0x8007736C, 0x80077370, 0x800757E4, 0x80075808, NativeSwimming.FloorFlag, 0x80076B88];
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels);
        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        cpu.Regs[16] = data;
        cpu.SetWord(data + NativeSwimming.FloorOffset, floor);
        cpu.SetWord(NativeSwimming.SpyroX, x); cpu.SetWord(NativeSwimming.SpyroX + 4, y);
        cpu.SetWord(NativeSwimming.SpecialTable, table); cpu.SetWord(table, record);
        cpu.SetByte(record, NativeSwimming.SwimRecordType);
        cpu.Handlers[0x80016C58] = s => (s.Regs[4] & 4095) == 1024 ? 4096u : 0u;
        cpu.Handlers[0x80016CB0] = s => (s.Regs[4] & 4095) switch { 0 => 4096u, 2048 => unchecked((uint)-4096), _ => 0u };
        uint dry = 0;
        bool bank = false;
        var queries = new List<uint>();
        cpu.Handlers[NativeSwimming.FloorSearch] = s =>
        {
            uint q = s.Regs[4], column = s.Word(q);
            queries.Add(column);
            foreach (uint field in collision) s.SetWord(field, 0);
            uint z = s.Word(q + 8);
            if (z > floor + 320) return 9670;
            if (z == floor + 320) return bank || column == dry ? 0 : floor;
            return 7000;
        };
        (uint X, uint Y, uint Z) Point(uint address) =>
            (cpu.Word(address), cpu.Word(address + 4), cpu.Word(address + 8));
        (uint X, uint Y, uint Z) View(uint mode, uint dx, uint z, uint heading = 0, uint swimmer = 7800)
        {
            queries.Clear();
            cpu.Regs[17] = mode;
            cpu.SetWord(NativeSwimming.SpyroX + 8, swimmer);
            cpu.SetWord(NativeSwimming.CameraPitchNow - 4, heading);
            cpu.SetWord(NativeSwimming.CameraPitchNow, 37);
            cpu.SetWord(eye + 0x24, (490u << 16) | 17u);
            cpu.SetWord(eye, x + dx); cpu.SetWord(eye + 4, y); cpu.SetWord(eye + 8, z);
            cpu.SetWord(work, 123); cpu.SetWord(work + 4, 456); cpu.SetWord(work + 8, 789);
            for (int i = 0; i < collision.Length; i++) cpu.SetWord(collision[i], (uint)(99 + i));
            cpu.Call(labels["clear_swim_camera"]);
            Check(collision.Select((field, i) => cpu.Word(field) == 99 + (uint)i).All(v => v) &&
                cpu.Regs[29] == ObjectivesCpu.Stack && Point(NativeSwimming.SpyroX) == (x, y, swimmer),
                "follow camera leaves contact results, stack and swimmer intact");
            return Point(eye);
        }
        Check(View(NativeSwimming.ModeDry, 0, 9500) == (x, y, 9500u) && queries.Count == 0, "land cameras stay native");
        Check(View(NativeSwimming.ModeSurface, 2380, 9900, swimmer: 9360) == (x + 2380, y, 9900u) && queries.Count == 0 &&
            Point(work) == (123u, 456u, 789u), "steady surface play keeps the game's own orbit");
        Check(View(NativeSwimming.ModeDive, 2100, 9400, swimmer: 8950) == (x + 2100, y, 9400u) && queries.Count == 0,
            "a shallow entry can still show the splash");
        Check(View(NativeSwimming.ModeDive, 1900, 9900, swimmer: 8850) == (x + 1536, y, 8960u) &&
            cpu.Word(NativeSwimming.CameraPitchNow) == 55,
            "crossing the swim plane brings the camera under it before the water covers the player");
        Check(View(NativeSwimming.ModeDive, 2400, 6600) == (x + 2400, y, 7320u) &&
            Point(work) == (123u, 456u, 789u) && cpu.Word(NativeSwimming.CameraPitchNow) == 37,
            "a normal underwater orbit only needs height clearance from the bed");
        Check(View(NativeSwimming.ModeDive, 2400, 9630) == (x + 1536, y, 8184u) && Point(eye) == Point(work),
            "a deep swimmer pulls the eye below an obstructing surface");
        Check(cpu.Word(eye + 0x24) == (NativeSwimming.CameraPitchHigh << 16 | 17u),
            "the recovered eye and rendered pitch arrive together without overwriting camera roll");
        Check(View(NativeSwimming.ModeSurface, 0, 9480, 1024, 9360) == (x, y - 1536, 9768u) && Point(eye) == Point(work),
            "a collapsed surface view recovers along the camera yaw even without motion");
        Check(View(NativeSwimming.ModeDive, 12, 8100, 2048) == (x - 1536, y, 8184u) && Point(eye) == Point(work),
            "opposite yaw gives the opposite shoulder despite a misleading last eye position");
        dry = x + 1200;
        Check(View(NativeSwimming.ModeDive, 2400, 8250) == (x + 1536, y, 8184u) && queries.Contains(dry),
            "a dry midpoint blocks the view between two level water columns");
        dry = x + 1536;
        Check(View(NativeSwimming.ModeDive, 0, 8200) == (x + 768, y, 8184u),
            "a nearer wet point keeps separation in a narrow channel");
        bank = true;
        Check(View(NativeSwimming.ModeSurface, 0, 9400, swimmer: 9360) == (x + 768, y, 9990u) && Point(eye) == Point(work)
            && queries.Count == 3, "a dry bank lifts the eye above the actual lip with bounded queries");
    }

    static void BreathingBubbles()
    {
        const uint at = 0x80089000, cursor = 0x80190000, buckets = 0x801BFBB8, floor = 9000;
        const uint player = 0x80078A58, floorSearch = 0x8004D5EC, floorFlag = 0x80075718;
        Dictionary<string, uint> labels = [];
        var (code, _, data, _) = NativeSwimming.ControllerParts(at, 0x8007B000, 0x8007C100, schedule: true, labels);
        var cpu = new ObjectivesCpu();
        cpu.Put(at, code);
        uint chance = labels["breath_chance"], afterChance = labels["fx_nospawn"];
        cpu.Put(afterChance, new[] { UniversalMips.EncodeJ(2, ObjectivesCpu.Return), 0u });

        cpu.Regs[16] = data;
        cpu.SetWord(data + NativeSwimming.FloorOffset, floor);
        cpu.SetWord(player, 80000);
        cpu.SetWord(player + 4, 72000);
        cpu.SetWord(player + 8, 8600);
        cpu.SetByte(player + 14, 64);
        const uint specials = 0x80180000, swimRecord = 0x80180200;
        cpu.SetWord(0x800785B8, specials);
        cpu.SetWord(specials, swimRecord);
        cpu.SetByte(swimRecord, NativeSwimming.SwimRecordType);
        cpu.SetWord(floorFlag, 7);
        cpu.SetWord(0x80076B88, 123);
        bool inPool = true;
        cpu.Handlers[floorSearch] = state =>
        {
            state.SetWord(0x80076B88, floor);
            state.SetWord(floorFlag, 0);
            return inPool ? floor : floor + 40;
        };
        cpu.Handlers[0x80016C58] = state => (state.Regs[4] & 0xFFF) == 1024 ? 4096u : 0u;
        cpu.Handlers[0x80016CB0] = state => (state.Regs[4] & 0xFFF) == 0 ? 4096u : 0u;
        cpu.Stubs[NativeSwimming.Random] = 7;
        uint record = data + NativeSwimming.BubblesOffset;

        void Exhale(uint mode, uint animation)
        {
            cpu.Regs[17] = mode;
            cpu.SetWord(data + NativeSwimming.WantOffset, animation);
            cpu.Call(chance);
        }

        Exhale(NativeSwimming.ModeSurface, NativeSwimAnimations.UnderIdle);
        Exhale(NativeSwimming.ModeDive, NativeSwimAnimations.Dash);
        Check(cpu.Calls.Count == 0 && cpu.Word(record + 12) == 0, "the surface and underwater dash never roll for an exhale");
        inPool = false;
        Exhale(NativeSwimming.ModeDive, NativeSwimAnimations.UnderIdle);
        Check(cpu.Byte(record + NativeSwimming.BreathLife) == 0 && cpu.Word(floorFlag) == 7 && cpu.Word(0x80076B88) == 123,
            "the swimmer cannot breathe bubbles onto dry ground, and keeps the host floor results");
        inPool = true;
        Exhale(NativeSwimming.ModeDive, NativeSwimAnimations.UnderIdle);
        Check(cpu.Word(record) == 80000 && cpu.Word(record + 4) == 72000 + NativeSwimming.BreathMouthReach &&
              cpu.Word(record + 8) == 8600 + NativeSwimming.BreathMouthHeight &&
              cpu.Byte(record + NativeSwimming.BreathRise) == 28 && cpu.Byte(record + NativeSwimming.BreathLife) == 65,
            "an idle exhale starts by Spyro's mouth and has its own rise speed and lifetime");

        uint draw = labels["draw_swim_bubbles"];
        cpu.SetWord(data + NativeSwimming.ModeOffset, NativeSwimming.ModeDive);
        cpu.SetWord(NativeSwimBubbleDepth.DrawCursor, cursor);
        cpu.SetWord(NativeSwimBubbleDepth.DrawEnd, cursor + 0x2000);
        cpu.SetWord(NativeSwimBubbleDepth.DepthBuckets, buckets);
        cpu.Handlers[NativeSwimming.Project] = state =>
        {
            uint point = state.Regs[4];
            state.SetWord(point, 256); state.SetWord(point + 4, 120); state.SetWord(point + 8, 2048);
            return 0;
        };
        cpu.Call(draw);
        Check(cpu.Word(NativeSwimBubbleDepth.DrawCursor) == cursor + 4 * NativeSwimming.BreathPacketWords &&
              cpu.Word(cursor + 8) >> 24 == 0x5A && cpu.Word(cursor + 12) == cpu.Word(cursor + 76) &&
              cpu.Word(cursor + 28) != cpu.Word(cursor + 12) && cpu.Word(cursor + 80) == 0x50005000 &&
              cpu.Word(cursor + 84) == NativeSwimming.TexturePage(0),
            "one exhale draws a closed shaded rim in the world list and restores the blend mode");
    }

    static void Sounds()
    {
        byte[] sample = new byte[48];
        sample[1] = 6;
        sample[17] = 2;
        sample[33] = 3;
        sample[34] = 0xA2;
        byte[] oneShot = NativeSwimSounds.OneShot(sample);
        Check(oneShot[1] == 0 && oneShot[17] == 0 && oneShot[33] == 1 && oneShot[34] == 0xA2,
            "a looped swim recording plays once with its end marker and waveform intact");
    }

    static void Kind()
    {
        var k = AuthoredSurfaceKind.SwimWater;
        Check(k.Type == NativeSwimming.SwimRecordType && k.Type == 3 && k.Param1 == 0 && k.Param2 == 0, "swim water is the native type-3 record");
        Check(k.NativeRecord().SequenceEqual(new byte[] { 3, 0, 0, 0 }), "its record is the type word alone, as the game's type-3 records");
        Check(k.IsSupported && !AuthoredSurfaceKind.All.Contains(k), "a built level may have it, but it is not a Tile Type choice");
        Check(k != AuthoredSurfaceKind.Water && AuthoredSurfaceKind.Water.Type == 0, "it is not the water that costs a life");
        var json = System.Text.Json.JsonSerializer.Serialize(k);
        Check(System.Text.Json.JsonSerializer.Deserialize<AuthoredSurfaceKind>(json) == k, "it is saved and read back with the scene");
    }

    static SceneDocument Scene(string? game, params AuthoredSurface[] surfaces) =>
        SceneDocument.New("Swim Test") with { Surfaces = surfaces, SourceGame = game,
            TargetBinding = new SceneTargetBinding("drycanyon", 21, 24, 23, UniversalSourceLibrary.OriginalUsaSha256, 177) };

    static AuthoredSurface Face(string id, float z, AuthoredSurfaceKind? kind, bool textured = true, float tilt = 0) =>
        new(new Guid(id.PadLeft(32, '0')).ToString("N"), [new(0, 0, z), new(256, 0, z + tilt), new(256, 256, z + tilt), new(0, 256, z)], new(90, 90, 200, 255),
            textured ? new AuthoredMaterial(10, 1) : null) { Kind = kind };

    static void Rule()
    {
        Check(NativeSwimming.MadeForSwimming("Spyro 2") && NativeSwimming.MadeForSwimming("Year of the Dragon"), "Spyro 2's and Year of the Dragon's levels swim");
        Check(!NativeSwimming.MadeForSwimming(null) && !NativeSwimming.MadeForSwimming("Crash Bandicoot 3") && !NativeSwimming.MadeForSwimming(""), "no other level swims");
        var swim = Face("1", 100, AuthoredSurfaceKind.SwimWater);
        Check(NativeSwimming.Applies(Scene("Year of the Dragon", swim)), "a level from Year of the Dragon with swim water swims");
        Check(!NativeSwimming.Applies(Scene(null, swim)), "the same water in a Spyro the Dragon level does not");
        Check(!NativeSwimming.Applies(Scene("Spyro 2", Face("2", 0, null))), "a level without swim water needs nothing");
        Check(NativeSwimming.WhyNot(Scene("Spyro 2", swim)) == null, "a ground level's place can swim");
        string? fresh = NativeSwimming.WhyNot(Scene("Spyro 2", swim) with { TargetBinding = null });
        Check(fresh != null && fresh.Contains("new level slot"), "the new level slot cannot, and says so");
        foreach (int world in new[] { 70, 71, 74 })
            Check(NativeSwimming.WhyNot(Scene("Spyro 2", swim) with { TargetBinding = null, WorldLevelId = world }) == null,
                $"a level of the new world (slot {world}) can swim");
        string? flight = NativeSwimming.WhyNot(Scene("Year of the Dragon", swim) with
            { TargetBinding = new SceneTargetBinding("sunnyflight", 15, 20, 19, UniversalSourceLibrary.OriginalUsaSha256, 0) });
        Check(flight != null && flight.Contains("flight level"), "a flight level's place cannot, and says so");
        Check(NativeSwimming.WhyNot(Scene(null, swim) with { TargetBinding = null }) == null, "a level that does not swim is never refused for it");
    }

    static void Prepare()
    {
        var ground = Face("10", 0, null);
        var lava = Face("11", 0, AuthoredSurfaceKind.Lava);
        var plain = Scene("Year of the Dragon", ground, lava);
        Check(ReferenceEquals(NativeSwimming.Prepare(plain), plain), "a level without swim water is compiled exactly as it is");
        Check(ReferenceEquals(NativeSwimming.Prepare(Scene(null, ground)), Scene(null, ground)) || NativeSwimming.Prepare(Scene(null, ground)).Surfaces.SequenceEqual([ground]),
            "a Spyro the Dragon level too");

        var flat = Face("12", 100, AuthoredSurfaceKind.SwimWater);
        var steep = Face("13", 100, AuthoredSurfaceKind.SwimWater, tilt: 200);
        var bare = Face("14", 100, AuthoredSurfaceKind.SwimWater, textured: false);
        var on = NativeSwimming.Prepare(Scene("Spyro 2", ground, flat, steep, bare));
        Check(on.Surfaces.Count == 4 && on.Surfaces[0].Id == ground.Id && on.Surfaces[0].Vertices.SequenceEqual(ground.Vertices) &&
              on.Surfaces[0].Material == ground.Material, "every face stays, in its place (the ground under the water only tinted)");
        Check(on.Surfaces[1].Kind == null && on.Surfaces[1].NoCollision && on.Surfaces[1].Vertices.SequenceEqual(flat.Vertices), "the water is drawn where it was, Spyro passes through it");
        Check(on.Surfaces[1].CloseDetail, "the water is cut up close, so the water in front of Spyro is drawn over him");
        // See-through water (the importers' AuthoredMaterial.SeeThrough) stays see-through when it is drawn only, so a diving
        // Spyro shows through it; its swim floor is collision only (nothing drawn).
        var glass = flat with { Material = flat.Material! with { SeeThrough = 1, Image = "/water.png" } };
        var seen = NativeSwimming.Prepare(Scene("Spyro 2", ground, glass));
        Check(seen.Surfaces[1].Material?.SeeThrough == 1 && seen.Surfaces[1].NoCollision && seen.CollisionFaces!.Single().Kind == AuthoredSurfaceKind.SwimWater,
            "see-through swim water stays see-through, drawn only, over its swim floor");
        // Drain its water (the owner's choice): the swim water goes, drawn and undrawn; other ground and deadly water stay.
        var deadly = Face("15", 100, AuthoredSurfaceKind.Water);
        var swimUndrawn = new AuthoredCollisionFace([new(0, 0, 50), new(10, 0, 50), new(10, 10, 50)], AuthoredSurfaceKind.SwimWater);
        var full = Scene("Spyro 2", ground, flat, deadly) with { CollisionFaces = [swimUndrawn] };
        var drained = NativeSwimming.Drain(full);
        Check(drained.Surfaces.SequenceEqual([ground, deadly]) && (drained.CollisionFaces?.Count ?? 0) == 0 && !NativeSwimming.Applies(drained),
            "drained: no swim water left (pools are dips to walk in), the rest as it was, no swimming");
        Check(ReferenceEquals(NativeSwimming.Drain(plain), plain), "draining a level without swim water changes nothing");
        Check(on.Surfaces[2].Kind == null && on.Surfaces[2].NoCollision, "steep water (a fall) is drawn only");
        Check(on.Surfaces[3] == bare, "untextured water keeps its collision (its drawing comes from it) and is the swim floor itself");
        Check(on.Surfaces[1].Material is { SeeThrough: NativeSwimming.ClearBlend, BlendAll: true } && on.Surfaces[2].Material!.BlendAll,
            "solid swim water is drawn see-through, every texel blended (clear water)");
        Check(on.CollisionFaces is { Count: 1 } floors && floors[0].Kind == AuthoredSurfaceKind.SwimWater &&
              floors[0].Vertices.Zip(flat.Vertices).All(p => p.First.X == p.Second.X && p.First.Y == p.Second.Y && p.First.Z == p.Second.Z - NativeSwimming.SwimDepth),
            "one swim floor under the flat water, SwimDepth below it");
        Check(NativeSwimming.SwimDepth is >= 8 and <= 22, "Spyro (22 units up from his feet) is sunk to his shoulders, not under");
        var undrawn = new AuthoredCollisionFace([new(0, 0, 50), new(10, 0, 50), new(10, 10, 50)], AuthoredSurfaceKind.SwimWater);
        var withUndrawn = NativeSwimming.Prepare(Scene("Spyro 2", ground) with { CollisionFaces = [undrawn] });
        Check(withUndrawn.CollisionFaces!.Single().Vertices.All(v => v.Z == 50 - NativeSwimming.SwimDepth), "undrawn swim water goes down as deep");

        var off = NativeSwimming.Prepare(Scene(null, ground, flat) with { CollisionFaces = [undrawn] });
        Check(off.Surfaces[1] == flat with { Kind = AuthoredSurfaceKind.Water } && off.CollisionFaces!.Single().Kind == AuthoredSurfaceKind.Water,
            "in a level that does not swim, swim water costs a life (the game's water), drawn and undrawn");
        Check(off.Surfaces[0] == ground && off.Surfaces.Count == 2, "and nothing else changes");
    }

    static void Mark()
    {
        var water = Face("20", 300, AuthoredSurfaceKind.Water);
        var mud = Face("21", 300, AuthoredSurfaceKind.Water) with { Vertices = [new(512, 0, 300), new(768, 0, 300), new(768, 256, 300), new(512, 256, 300)] };
        var lava = Face("22", 300, AuthoredSurfaceKind.Lava);
        var scene = Scene(null, water, mud, lava);
        // The game's water collision covers the first face (before the import's lift of 40), not the second (its sinking mud).
        (Vector3f, Vector3f, Vector3f)[] bits = [(new(0, 0, 260), new(256, 0, 260), new(256, 256, 260)), (new(0, 0, 260), new(256, 256, 260), new(0, 256, 260))];
        var marked = NativeSwimming.MarkSwimWater(scene, bits, 40, NativeSwimming.YearOfTheDragon);
        Check(marked.SourceGame == "Year of the Dragon", "the level records the game it was made for");
        Check(marked.Surfaces[0].Kind == AuthoredSurfaceKind.SwimWater, "water on the game's swimmable collision is swim water (after the lift)");
        Check(marked.Surfaces[1].Kind == AuthoredSurfaceKind.Water, "water that is not (sinking ground) still costs a life");
        Check(marked.Surfaces[2].Kind == AuthoredSurfaceKind.Lava, "other ground is left alone");
        Check(NativeSwimming.MarkSwimWater(scene, bits, 0, NativeSwimming.YearOfTheDragon).Surfaces[0].Kind == AuthoredSurfaceKind.Water,
            "the lift is taken into account (a face 40 units off the collision is not on it)");
    }

    static void Compile()
    {
        var mats = new List<AuthoredMaterial> { new(10, 1) };
        var ground = Face("30", 0, null);
        var swim = Face("31", 300, AuthoredSurfaceKind.SwimWater);
        var asWater = Face("31", 300, AuthoredSurfaceKind.Water);
        byte[] today = NativeAuthoredMesh.Compile(Scene(null, ground, asWater), mats);
        byte[] offNow = NativeAuthoredMesh.Compile(NativeSwimming.Prepare(Scene(null, ground, swim)), mats);
        Check(today.AsSpan().SequenceEqual(offNow), "swimming off compiles byte for byte as the water that costs a life");
        var prepared = NativeSwimming.Prepare(Scene("Spyro 2", ground, swim));
        byte[] on = NativeAuthoredMesh.Compile(prepared, [.. prepared.Surfaces.Select(s => s.Material!).Distinct()]);
        Check(prepared.Surfaces.Select(s => s.Material).Distinct().Count() == 2, "the clear water is a texture of its own (drawn see-through), the ground keeps its");
        Check(!on.AsSpan().SequenceEqual(today), "swimming on compiles its swim floor");
        // The swim floor's record: a 4-byte type-3 record among the level's special records.
        Check(Contains(on, [3, 0, 0, 0]) && on.Length > 0, "the compiled level has the swim-water record");
    }

    static bool Contains(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i += 4) if (hay.AsSpan(i, needle.Length).SequenceEqual(needle)) return true;
        return false;
    }

    static void Controller()
    {
        const uint at = 0x80089000, update = 0x8007B000;
        var (code, entry, data) = NativeSwimming.ControllerCode(at, update);
        uint W(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan((int)(a - at)));
        Check(entry == at && code.Length % 4 == 0 && code.Length < NativeSwimming.RoomNeeded,
            "the early controller starts at its entry and its code and state fit the export's memory reservation");
        Check(data == at + code.Length - NativeSwimming.DataBytes && code.AsSpan(code.Length - NativeSwimming.DataBytes).ToArray().All(b => b == 0),
            "its data (mode, swim floor height, filled slots) is at the end, zero when the level loads");
        var words = Enumerable.Range(0, (code.Length - NativeSwimming.DataBytes) / 4).Select(i => (A: at + 4 * (uint)i, W: W(at + 4 * (uint)i))).ToList();
        // The entry goes on to the level's own update.
        var jump = words.First(w => UniversalMips.Op(w.W) == 2 && ((w.W & 0x3FFFFFF) << 2 | 0x80000000) == update);
        Check(jump.A < at + 0x60, "the entry runs the controller, then jumps on to the level's own update");
        // Every branch and jump lands inside the controller.
        foreach (var (a, w) in words)
        {
            if (UniversalMips.IsPcRelative(w)) Check(UniversalMips.BranchTarget(w, a) is var t && t >= at && t < data, $"branch at 0x{a:X8} stays inside");
            if (UniversalMips.Op(w) == 3)
            {
                uint t = (w & 0x3FFFFFF) << 2 | 0x80000000;
                Check(t >= at && t < data || t == NativeSwimming.SetState || t == NativeSwimming.FloorSearch || t == NativeSwimming.PlaySound ||
                    t == NativeSwimming.StopSound || t == NativeSwimming.Random,
                    $"call at 0x{a:X8} goes to the controller or a game routine for state, floor, sound or random numbers");
            }
        }
        Check(words.Count(w => w.W == UniversalMips.EncodeJ(3, NativeSwimming.SetState)) >= 3, "it sets Spyro's state with the game's own setter (fall, flight)");
        Check(words.Any(w => w.W == UniversalMips.EncodeJ(3, NativeSwimming.FloorSearch)), "a dive asks the game's floor search how deep the water is");
        bool Reads(uint address) => words.Any(w => UniversalMips.Op(w.W) == 15 && (uint)(UniversalMips.Imm(w.W) << 16) + 0 == ((address + 0x8000) & 0xFFFF0000)) &&
            words.Any(w => UniversalMips.Imm(w.W) == (address & 0xFFFF) && UniversalMips.IsLoad(w.W));
        Check(Reads(NativeSwimming.FloorFlag) && Reads(NativeSwimming.SpecialTable) && Reads(NativeSwimming.FloorZ), "it reads the floor under Spyro and its ground record");
        Check(Reads(NativeSwimming.GameState), "it acts only in play");
        Check(words.Any(w => w.W == UniversalMips.EncodeI(9, 0, 10, NativeSwimming.SwimRecordType)), "it looks for the swim-water record type");
        Check(NativeSwimming.SwimSpeed is > 1000 and < 2394 && NativeSwimming.DiveSpeed < NativeSwimming.DashSpeed, "surface swimming is slower than the dive, the dash fastest");
        Check(NativeSwimming.DiveCross > NativeSwimming.SurfaceReach && NativeSwimming.DiveCross + NativeSwimming.BedClearance < NativeSwimming.DiveMinDepth,
            "a dive starts under the surface reach and clear of the bottom");
        Check(NativeSwimming.BedClearance > 31 * 16, "under water Spyro keeps higher over the bed than the glide's own end (31 units)");
        Check(NativeSwimming.BedClearance / 16f - NativeSwimming.TreasureOverBed <= 20 && NativeSwimming.TreasureOverBed > 0,
            "treasure under the water floats within his reach of where he swims over the bed (collected 20 units under him)");
        Check(NativeSwimming.FlightFall - NativeSwimming.DiveVertical > -0x1000 && NativeSwimming.FlightFall > 0 && NativeSwimming.RiseStep > 0,
            "the vertical speeds stay inside the flight's own (no dive state); up is a raise, never an upward speed (the glide ends on one)");
        // His own stroke and glide, the camera's pitch, and water entry on the way down from a jump.
        bool Writes(uint address) => words.Any(w => UniversalMips.Op(w.W) == 15 && (uint)(UniversalMips.Imm(w.W) << 16) == ((address + 0x8000) & 0xFFFF0000)) &&
            words.Any(w => UniversalMips.Imm(w.W) == (address & 0xFFFF) && UniversalMips.Op(w.W) is 40 or 43);
        Check(Writes(NativeSwimming.AnimationNow) && Writes(NativeSwimming.AnimationNext) && Writes(NativeSwimming.AnimationSpeed),
            "it shows his stroke and glide through his animation fields");
        Check(!words.Any(w => UniversalMips.Op(w.W) is 40 or 41 or 43 && (UniversalMips.Imm(w.W) & 0xFFFF) is >= 0xC470 and < 0xC4A0 + 46 * 4),
            "it never writes the game's state-to-animation table or animation records (they outlive the level)");
        Check(words.Any(w => w.W == UniversalMips.EncodeI(9, 0, 10, NativeSwimming.StrokeAnimation) || w.W == UniversalMips.EncodeI(9, 0, 11, NativeSwimming.StrokeAnimation)),
            "the stroke is the charge's stretched run (animation 12)");
        Check(Writes(NativeSwimming.CameraPitchNow) && Writes(NativeSwimming.CameraZ) && Writes(NativeSwimming.Heading) && Writes(NativeSwimming.VerticalSpeed),
            "it holds the camera's pitch and carries the camera across, turns his heading and adjusts swimming depth");
        Check(Reads(NativeSwimming.VerticalSpeed) &&
            words.Any(w => w.W == UniversalMips.EncodeI(43, 16, 8, NativeSwimming.WaterJumpPendingOffset)) &&
            words.Any(w => w.W == UniversalMips.EncodeI(35, 16, 12, NativeSwimming.WaterJumpPendingOffset)),
            "a jump prepares a water entry and the controller checks that Spyro is descending before taking it");
        Check(NativeSwimming.CameraPitchBottom < 0 && NativeSwimming.CameraPitchTop is > 0 and < 1024 && NativeSwimming.CameraPitchHigh is > 0 and < 1024,
            "under water the camera may look up at him, never straight down");
        // Placed elsewhere it is the same code moved (only its own addresses change).
        var (moved, _, _) = NativeSwimming.ControllerCode(at + 0x400, update);
        Check(moved.Length == code.Length, "the code has one size wherever it goes");
        // 2026-11-29: a splash (the water's own, through the level's spawn routine), treading water, a soft fall in.
        Check(Reads(NativeSwimming.SpawnRoutine) && words.Any(w => w.W == UniversalMips.EncodeI(9, 0, 4, NativeSwimming.SplashClass)),
            "it splashes with the water's own splash, made by the level's spawn routine");
        Check(words.Any(w => w.W == UniversalMips.EncodeI(9, 0, 11, NativeSwimming.TreadAnimation) || w.W == UniversalMips.EncodeI(9, 0, 10, NativeSwimming.TreadAnimation)),
            "still on the surface and drifting under it he treads water (the fall's kicking legs, animation 6)");
        Check(words.Any(w => w.W == UniversalMips.EncodeI(9, 0, 10, NativeSwimming.EntryRise)) && NativeSwimming.EntryRise > NativeSwimming.DriftRise,
            "a fall into deep water goes under and comes up by itself, faster than a drift");
        Check(Writes(NativeSwimming.SpyroPitch) && Reads(NativeSwimming.SpyroZ), "before the game moves him, his own pitch and height are put back");
    }

    static void Clear()
    {
        // Clear water (2026-11-29): solid swim water drawn see-through; the bed under it tinted; nothing else changes.
        var ground = Face("40", 0, null);
        var water = Face("41", 100, AuthoredSurfaceKind.SwimWater);
        var deadly = Face("42", 100, AuthoredSurfaceKind.Water) with { Vertices = [new(512, 0, 100), new(768, 0, 100), new(768, 256, 100), new(512, 256, 100)] };
        var high = Face("43", 300, null);
        var dry = Face("44", 0, null) with { Vertices = [new(1024, 0, 0), new(1280, 0, 0), new(1280, 256, 0), new(1024, 256, 0)] };
        var on = NativeSwimming.Prepare(Scene("Spyro 2", ground, water, deadly, high, dry));
        Check(on.Surfaces[1].Material == water.Material! with { SeeThrough = NativeSwimming.ClearBlend, BlendAll = true } && on.Surfaces[2].Material == on.Surfaces[1].Material,
            "the swim water and the water beside it with the same texture are see-through (half and half, every texel)");
        Check(on.Surfaces[0].Material == ground.Material && !on.Surfaces[0].Material!.BlendAll, "a face sharing the water's texture keeps it solid");
        Check(on.Surfaces[0].NearColors is { } near && near.All(c => c.B > c.R && c != ground.Color) && on.Surfaces[0].FarColors!.SequenceEqual(near),
            "the bed under the water is tinted blue-green, close up and near");
        Check(on.Surfaces[3] == high && on.Surfaces[4] == dry, "what lies over the water or away from it is untouched");
        var sand = new ColorRgba(200, 170, 120);
        Check(NativeSwimming.Tinted(sand, 0.5f) == sand && NativeSwimming.Tinted(sand, 2) != sand, "the shore's edge is not tinted; just under it is");
        var shallow = NativeSwimming.Tinted(sand, 20); var deep = NativeSwimming.Tinted(sand, 200);
        Check(deep.R < shallow.R && deep.R < deep.B && shallow.R < sand.R && deep.B > deep.R, "deeper is bluer: red falls most");
        Check(Enumerable.Range(0, 400).Select(z => NativeSwimming.Tinted(sand, z)).Distinct().Count() == NativeSwimming.TintSteps.Length + 1,
            "a few steps of tint, so a sector's colour table still holds its faces");
        // Water already see-through (Spyro 2's own) is left as it is, and nothing under it is tinted.
        var glass = water with { Material = water.Material! with { SeeThrough = 1, Image = "/water.png" } };
        var s2 = NativeSwimming.Prepare(Scene("Spyro 2", ground, glass));
        Check(s2.Surfaces[1].Material == glass.Material && s2.Surfaces[0] == ground, "see-through water from Spyro 2 keeps its own look; its bed its own colours");
        // A level that does not swim, and the switch for the old look.
        var off = NativeSwimming.Prepare(Scene(null, ground, water));
        Check(off.Surfaces[0] == ground && off.Surfaces[1].Material == water.Material, "a level that does not swim is not cleared or tinted");
        NativeSwimming.ClearOff = true;
        try
        {
            var solid = NativeSwimming.Prepare(Scene("Spyro 2", ground, water));
            Check(solid.Surfaces[0] == ground && solid.Surfaces[1].Material == water.Material, "with clear water off, the water is solid as before");
        }
        finally { NativeSwimming.ClearOff = false; }
        // The scene check: a see-through material needs its own picture unless every texel blends.
        on.Validate();
        Refuse(() => (Scene("Spyro 2", water with { Material = new AuthoredMaterial(10, 1) { SeeThrough = 0 } })).Validate(), "a see-through face without a picture is refused");
        Check(true, "clear water (every texel blended) needs no picture of its own: the prepared scene validates");
        Check(Spyro.Editor.Core.Universal.UniversalLiquidSplashes.Liquids([AuthoredSurfaceKind.SwimWater]).SequenceEqual([0]),
            "the swim floor brings the water's splash models (liquid 0)");
        Check(Spyro.Editor.Core.Universal.UniversalLiquidSplashes.Liquids([AuthoredSurfaceKind.Lava]).SequenceEqual([1]) &&
              Spyro.Editor.Core.Universal.UniversalLiquidSplashes.Liquids([null]).Count == 0, "other liquids as before");
    }

    static void WaterLighting()
    {
        var pool = Face("47", 32, AuthoredSurfaceKind.SwimWater) with
            { Sector = 0, Material = new(10, 1) { SeeThrough = 1, Image = "/water.png" } };
        var glass = Face("48", 96, null) with
            { Sector = 0, Material = new(10, 2) { SeeThrough = 1, Image = "/glass.png" } };
        var scene = NativeSwimming.Prepare(Scene(NativeSwimming.Spyro2, pool, glass));
        var kinds = NativeSwimming.LiquidKinds(scene);
        Check(kinds != null && kinds[0] == NativeSwimming.SwimLight && kinds[1] == 0,
            "already transparent swim water gets moving light while a pane of glass keeps its own colors");
        Check(NativeSwimming.LiquidKinds(NativeSwimming.Prepare(Scene(NativeSwimming.Spyro2, pool, glass with
            { Material = pool.Material }))) == null, "a material shared by swim water and scenery is left alone");

        var opaqueWater = pool with { Material = new(10, 128), LiquidLight = 1 };
        var opaqueScene = scene with
        {
            Surfaces = [.. Enumerable.Range(1, 127).Select(i => glass with { Material = new(10, i) }), opaqueWater]
        };
        Check(NativeSwimming.LiquidKinds(opaqueScene) is { } opaqueKinds && opaqueKinds[127] == 1,
            "the last material index animates opaque water");

        var (environment, _) = NativeAuthoredMeshRenderer.Compile(scene, [pool.Material!, glass.Material!], []);
        int sector = 4 + BinaryPrimitives.ReadInt32LittleEndian(environment.AsSpan(8));
        var h = environment.AsSpan(sector);
        int faces = 28 + (h[16] + h[17] + h[20] + 2 * h[21]) * 4 + 8 * h[18];
        Check(h[22] == 2 && h[faces + 8] == 0x80 && h[faces + 24] == 0x81,
            "the water and glass render in the same native sector with their own materials");
        Check(!h.Slice(faces + 4, 4).ToArray().Intersect(h.Slice(faces + 20, 4).ToArray()).Any() &&
            h.Slice(faces + 4, 4).ToArray().Distinct().Count() == 4,
            "equal water and glass colors occupy separate slots, and the water corners each carry their own wave phase");
        byte kind = NativeSwimming.SwimLight;
        Check(NativeSwimming.LightPhase(kind, 256, 0) == 10 &&
            NativeSwimming.LightPhase(kind, 0, 256) == 50,
            "the crossing waves distinguish corners on the same diagonal");
    }

    static void Late()
    {
        const uint at = 0x80089000, update = 0x8007B000, particles = 0x8007C100;
        var (plain, _, plainData) = NativeSwimming.ControllerCode(at, update);
        var (code, entry, data, late) = NativeSwimming.ControllerParts(at, update, particles);
        int lateStateBytes = NativeSwimming.PrimAreasOffset + 2 * NativeSwimming.PrimAreaBytes;
        var playbackTicks = NativeSwimAnimations.PlaybackTicks();
        var bob = NativeSwimAnimations.SurfaceBobSamples;
        int dataOffset = (int)(data - at);
        int bobOffset = dataOffset + lateStateBytes + playbackTicks.Length;
        Check(entry == at && late > at && late < data && code.Length == bobOffset + ((bob.Length + 3) & ~3),
            "the late part sits before its state, frame buffers, playback timings and buoyancy samples");
        Check(code.AsSpan(dataOffset, lateStateBytes).IndexOfAnyExcept((byte)0) < 0, "its mutable state is zero when the level loads");
        Check(code.AsSpan(dataOffset + lateStateBytes, playbackTicks.Length).SequenceEqual(playbackTicks), "the measured pose timings follow the buffers");
        Check(code.AsSpan(bobOffset, bob.Length).SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(bob)),
            "the signed draw offsets follow the pose timings");
        var heights = bob.ToArray();
        Check(heights[0] == 0 && heights.Min() == -80 && heights.Max() == 80 &&
            heights.Zip(heights.Skip(1).Append(heights[0])).All(pair => Math.Abs(pair.First - pair.Second) <= 8),
            "the measured buoyancy follows a smooth cycle around the base waterline");
        Check(NativeSwimming.MaxShimmer is >= 64 and <= 512 && NativeSwimming.ShimmerDepth is > 0 and < 64, "the water's light: a bounded table, a gentle wave");
        Check(NativeSwimming.ControllerParts(at, update, 0).Late == 0 && NativeSwimming.ControllerParts(at, update, 0).Code.AsSpan().SequenceEqual(plain),
            "without the particle update it is the controller alone");
        uint W(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan((int)(a - at)));
        var lateWords = Enumerable.Range(0, (int)(data - late) / 4).Select(i => W(late + 4 * (uint)i)).ToList();
        Check(lateWords.Contains(UniversalMips.EncodeJ(2, particles)), "it goes on to the level's own particle update");
        Check(lateWords.Any(w => UniversalMips.Op(w) == 40 && UniversalMips.Imm(w) == (NativeSwimming.SpyroPitch & 0xFFFF)), "it sets his pitch");
        Check(lateWords.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == (NativeSwimming.SectorList & 0xFFFF)) &&
              lateWords.Any(w => (w & 0xFC00003F) == 0x18), "it reads the level's sector list and scales the water's colours");
        Check(NativeSwimming.DivePitch < 0 && NativeSwimming.PitchMost is > 0 and < 64 && NativeSwimming.BobHeight * 8 <= 32,
            "a dive goes nose down; he never points more than a quarter turn up or down; the bob is small");
        Check(lateWords.Take(lateWords.Count - NativeSwimming.DivePitchFrames.Length)
                .Select((_, i) => lateWords.Skip(i).Take(NativeSwimming.DivePitchFrames.Length))
                .Any(window => window.SequenceEqual(NativeSwimming.DivePitchFrames.Select(angle => unchecked((uint)angle)))),
            "the late controller carries the measured dive angle for each plunge update");
        Check(lateWords.Any(w => UniversalMips.Op(w) == 43 && UniversalMips.Imm(w) == NativeSwimming.PitchFineOffset)
            && lateWords.Any(w => UniversalMips.Op(w) == 40 && UniversalMips.Imm(w) == (NativeSwimming.SpyroRoll & 0xFFFF)),
            "it retains fractional pitch and draws the swim bank after the glide update");
        var earlyWords = Enumerable.Range(0, (int)(late - at) / 4).Select(i => W(at + 4 * (uint)i)).ToArray();
        // The native player advances twice, reading the direction byte of a 24-byte controller record on each step.
        const int padBase = 10, directions = 11; // t2 holds the records' base, t3 holds the direction byte.
        Check(new[] { 5, 29 }.All(offset =>
                earlyWords.Count(w => w == UniversalMips.EncodeI(36, padBase, directions, offset)) == 2 &&
                earlyWords.Count(w => w == UniversalMips.EncodeI(40, padBase, directions, offset)) == 2),
            "underwater steering masks and restores the D-pad for both native glide steps");
        Check(new[] { 22, 46 }.All(offset =>
                earlyWords.Contains(UniversalMips.EncodeI(37, padBase, directions, offset)) &&
                earlyWords.Contains(UniversalMips.EncodeI(41, padBase, 9, offset)) &&
                earlyWords.Contains(UniversalMips.EncodeI(41, padBase, directions, offset))),
            "underwater steering masks and restores the left stick for both native glide steps");
        Check(earlyWords.Contains(UniversalMips.EncodeJ(3, 0x80016C58))
            && earlyWords.Contains(UniversalMips.EncodeJ(3, 0x80016CB0))
            && earlyWords.Any(w => UniversalMips.Op(w) == 43 && UniversalMips.Imm(w) == NativeSwimming.AnalogSwimSpeedOffset),
            "the stick swim stores its coasting speed and projects it against the 12-bit pitch");
        // The overlay with it is found again (the look reads the controller's words).
        byte[] overlay = new byte[0x20000];
        uint copy = 0x80089000;
        var laid = NativeSwimming.LayParts(overlay, 0x8007B000, copy, "test", particles);
        Check(laid.Late != 0 && laid.Late > laid.Entry, "laid with its late part");
    }

    /// <summary>Spyro 2's swims on Spyro's own body (2026-11-29): his frames written and read as the game reads them, Spyro 2's
    /// moves carried onto another body, the ids, and the controller playing them.</summary>
    static void Swims()
    {
        // A step table as the game's: a 5x5x5 grid of -12..12, and three more.
        var steps = new uint[NativeSpyroFrames.StepEntries];
        int[] grid = [-12, -6, 0, 6, 12];
        for (int i = 0; i < 125; i++) steps[i] = NativeSpyroFrames.Word(grid[i % 5], grid[i / 5 % 5], grid[i / 25]);
        steps[125] = NativeSpyroFrames.Word(80, 513, -1016); steps[126] = NativeSpyroFrames.Word(112, 835, 22); steps[127] = NativeSpyroFrames.Word(136, -956, 30);
        var rng = new Random(1129);
        (int X, int Y, int Z)[] Cloud(int n, int reach) => [.. Enumerable.Range(0, n).Select(_ => (rng.Next(-reach, reach), rng.Next(-reach, reach), rng.Next(-reach, reach)))];
        var first = (Body: Cloud(100, 400), Head: Cloud(122, 300), Tail: Cloud(16, 200));
        List<NativeSpyroFrame> frames = [];
        for (int f = 0; f < 6; f++)
        {
            // Each frame a little apart from the first (step bytes and halfwords), every third vertex far (places of their own).
            (int X, int Y, int Z)[] Move((int X, int Y, int Z)[] p) => [.. p.Select((v, i) => i % 3 == 0 && f > 0 ? (v.X + 300 * f % 700 - 350, -v.Y, v.Z + 200) : (v.X + 3 * f, v.Y - 5 * f, v.Z + 4 * f))];
            var body = Move(first.Body); var head = Move(first.Head); var tail = Move(first.Tail);
            frames.Add(new(body, head, tail, (90 + f, 2 * f, 72), (-200, 4, 132 - 2 * f), NativeSpyroFrames.Shadow([.. body, .. head, .. tail])));
        }
        byte[] template = new byte[NativeSpyroFrames.HeaderBytes];
        template[2] = 0x7B; template[4] = 1; template[8] = 100; template[9] = 222; template[10] = 238; template[11] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(template.AsSpan(0x18), 0x1CF0);
        byte[] rec = NativeSpyroFrames.Encode(NativeSwimAnimations.Dive, frames, template, steps);
        Check(BinaryPrimitives.ReadInt32LittleEndian(rec) == NativeSwimAnimations.Dive && BinaryPrimitives.ReadInt32LittleEndian(rec.AsSpan(4)) == rec.Length - 8 && rec.Length % 4 == 0,
            "a swim is a record of the level's player stream: its id, its length, the record");
        Check(BinaryPrimitives.ReadInt16LittleEndian(rec.AsSpan(8)) == frames.Count && rec.AsSpan(10, 1)[0] == 0x7B && rec[12] == 1 && rec[16] == 100 && rec[17] == 222 && rec[18] == 238,
            "its header is his own (frames, the three parts' ends, the faces and colours of his model)");
        int worst = 0;
        for (int f = 0; f < frames.Count; f++)
        {
            uint word = BinaryPrimitives.ReadUInt32LittleEndian(rec.AsSpan(8 + NativeSpyroFrames.HeaderBytes + 4 * f));
            Check(word >> 24 == NativeSpyroFrames.NoSound && (word & 0x1FFFFF) % 4 == 0, $"frame {f}: silent, its frame word-aligned");
            var back = NativeSpyroFrames.Decode(rec, 8, f, steps);
            var a = back.Whole(); var b = frames[f].Whole();
            for (int v = 0; v < a.Length; v++) worst = Math.Max(worst, Math.Max(Math.Abs(a[v].X - b[v].X), Math.Max(Math.Abs(a[v].Y - b[v].Y), Math.Abs(a[v].Z - b[v].Z))));
            Check(back.Shadow.SequenceEqual(frames[f].Shadow), $"frame {f}: its shadow bytes kept");
        }
        Check(worst <= NativeSpyroFrames.Tolerance + 1, $"every frame reads back as written, within {NativeSpyroFrames.Tolerance} units a vertex (worst {worst})");
        var stream = rec.Concat(BitConverter.GetBytes(-1)).ToArray();
        var parsed = Spyro.Editor.Core.Analysis.NativePlayerAnimationStreamCodec.Decode(stream, new byte[0x2000]);
        Check(parsed.Records.Count == 1 && parsed.Records[0].AnimationId == NativeSwimAnimations.Dive && parsed.Records[0].FrameCount == frames.Count,
            "the game's stream reader (as Create BIN checks it) reads the record");
        byte[] odd = rec.ToArray(); odd[16] = 99;
        Refuse(() => NativeSpyroFrames.Decode(odd, 8, 0, steps), "a record not laid out as his (another body's parts) is refused");

        // Spyro 2's moves carried onto another body: a frame where Spyro 2 stands still gives his standing pose; one where Spyro 2 has
        // turned and moved gives him turned and moved the same.
        var parts = new[] { Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2SwimRetarget.Part.Body, Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2SwimRetarget.Part.Head };
        var source = Cloud(80, 300); var sourceParts = source.Select((_, i) => parts[i % 2]).ToList();
        var rest = source.Select(v => (v.X + rng.Next(-8, 9), v.Y + rng.Next(-8, 9), v.Z + rng.Next(-8, 9))).ToList(); var restParts = sourceParts;
        var rt = new Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2SwimRetarget(rest, restParts, source, sourceParts);
        var still = rt.Frame(source);
        Check(still.Zip(rest).All(p => Math.Abs(p.First.X - p.Second.Item1) <= 1 && Math.Abs(p.First.Y - p.Second.Item2) <= 1 && Math.Abs(p.First.Z - p.Second.Item3) <= 1),
            "Spyro 2 standing still: he stands as he does");
        double c = Math.Cos(0.5), s = Math.Sin(0.5);
        (int X, int Y, int Z) Turn((int X, int Y, int Z) v) => ((int)Math.Round(v.X * c - v.Z * s) + 40, v.Y - 25, (int)Math.Round(v.X * s + v.Z * c) + 60);
        var turned = rt.Frame([.. source.Select(Turn)]);
        Check(turned.Zip(rest).All(p => Math.Abs(p.First.X - Turn(p.Second).X) <= 3 && Math.Abs(p.First.Y - Turn(p.Second).Y) <= 3 && Math.Abs(p.First.Z - Turn(p.Second).Z) <= 3),
            "Spyro 2 turned and moved: he turns and moves with it, keeping his own shape");
        Check(Math.Abs(rt.Scale - 1) < 0.05, "two bodies of one size lie over each other at their own size");

        // The ids: none the game's levels or his resident animations use (the USA game: resident 0-7, 10-17, 20-22, 24, 30, 31;
        // the levels' own 8, 9, 18, 19, 23, 25-29, 32-36, 40, 45), within the 46 slots, and each made from Spyro 2's swim of that kind.
        int[] used = [0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 16, 17, 20, 21, 22, 24, 30, 31, 8, 9, 18, 19, 23, 25, 26, 27, 28, 29, 32, 33, 34, 35, 36, 40, 45];
        Check(NativeSwimAnimations.Ids.Count == 5 && NativeSwimAnimations.Ids.Distinct().Count() == 5 && NativeSwimAnimations.Ids.All(i => i is >= 0 and < 46 && !used.Contains(i)),
            "five swims in player animation slots no level of the game uses");
        Check(NativeSwimAnimations.Ids.All(i => i is >= 39 and <= 44), "their ids lie in 39-44 (the controller restores his own moves from any of them)");
        Check(NativeSwimAnimations.Swims.Select(w => w.Spyro2Id).Order().SequenceEqual([40, 41, 42, 43, 44]), "they are Spyro 2's five swims");
        Check(NativeSwimAnimations.RoomNeeded % 2048 == 0 && NativeSwimAnimations.RoomNeeded <= 32 * 1024, "Random Game keeps whole sectors free for them, under 32 KB");
        Check(NativeSwimAnimations.SurfaceLift > 0 && NativeSwimAnimations.NoRoomNote([]) == "" && NativeSwimAnimations.NoRoomNote(["Old Wells"]).Contains("Old Wells"),
            "on the surface he is lifted to Spyro 2's waterline; levels without room are named");
        Check(!NativeSwimAnimations.Enabled, "without a Spyro 2 disc chosen nothing is added");
        using (NativeSwimAnimations.Use(null)) Check(!NativeSwimAnimations.Enabled, "a scope without the disc adds nothing either");

        // The controller chooses a swim, the late part plays it.
        const uint at = 0x80089000, update = 0x8007B000, particles = 0x8007C100;
        var (code, _, data, late) = NativeSwimming.ControllerParts(at, update, particles);
        uint W(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan((int)(a - at)));
        var early = Enumerable.Range(0, (int)(late - at) / 4).Select(i => W(at + 4 * (uint)i)).ToList();
        var lateWords = Enumerable.Range(0, (int)(data - late) / 4).Select(i => W(late + 4 * (uint)i)).ToList();
        foreach (int id in new[] { NativeSwimAnimations.Dive, NativeSwimAnimations.SurfaceSwim })
            Check(early.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == 0x38 + 4 * id), $"the controller looks for swim {id} in the level's player animations");
        foreach (int id in NativeSwimAnimations.Ids)
            Check(early.Any(w => UniversalMips.Op(w) == 9 && UniversalMips.Imm(w) == id), $"it chooses swim {id}");
        Check(early.Count(w => UniversalMips.Op(w) == 43 && UniversalMips.Imm(w) == NativeSwimming.WantOffset) >= 3, "it says which swim in its data, none at first each frame");
        Check(early.Any(w => UniversalMips.Op(w) == 36 && UniversalMips.Imm(w) == ((NativeSwimming.AnimationRecords + 3) & 0xFFFF)) ||
              early.Any(w => UniversalMips.Op(w) == 9 && UniversalMips.Imm(w) == UniversalMips.Lo(NativeSwimming.AnimationRecords + 3)),
            "out of the water his own moves play again at their own speed");
        Check(early.Count(w => UniversalMips.Op(w) == 9 && (short)UniversalMips.Imm(w) == -39) >= 2 && early.Count(w => w == UniversalMips.EncodeI(9, 0, 9, 40)) >= 1,
            "whenever no swim is chosen (a jump, a fall, a life lost) Spyro 2's swims leave his animation fields (40, a level's own, stays)");
        for (int k = 0; k < 15; k++)
            Check(lateWords.Any(w => UniversalMips.Op(w) == 40 && UniversalMips.Imm(w) == k), $"the late part sets his animation field {k} (body, head, tail)");
        Check(lateWords.Any(w => UniversalMips.Op(w) == 33 && UniversalMips.Imm(w) == 0), "it reads the swim's frame count from its record");
        Check(!lateWords.Concat(early).Any(w => UniversalMips.Op(w) is 40 or 41 or 43 && (UniversalMips.Imm(w) & 0xFFFF) is >= 0xC470 and < 0xC4A0 + 46 * 4),
            "neither part writes the game's animation tables (they outlive the level)");
        byte[] times = NativeSwimAnimations.PlaybackTicks();
        byte[] lowMemory = NativeSwimAnimations.PlaybackTicks(NativeSwimAnimations.Plan.LowMemory);
        int row(int id) => (id - NativeSwimAnimations.Dive) * NativeSwimAnimations.TimingSlots;
        int sum(int start) => times.Skip(start).Take(NativeSwimAnimations.TimingSlots).Sum(time => time);
        foreach (var (id, duration) in new[] { (39, 36), (41, 69), (42, 18), (43, 39), (44, 59) })
            Check(sum(row(id)) == duration && sum(row(id) + NativeSwimAnimations.TimingPlanBytes) == duration &&
                lowMemory.Skip(row(id)).Take(NativeSwimAnimations.TimingSlots).Sum(time => time) == duration,
                $"swim {id} preserves its source duration in every stream");
        int dash = row(NativeSwimAnimations.Dash), paddle = row(NativeSwimAnimations.SurfaceSwim);
        Check(times.AsSpan(dash, 4).SequenceEqual(new byte[] { 2, 2, 1, 1 }) &&
            times.Skip(dash + NativeSwimAnimations.DashLoopFrame).Take(6).Sum(time => time) == NativeSwimming.DashCycleUpdates &&
            times.AsSpan(paddle, 3).SequenceEqual(new byte[] { 3, 2, 4 }) &&
            times.AsSpan(paddle + NativeSwimAnimations.TimingPlanBytes, 6).SequenceEqual(new byte[] { 3, 11, 5, 5, 5, 10 }),
            "the paddle changes speed across its poses and the dash has a separate opening and repeat");
        Check(lowMemory.AsSpan(paddle, 5).SequenceEqual(new byte[] { 3, 11, 5, 10, 10 }) &&
            lowMemory.AsSpan(dash, 5).SequenceEqual(new byte[] { 4, 2, 6, 4, 2 }),
            "the smallest stream retains the surface paddle contact and dash loop anchor");
        Check(NativeSwimming.AnimationPlanOffset == NativeSwimming.ScratchOffset + NativeSwimming.ScratchBytes &&
              NativeSwimming.SplashDescriptorOffset == NativeSwimming.AnimationPlanOffset + 4 &&
              NativeSwimming.PaddleDescriptorOffset == NativeSwimming.SplashDescriptorOffset + 4 &&
              NativeSwimming.DashDescriptorOffset == NativeSwimming.PaddleDescriptorOffset + 4 &&
              NativeSwimming.WaterJumpDescriptorOffset == NativeSwimming.DashDescriptorOffset + 4 &&
              NativeSwimming.DiveDescriptorOffset == NativeSwimming.WaterJumpDescriptorOffset + 4 &&
              NativeSwimming.DashTicksOffset == NativeSwimming.DiveDescriptorOffset + 4 &&
              NativeSwimming.DataBytes >= NativeSwimming.DiveVoiceOffset + 4 && NativeSwimming.DataBytes % 4 == 0 &&
              NativeSwimming.ShimmerScannedOffset == NativeSwimming.DataBytes && NativeSwimming.PlayPhase < NativeSwimming.DriftOffset &&
              NativeSwimming.DriftOffset < NativeSwimming.LastFrameOffset && NativeSwimming.ChainOffset < NativeSwimming.BubblesOffset &&
              NativeSwimming.BubblesOffset + NativeSwimming.Bubbles * NativeSwimming.BubbleBytes == NativeSwimming.ScratchOffset &&
              NativeSwimming.PrimAreasOffset == NativeSwimming.DataBytes + NativeSwimming.ShimmerBytes,
            "the controller's data holds the swim's playing, his strokes' and bubbles' counts, the bubbles, the water's light after it");
    }

    /// <summary>The swimming's last gaps (2026-11-30): the camera as Spyro 2's under water, sounds, bubbles, the screen's tint under the
    /// water, the world's levels, lava and ooze moving, every look's lake bed blue, the shore's edge tinted.</summary>
    static void Polish()
    {
        const uint at = 0x80089000, update = 0x8007B000, particles = 0x8007C100;
        var (code, _, data, late) = NativeSwimming.ControllerParts(at, update, particles);
        uint W(byte[] c, uint a) => BinaryPrimitives.ReadUInt32LittleEndian(c.AsSpan((int)(a - at)));
        var early = Enumerable.Range(0, (int)(late - at) / 4).Select(i => W(code, at + 4 * (uint)i)).ToList();
        var lateWords = Enumerable.Range(0, (int)(data - late) / 4).Select(i => W(code, late + 4 * (uint)i)).ToList();
        bool Loads(IEnumerable<uint> words, uint address) => words.Any(w => UniversalMips.Op(w) == 15 && (uint)(UniversalMips.Imm(w) << 16) == ((address + 0x8000) & 0xFFFF0000)) &&
            words.Any(w => UniversalMips.Imm(w) == (address & 0xFFFF) && UniversalMips.IsLoad(w));
        bool Stores(IEnumerable<uint> words, uint address) => words.Any(w => UniversalMips.Op(w) == 15 && (uint)(UniversalMips.Imm(w) << 16) == ((address + 0x8000) & 0xFFFF0000)) &&
            words.Any(w => UniversalMips.Imm(w) == (address & 0xFFFF) && UniversalMips.Op(w) is 40 or 41 or 43);
        // 1. The camera: behind him as Spyro 2's (its pitch follows his; it goes down through the swim floor where it wants to be).
        Check(Loads(early, NativeSwimming.CameraWorkZ), "under water the camera goes where it wants to be, down through the swim floor (it reads its wanted height)");
        Check(early.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == NativeSwimming.PitchOffset), "the camera's pitch follows his own (nose down: it looks down on him)");
        Check(NativeSwimming.CameraPitchHigh - NativeSwimming.CameraFollow * NativeSwimming.DivePitch is > 400 and <= NativeSwimming.CameraPitchTop + 400 &&
              NativeSwimming.CameraPitchHigh - NativeSwimming.CameraFollow * NativeSwimming.PitchMost < 0,
            "diving nose down it looks down on him from behind (Spyro 2: 44 degrees), climbing nose up it looks up at him");
        Check(NativeSwimming.CameraBehind is > 300 and < 1500 && NativeSwimming.CameraOverWater > 0, "coming up the camera is put behind him over the water, not over his back");
        // 2. Sounds: Spyro the Dragon's own splash (global 0x1D) through the game's own call, louder and deeper as he dives, quiet for strokes.
        Check(early.Contains(UniversalMips.EncodeJ(3, NativeSwimming.PlaySound)) && Loads(early, NativeSwimming.SoundMap) &&
              early.Contains(UniversalMips.EncodeI(9, 0, 4, NativeSwimming.SplashSound)), "each splash is heard: the game's water splash through its sound call");
        Check(Stores(early, NativeSwimming.SoundOverride) && Stores(early, NativeSwimming.SoundPitch) && Stores(early, NativeSwimming.SoundVolume),
            "its volume and pitch through the call's own overrides, cleared after it");
        int playSound = early.IndexOf(UniversalMips.EncodeJ(3, NativeSwimming.PlaySound));
        Check(early[playSound - 1] == UniversalMips.EncodeI(9, 0, 6, 16),
            "the host mixer preserves each swim cue's own volume after the first frame");
        Check(NativeSwimming.StrokeVolume < 0x2000 && NativeSwimming.UnderStrokeVolume < NativeSwimming.StrokeVolume && NativeSwimming.DiveVolume > 0x2000 &&
              NativeSwimming.UnderStrokePitch < NativeSwimming.StrokePitch && NativeSwimming.DiveSoundPitch < 0x800, "strokes quiet (under the water muffled), the dive's splash big and deep");
        Check(lateWords.Any(w => w == UniversalMips.EncodeI(9, 0, 5, NativeSwimming.StrokeVolume)) && lateWords.Any(w => w == UniversalMips.EncodeI(9, 0, 5, NativeSwimming.UnderStrokeVolume)),
            "his strokes are heard, on the surface and under it");
        Check(lateWords.Contains(UniversalMips.EncodeI(9, 0, 14, NativeSwimAnimations.PaddleFrame)) &&
              lateWords.Contains(UniversalMips.EncodeI(40, 16, 8, NativeSwimming.SurfacePaddleOffset)) &&
              lateWords.Contains(UniversalMips.EncodeI(36, 16, 8, NativeSwimming.SurfacePaddleOffset)),
            "the full and half-density strokes share one visible contact phase for the paddle and wake");
        Check(early.Contains(UniversalMips.EncodeJ(3, NativeSwimming.StopSound)) &&
              early.Any(w => UniversalMips.Op(w) == 43 && UniversalMips.Imm(w) == NativeSwimming.SwimLoopWasWantedOffset),
            "the swim loops retire through the host sound routine after their fade");
        Check(early.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == NativeSwimming.DiveDescriptorOffset) &&
              early.Any(w => UniversalMips.Op(w) == 43 && UniversalMips.Imm(w) == NativeSwimming.DiveVoiceOffset),
            "a deliberate surface dive selects its entry cue and the plunge loop");
        Check(early.Any(w => UniversalMips.Op(w) == 36 && UniversalMips.Imm(w) == NativeSwimming.PlayNextFrame) &&
              early.Any(w => UniversalMips.Op(w) == 9 && UniversalMips.Imm(w) == NativeSwimming.FirstDashUpdates),
            "a dash can reach its last pose after release, with a time limit when its animation is unavailable");
        // 3. Bubble packets share the scene's depth buckets. The waterline effects and tint keep the screen overlay.
        Check(lateWords.Contains(UniversalMips.EncodeJ(3, NativeSwimming.Project)) && lateWords.Contains(UniversalMips.EncodeJ(3, NativeSwimming.Random)) &&
              Loads(lateWords, NativeSwimBubbleDepth.DrawCursor) && Loads(lateWords, NativeSwimBubbleDepth.DepthBuckets) &&
              Loads(lateWords, NativeSwimming.FrameBuffer) && lateWords.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == NativeSwimming.FrameList),
            "bubbles use the active scene's projection and depth table, waterline effects keep the next frame's overlay");
        const int commonWords = 3 * 2;
        const int tintWords = 1 + 3 + 2 * 5;
        const int surfaceWords = NativeSwimming.Ripples * (1 + NativeSwimming.RippleSides * (NativeSwimming.RipplePacketWords - 1));
        int sprayWords = new[] { NativeSwimming.DiveSprayCount, NativeSwimming.JumpSprayCount, NativeSwimming.LandingSprayCount }.Max()
            * NativeSwimSpray.PacketWords;
        // Include every waterline effect in the bound, even when a camera or swim mode excludes it.
        int maxSprayWords = surfaceWords + tintWords + sprayWords;
        Check(NativeSwimming.DiveSpray.Length == NativeSwimming.DiveSprayCount &&
              NativeSwimming.JumpSprayPoints.Length == NativeSwimming.JumpSprayCount &&
              NativeSwimming.LandingSprayPoints.Length == NativeSwimming.LandingSprayCount &&
              NativeSwimming.UnderwaterTintClearance > 0 &&
              NativeSwimming.PrimAreaBytes >= 4 * (commonWords + maxSprayWords) &&
              NativeSwimming.ScratchOffset + NativeSwimming.ScratchBytes == NativeSwimming.AnimationPlanOffset,
            "the wake, contact spray and tint fit each overlay buffer when their visibility overlaps");
        Check(lateWords.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == NativeSwimming.SprayTexturePaletteOffset) &&
              lateWords.Any(w => UniversalMips.Op(w) == 35 && UniversalMips.Imm(w) == NativeSwimming.SprayTexturePageOffset) &&
              lateWords.Contains(UniversalMips.EncodeI(15, 0, 9, 0x2E00)),
            "the water spray uses a translucent textured quad with the relocated palette and page");
        Check(Loads(lateWords, NativeSwimming.SparxMoby) && lateWords.Contains(UniversalMips.EncodeI(15, 0, 12, 0x5A00)) &&
              lateWords.Contains(UniversalMips.EncodeI(15, 0, 8, 0x5000)),
            "the bubble follows the native Sparx actor and writes a terminated shaded polyline");
        uint clearSparxBubble = UniversalMips.EncodeI(40, 16, 0, NativeSwimming.SparxBubbleAge);
        uint setSurfaceMode = UniversalMips.EncodeI(9, 0, 8, NativeSwimming.ModeSurface);
        Check(early.Zip(early.Skip(1)).Any(pair => pair.First == clearSparxBubble && pair.Second == setSurfaceMode) &&
              early.Count(word => word == clearSparxBubble) >= 3,
            "resurfacing clears Sparx's bubble immediately and each dive starts with its growth reset");
        int rippleDecay = lateWords.IndexOf(UniversalMips.EncodeI(9, 20, 8, -1));
        Check(rippleDecay >= 0 && lateWords[rippleDecay + 1] == UniversalMips.EncodeI(43, 18, 8, 12),
            "a ripple stores its loaded lifetime minus one before building its GPU packet");
        Check(NativeSwimming.RipplePacketWords == 4 &&
              lateWords.Contains(UniversalMips.EncodeI(15, 0, 10, 0x4200)),
            "the wake draws connected translucent lines within the double-buffered packet budget");
        Check(lateWords.Contains(UniversalMips.EncodeI(36, 18, 10, NativeSwimming.BreathRise)) &&
              NativeSwimming.Bubbles * NativeSwimming.BubbleBytes + NativeSwimming.BubblesOffset == NativeSwimming.ScratchOffset,
            "each rising breath uses a speed from its own bounded record");
        Check(Loads(lateWords, NativeSwimming.CameraZ) && NativeSwimming.TexturePage(2) == 0xE1000240u && NativeSwimming.TexturePage(3) == 0xE1000260u &&
              NativeSwimming.TintTaken.R > NativeSwimming.TintTaken.B && NativeSwimming.TintAdded.B > NativeSwimming.TintAdded.R, "under the water the screen loses red and gains blue");
        // (the GTE's rotation and translation kept around the projection)
        Check(lateWords.Count(w => (w & 0xFFE007FF) == 0x48400000) == 8 && lateWords.Count(w => (w & 0xFFE007FF) == 0x48C00000) == 8,
            "the camera's rotation the projection loads is put back");
        // 4. The world's levels: the late part hooks itself in at play.
        var (hooked, hookedEntry, hookedData, hookedLate) = NativeSwimming.ControllerParts(at, update, NativeSwimming.RuntimeChain);
        var hookedWords = Enumerable.Range(0, (int)(hookedData - at) / 4).Select(i => W(hooked, at + 4 * (uint)i)).ToList();
        Check(hookedLate > at && Stores(hookedWords, NativeSwimming.ParticleUpdateGlobal) && Loads(hookedWords, NativeSwimming.ParticleUpdateGlobal),
            "a world level's controller hooks its late part into the level's particle update at play");
        Check(!hookedWords.Any(w => UniversalMips.Op(w) == 2 && ((w & 0x3FFFFFF) << 2 | 0x80000000) is var t &&
              t != update && t != NativeSwimming.StopSound && t != NativeSwimSurfaceMotion.AddVelocity && (t < at || t >= hookedData)) &&
              hookedWords.Any(w => (w & 0xFC1FFFFF) == 8 && (w >> 21 & 31) == 8), "it goes on to the update it found (jr), never a fixed one");
        var packedPlace = NativeSwimming.ControllerParts(at, update, particles, schedule: true, cacheGlobals: true);
        var packedWorld = NativeSwimming.ControllerParts(at, update, NativeSwimming.RuntimeChain, schedule: true, cacheGlobals: true);
        Check(packedPlace.Code.Length < code.Length && packedWorld.Code.Length < hooked.Length &&
              packedWorld.Code.Length > packedPlace.Code.Length && NativeSwimming.RoomNeeded >= packedWorld.Code.Length,
            "the smaller controller preserves both binding modes, and Random Game counts the larger one");
        // 5. Lava and ooze move: the kinds of a random level's liquids; their corners apart; the light alone where no one swims.
        var lava = Face("51", 100, AuthoredSurfaceKind.Lava) with { Material = new AuthoredMaterial(10, 7) };
        var ooze = Face("52", 100, AuthoredSurfaceKind.DeadlyOoze) with { Material = new AuthoredMaterial(10, 8), Vertices = [new(512, 0, 100), new(768, 0, 100), new(768, 256, 100), new(512, 256, 100)] };
        var ground = Face("53", 0, null);
        var random = SceneDocument.New("Lava Test") with { Surfaces = [ground, lava, ooze], Design = [new("start", new(0, 0, 0), new(1, 0, 0), 0)],
            TargetBinding = new SceneTargetBinding("drycanyon", 21, 24, 23, UniversalSourceLibrary.OriginalUsaSha256, 177) };
        Check(NativeSwimming.LiquidsMove(random) && !NativeSwimming.Applies(random), "a random level with lava and ooze moves them, though it doesn't swim");
        Check(!NativeSwimming.LiquidsMove(random with { Design = null }), "a level made otherwise (Spyro the Dragon's own, imported, hand-made) is left as it is");
        Check(!NativeSwimming.LiquidsMove(random with { TargetBinding = null }) && NativeSwimming.LiquidsMove(random with { TargetBinding = null, WorldLevelId = 72 }),
            "in the new level slot nothing is added (Create BIN puts no code there); a level of the world moves them");
        var prepared = NativeSwimming.Prepare(random);
        var kinds = NativeSwimming.LiquidKinds(prepared)!;
        Check(kinds.Length == NativeSwimming.Materials && kinds[0] == 0 && kinds[1] == 2 && kinds[2] == 3 && kinds.Skip(3).All(k => k == 0),
            "the materials' kinds in the level's own order: ground none, lava 2, ooze 3");
        Check(prepared.Surfaces[1].NearColors!.Select(c => c.R & 7).Distinct().Count() > 1 && prepared.Surfaces[0] == ground,
            "the liquids' corners take colours apart (the light moves across them); the ground is untouched");
        Check(NativeSwimming.Prepare(random with { Design = null }).Surfaces.SequenceEqual(random.Surfaces), "a level made otherwise compiles byte for byte as before");
        var (lq, lqEntry, lqData, lqLate) = NativeSwimming.LiquidLightParts(at, update, particles);
        var lqWords = Enumerable.Range(0, (int)(lqData - at) / 4).Select(i => W(lq, at + 4 * (uint)i)).ToList();
        Check(lqEntry == at && lqLate > at && lqData == at + lq.Length - NativeSwimming.LiquidShimmerAt - NativeSwimming.ShimmerBytes &&
              lqWords.Contains(UniversalMips.EncodeJ(2, update)) && lqWords.Contains(UniversalMips.EncodeJ(2, particles)) && Loads(lqWords, NativeSwimming.SectorList),
            "the liquids' light alone: on to the level's update, its light, on to its particle update");
        Check(lq.Length < code.Length / 2 && NativeSwimming.LiquidRoomNeeded < NativeSwimming.RoomNeeded, "it is much smaller than the swimming");
        Check(lqWords.Any(w => UniversalMips.Op(w) == 36 && UniversalMips.Imm(w) == NativeSwimming.LiquidKindsOffset) &&
              NativeSwimming.LiquidShimmerAt > NativeSwimming.ChainOffset, "it reads each face's material's kind (its data: the chain word, then the light)");
        var (lqHooked, _, lqHookedData, _) = NativeSwimming.LiquidLightParts(at, update, NativeSwimming.RuntimeChain);
        Check(Stores(Enumerable.Range(0, (int)(lqHookedData - at) / 4).Select(i => W(lqHooked, at + 4 * (uint)i)), NativeSwimming.ParticleUpdateGlobal),
            "in a world level it hooks itself in too");
        // 6. Every look's lake bed reads as under water: on a texture with little blue (Stone Hill's look) it turns blue, not dark green.
        var sand = new ColorRgba(176, 116, 56); var grass = new ColorRgba(70, 150, 40); var white = new ColorRgba(128, 128, 128);
        foreach (var (texture, name) in new[] { (sand, "sand"), (grass, "grass") })
        {
            var c = NativeSwimming.TintedOver(white, texture, 100);
            int sr = texture.R * c.R / 128, sg = texture.G * c.G / 128, sb = texture.B * c.B / 128;
            Check(sb >= sr && sb * 10 >= sg * 8, $"{name} under the water shows blue (not dark green): ({sr}, {sg}, {sb})");
            var old = NativeSwimming.Tinted(white, 100);
            int ob = texture.B * old.B / 128, og = texture.G * old.G / 128;
            Check(ob * 10 < og * 8 || name == "sand" && ob < texture.R * old.R / 128 + 40, $"(the old tint left {name} green: blue {ob}, green {og})");
        }
        Check(NativeSwimming.TintedOver(white, sand, 0) == white, "above the water the colour stays");
        Check(NativeSwimming.TintStart <= 1, "the bed is tinted right to the shore's edge (a seam in the water's surface shows tinted bed, not bright sand)");
        // Its wiring: Create BIN gives the bed its texture's colour, the world's levels hook in, Random Game counts the light.
        string? top = AppContext.BaseDirectory;
        while (top != null && !File.Exists(Path.Combine(top, "spyro-level-catalog.json"))) top = Path.GetDirectoryName(top);
        string Src(string rel) => File.ReadAllText(Path.Combine(top ?? throw new InvalidOperationException("source tree not found"), rel));
        string exporter = Src("src/Spyro.Editor.Core/Exporting/NativeAuthoredProjectExporter.cs"), world = Src("src/Spyro.Editor.Core/Exporting/NativeNewWorldExport.cs"),
            game = Src("src/Spyro.Editor.App/Views/MainWindow.RandomGame.cs");
        Check(exporter.Contains("NativeSwimming.Prepare(doc,m=>NativeAuthoredFarColors.Average") && exporter.Contains("NativeSwimming.InstallLiquidLight(") &&
              exporter.Contains("kinds:NativeSwimming.LiquidKinds(built)"), "Create BIN: the bed by its texture, the liquids' light, the kinds");
        Check(world.Contains("late: true") && world.Contains("hooked: true") && world.Contains("NativeSwimAnimations.ApplyToWorldLevelAsync"),
            "the world's levels swim with Spyro 2's swims, their light, sounds and bubbles");
        Check(game.Contains("NativeSwimming.LiquidRoomNeeded"), "Random Game keeps room for the liquids' light");
        string swimming = Src("src/Spyro.Editor.Core/Exporting/NativeSwimming.cs");
        Check(swimming.Contains("bool shared = late && !hooked && particle == null") && swimming.Contains("(hooked || shared) && late ? RuntimeChain"),
            "a place whose start-up is shared hooks the late part in at play (its binding can't change for it alone)");
        Check(NativeSwimming.TintTaken.R <= 32 && NativeSwimming.TintAdded.B <= 160, "the screen's tint under the water is gentle");
    }
}
