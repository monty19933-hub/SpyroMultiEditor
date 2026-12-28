using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What putting Spyro the Dragon's objects into a Spyro 2 level cost and carried.</summary>
public sealed record Spyro2Spyro1Report(Spyro2Level Level, int Objects, IReadOnlyList<Spyro2Spyro1Placed> Kinds, IReadOnlyList<string> CodeFrom,
    int TextureHalfwords, int Palettes, int OverlayGrowth, int ModelBytes, int DataBytes, int MemoryGrowth, int Gems, IReadOnlyList<string> Warnings)
{
    public Spyro2CodeBundleResult? Code { get; init; }
    internal int[] DragonflyBits { get; init; } = [];
    /// <summary>The dragons and eggs written (<see cref="Spyro2Objectives"/>), with their object numbers.</summary>
    public IReadOnlyList<Spyro2ObjectivePlaced> Objectives { get; init; } = [];
    /// <summary>The bytes of the simpler models the level's crystal dragon and egg stand in, by their kind's class.</summary>
    internal IReadOnlyDictionary<int, int> StandingBytes { get; init; } = new Dictionary<int, int>();
}

/// <summary>One Spyro the Dragon kind as written into a Spyro 2 level: the class it was given there, the Spyro 2 kind it
/// does the job of (0: none, a prop), where that code came from, its model's size and how its animations were matched
/// to the Spyro 2 kind's (one entry per Spyro 2 animation: the Spyro the Dragon animation shown, -1 its first pose).</summary>
public sealed record Spyro2Spyro1Placed(int Spyro1Class, string SourceLevel, Spyro2Spyro1Role Role, int Class, int HostClass, string HostLevel,
    int ModelBytes, IReadOnlyList<int> Animations)
{
    /// <summary>Tests of its own class inside the host's code, made to name the new class (the vases' case takes the charge
    /// only for class 201).</summary>
    public int ClassTests { get; init; }
}

/// <summary>A Spyro 2 kind whose behaviour a Spyro the Dragon object takes: its class, the level whose code and placed
/// object (its settings) are copied, and that object's number there.</summary>
public sealed record Spyro2Spyro1Host(int Class, Spyro2Level Level, int Template);

/// <summary>Puts objects of Spyro the Dragon (USA) into Spyro 2: Ripto's Rage! (USA) levels. Each kind of them gets a
/// class of its own in the level (from the classes no Spyro 2 level uses, 223-250), registered with its own model:
/// Spyro the Dragon's model converted to Spyro 2's animated-model layout (<see cref="Spyro2ModelWriter"/>; its pictures
/// copied into space the level's texture memory leaves empty and unread, its colours kept, quads split). The
/// behaviour is the nearest Spyro 2 kind's (<see cref="Spyro2Spyro1Role"/>): that kind's update case is copied under the
/// new class (from the level's own program when it has that kind, otherwise from a level that has it, with whatever that
/// code makes), and the object's record and settings are a copy of a placed object of that kind. So a Spyro the Dragon
/// gem is a Spyro 2 gem of its value that looks like Spyro the Dragon's; a basket breaks as Spyro 2's baskets and gives
/// its gems; an animal turns into a butterfly; a creature walks, attacks and is defeated as the Spyro 2 creature whose
/// code it runs, its own animations shown in that creature's place: animation 0 for animation 0, then each of the Spyro 2
/// creature's animations by the Spyro the Dragon animation closest in length and movement, re-timed to the Spyro 2
/// animation's frames (so everything the code times by frame still happens). Props and statues need no code.
/// Refusals (<see cref="InvalidDataException"/>) say in plain words what does not fit.</summary>
public static class Spyro2Spyro1Import
{
    /// <summary>Classes for the kinds brought in (248-250, the last three no Spyro 2 level uses, are the objectives':
    /// <see cref="Spyro2Objectives"/>; 248 the placed talisman).</summary>
    public const int FirstClass = 223, LastClass = 247;
    /// <summary>The ones of them for what no fire opens (<see cref="ChestGuard.Shut"/>); any other kind gets one only when nothing else is left.</summary>
    internal static IReadOnlyList<int> ShutClasses { get; } = [244, 245, 246, 247];
    private const int PersistCollected = 125, GemClass = 1, VaseClass = 201;
    internal const int BasketClass = 200;
    /// <summary>Spyro the Dragon's flame/charge chest, whose breaking all its wooden chests sound like.</summary>
    private const int WoodenChest = 0x0C2;
    private const string WoodenChestLevel = "artisans";
    /// <summary>Spyro 2's life jar (class 563, one in 16 levels): broken, it lets out the blue butterfly (211) whose
    /// catching adds a life (the butterflies' shared case: class 16 heals Sparx, 211 adds one to the lives, 0x8006712C).</summary>
    public const int LifeJarClass = 563;
    /// <summary>Glimmer's Gemcutters (class 554): characters that talk when Spyro walks up; their name and words are in
    /// their settings (pointers to a name, then to each line: a few script bytes, then the text).</summary>
    public const int TalkerClass = 554;
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static void W32(Span<byte> b, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b[at..], v);
    private static int Class(byte[] r) => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36));
    private static string Name(int cls) => Spyro2Classes.Find(cls).Name;

    /// <summary>Spyro the Dragon's shared models (the gems and a few others every level can draw).</summary>
    public static bool IsShared(UniversalSourceLibrary spyro1, int cls) => spyro1.SharedClasses.Contains(cls);

    /// <summary>The first Spyro the Dragon level (catalog key) that registers a model for <paramref name="cls"/>, or null.</summary>
    public static string? ModelLevel(UniversalSourceLibrary spyro1, int cls)
    {
        lock (ModelLevels)
        {
            if (ModelLevels.TryGetValue((spyro1.ImagePath, cls), out var hit)) return hit;
            string? found = null;
            foreach (var key in LevelKeys)
            {
                try { if (spyro1.Get(key).Data.Registrations().Any(r => r.ClassId == cls)) { found = key; break; } }
                catch (InvalidDataException) { }
            }
            ModelLevels[(spyro1.ImagePath, cls)] = found;
            return found;
        }
    }
    private static readonly Dictionary<(string, int), string?> ModelLevels = [];
    private static readonly string[] LevelKeys =
    [
        "artisans", "stonehill", "darkhollow", "townsquare", "toasty", "peacekeepers", "drycanyon", "clifftown", "icecavern", "doctorshemp",
        "magiccrafters", "alpineridge", "highcaves", "wizardpeak", "blowhard", "beastmakers", "terracevillage", "mistybog", "treetops", "metalhead",
        "dreamweavers", "darkpassage", "loftycastle", "hauntedtowers", "jacques", "gnastysworld", "gnorccove", "twilightharbor", "gnastygnorc", "gnastysloot",
    ];

    /// <summary>The crash all of Spyro the Dragon's wooden chests break with.</summary>
    internal static BroughtSounds.Sound? WoodenBreak(UniversalSourceLibrary spyro1) =>
        WoodenBreak(Model(spyro1, WoodenChest, WoodenChestLevel).Package, (slots, level) => BroughtSounds.Of(spyro1, slots, level));

    private static BroughtSounds.Sound? WoodenBreak(byte[] package, Func<byte[], string, IReadOnlyList<BroughtSounds.Sound?>> sounds) =>
        sounds(Spyro1Models.Read(package).SoundSlots, WoodenChestLevel)[0];

    /// <summary>The Spyro the Dragon model package of a kind (a level's registered one, or a shared one) and the source
    /// level's texture memory.</summary>
    public static (byte[] Package, byte[] Vram) Model(UniversalSourceLibrary spyro1, int cls, string sourceLevel)
    {
        if (CrossoverBonus.IsBonus(cls) && sourceLevel == CrossoverBonus.Key(cls))
        {
            var asset = spyro1.BonusModel?.Invoke(cls) ?? throw new InvalidDataException(CrossoverBonus.Missing(cls));
            return (asset.Package, asset.SourceVram);
        }
        if (sourceLevel == Spyro2Objectives.EggSource) return Spyro2Objectives.EggModel(spyro1);
        if (sourceLevel.Length == 0)
        {
            if (!IsShared(spyro1, cls)) throw new InvalidDataException($"Spyro the Dragon shares no model for class 0x{cls:X3}.");
            return (spyro1.SharedModelPackage(cls), new byte[Spyro2LevelData.VramBytes]);
        }
        var data = spyro1.Get(sourceLevel).Data;
        if (!data.Registrations().Any(r => r.ClassId == cls)) throw new InvalidDataException($"Spyro the Dragon's {sourceLevel} has no model for class 0x{cls:X3}.");
        return (data.Package(cls), data.Vram().ToArray());
    }

    /// <summary>The Spyro 2 kind a Spyro the Dragon kind takes the behaviour of in <paramref name="level"/> (null: props and
    /// statues need none; also null when nothing fits).</summary>
    public static Spyro2Spyro1Host? HostFor(Spyro2Disc disc, Spyro2Level level, Spyro2Spyro1Kind kind) =>
        HostFor(level, kind.Role, l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l)));

    /// <summary>Whether a creature brought as an enemy fights in <paramref name="level"/> and counts among the defeated ones (a
    /// power-up gate waits for them); false where it is an animal (<see cref="HostFor(Spyro2Level, Spyro2Spyro1Role, Func{Spyro2Level, Spyro2SourceLevel})"/>).</summary>
    public static bool BroughtEnemiesFight(Spyro2Disc disc, Spyro2Level level) =>
        HostFor(level, Spyro2Spyro1Role.Enemy, l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l))) is { } host && Fights(host.Class);
    internal static bool Fights(int hostClass) => Spyro2Classes.Find(hostClass).Category == Spyro2ClassCategory.Enemy;

    internal static Spyro2Spyro1Host? HostFor(Spyro2Level level, Spyro2Spyro1Role role, Func<Spyro2Level, Spyro2SourceLevel> load)
    {
        var dest = load(level).Overlay;
        Spyro2Spyro1Host? Placed(Spyro2Level l, int cls)
        {
            var s = load(l);
            if (!s.Overlay.Update.Handles(cls) || !Complete(s.Overlay, dest, cls)) return null;
            // The placed object with the least settings to copy (a record of its own, not the rest of the level's data).
            int best = -1, bytes = int.MaxValue;
            for (int i = 0; i < s.Records.Count; i++)
            {
                if (Class(s.Records[i]) != cls || s.Records[i][0x48] == Spyro2LevelWriter.RemovedState) continue;
                int n;
                try { n = Spyro2ObjectImport.Settings(s, s.Records[i], ""); }
                catch (InvalidDataException) { continue; }
                if (n < bytes) { best = i; bytes = n; }
            }
            return best < 0 ? null : new(cls, l, best);
        }
        int Cost(Spyro2Spyro1Host h) { var s = load(h.Level); try { return Spyro2ObjectImport.Settings(s, s.Records[h.Template], ""); } catch (InvalidDataException) { return int.MaxValue; } }
        // The level's own kind when it has it; else the level whose placed one carries the least settings.
        Spyro2Spyro1Host? Here(int cls) => Placed(level, cls) ?? Spyro2Levels.All.Where(l => l.Index != level.TemplateIndex).Select(l => Placed(l, cls))
            .OfType<Spyro2Spyro1Host>().OrderBy(Cost).ThenBy(h => h.Level.Index).FirstOrDefault();
        switch (role)
        {
            case Spyro2Spyro1Role.Gem: return Here(GemClass);
            case Spyro2Spyro1Role.Basket: return Here(BasketClass);
            case Spyro2Spyro1Role.LifeChest: return Here(LifeJarClass);
            case Spyro2Spyro1Role.Talker: return Placed(level, TalkerClass) ?? Placed(Spyro2Levels.All[1], TalkerClass);
            case Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest: return Here(VaseClass);
            case Spyro2Spyro1Role.Fodder or Spyro2Spyro1Role.Enemy:
            {
                var own = load(level);
                // The level's own kind of that sort (most placed first); else the proven one.
                // Creatures that stand in their first animation first (one that waits hidden in lava or underground would
                // hide Spyro the Dragon's creature too), then the most placed.
                // Fodder is what turns into the butterfly (its code makes class 16), whatever the catalog calls it.
                bool Fits(int c, bool animal) => animal
                    ? MakesButterfly(own.Overlay, c)
                    : Spyro2Classes.Beatable.Contains(c) && !Bosses.Contains(c) && !Burrowers.Contains(c) && !MakesButterfly(own.Overlay, c);
                Spyro2Spyro1Host? Own(bool animal)
                {
                    foreach (var g in own.Records.Select(Class).Where(c => own.Overlay.Update.Handles(c) && own.Registers(c) && Fits(c, animal))
                        .GroupBy(c => c).OrderByDescending(g => Stands(own.Model(g.Key)!.Value.Bytes)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key))
                        if (Placed(level, g.Key) is { } h && Usable(own, h)) return h;
                    return null;
                }
                // A creature brought where the game has no enemies (the homeworlds) is an animal there: one hit and it is gone.
                // (Until 2026-12-23 it was one of Colossus's two swordsmen, class 279, who act only with each other: alone it
                // stood still, and neither flame nor charge defeated it.) So it is where nothing of the level can be defeated by flame
                // or charge (until 2026-12-27 it swam about as a shark in Aquaria Towers).
                return (role == Spyro2Spyro1Role.Enemy ? Own(animal: false) : null) ?? Own(animal: true) ?? Placed(Spyro2Levels.All[0], 300);
            }
            default: return null;
        }
    }

    /// <summary>True when everything <paramref name="cls"/>'s code in <paramref name="a"/> makes or turns into has code in
    /// <paramref name="a"/> or in the destination (Summer Forest's vases make pieces only Colossus' program moves).</summary>
    private static bool Complete(Spyro2Overlay a, Spyro2Overlay dest, int cls)
    {
        HashSet<int> seen = [];
        var todo = new Stack<int>([cls]);
        while (todo.Count > 0)
        {
            int c = todo.Pop();
            if (!seen.Add(c)) continue;
            // What the destination already runs needs nothing; the host itself is always copied.
            if (c != cls && dest.Update.Handles(c)) continue;
            // A class the source level itself runs no code for (a shine, a piece that only falls) needs none here either.
            if (!a.Update.Handles(c)) { if (c == cls) return false; continue; }
            var code = Spyro2CodeReach.Analyse(a, c, withSpawn: false);
            if (code.Problems.Count > 0 || Spyro2CodeReach.Reach(a, [a.Update.Function], a.Update, [c]).Problems.Count > 0) return false;
            foreach (int s in code.Spawns.Concat(code.BecomesClasses)) todo.Push(s);
            // A made class whose set-up only this level has travels with its spawn case: that must move too.
            foreach (int s in code.Spawns.Where(s => !dest.Spawn.Handles(s) && a.Spawn.Handles(s)))
                if (Spyro2CodeReach.Analyse(a, s, withSpawn: true).Problems.Count > 0 || Spyro2CodeReach.Reach(a, [a.Spawn.Function], a.Spawn, [s]).Problems.Count > 0) return false;
        }
        return true;
    }

    private const int Butterfly = 16;
    private static bool MakesButterfly(Spyro2Overlay o, int cls)
    {
        try { return Spyro2CodeReach.Analyse(o, cls, withSpawn: false).Spawns.Contains(Butterfly); }
        catch (InvalidDataException) { return false; }
    }

    /// <summary>True when an animated model's first frame reaches about as far as its frames usually do (the frame
    /// radius in each frame's second word): it stands rather than waiting hidden.</summary>
    internal static bool Stands(byte[] model)
    {
        if (I32(model, 0) <= 0) return false;
        List<int> radii = [];
        for (int a = 0; a < I32(model, 0); a++)
        {
            int h = I32(model, 0x3C + 4 * a);
            for (int f = 0; f < model[h]; f++) radii.Add(model[h + 0x28 + 8 * f + 3]);
        }
        radii.Sort();
        int first = model[I32(model, 0x3C) + 0x28 + 3];
        return radii.Count > 0 && first >= 0.6 * radii[radii.Count / 2];
    }

    /// <summary>Hosts whose model is animated (the converted model replaces it; a still host's code expects parts).</summary>
    private static bool Usable(Spyro2SourceLevel s, Spyro2Spyro1Host h) => s.Model(h.Class) is { } m && I32(m.Bytes, 0) > 0;

    private static readonly HashSet<int> Bosses = [143, 401, 687, 688];

    /// <summary>Enemies that go about under the ground (Crystal Glacier's green bug, the most placed there, waits 138 to 158 units
    /// below the floor): a brought enemy with its behaviour was not to be seen there (2026-12-24). There
    /// the ice creature (class 79) lends its own: it runs at Spyro, hits him and is beaten by flame.</summary>
    private static readonly HashSet<int> Burrowers = [80];

    /// <summary>How deep <see cref="Apply"/> follows what a host's code makes and turns into (a few classes in the game's
    /// own levels; each class is followed once).</summary>
    internal const int MaxDependencyDepth = 64;

    /// <summary>Why <paramref name="edits"/>' objects from Spyro the Dragon can't be built into <paramref name="level"/>
    /// (null: they can), counting every other edit of the level.</summary>
    public static string? Refusal(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, UniversalSourceLibrary spyro1)
    {
        try { _ = Preview(disc, level, edits, spyro1); return null; }
        catch (InvalidDataException e) { return e.Message; }
    }

    /// <summary>The level written with all its edits (gem totals not checked) and what the Spyro the Dragon objects cost.</summary>
    public static (Spyro2LevelWriteResult Write, Spyro2Spyro1Report Report) Preview(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, UniversalSourceLibrary spyro1)
    {
        byte[] entry = Spyro2LookWriter.Entry(disc, level, edits);
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
        var before = Spyro2ObjectImport.Write(disc, Spyro2LevelWriter.Apply(level, entry, edits, room), edits);
        var (result, report) = WriteWithReport(disc, before, edits, spyro1);
        return (result, report);
    }

    /// <summary>The level's write result with its Spyro the Dragon objects added (unchanged when there are none). The one
    /// call <see cref="Spyro2Export"/> makes.</summary>
    public static Spyro2LevelWriteResult Write(Spyro2Disc disc, Spyro2LevelWriteResult result, Spyro2LevelEdits edits,
        UniversalSourceLibrary? spyro1, int objectiveCount = 0) => Write(disc, result, edits, spyro1, objectiveCount, shapes: null);

    /// <summary>The same, for a level written before: <paramref name="savings"/> is what its first write gave up
    /// (<see cref="Spyro2LevelWriteResult.Savings"/>; null: look for it again).</summary>
    internal static Spyro2LevelWriteResult Write(Spyro2Disc disc, Spyro2LevelWriteResult result, Spyro2LevelEdits edits,
        UniversalSourceLibrary? spyro1, int objectiveCount, Shapes? shapes, bool fullDialogue = false, Savings? savings = null)
    {
        if (edits.FromSpyro1 is not { IsEmpty: false }) return result;
        return WriteWithReport(disc, result, edits, spyro1, objectiveCount, fullDialogue, shapes, savings).Result;
    }

    /// <summary>What a level gives up so that its dragons and eggs fit: how simple they stand (<see cref="LeanTriangles"/>; 0: whole),
    /// the hatching's length, models packed as tightly as the format allows, and a smaller crystal burst.</summary>
    internal sealed record Savings(int Lean, int? HatchBodyTicks, bool Compact, bool SmallCrystalBurst);

    internal static int ObjectiveCount(Spyro2LevelEdits edits) => edits.FromSpyro1?.Objects.Count(o => o.Objective == true) ?? 0;

    /// <summary>(A level refused with the gems its spring chests throw up is written without them: a hit opens those chests.)</summary>
    private static (Spyro2LevelWriteResult Result, Spyro2Spyro1Report Report) WriteWithReport(Spyro2Disc disc, Spyro2LevelWriteResult result,
        Spyro2LevelEdits edits, UniversalSourceLibrary? spyro1, int objectiveCount = 0, bool fullDialogue = false,
        Shapes? shapes = null, Savings? savings = null) =>
        YearOfTheDragon.YearOfTheDragonExport.SpringsLast(edits.FromSpyro1?.Objects.Any(IsSpringChest) == true,
            gems => WriteOnce(disc, result, edits, spyro1, objectiveCount, fullDialogue, shapes, savings, gems));

    internal static bool IsSpringChest(Spyro2Spyro1Object o) => o.Class == ChestGuard.SpringChest && o.Objective != true;

    private static (Spyro2LevelWriteResult Result, Spyro2Spyro1Report Report) WriteOnce(Spyro2Disc disc, Spyro2LevelWriteResult result,
        Spyro2LevelEdits edits, UniversalSourceLibrary? spyro1, int objectiveCount, bool fullDialogue,
        Shapes? shapes, Savings? savings, bool springGems)
    {
        var level = result.Level;
        if (edits.FromSpyro1 is not { IsEmpty: false } mine) return (result, Empty(level));
        // (A talisman placed as a collectible wears the level's own model: it needs no other disc.)
        if (spyro1 is null && mine.Objects.Any(o => !(o.Objective == true && Spyro2Objectives.KindFor(o.Class) is { } k && Spyro2Objectives.IsOwnGame(k))))
            throw new InvalidDataException($"{level.Name} holds objects from Spyro the Dragon: the editor needs your Spyro the Dragon (USA) disc to build them. Open it on Spyro the Dragon's tab first.");
        byte[] release = Spyro2Levels.ReadOverlay(disc, level);
        // A level holding a dragon, an egg or a placed talisman carries the dragons and eggs' code too: its objects are made
        // to leave room for it, the dragons and eggs simpler when the whole models don't fit.
        int localObjectives = ObjectiveCount(edits);
        int reserve = localObjectives > 0 ? ObjectivesReserve : 0;
        int totalObjectives = Math.Max(localObjectives, objectiveCount);
        var eggDisc = spyro1 == null ? null : Spyro2ToSpyro1.YotdIntoSpyro1.DiscOf(spyro1);
        uint[] steps = Spyro2Models.ShiftTable(disc.Executable());
        (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report) Run(Savings s, bool keepAllPoses = false, Shapes? standing = null) =>
            Apply(level, result.Entry, result.Overlay ?? release, release, result.Imported, mine,
            (c, l) => Model(spyro1 ?? throw new InvalidDataException($"{level.Name} holds objects from Spyro the Dragon: open your Spyro the Dragon (USA) disc on its tab first."), c, l),
            l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l)), steps, result.MemoryRoom - result.MemoryGrowth,
            l => Spyro2ThemedTalisman.Picture(disc, l, edits.NewGround, result.Entry, card: true), reserve, s.Lean, spyro1 == null ? null : () => Spyro2Objectives.EggSounds(spyro1),
            spyro1 == null ? null : () => Objectives.DragonRescueAppearance.Model(spyro1),
            eggDisc == null ? null : () => Objectives.EggHatchAppearance.Model(eggDisc),
            spyro1 == null ? null : () => Objectives.DragonRescueAppearance.BreakSound(spyro1), s.HatchBodyTicks, totalObjectives, shareNearFaces: s.Lean > 0,
            dragonDepartureSound: () => Objectives.DragonRescueDialogue.ForSource(spyro1)?.DepartureSound, fullDialogue: keepAllPoses,
            compactPacking: s.Compact, smallCrystalBurst: s.SmallCrystalBurst, shapes: standing,
            ownSounds: spyro1 == null ? null : (slots, l) => BroughtSounds.Of(spyro1, slots, l), springGems: springGems);
        int budget = result.MemoryRoom - result.MemoryGrowth - Spyro2LevelWriter.MemoryMargin;
        bool hasDragon = mine.Objects.Any(o => o.Objective == true && o.Class == Spyro2Objectives.DragonModelClass);
        bool hasDialogue = hasDragon && Objectives.DragonRescueDialogue.ForSource(spyro1) != null;

        bool FitsDialogue(byte[] entry, byte[] overlay, Spyro2Spyro1Report report)
        {
            var dragon = Spyro2Models.Registered(entry).First(r => r.Class == Spyro2Objectives.DragonClass);
            byte? departure = Objectives.DragonRescueDialogue.LocalDeparture(entry.AsSpan(dragon.EntryOffset));
            bool talisman = report.Objectives.Any(o => o.Kind == Spyro2ObjectiveKind.Talisman);
            bool hatchAudio = report.Objectives.Any(o => o.Kind == Spyro2ObjectiveKind.YotdEgg) && Spyro2HatchAudio.HasHum(entry);
            return report.MemoryGrowth + Spyro2ObjectiveExe.GameplayVoiceGrowth(overlay, release, totalObjectives,
                talisman, hatchAudio, departure) <= budget;
        }

        (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report)? found = null;
        if (savings is null) (savings, found) = Search();
        var (entry, overlay, report) = found is { } first && !fullDialogue && shapes is null ? first : Run(savings, fullDialogue, shapes);
        return (result with { Entry = entry, Overlay = overlay, Gems = result.Gems + report.Gems, MemoryGrowth = result.MemoryGrowth + report.MemoryGrowth, Objectives = report.Objectives, DragonflyBits = report.DragonflyBits,
            Savings = savings, StandingBytes = report.StandingBytes, ForeignWarnings = report.Warnings,
            ForeignRoles = report.Kinds.GroupBy(k => k.Class).ToDictionary(g => g.Key, g => g.First().Role),
            Spyro1GemClasses = [.. report.Kinds.Where(k => k.Role == Spyro2Spyro1Role.Gem).Select(k => k.Class).Distinct()] }, report);

        // The least the level has to give up, tried from nothing on.
        (Savings, (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report)) Search()
        {
            bool leanable = reserve > 0 && mine.Objects.Any(o => o.Objective == true && o.Class != Spyro2Objectives.TalismanId);
            List<Savings> attempts = [new(0, null, false, false)];
            bool hatchesEgg = eggDisc != null && mine.Objects.Any(o => o.Objective == true && o.Class == Spyro2Objectives.EggId);
            if (hatchesEgg) attempts.Add(new(0, Objectives.EggHatchAppearance.MediumTicks, false, false));
            if (leanable)
            {
                for (int lean = 1; lean <= LeanSteps; lean++)
                {
                    attempts.Add(new(lean, null, false, false));
                    attempts.Add(new(lean, null, true, false));
                }
                int? smallestHatch = hatchesEgg && Objectives.EggHatchAppearance.HasSmallestSpyro2Variant
                    ? Objectives.EggHatchAppearance.SmallestBodyTicks : null;
                if (smallestHatch.HasValue)
                    attempts.Add(new(LeanSteps, smallestHatch, true, false));
                // Make room for both rescue tracks by reducing the crystal burst on the tightest levels.
                if (hasDragon) attempts.Add(new(LeanSteps, smallestHatch, true, true));
            }
            (Savings, (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report))? chosen = null;
            for (int i = 0; i < attempts.Count; i++)
            {
                bool last = i + 1 == attempts.Count;
                try
                {
                    var candidate = Run(attempts[i]);
                    var fit = (attempts[i], candidate);
                    chosen ??= fit;
                    if (!hasDialogue || FitsDialogue(candidate.Entry, candidate.Overlay, candidate.Report))
                    {
                        chosen = fit;
                        break;
                    }
                    // Keep the larger mesh available if even the smallest one cannot carry the voice.
                }
                catch (InvalidDataException e) when ((!last || chosen.HasValue) && e.Message.Contains(NoMemoryWords, StringComparison.Ordinal)) { }
            }
            return chosen!.Value;
        }
    }

    /// <summary>A shape the crystal dragon or the egg can stand in while it waits, in a level that has no memory for its whole model
    /// with its pictures (<see cref="LeanTriangles"/>): how good it looks beside the others (<see cref="Worth"/>), whether it
    /// wears its pictures or their colours, and how it is made from the whole one.</summary>
    internal sealed record StandingShape(string Name, int Worth, bool Pictures, Func<Spyro1Model, Spyro1Model> Make);

    /// <summary>The shapes of a level's crystal dragon and egg (null: as the level's savings made it) and how many bytes the last of
    /// them is filled up with (a level whose data may not move, <see cref="Spyro2Export"/>).</summary>
    internal sealed record Shapes(StandingShape? Dragon, StandingShape? Egg, int Fill = 0);

    private static Spyro1Model OnePose(Spyro1Model m) => m with { Animations = [m.Animations[0] with { Frames = [m.Animations[0].Frames[0]], FrameSounds = [-1] }] };
    // Along its own edges the crystal keeps its outline; below a hundred triangles that costs it the horns and wings.
    private static Spyro1Model AlongEdges(Spyro1Model m, int triangles) => Objectives.DragonRescueMesh.Reduce(OnePose(m), triangles) ?? Spyro2Spyro1Convert.Simpler(OnePose(m), triangles);
    // One colour at each corner packs much tighter; the crystal's facets go, its head, wing and feet stay.
    private static Spyro1Model Blended(Spyro1Model m, int triangles)
    {
        var whole = m.Animations[0];
        var plainer = AlongEdges(m, triangles);
        var at = plainer.Animations[0].Frames[0];
        var sum = new (int R, int G, int B, int Count)[at.Length];
        // Every corner of the whole crystal colours the nearest one that is left.
        foreach (var corners in whole.Faces.SelectMany(f => f.Corners).GroupBy(c => c.Vertex))
        {
            var (x, y, z) = whole.Frames[0][corners.Key];
            int near = Enumerable.Range(0, at.Length).MinBy(i => (at[i].X - x) * (at[i].X - x) + (at[i].Y - y) * (at[i].Y - y) + (at[i].Z - z) * (at[i].Z - z));
            foreach (var c in corners) sum[near] = (sum[near].R + c.R, sum[near].G + c.G, sum[near].B + c.B, sum[near].Count + 1);
        }
        return plainer with { Animations = [plainer.Animations[0] with { Faces = [.. plainer.Animations[0].Faces.Select(f => f with { Corners = [.. f.Corners.Select(c =>
            sum[c.Vertex] is { Count: > 0 } s ? c with { R = (byte)(s.R / s.Count), G = (byte)(s.G / s.Count), B = (byte)(s.B / s.Count) } : c)] })] }] };
    }
    private static Spyro1Model EggRings(Spyro1Model m, int triangles, params int[] rings) => Objectives.EggMesh.WithRings(OnePose(m), rings) ?? Spyro2Spyro1Convert.Simpler(OnePose(m), triangles);
    private static Spyro1Model EggSides(Spyro1Model m, int sides, params int[] rings) => Objectives.EggMesh.WithSides(OnePose(m), rings, sides) ?? Spyro2Spyro1Convert.Simpler(OnePose(m), 2 * sides * rings.Length);

    /// <summary>The finer shapes, best first. The worths say what a level's last bytes are best spent on: both the dragon and the egg
    /// made out for what they are comes before either of them made better still.</summary>
    internal static readonly StandingShape[] DragonShapes =
    [
        new("whole", 102, true, m => m), new("whole in its colours", 96, false, m => m), new("154 triangles", 80, false, m => AlongEdges(m, 154)),
        new("100 triangles", 70, false, m => AlongEdges(m, 100)), new("80 triangles", 60, false, m => Spyro2Spyro1Convert.Simpler(OnePose(m), 80)),
        new("64 triangles", 44, false, m => Blended(m, 64)),
        new("40 triangles", 10, false, m => Spyro2Spyro1Convert.Simpler(OnePose(m), 40)),
    ];
    internal static readonly StandingShape[] EggShapes =
    [
        new("whole", 72, true, m => m), new("whole in its colours", 64, false, m => EggRings(m, 112, 0, 1, 2, 3, 4, 5, 6)), new("five rings", 62, false, m => EggRings(m, 80, 0, 1, 2, 4, 5)),
        new("four rings", 56, false, m => EggRings(m, 64, 1, 2, 4, 5)), new("four rings of six", 52, false, m => EggSides(m, 6, 1, 2, 4, 5)),
        new("three rings of six", 46, false, m => EggSides(m, 6, 1, 3, 5)), new("three rings of five", 42, false, m => EggSides(m, 5, 1, 3, 5)),
    ];

    /// <summary>What a standing model a level's savings made is worth beside those shapes, by its corners.</summary>
    internal static int WorthNow(bool egg, int corners) => egg ? corners >= 17 ? 30 : 0 : corners >= 25 ? 10 : 0;

    /// <summary>A shape's model, packed as tightly as the format allows, without the rescue or the hatching that follows it.</summary>
    private static Spyro1Model Standing(StandingShape shape, Spyro1Model whole, byte[] vram) =>
        shape.Make(shape.Pictures ? whole : YearOfTheDragon.YearOfTheDragonForeignWriter.Plain(whole, vram));
    private static Spyro2ModelSpec Packed(Spyro2ModelSpec spec) => spec with { ShareNearFaces = true, PackQuads = true, CompactVertices = true };

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Model, StandingShape Shape), int> ShapeSizes = [];

    /// <summary>The bytes a shape takes in any level (its own disc's model, measured in an empty texture memory).</summary>
    internal static int ShapeBytes(UniversalSourceLibrary spyro1, uint[] steps, StandingShape shape)
    {
        bool egg = EggShapes.Contains(shape);
        var (package, vram) = egg ? Spyro2Objectives.EggModel(spyro1) : Model(spyro1, Spyro2Objectives.DragonModelClass, Spyro2Objectives.DragonSource(spyro1)!);
        return ShapeSizes.GetOrAdd((Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(package)), shape), key =>
        {
            byte[] empty = new byte[Spyro2LevelData.VramBytes];
            var spec = Spyro2Spyro1Convert.Spec(Standing(shape, Spyro1Models.Read(package), vram), vram, new Spyro2TextureSpace(empty), empty, Spyro2PaletteStacks.Read(empty, []),
                egg ? Spyro2Objectives.Egg : Spyro2Objectives.Dragon, null, steps, shape.Name, "an empty level", out _, out _, out _);
            return Spyro2ModelWriter.Write(Packed(spec), steps).Length;
        });
    }

    private static Spyro2Spyro1Report Empty(Spyro2Level level) => new(level, 0, [], [], 0, 0, 0, 0, 0, 0, 0, []);

    /// <summary>What a level's refusal for memory begins with (after the level's name).</summary>
    private const string NoMemoryWords = " has no memory left for the objects from Spyro the Dragon";

    /// <summary>The memory a level holding a dragon, an egg or a placed talisman keeps for the dragons and eggs' code
    /// (<see cref="Spyro2ObjectiveExe"/>: two of the disc's sectors in every level), so its objects are made to fit with it.</summary>
    public const int ObjectivesReserve = 2 * 2048;

    /// <summary>The most triangles a simpler dragon or egg keeps (<see cref="Spyro2Spyro1Convert.Simpler"/>) at each step
    /// (1: the most, tried first; <see cref="LeanSteps"/>: the fewest).</summary>
    public static int LeanTriangles(Spyro2Spyro1Kind kind, int step) => (kind.Class == Spyro2Objectives.EggId ? LeanEggTriangles : LeanDragonTriangles)[Math.Clamp(step, 1, LeanSteps) - 1];
    private static readonly int[] LeanDragonTriangles = [56, 40, 28], LeanEggTriangles = [32, 24, 16];
    public const int LeanSteps = 3;

    private sealed class Kind
    {
        public required Spyro2Spyro1Kind Spyro1;
        public required string SourceLevel;
        public required int Class;
        public Spyro2Spyro1Host? Host;
        public byte[] Model = [];
        /// <summary>Its own sounds (<see cref="BroughtSounds"/>), given room once everything else has its own; null: the host kind's.</summary>
        public BroughtSounds.Plan? OwnSounds;
        public List<int> Animations = [];
        public int ClassTests;
    }

    /// <summary>Writes the objects into the level's data entry (holding its other edits already) and its program
    /// (<paramref name="overlay"/>: as the other edits left it; <paramref name="release"/>: the release's, whose update
    /// switch the copies dispatch from). <paramref name="prior"/>: what objects from other Spyro 2 levels brought;
    /// <paramref name="spyro1"/>: a Spyro the Dragon model package and its level's texture memory by class and level key;
    /// <paramref name="steps"/>: the executable's vertex step table; <paramref name="talismanPicture"/>: a level's talisman
    /// picture from the game's Guidebook (<see cref="Spyro2TalismanModel"/>; null, or none: a placed talisman wears the
    /// level's reward shine).</summary>
    internal static (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report) Apply(Spyro2Level level, byte[] entry, byte[] overlay, byte[] release,
        Spyro2ImportReport? prior, Spyro2Spyro1Edits edits, Func<int, string, (byte[] Package, byte[] Vram)> spyro1, Func<Spyro2Level, Spyro2SourceLevel> sources,
        uint[] steps, int memoryRoom, Func<Spyro2Level, ushort[]?>? talismanPicture = null, int reserve = 0, int lean = 0,
        Func<IReadOnlyList<(byte[] Descriptor, byte[] Sample)>>? eggSounds = null, Func<Objectives.DragonRescueAppearance.Art>? dragonRescue = null,
        Func<Objectives.DragonRescueAppearance.Art>? hatchling = null, Func<(byte[] Descriptor, byte[] Sample)?>? dragonBreakSound = null,
        int? hatchBodyTicks = null, int? objectiveCount = null, bool shareNearFaces = false,
        Func<(byte[] Descriptor, byte[] Sample)?>? dragonDepartureSound = null, bool fullDialogue = false, bool compactPacking = false,
        bool smallCrystalBurst = false, Shapes? shapes = null, Func<byte[], string, IReadOnlyList<BroughtSounds.Sound?>>? ownSounds = null,
        bool springGems = true)
    {
        string dest = level.Name;
        if (edits.IsEmpty) return (entry, overlay, Empty(level));
        if (edits.Objects.GroupBy(o => o.Id).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidDataException($"{dest} lists object {twice.Key} from Spyro the Dragon twice.");
        int asked = edits.Objects.Count;
        if (springGems && edits.Objects.Where(IsSpringChest).ToList() is { Count: > 0 } springs)
        {
            // Each spring chest's gem is an object of its own, in the chest's colour of gem.
            int id = edits.Objects.Max(o => o.Id);
            edits = new Spyro2Spyro1Edits { Objects = [.. edits.Objects, .. springs.Select(o => new Spyro2Spyro1Object { Id = ++id, Class = Spyro2Spyro1Catalog.SpringGem.Class, Position = o.Position, SpringValue = Spyro2Spyro1Catalog.Gems(o) })] };
        }
        var releaseOverlay = Spyro2Overlay.Parse(level, release);
        List<string> warnings = [];
        Dictionary<int, int> standing = [];
        Dictionary<int, Spyro2SourceLevel> loaded = [];
        Spyro2SourceLevel Load(Spyro2Level l)
        {
            if (!loaded.TryGetValue(l.Index, out var s)) loaded[l.Index] = s = sources(l);
            return s;
        }
        // The level as the other edits left it (its own records, copies and brought objects; its models).
        var regs = Spyro2Models.Registered(entry);
        HashSet<int> registered = [.. regs.Where(r => r.Slot > 0 && r.Class != 0).Select(r => r.Class)];
        HashSet<int> handled = [.. releaseOverlay.Update.Cases.Keys, .. prior?.CodeClasses ?? []];
        HashSet<int> spawnHandled = [.. releaseOverlay.Spawn.Cases.Keys, .. prior?.SpawnClasses ?? []];

        // Kinds: one class each (all of Spyro the Dragon's gems share one: their model holds the five colours).
        List<Kind> kinds = [];
        var kindOf = new Dictionary<int, Kind>();
        List<int> freeClasses = [.. Enumerable.Range(FirstClass, LastClass - FirstClass + 1).Where(c => !registered.Contains(c) && !handled.Contains(c) && !spawnHandled.Contains(c)).OrderBy(c => ShutClasses.Contains(c))];
        foreach (var o in edits.Objects)
        {
            var k1 = (o.Objective == true ? Spyro2Objectives.KindFor(o.Class) : Spyro2Spyro1Catalog.Find(o.Class))
                ?? throw new InvalidDataException($"Spyro the Dragon's class 0x{o.Class:X3} can't come into Spyro 2: the editor does not know what it would do there.");
            bool cut = k1.Role == Spyro2Spyro1Role.Gem && !CrossoverBonus.IsEgg(k1.Class);
            string source = CrossoverBonus.IsBonus(k1.Class) ? CrossoverBonus.Key(k1.Class) : cut ? "" : o.SourceLevel ?? "";
            var existing = kinds.FirstOrDefault(k => (cut && k.Spyro1.Role == Spyro2Spyro1Role.Gem && !CrossoverBonus.IsEgg(k.Spyro1.Class)) || (k.Spyro1.Class == k1.Class && k.Spyro1.Role == k1.Role && k.SourceLevel == source));
            if (existing is null && k1.Role == Spyro2Spyro1Role.Objective)
            {
                // A dragon or an egg: the class the executable's code looks for (Spyro2ObjectiveExe), one model for all of
                // a level's of that kind.
                int own = Spyro2Objectives.ClassFor(k1);
                if (registered.Contains(own) || handled.Contains(own) || spawnHandled.Contains(own))
                    throw new InvalidDataException($"{dest} already uses class {own}, which the editor keeps for {k1.Name}s.");
                existing = kinds.FirstOrDefault(k => k.Class == own) ?? new Kind { Spyro1 = k1, SourceLevel = source, Class = own };
                if (!kinds.Contains(existing)) kinds.Add(existing);
            }
            if (existing is null)
            {
                if (freeClasses.Count == 0) throw new InvalidDataException($"{dest} has room for {LastClass - FirstClass + 1} kinds of objects from Spyro the Dragon; bring fewer kinds.");
                int number = ChestGuard.Shut(k1.Class) && freeClasses.FindIndex(ShutClasses.Contains) is >= 0 and int shut ? shut : 0;
                existing = new Kind { Spyro1 = k1, SourceLevel = source, Class = freeClasses[number] };
                freeClasses.RemoveAt(number);
                existing.Host = HostFor(level, k1.Role, Load);
                if (existing.Host is null && k1.Role is not (Spyro2Spyro1Role.Prop or Spyro2Spyro1Role.Statue or Spyro2Spyro1Role.Objective))
                    throw new InvalidDataException($"The {k1.Name} can't come into {dest}: no Spyro 2 level has code for what it does.");
                kinds.Add(existing);
            }
            kindOf[o.Id] = existing;
        }

        // Code: each host's update case copied under the kind's own class, and whatever it needs that the level lacks.
        Dictionary<int, Spyro2SourceLevel> code = [], models = [];
        Dictionary<int, Spyro2SourceLevel> spawnSetups = [];
        void NeedModel(Spyro2SourceLevel a, int cls)
        {
            if (cls <= 0 || registered.Contains(cls) || models.ContainsKey(cls)) return;
            if (a.Registers(cls)) models[cls] = a;
        }
        void NeedCode(Spyro2SourceLevel a, int cls, string why)
        {
            if (handled.Contains(cls)) { NeedModel(a, cls); return; }
            if (code.TryGetValue(cls, out var other))
            {
                if (other.Level.Index != a.Level.Index)
                    throw new InvalidDataException($"{why} can't come into {dest}: {Name(cls)} would need the behaviour of both {other.Level.Name} and {a.Level.Name}, and a level can run only one.");
                return;
            }
            // Made by the host's code but run by nothing in its own level either (a shine, a falling piece): its model only.
            if (!a.Overlay.Update.Handles(cls)) { NeedModel(a, cls); return; }
            // Taken before what it needs is followed: a class whose code makes more of itself (or makes one that turns back
            // into it) is then followed once. (Taken after, it was followed for ever: Scorch's and Colossus' hooded swordsman,
            // class 279, makes more 279s, and it is the creature whose job Spyro the Dragon's creatures take in the 11 levels
            // with none of their own; the stack overflowed and the editor closed while Add Object listed Spyro the Dragon's
            // kinds for Summer Forest, the owner's crash of 2026-11-24.)
            code[cls] = a;
            Dependencies(a, cls, why);
            NeedModel(a, cls);
        }
        int depth = 0;
        void Dependencies(Spyro2SourceLevel a, int cls, string why)
        {
            // Each class is followed once, so the chain is never longer than the classes there are; deeper means the walk
            // has gone wrong, and a refusal is said instead of the editor running out of stack.
            if (++depth > MaxDependencyDepth) throw new InvalidDataException($"{why} can't come into {dest}: what {Name(cls)}'s behaviour in {a.Level.Name} makes goes on too far to follow.");
            try { Follow(a, cls, why); }
            finally { depth--; }
        }
        void Follow(Spyro2SourceLevel a, int cls, string why)
        {
            var c = Spyro2CodeReach.Analyse(a.Overlay, cls, withSpawn: false);
            if (c.Problems.Count > 0) throw new InvalidDataException($"{why} can't come into {dest}: {Name(cls)}'s behaviour in {a.Level.Name} can't be moved ({c.Problems[0]}).");
            foreach (int s in c.Spawns) NeedSpawned(a, s, why);
            foreach (int y in c.BecomesClasses) NeedCode(a, y, why);
            foreach (int m in c.ModelReads) NeedModel(a, m);
            foreach (int k in c.ParticleKinds.Where(k => !releaseOverlay.ParticleKinds.Contains(k)))
                warnings.Add($"{why} uses an effect {dest} does not have (particle kind {k}): it will not show.");
        }
        void NeedSpawned(Spyro2SourceLevel a, int cls, string why)
        {
            if (cls <= 0) return;
            NeedCode(a, cls, why);
            if (!spawnHandled.Contains(cls) && a.Overlay.Spawn.Handles(cls) && !spawnSetups.ContainsKey(cls))
            {
                var c = Spyro2CodeReach.Analyse(a.Overlay, cls, withSpawn: true);
                if (c.Problems.Count > 0) throw new InvalidDataException($"{why} can't come into {dest}: how {a.Level.Name} sets up {Name(cls)} can't be moved ({c.Problems[0]}).");
                spawnSetups[cls] = a;
                foreach (int s in c.Spawns.Where(s => s != cls)) NeedSpawned(a, s, why);
            }
        }
        foreach (var k in kinds.Where(k => k.Host is not null))
        {
            var a = Load(k.Host!.Level);
            string why = $"The {k.Spyro1.Name}";
            // (The host's own model comes only when its code names it by number: Dependencies follows ModelReads.)
            Dependencies(a, k.Host.Class, why);
        }
        // Sources: per level, one piece holding a kind's host case under the kind's class for each host class (a second
        // kind with the same host from the same level needs a piece of its own), and the classes those need under their
        // own numbers (in the first piece of their level when none of them is a host there, else in one of their own).
        List<(List<(Kind Kind, int Host)> Aliases, Spyro2SourceLevel Level, HashSet<int> Update, HashSet<int> Spawn)> plan = [];
        foreach (var k in kinds.Where(k => k.Host is not null))
        {
            var a = Load(k.Host!.Level);
            var piece = plan.FirstOrDefault(p => p.Level.Level.Index == a.Level.Index && !p.Update.Contains(k.Host.Class));
            if (piece.Level is null) { piece = ([], a, [], []); plan.Add(piece); }
            piece.Aliases.Add((k, k.Host.Class));
            piece.Update.Add(k.Host.Class);
        }
        foreach (var a in code.Values.Concat(spawnSetups.Values).DistinctBy(s => s.Level.Index))
        {
            var update = code.Where(kv => kv.Value.Level.Index == a.Level.Index).Select(kv => kv.Key).ToHashSet();
            var spawn = spawnSetups.Where(kv => kv.Value.Level.Index == a.Level.Index).Select(kv => kv.Key).ToHashSet();
            var host = plan.FirstOrDefault(p => p.Level.Level.Index == a.Level.Index && !p.Update.Overlaps(update) && !p.Aliases.Any(x => spawn.Contains(x.Host)));
            if (host.Level is null) plan.Add(([], a, update, spawn));
            else { host.Update.UnionWith(update); host.Spawn.UnionWith(spawn); }
        }
        List<Spyro2CodeSource> pieces = [.. plan.Select(p => new Spyro2CodeSource(p.Level.Level.Index == level.TemplateIndex ? releaseOverlay : p.Level.Overlay, p.Update, p.Spawn))];
        var bundle = Spyro2CodeBundle.Build(releaseOverlay, overlay, pieces);
        byte[] newOverlay = bundle.Overlay;
        if (pieces.Count > 0)
        {
            // Each kind's case answers to the kind's class, not the host's: the dispatch chain tests the classes in order,
            // each block an addiu of the class, a bne, a nop, the tree's own instructions on the way, a j and a nop.
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Aliases.Count == 0) continue;
                var (o, map, _) = bundle.Copies[i];
                uint at = map[o.Update.TreeStart];
                foreach (int c in plan[i].Update.Order())
                {
                    uint w = Word(newOverlay, at);
                    if (UniversalMips.Op(w) != 9 || UniversalMips.Rs(w) != 0 || UniversalMips.Imm(w) != c)
                        throw new InvalidDataException($"The code copied into {dest} for objects from Spyro the Dragon is not laid out as expected.");
                    if (plan[i].Aliases.FirstOrDefault(x => x.Host == c).Kind is { } k) Put(newOverlay, at, UniversalMips.WithImm(w, k.Class));
                    at += 4u * (uint)(5 + o.Update.Traces[c].Length);
                }
                // Inside a case the code may test its own object's class (the vases' case serves two kinds of vase and
                // takes Spyro's charge only for class 201): those tests now name the kind's class.
                foreach (var (k, host) in plan[i].Aliases)
                    foreach (var (at2, imm) in OwnClassTests(o, Spyro2CodeReach.Analyse(o, host, withSpawn: false).Code, host))
                    {
                        uint w = Word(newOverlay, map[at2]);
                        Put(newOverlay, map[at2], UniversalMips.WithImm(w, imm == host ? k.Class : -k.Class));
                        k.ClassTests++;
                    }
            }
            uint chained = releaseOverlay.UpdateReturn;   // the word that sends the update on to the brought classes' code
            // Chain: the level's update runs the copies other edits brought first (when there are any), then these.
            if (pieces.Any(p => p.UpdateClasses.Count > 0) && prior?.Code is { Copies.Count: > 0 } before && before.Copies.Select((c, i) => (c, i)).Where(x => before.Sources[x.i].Classes.Any(cls => x.c.Source.Update.Cases.ContainsKey(cls))).ToList() is { Count: > 0 } updates)
            {
                Put(newOverlay, releaseOverlay.UpdateReturn, Word(overlay, releaseOverlay.UpdateReturn));
                var last = updates[^1].c;
                uint ret = last.Map[last.Source.UpdateReturn];
                if (Word(newOverlay, ret) != UniversalMips.JrRa) throw new InvalidDataException($"{dest}'s program is not laid out as the editor left it.");
                var first = bundle.Copies[pieces.FindIndex(p => p.UpdateClasses.Count > 0)];
                Put(newOverlay, ret, UniversalMips.EncodeJ(2, first.Map[first.Source.Update.Function]));
                chained = ret;
            }
            // Chests that open their own way (ChestGuard): one pass over the objects before the brought classes' code. (The
            // charge chest's host is Spyro 2's vase, which takes only a charge already.)
            var guarded = kinds.Where(k => k.Spyro1.Role is Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.StrongChest or Spyro2Spyro1Role.Prop && ChestGuard.Of(k.Spyro1.Class) != ChestOpening.Any && !CrossoverBonus.IsBonus(k.Spyro1.Class)).ToList();
            if (guarded.All(k => k.Host is null)) guarded.Clear();   // (a key alone opens nothing: it stands as scenery)
            if (guarded.Count > 0)
            {
                var brought = bundle.Copies[pieces.FindIndex(p => p.UpdateClasses.Count > 0)];
                uint into = UniversalMips.EncodeJ(2, brought.Map[brought.Source.Update.Function]);
                if (Word(newOverlay, chained) != into) throw new InvalidDataException($"{dest}'s program is not laid out as the editor left it.");
                var guard = ChestGuard.Build(Spyro2Overlay.Base + (uint)newOverlay.Length, ChestGuard.Spyro2, [.. guarded.Select(k => (k.Class, ChestGuard.Of(k.Spyro1.Class), 0u))],
                    kindOf.Values.Count(guarded.Contains), into, Math.Max(0, kindOf.Values.Count(k => k.Spyro1.Class == 0x0AE) - kindOf.Values.Count(k => k.Spyro1.Class == 0x0AD)),
                    kinds.FirstOrDefault(k => k.Spyro1 == Spyro2Spyro1Catalog.SpringGem)?.Class ?? 0);
                newOverlay = guard.AddTo(newOverlay);
                Put(newOverlay, chained, UniversalMips.EncodeJ(2, guard.Pass));
            }
        }

        // Entry parts.
        var subs = Spyro2LevelData.Subfile(entry, dest);
        byte[] sub0 = entry.AsSpan(subs[0].Offset, subs[0].Size).ToArray();
        byte[] sub1 = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
        byte[] sub2 = entry.AsSpan(subs[2].Offset, subs[2].Size).ToArray();
        byte[] sub3 = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        int sub1Kept = Spyro2Memory.Kept(sub1), sub2Kept = Spyro2Memory.Kept(sub2);
        byte[] vram = sub0.AsSpan(0, Spyro2LevelData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(vram) { ScreenPicturesLast = true };
        foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
        space.MarkHeaderPictures(sub3);
        space.MarkScreenPictures(level.Index, sub1);
        int modelEnd = regs.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).DefaultIfEmpty(-1).First();
        if (modelEnd < 0) throw new InvalidDataException($"{dest}'s model list is not laid out as the game's.");
        List<byte[]> levelModels = [];
        foreach (var r in regs.Where(r => r.Slot > 0 && r.Class != 0))
        {
            int next = regs.Where(x => x.EntryOffset > r.EntryOffset).Select(x => x.EntryOffset).DefaultIfEmpty(modelEnd).Min();
            byte[] model = entry.AsSpan(r.EntryOffset, next - r.EntryOffset).ToArray();
            space.MarkModel(model);
            Spyro2PaletteStacks.MarkModel(space, model);
            levelModels.Add(model);
        }
        space.KeepUnknown();
        var fade = Spyro2PaletteStacks.Read(vram, levelModels);
        int halfwords = 0, palettes = 0;

        // Sounds: copied for models from other levels (their slots name that level's sounds).
        var b = Spyro2SoundTable.Read(sub1, sub0, dest);
        var bank = new List<byte>(sub0.AsSpan(Spyro2SoundTable.BankOffset).ToArray());
        List<byte[]> newDescriptors = [];
        int SoundRoom() => b.Count + newDescriptors.Count < 255 ? Spyro2SoundTable.MaxBankBytes - bank.Count : 0;
        Dictionary<(int, int), int> soundMap = [];
        int AddSound(Spyro2SourceLevel a, int id, string what)
        {
            if (a.Level.Index == level.TemplateIndex) return id;
            if (soundMap.TryGetValue((a.Level.Index, id), out int have)) return have;
            int index = AppendSound(a.Sounds.Descriptor(id), a.Sounds.Sample(id), what);
            soundMap[(a.Level.Index, id)] = index;
            return index;
        }
        int AppendSound(byte[] descriptor, byte[] sample, string what)
        {
            int index = b.Count + newDescriptors.Count;
            if (index >= 255) throw new InvalidDataException($"{dest} has no room left for more sounds: the game numbers a level's sounds in one byte (255).");
            if (bank.Count + sample.Length > Spyro2SoundTable.MaxBankBytes)
                throw new InvalidDataException($"{what} can't come into {dest}: {dest} has no sound memory left for its sounds.");
            byte[] copy = (byte[])descriptor.Clone();
            W32(copy, 0, bank.Count);
            bank.AddRange(sample);
            while (bank.Count % 16 != 0) bank.Add(0);
            newDescriptors.Add(copy);
            return index;
        }
        // A converted model's sounds are the host's: when the level has no sound memory left for them they are left out
        // (the object is silent) rather than refused.
        byte[] Slots(Spyro2SourceLevel a, byte[] slots, string what)
        {
            byte[] r = (byte[])slots.Clone();
            for (int i = 0; i < r.Length; i++)
            {
                if (r[i] == 0xFF) continue;
                try { r[i] = (byte)AddSound(a, r[i], what); }
                catch (InvalidDataException) { r[i] = 0xFF; warnings.Add($"{what} makes no sound in {dest}: the level has no sound memory left for the sounds of the Spyro 2 kind it acts as."); }
            }
            return r;
        }

        // What a container or creature of Spyro the Dragon plays in place of the host kind's sounds; null: it has none.
        BroughtSounds.Plan? OwnSounds(Kind k, Spyro1Model s1, Spyro2SourceLevel host, byte[] hostModel, List<int> map)
        {
            if (ownSounds is null || CrossoverBonus.IsBonus(k.Spyro1.Class)) return null;
            try
            {
                switch (k.Spyro1.Role)
                {
                    case Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest or Spyro2Spyro1Role.LifeChest:
                        return BroughtSounds.Container(BroughtSounds.Spyro1(s1, ownSounds(s1.SoundSlots, k.SourceLevel)), Wood(), map.Count, k.Spyro1.Class == ChestGuard.SpringChest);
                    case Spyro2Spyro1Role.Enemy or Spyro2Spyro1Role.Fodder when I32(hostModel, 0) > 0:
                        var anims = Spyro2Spyro1Convert.Host(hostModel, steps);
                        var direct = BroughtSounds.Unnamed(hostModel.AsSpan(4, 16).ToArray(), anims);
                        direct.UnionWith(Spyro2CodeReach.OwnSlots(host.Overlay, k.Host!.Class));
                        return BroughtSounds.Creature(BroughtSounds.Spyro1(s1, ownSounds(s1.SoundSlots, k.SourceLevel)), map, anims, direct, k.Spyro1.Role == Spyro2Spyro1Role.Fodder);
                    default: return null;
                }
            }
            catch (InvalidDataException) { return null; }
        }
        IReadOnlyList<int> SpringColours() => ChestGuard.SpringColours(edits.Objects.Where(o => o.Class == ChestGuard.SpringChest).Select(o => Spyro2Spyro1Catalog.Gems(o)));
        BroughtSounds.Sound? wood = null;
        BroughtSounds.Sound? Wood() => wood ??= WoodenBreak(spyro1(WoodenChest, WoodenChestLevel).Package, ownSounds!);

        // Models: each kind's converted model, then the Spyro 2 models its code needs.
        var added = new List<(int Class, byte[] Bytes)>();
        (byte[] Descriptor, byte[] Sample)? eggHum = null;
        int humSlot = Objectives.ObjectiveCollectibles.EggHumSlot;
        foreach (var k in kinds)
        {
            string what = $"The {k.Spyro1.Name}";
            if (Spyro2Objectives.IsOwnGame(k.Spyro1) && talismanPicture?.Invoke(level) is { } picture && Spyro2TalismanModel.Build(picture, space, vram, fade, steps) is { } card)
            {
                // The level's own talisman picture from the Guidebook, stood up as a turning card (Spyro2TalismanModel).
                k.Model = card;
                added.Add((k.Class, k.Model));
                continue;
            }
            if (Spyro2Objectives.IsOwnGame(k.Spyro1))
            {
                // The level's own model of the shine the game makes when it hands out a reward, copied under the kind's class
                // (its pictures and sounds are the level's already).
                var own = regs.FirstOrDefault(r => r.Slot > 0 && r.Class == Spyro2Objectives.TalismanModelClass);
                if (own.Class == 0) throw new InvalidDataException($"{what} can't go into {dest}: the level has no model of the shine Spyro 2 shows when it hands out a reward (only levels with orbs or a talisman do).");
                int ownEnd = regs.Where(x => x.EntryOffset > own.EntryOffset).Select(x => x.EntryOffset).DefaultIfEmpty(modelEnd).Min();
                k.Model = entry.AsSpan(own.EntryOffset, ownEnd - own.EntryOffset).ToArray();
                added.Add((k.Class, k.Model));
                continue;
            }
            bool springGem = k.Spyro1 == Spyro2Spyro1Catalog.SpringGem;
            // (Its model is a gem's: five poses, one a colour; its object is in the pose of what the chest holds.)
            var shown = springGem ? new Spyro2Spyro1Kind(0x53, k.Spyro1.Name, Spyro2Spyro1Role.Gem) : k.Spyro1;
            var (package, sourceVram) = spyro1(springGem || k.Spyro1.Role == Spyro2Spyro1Role.Gem && !CrossoverBonus.IsEgg(k.Spyro1.Class) ? 0x53 : k.Spyro1.Class, k.SourceLevel);
            Spyro1Model s1;
            try { s1 = Spyro1Models.Read(package, shown.Class, part => spyro1(part, k.SourceLevel).Package); }
            catch (InvalidDataException e) { throw new InvalidDataException($"{what} can't come into {dest}: {e.Message}", e); }
            var shape = k.Spyro1 == Spyro2Objectives.Dragon ? shapes?.Dragon : k.Spyro1 == Spyro2Objectives.Egg ? shapes?.Egg : null;
            if (shape != null)
            {
                s1 = Standing(shape, s1, sourceVram);
                if (!shape.Pictures) warnings.Add($"{what} is drawn a little simpler ({shape.Name}) in {dest}: the level has no memory left for its whole model.");
            }
            else if (lean > 0 && k.Spyro1.Role == Spyro2Spyro1Role.Objective)
            {
                // A level without the memory for the dragon's or egg's whole model: a simpler one in its pictures' colours.
                var plain = YearOfTheDragon.YearOfTheDragonForeignWriter.Plain(s1, sourceVram);
                int triangles = LeanTriangles(k.Spyro1, lean);
                if (compactPacking)
                {
                    // Collapse along the statue or shell's existing edges to keep the silhouette closed.
                    var rest = plain.Animations[0];
                    plain = plain with { Animations = [rest with { Frames = [rest.Frames[0]], FrameSounds = [-1] }] };
                    s1 = Objectives.DragonRescueMesh.Reduce(plain, triangles) ?? Spyro2Spyro1Convert.Simpler(plain, triangles);
                }
                else s1 = Spyro2Spyro1Convert.Simpler(plain, triangles);
                warnings.Add($"{what} is drawn simpler, in its own colours, in {dest}: the level has no memory left for its whole model.");
            }
            Spyro2SourceLevel? host = k.Host is { } h ? Load(h.Level) : null;
            var hostModel = host?.Model(k.Host!.Class)?.Bytes;
            if (k.Spyro1.Role == Spyro2Spyro1Role.Gem && !CrossoverBonus.IsEgg(k.Spyro1.Class) && Spyro2Spyro1Convert.StillGem(s1, hostModel) is { } gem)
            {
                // Drawn, picked up and heard as the level's own gems.
                Slots(host!, gem.AsSpan(4, 4).ToArray(), what).CopyTo(gem, 4);
                k.Model = gem;
                k.Animations = [.. Spyro2Spyro1Convert.GemColours.Select(_ => -1)];
                added.Add((k.Class, k.Model));
                continue;
            }
            // A crowded level's texture memory: the pictures at half their size, else the model in its pictures' colours (as
            // Year of the Dragon's tab does), what was put down for the try taken back each time.
            var saved = space.Save();
            Spyro2ModelSpec spec; List<int> map; int texels, pals;
            var springColours = k.Spyro1.Class == ChestGuard.SpringChest ? SpringColours() : null;
            static bool NoRoom(InvalidDataException e) => e.Message.Contains("texture memory has no room", StringComparison.Ordinal);
            try { spec = Spyro2Spyro1Convert.Spec(s1, sourceVram, space, vram, fade, shown, hostModel, steps, what, dest, out map, out texels, out pals, springColours: springColours); }
            catch (InvalidDataException e) when (NoRoom(e))
            {
                space.Restore(saved);
                try
                {
                    try { spec = Spyro2Spyro1Convert.Spec(s1, sourceVram, space, vram, fade, shown, hostModel, steps, what, dest, out map, out texels, out pals, shrink: 2, springColours: springColours); }
                    catch (InvalidDataException e1) when (NoRoom(e1))
                    {
                        space.Restore(saved);
                        spec = Spyro2Spyro1Convert.Spec(s1, sourceVram, space, vram, fade, shown, hostModel, steps, what, dest, out map, out texels, out pals, shrink: 4, springColours: springColours);
                    }
                    warnings.Add($"{what} wears smaller pictures in {dest}: the level's texture memory has no room left for them at their own size.");
                }
                catch (InvalidDataException e2) when (NoRoom(e2))
                {
                    space.Restore(saved);
                    spec = Spyro2Spyro1Convert.Spec(YearOfTheDragon.YearOfTheDragonForeignWriter.Lit(YearOfTheDragon.YearOfTheDragonForeignWriter.Plain(s1, sourceVram)), sourceVram, space, vram, fade, shown, hostModel, steps, what, dest,
                        out map, out texels, out pals, springColours: springColours);
                    warnings.Add($"{what} is drawn in plain colours in {dest}: the level's texture memory has no room left for its pictures.");
                }
            }
            halfwords += texels; palettes += pals;
            if (host is not null && hostModel is not null && OwnSounds(k, s1, host, hostModel, map) is { } heardAs)
            {
                // Its own game's sounds (their slots are filled below, when the level's sound memory left is known).
                k.OwnSounds = heardAs;
                spec.SoundSlots.AsSpan().Fill(0xFF);
                if (heardAs.Frames.Count == spec.Animations.Count)
                    spec = spec with { Animations = [.. spec.Animations.Select((a, i) => a with { Sounds = heardAs.Frames[i].Length == a.Frames.Count ? heardAs.Frames[i] : [.. a.Frames.Select(_ => -1)] })] };
            }
            else if (host is not null && hostModel is not null && I32(hostModel, 0) > 0) spec = spec with { SoundSlots = Slots(host, spec.SoundSlots, what) };
            if (k.Spyro1 == Spyro2Objectives.Egg)
            {
                spec.SoundSlots[0] = spec.SoundSlots[1] = spec.SoundSlots[humSlot] = 0xFF;
                var sounds = eggSounds?.Invoke() ?? [];
                for (int i = 0; i < Math.Min(humSlot, sounds.Count); i++)
                {
                    var (descriptor, sample) = sounds[i];
                    try { spec.SoundSlots[i] = (byte)AppendSound(descriptor, sample, what); }
                    catch (InvalidDataException)
                    {
                        string cue = i == 0 ? "shell crack" : "hatchling departure";
                        warnings.Add($"{what} could not fit the original {cue} sound in {dest}'s sound bank.");
                    }
                }
                if (sounds.Count > humSlot) eggHum = sounds[humSlot];
            }
            if (k.Spyro1 == Spyro2Objectives.Dragon && dragonBreakSound != null)
            {
                const byte noSound = 0xFF;
                spec.SoundSlots[0] = noSound;
                if (dragonBreakSound() is { } sound)
                {
                    try { spec.SoundSlots[0] = (byte)AppendSound(sound.Descriptor, sound.Sample, what); }
                    catch (InvalidDataException) { }
                }
                if (spec.SoundSlots[0] == noSound)
                    warnings.Add($"The original crystal break sound is unavailable in {dest}. The rescue uses the local pickup sound.");
            }
            if (k.Spyro1 == Spyro2Objectives.Dragon)
                spec.SoundSlots[Objectives.DragonRescueDialogue.DepartureSoundSlot] = 0xFF;
            if (shape != null || compactPacking && k.Spyro1.Role == Spyro2Spyro1Role.Objective) spec = Packed(spec);
            k.Model = Spyro2ModelWriter.Write(spec, steps);
            if (lean > 0 && (k.Spyro1 == Spyro2Objectives.Dragon || k.Spyro1 == Spyro2Objectives.Egg)) standing[k.Spyro1.Class] = k.Model.Length;
            if (k.Spyro1 == Spyro2Objectives.Dragon && dragonRescue != null)
                k.Model = Objectives.DragonRescueAppearance.Add(k.Model, dragonRescue(), space, vram, fade, steps, k.Spyro1, dest, 16, lean,
                    shareNearFaces: shareNearFaces, dialoguePoseCount: fullDialogue ? Objectives.DragonRescueAppearance.FullDialogueFrameCount : null,
                    compactPacking: compactPacking, smallCrystalBurst: smallCrystalBurst);
            if (k.Spyro1 == Spyro2Objectives.Egg && hatchling != null)
                k.Model = Objectives.DragonRescueAppearance.Add(k.Model, hatchling(), space, vram, fade, steps, k.Spyro1, dest, 16, lean,
                    hatchBodyTicks, shareNearFaces, compactPacking: compactPacking);
            if (shapes is { Fill: > 0 } && k == kinds.Last(x => x.Spyro1 == Spyro2Objectives.Dragon || x.Spyro1 == Spyro2Objectives.Egg)) k.Model = [.. k.Model, .. new byte[shapes.Fill]];
            k.Animations = map;
            added.Add((k.Class, k.Model));
        }
        foreach (var (cls, a) in models.OrderBy(kv => kv.Key))
        {
            var bytes = (byte[])a.Model(cls)!.Value.Bytes.Clone();
            string what = $"The {Name(cls)} from {a.Level.Name}";
            var (h, p) = CopyPictures(a, bytes, space, vram, what, dest, w => warnings.Add($"{w} wears smaller pictures in {dest}: the level's texture memory has no room left for them at their own size."));
            halfwords += h; palettes += p;
            var (soundAt, soundCount) = Spyro2ModelFaces.SoundSlots(bytes);
            for (int i = 0; i < soundCount; i++) if (bytes[soundAt + i] != 0xFF) bytes[soundAt + i] = (byte)AddSound(a, bytes[soundAt + i], what);
            added.Add((cls, bytes));
        }
        const string humName = "The egg's collection hum";
        var egg = kinds.FirstOrDefault(k => k.Spyro1 == Spyro2Objectives.Egg);
        // The brought containers' and creatures' break and defeat sounds, that the longer loop leaves room for.
        int firstSounds = kinds.Where(k => k.OwnSounds is { Slots.Count: > 0 }).Select(k => k.OwnSounds!.Slots[0].Sound).DistinctBy(s => s.SampleKey)
            .Where(s => !Enumerable.Range(0, b.Count).Any(i => b.Sample(i).AsSpan().SequenceEqual(s.Sample))).Sum(s => s.Sample.Length);
        const int humAtLeast = 0x1000;
        int HumRoom() => SoundRoom() - firstSounds is var left && left >= humAtLeast ? left : SoundRoom();
        // Load the shell crack, hatchling departure, crystal and other models' sounds before the longer loop.
        if (egg != null && eggHum is { } original && original.Sample.Length <= HumRoom())
        {
            egg.Model[4 + humSlot] = (byte)AppendSound(original.Descriptor, original.Sample, humName);
            eggHum = null;
        }
        var dragon = kinds.FirstOrDefault(k => k.Spyro1 == Spyro2Objectives.Dragon);
        var farewell = dragon == null ? null : dragonDepartureSound?.Invoke();
        if (dragon != null
            && sub1Kept + 20 * (newDescriptors.Count + 1) <= sub1.Length
            && farewell is { } departure && departure.Sample.Length <= SoundRoom())
        {
            int slot = 4 + Objectives.DragonRescueDialogue.DepartureSoundSlot;
            dragon.Model[slot] = (byte)AppendSound(departure.Descriptor, departure.Sample, "The dragon farewell");
        }
        int endSlot = regs.FindIndex(r => r.Slot > 0 && r.Class == 0);
        Spyro2Models.CheckModelRoom(dest, endSlot - 1, added.Count);

        // Sub-file 2: the models after the last one, then a non-zero word so the kept data ends after them.
        int modelEndInSub = modelEnd - subs[2].Offset;
        var newSub2 = new List<byte>(sub2.AsSpan(0, modelEndInSub).ToArray());
        List<(int Class, int Offset)> placed = [];
        foreach (var (cls, bytes) in added)
        {
            while (newSub2.Count % 4 != 0) newSub2.Add(0);
            placed.Add((cls, newSub2.Count));
            newSub2.AddRange(bytes);
        }
        while (newSub2.Count % 4 != 0) newSub2.Add(0);
        newSub2.AddRange(BitConverter.GetBytes(0xFFFFFFFFu));
        int newModelEnd = newSub2.Count;
        int modelBytes = newSub2.Count - sub2Kept;

        // Sub-file 3: records (a copy of the host's placed object, or a plain prop record) and their settings.
        int objectsBefore = Spyro2LogicFile.Parse(sub3, dest).ObjectCount;
        var foreign = new List<(byte[] Record, byte[]? Data, int Start, List<(int Word, int Target)> Inner)>();
        List<Spyro2ObjectivePlaced> objectives = [];
        List<(int At, int Index, Spyro2ObjectiveKind Kind)> objectiveAt = [];
        List<JapanesePickups.Item> japanese = [];
        int gems = 0, next3 = objectsBefore;
        // The number each gets: that of the object it takes the place of, where that one is taken out and is of the remembered ones.
        List<int> places = [];
        byte[] ownRecords = Spyro2LogicFile.Parse(sub3, dest).Blocks[Spyro2LogicFile.ObjectBlock];
        bool Free(int old) => old >= 0 && old < objectsBefore && !places.Contains(old) && ownRecords[8 + old * Spyro2Object.RecordBytes + 0x48] == Spyro2LevelWriter.RemovedState
            && ownRecords[8 + old * Spyro2Object.RecordBytes + 0x3B] == PersistCollected;
        foreach (var o in edits.Objects)
        {
            var k = kindOf[o.Id];
            string what = $"The {k.Spyro1.Name}";
            int index = o.InPlace == true && o.Replaces is { } old && Free(old) ? old : next3++;
            byte[] r; byte[]? settings = null; int start = 0; List<(int, int)> inner = [];
            if (k.Host is { } h)
            {
                var a = Load(h.Level);
                byte[] template = a.Records[h.Template];
                r = (byte[])template.Clone();
                settings = Spyro2ObjectImport.OwnData(a, template, what, dest, out inner, out start);
                var (x0, y0, z0) = Spyro2LevelWriter.World(o.Position, what);
                if (settings is not null) Spyro2ObjectImport.MoveCoordinates(settings, inner, (I32(template, 0x0C), I32(template, 0x10), I32(template, 0x14)), (x0, y0, z0));
                if (Spyro2ObjectImport.DetachBugLinks(settings, start, h.Class, a.Level.TemplateIndex, level.TemplateIndex, objectsBefore))
                    warnings.Add($"{what} uses the green bug's behaviour alone, without its Crystal Glacier neighbours.");
                if (k.Spyro1.Role == Spyro2Spyro1Role.Talker && settings is not null)
                    settings = Words(settings, inner, Spyro2Spyro1Catalog.DragonName, Spyro2Spyro1Catalog.DragonWords, what, dest);
            }
            else
            {
                r = PropRecord();
                if (k.Spyro1 == Spyro2Objectives.Egg && Objectives.EggHatchAppearance.UsesLongClock)
                    settings = new byte[Objectives.EggHatchAppearance.Spyro2AgeProperty + 4];
            }
            if (CrossoverBonus.IsJapanese(k.Spyro1.Class))
                japanese.Add(new(index, k.Class, CrossoverBonus.IsEgg(k.Spyro1.Class) ? index : -1, o.SignText, o.Position.Z, k.Spyro1.Class));
            if (k.Spyro1.Role == Spyro2Spyro1Role.Objective) objectiveAt.Add((foreign.Count, index, Spyro2Objectives.KindOf(k.Spyro1)));
            var (x, y, z) = Spyro2LevelWriter.World(o.Position, what);
            W32(r, 0x0C, x); W32(r, 0x10, y); W32(r, 0x14, z);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)k.Class);
            r[0x46] = (byte)Spyro2Edits.CheckHeading(o.Heading);
            if (r[0x48] == Spyro2LevelWriter.RemovedState) r[0x48] = 0;
            r[0x43] = 0xFF;
            // The animation fields start on the converted model's first animation (the gem's colour is set by its code).
            r[0x3C] = 0; r[0x3D] = 0; r[0x3E] = 0; r[0x3F] = 0; r[0x40] = 0;
            if (k.Spyro1.Class == ChestGuard.SpringChest) r[0x3C] = r[0x3D] = (byte)ChestGuard.SpringPose(SpringColours(), Spyro2Spyro1Catalog.Gems(o));
            if (o.SpringValue is { } springs1) { r[0x3C] = r[0x3D] = (byte)ChestGuard.GemColour(springs1); W32(r, 0x14, z - ChestGuard.KeyDrop); }
            // (A pose the model does not have stops the game as it draws the object.)
            if (k.Model is { Length: >= 4 } && r[0x3C] >= Math.Max(1, Math.Abs(I32(k.Model, 0)))) throw new InvalidDataException($"{what} would be shown in pose {r[0x3C]}, which its model in {dest} does not have.");
            int? value = Spyro2Spyro1Catalog.HoldsGems(k.Spyro1.Role) ? Spyro2Spyro1Catalog.Gems(o) : o.GemValue;
            if (value is { } v)
            {
                if (!Spyro2Spyro1Catalog.HoldsGems(k.Spyro1.Role)) throw new InvalidDataException($"{what} is not a gem and holds no gems, so it has no gem value.");
                r[0x50] = (byte)Spyro2Edits.CheckGemValue(v);
            }
            if (r[0x3B] == PersistCollected && index > Spyro2LevelWriter.MaxGemObjectIndex)
                throw new InvalidDataException($"{what} cannot be added: {dest} already numbers its objects up to {index - 1}, and the game remembers collected gems and gem holders only among a level's first {Spyro2LevelWriter.MaxGemObjectIndex + 1} objects.");
            // (A dragon or egg runs no code of the level's and is never defeated: it may be numbered past 256.)
            if (index >= 256 && k.Spyro1.Role != Spyro2Spyro1Role.Objective && k.Spyro1 != Spyro2Spyro1Catalog.SpringGem && !CrossoverBonus.IsJapanese(k.Spyro1.Class))
                throw new InvalidDataException($"{what} cannot be added: it would be object {index}, and the game keeps track of defeated objects only among a level's first 256.");
            if (Spyro2Spyro1Catalog.HoldsGems(k.Spyro1.Role) && r[0x50] is 1 or 2 or 5 or 10 or 25) gems += r[0x50];
            foreign.Add((r, settings, start, inner));
            places.Add(index);
        }
        // Dragons and eggs: each one's collected bit (+0x50; Spyro2Objectives) — its own number below 256, else the bit of an
        // object the game never remembers.
        if (objectiveAt.Count > 0 || japanese.Any(item => item.Bit >= 256))
        {
            var block = Spyro2LogicFile.Parse(sub3, dest).Blocks[Spyro2LogicFile.ObjectBlock];
            byte Persist(int i) => places.IndexOf(i) is >= 0 and var mine ? foreign[mine].Record[0x3B] : block[8 + i * Spyro2Object.RecordBytes + 0x3B];
            int count = next3;
            HashSet<int> taken = [.. japanese.Where(i => i.Bit >= 0).Select(i => i.Bit), .. objectiveAt.Where(o => o.Index < 256).Select(o => o.Index)];
            var spare = Enumerable.Range(0, 256).Reverse().Where(i => !taken.Contains(i) && (i >= count || Persist(i) != PersistCollected))
                .OrderBy(i => i < count ? 1 : 0).ToList();
            int next = 0;
            // Late bonus rows share the same bounded save allocator as the story rewards.
            for (int j = 0; j < japanese.Count; j++)
                if (japanese[j].Bit >= 256)
                    japanese[j] = japanese[j] with { Bit = next < spare.Count ? spare[next++] :
                        throw new InvalidDataException($"{dest} has no free save bit for another dragonfly egg.") };
            foreach (var (at, objectIndex, kind) in objectiveAt)
            {
                // A placed talisman is remembered by the level's talisman byte (Spyro2ObjectiveExe's pass), not a bit.
                if (kind == Spyro2ObjectiveKind.Talisman) { foreign[at].Record[0x50] = 0; objectives.Add(new(level.Index, 0, kind)); continue; }
                int bit = objectIndex < 256 ? objectIndex : next < spare.Count ? spare[next++]
                    : throw new InvalidDataException($"{dest} has no spare bit left to remember another {Spyro2Objectives.NameOf(kind)} (each needs one of the level's 256; bring fewer).");
                foreign[at].Record[0x50] = (byte)bit;
                // (The record stays a prop's, +0x3B 127, which the loader does not remember: a build that made it 125, as gems
                // are, had Glimmer's ground garbled from the start; the pass hides a collected one in its level's first frame.)
                objectives.Add(new(level.Index, bit, kind));
            }
        }
        byte[] newSub3 = Spyro2ObjectImport.AppendObjects(sub3, foreign, dest, places);
        int dataBytes = foreign.Sum(f => f.Data?.Length ?? 0) + (next3 - objectsBefore) * Spyro2Object.RecordBytes;
        newOverlay = JapanesePickups.SecondGame(newOverlay, releaseOverlay.UpdateReturn, level.Index, japanese);
        int growthBeforeSounds = newOverlay.Length - overlay.Length + modelBytes
            + Spyro2LogicFile.Parse(newSub3, dest).MemoryBytes(demo: true) - Spyro2LogicFile.Parse(sub3, dest).MemoryBytes(demo: true);
        bool talisman = objectives.Any(o => o.Kind == Spyro2ObjectiveKind.Talisman);

        bool HasRoomForHumMixer()
        {
            int growthWithCue = growthBeforeSounds + 20 * (newDescriptors.Count + 1);
            int budget = memoryRoom - Spyro2LevelWriter.MemoryMargin;
            if (reserve == 0 || objectiveCount is not int planned) return growthWithCue + reserve <= budget;
            if (growthWithCue + Spyro2ObjectiveExe.BaseOverlayGrowth(newOverlay, release, planned, talisman, hatchAudio: true) > budget)
                return false;
            if (dragon == null || farewell == null) return true;
            // When the compact cue costs another overlay sector, keep a rescue that already fits voiced.
            byte? local = Objectives.DragonRescueDialogue.LocalDeparture(dragon.Model);
            return growthWithCue + Spyro2ObjectiveExe.GameplayVoiceGrowth(newOverlay, release, planned, talisman, true, local) <= budget
                || growthWithCue - 20 + Spyro2ObjectiveExe.GameplayVoiceGrowth(newOverlay, release, planned, talisman, false, local) > budget;
        }
        if (egg != null && eggHum is { } hum)
        {
            if (HasRoomForHumMixer() && Spyro2HatchAudio.FitHum(hum.Sample, HumRoom()) is { } sample)
            {
                byte sound = (byte)AppendSound(hum.Descriptor, sample, humName);
                int modelAt = placed.First(p => p.Class == egg.Class).Offset;
                newSub2[modelAt + 4 + humSlot] = sound;
                warnings.Add($"{humName} uses a shorter loop of the original recording to fit {dest}'s sound bank.");
            }
            else warnings.Add($"{humName} could not fit in {dest} with the other sounds and game code.");
        }

        // The brought kinds' own sounds, last: every kind's break or defeat sound first, then the rest, while the level has
        // sound memory and room for their settings (20 bytes each) beside the dragons and eggs' code.
        Dictionary<string, int> ownPlaced = [], sampleAt = [];
        bool RoomForSettings()
        {
            int with = growthBeforeSounds + 20 * (newDescriptors.Count + 1), budget = memoryRoom - Spyro2LevelWriter.MemoryMargin;
            if (reserve == 0) return with <= budget;
            if (objectiveCount is not int planned) return with + reserve <= budget;
            if (with + Spyro2ObjectiveExe.BaseOverlayGrowth(newOverlay, release, planned, talisman, hatchAudio: true) > budget) return false;
            if (dragon == null || farewell == null) return true;
            int voiced = Spyro2ObjectiveExe.GameplayVoiceGrowth(newOverlay, release, planned, talisman, true, Objectives.DragonRescueDialogue.LocalDeparture(dragon.Model));
            return with + voiced <= budget || with - 20 + voiced > budget;
        }
        int? PlaceOwn(BroughtSounds.Sound s)
        {
            if (ownPlaced.TryGetValue(s.Key, out int have)) return have;
            if (b.Count + newDescriptors.Count >= 255 || !RoomForSettings()) return null;
            // The games share samples: one the level has already is used where it lies.
            if (!sampleAt.TryGetValue(s.SampleKey, out int at))
                at = Enumerable.Range(0, b.Count).Where(i => b.Sample(i).AsSpan().SequenceEqual(s.Sample)).Select(i => (int?)I32(b.Descriptor(i), 0)).FirstOrDefault() ?? -1;
            if (at < 0)
            {
                if (bank.Count + s.Sample.Length > Spyro2SoundTable.MaxBankBytes) return null;
                sampleAt[s.SampleKey] = bank.Count;
                return ownPlaced[s.Key] = AppendSound(s.Descriptor, s.Sample, "");
            }
            byte[] copy = (byte[])s.Descriptor.Clone();
            W32(copy, 0, at);
            newDescriptors.Add(copy);
            return ownPlaced[s.Key] = b.Count + newDescriptors.Count - 1;
        }
        // Without room for its own a thing sounds like the level's: a container like another brought one or the level's own
        // baskets and vases, a creature like the level's kind whose behaviour it has.
        int? LevelSound(Kind k, int slot)
        {
            var own = Load(level);
            int? Number(int cls, int s) => own.Model(cls)?.Bytes is { } model && BroughtSounds.HostNumber(model, s) is var n && n < b.Count ? n : null;
            if (k.Spyro1.Role is Spyro2Spyro1Role.Enemy or Spyro2Spyro1Role.Fodder)
                return k.Host is { } h && h.Level.Index == level.TemplateIndex ? Number(h.Class, slot) : null;
            return kinds.Where(o => o != k && o.OwnSounds is { Slots.Count: > 0 } && o.Spyro1.Role is not (Spyro2Spyro1Role.Enemy or Spyro2Spyro1Role.Fodder))
                .Select(o => ownPlaced.TryGetValue(o.OwnSounds!.Slots[0].Sound.Key, out int n) ? n : (int?)null).FirstOrDefault(n => n != null)
                ?? own.Records.Select(Class).Distinct().Where(c => Spyro2Classes.Find(c).Category == Spyro2ClassCategory.Container).Order().Select(c => Number(c, 0)).FirstOrDefault(n => n != null);
        }
        var heard = kinds.Where(k => k.OwnSounds is { Slots.Count: > 0 }).ToList();
        for (int turn = 0; heard.Any(k => turn < k.OwnSounds!.Slots.Count); turn++)
            foreach (var k in heard.Where(k => turn < k.OwnSounds!.Slots.Count))
            {
                var (slot, sound) = k.OwnSounds!.Slots[turn];
                if (PlaceOwn(sound) is int number) newSub2[placed.First(p => p.Class == k.Class).Offset + 4 + slot] = (byte)number;
                else if (turn == 0 && LevelSound(k, slot) is int borrowed)
                {
                    newSub2[placed.First(p => p.Class == k.Class).Offset + 4 + slot] = (byte)borrowed;
                    warnings.Add($"The {k.Spyro1.Name} sounds like {dest}'s own kinds: the level has no sound memory left for its own sound.");
                }
                else warnings.Add(turn == 0 ? $"The {k.Spyro1.Name} makes no sound in {dest}: the level has no sound memory left for its own."
                    : $"The {k.Spyro1.Name} makes only some of its own sounds in {dest}: the level has no sound memory left for the rest.");
            }

        // Sub-file 1: new sound descriptors.
        byte[] newSub1 = sub1.AsSpan(0, sub1Kept).ToArray();
        if (newDescriptors.Count > 0)
        {
            var list = new List<byte>(newSub1);
            foreach (var d in newDescriptors) list.AddRange(d);
            newSub1 = [.. list];
            W32(newSub1, b.TableAt, I32(newSub1, b.TableAt) + 20 * newDescriptors.Count);
            W32(newSub1, b.TableAt + 0x104, b.Count + newDescriptors.Count);
        }
        byte[] newSub0 = [.. vram, .. sub0.AsSpan(vram.Length, Spyro2SoundTable.BankOffset - vram.Length), .. bank];

        // Entry: sub-files in order, each from a 2,048-byte boundary.
        static int Align(int n) => (n + 2047) / 2048 * 2048;
        int o0 = subs[0].Offset, o1 = o0 + Align(newSub0.Length), o2 = o1 + Align(newSub1.Length), o3 = o2 + Align(newSub2.Count);
        byte[] result = new byte[o3 + newSub3.Length];
        entry.AsSpan(0, o0).CopyTo(result);
        newSub0.CopyTo(result, o0); newSub1.CopyTo(result, o1); newSub2.ToArray().CopyTo(result, o2); newSub3.CopyTo(result, o3);
        int[] offs = [o0, o1, o2, o3], sizes = [Align(newSub0.Length), Align(newSub1.Length), Align(newSub2.Count), newSub3.Length];
        for (int i = 0; i < 4; i++) { W32(result, 8 * i, offs[i]); W32(result, 8 * i + 4, sizes[i]); }
        int shift = o2 - subs[2].Offset;
        var finalRegs = regs.Take(endSlot).Select(r => (r.Class, Offset: r.EntryOffset + shift)).ToList();
        foreach (var (cls, off) in placed) finalRegs.Add((cls, o2 + off));
        finalRegs.Add((0, o2 + newModelEnd));
        for (int i = 0; i < Spyro2ObjectImport.Registrations; i++)
        {
            W32(result, Spyro2Models.RegistrationOffsets + 4 * i, i < finalRegs.Count ? finalRegs[i].Offset : 0);
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(Spyro2Models.RegistrationClasses + 2 * i), (ushort)(i < finalRegs.Count ? finalRegs[i].Class : 0));
        }

        int growth = growthBeforeSounds + Spyro2Memory.Kept(newSub1) - sub1Kept;
        if (reserve > 0 && objectiveCount is int plannedCount)
        {
            bool hatchAudio = objectives.Any(o => o.Kind == Spyro2ObjectiveKind.YotdEgg) && Spyro2HatchAudio.HasHum(result);
            reserve = Spyro2ObjectiveExe.BaseOverlayGrowth(newOverlay, release, plannedCount, talisman, hatchAudio);
        }
        if (growth + reserve > memoryRoom - Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException(dest + NoMemoryWords + $": they need {growth:N0} more bytes" + (reserve > 0 ? $" (and {reserve:N0} for the dragons and eggs' code every level carries)" : "")
                + $" and the level leaves {Math.Max(0, memoryRoom - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Bring fewer objects or fewer kinds of objects (creatures cost the most).");

        var report = new Spyro2Spyro1Report(level, asked,
            [.. kinds.Select(k => new Spyro2Spyro1Placed(k.Spyro1.Class, k.SourceLevel, k.Spyro1.Role, k.Class, k.Host?.Class ?? 0, k.Host?.Level.Name ?? "", k.Model.Length, k.Animations) { ClassTests = k.ClassTests })],
            [.. bundle.Sources.Select(s => s.Level.Name).Distinct()], halfwords, palettes, newOverlay.Length - overlay.Length, modelBytes, dataBytes, growth, gems, warnings.Distinct().ToList())
        { Code = bundle, Objectives = objectives, StandingBytes = standing, DragonflyBits = [.. japanese.Where(j => j.Bit >= 0).Select(j => j.Bit)] };
        return (result, newOverlay, report);
    }

    /// <summary>The talkers' script command that plays a recorded speech clip of the level: 0x28, then its number.</summary>
    internal const byte SpeechCommand = 0x28;

    /// <summary>A talker's settings saying other words: the name and every line its pointers name are replaced by
    /// <paramref name="name"/> and <paramref name="words"/> (appended to the settings, the pointers re-aimed; the line
    /// keeps the first line's script bytes before its text, its first byte counting them, all but the speech command).</summary>
    internal static byte[] Words(byte[] settings, List<(int Word, int Target)> inner, string name, string words, string what, string dest)
    {
        static bool Letter(byte b) => b is >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z';
        var strings = inner.Where(p => p.Target >= 0 && p.Target + 4 < settings.Length).OrderBy(p => p.Word).ToList();
        int? nameAt = null; List<(int Word, int Target, int Prefix)> lines = [];
        foreach (var (word, target) in strings)
        {
            if (nameAt is null && Letter(settings[target]) && Letter(settings[target + 1])) { nameAt = word; continue; }
            int n = settings[target];
            if (n is >= 1 and < 16 && target + n < settings.Length && Letter(settings[target + n])) lines.Add((word, target, n));
        }
        if (nameAt is null || lines.Count == 0) throw new InvalidDataException($"{what} can't come into {dest}: the character it talks like keeps its words in a way the editor does not know.");
        var block = new List<byte>(settings);
        void Align() { while (block.Count % 4 != 0) block.Add(0); }
        Align();
        int newName = block.Count;
        block.AddRange(System.Text.Encoding.ASCII.GetBytes(name)); block.Add(0); Align();
        int newLine = block.Count;
        // The script's first command "0x28 n" plays the level's n-th recorded speech (the character's own voice saying
        // its own line): left out, so the words come without a voice that says something else, and a level whose
        // speech has no clip n does not wait for it (which left the box empty in Magma Cone).
        byte[] script = settings.AsSpan(lines[0].Target, lines[0].Prefix).ToArray();
        if (script.Length >= 3 && script[1] == SpeechCommand) script = [(byte)(script[0] - 2), .. script.AsSpan(3)];
        block.AddRange(script);
        block.AddRange(System.Text.Encoding.ASCII.GetBytes(words)); block.Add(0); Align();
        byte[] result = [.. block];
        for (int i = 0; i < inner.Count; i++)
        {
            if (inner[i].Word == nameAt) inner[i] = (inner[i].Word, newName);
            else if (lines.Any(l => l.Word == inner[i].Word)) inner[i] = (inner[i].Word, newLine);
        }
        return result;
    }

    /// <summary>Instructions of a case that test the object's own class against <paramref name="cls"/>: a constant load
    /// (addiu r, zero, cls) or a subtraction (addiu r, s, -cls) or an xori with it, next to a halfword load of +0x36 (the
    /// class) of some object: (address, the immediate as stored).</summary>
    internal static List<(uint At, int Imm)> OwnClassTests(Spyro2Overlay o, IReadOnlySet<uint> code, int cls)
    {
        List<(uint, int)> found = [];
        bool NearClassLoad(uint at)
        {
            for (int d = -16; d <= 16; d += 4)
            {
                uint b = (uint)(at + d);
                if (!code.Contains(b)) continue;
                uint w = o.Word(b);
                if (UniversalMips.Op(w) is 33 or 37 && UniversalMips.Imm(w) == 0x36) return true;
            }
            return false;
        }
        foreach (uint a in code.Order())
        {
            uint w = o.Word(a);
            int op = UniversalMips.Op(w);
            bool test = (op == 9 && UniversalMips.Rs(w) == 0 && UniversalMips.SImm(w) == cls)
                || (op == 9 && UniversalMips.Rs(w) != 0 && UniversalMips.SImm(w) == -cls)
                || (op == 14 && UniversalMips.Imm(w) == cls);
            if (test && NearClassLoad(a)) found.Add((a, op == 9 && UniversalMips.Rs(w) != 0 ? -cls : cls));
        }
        return found;
    }

    private static uint Word(byte[] overlay, uint address) => BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(address - Spyro2Overlay.Base)));
    private static void Put(byte[] overlay, uint address, uint word) => BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan((int)(address - Spyro2Overlay.Base)), word);

    /// <summary>A record for an object with no code (props and statues): drawn, solid where its model says, remembered as
    /// the level's scenery is (+0x3B 127), always shown (+0x52 0: the loader decides its region), animated (+0x41 1).</summary>
    private static byte[] PropRecord()
    {
        byte[] r = new byte[Spyro2Object.RecordBytes];
        r[0x3A] = 0; r[0x3B] = 0x7F; r[0x41] = 1; r[0x43] = 0xFF; r[0x47] = 4; r[0x4A] = 0x10; r[0x4C] = 0x20; r[0x4E] = 0x10; r[0x50] = 0xFF;
        return r;
    }

    /// <summary>A Spyro 2 model of another level with its pictures and palettes copied into this level's empty texture
    /// memory (as <see cref="Spyro2ObjectImport"/> does): texels and palettes moved, the model's fields re-aimed.</summary>
    private static (int Halfwords, int Palettes) CopyPictures(Spyro2SourceLevel a, byte[] bytes, Spyro2TextureSpace space, byte[] vram, string what, string dest, Action<string>? shrunk = null)
    {
        int halfwords = 0, palettes = 0;
        var fields = Spyro2ModelFaces.TextureFields(bytes);
        byte[] avram = a.Entry.AsSpan(Spyro2LevelData.Subfile(a.Entry, a.Level.Name)[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        foreach (var group in Spyro2ObjectImport.Clusters(fields))
        {
            var (px, py, depth) = (group[0].PageX, group[0].PageY, group[0].Depth);
            if (px < 0) throw new InvalidDataException($"{what} can't come into {dest}: its pictures lie in the half of texture memory the game shares.");
            int div = group[0].TexelsPerHalfword;
            int umin = group.Min(f => (int)f.U.Min()) / div * div, umax = group.Max(f => (int)f.U.Max());
            int vmin = group.Min(f => (int)f.V.Min()), vmax = group.Max(f => (int)f.V.Max());
            int sx = px + umin / div, sy = py + vmin, w = umax / div - umin / div + 1, h = vmax - vmin + 1;
            (int X, int Y) spot;
            int shrink = 1;
            if (Spyro2ObjectImport.Same(space, avram, sx, sy, w, h)) spot = (sx, sy);
            else
            {
                // A crowded level: the pictures at half their size, or a quarter (every other texel across and down; their
                // colours kept), when there is no room for them as they are.
                int span = depth switch { 4 => 64, 8 => 128, _ => 256 };
                (int X, int Y)? found = null;
                for (shrink = 1; shrink <= 4 && found is null; shrink *= 2)
                    found = space.Find(Spyro2Spyro1Convert.Shrunk(w * div, shrink, div), (h + shrink - 1) / shrink, span, 1);
                shrink /= 2;
                spot = found ?? throw new InvalidDataException($"{what} can't come into {dest}: {dest}'s texture memory has no room left for its pictures ({w} x {h} needed).");
                int sw = Spyro2Spyro1Convert.Shrunk(w * div, shrink, div), sh = (h + shrink - 1) / shrink;
                if (shrink == 1) space.Copy(avram, sx, sy, spot.X, spot.Y, w, h);
                else space.Copy(Spyro2Spyro1Convert.Shrink(avram, px, py, umin, vmin, w * div, h, depth, shrink, spot), spot.X, spot.Y, spot.X, spot.Y, sw, sh);
                halfwords += sw * sh;
                if (shrink > 1) shrunk?.Invoke(what);
            }
            int newPageX = spot.X / 64 * 64, newPageY = spot.Y / 256 * 256;
            foreach (var f in group)
            {
                bytes[f.Offset + 6] = (byte)((f.Page & 0xE0) | ((newPageX + 512) / 64 & 15) | (newPageY / 256 << 4));
                int[] uOff = [0, 4, 8, 10], vOff = [1, 5, 9, 11];
                for (int k = 0; k < 4; k++)
                {
                    bytes[f.Offset + uOff[k]] = (byte)((spot.X - newPageX) * div + (f.U[k] - umin) / shrink);
                    bytes[f.Offset + vOff[k]] = (byte)(spot.Y - newPageY + (f.V[k] - vmin) / shrink);
                }
            }
        }
        foreach (var group in fields.Where(f => f.Depth != 16).GroupBy(f => f.Clut))
        {
            var f0 = group.First();
            if (f0.ClutX < 0) throw new InvalidDataException($"{what} can't come into {dest}: its colours lie in the half of texture memory the game shares.");
            // The palette with its whole stack of faded rows (Spyro2PaletteStacks), as its own level has it.
            var spot = Spyro2PaletteStacks.Place(space, vram, Spyro2PaletteStacks.Read(avram, f0.ClutX, f0.ClutY, f0.ClutWidth), out bool added)
                ?? throw new InvalidDataException($"{what} can't come into {dest}: {dest}'s texture memory has no room left for its colours.");
            if (added) palettes++;
            int clut = ((spot.X + 512) / 16 & 0x3F) | (spot.Y << 6);
            foreach (var f in group) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(f.Offset + 2), (ushort)clut);
        }
        return (halfwords, palettes);
    }
}
