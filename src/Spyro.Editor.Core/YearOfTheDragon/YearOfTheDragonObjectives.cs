using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Spyro the Dragon's dragons and Spyro 2's orbs as Spyro: Year of the Dragon collectibles.
/// <para>In a level each is an object of another game (<see cref="YotdForeignObject"/>, role <see cref="YotdForeignRole.Objective"/>)
/// with its own game's model converted (the crystal dragon statue from the Spyro the Dragon disc; Glimmer's orb from the Spyro 2
/// disc, at its own size, green and gold, bouncing and turning where it stands as Spyro 2's do: <see cref="Objectives.Spyro2OrbLook"/>) and a class of its own in the level. What it does is the
/// editor's code (<see cref="YearOfTheDragonObjectiveCode"/>): Spyro touches it, it bursts into a gem's sparkles and is
/// counted. Whether it was collected is one of the 256 bits the game keeps (and saves) for each level's gems
/// (<see cref="YotdObjectivePlaced.Bit"/>, kept in its record's +0x50): one no object of the level remembers itself with
/// (<see cref="AssignBits"/>). The Atlas counts them: a level's page and the contents page show the kinds present
/// ("Dragons f/p  Orbs f/p") and both percentages count each as one of the game's eggs.</para>
/// <para>Percentages (<see cref="Percent"/>): Year of the Dragon's own formula counts a gem 1 and an egg 100 (0x80038B68 for a
/// level; the Atlas's contents page for the game) over the gems and eggs of every level but the Super Bonus Round: that is
/// 100%; what the Super Bonus Round holds (5,000 gems, its egg) is the game's bonus above 100% (117% with everything). Its
/// skill points are a list of their own and count toward no percentage. Dragons and orbs weigh 100 each, as an egg, and are
/// part of the 100% wherever they are: with every dragon and orb found as well the game shows 100% plus its bonus, and a game
/// with none shows exactly what the release shows.</para></summary>
public static class YearOfTheDragonObjectives
{
    public const string DragonName = "Dragon (Spyro the Dragon, to free)", OrbName = "Orb (Spyro 2)";
    public const string DragonNote = "A crystal dragon from Spyro the Dragon. Spyro touches it to free the dragon. The rescue is counted right away. The original Artisans dialogue plays when the level and disc have room. The Atlas shows the dragons of each level (on its page) and of the whole game (on the contents page), each counts toward the percentages as an egg does, and the game's save remembers it.";
    public const string OrbNote = "An orb from Spyro 2: Ripto's Rage!, green and gold, bouncing and turning as in Spyro 2. When Spyro touches it, it bursts into sparkles and is counted: the Atlas shows the orbs of each level (on its page) and of the whole game (on the contents page), each counts toward the percentages as an egg does, and the game's save remembers it.";
    /// <summary>How much larger than Spyro 2 draws it the orb is (1: Spyro 2's own size, 314 units across; it was drawn twice
    /// that until 2026-11-29, larger than Spyro), and how high its middle is over where it is put at the bottom of its bounce
    /// (<see cref="Objectives.Spyro2OrbLook.Centre"/>: its foot touches the ground there, as Spyro 2's orbs land).</summary>
    public const int OrbScale = 1, OrbCentre = Objectives.Spyro2OrbLook.Centre;
    /// <summary>Most of each in one level (Random objects deals at most this many).</summary>
    public const int MaxPerLevel = 10;

    public static readonly YotdForeignKind Dragon = new("dragon", DragonName, YotdForeignGame.SpyroTheDragon, YotdForeignRole.Objective, 0x0FA, "", DragonNote);
    public static readonly YotdForeignKind Orb = new("orb", OrbName, YotdForeignGame.Spyro2, YotdForeignRole.Objective, 113, "Glimmer", OrbNote);
    public static IReadOnlyList<YotdForeignKind> Kinds { get; } = [Dragon, Orb];

    public static YotdForeignKind KindFor(YotdObjectiveKind kind) => kind == YotdObjectiveKind.Dragon ? Dragon : Orb;
    /// <summary>The objective kind an edits key stands for (null: not an objective).</summary>
    public static YotdObjectiveKind? KindOf(string key) =>
        key == Dragon.Key ? YotdObjectiveKind.Dragon : key == Orb.Key ? YotdObjectiveKind.Orb : null;
    public static bool IsObjective(string key) => KindOf(key) is not null;
    public static string NameOf(YotdObjectiveKind kind) => kind == YotdObjectiveKind.Dragon ? DragonName : OrbName;
    public static ObjectiveKindInfo Ledger(YotdObjectiveKind kind) => kind == YotdObjectiveKind.Dragon ? ObjectiveLedger.Dragon : ObjectiveLedger.Orb;

    /// <summary>Year of the Dragon's own kinds for its percentages (<see cref="Percent"/>): its gems and eggs in every level but the
    /// Super Bonus Round, and that level's gems and eggs (the game's bonus above 100%).</summary>
    public static readonly ObjectiveKindInfo Gems = ObjectiveLedger.Gem, Eggs = ObjectiveLedger.YotdEgg;
    public static readonly ObjectiveKindInfo BonusGems = new("yotd-bonus-gem", "Super Bonus Round treasure", "Spyro: Year of the Dragon", Bonus: true);
    public static readonly ObjectiveKindInfo BonusEggs = new("yotd-bonus-egg", "Super Bonus Round eggs", "Spyro: Year of the Dragon", Bonus: true);
    /// <summary>The level whose gems and eggs are the game's bonus (the Super Bonus Round).</summary>
    public const int BonusLevel = 36;

    /// <summary>Year of the Dragon's weights per item: a gem 1, an egg 100 (its own formula); a dragon and an orb 100, as an egg.</summary>
    public static int Weight(ObjectiveKindInfo kind) => kind.Id is "gem" or "yotd-bonus-gem" ? 1 : 100;

    /// <summary>The Atlas's percentage as the game works it out (the contents page for a whole game, a level's page for one
    /// level): found x 100 / core total with every kind's <see cref="Weight"/>, the bonus kinds counted in found only; at
    /// least 1 once anything is found. Exactly the game's when no dragon or orb is present.</summary>
    public static int Percent(IEnumerable<ObjectiveCount> counts)
    {
        long found = 0, core = 0;
        foreach (var c in counts)
        {
            if (c.Total < 0 || c.Found < 0 || c.Found > c.Total) throw new ArgumentException($"{c.Kind.Name}: {c.Found} of {c.Total}.");
            found += (long)Weight(c.Kind) * c.Found;
            if (!c.Kind.Bonus) core += (long)Weight(c.Kind) * c.Total;
        }
        if (core == 0) return 0;
        int pct = (int)(found * 100 / core);
        return pct == 0 && found > 0 ? 1 : pct;
    }

    /// <summary>The release game's counts (from the executable's tables: gem hundreds at 0x80067034, eggs at 0x8006705C), with
    /// <paramref name="dragons"/> and <paramref name="orbs"/> placed and the given numbers found.</summary>
    public static IReadOnlyList<ObjectiveCount> GameCounts(byte[] exe, int gemsFound, int eggsFound, int bonusGemsFound, int bonusEggsFound,
        (int Found, int Total) dragons, (int Found, int Total) orbs)
    {
        int gems = 0, eggs = 0;
        for (int l = 0; l < YearOfTheDragonLevels.Count; l++)
            if (l != BonusLevel) { gems += 100 * exe[GemTable + l]; eggs += exe[EggTable + l]; }
        return
        [
            new(Gems, gemsFound, gems), new(Eggs, eggsFound, eggs),
            new(BonusGems, bonusGemsFound, 100 * exe[GemTable + BonusLevel]), new(BonusEggs, bonusEggsFound, exe[EggTable + BonusLevel]),
            new(ObjectiveLedger.Dragon, dragons.Found, dragons.Total), new(ObjectiveLedger.Orb, orbs.Found, orbs.Total),
        ];
    }

    /// <summary>File offsets of the executable's per-level gem hundreds and egg counts.</summary>
    public const int GemTable = 0x57834, EggTable = 0x5785C;

    // -----------------------------------------------------------------------------------------------------------------
    // Edits.

    /// <summary>Adds a dragon or an orb to an area's edits (the main area: other games' objects come into main areas).</summary>
    public static YotdForeignObject Add(YotdAreaEdits edits, YotdObjectiveKind kind, Primitives.Vector3f position, int heading = 0) =>
        edits.AddForeign(KindFor(kind).Key, position, heading);

    /// <summary>The dragons and orbs of one level's edits.</summary>
    public static (int Dragons, int Orbs) In(IEnumerable<YotdAreaEdits> levelEdits)
    {
        int d = 0, o = 0;
        foreach (var e in levelEdits)
            foreach (var f in e.Foreign)
            {
                if (f.Kind == Dragon.Key) d++;
                else if (f.Kind == Orb.Key) o++;
            }
        return (d, o);
    }

    /// <summary>The dragons and orbs of the whole game's edits.</summary>
    public static (int Dragons, int Orbs) In(YotdEdits edits) => In(edits.Areas);

    /// <summary>Takes every dragon and orb out of a level's edits (Random objects deals them again); how many went.</summary>
    public static int Clear(IEnumerable<YotdAreaEdits> levelEdits) => levelEdits.Sum(e => e.Foreign.RemoveAll(f => IsObjective(f.Kind)));

    /// <summary>The number of generated objectives of each kind in an area's edits.</summary>
    public static (int Dragons, int Orbs) RandomIn(YotdAreaEdits area) =>
        (area.Foreign.Count(f => f.Random == true && f.Kind == Dragon.Key),
         area.Foreign.Count(f => f.Random == true && f.Kind == Orb.Key));

    /// <summary>Removes generated objectives. Existing projects without the random flag retain their objectives.</summary>
    public static int ClearRandom(YotdAreaEdits area) =>
        area.Foreign.RemoveAll(f => f.Random == true && IsObjective(f.Kind));

    /// <summary>Editor units kept between two dragons or orbs Random objects puts down, and from Spyro's start.</summary>
    public const float Spacing = 260, StartClear = 300;

    /// <summary>Random objects' dragons and orbs for a main area: the previously generated ones taken out, then <paramref name="dragons"/> and
    /// <paramref name="orbs"/> put by <paramref name="seed"/> on plain level floor Spyro walks to from his start (the farther
    /// two thirds of his walk first), apart from each other and from the level's objects. Returns how many were put down (fewer
    /// when the floor has no more room).</summary>
    public static int Spread(YotdAreaEdits main, YearOfTheDragonAreaData data, int dragons, int orbs, long seed, float fallHeight = 0,
        bool replaceExisting = true)
    {
        if (main.Area != 0 || main.Level != data.Level.Index) throw new ArgumentException("Dragons and orbs go into a level's main area.", nameof(main));
        if (replaceExisting) ClearRandom(main);
        if (dragons + orbs <= 0) return 0;
        var floor = YearOfTheDragonRandomObjects.FloorOf(data, fallHeight > 0 ? fallHeight + YearOfTheDragonRandomObjects.FallClearance : float.MinValue);
        var start = main.Start?.Position ?? data.Start;
        var survey = floor.Survey(start, requireReturn: true);
        var open = survey.Order.Where(c => floor.Openness(c, 1) >= 1 && !floor.NearDoorway(floor.Point(c), 96)).ToList();
        var progress = open.ToDictionary(floor.Point, survey.Depth);
        var far = open.Where(c => survey.Walk[c] >= survey.Far / 3).ToList();
        var near = open.Where(c => survey.Walk[c] < survey.Far / 3).ToList();
        var rnd = new Random(unchecked((int)(seed ^ (seed >> 32) ^ 0x4F524253)));
        List<Primitives.Vector3f> Shuffled(List<Spyro2.Spyro2ScatterFloor.Place> cells) =>
            [.. cells.OrderBy(_ => rnd.Next()).Select(floor.Point).OrderByDescending(p => RewardLandmarks.Proximity(main.NewGround?.RewardSites, p))];
        var candidates = Shuffled(far).Concat(Shuffled(near))
            .Where(p => !YearOfTheDragonSubDoorways.InApproach(main.NewGround?.SubDoors, p, 96)).ToList();
        List<Primitives.Vector3f> taken = [start, .. main.Foreign.Select(f => f.Position), .. YearOfTheDragonTasks.Places(main.NewGround)];
        var standing = data.Objects.Where(o => main.Find(o.Index)?.Removed != true).ToList();
        var own = standing.Select(o => main.Find(o.Index)?.Position ?? o.Position).Concat(main.Added.Select(o => o.Position)).ToList();
        // A native egg on a ledge is its own reward beat. Give imported rescues
        // and orbs the same breathing room as the rewards they add to the route.
        var eggs = standing.Where(o => YearOfTheDragonClasses.Find(o.Class).Kind == "egg")
            .Select(o => main.Find(o.Index)?.Position ?? o.Position)
            .Concat(YearOfTheDragonEverythingNew.TaskEggsOf(data.Level, main.NewGround).Select(e => e.At))
            .ToList();
        static float Flat(Primitives.Vector3f a, Primitives.Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        // The full-size statue and its camera need room away from set dressing and actors.
        // The close view may start before the speaker has room to move.
        var cameraActors = standing.Where(o => YearOfTheDragonNewGroundObjects.Role(o) is "enemy" or "character" or "other")
            .Select(o => main.Find(o.Index)?.Position ?? o.Position)
            .Concat(main.Foreign.Where(f => YearOfTheDragonForeign.Find(f.Kind)?.Role == YotdForeignRole.Enemy).Select(f => f.Position))
            .Concat(YearOfTheDragonTasks.Places(main.NewGround))
            .ToList();
        var rescueSites = candidates.Select(p => (At: p, Room: floor.Nearest(p) is { } place ? floor.Openness(place, 8) : 0))
            .Where(p => p.Room >= 2)
            .OrderBy(p => cameraActors.Count(a => MathF.Abs(p.At.Z - a.Z) < 160 && Flat(p.At, a) < 256))
            .ThenByDescending(p => RewardLandmarks.StageRoom(p.At, (x, y) =>
                floor.Floors(x, y).Any(f => !f.Steep && MathF.Abs(f.Z - p.At.Z) <= 26)))
            .ThenByDescending(p => p.Room)
            .ThenBy(p => cameraActors.Count(a => MathF.Abs(p.At.Z - a.Z) < 160 && Flat(p.At, a) < 500))
            .Select(p => p.At).ToList();
        // Some native sub-area portals pause the disc stream in an enlarged return box.
        // Prefer a spot where Spyro can also approach the statue outside that box.
        var doors = main.NewGround?.SubDoors ?? [];
        var lanes = YearOfTheDragonThiefChase.Lanes(main.NewGround?.ThiefChases);
        var dragonSites = rescueSites.Concat(candidates)
            .OrderBy(p => doors.Any(row => YearOfTheDragonSubDoorways.NearMusicPause(row, p, 96))).ToList();
        var kinds = Enumerable.Repeat(YotdObjectiveKind.Dragon, Math.Max(0, dragons)).Concat(Enumerable.Repeat(YotdObjectiveKind.Orb, Math.Max(0, orbs))).OrderBy(_ => rnd.Next()).ToList();
        int put = 0;
        foreach (var kind in kinds)
        {
            var sites = kind == YotdObjectiveKind.Dragon ? dragonSites : candidates;
            // Spread multiple events along the walk. Keep the best camera and landmark
            // candidates in the target stretch before falling back to the rest of the map.
            double target = 0.32 + 0.64 * (put + 0.5) / kinds.Count;
            Primitives.Vector3f? spot = null;
            // Keep the pickup approach clear. Gems under a rescue can put a floating value
            // across the speaker's face. Relax this only on a crowded or narrow stretch.
            int clearance = kind == YotdObjectiveKind.Dragon ? 192 : 120;
            foreach (var (spacing, band, radius) in new[] { (Spacing, 0.17, clearance), (Spacing, 0.17, 96),
                (Spacing, 1.0, clearance), (Spacing, 1.0, 96), (Spacing / 2, 1.0, 60) })
            {
                spot = sites.Where(p => Math.Abs(progress[p] - target) <= band && Flat(p, start) >= StartClear && taken.All(t => Flat(p, t) >= spacing)
                    && eggs.All(e => MathF.Abs(p.Z - e.Z) >= 160 || Flat(p, e) >= spacing)
                    && lanes.Clear(p, kind == YotdObjectiveKind.Dragon ? 240 : 160)
                    && own.All(o => Flat(p, o) >= radius)).Select(p => (Primitives.Vector3f?)p).FirstOrDefault();
                if (spot != null) break;
            }
            if (spot is not { } at) break;
            taken.Add(at);
            var heading = kind == YotdObjectiveKind.Dragon
                ? Spyro2.Spyro2Scatter.Facing(at, survey.Approach(at)) : rnd.Next(0, 256);
            Add(main, kind, at, heading).Random = true;
            put++;
        }
        return put;
    }

    /// <summary>How Random Game deals a whole game's dragons and orbs over its levels: each level in turn (in a seeded order)
    /// takes one more until all are dealt, at most <see cref="MaxPerLevel"/> of each in a level.</summary>
    public static IReadOnlyDictionary<int, (int Dragons, int Orbs)> Deal(IReadOnlyList<int> levels, int dragons, int orbs, long seed)
    {
        Dictionary<int, (int Dragons, int Orbs)> result = levels.Distinct().ToDictionary(l => l, _ => (0, 0));
        if (result.Count == 0) return result;
        var rnd = new Random(unchecked((int)(seed ^ (seed >> 32) ^ 0x44454C41)));
        var order = result.Keys.OrderBy(_ => rnd.Next()).ToList();
        int k = 0;
        for (int i = 0; i < dragons && i < order.Count * MaxPerLevel; i++, k++) { int l = order[k % order.Count]; result[l] = (result[l].Dragons + 1, result[l].Orbs); }
        for (int i = 0; i < orbs && i < order.Count * MaxPerLevel; i++, k++) { int l = order[k % order.Count]; result[l] = (result[l].Dragons, result[l].Orbs + 1); }
        return result;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Models.

    /// <summary>The orb <see cref="OrbScale"/> times Spyro 2's size, its middle raised <see cref="OrbCentre"/> above its origin
    /// (the models' z points down; the code bounces it from there: <see cref="Objectives.Spyro2OrbLook"/>).</summary>
    internal static Spyro2.Spyro1Model Lift(Spyro2.Spyro1Model m)
    {
        var all = m.Animations[0].Frames.SelectMany(f => f).Select(v => v.Z).DefaultIfEmpty(0).ToList();
        int middle = OrbScale * (all.Min() + all.Max()) / 2;
        int lift = middle + OrbCentre;
        return m with
        {
            Animations = [.. m.Animations.Select(a => a with { Frames = [.. a.Frames.Select(f => f.Select(v => (OrbScale * v.X, OrbScale * v.Y, OrbScale * v.Z - lift)).ToArray())] })],
        };
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Bits.

    /// <summary>The bits (0-255) a level's own objects use: in each area every record the loader remembers (+0x3B 0x7D or
    /// 0x7E, or 1-32) whose number is below 256 takes the area's first bit (its object file's header word at +0x10) plus its
    /// number (0x8002C260 / 0x8002C354).</summary>
    public static HashSet<int> UsedBits(YearOfTheDragonLevel level, byte[] entry)
    {
        HashSet<int> used = [];
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        foreach (var area in YearOfTheDragonAreas.Of(level))
        {
            var (offset, size) = subs[area.LogicSubfile];
            if (size < YearOfTheDragonAreaData.LogicHeaderBytes) continue;
            byte[] logic = entry.AsSpan(offset, size).ToArray();
            int first = BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(0x10));
            var file = YearOfTheDragonLogicFile.Parse(logic, area.Name);
            var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
            for (int i = 0; i < Math.Min(file.ObjectCount, 256); i++)
            {
                byte remembered = logic[at + 8 + i * YotdAreaObject.RecordBytes + 0x3B];
                if (remembered is 0x7D or 0x7E or (>= 1 and <= 32))
                {
                    int bit = first + i;
                    if (bit is >= 0 and < 256) used.Add(bit);
                }
            }
        }
        return used;
    }

    /// <summary>The written level with each of its dragons and orbs (the main area's records of <paramref name="classes"/>)
    /// given a bit no object of the level uses (from 255 down), kept in its record's +0x50; and the objectives as placed.</summary>
    public static (byte[] Entry, List<YotdObjectivePlaced> Placed) AssignBits(YearOfTheDragonLevel level, byte[] entry, IReadOnlyDictionary<YotdObjectiveKind, int> classes)
    {
        if (classes.Count == 0) return (entry, []);
        var used = UsedBits(level, entry);
        byte[] result = (byte[])entry.Clone();
        var subs = YearOfTheDragonAreaData.Subfiles(result, level.Name);
        var (offset, size) = subs[3];
        byte[] logic = result.AsSpan(offset, size).ToArray();
        var file = YearOfTheDragonLogicFile.Parse(logic, level.Name);
        var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var byClass = classes.ToDictionary(kv => kv.Value, kv => kv.Key);
        List<YotdObjectivePlaced> placed = [];
        int next = 255;
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int r = offset + at + 8 + i * YotdAreaObject.RecordBytes;
            int cls = BinaryPrimitives.ReadUInt16LittleEndian(result.AsSpan(r + 0x36));
            if (!byClass.TryGetValue(cls, out var kind) || result[r + 0x48] == YearOfTheDragonLevelWriter.RemovedState) continue;
            while (next >= 0 && used.Contains(next)) next--;
            if (next < 0) throw new InvalidDataException($"{level.Name} has no spare bit left to remember another {NameOf(kind).ToLowerInvariant()} (each needs one of the level's 256): bring fewer.");
            result[r + 0x50] = (byte)next;
            // An orb's yaw byte marked fresh: its first update takes where it was put as the bottom of its bounce.
            if (kind == YotdObjectiveKind.Orb) result[r + Objectives.Spyro2OrbLook.StateOffset] = 0;
            placed.Add(new(level.Index, next, kind));
            used.Add(next--);
        }
        return (result, placed);
    }

    // -----------------------------------------------------------------------------------------------------------------
    // The game.

    /// <summary>What the objectives' code adds to a built game: every level's overlay with the program and the Atlas with
    /// its hooks, by WAD entry; refuses a level left without the memory for it. <paramref name="replaced"/>: the entries the
    /// levels' edits rewrote (their dragons and orbs given bits by <see cref="AssignBits"/>); <paramref name="classes"/>: per
    /// level, its dragon and orb classes; <paramref name="spyro2"/>: the disc the orb counter's pictures are drawn from (none:
    /// no counter).</summary>
    public static Dictionary<int, byte[]> GameCode(YearOfTheDragonDisc disc, IReadOnlyDictionary<int, byte[]> replaced,
        IReadOnlyList<YotdObjectivePlaced> placed, IReadOnlyDictionary<int, IReadOnlyDictionary<YotdObjectiveKind, int>> classes, int? extraHomeSource = null,
        UniversalSourceLibrary? rescueSource = null, bool allowCompactHud = true, Spyro2.Spyro2Disc? spyro2 = null)
    {
        Dictionary<int, byte[]> result = [];
        if (placed.Count == 0) return result;
        if (YearOfTheDragonObjectiveCode.Refusal(placed) is { } why) throw new InvalidDataException(why);
        byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
        int block = YearOfTheDragonObjectiveCode.BlockBytes(placed);
        bool hasRescue = placed.Any(p => p.Kind == YotdObjectiveKind.Dragon);
        bool compactActorSpace = hasRescue && YearOfTheDragonObjectiveCode.CompactActorOffset(placed) != 0;
        int meshSpace = compactActorSpace ? YearOfTheDragonObjectiveCode.CompactMeshSpace(placed) : 0;
        uint[]? vertexSteps = null;
        string? caption = hasRescue ? DragonRescueCaption.ForSource(rescueSource) : null;
        bool hasDialogue = hasRescue && DragonRescueDialogue.ForSource(rescueSource) != null;
        byte[]? counterArt = hasDialogue ? DragonRescueCounter.ForSource(rescueSource, singlePacket: true) : null;
        byte[]? rescueHud = allowCompactHud ? YearOfTheDragonCompactRescueHud.WithHud(exe, shared, caption, counterArt) : null;
        var dragonUpdates = new List<(int Entry, int At)>();
        var withSector = new Dictionary<int, Func<byte[]>>();
        bool hasOrb = placed.Any(p => p.Kind == YotdObjectiveKind.Orb);
        bool supportsOrbTrails = hasOrb && YearOfTheDragonOrbTrails.Supports(exe);
        bool supportsOrbHud = hasOrb && spyro2 != null && YearOfTheDragonOrbHud.Supports(exe) && !disc.HasWadEntry(YearOfTheDragonOrbHud.PicturesEntry);
        foreach (var level in YearOfTheDragonLevels.Read(disc))
        {
            int overlayEntry = level.WadEntry + 1;
            byte[] overlay = replaced.TryGetValue(overlayEntry, out var o) ? o : disc.WadEntry(overlayEntry);
            byte[] entry = replaced.TryGetValue(level.WadEntry, out var e) ? e : YearOfTheDragonLevels.ReadEntry(disc, level);
            var own = classes.TryGetValue(level.Index, out var c) ? c : new Dictionary<YotdObjectiveKind, int>();
            int room = YearOfTheDragonMemory.Room(exe, shared, overlay.Length + block, level, entry);
            const int minimum = YearOfTheDragonLevelWriter.MemoryMargin;
            // The extra homeworld appends another sector to the same code. Leave room for its doorway first.
            int doorway = level.Index == extraHomeSource ? YearOfTheDragonObjectiveCode.Sector : 0;
            int packedTable = room < minimum + doorway && block > YearOfTheDragonObjectiveCode.Sector
                ? YearOfTheDragonObjectiveCode.PackedTableAt(overlay, placed.Count) : 0;
            if (packedTable != 0) room += block - YearOfTheDragonObjectiveCode.Sector;
            if (room < minimum)
                throw new InvalidDataException($"{level.Name} has no memory left for the dragons and orbs' code ({(packedTable == 0 ? block : YearOfTheDragonObjectiveCode.Sector):N0} bytes): take something out of {level.Name}, or bring fewer objects into it.");
            byte[] sceneOverlay = packedTable == 0 ? overlay : YearOfTheDragonObjectiveCode.WithPackedTable(overlay, placed, packedTable);
            int cameraRoom = room - minimum - doorway;
            bool hasOwnDragon = own.TryGetValue(YotdObjectiveKind.Dragon, out int dragonClass);
            bool hasDialogueMotion = false;
            byte? localDeparture = null;
            YearOfTheDragonAreaData? main = null;
            if (hasOwnDragon && hasDialogue)
            {
                main = YearOfTheDragonAreaData.Parse(YearOfTheDragonAreas.Of(level)[0], entry);
                if (main.FindModel(dragonClass) is { } model)
                {
                    var bytes = main.ModelBlock.AsSpan(model.Offset, model.Length);
                    hasDialogueMotion = DragonRescueAppearance.HasDialogueMotion(bytes);
                    localDeparture = DragonRescueDialogue.LocalDeparture(bytes);
                }
            }
            var scene = hasOwnDragon
                ? YearOfTheDragonRescueCamera.BestScene(sceneOverlay, cameraRoom, caption != null, hasDialogueMotion)
                : YearOfTheDragonRescueCamera.Scene.Pickup;
            bool voiced = scene == YearOfTheDragonRescueCamera.Scene.Speech;
            bool compactShots = scene == YearOfTheDragonRescueCamera.Scene.CompactShots;
            bool compactVoice = compactShots || scene == YearOfTheDragonRescueCamera.Scene.CompactSpeech;
            string? levelCaption = voiced || scene == YearOfTheDragonRescueCamera.Scene.Named ? caption : null;
            int cameraBytes = scene switch
            {
                YearOfTheDragonRescueCamera.Scene.Speech => YearOfTheDragonRescueCamera.VoicedBytes,
                YearOfTheDragonRescueCamera.Scene.CompactSpeech => YearOfTheDragonRescueCamera.CompactStorageBytes(sceneOverlay),
                YearOfTheDragonRescueCamera.Scene.CompactShots => YearOfTheDragonRescueCamera.CompactStorageBytes(sceneOverlay, shots: true),
                YearOfTheDragonRescueCamera.Scene.Named => YearOfTheDragonRescueCamera.CaptionBytes,
                YearOfTheDragonRescueCamera.Scene.Camera => YearOfTheDragonRescueCamera.BareStorageBytes(sceneOverlay),
                _ => 0,
            };
            bool compactHud = compactVoice && rescueHud != null
                && YearOfTheDragonRescueCamera.CompactStorageBytes(sceneOverlay, hud: true, shots: compactShots) == cameraBytes;
            if (compactHud) result[0] = rescueHud!;
            int orbRoom = cameraRoom - cameraBytes;
            bool hasOwnOrb = own.ContainsKey(YotdObjectiveKind.Orb);
            // Spyro 2's orb counter (the popup every pickup shows) comes before the pickup's gold streaks when a level has
            // room for only one of them, and may use most of the memory every level otherwise keeps spare: what a level leaves
            // free is known to the byte, and nothing else takes it afterwards.
            bool orbHud = supportsOrbHud && hasOwnOrb && orbRoom + minimum - YearOfTheDragonOrbHud.SpareBytes >= YearOfTheDragonOrbHud.StorageBytes;
            if (orbHud)
            {
                orbRoom -= YearOfTheDragonOrbHud.StorageBytes;
                if (!result.ContainsKey(YearOfTheDragonOrbHud.PicturesEntry))
                    result[YearOfTheDragonOrbHud.PicturesEntry] = Objectives.PickupPictures.ForOrbs(spyro2!);
            }
            bool orbTrails = supportsOrbTrails && hasOwnOrb && orbRoom >= YearOfTheDragonOrbTrails.Sector;
            if (orbTrails) orbRoom -= YearOfTheDragonOrbTrails.Sector;
            // The voiced block includes room for the departure. Reuse the original overlay's tail if available.
            bool departureTail = voiced && YearOfTheDragonRescueCamera.CanPlaceDepartureTail(sceneOverlay);
            byte[]? art = voiced && counterArt != null &&
                orbRoom >= YearOfTheDragonRescueCamera.VoicedStorage(!departureTail, counterArt, levelCaption, localDeparture) - cameraBytes
                ? counterArt : null;
            bool actorSight = compactShots && compactActorSpace && packedTable == 0 || voiced && orbRoom >= YearOfTheDragonRescueCamera.VoicedStorage(
                !departureTail, art, levelCaption, localDeparture, actorSight: true) - cameraBytes;
            byte[] bounds = compactShots && actorSight && main != null && meshSpace > 0
                ? YearOfTheDragonActorBounds.Build(main, vertexSteps ??= YearOfTheDragonModelPictures.ShiftTable(exe), meshSpace, dragonClass)
                : [];
            byte[] Added(bool standOffSector) => YearOfTheDragonObjectiveCode.AddToOverlay(overlay, level.Name, placed, own,
                rescueCamera: scene != YearOfTheDragonRescueCamera.Scene.Pickup, rescueCaption: levelCaption,
                voiced: voiced, orbTrails: orbTrails, orbHud: orbHud, departureEffects: voiced, counterArt: art,
                localDeparture: localDeparture, compactVoice: compactVoice, compactHud: compactHud, compactShots: compactShots,
                rescueActorSight: actorSight, packedTableAt: packedTable, actorBounds: bounds,
                standOff: true, needResidentStandOff: at => dragonUpdates.Add((overlayEntry, at)), standOffSector: standOffSector);
            result[overlayEntry] = Added(false);
            if (YearOfTheDragonMemory.Room(exe, shared, result[overlayEntry].Length + YearOfTheDragonObjectiveCode.Sector, level, entry) >= minimum + doorway)
                withSector[overlayEntry] = () => Added(true);
        }
        // Spyro stands off from the dragons he frees. A level whose own code has no space left for that uses the shared sector's;
        // where a compact rescue fills that one, it takes a sector more of its own memory, if it has it.
        if (result.ContainsKey(0) && allowCompactHud)
            foreach (int entry in dragonUpdates.Select(u => u.Entry).Where(withSector.ContainsKey).ToList())
            {
                dragonUpdates.RemoveAll(u => u.Entry == entry);
                result[entry] = withSector[entry]();
            }
        if (dragonUpdates.Count != 0 && allowCompactHud && !replaced.ContainsKey(0)
            && YearOfTheDragonCompactRescueHud.WithStandOff(exe, result.GetValueOrDefault(0) ?? shared) is { } standOff)
        {
            result[0] = standOff;
            foreach (var (entry, at) in dragonUpdates) YearOfTheDragonObjectiveCode.StandOffFirst(result[entry], at, YearOfTheDragonCompactRescueHud.StandOffAddress);
        }
        byte[] atlas = replaced.TryGetValue(YearOfTheDragonObjectiveCode.AtlasEntry, out var a) ? a : disc.WadEntry(YearOfTheDragonObjectiveCode.AtlasEntry);
        result[YearOfTheDragonObjectiveCode.AtlasEntry] = YearOfTheDragonObjectiveCode.PatchAtlas(atlas, block, GuidebookIcons.Block(
            hasRescue ? GuidebookIcons.Dragon(rescueSource) : null, hasOrb ? GuidebookIcons.Orb(spyro2) : null));
        return result;
    }

    /// <summary>A level's dragon and orb classes from what its objects of other games were given (<see cref="YotdForeignReport"/>).</summary>
    public static IReadOnlyDictionary<YotdObjectiveKind, int> ClassesOf(YotdForeignReport? report)
    {
        Dictionary<YotdObjectiveKind, int> result = [];
        foreach (var k in report?.Kinds ?? [])
            if (KindOf(k.Kind) is { } kind) result[kind] = k.Class;
        return result;
    }
}

/// <summary>Gathers a build's dragons and orbs level by level (<see cref="Level"/>, after each level is written), then gives the
/// code every level and the Atlas carry for them (<see cref="GameCode"/>).</summary>
public sealed class YotdObjectivesBuild
{
    private readonly List<YotdObjectivePlaced> _placed = [];
    private readonly Dictionary<int, IReadOnlyDictionary<YotdObjectiveKind, int>> _classes = [];
    private readonly Dictionary<int, byte[]> _written = [];

    public IReadOnlyList<YotdObjectivePlaced> Placed => _placed;

    /// <summary>A WAD entry as a later step rewrote it (the power-ups' program in a level's overlay, which goes before this
    /// program: the Atlas finds this one as the overlay's last block).</summary>
    public void Written(int entry, byte[] data) => _written[entry] = data;

    /// <summary>The level as written with its dragons and orbs given their bits (the same result when it has none).</summary>
    public YotdLevelWriteResult Level(YearOfTheDragonLevel level, YotdLevelWriteResult written)
    {
        var classes = YearOfTheDragonObjectives.ClassesOf(written.Foreign);
        var result = written;
        if (classes.Count > 0)
        {
            var (entry, placed) = YearOfTheDragonObjectives.AssignBits(level, written.Entry, classes);
            _placed.AddRange(placed);
            _classes[level.Index] = classes;
            result = written with { Entry = entry };
        }
        _written[level.WadEntry] = result.Entry;
        if (result.Overlay is { } overlay) _written[level.WadEntry + 1] = overlay;
        return result;
    }

    /// <summary>Every level's overlay with the program and the Atlas with its hooks, by WAD entry (none when the game holds no
    /// dragon or orb).</summary>
    public Dictionary<int, byte[]> GameCode(YearOfTheDragonDisc disc, int? extraHomeSource = null,
        UniversalSourceLibrary? rescueSource = null, bool allowCompactHud = true, Spyro2.Spyro2Disc? spyro2 = null) =>
        YearOfTheDragonObjectives.GameCode(disc, _written, _placed, _classes, extraHomeSource, rescueSource, allowCompactHud, spyro2);
}
