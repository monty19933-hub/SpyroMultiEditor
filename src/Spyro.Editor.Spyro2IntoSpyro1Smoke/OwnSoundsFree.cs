using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Checks (no disc) of the sequels' own sounds in Spyro the Dragon: laid over the donor's animations and code, put
/// into the source level the kinds are copied from, and carried into a level with and without room for them.</summary>
static class OwnSoundsFree
{
    static byte[] Sample(byte mark, int blocks = 2)
    {
        byte[] s = new byte[16 * blocks];
        for (int i = 0; i < blocks; i++) { s[16 * i] = 0x0C; s[16 * i + 2] = mark; }
        s[^15] = 1;
        return s;
    }

    static BroughtSounds.Sound Sound(byte mark, int low, int high)
    {
        byte[] d = new byte[20];
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(6), 0x2CCC); BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(0xC), (ushort)low); BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(0xE), (ushort)high);
        return new(d, Sample(mark));
    }

    /// <summary>A made-up Spyro the Dragon level with one sound, whose bank's used part is <paramref name="used"/> bytes long.</summary>
    static UniversalLevelData Level(int used = 32)
    {
        int bankLength = (used + 0x7FF) / 0x800 * 0x800, vram = 0x80000 + bankLength, data = 0x800 + vram, model = data + 0x800, scene = model + 0x800;
        byte[] b = new byte[scene + 0x800];
        void Put(int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v);
        Put(0, 0x800); Put(4, vram); Put(8, data); Put(12, 0x800); Put(16, model); Put(20, 0x800); Put(24, scene); Put(28, 0x800);
        Put(0x50, model); Put(0x54, model + 4); b[0x152] = 0x26;
        for (int at = 0; at < used; at += 16) { b[0x80800 + at] = 0x0C; b[0x80800 + at + 2] = 0x77; }
        b[0x80800 + used - 15] = 1;
        for (int i = 0; i < 6; i++) Put(data + i * 4, 4);
        Put(data + 28, 4);
        Put(data + 32, 0x108 + 20); Put(data + 32 + 0x104, 1);
        b[data + 32 + 0x108 + 8] = 0x32; b[data + 32 + 0x108 + 11] = 8;
        return new(b);
    }

    public static void Run(Action<bool, string> check, byte[] donorPackage, Func<BroughtSounds.Plan, byte[]> build)
    {
        // ---- laid over the donor: its code plays slot 1 (no frame names it), its frames slot 0.
        var voice = new BroughtSounds.Voice([([-1, 1], 100), ([0], 10)], [Sound(11, 0x400, 0x400), Sound(12, 0x3E0, 0x41E)]);
        var pot = Spyro2IntoSpyro1.Kinds.First(k => k.Category == Spyro2IntoSpyro1Category.Container);
        var beast = Spyro2IntoSpyro1.Kinds.First(k => k.Category == Spyro2IntoSpyro1Category.Enemy);
        var scenery = Spyro2IntoSpyro1.Kinds.First(k => k.Category == Spyro2IntoSpyro1Category.Prop);
        int animations = BinaryPrimitives.ReadInt32LittleEndian(donorPackage);
        var broken = BroughtSounds.InSpyro1(pot, voice, donorPackage)!;
        check(broken.Slots.Single() is { Slot: 0, Sound: var crash } && crash.SampleKey == Sound(11, 1, 1).SampleKey && broken.Frames.Count == animations, "own sounds: a container's first sound in the slot its donor's code plays as it breaks");
        check(BroughtSounds.InSpyro1(scenery, voice, donorPackage) is null, "own sounds: scenery keeps its donor's (none)");
        var plan = BroughtSounds.InSpyro1(beast with { Animations = [.. Enumerable.Repeat(0, animations)] }, voice, donorPackage)!;
        check(plan.Frames.Count == animations && plan.Slots.Any(s => s.Sound.SampleKey == Sound(12, 1, 1).SampleKey), "own sounds: a creature's come with the frames of the animations it shows");

        // ---- the converted model names the slots in its frames
        byte[] package = build(new([], [[-1, 2, -1, -1], [-1], [3, -1, -1, -1, -1, -1]]));
        uint Frame(int a, int f) => BinaryPrimitives.ReadUInt32LittleEndian(package.AsSpan(BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38 + 4 * a)) + 0x24 + 8 * f)) >> 24;
        check(Frame(0, 0) == 0xFF && Frame(0, 1) == 2 && Frame(1, 0) == 0xFF && Frame(2, 0) == 3 && Frame(2, 5) == 0xFF, "own sounds: the model's frames name the slots given, the others none");

        // ---- into the source level, then into a level with room and one without
        var source = Level();
        byte[] kind = [1, 0, 0, 0, .. Enumerable.Repeat((byte)0xFF, 16)];
        BroughtSounds.AddTo(source, [(kind, new([(0, Sound(21, 0x400, 0x400)), (3, Sound(22, 0x3E0, 0x41E))], []), null, Spyro2IntoSpyro1Category.Container)]);
        var bank = new NativeLevelSoundLayout(source.Bytes).Sound;
        check(kind[4] == 1 && kind[7] == 2 && kind[5] == 0xFF && bank.Descriptors.Count == 3, "own sounds: the source level holds them after its own, the slots name them");
        check(bank.Descriptors[1].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(21)) && bank.Descriptors[2].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(22)) && bank.Descriptors[1].Pitch == 0x400 && bank.Descriptors[2].Pitch == 0x3E0,
            "own sounds: the samples as they were, at their pitch");
        var room = Level(); byte[] placed = [.. kind];
        var fits = UniversalAssetImport.ImportSounds(placed, source, room, optional: true);
        var there = new NativeLevelSoundLayout(room.Bytes).Sound;
        check(fits is { SlotsBound: 2, SlotsSilenced: 0 } && there.Descriptors[placed[4]].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(21)) && there.Descriptors[placed[7]].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(22)), "own sounds: both come along where there is room");
        byte[] tight = [.. kind], refused = [.. kind];
        var some = UniversalAssetImport.ImportSounds(tight, source, Level(NativeSoundBankCodec.SpuUploadByteLength / 0x800 * 0x800 - 32), optional: true);
        check(some is { SlotsBound: 1, SlotsSilenced: 1 } && tight[4] == 1 && tight[7] == 0xFF, "own sounds: with room for one the first comes, the other is left silent and counted");
        // A level whose data part is full to the last sector: a sound's settings would make it (and the game's memory used) grow.
        var packed = Level(); int data = BinaryPrimitives.ReadInt32LittleEndian(packed.Bytes.AsSpan(8)), entries = (0x800 - 32 - 0x108) / 20;
        BinaryPrimitives.WriteInt32LittleEndian(packed.Bytes.AsSpan(data + 32), 0x108 + 20 * entries); BinaryPrimitives.WriteInt32LittleEndian(packed.Bytes.AsSpan(data + 32 + 0x104), entries);
        for (int i = 1; i < entries; i++) packed.Bytes.AsSpan(data + 32 + 0x108, 20).CopyTo(packed.Bytes.AsSpan(data + 32 + 0x108 + 20 * i));
        int size = packed.Bytes.Length; byte[] quiet = [.. kind];
        var held = UniversalAssetImport.ImportSounds(quiet, source, packed, optional: true, grow: false);
        check(held.SlotsSilenced == 2 && quiet[4] == 0xFF && packed.Bytes.Length == size, "own sounds: a level that may not grow keeps its size and goes without them");
        // ---- what the level's own objects need goes in first, whatever the order they are asked for in
        const int bankEnd = NativeSoundBankCodec.SpuUploadByteLength / 0x800 * 0x800;
        byte[] Brought(params (int Slot, byte Mark)[] sounds)
        {
            byte[] p = build(new([], [[-1, 2, -1, -1], [-1], [3, -1, -1, -1, -1, -1]]));
            p.AsSpan(4, 16).Fill(0xFF);
            BroughtSounds.AddTo(source, [(p, new([.. sounds.Select(s => (s.Slot, Sound(s.Mark, 0x400, 0x400)))], []), null, Spyro2IntoSpyro1Category.Enemy)]);
            return p;
        }
        byte[] early = Brought((1, 31), (2, 32)), late = Brought((2, 33), (3, 34)), needed = Brought((0, 35));
        check(BroughtSounds.FirstSlot(early) == 1 && BroughtSounds.FirstSlot(late) == 2 && BroughtSounds.FirstSlot(needed) == 0, "own sounds: a model's break or defeat sound is the one its host's code plays, else the first its frames name");
        var one = Level(bankEnd - 32); byte[] own = [.. early], game = [.. needed];
        var queue = new UniversalModelSounds(one, null);
        queue.Wait(7, own, source, 0x079, Spyro2IntoSpyro1Category.Enemy);
        var must = queue.Required(0x0C2, game, source);
        var (after, grew) = queue.Finish(grow: true);
        check(must is { SlotsBound: 1, SlotsSilenced: 0 } && new NativeLevelSoundLayout(one.Bytes).Sound.Descriptors[game[4]].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(35)),
            "own sounds: with room for one, the level's own object has it though the brought kind was asked for first");
        check(after.Single() is { Id: 7, Report: { SlotsBound: 0, SlotsSilenced: 2 } } && !grew && own[5] == 0xFF && own[6] == 0xFF, "own sounds: ... and the brought kind goes without, nothing refused");
        var two = Level(bankEnd - 64); byte[] first = [.. early], second = [.. late];
        queue = new UniversalModelSounds(two, null);
        queue.Wait(1, first, source, 0x079, Spyro2IntoSpyro1Category.Enemy); queue.Wait(2, second, source, 0x079, Spyro2IntoSpyro1Category.Enemy);
        var turns = queue.Finish(grow: true).Reports;
        var heard = new NativeLevelSoundLayout(two.Bytes).Sound.Descriptors;
        check(turns.All(t => t.Report is { SlotsBound: 1, SlotsSilenced: 1 }) && first[6] == 0xFF && second[7] == 0xFF && heard[first[5]].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(31)) && heard[second[6]].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(33)),
            "own sounds: every kind's break or defeat sound comes before any kind's others");
        // ---- without room for its own, a thing sounds like the level's: its donor first, then the level's own of its sort
        byte[] chest = Brought((0, 41), (2, 42)), bare = Brought((0, 43)), beaten = Brought((1, 44)), ram = Brought((2, 45), (3, 46));
        (byte[] Package, UniversalSoundReport Report) Lone(UniversalLevelData level, byte[] package, int donorClass, Spyro2IntoSpyro1Category category, byte[]? game = null)
        {
            byte[] p = [.. package]; var q = new UniversalModelSounds(level, null);
            q.Wait(1, p, source, donorClass, category);
            if (game is not null) q.Required(donorClass, game, source);
            return (p, q.Finish(grow: true).Reports.Single().Report);
        }
        UniversalLevelData Full(int cls = 0, byte[]? model = null, bool loops = false)
        {
            var level = Level(bankEnd - 16);
            if (loops) level.Bytes[0x80800 + bankEnd - 16 - 15] = 3;
            if (model is not null) level.AppendModel(cls, model);
            return level;
        }
        byte[] SlotZeroSound(int slot) { byte[] p = [.. bare]; p.AsSpan(4, 16).Fill(0xFF); p[4 + slot] = 0; return p; }
        var (p1, r1) = Lone(Full(0x0C3, SlotZeroSound(0)), chest, 0x0C3, Spyro2IntoSpyro1Category.Container);
        check(p1[4] == 0 && p1[6] == 0xFF && r1 is { SlotsBorrowed: 1, SlotsBound: 0, SlotsSilenced: 1 }, "own sounds: a full level's chest of the donor's kind lends a brought one its break sound");
        var (p2, _) = Lone(Full(0x138, SlotZeroSound(0)), chest, 0x0C2, Spyro2IntoSpyro1Category.Container);
        var (p3, _) = Lone(Full(0x0A5, SlotZeroSound(1)), beaten, 0x079, Spyro2IntoSpyro1Category.Enemy);
        check(p2[4] == 0 && p3[5] == 0, "own sounds: ... else one of the level's other chests, and another enemy of the level its cry");
        var (p4, r4) = Lone(Full(0x0A5, SlotZeroSound(1)), chest, 0x0C2, Spyro2IntoSpyro1Category.Container);
        var (p5, _) = Lone(Full(0x0C2, SlotZeroSound(0), loops: true), chest, 0x0C2, Spyro2IntoSpyro1Category.Container);
        check(p4[4] == 0xFF && r4 is { SlotsBorrowed: 0, SlotsBound: 0, SlotsSilenced: 2 } && p5[4] == 0xFF, "own sounds: a chest never cries like an enemy, and a sound that never ends is not lent");
        var shared = Level(bankEnd - 32); byte[] basket = [.. needed];
        var (p6, r6) = Lone(shared, chest, 0x0C2, Spyro2IntoSpyro1Category.Container, basket);
        check(r6.SlotsBorrowed == 1 && p6[4] == basket[4] && new NativeLevelSoundLayout(shared.Bytes).Sound.Descriptors[p6[4]].Sample.CopyBytes().AsSpan().SequenceEqual(Sample(35)), "own sounds: a chest of the game's own that comes in with it lends its sound too");
        var pair = Level(bankEnd - 32); byte[] a1 = [.. chest], a2 = [.. bare]; queue = new UniversalModelSounds(pair, null);
        queue.Wait(1, a1, source, 0x0C2, Spyro2IntoSpyro1Category.Container); queue.Wait(2, a2, source, 0x0C2, Spyro2IntoSpyro1Category.Container);
        var lent = queue.Finish(grow: true).Reports;
        check(lent[0].Report.SlotsBound == 1 && lent[1].Report.SlotsBorrowed == 1 && a1[4] == a2[4] && a1[4] != 0xFF, "own sounds: in a level without chests a brought one lends its sound to the next");
        byte[] crowded = [.. ram]; crowded.AsSpan(4, 16).Fill(0xFF); byte[] itsDonor = SlotZeroSound(1);
        BroughtSounds.AddTo(Full(), [(crowded, new([(1, Sound(47, 0x400, 0x400)), (3, Sound(48, 0x400, 0x400))], []), itsDonor, Spyro2IntoSpyro1Category.Enemy)]);
        check(crowded[5] == 0 && crowded[7] == 0xFF, "own sounds: a source level without room for them leaves a kind its donor's cry");
        bool said = false;
        try { UniversalAssetImport.ImportSounds(refused, source, Level(NativeSoundBankCodec.SpuUploadByteLength / 0x800 * 0x800 - 32)); } catch (InvalidDataException) { said = true; }
        check(said, "own sounds: the game's own objects still never lose a sound without a word");
    }
}
