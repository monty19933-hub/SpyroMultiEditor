using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Where the models of the other games come from: the user's Spyro the Dragon (USA) disc (its source library) and
/// Spyro 2: Ripto's Rage! (USA) disc; either may be missing (then its kinds are refused, in words).</summary>
public sealed record YotdForeignSources(UniversalSourceLibrary? Spyro1, Spyro2Disc? Spyro2);

/// <summary>One kind of another game as written into a level: the class it was given there, the level's kind whose job it
/// does (0: scenery), its converted model's size and, per animation of that kind, the animation of its own shown (-1 its
/// first pose).</summary>
public sealed record YotdForeignPlaced(string Kind, string Name, int Class, int DonorClass, string DonorName, int ModelBytes, IReadOnlyList<int> Animations, int Objects);

/// <summary>What the objects of other games cost a level: kinds, objects, texture memory (halfwords) and palettes taken,
/// model bytes, the gems they add and anything that will not show.</summary>
public sealed record YotdForeignReport(IReadOnlyList<YotdForeignPlaced> Kinds, int Objects, int Texels, int Palettes, int ModelBytes, int Gems, IReadOnlyList<string> Warnings)
{
    // Same order as the translated records within the sign class.
    internal IReadOnlyList<string?> Messages { get; init; } = [];
}

/// <summary>Puts objects of Spyro the Dragon and Spyro 2 into Year of the Dragon (USA Rev 1) levels' main areas, measured on
/// the game:
/// <list type="bullet">
/// <item>Behaviour: the executable runs each object's code through the level overlay's class table (1,024 function
/// pointers named by the overlay's third word, 0x800743B8; 0x80030450 calls table[class] for every active object, none
/// when 0). A kind of another game gets a class no level uses (<see cref="YearOfTheDragonForeign.FreeClasses"/>) whose
/// table entry is its donor's function: a gem's (class 1), a basket's (200), or one of the level's own animals or creatures.
/// The donors chosen test no object's class against their own in their code (Year of the Dragon's vase does, so it is not
/// used). Scenery gets no function (drawn only). The table lies in the overlay's data, past the start the game checks
/// (0x80074A2C-0x8007B874), in the part stored XORed with the overlay's end address (its second word; 0x8002CF50 decodes
/// it after loading): only those table words change.</item>
/// <item>Look: the kind's model is converted to an animated Year of the Dragon model (the layout Spyro 2 uses, written with the
/// executable's own vertex steps, 0x8006634C), registered under its class in the main area (the entry's 64 registrations
/// at 0xA0/0x1A0) and laid after the area's models in sub-file 2, before the class-0 slot that ends them (the file's first
/// word names that place: it moves with it); its pictures and palettes (with the 8 faded rows under each) go where the
/// level's texture memory is empty and unread. Spyro 2's still models are drawn at twice their stored size (as Year of the
/// Dragon draws its own: its gem and basket models are Spyro 2's, and both games draw them the same size), so they are
/// converted at twice.</item>
/// <item>Record: a copy of a placed donor object (its settings and own data) with the kind's class
/// (<see cref="YotdRecordPatch"/>), added by <see cref="YearOfTheDragonLevelWriter"/>; scenery copies a gem or basket record
/// and makes it a plain decoration.</item>
/// </list>
/// Only main areas take them for now (a sub-area keeps its models inside its ground file). Refusals
/// (<see cref="InvalidDataException"/>) say in plain words what does not fit.</summary>
public static class YearOfTheDragonForeignWriter
{
    /// <summary>The largest sound bank a release level loads (Fireworks Factory's 520,192 bytes): what sound memory holds.</summary>
    public const int MaxSoundBank = 520192;
    public const uint OverlayBase = 0x800743B0;
    public const int XorStart = 0x1000, ClassTableEntries = 1024, GemClass = 1, BasketClass = 200;
    /// <summary>The units of an animated frame's furthest point (its second word's top byte) as Year of the Dragon reads it in its
    /// flame and charge tests (0x80018000 on): eighths, measured in Desert Ruins (a creature written with Spyro 2's sixteenths was
    /// never hit; with eighths it was flamed and turned into a butterfly).</summary>
    public const int YotdFrameRadiusUnit = 8;
    private const int Registrations = YearOfTheDragonAreaData.Registrations;

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static uint U32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b[at..]);
    private static void W32(Span<byte> b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b[at..], v);
    private static void WU32(Span<byte> b, int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(b[at..], v);

    /// <summary>The executable's 128 vertex steps (0x8006634C).</summary>
    public static uint[] Steps(byte[] exe) => YearOfTheDragonModelPictures.ShiftTable(exe);

    // -----------------------------------------------------------------------------------------------------------------
    // The overlay's class table.

    /// <summary>The overlay's class table as the game holds it once loaded (the stored words XORed back), and where it lies
    /// in the overlay.</summary>
    public static uint[] ClassTable(byte[] overlay, string name, out int at)
    {
        if (overlay.Length < XorStart + 4 * ClassTableEntries) throw new InvalidDataException($"{name}'s code is not laid out as the game's.");
        uint end = U32(overlay, 4), table = U32(overlay, 8);
        at = (int)(table - OverlayBase);
        if (table < OverlayBase + XorStart || at + 4 * ClassTableEntries > overlay.Length || end > OverlayBase + overlay.Length || table + 4 * ClassTableEntries > end)
            throw new InvalidDataException($"{name}'s code has no class table where the game keeps it.");
        var result = new uint[ClassTableEntries];
        for (int c = 0; c < ClassTableEntries; c++) result[c] = U32(overlay, at + 4 * c) ^ end;
        return result;
    }

    /// <summary>The overlay with some class table entries set (stored XORed, as the release stores the table).</summary>
    public static byte[] WithClassTable(byte[] overlay, string name, IReadOnlyDictionary<int, uint> entries)
    {
        _ = ClassTable(overlay, name, out int at);
        uint end = U32(overlay, 4);
        byte[] result = (byte[])overlay.Clone();
        foreach (var (cls, function) in entries)
        {
            if (cls is <= 0 or >= ClassTableEntries) throw new ArgumentOutOfRangeException(nameof(entries));
            WU32(result, at + 4 * cls, function ^ end);
        }
        return result;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Donors.

    /// <summary>A placed object of the level whose record (and, for its kind, code) a kind of another game takes.</summary>
    internal sealed record Donor(int Class, int Area, int Index, string Name, byte[]? Model);

    private sealed class LevelView
    {
        public required YearOfTheDragonLevel Level;
        public required byte[] Entry;
        public required (int Offset, int Size)[] Subs;
        public required IReadOnlyList<YearOfTheDragonArea> Areas;
        public required List<List<int>> Classes;          // per area, its objects' classes
        public required uint[] Table;
        public required YearOfTheDragonAreaData Main;
        public byte[]? MainModel(int cls) => Main.Models.FirstOrDefault(m => m.Class == cls && m.Slot > 0) is { } m ? Main.ModelBlock.AsSpan(m.Offset, m.Length).ToArray() : null;
    }

    private static LevelView View(YearOfTheDragonLevel level, byte[] entry, byte[] overlay)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        var areas = YearOfTheDragonAreas.Read(level, entry);
        return new LevelView
        {
            Level = level, Entry = entry, Subs = subs, Areas = areas,
            Classes = [.. areas.Select(a => YearOfTheDragonObjectChoices.Classes(entry, subs, a))],
            Table = ClassTable(overlay, level.Name, out _),
            Main = YearOfTheDragonAreaData.Parse(areas[0], entry),
        };
    }

    /// <summary>The level's object of the kind whose job a role takes (null: the level has none).</summary>
    private static Donor? FindDonor(LevelView v, YotdForeignRole role)
    {
        Donor? First(int cls)
        {
            for (int a = 0; a < v.Classes.Count; a++)
            {
                int i = v.Classes[a].IndexOf(cls);
                if (i >= 0) return new(cls, a, i, YearOfTheDragonClasses.Find(cls).Name, v.MainModel(cls));
            }
            return null;
        }
        switch (role)
        {
            case YotdForeignRole.Gem: return v.Table[GemClass] != 0 ? First(GemClass) : null;
            case YotdForeignRole.Holder: return v.Table[BasketClass] != 0 ? First(BasketClass) : null;
            case YotdForeignRole.Prop:
            case YotdForeignRole.Objective: return First(GemClass) ?? First(BasketClass);
            default:
            {
                // The main area's own animals (or creatures) with code and an animated model there; the most placed first (one
                // named later only where there is no other: the choice is made anew at every Create BIN, for older games too).
                string want = role == YotdForeignRole.Fodder ? "fodder" : "enemy";
                return Commonest(v.Classes[0].Where(c => YearOfTheDragonClasses.Find(c).Kind == want && v.Table[c] != 0 && v.MainModel(c) is { } m && I32(m, 0) > 0))
                    is { } best ? First(best) : null;
            }
        }
    }

    /// <summary>The class most of these objects have (null: none), one named later only where there is no other.</summary>
    internal static int? Commonest(IEnumerable<int> classes) => classes.GroupBy(c => c)
        .OrderBy(g => YearOfTheDragonClasses.NamedLater(g.Key)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault()?.Key;

    private static string RoleWords(YotdForeignRole role) => role switch
    {
        YotdForeignRole.Gem => "gems", YotdForeignRole.Holder => "baskets", YotdForeignRole.Fodder => "animals that turn into butterflies",
        YotdForeignRole.Enemy => "creatures that attack Spyro",
        YotdForeignRole.Objective => "gems or baskets (a dragon or an orb copies one of them and does its own job)",
        _ => "gems or baskets (scenery copies one of them as a plain decoration)",
    };

    // -----------------------------------------------------------------------------------------------------------------
    // Choices.

    /// <summary>Every kind for an area of a level: the level's kind whose job it does and why it can't come in (null: it can,
    /// alone; the level's other edits are counted when the edits are written).</summary>
    public static IReadOnlyList<YotdForeignChoice> ForArea(YearOfTheDragonLevel level, byte[] entry, byte[] overlay, int area, YotdForeignSources sources)
    {
        var v = View(level, entry, overlay);
        List<YotdForeignChoice> result = [];
        foreach (var kind in YearOfTheDragonForeign.Kinds.Concat(CrossoverBonus.Third))
        {
            if (CrossoverBonus.IsBonus(kind) && sources.Spyro1?.BonusDiscs.HasFlag(CrossoverBonus.Flag(kind.SourceClass)) != true) continue;
            var donor = FindDonor(v, kind.Role);
            string? refusal = area != 0
                ? $"{v.Areas[Math.Clamp(area, 0, v.Areas.Count - 1)].Name} is a sub-area: objects from other games come into a level's main area for now (a sub-area keeps its models inside its ground)."
                : donor is null ? $"{level.Name} has no {RoleWords(kind.Role)} of its own, and the {kind.Name} needs one to copy: its code does the {kind.Name}'s job."
                : SourceMissing(kind, sources);
            result.Add(new(kind, kind.Role == YotdForeignRole.Prop ? 0 : donor?.Class ?? 0, kind.Role == YotdForeignRole.Prop ? "" : donor?.Name ?? "", refusal));
        }
        return result;
    }

    /// <summary>The dragon and the orb (<see cref="YearOfTheDragonObjectives"/>) for an area of a level, each with why it can't
    /// come in (null: it can).</summary>
    public static IReadOnlyList<YotdForeignChoice> ObjectivesForArea(YearOfTheDragonLevel level, byte[] entry, byte[] overlay, int area, YotdForeignSources sources)
    {
        var v = View(level, entry, overlay);
        var donor = FindDonor(v, YotdForeignRole.Objective);
        return [.. YearOfTheDragonObjectives.Kinds.Select(kind => new YotdForeignChoice(kind, 0, "", area != 0
            ? $"{v.Areas[Math.Clamp(area, 0, v.Areas.Count - 1)].Name} is a sub-area: dragons and orbs come into a level's main area for now (a sub-area keeps its models inside its ground)."
            : donor is null ? $"{level.Name} has no {RoleWords(kind.Role)} of its own, and the {kind.Name} needs one to copy."
            : SourceMissing(kind, sources)))];
    }

    /// <summary>The power-up and the power shrine (<see cref="Powers.YotdPowers"/>) for an area of a level, each with why it can't
    /// come in (null: it can).</summary>
    public static IReadOnlyList<YotdForeignChoice> PowersForArea(YearOfTheDragonLevel level, byte[] entry, byte[] overlay, int area, YotdForeignSources sources)
    {
        var v = View(level, entry, overlay);
        var donor = FindDonor(v, YotdForeignRole.Objective);
        return [.. Powers.YotdPowers.Kinds.Select(kind => new YotdForeignChoice(kind, 0, "", area != 0
            ? $"{v.Areas[Math.Clamp(area, 0, v.Areas.Count - 1)].Name} is a sub-area: power-ups and shrines come into a level's main area for now."
            : donor is null ? $"{level.Name} has no {RoleWords(kind.Role)} of its own, and the {kind.Name} needs one to copy."
            : SourceMissing(kind, sources)))];
    }

    private static string? SourceMissing(YotdForeignKind kind, YotdForeignSources sources) => kind.Game switch
    {
        YotdForeignGame.SpyroTheDragon when sources.Spyro1 is null => "Spyro the Dragon's objects come from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first.",
        YotdForeignGame.SpyroTheDragon when CrossoverBonus.IsBonus(kind) && !sources.Spyro1!.BonusDiscs.HasFlag(CrossoverBonus.Flag(kind.SourceClass)) => CrossoverBonus.Missing(kind.SourceClass),
        YotdForeignGame.Spyro2 when sources.Spyro2 is null => "Spyro 2's objects come from your Spyro 2: Ripto's Rage! (USA) disc: open it on the Spyro 2 tab first.",
        _ => null,
    };

    // -----------------------------------------------------------------------------------------------------------------
    // Writing.

    /// <summary>The level with its objects of other games prepared: the entry with their models and pictures, the overlay with
    /// their classes' table entries, and the edits with a donor copy for each (to be written by
    /// <see cref="YearOfTheDragonLevelWriter.Apply"/>). Unchanged (and a null report) when there are none.</summary>
    public static (byte[] Entry, byte[] Overlay, List<YotdAreaEdits> Edits, YotdForeignReport? Report) Prepare(YearOfTheDragonLevel level, byte[] entry, byte[] overlay,
        byte[] exe, IReadOnlyList<YotdAreaEdits> edits, YotdForeignSources? sources, int rescueDetail = 0, int? dialoguePoseCount = null,
        bool shareRescueFaces = false, bool ownSounds = true, bool springGems = true)
    {
        string name = level.Name;
        var list = edits.Where(e => !e.IsEmpty).ToList();
        if (!list.Any(e => e.Foreign.Count > 0)) return (entry, overlay, list, null);
        if (list.FirstOrDefault(e => e.Foreign.Count > 0 && e.Area != 0) is { } sub)
            throw new InvalidDataException($"{new YearOfTheDragonArea(level, sub.Area).Name} is a sub-area: objects from other games come into a level's main area for now. Take them out of the sub-area.");
        sources ??= new(null, null);
        var main = list.First(e => e.Area == 0);
        if (main.Foreign.GroupBy(o => o.Id).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidDataException($"{name} lists object {twice.Key} from another game twice.");
        var v = View(level, entry, overlay);
        var steps = Steps(exe);

        // Kinds: one class each (Spyro the Dragon's gems share one: their model holds the five colours).
        var used = new HashSet<int>(Enumerable.Range(0, ClassTableEntries).Where(c => v.Table[c] != 0));
        foreach (var cs in v.Classes) used.UnionWith(cs);
        foreach (var a in v.Areas)
            used.UnionWith(YearOfTheDragonLevelWriter.RegisteredClasses(entry, v.Subs, a));
        List<int> free = [.. YearOfTheDragonForeign.FreeClasses.Where(c => !used.Contains(c)).OrderBy(c => YearOfTheDragonForeign.ShutClasses.Contains(c))];
        List<(string Group, YotdForeignKind Kind, int Class, Donor? Donor, List<YotdForeignObject> Objects)> kinds = [];
        // (Each spring chest's gem is an object of its own, in the chest's colour of gem; without springGems a hit opens the chest.)
        int nextId = main.Foreign.Count == 0 ? 0 : main.Foreign.Max(o => o.Id);
        List<YotdForeignObject> all = [.. main.Foreign, .. main.Foreign.Where(o => springGems && YearOfTheDragonForeign.IsSpringChest(o))
            .Select(o => new YotdForeignObject { Id = ++nextId, Kind = YearOfTheDragonForeign.SpringGem.Key, Position = o.Position, GemValue = YearOfTheDragonForeign.Gems(o) })];
        foreach (var o in all)
        {
            var kind = YearOfTheDragonForeign.Find(o.Kind) ?? throw new InvalidDataException($"{name} holds an object of another game the editor does not know ({o.Kind}).");
            string group = kind.Role == YotdForeignRole.Gem && kind.Game == YotdForeignGame.SpyroTheDragon && !CrossoverBonus.IsBonus(kind) ? "spyro1:gems" : kind.Key;
            int k = kinds.FindIndex(x => x.Group == group);
            if (k < 0)
            {
                if (SourceMissing(kind, sources) is { } missing) throw new InvalidDataException($"{name} holds the {kind.Name} from {kind.GameName}. {missing}");
                var donor = FindDonor(v, kind.Role) ?? throw new InvalidDataException($"The {kind.Name} from {kind.GameName} can't come into {name}: the level has no {RoleWords(kind.Role)} of its own to copy.");
                if (free.Count == 0) throw new InvalidDataException($"{name} has room for no more kinds of objects from other games: bring fewer kinds.");
                int number = YearOfTheDragonForeign.Shut(kind) && free.FindIndex(YearOfTheDragonForeign.ShutClasses.Contains) is >= 0 and int shut ? shut : 0;
                kinds.Add((group, kind, free[number], donor, []));
                free.RemoveAt(number);
                k = kinds.Count - 1;
            }
            kinds[k].Objects.Add(o);
        }

        // Texture memory: the level's (every area draws from it), with what the game already uses marked.
        byte[] sub0 = entry.AsSpan(v.Subs[0].Offset, v.Subs[0].Size).ToArray();
        byte[] vram = sub0.AsSpan(0, YearOfTheDragonAreaData.VramBytes).ToArray();
        List<byte[]> levelModels = [];
        List<(int X, int Y, int W, int H)> pictures = [];
        foreach (var a in v.Areas)
        {
            var data = a.Main ? v.Main : YearOfTheDragonAreaData.Parse(a, entry);
            foreach (var m in data.Models.Where(m => m.Slot > 0 && m.Class != 0 && m.Length > 4))
                levelModels.Add(data.ModelBlock.AsSpan(m.Offset, m.Length).ToArray());
            if (AreaPicture(entry, v.Subs, a) is { } pic) pictures.Add(pic);
            pictures.AddRange(SpritePictures(entry, v.Subs, a));
        }
        List<(int Class, byte[] Model)> added = [];
        // What the level's terrain, models (its own and those added so far) and area pictures read.
        Spyro2TextureSpace Space()
        {
            var space = new Spyro2TextureSpace(vram) { ScreenPicturesLast = true };
            ReserveRuntimePictures(space);
            foreach (var t in v.Main.Textures) space.MarkTerrain(t);
            foreach (var model in levelModels.Concat(added.Select(x => x.Model)))
            {
                try { space.MarkModel(model); Spyro2PaletteStacks.MarkModel(space, model); }
                catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { }
            }
            foreach (var (x, y, w, h) in pictures) space.Mark(x, y, x + w - 1, y + h - 1);
            space.KeepUnknown();
            return space;
        }
        var space = Space();
        var fade = Spyro2PaletteStacks.Read(vram, levelModels);
        List<string> warnings = [];

        // Append the original collectible sounds to the free tail of the level's SPU bank and descriptor table.
        byte[]? newSub1 = null;
        int nextDescriptor = -1, bankAt = 0, length = 0, tableAt = 0;
        Spyro2SoundTable? levelSounds = null;
        int AddSound((byte[] Descriptor, byte[] Sample)? asset, string effect, bool landingCue = false, bool optional = false, int sampleAt = -1)
        {
            if (asset is { } sound)
            {
                if (newSub1 is null)
                {
                    newSub1 = entry.AsSpan(v.Subs[1].Offset, v.Subs[1].Size).ToArray();
                    var sounds = levelSounds = Spyro2SoundTable.Read(newSub1, sub0, name, YearOfTheDragonAreaData.VramBytes);
                    nextDescriptor = sounds.Count;
                    bankAt = sounds.BankUsed;
                    tableAt = sounds.TableAt;
                    length = I32(newSub1, tableAt);
                }
                // The sequels often share this sample. Bind the existing descriptor when its controls also match.
                if (landingCue)
                {
                    var current = Spyro2SoundTable.Read(newSub1, sub0, name, YearOfTheDragonAreaData.VramBytes);
                    for (int i = 0; i < current.Count; i++)
                        if (current.Descriptor(i).AsSpan(4).SequenceEqual(sound.Descriptor.AsSpan(4)) &&
                            current.Sample(i).AsSpan().SequenceEqual(sound.Sample))
                            return i;
                }
                // (sampleAt: a sample the level's bank holds already, of which only the settings are new.)
                int used = sampleAt >= 0 ? bankAt : bankAt + sound.Sample.Length;
                if (nextDescriptor < 0xFF && used <= MaxSoundBank)
                {
                    // Generated terrain ends exactly at the sound table. Relayout moves the following sub-files.
                    int needed = tableAt + length + sound.Descriptor.Length;
                    if (needed > newSub1.Length) Array.Resize(ref newSub1, needed);
                    sound.Descriptor.CopyTo(newSub1, tableAt + length);
                    W32(newSub1, tableAt + length, sampleAt >= 0 ? sampleAt : bankAt);
                    W32(newSub1, tableAt, length += 20);
                    W32(newSub1, tableAt + 0x104, nextDescriptor + 1);
                    if (sampleAt >= 0) return nextDescriptor++;
                    int storage = YearOfTheDragonAreaData.VramBytes + (used + 2047) / 2048 * 2048;
                    if (storage > sub0.Length) Array.Resize(ref sub0, storage);
                    sound.Sample.CopyTo(sub0, YearOfTheDragonAreaData.VramBytes + bankAt);
                    bankAt = (used + 15) & ~15;
                    return nextDescriptor++;
                }
            }
            if (!optional)
                warnings.Add(landingCue ? $"The orb landing cue could not fit in {name}." :
                    $"The original {effect} sound is unavailable in {name}. The pickup uses the local sound.");
            return 0xFF;
        }

        var orbDisc = kinds.Any(k => k.Kind == YearOfTheDragonObjectives.Orb) ? sources.Spyro2 : null;
        int orbSound = orbDisc != null ? AddSound(Objectives.Spyro2OrbLook.Sound(orbDisc), "orb") : 0xFF;
        int dragonSound = kinds.Any(k => k.Kind == YearOfTheDragonObjectives.Dragon) && sources.Spyro1 is { } artDisc
            ? AddSound(Objectives.DragonRescueAppearance.BreakSound(artDisc), "crystal break") : 0xFF;
        int orbLandingSound = orbDisc != null
            ? AddSound(Objectives.Spyro2OrbLook.LandingSound(orbDisc), "orb landing", landingCue: true) : 0xFF;
        int dragonDeparture = kinds.Any(k => k.Kind == YearOfTheDragonObjectives.Dragon)
            ? AddSound(Objectives.DragonRescueDialogue.ForSource(sources.Spyro1)?.DepartureSound, "dragon farewell", optional: true) : 0xFF;

        // What a container or creature plays in place of the level's own kind's sounds; null: it has none.
        List<(string Name, byte[] Model, BroughtSounds.Plan Plan, byte[] Host)> voices = [];
        BroughtSounds.Plan? OwnSounds(YotdForeignKind kind, Spyro1Model shape, byte[]? host, List<int> map)
        {
            if (!ownSounds || host is null || CrossoverBonus.IsBonus(kind) || kind.Role is not (YotdForeignRole.Holder or YotdForeignRole.Fodder or YotdForeignRole.Enemy)) return null;
            try
            {
                var voice = SourceVoice(kind, sources, shape);
                if (kind.Role == YotdForeignRole.Holder)
                    return BroughtSounds.Container(voice, kind.Game == YotdForeignGame.SpyroTheDragon ? Spyro2Spyro1Import.WoodenBreak(sources.Spyro1!) : null, map.Count,
                        kind is { Game: YotdForeignGame.SpyroTheDragon, SourceClass: ChestGuard.SpringChest });
                if (I32(host, 0) <= 0) return null;
                var anims = Spyro2Spyro1Convert.Host(host, steps);
                return BroughtSounds.Creature(voice, map, anims, BroughtSounds.Unnamed(host.AsSpan(4, 16).ToArray(), anims), kind.Role == YotdForeignRole.Fodder);
            }
            catch (InvalidDataException) { return null; }
        }

        // Models.
        int texels = 0, palettes = 0;
        List<YotdForeignPlaced> placed = [];
        foreach (var (group, kind, cls, donor, objects) in kinds)
        {
            string what = $"The {kind.Name} from {kind.GameName}";
            var (s1, sourceVram) = SourceModel(kind, sources, what);
            bool compactRescue = kind == YearOfTheDragonObjectives.Dragon && rescueDetail == YearOfTheDragonExport.CompactRescueDetail;
            // Leave room for the voiced scene in the smallest levels.
            if (compactRescue)
                s1 = Objectives.DragonRescueMesh.Reduce(s1, 154) ?? s1;
            var role = kind.Role switch
            {
                YotdForeignRole.Gem => Spyro2Spyro1Role.Gem, YotdForeignRole.Holder => Spyro2Spyro1Role.Basket,
                YotdForeignRole.Fodder => Spyro2Spyro1Role.Fodder, YotdForeignRole.Enemy => Spyro2Spyro1Role.Enemy,
                YotdForeignRole.Objective => Spyro2Spyro1Role.Objective, _ => kind == YearOfTheDragonForeign.SpringGem ? Spyro2Spyro1Role.Gem : Spyro2Spyro1Role.Prop,
            };
            bool own = kind.Role is YotdForeignRole.Prop or YotdForeignRole.Objective;
            byte[]? host = own ? null : donor?.Model;
            if (kind.Role == YotdForeignRole.Gem && !CrossoverBonus.IsBonus(kind) && Spyro2Spyro1Convert.StillGem(s1, host) is { } gem)
            {
                // Drawn, picked up and heard as the level's own gems.
                added.Add((cls, gem));
                placed.Add(new(kind.Key, kind.Name, cls, donor!.Class, donor.Name, gem.Length, [.. Spyro2Spyro1Convert.GemColours.Select(_ => -1)], objects.Count));
                continue;
            }
            var springColours = YearOfTheDragonForeign.IsSpringChest(kind) ? ChestGuard.SpringColours(objects.Select(YearOfTheDragonForeign.Gems)) : null;
            Spyro2ModelSpec spec;
            List<int> map;
            Spyro2ModelSpec Convert(Spyro1Model m, out List<int> animations, int shrink = 1)
            {
                try
                {
                    var r = Spyro2Spyro1Convert.Spec(m, sourceVram, space, vram, fade, new Spyro2Spyro1Kind(kind.SourceClass, kind.Name, role), host, steps, what, name,
                        out animations, out int t, out int p, shrink, springColours: springColours);
                    texels += t; palettes += p;
                    return r;
                }
                catch (InvalidDataException e) when (!e.Message.StartsWith(what, StringComparison.Ordinal)) { throw new InvalidDataException($"{what} can't come into {name}: {e.Message}", e); }
            }
            byte[] before = (byte[])vram.Clone();
            for (int shrink = 1; ; shrink *= 2)
            {
                try
                {
                    spec = Convert(s1, out map, shrink);
                    if (shrink > 1) warnings.Add($"{what} uses smaller textures in {name} to fit the level's texture memory.");
                    break;
                }
                catch (InvalidDataException e) when (e.Message.Contains("texture memory has no room", StringComparison.Ordinal))
                {
                    before.CopyTo(vram, 0);
                    space = Space();
                    // Smaller copies of its pictures first (as on Spyro 2's tab), then its pictures' colours.
                    if (shrink < 4) continue;
                    spec = Convert(Lit(Plain(s1, sourceVram)), out map);
                    warnings.Add($"{what} is drawn in plain colours in {name}: the level's texture memory has no room left for its pictures.");
                    break;
                }
            }
            // A still donor (the basket) keeps its four sound slots for the same sounds (breaking).
            if (host is not null && I32(host, 0) < 0) host.AsSpan(4, 4).CopyTo(spec.SoundSlots);
            var voice = OwnSounds(kind, s1, host, map);
            if (voice is not null)
            {
                // Its own game's sounds (their slots are filled below, once every kind's are known).
                spec.SoundSlots.AsSpan().Fill(0xFF);
                if (voice.Frames.Count == spec.Animations.Count)
                    spec = spec with { Animations = [.. spec.Animations.Select((a, i) => a with { Sounds = voice.Frames[i].Length == a.Frames.Count ? voice.Frames[i] : [.. a.Frames.Select(_ => -1)] })] };
            }
            if (kind == YearOfTheDragonObjectives.Orb)
            {
                if (orbSound != 0xFF) spec.SoundSlots[0] = (byte)orbSound;
                spec.SoundSlots[Objectives.Spyro2OrbLook.LandingSoundSlot] = (byte)orbLandingSound;
            }
            if (kind == YearOfTheDragonObjectives.Dragon)
            {
                spec.SoundSlots[0] = (byte)dragonSound;
                spec.SoundSlots[Objectives.DragonRescueDialogue.DepartureSoundSlot] = (byte)dragonDeparture;
                // Preserve the crystal's native near and far drawing modes when compacting its faces.
                if (compactRescue && dialoguePoseCount.HasValue) spec = spec with { PackQuads = true };
            }
            byte[] model = Spyro2ModelWriter.Write(spec, steps, YotdFrameRadiusUnit);
            if (kind == YearOfTheDragonObjectives.Dragon && sources.Spyro1 is { } rescueDisc)
            {
                model = Objectives.DragonRescueAppearance.Add(model, Objectives.DragonRescueAppearance.Model(rescueDisc), space,
                    vram, fade, steps, new Spyro2Spyro1Kind(kind.SourceClass, kind.Name, role), name, YotdFrameRadiusUnit, rescueDetail,
                    shareNearFaces: compactRescue || shareRescueFaces, dialoguePoseCount: dialoguePoseCount, portraitTriangles: compactRescue ? 110 : null);
                if (rescueDetail > 0) warnings.Add($"The rescue in {name} uses reduced animation detail to fit the level.");
            }
            if (voice is not null) voices.Add((kind.Name, model, voice, host!));
            added.Add((cls, model));
            placed.Add(new(kind.Key, kind.Name, cls, own ? 0 : donor!.Class, own ? "" : donor!.Name, model.Length, map, objects.Count));
        }

        // The brought kinds' own sounds: every kind's break or defeat sound first, then the rest, while there is sound memory.
        Dictionary<string, int> ownPlaced = [], ownSamples = [];
        int PlaceOwn(BroughtSounds.Sound s)
        {
            if (ownPlaced.TryGetValue(s.Key, out int have)) return have;
            // The games share samples: one the level has already is used where it lies.
            levelSounds ??= Spyro2SoundTable.Read(entry.AsSpan(v.Subs[1].Offset, v.Subs[1].Size).ToArray(), sub0, name, YearOfTheDragonAreaData.VramBytes);
            if (!ownSamples.TryGetValue(s.SampleKey, out int at))
            {
                int same = Enumerable.Range(0, levelSounds.Count).FirstOrDefault(i => levelSounds.Sample(i).AsSpan().SequenceEqual(s.Sample), -1);
                at = same < 0 ? -1 : I32(levelSounds.Descriptor(same), 0);
            }
            int number = AddSound((s.Descriptor, s.Sample), "", optional: true, sampleAt: at);
            if (number == 0xFF) return number;
            ownPlaced[s.Key] = number;
            ownSamples[s.SampleKey] = I32(newSub1!, tableAt + 0x108 + 20 * number);
            return number;
        }
        for (int turn = 0; voices.Any(x => turn < x.Plan.Slots.Count); turn++)
            foreach (var (kind, model, plan, host) in voices.Where(x => turn < x.Plan.Slots.Count))
            {
                var (slot, sound) = plan.Slots[turn];
                model[4 + slot] = (byte)PlaceOwn(sound);
                if (model[4 + slot] != 0xFF) continue;
                // Without room for its own it sounds like the level's kind whose behaviour it has.
                if (turn == 0) model[4 + slot] = BroughtSounds.HostNumber(host, slot);
                warnings.Add(turn > 0 ? $"The {kind} makes only some of its own sounds in {name}: the level has no sound memory left for the rest."
                    : model[4 + slot] != 0xFF ? $"The {kind} sounds like {name}'s own kinds: the level has no sound memory left for its own sound."
                    : $"The {kind} makes no sound in {name}: the level has no sound memory left for its own.");
            }
        if (!ownSounds && kinds.Any(k => k.Kind.Role is YotdForeignRole.Holder or YotdForeignRole.Fodder or YotdForeignRole.Enemy))
            warnings.Add($"The containers and creatures from other games sound like {name}'s own kinds: the level has no memory left for the settings of their own sounds.");

        // Sub-file 2: the models after the area's last, before the class-0 slot that ends them.
        var regs = YearOfTheDragonAreaData.Registered(entry, YearOfTheDragonAreaData.RegistrationOffsets, YearOfTheDragonAreaData.RegistrationClasses);
        int endSlot = regs.FindIndex(r => r.Slot > 0 && r.Class == 0);
        var (o2, s2) = v.Subs[2];
        if (endSlot < 0 || regs.Take(endSlot + 1).Any(r => r.Offset < o2 || r.Offset >= o2 + s2) || I32(entry, o2) != regs[endSlot].Offset - o2)
            throw new InvalidDataException($"{name}'s model list is not laid out as the editor expects, so objects from other games can't be added to it.");
        YearOfTheDragonAreaData.CheckModelRoom(name, endSlot - 1, added.Count);
        int endAt = regs[endSlot].Offset - o2;
        byte[] sub2 = entry.AsSpan(o2, s2).ToArray();
        var newSub2 = new List<byte>(sub2.Length + added.Sum(a => a.Model.Length + 4));
        newSub2.AddRange(sub2.AsSpan(0, endAt).ToArray());
        List<int> at = [];
        foreach (var (_, model) in added)
        {
            while (newSub2.Count % 4 != 0) newSub2.Add(0);
            at.Add(newSub2.Count);
            newSub2.AddRange(model);
        }
        while (newSub2.Count % 4 != 0) newSub2.Add(0);
        int inserted = newSub2.Count - endAt;
        newSub2.AddRange(sub2.AsSpan(endAt).ToArray());
        byte[] sub2Bytes = [.. newSub2];
        W32(sub2Bytes, 0, endAt + inserted);
        int modelBytes = inserted;

        byte[] newSub0 = (byte[])sub0.Clone();
        vram.CopyTo(newSub0, 0);
        var replaced = new Dictionary<int, byte[]> { [0] = newSub0, [2] = sub2Bytes };
        if (newSub1 is not null) replaced[1] = newSub1;
        byte[] rebuilt = YearOfTheDragonLevelWriter.Relayout(entry, v.Subs, replaced, name);
        int n2 = YearOfTheDragonAreaData.Subfiles(rebuilt, name)[2].Offset;
        List<(int Class, int Offset)> slots = [.. regs.Take(endSlot).Select(r => (r.Class, n2 + (r.Offset - o2)))];
        for (int k = 0; k < added.Count; k++) slots.Add((added[k].Class, n2 + at[k]));
        slots.Add((0, n2 + endAt + inserted));
        for (int i = 0; i < Registrations; i++)
        {
            W32(rebuilt, YearOfTheDragonAreaData.RegistrationOffsets + 4 * i, i < slots.Count ? slots[i].Offset : 0);
            BinaryPrimitives.WriteUInt16LittleEndian(rebuilt.AsSpan(YearOfTheDragonAreaData.RegistrationClasses + 2 * i), (ushort)(i < slots.Count ? slots[i].Class : 0));
        }

        // Code: each kind's class runs its donor's function (scenery none).
        var table = new Dictionary<int, uint>();
        foreach (var (_, kind, cls, donor, _) in kinds)
            if (kind.Role is not (YotdForeignRole.Prop or YotdForeignRole.Objective)) table[cls] = v.Table[donor!.Class];
        byte[] newOverlay = table.Count == 0 ? overlay : WithClassTable(overlay, name, table);

        // Records: a copy of the donor for each object, given the kind's class.
        var translated = list.Select(e => e.Area == 0 ? e.Clone() : e).ToList();
        var mainCopy = translated.First(e => e.Area == 0);
        int gems = 0;
        foreach (var (_, groupKind, cls, donor, objects) in kinds)
            foreach (var o in objects)
            {
                var kind = YearOfTheDragonForeign.Find(o.Kind)!;
                int? value = kind.Role switch
                {
                    YotdForeignRole.Gem => o.GemValue ?? kind.GemValue,
                    YotdForeignRole.Holder => o.GemValue ?? YearOfTheDragonForeign.DefaultHolderGems,
                    _ => null,
                };
                gems += value ?? 0;
                // A swap copies the very object it replaces (same class as the donor), else the donor.
                bool own = o.Donor is int di && di >= 0 && di < v.Classes[0].Count && v.Classes[0][di] == donor!.Class;
                var copy = own ? mainCopy.Add(o.Donor!.Value, o.Position, o.Heading, value)
                    : mainCopy.Add(donor!.Index, o.Position, o.Heading, value, donor.Area == 0 ? null : level.Index, donor.Area == 0 ? null : donor.Area);
                copy.Patch = new YotdRecordPatch(cls, kind.Role is YotdForeignRole.Prop or YotdForeignRole.Objective) { Name = $"The {kind.Name} from {kind.GameName}", SpringValue = kind == YearOfTheDragonForeign.SpringGem ? o.GemValue : null,
                    Pose = YearOfTheDragonForeign.IsSpringChest(kind) ? ChestGuard.SpringPose(ChestGuard.SpringColours(objects.Select(YearOfTheDragonForeign.Gems)), YearOfTheDragonForeign.Gems(o)) : 0 };
            }
        var report = new YotdForeignReport(placed, main.Foreign.Count, texels, palettes, modelBytes, gems, warnings)
        {
            Messages = [.. kinds.SelectMany(k => k.Objects).Where(o => o.Kind == YearOfTheDragonForeign.Spyro1Prefix +
                CrossoverBonus.Key(CrossoverBonus.Sign)).Select(o => o.SignText)]
        };
        return (rebuilt, newOverlay, translated, report);
    }

    /// <summary>The brought chests of a level that open their own way (<see cref="ChestGuard"/>): each kind's class, how it
    /// opens and how many there are.</summary>
    internal static IReadOnlyList<(int Class, ChestOpening Opening, int Count)> OwnOpenings(YotdForeignReport? report) => report is null ? [] :
        [.. report.Kinds.Select(k => (Placed: k, Kind: YearOfTheDragonForeign.Find(k.Kind)))
            .Where(k => k.Kind is { Game: YotdForeignGame.SpyroTheDragon, Role: YotdForeignRole.Holder or YotdForeignRole.Prop } && ChestGuard.Of(k.Kind.SourceClass) != ChestOpening.Any)
            .Select(k => (k.Placed.Class, ChestGuard.Of(k.Kind!.SourceClass), k.Placed.Objects))];

    /// <summary>The level's code with those classes' entries sent through <see cref="ChestGuard"/>'s program (in whole sectors
    /// after the overlay's end word, stored plain), which goes on to the basket's own code.</summary>
    internal static byte[] GuardOpenings(byte[] overlay, string name, IReadOnlyList<(int Class, ChestOpening Opening, int Count)> chests, int springGem = 0)
    {
        var table = ClassTable(overlay, name, out _);
        if (chests.All(c => c.Opening == ChestOpening.Key)) return overlay;   // (a key alone opens nothing: it stands as scenery)
        if (chests.FirstOrDefault(c => c.Opening != ChestOpening.Key && table[c.Class] == 0) is { Class: > 0 }) throw new InvalidDataException($"{name}'s brought chest has no code to open it.");
        var program = ChestGuard.Build(OverlayBase + (uint)overlay.Length, ChestGuard.YearOfTheDragon, [.. chests.Select(c => (c.Class, c.Opening, table[c.Class]))], chests.Sum(c => c.Count),
            keys: Math.Max(0, chests.Where(c => c.Opening == ChestOpening.Locked).Sum(c => c.Count) - chests.Where(c => c.Opening == ChestOpening.Key).Sum(c => c.Count)), springGem: springGem);
        return WithClassTable(program.AddTo(overlay), name, program.Entries);
    }

    /// <summary>Keep new pictures clear of uploads that persist after a scene. Coordinates are in the
    /// level's half of texture memory, in 16-bit words. Hatching Miles in Sunny Villa overwrote GPU
    /// x=896..959, y=256..351 even after play resumed. Reusing the blank space there erased the
    /// rescued dragon's face and body if the player found an egg first.</summary>
    internal static readonly (int X, int Y, int W, int H)[] RuntimePictures = [(384, 256, 64, 96)];

    internal static void ReserveRuntimePictures(Spyro2TextureSpace space)
    {
        foreach (var (x, y, w, h) in RuntimePictures) space.Mark(x, y, x + w - 1, y + h - 1);
    }

    /// <summary>The three pictures an area's object file names in its header and the game's own code draws (its sparkles, the
    /// round shadow under every object, small sparks), with their palettes, in the level's half of texture memory
    /// (<see cref="Spyro2TextureSpace.HeaderPictures"/>); and the sparks, glows and splashes the level's ground file lists
    /// (<see cref="Spyro2TextureSpace.ParticlePictures"/>).</summary>
    internal static List<(int X, int Y, int W, int H)> SpritePictures(byte[] entry, (int Offset, int Size)[] subs, YearOfTheDragonArea area)
    {
        var (offset, size) = subs[area.LogicSubfile];
        var found = Spyro2TextureSpace.HeaderPictures(entry.AsSpan(offset, size), SpriteRecords);
        if (area.Main) found.AddRange(Spyro2TextureSpace.ParticlePictures(entry.AsSpan(subs[1].Offset, subs[1].Size)));
        return found;
    }

    /// <summary>Where an object file's header names those pictures (the level start copies the words at 0x8002BC10).</summary>
    private const int SpriteRecords = 0x18;

    /// <summary>The picture an area's model file ends with (the game copies it into texture memory when the area loads), in
    /// the level's half of texture memory (null: none).</summary>
    internal static (int X, int Y, int W, int H)? AreaPicture(byte[] entry, (int Offset, int Size)[] subs, YearOfTheDragonArea area)
    {
        var (offset, size) = subs[area.Main ? 2 : area.TerrainSubfile];
        if (size < 8) return null;
        var file = entry.AsSpan(offset, size);
        int word = 0;
        if (!area.Main)
        {
            word = I32(file, 0) + YearOfTheDragonAreaData.SubAreaRegistrationBytes;
            for (int k = 0; k < 4; k++)
            {
                if (word < 0 || word + 4 > size) return null;
                int length = I32(file, word);
                if (length <= 0 || length % 4 != 0 || (long)word + length > size) return null;
                word += length;
            }
            if (word + 4 > size) return null;
        }
        int record = word + I32(file, word);
        if (I32(file, word) <= 0 || record + 0x14 > size) return null;
        int x = I32(file, record), y = I32(file, record + 4), w = I32(file, record + 8), h = I32(file, record + 12);
        if (w <= 0 || h <= 0) return null;
        int lx = Math.Max(0, x - 512), rx = Math.Min(511, x - 512 + w - 1), ty = Math.Max(0, y), by = Math.Min(511, y + h - 1);
        return rx < lx || by < ty ? null : (lx, ty, rx - lx + 1, by - ty + 1);
    }

    /// <summary>A model with every textured face drawn in its picture's average colour (times the corner colours) instead of
    /// the picture: for a level whose texture memory has no room left.</summary>
    internal static Spyro1Model Plain(Spyro1Model m, byte[] vram)
    {
        Spyro1Face Flat(Spyro1Face f)
        {
            if (!f.Textured) return f;
            var a = TextureAverage(f, vram);
            var corners = f.Corners.Select(c => c with
            {
                R = (byte)Math.Min(255, a.R * c.R / 128), G = (byte)Math.Min(255, a.G * c.G / 128), B = (byte)Math.Min(255, a.B * c.B / 128), U = 0, V = 0,
            }).ToArray();
            return new(corners, f.TwoSided, false, 0, 0) { Flattened = true };
        }
        return m with { Animations = [.. m.Animations.Select(a => a with { Faces = [.. a.Faces.Select(Flat)] })] };
    }

    /// <summary>A model drawn in its pictures' colours (<see cref="Plain"/>) with light from above and a little from one side on
    /// the faces that lost their picture: a picture also shows an object's form, and without it a Spyro the Dragon metal chest
    /// was one flat grey patch. Faces with colours of their own (gems, eyes) keep them.</summary>
    internal static Spyro1Model Lit(Spyro1Model m)
    {
        Spyro1Animation Light(Spyro1Animation a)
        {
            if (a.Frames.Count == 0 || a.Frames[0].Length == 0) return a;
            var points = a.Frames[0];
            double mx = points.Average(p => p.X), my = points.Average(p => p.Y), mz = points.Average(p => p.Z);
            Spyro1Face Shaded(Spyro1Face f)
            {
                if (!f.Flattened || f.Corners.Length < 3 || f.Corners.Any(c => c.Vertex < 0 || c.Vertex >= points.Length)) return f;
                var (p, q, r) = (points[f.Corners[0].Vertex], points[f.Corners[1].Vertex], points[f.Corners[2].Vertex]);
                double ax = q.X - p.X, ay = q.Y - p.Y, az = q.Z - p.Z, bx = r.X - p.X, by = r.Y - p.Y, bz = r.Z - p.Z;
                double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, size = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (size < 1e-6) return f;
                if (nx * (p.X - mx) + ny * (p.Y - my) + nz * (p.Z - mz) < 0) size = -size;
                // (A model's z points down. In few steps: a model has at most 128 colours.)
                double light = Math.Round((0.84 - 0.26 * nz / size + 0.12 * nx / size + 0.06 * ny / size) * 12) / 12;
                byte By(byte v) => (byte)Math.Clamp((int)Math.Round(v * light), 0, 255);
                return f with { Corners = [.. f.Corners.Select(c => c with { R = By(c.R), G = By(c.G), B = By(c.B) })] };
            }
            return a with { Faces = [.. a.Faces.Select(Shaded)] };
        }
        return m with { Animations = [.. m.Animations.Select(Light)] };
    }

    internal static (byte R, byte G, byte B) TextureAverage(Spyro1Face f, byte[] vram)
    {
        ushort Half(int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x) * 2)) : (ushort)0;
        int px = (f.Page & 15) * 64 - 512, py = (f.Page >> 4 & 1) * 256, depth = f.Page >> 7 & 3;
        int cx = (f.Clut & 0x3F) * 16 - 512, cy = f.Clut >> 6 & 0x1FF;
        int minU = f.Corners.Min(c => c.U), maxU = f.Corners.Max(c => c.U);
        int minV = f.Corners.Min(c => c.V), maxV = f.Corners.Max(c => c.V);
        long r = 0, g = 0, b = 0, n = 0;
        for (int v = minV; v <= maxV; v++)
            for (int u = minU; u <= maxU; u++)
            {
                ushort c = depth switch
                {
                    0 => Half(cx + (Half(px + u / 4, py + v) >> (u % 4 * 4) & 15), cy),
                    1 => Half(cx + (Half(px + u / 2, py + v) >> (u % 2 * 8) & 255), cy),
                    _ => Half(px + u, py + v),
                };
                if ((c & 0x7FFF) == 0) continue;
                r += (c & 31) << 3; g += (c >> 5 & 31) << 3; b += (c >> 10 & 31) << 3; n++;
            }
        return n == 0 ? ((byte)128, (byte)128, (byte)128) : ((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }

    /// <summary>A kind's model in Spyro the Dragon's shape (its frames and faces) and the texture memory its pictures are
    /// in: Spyro the Dragon's own; Spyro 2's read as Year of the Dragon reads its models (still ones at twice their stored size,
    /// the size the game draws them).</summary>
    internal static (Spyro1Model Model, byte[] Vram) SourceModel(YotdForeignKind kind, YotdForeignSources sources, string what)
    {
        if (kind.Game == YotdForeignGame.SpyroTheDragon)
        {
            var lib = sources.Spyro1!;
            if (CrossoverBonus.IsBonus(kind))
            {
                var bonus = Spyro2Spyro1Import.Model(lib, kind.SourceClass, kind.SourceLevel);
                return (Spyro1Models.Read(bonus.Package), bonus.Vram);
            }
            string level = kind.Role == YotdForeignRole.Gem ? "" : Spyro2Spyro1Import.ModelLevel(lib, kind.SourceClass) ?? "";
            if (level.Length == 0 && !Spyro2Spyro1Import.IsShared(lib, kind.Role == YotdForeignRole.Gem ? 0x53 : kind.SourceClass))
                throw new InvalidDataException($"{what} can't come in: no level of Spyro the Dragon on your disc has a model for it.");
            var (package, vram) = Spyro2Spyro1Import.Model(lib, kind.Role == YotdForeignRole.Gem ? 0x53 : kind.SourceClass, level);
            try { return (Spyro1Models.Read(package, kind.SourceClass, part => Spyro2Spyro1Import.Model(lib, part, level).Package), vram); }
            catch (InvalidDataException e) { throw new InvalidDataException($"{what} can't come in: {e.Message}", e); }
        }
        var disc = sources.Spyro2!;
        var s2level = Spyro2Levels.Find(kind.SourceLevel);
        var models = Spyro2Models.Read(disc, s2level);
        var entry = models.Find(kind.SourceClass) ?? throw new InvalidDataException($"{what} can't come in: {s2level.Name} on your Spyro 2 disc has no model for it.");
        var shape = Spyro2AsSpyro1(models, entry, kind.Part, what, lit: kind == YearOfTheDragonObjectives.Orb);
        return (kind == YearOfTheDragonObjectives.Orb ? YearOfTheDragonObjectives.Lift(shape) : shape, models.Vram);
    }

    /// <summary>A level's sound table: its data entry begins with the place and size of each sub-file, the bank in the first,
    /// the table at the end of the second.</summary>
    internal static Spyro2SoundTable LevelSounds(byte[] entry, string name) => Spyro2SoundTable.Read(entry.AsSpan(I32(entry, 8), I32(entry, 12)).ToArray(),
        entry.AsSpan(I32(entry, 0), I32(entry, 4)).ToArray(), name, YearOfTheDragonAreaData.VramBytes);

    /// <summary>What a kind plays in its own game.</summary>
    private static BroughtSounds.Voice SourceVoice(YotdForeignKind kind, YotdForeignSources sources, Spyro1Model shape)
    {
        if (kind.Game == YotdForeignGame.SpyroTheDragon)
            return BroughtSounds.Spyro1(sources.Spyro1!, shape, Spyro2Spyro1Import.ModelLevel(sources.Spyro1!, kind.SourceClass) ?? "");
        var disc = sources.Spyro2!;
        var level = Spyro2Levels.Find(kind.SourceLevel);
        var source = Spyro2SourceLevel.From(level, Spyro2Levels.ReadEntry(disc, level), Spyro2Levels.ReadOverlay(disc, level));
        byte[] bytes = source.Model(kind.SourceClass)?.Bytes ?? throw new InvalidDataException($"{level.Name} has no model for {kind.Name}.");
        return BroughtSounds.Sequel(bytes, Spyro2Models.ShiftTable(disc.Executable()), source.Sounds);
    }

    /// <summary>A lit face's corners in the orb's green, shaded by the face's outward normal (from the part's middle).</summary>
    internal static (byte R, byte G, byte B)[] LitColours((int X, int Y, int Z)[] frame, int[] v)
    {
        var (a, b, c) = (frame[v[0]], frame[v[1]], frame[v[2]]);
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, wx = c.X - a.X, wy = c.Y - a.Y, wz = c.Z - a.Z;
        double nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx;
        double mx = frame.Average(p => (double)p.X), my = frame.Average(p => (double)p.Y), mz = frame.Average(p => (double)p.Z);
        double cx = v.Average(i => (double)frame[i].X) - mx, cy = v.Average(i => (double)frame[i].Y) - my, cz = v.Average(i => (double)frame[i].Z) - mz;
        if (nx * cx + ny * cy + nz * cz < 0) { nx = -nx; ny = -ny; nz = -nz; }
        var tone = Objectives.Spyro2OrbLook.Shade(nx, ny, nz);
        return [.. v.Select(_ => tone)];
    }

    /// <summary>A Spyro 2 still part's corners at the size the game draws them: Spyro 2 (and Year of the Dragon) draw a still
    /// model at twice its stored size.</summary>
    internal static (int X, int Y, int Z)[] StillFrame(Spyro2StaticPart p) => [.. p.Vertices.Select(x => (x.X * 2, x.Y * 2, x.Z * 2))];

    /// <summary>A Spyro 2 model in Spyro the Dragon's shape, so the one converter makes every kind: corners as Spyro the Dragon
    /// keeps them (a triangle the other way round, a quad as the strip 0 1 3 2 of its outline), the texture page and palette
    /// as GPU words. <paramref name="lit"/>: a still model's faces the game lights itself (no colour of their own) are lit in
    /// the orb's green (<see cref="Objectives.Spyro2OrbLook.Ball"/>), shaded by their slope; otherwise they keep their stored grey.</summary>
    internal static Spyro1Model Spyro2AsSpyro1(Spyro2Models models, Spyro2ModelEntry entry, int part, string what, bool lit = false)
    {
        static Spyro1Face Face(int[] v, (byte R, byte G, byte B)[] c, bool twoSided, YotdTexture? t)
        {
            int[] order = v.Length == 3 ? [0, 2, 1] : [0, 1, 3, 2];
            var corners = order.Select(i => new Spyro1Corner(v[i], c[i].R, c[i].G, c[i].B, (byte)(t?.Uv[i].U ?? 0), (byte)(t?.Uv[i].V ?? 0))).ToArray();
            int page = t is null ? 0 : t.Page | (t.Flags & 1) << 8;
            int clut = t is null ? 0 : (t.ClutX / 16 & 0x3F) | t.ClutY << 6;
            return new(corners, twoSided, t is not null, page, clut);
        }
        if (entry.Animated)
        {
            var anims = models.Animations(entry);
            if (anims.Count == 0) throw new InvalidDataException($"{what} has no animations.");
            var faces = anims[0].Faces.Where(f => f.Vertices.Length is 3 or 4).Select(f => Face(f.Vertices, f.Colours, f.TwoSided, f.Texture)).ToList();
            var list = anims.Select(a => new Spyro1Animation(a.Frames, [.. a.Frames.Select(_ => -1)], 32, faces)).ToList();
            var slots = new byte[16]; slots.AsSpan().Fill(0xFF);
            return new(list, slots, null, false);
        }
        var parts = Spyro2StaticModels.Read(models.ModelBytes(entry));
        var p = parts[Math.Clamp(part, 0, parts.Count - 1)];
        var frame = StillFrame(p);
        var stillFaces = p.Faces.Where(f => f.Vertices.Length is 3 or 4)
            .Select(f => Face(f.Vertices, lit && f.Lit ? LitColours(frame, f.Vertices) : f.Colours, false, f.Texture)).ToList();
        var still = new byte[16]; still.AsSpan().Fill(0xFF);
        return new([new Spyro1Animation([frame], [-1], 0, stillFaces)], still, null, true);
    }
}
