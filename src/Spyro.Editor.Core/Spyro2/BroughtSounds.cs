using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The own sounds of containers and creatures brought from one game into another. In all three games an object's model
/// lists its sounds in slots; the object's code plays a slot (a container slot 0 as it breaks), and an animation's frame
/// can name one. A brought object runs the host kind's code, so its own sounds go where that code and its animations look:
/// the break or defeat sound first, the rest as the level's sound memory allows.</summary>
internal static class BroughtSounds
{
    /// <summary>A sound as the sequels keep it: 20 bytes of settings (the sample's place still 0) and the sample.</summary>
    internal sealed record Sound(byte[] Descriptor, byte[] Sample)
    {
        /// <summary>Equal for sounds that play the same sample the same way.</summary>
        public string Key { get; } = Convert.ToHexString(SHA256.HashData([.. Descriptor.AsSpan(4), .. Sample]));
        public string SampleKey { get; } = Convert.ToHexString(SHA256.HashData(Sample));
    }

    /// <summary>What an object plays at home: per animation the slot each frame names (-1 none) and how high the creature stands
    /// when it ends, and the sound in each slot.</summary>
    internal sealed record Voice(IReadOnlyList<(IReadOnlyList<int> Frames, double EndHeight)> Animations, IReadOnlyList<Sound?> Sounds);

    /// <summary>What a brought object plays: a sound per model slot, the slots in the order they matter, and per host
    /// animation the slot each frame plays (-1 none).</summary>
    internal sealed record Plan(IReadOnlyList<(int Slot, Sound Sound)> Slots, IReadOnlyList<int[]> Frames);

    private const int SlotCount = 16;
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Dictionary<string, NativeSoundBank>> Banks = new();

    /// <summary>The sounds in a kind's 16 slots, from the level its model comes from ("": a shared model, which any level's
    /// bank serves); null for an empty slot and for one that loops until the game stops it, which the host's code never does.</summary>
    public static IReadOnlyList<Sound?> Of(UniversalSourceLibrary spyro1, byte[] slots, string level)
    {
        NativeSoundBank bank;
        var banks = Banks.GetOrCreateValue(spyro1);
        string key = level.Length == 0 ? "artisans" : level;
        lock (banks)
            if (!banks.TryGetValue(key, out bank!)) banks[key] = bank = new NativeLevelSoundLayout(spyro1.Get(key).Data.Bytes).Sound;
        return [.. slots.Select(s => s < bank.Descriptors.Count && s != 0xFF ? FromSpyro1(bank.Descriptors[s].CopyDescriptor(), bank.Descriptors[s].Sample.CopyBytes()) : null)];
    }

    /// <summary>A Spyro the Dragon kind's voice, from the level its model comes from.</summary>
    public static Voice Spyro1(UniversalSourceLibrary spyro1, Spyro1Model model, string level) => Spyro1(model, Of(spyro1, model.SoundSlots, level));

    public static Voice Spyro1(Spyro1Model model, IReadOnlyList<Sound?> sounds) => new([.. model.Animations.Select(a =>
        (a.FrameSounds, a.Frames.Count == 0 ? double.MaxValue : (double)(a.Frames[^1].Max(v => -v.Z) - a.Frames[^1].Min(v => -v.Z))))], sounds);

    /// <summary>The voice of a kind of Spyro 2 or Year of the Dragon (the two games share the model's and the sounds' layout),
    /// from its model and its level's sound table.</summary>
    public static Voice Sequel(byte[] model, uint[] steps, Spyro2SoundTable table)
    {
        var (at, count) = Spyro2ModelFaces.SoundSlots(model);
        Sound?[] sounds = [.. model.AsSpan(at, count).ToArray().Select(s => s < table.Count && s != 0xFF ? FromSequel(table.Descriptor(s), table.Sample(s)) : null)];
        return new(BinaryPrimitives.ReadInt32LittleEndian(model) <= 0 ? [] : [.. Spyro2Spyro1Convert.Host(model, steps).Select(a => ((IReadOnlyList<int>)a.Sounds, a.Shape.EndHeight))], sounds);
    }

    /// <summary>A Spyro the Dragon object as a host: its animations as <see cref="Creature"/> needs them.</summary>
    public static IReadOnlyList<Spyro2Spyro1Convert.HostAnimation> Spyro1Host(Spyro1Model donor)
    {
        var scale = Spyro2Spyro1Convert.Scale(donor.Animations.SelectMany(a => a.Frames));
        return [.. donor.Animations.Select(a => new Spyro2Spyro1Convert.HostAnimation(Math.Max(1, a.Frames.Count), [], [.. a.FrameSounds],
            a.Frames.Count == 0 ? new(1, 0, 1, 1, 0, 1) : Spyro2Spyro1Convert.Measure([a.Frames[0], a.Frames[^1]], scale)))];
    }

    /// <summary>What a kind of the sequels plays in Spyro the Dragon, whose object <paramref name="donorPackage"/> is the model
    /// of gives it its behaviour; null: the donor's sounds stay (scenery, gems, a kind without sounds). <paramref name="moves"/>:
    /// a creature's own moves with the slot each of their poses plays.</summary>
    public static Plan? InSpyro1(Spyro2IntoSpyro1Kind kind, Voice voice, byte[] donorPackage, IReadOnlyList<BroughtTimed>? moves = null)
    {
        if (kind.Category is not (Spyro2IntoSpyro1Category.Container or Spyro2IntoSpyro1Category.Fodder or Spyro2IntoSpyro1Category.Enemy)
            || BinaryPrimitives.ReadInt32LittleEndian(donorPackage) <= 0) return null;
        Spyro1Model donor;
        try { donor = Spyro1Models.Read(donorPackage); }
        catch (InvalidDataException) { return null; }
        if (kind.Category == Spyro2IntoSpyro1Category.Container) return Container(voice, null, donor.Animations.Count);
        var host = Spyro1Host(donor);
        if (moves is not null)
            return Creature(voice, [.. host.Select((_, a) => a)], [.. host.Select((h, a) => h with { Frames = moves[a].Frames.Count })], Unnamed(donor.SoundSlots, host), at: [.. moves.Select(m => m.Sounds)]);
        IReadOnlyList<int> own = kind.Animations.Count > 0 ? kind.Animations : [0];
        return Creature(voice, [.. host.Select((_, a) => own[Math.Min(a, own.Count - 1)])], host, Unnamed(donor.SoundSlots, host), kind.Category == Spyro2IntoSpyro1Category.Fodder);
    }

    /// <summary>Puts the planned sounds into the source level the kinds are copied from (every kind's break or defeat sound
    /// first), so that the ordinary import takes them along. A sound its bank has no room for is left out; the break or defeat
    /// sound is then the one the donor (its model as it was, <paramref name="kinds"/>) makes.</summary>
    public static void AddTo(UniversalLevelData source, IReadOnlyList<(byte[] Package, Plan Plan, byte[]? Donor, Spyro2IntoSpyro1Category Category)> kinds)
    {
        const int descriptorLimit = 0xFE;
        for (int turn = 0; kinds.Any(k => turn < k.Plan.Slots.Count); turn++)
            foreach (var (package, plan, donor, category) in kinds.Where(k => turn < k.Plan.Slots.Count))
                try { package[4 + plan.Slots[turn].Slot] = (byte)UniversalAssetImport.ImportLocalSound(ForSpyro1(plan.Slots[turn].Sound), source, null, descriptorLimit).Index; }
                catch (InvalidDataException) { package[4 + plan.Slots[turn].Slot] = turn == 0 && donor is not null ? Number(source, donor, category) : (byte)0xFF; }
    }

    /// <summary>The number of the sound a brought thing makes that the level has no room for the own one of: what its donor
    /// makes in this level, else the level's own chests (animals, enemies), as they break or are beaten; 0xFF: none of them
    /// is there. (<paramref name="imported"/>: the game's own models that come in with it, their sounds in place.)</summary>
    public static byte LevelNumber(UniversalLevelData level, IReadOnlyList<(int Class, byte[] Package)> imported, int donorClass, Spyro2IntoSpyro1Category category)
    {
        bool Alike(Spyro2Spyro1Role role) => category switch
        {
            Spyro2IntoSpyro1Category.Container => role is Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest,
            Spyro2IntoSpyro1Category.Fodder => role == Spyro2Spyro1Role.Fodder,
            Spyro2IntoSpyro1Category.Enemy => role == Spyro2Spyro1Role.Enemy,
            _ => false,
        };
        var there = level.Registrations().Select(r => r.ClassId).ToHashSet();
        // (The plain chests first: a spring chest's first sound is its spring.)
        return Spyro2Spyro1Catalog.Kinds.Where(k => Alike(k.Role)).Select(k => k.Class).OrderBy(c => c is 0xC2 or 0xC3 ? 0 : 1).Prepend(donorClass).Distinct()
            .Select(c => imported.FirstOrDefault(m => m.Class == c).Package ?? (there.Contains(c) ? level.Package(c) : null))
            .Select(p => p is null ? (byte)0xFF : Number(level, p, category)).FirstOrDefault(n => n != 0xFF, (byte)0xFF);
    }

    /// <summary>The number in <paramref name="level"/> of the sound one of Spyro the Dragon's own models makes as it breaks (slot
    /// 0) or is beaten (the slot its code plays, else the first sound of the animation it lies down in); 0xFF: none, or one
    /// that never ends.</summary>
    private static byte Number(UniversalLevelData level, byte[] package, Spyro2IntoSpyro1Category category)
    {
        if (BinaryPrimitives.ReadInt32LittleEndian(package) <= 0) return 0xFF;
        int slot = 0;
        if (category != Spyro2IntoSpyro1Category.Container)
            try
            {
                var model = Spyro1Models.Read(package);
                var host = Spyro1Host(model);
                slot = Unnamed(model.SoundSlots, host) is { Count: > 0 } code ? code.Min()
                    : host.OrderBy(a => a.Shape.EndHeight).SelectMany(a => a.Sounds).FirstOrDefault(s => s is >= 0 and < SlotCount && model.SoundSlots[s] != 0xFF, 0);
            }
            catch (InvalidDataException) { return 0xFF; }
        byte number = package[4 + slot];
        var sounds = new NativeLevelSoundLayout(level.Bytes).Sound.Descriptors;
        return number < sounds.Count && Ends(sounds[number].Sample.CopyBytes()) ? number : (byte)0xFF;
    }

    /// <summary>The slot of a brought model's break or defeat sound, the first of its plan: the lowest its host's code plays by
    /// itself, else the lowest its frames name (<see cref="Creature"/> numbers them in that order); -1: it has no sounds.</summary>
    public static int FirstSlot(byte[] package)
    {
        if (BinaryPrimitives.ReadInt32LittleEndian(package) <= 0) return -1;
        int lowest = package.AsSpan(4, SlotCount).IndexOfAnyExcept((byte)0xFF);
        try { return Spyro1Models.Read(package) is var model && Unnamed(model.SoundSlots, Spyro1Host(model)) is { Count: > 0 } code ? code.Min() : lowest; }
        catch (InvalidDataException) { return lowest; }
    }

    /// <summary>A sequel's sound with Spyro the Dragon's settings: its lowest pitch and, when it has a range, sixteen steps up
    /// to the highest.</summary>
    public static NativeSoundDescriptor ForSpyro1(Sound s)
    {
        const int rangeSteps = 16, upward = 1;
        int low = U16(s.Descriptor, 0xC), high = U16(s.Descriptor, 0xE), step = (high - low) / (rangeSteps - 1);
        byte[] d = new byte[20];
        d[8] = 0x32;
        W16(d, 0xA, low);
        if (step > 0) { W16(d, 0xC, rangeSteps); W16(d, 0xE, step); d[0x10] = upward; }
        return new(0, d, new(0, s.Sample));
    }

    /// <summary>A Spyro the Dragon sound with the settings of the sequels' own creature sounds (loudness 0x2CCC, reach
    /// 0x1400, flag 0x80: 503 of the 900 or so in Spyro 2). Spyro the Dragon gives a pitch and, for some, a number of
    /// steps around it; the sequels give the lowest and the highest.</summary>
    internal static Sound? FromSpyro1(byte[] own, byte[] sample)
    {
        if (!Ends(sample)) return null;
        int pitch = U16(own, 0xA), steps = U16(own, 0xC), step = U16(own, 0xE), mode = BinaryPrimitives.ReadInt32LittleEndian(own.AsSpan(0x10));
        int low = pitch, high = pitch;
        if (steps > 0)
        {
            int below = mode switch { 1 => 0, 2 => steps - 1, _ => steps / 2 };
            low -= below * step; high += (steps - 1 - below) * step;
        }
        if (low is <= 0 or > 0x3FFF || high is <= 0 or > 0x3FFF) return null;
        byte[] d = new byte[20];
        W16(d, 6, 0x2CCC); W16(d, 0xA, 0x1400); W16(d, 0xC, low); W16(d, 0xE, high);
        d[0x11] = 0x80;
        return new(d, sample);
    }

    /// <summary>Whether the sample stops by itself: its first ending block does not jump back.</summary>
    internal static bool Ends(ReadOnlySpan<byte> sample)
    {
        for (int at = 0; at + 16 <= sample.Length; at += 16) if ((sample[at + 1] & 1) != 0) return (sample[at + 1] & 2) == 0;
        return false;
    }

    /// <summary>A container: the sound of its breaking in slot 0, which every host container's code plays as it breaks.
    /// It is the sample all of Spyro the Dragon's wooden chests share when the kind has it (a firework chest's slot 0 is
    /// its fuse, a spring chest's its spring), else the kind's slot 0. With <paramref name="spring"/> its own slot 0 too, in
    /// <see cref="ChestGuard.SpringSoundSlot"/>.</summary>
    public static Plan? Container(Voice own, Sound? wood, int animations, bool spring = false)
    {
        var broken = own.Sounds.FirstOrDefault(s => s is not null && wood is not null && s.Sample.AsSpan().SequenceEqual(wood.Sample)) ?? own.Sounds.FirstOrDefault(s => s is not null);
        return broken is null ? null : new([(0, broken), .. spring && own.Sounds[0] is { } up && up != broken ? new[] { (ChestGuard.SpringSoundSlot, up) } : []], [.. Enumerable.Repeat(Array.Empty<int>(), animations)]);
    }

    /// <summary>A creature: each host animation plays the frame sounds of the animation it shows, at the same moments. The
    /// slots the host's code plays itself keep their numbers (<paramref name="direct"/>) and take the creature's own sound of
    /// that number when its own code plays one too; the first of them is the host's cry as it is hit, and takes the
    /// creature's defeat sound when no animation of its defeat makes one. (<paramref name="fodder"/>: an animal turns into
    /// a butterfly at once, so its cry always goes there.) <paramref name="at"/>: the creature's slot each host frame plays,
    /// where the host shows the creature's moves in its own time. Null when the creature has no sounds.</summary>
    public static Plan? Creature(Voice own, IReadOnlyList<int> map, IReadOnlyList<Spyro2Spyro1Convert.HostAnimation> host,
        IReadOnlyCollection<int> direct, bool fodder = false, IReadOnlyList<int[]>? at = null)
    {
        var sounds = own.Sounds;
        if (sounds.All(s => s is null)) return null;
        var inFrames = own.Animations.SelectMany(a => a.Frames).Where(s => s >= 0).ToHashSet();
        List<int[]> frames = [];
        Dictionary<int, int> slotOf = [];     // the creature's own slot -> the slot in the brought model
        List<(int Slot, Sound Sound)> plan = [];
        int free = 0;
        int? SlotFor(int ownSlot)
        {
            if (ownSlot < 0 || ownSlot >= sounds.Count || sounds[ownSlot] is not { } s) return null;
            if (slotOf.TryGetValue(ownSlot, out int have)) return have;
            while (direct.Contains(free)) free++;
            if (free >= SlotCount) return null;
            slotOf[ownSlot] = free; plan.Add((free, s));
            return free++;
        }
        // The animation the creature lies down in is the one that matters most: its slots are given first.
        int defeat = host.Count == 0 ? -1 : Enumerable.Range(0, host.Count).MinBy(a => host[a].Shape.EndHeight);
        var given = new int[host.Count][];
        foreach (int a in Enumerable.Range(0, host.Count).OrderBy(a => a == defeat ? 0 : 1))
        {
            if (at is not null) { given[a] = [.. at[a].Select(s => SlotFor(s) ?? -1)]; continue; }
            given[a] = [.. Enumerable.Repeat(-1, host[a].Frames)];
            if (map[a] < 0 || map[a] >= own.Animations.Count) continue;
            var from = own.Animations[map[a]].Frames;
            for (int f = 0; f < from.Count; f++)
            {
                if (SlotFor(from[f]) is not int slot) continue;
                // The first host frame that shows this one (frames are repeated or skipped to the host's count).
                int shown = Math.Min(host[a].Frames - 1, (f * host[a].Frames + from.Count - 1) / from.Count);
                while (shown < host[a].Frames - 1 && given[a][shown] >= 0) shown++;
                if (given[a][shown] < 0) given[a][shown] = slot;
            }
        }
        frames.AddRange(given);
        bool defeatHeard = !fodder && defeat >= 0 && given[defeat].Any(s => s >= 0);
        List<(int Slot, Sound Sound)> code = [];
        foreach (int slot in direct.Order())
        {
            if (slot < 0 || slot >= SlotCount) continue;
            if (slot < sounds.Count && sounds[slot] is { } same && !inFrames.Contains(slot)) code.Add((slot, same));
            else if (slot == direct.Min() && !defeatHeard && (fodder ? Longest(sounds) : Cry(own)) is { } cry) code.Add((slot, cry));
        }
        return new([.. code.Take(1), .. plan, .. code.Skip(1)], frames);
    }

    /// <summary>The creature's sound when beaten: the first of the animation that ends lowest, else its longest.</summary>
    private static Sound? Cry(Voice own)
    {
        bool Heard(int s) => s >= 0 && s < own.Sounds.Count && own.Sounds[s] is not null;
        var heard = own.Animations.Where(a => a.Frames.Any(Heard)).ToList();
        return heard.Count > 0 ? own.Sounds[heard.MinBy(a => a.EndHeight).Frames.First(Heard)] : Longest(own.Sounds);
    }

    private static Sound? Longest(IReadOnlyList<Sound?> sounds) => sounds.Where(s => s is not null).MaxBy(s => s!.Sample.Length);

    /// <summary>A sound of Spyro 2 or Year of the Dragon as it is; null when it loops.</summary>
    internal static Sound? FromSequel(byte[] descriptor, byte[] sample)
    {
        if (!Ends(sample)) return null;
        byte[] d = (byte[])descriptor.Clone();
        d.AsSpan(0, 4).Clear();
        return new(d, sample);
    }

    /// <summary>The number of a sound the host kind plays in its own level: the one in that slot, else its first; 0xFF: none.</summary>
    public static byte HostNumber(byte[] host, int slot)
    {
        var (at, count) = Spyro2ModelFaces.SoundSlots(host);
        var numbers = host.AsSpan(at, count);
        if (slot < count && numbers[slot] != 0xFF) return numbers[slot];
        int first = numbers.IndexOfAnyExcept((byte)0xFF);
        return first < 0 ? (byte)0xFF : numbers[first];
    }

    /// <summary>The slots a host kind's code plays by itself, as far as its model tells: those that hold a sound no frame of
    /// its animations names.</summary>
    public static HashSet<int> Unnamed(byte[] slots, IEnumerable<Spyro2Spyro1Convert.HostAnimation> host)
    {
        var named = host.SelectMany(a => a.Sounds).ToHashSet();
        return [.. Enumerable.Range(0, slots.Length).Where(i => slots[i] != 0xFF && !named.Contains(i))];
    }

    private static int U16(byte[] b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
    private static void W16(byte[] b, int at, int v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(at), (ushort)v);
}
