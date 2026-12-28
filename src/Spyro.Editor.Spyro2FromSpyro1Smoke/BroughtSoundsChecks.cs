using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Host = Spyro.Editor.Core.Spyro2.Spyro2Spyro1Convert.HostAnimation;

/// <summary>Source-free checks of the brought things' own sounds: the settings turned from one game's into the other's, the
/// sound a container breaks with, a creature's sounds laid over its host's animations and code, and a whole synthetic level
/// with room for them, with the sample already there, and without room.</summary>
internal static class BroughtSoundsChecks
{
    /// <summary>A sample of <paramref name="blocks"/> blocks that ends by itself (or loops), told apart by its first byte.</summary>
    private static byte[] Sample(byte mark, int blocks = 2, bool loops = false)
    {
        byte[] s = new byte[16 * blocks];
        for (int i = 0; i < blocks; i++) { s[16 * i] = 0x0C; s[16 * i + 2] = mark; }
        s[^15] = (byte)(loops ? 3 : 1);
        return s;
    }

    private static byte[] Settings(int pitch, int steps = 0, int step = 0, int mode = 0)
    {
        byte[] d = new byte[20];
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(0xA), (ushort)pitch); BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(0xC), (ushort)steps);
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(0xE), (ushort)step); BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(0x10), mode);
        return d;
    }

    private static BroughtSounds.Sound Sound(byte mark, int blocks = 2) => BroughtSounds.FromSpyro1(Settings(0x400), Sample(mark, blocks))!;
    private static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
    private static Host Animation(int frames, double endHeight, params int[] sounds) =>
        new(frames, [], [.. Enumerable.Range(0, frames).Select(f => f < sounds.Length ? sounds[f] : -1)], new(frames, 1, endHeight, endHeight, 0, 1));

    public static void Run(Action<bool, string> check)
    {
        // ---- settings
        (int Low, int High) Pitches(int steps, int step, int mode) { var d = BroughtSounds.FromSpyro1(Settings(0x400, steps, step, mode), Sample(1))!.Descriptor; return (U16(d, 0xC), U16(d, 0xE)); }
        check(Pitches(0, 0, 0) == (0x400, 0x400), "sounds: one pitch stays one pitch");
        check(Pitches(4, 6, 0) == (0x400 - 12, 0x400 + 6), "sounds: steps about the pitch become the lowest and the highest");
        check(Pitches(4, 6, 1) == (0x400, 0x400 + 18) && Pitches(4, 6, 2) == (0x400 - 18, 0x400), "sounds: steps up from it, and up to it");
        check(BroughtSounds.FromSpyro1(Settings(0x400), Sample(1, 2, loops: true)) is null, "sounds: one that plays until the game stops it is left out (a host's code never stops it)");
        check(BroughtSounds.FromSpyro1(Settings(0), Sample(1)) is null && BroughtSounds.FromSpyro1(Settings(0x10, 40, 6), Sample(1)) is null, "sounds: a pitch of nothing is left out");
        var there = BroughtSounds.ForSpyro1(new(BroughtSounds.FromSpyro1(Settings(0x400, 16, 6, 1), Sample(1))!.Descriptor, Sample(1)));
        check(there.CopyDescriptor().AsSpan(4).SequenceEqual((ReadOnlySpan<byte>)[0, 0, 0, 0, 0x32, 0, 0, 4, 16, 0, 6, 0, 1, 0, 0, 0]) && there.Sample.CopyBytes().AsSpan().SequenceEqual(Sample(1)),
            "sounds: a sequel's lowest and highest pitch become Spyro the Dragon's pitch and steps up");

        // ---- containers
        var wood = Sound(9, 4);
        BroughtSounds.Voice Things(params BroughtSounds.Sound?[] s) => new([], s);
        check(BroughtSounds.Container(Things(Sound(1), wood), wood, 3)!.Slots.Single() is { Slot: 0, Sound: var crash } && crash.SampleKey == wood.SampleKey, "sounds: a wooden chest breaks with the crash, not with its fuse or spring");
        check(BroughtSounds.Container(Things(null, Sound(2)), wood, 1)!.Slots.Single().Sound.SampleKey == Sound(2).SampleKey, "sounds: another breaks with its own first sound that ends");
        check(BroughtSounds.Container(Things(null, null), wood, 1) is null, "sounds: one without a sound has no plan");

        // ---- creatures: the host walks (2 frames), attacks (8) and falls (4: ends lowest); its code plays slot 0 as it is hit
        Host[] host = [Animation(2, 100), Animation(8, 90, 1), Animation(4, 20, -1, 2)];
        var own = new BroughtSounds.Voice([([-1, 3], 100), ([-1, -1, 4, -1], 95), ([5, -1], 10)], [Sound(20, 9), null, null, Sound(23), Sound(24), Sound(25)]);
        var plan = BroughtSounds.Creature(own, [0, 1, 2], host, [0])!;
        int SlotOf(byte mark) => plan.Slots.First(s => s.Sound.SampleKey == Sound(mark).SampleKey).Slot;
        check(plan.Slots.Select(s => s.Slot).Distinct().Count() == plan.Slots.Count && plan.Slots.Count(s => s.Slot == 0) == 1, "sounds: a slot holds one sound");
        check(plan.Frames[0].SequenceEqual([-1, SlotOf(23)]) && plan.Frames[1].Select((s, f) => (s, f)).Single(x => x.s >= 0) == (SlotOf(24), 4) && plan.Frames[2].SequenceEqual([SlotOf(25), -1, -1, -1]),
            "sounds: each comes at the same moment of the animation, on the host's frames");
        check(plan.Slots[0].Slot == 0 && plan.Slots[0].Sound.SampleKey == Sound(20, 9).SampleKey && plan.Slots[1].Sound.SampleKey == Sound(25).SampleKey, "sounds: the code's cry first, then the fall's, so that these get the room");
        var silentFall = new BroughtSounds.Voice([([-1, 1], 100), ([-1], 10)], [null, Sound(31), Sound(32, 6)]);
        check(BroughtSounds.Creature(silentFall, [0, 0, 1], host, [0])!.Slots[0] is { Slot: 0, Sound: var cry } && cry.SampleKey == Sound(31).SampleKey, "sounds: with a silent fall the code's slot takes the creature's cry");
        check(BroughtSounds.Creature(own, [0, 1, 2], host, [1])!.Slots.All(s => s.Slot != 1), "sounds: with a fall that is heard the code's slot stays empty");
        check(BroughtSounds.Creature(silentFall, [0], [Animation(2, 100)], [0], fodder: true)!.Slots[0].Sound.SampleKey == Sound(32, 6).SampleKey, "sounds: an animal cries its longest as it turns into a butterfly");
        check(BroughtSounds.Creature(new([], [null]), [0], [Animation(2, 100)], [0]) is null, "sounds: a creature without sounds has no plan");
        check(BroughtSounds.Creature(own, [-1, 7, 2], host, [])!.Frames.Take(2).All(f => f.All(s => s < 0)), "sounds: an animation it does not have plays none");
        check(BroughtSounds.Unnamed([5, 6, 0xFF], host).SetEquals([0]), "sounds: the code's slots are those that no frame names");
        byte[] beast = new byte[0x14 + 4]; beast[0] = 1; beast.AsSpan(4, 16).Fill(0xFF); beast[4 + 3] = 41; beast[4 + 5] = 42;
        byte[] still = [0xFF, 0xFF, 0xFF, 0xFF, 7, 8, 0xFF, 0xFF, .. new byte[12]];
        check(BroughtSounds.HostNumber(beast, 5) == 42 && BroughtSounds.HostNumber(beast, 0) == 41 && BroughtSounds.HostNumber(still, 1) == 8 && BroughtSounds.HostNumber(still, 6) == 7,
            "sounds: with no room a thing takes the host's sound of that slot, else the host's first");
        beast.AsSpan(4, 16).Fill(0xFF);
        check(BroughtSounds.HostNumber(beast, 0) == 0xFF, "sounds: a silent host has none to lend");
    }

    /// <summary>A synthetic level with a brought chest: <paramref name="apply"/> imports it with the sounds given, for a level
    /// whose bank holds <paramref name="bank"/>, and gives the entry and the warnings.</summary>
    public static void InLevel(Action<bool, string> check, Func<byte[], Func<byte[], string, IReadOnlyList<BroughtSounds.Sound?>>?, (byte[] Entry, IReadOnlyList<string> Warnings)> apply,
        Func<byte[], int, byte[]> model, byte[] plainBank)
    {
        var broken = Sound(77, 4);
        IReadOnlyList<BroughtSounds.Sound?> Own(byte[] slots, string level) => [broken, .. new BroughtSounds.Sound?[15]];
        Spyro2SoundTable Table(byte[] entry)
        {
            var subs = Spyro2LevelData.Subfile(entry, "level");
            return Spyro2SoundTable.Read(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray(), "level");
        }
        var (with, warned) = apply(plainBank, Own);
        var table = Table(with);
        byte slot = model(with, 244)[4];
        check(slot == 2 && table.Count == 3 && table.Sample(slot).AsSpan().SequenceEqual(broken.Sample) && U16(table.Descriptor(slot), 6) == 0x2CCC, "sounds in a level: the chest's slot 0 plays its own sample, added after the level's");
        check(!warned.Any(w => w.Contains("sound")), "sounds in a level: nothing to say when all fit");
        var (without, _) = apply(plainBank, null);
        check(Table(without).Count == 2, "sounds in a level: without the other game's bank nothing is added");
        // Full: the level's last sample runs on to all the sound chip holds, but for less than one sample more.
        byte[] full = new byte[Spyro2SoundTable.MaxBankBytes - 32];
        plainBank.AsSpan(0, 0x110).CopyTo(full);
        for (int at = 0x110; at < full.Length; at++) full[at] = (byte)(at % 16 == 1 ? 0 : 0x11);
        full[^15] = 1;
        var (silent, said) = apply(full, Own);
        check(model(silent, 244)[4] == 0xFF && Table(silent).Count == 2 && said.Count(w => w.Contains("makes no sound")) == 1, "sounds in a level: with the sound memory full and no basket or vase of the level's the chest is silent, and that is said, not refused");
    }
}
