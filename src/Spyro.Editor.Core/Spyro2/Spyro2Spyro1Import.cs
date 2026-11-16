using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What putting Spyro the Dragon's objects into a Spyro 2 level cost and carried.</summary>
public sealed record Spyro2Spyro1Report(Spyro2Level Level, int Objects, IReadOnlyList<Spyro2Spyro1Placed> Kinds, IReadOnlyList<string> CodeFrom,
    int TextureHalfwords, int Palettes, int OverlayGrowth, int ModelBytes, int DataBytes, int MemoryGrowth, int Gems, IReadOnlyList<string> Warnings)
{
    public Spyro2CodeBundleResult? Code { get; init; }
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
    public const int FirstClass = 223, LastClass = 250;
    private const int PersistCollected = 125, GemClass = 1, BasketClass = 200, VaseClass = 201;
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

    /// <summary>The Spyro the Dragon model package of a kind (a level's registered one, or a shared one) and the source
    /// level's texture memory.</summary>
    public static (byte[] Package, byte[] Vram) Model(UniversalSourceLibrary spyro1, int cls, string sourceLevel)
    {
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
        Spyro2Spyro1Host? Here(int cls) => Placed(level, cls) ?? Spyro2Levels.All.Where(l => l.Index != level.Index).Select(l => Placed(l, cls))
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
                var want = role == Spyro2Spyro1Role.Fodder ? Spyro2ClassCategory.Fodder : Spyro2ClassCategory.Enemy;
                var own = load(level);
                // The level's own kind of that sort (most placed first); else the proven one.
                // Creatures that stand in their first animation first (one that waits hidden in lava or underground would
                // hide Spyro the Dragon's creature too), then the most placed.
                // Fodder is what turns into the butterfly (its code makes class 16), whatever the catalog calls it.
                bool Fits(int c) => role == Spyro2Spyro1Role.Fodder
                    ? MakesButterfly(own.Overlay, c)
                    : Spyro2Classes.Find(c).Category == want && !Bosses.Contains(c) && !MakesButterfly(own.Overlay, c);
                foreach (var g in own.Records.Select(Class).Where(c => own.Overlay.Update.Handles(c) && own.Registers(c) && Fits(c))
                    .GroupBy(c => c).OrderByDescending(g => Stands(own.Model(g.Key)!.Value.Bytes)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key))
                    if (Placed(level, g.Key) is { } h && Usable(own, h)) return h;
                return role == Spyro2Spyro1Role.Fodder ? Placed(Spyro2Levels.All[0], 300) : Placed(Spyro2Levels.All[15], 279) ?? Placed(Spyro2Levels.All[3], 279);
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
    public static Spyro2LevelWriteResult Write(Spyro2Disc disc, Spyro2LevelWriteResult result, Spyro2LevelEdits edits, UniversalSourceLibrary? spyro1)
    {
        if (edits.FromSpyro1 is not { IsEmpty: false }) return result;
        return WriteWithReport(disc, result, edits, spyro1).Result;
    }

    private static (Spyro2LevelWriteResult Result, Spyro2Spyro1Report Report) WriteWithReport(Spyro2Disc disc, Spyro2LevelWriteResult result, Spyro2LevelEdits edits, UniversalSourceLibrary? spyro1)
    {
        var level = result.Level;
        if (edits.FromSpyro1 is not { IsEmpty: false } mine) return (result, Empty(level));
        if (spyro1 is null)
            throw new InvalidDataException($"{level.Name} holds objects from Spyro the Dragon: the editor needs your Spyro the Dragon (USA) disc to build them. Open it on Spyro the Dragon's tab first.");
        byte[] release = Spyro2Levels.ReadOverlay(disc, level);
        var (entry, overlay, report) = Apply(level, result.Entry, result.Overlay ?? release, release, result.Imported, mine, (c, l) => Model(spyro1, c, l),
            l => Spyro2SourceLevel.From(l, Spyro2Levels.ReadEntry(disc, l), Spyro2Levels.ReadOverlay(disc, l)), Spyro2Models.ShiftTable(disc.Executable()), result.MemoryRoom - result.MemoryGrowth);
        return (result with { Entry = entry, Overlay = overlay, Gems = result.Gems + report.Gems, MemoryGrowth = result.MemoryGrowth + report.MemoryGrowth }, report);
    }

    private static Spyro2Spyro1Report Empty(Spyro2Level level) => new(level, 0, [], [], 0, 0, 0, 0, 0, 0, 0, []);

    private sealed class Kind
    {
        public required Spyro2Spyro1Kind Spyro1;
        public required string SourceLevel;
        public required int Class;
        public Spyro2Spyro1Host? Host;
        public byte[] Model = [];
        public List<int> Animations = [];
        public int ClassTests;
    }

    /// <summary>Writes the objects into the level's data entry (holding its other edits already) and its program
    /// (<paramref name="overlay"/>: as the other edits left it; <paramref name="release"/>: the release's, whose update
    /// switch the copies dispatch from). <paramref name="prior"/>: what objects from other Spyro 2 levels brought;
    /// <paramref name="spyro1"/>: a Spyro the Dragon model package and its level's texture memory by class and level key;
    /// <paramref name="steps"/>: the executable's vertex step table.</summary>
    internal static (byte[] Entry, byte[] Overlay, Spyro2Spyro1Report Report) Apply(Spyro2Level level, byte[] entry, byte[] overlay, byte[] release,
        Spyro2ImportReport? prior, Spyro2Spyro1Edits edits, Func<int, string, (byte[] Package, byte[] Vram)> spyro1, Func<Spyro2Level, Spyro2SourceLevel> sources,
        uint[] steps, int memoryRoom)
    {
        string dest = level.Name;
        if (edits.IsEmpty) return (entry, overlay, Empty(level));
        if (edits.Objects.GroupBy(o => o.Id).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidDataException($"{dest} lists object {twice.Key} from Spyro the Dragon twice.");
        var releaseOverlay = Spyro2Overlay.Parse(level, release);
        List<string> warnings = [];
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
        int nextClass = FirstClass;
        foreach (var o in edits.Objects)
        {
            var k1 = Spyro2Spyro1Catalog.Find(o.Class) ?? throw new InvalidDataException($"Spyro the Dragon's class 0x{o.Class:X3} can't come into Spyro 2: the editor does not know what it would do there.");
            string source = k1.Role == Spyro2Spyro1Role.Gem ? "" : o.SourceLevel ?? "";
            var existing = kinds.FirstOrDefault(k => (k1.Role == Spyro2Spyro1Role.Gem && k.Spyro1.Role == Spyro2Spyro1Role.Gem) || (k.Spyro1.Class == k1.Class && k.SourceLevel == source));
            if (existing is null)
            {
                while (nextClass <= LastClass && (registered.Contains(nextClass) || handled.Contains(nextClass) || spawnHandled.Contains(nextClass))) nextClass++;
                if (nextClass > LastClass) throw new InvalidDataException($"{dest} has room for {LastClass - FirstClass + 1} kinds of objects from Spyro the Dragon; bring fewer kinds.");
                existing = new Kind { Spyro1 = k1, SourceLevel = source, Class = nextClass++ };
                existing.Host = HostFor(level, k1.Role, Load);
                if (existing.Host is null && k1.Role is not (Spyro2Spyro1Role.Prop or Spyro2Spyro1Role.Statue))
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
            Dependencies(a, cls, why);
            code[cls] = a;
            NeedModel(a, cls);
        }
        void Dependencies(Spyro2SourceLevel a, int cls, string why)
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
        List<Spyro2CodeSource> pieces = [.. plan.Select(p => new Spyro2CodeSource(p.Level.Level.Index == level.Index ? releaseOverlay : p.Level.Overlay, p.Update, p.Spawn))];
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
            // Chain: the level's update runs the copies other edits brought first (when there are any), then these.
            if (pieces.Any(p => p.UpdateClasses.Count > 0) && prior?.Code is { Copies.Count: > 0 } before && before.Copies.Select((c, i) => (c, i)).Where(x => before.Sources[x.i].Classes.Any(cls => x.c.Source.Update.Cases.ContainsKey(cls))).ToList() is { Count: > 0 } updates)
            {
                Put(newOverlay, releaseOverlay.UpdateReturn, Word(overlay, releaseOverlay.UpdateReturn));
                var last = updates[^1].c;
                uint ret = last.Map[last.Source.UpdateReturn];
                if (Word(newOverlay, ret) != UniversalMips.JrRa) throw new InvalidDataException($"{dest}'s program is not laid out as the editor left it.");
                var first = bundle.Copies[pieces.FindIndex(p => p.UpdateClasses.Count > 0)];
                Put(newOverlay, ret, UniversalMips.EncodeJ(2, first.Map[first.Source.Update.Function]));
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
        var space = new Spyro2TextureSpace(vram);
        foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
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
        var fade = Spyro2PaletteStacks.Read(vram, levelModels);
        int halfwords = 0, palettes = 0;

        // Sounds: copied for models from other levels (their slots name that level's sounds).
        var b = Spyro2SoundTable.Read(sub1, sub0, dest);
        var bank = new List<byte>(sub0.AsSpan(Spyro2LevelData.VramBytes).ToArray());
        List<byte[]> newDescriptors = [];
        Dictionary<(int, int), int> soundMap = [];
        int AddSound(Spyro2SourceLevel a, int id, string what)
        {
            if (a.Level.Index == level.Index) return id;
            if (soundMap.TryGetValue((a.Level.Index, id), out int have)) return have;
            byte[] sample = a.Sounds.Sample(id), d = a.Sounds.Descriptor(id);
            int index = b.Count + newDescriptors.Count;
            if (index >= 255) throw new InvalidDataException($"{dest} has no room left for more sounds: the game numbers a level's sounds in one byte (255).");
            if (bank.Count + sample.Length > Spyro2SoundTable.MaxBankBytes)
                throw new InvalidDataException($"{what} can't come into {dest}: {dest} has no sound memory left for its sounds.");
            W32(d, 0, bank.Count);
            bank.AddRange(sample);
            while (bank.Count % 16 != 0) bank.Add(0);
            newDescriptors.Add(d);
            soundMap[(a.Level.Index, id)] = index;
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

        // Models: each kind's converted model, then the Spyro 2 models its code needs.
        var added = new List<(int Class, byte[] Bytes)>();
        foreach (var k in kinds)
        {
            string what = $"The {k.Spyro1.Name}";
            var (package, sourceVram) = spyro1(k.Spyro1.Role == Spyro2Spyro1Role.Gem ? 0x53 : k.Spyro1.Class, k.SourceLevel);
            Spyro1Model s1;
            try { s1 = Spyro1Models.Read(package); }
            catch (InvalidDataException e) { throw new InvalidDataException($"{what} can't come into {dest}: {e.Message}", e); }
            Spyro2SourceLevel? host = k.Host is { } h ? Load(h.Level) : null;
            var hostModel = host?.Model(k.Host!.Class)?.Bytes;
            var spec = Spyro2Spyro1Convert.Spec(s1, sourceVram, space, vram, fade, k.Spyro1, hostModel, steps, what, dest, out var map, out int texels, out int pals);
            halfwords += texels; palettes += pals;
            if (host is not null && hostModel is not null && I32(hostModel, 0) > 0) spec = spec with { SoundSlots = Slots(host, spec.SoundSlots, what) };
            k.Model = Spyro2ModelWriter.Write(spec, steps);
            k.Animations = map;
            added.Add((k.Class, k.Model));
        }
        foreach (var (cls, a) in models.OrderBy(kv => kv.Key))
        {
            var bytes = (byte[])a.Model(cls)!.Value.Bytes.Clone();
            string what = $"The {Name(cls)} from {a.Level.Name}";
            var (h, p) = CopyPictures(a, bytes, space, vram, what, dest);
            halfwords += h; palettes += p;
            var (soundAt, soundCount) = Spyro2ModelFaces.SoundSlots(bytes);
            for (int i = 0; i < soundCount; i++) if (bytes[soundAt + i] != 0xFF) bytes[soundAt + i] = (byte)AddSound(a, bytes[soundAt + i], what);
            added.Add((cls, bytes));
        }
        int endSlot = regs.FindIndex(r => r.Slot > 0 && r.Class == 0);
        if (regs.Count + added.Count > Spyro2ObjectImport.Registrations)
            throw new InvalidDataException($"{dest} has no room for more kinds of objects: the game lists at most {Spyro2ObjectImport.Registrations - 2} object models per level and {dest} already has {endSlot - 1} (these need {added.Count} more).");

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
        byte[] newSub0 = [.. vram, .. bank];

        // Sub-file 3: records (a copy of the host's placed object, or a plain prop record) and their settings.
        int objectsBefore = Spyro2LogicFile.Parse(sub3, dest).ObjectCount;
        var foreign = new List<(byte[] Record, byte[]? Data, int Start, List<(int Word, int Target)> Inner)>();
        int gems = 0, index = objectsBefore;
        foreach (var o in edits.Objects)
        {
            var k = kindOf[o.Id];
            string what = $"The {k.Spyro1.Name}";
            byte[] r; byte[]? settings = null; int start = 0; List<(int, int)> inner = [];
            if (k.Host is { } h)
            {
                var a = Load(h.Level);
                byte[] template = a.Records[h.Template];
                r = (byte[])template.Clone();
                settings = Spyro2ObjectImport.OwnData(a, template, what, dest, out inner, out start);
                var (x0, y0, z0) = Spyro2LevelWriter.World(o.Position, what);
                if (settings is not null) Spyro2ObjectImport.MoveCoordinates(settings, inner, (I32(template, 0x0C), I32(template, 0x10), I32(template, 0x14)), (x0, y0, z0));
                if (k.Spyro1.Role == Spyro2Spyro1Role.Talker && settings is not null)
                    settings = Words(settings, inner, Spyro2Spyro1Catalog.DragonName, Spyro2Spyro1Catalog.DragonWords, what, dest);
            }
            else r = PropRecord();
            var (x, y, z) = Spyro2LevelWriter.World(o.Position, what);
            W32(r, 0x0C, x); W32(r, 0x10, y); W32(r, 0x14, z);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)k.Class);
            r[0x46] = (byte)Spyro2Edits.CheckHeading(o.Heading);
            if (r[0x48] == Spyro2LevelWriter.RemovedState) r[0x48] = 0;
            r[0x43] = 0xFF;
            // The animation fields start on the converted model's first animation (the gem's colour is set by its code).
            r[0x3C] = 0; r[0x3D] = 0; r[0x3E] = 0; r[0x3F] = 0; r[0x40] = 0;
            int? value = Spyro2Spyro1Catalog.HoldsGems(k.Spyro1.Role) ? Spyro2Spyro1Catalog.Gems(o) : o.GemValue;
            if (value is { } v)
            {
                if (!Spyro2Spyro1Catalog.HoldsGems(k.Spyro1.Role)) throw new InvalidDataException($"{what} is not a gem and holds no gems, so it has no gem value.");
                r[0x50] = (byte)Spyro2Edits.CheckGemValue(v);
            }
            if (r[0x3B] == PersistCollected && index > Spyro2LevelWriter.MaxGemObjectIndex)
                throw new InvalidDataException($"{what} cannot be added: {dest} already numbers its objects up to {index - 1}, and the game remembers collected gems and gem holders only among a level's first {Spyro2LevelWriter.MaxGemObjectIndex + 1} objects.");
            if (index >= 256)
                throw new InvalidDataException($"{what} cannot be added: it would be object {index}, and the game keeps track of defeated objects only among a level's first 256.");
            if (Spyro2Spyro1Catalog.HoldsGems(k.Spyro1.Role) && r[0x50] is 1 or 2 or 5 or 10 or 25) gems += r[0x50];
            foreign.Add((r, settings, start, inner));
            index++;
        }
        byte[] newSub3 = Spyro2ObjectImport.AppendObjects(sub3, foreign, dest);
        int dataBytes = foreign.Sum(f => (f.Data?.Length ?? 0) + Spyro2Object.RecordBytes);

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

        int growth = (newOverlay.Length - overlay.Length) + (Spyro2Memory.Kept(newSub1) - sub1Kept) + (Spyro2Memory.Kept(newSub2.ToArray()) - sub2Kept)
            + (Spyro2LogicFile.Parse(newSub3, dest).MemoryBytes(demo: true) - Spyro2LogicFile.Parse(sub3, dest).MemoryBytes(demo: true));
        if (growth > memoryRoom - Spyro2LevelWriter.MemoryMargin)
            throw new InvalidDataException($"{dest} has no memory left for the objects from Spyro the Dragon: they need {growth:N0} more bytes and the level leaves {Math.Max(0, memoryRoom - Spyro2LevelWriter.MemoryMargin):N0} free below the game's drawing buffers. Bring fewer objects or fewer kinds of objects (creatures cost the most).");

        var report = new Spyro2Spyro1Report(level, edits.Objects.Count,
            [.. kinds.Select(k => new Spyro2Spyro1Placed(k.Spyro1.Class, k.SourceLevel, k.Spyro1.Role, k.Class, k.Host?.Class ?? 0, k.Host?.Level.Name ?? "", k.Model.Length, k.Animations) { ClassTests = k.ClassTests })],
            [.. bundle.Sources.Select(s => s.Level.Name).Distinct()], halfwords, palettes, newOverlay.Length - overlay.Length, modelBytes, dataBytes, growth, gems, warnings.Distinct().ToList())
        { Code = bundle };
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
    private static (int Halfwords, int Palettes) CopyPictures(Spyro2SourceLevel a, byte[] bytes, Spyro2TextureSpace space, byte[] vram, string what, string dest)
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
            if (Spyro2ObjectImport.Same(space, avram, sx, sy, w, h)) spot = (sx, sy);
            else
            {
                var found = space.Find(w, h, depth switch { 4 => 64, 8 => 128, _ => 256 }, 1)
                    ?? throw new InvalidDataException($"{what} can't come into {dest}: {dest}'s texture memory has no room left for its pictures ({w} x {h} needed).");
                spot = found;
                space.Copy(avram, sx, sy, spot.X, spot.Y, w, h);
                halfwords += w * h;
            }
            int newPageX = spot.X / 64 * 64, newPageY = spot.Y / 256 * 256;
            int du = (spot.X - newPageX) * div - umin, dv = spot.Y - newPageY - vmin;
            foreach (var f in group)
            {
                bytes[f.Offset + 6] = (byte)((f.Page & 0xE0) | ((newPageX + 512) / 64 & 15) | (newPageY / 256 << 4));
                int[] uOff = [0, 4, 8, 10], vOff = [1, 5, 9, 11];
                for (int k = 0; k < 4; k++) { bytes[f.Offset + uOff[k]] = (byte)(f.U[k] + du); bytes[f.Offset + vOff[k]] = (byte)(f.V[k] + dv); }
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
