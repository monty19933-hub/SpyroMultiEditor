using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>One reward placed as a collectible on a level's new ground: the progression map's id of the orb or talisman
/// whose task needed the old ground, where it stands, and the kind of place (a dead end, a ledge, by enemies…).</summary>
public sealed record Spyro2PlacedReward(string Id, bool Talisman, int Bit, Vector3f At, string Where, int Stage = 0);

/// <summary>An all-new Spyro 2 game's rewards (the Random Game's "Everything new"): an orb or talisman whose task was
/// built round a level's old ground (a race course, the drained towers, a climb) is placed on the new ground as a
/// collectible the game counts and saves as its own.
/// <list type="bullet">
/// <item>An orb is the game's own free-standing orb (class 113, <see cref="Spyro2ObjectImport.OrbGiver"/>; Summer Forest,
/// Autumn Plains and Winter Tundra place seven): its settings' halfword +0x12 names the level's orb, and when Spyro
/// touches it the level's code sets that orb's bit (0x80069FD0 + level), the orb count (0x8006702C) and the task mask
/// (0x80067148), as a talk's orb does: the Guidebook ticks the orb's row, the doors and Dragon Shores count it, the
/// memory card keeps it. A placed one is a copy of Summer Forest's first (<see cref="OrbDonorIndex"/>) with its orb
/// number set (<see cref="OrbWord"/>); a homeworld's own free orbs are moved instead. The number is the one the level's
/// talk gives for that task (<see cref="OrbBits"/>, read from the talkers' lines: the script byte 2-9 = orb 0-7), so a
/// task that still works and a placed orb never share one.</item>
/// <item>A talisman has no object of its own in the game (the end-of-level talk hands it over): a placed one is the
/// editor's collectible (<see cref="Spyro2ObjectiveKind.Talisman"/>, drawn as the shine the game shows when it hands
/// out a reward) whose touch writes what the talk's award writes (<see cref="Spyro2ObjectiveExe"/>).</item>
/// </list>
/// Where: on Spyro's walk from his start (on foot, held jumps and glides: <see cref="Spyro2ScatterFloor.Walk"/>), as
/// Spyro 2 puts its own rewards (measured, <see cref="Spyro2RewardGround"/>): about one in four on a ledge, the rest on
/// reachable ground off the main way (dead ends, corners, by enemies), spread along the walk; never on the way through, by
/// a doorway, near the start or on top of another object. A reward that finds no spot eases those rules step by step
/// (<see cref="Spyro2RewardGround.Stages"/>); the Random Game makes the level again from another seed when even that
/// fails.</summary>
public static class Spyro2Rewards
{
    /// <summary>The free-standing orb copied for a placed orb: Summer Forest's object 125 (class 113, orb 1); into Summer
    /// Forest itself (a level brings nothing from itself), Autumn Plains' object 10.</summary>
    public const int OrbDonorLevel = 0, OrbDonorIndex = 125, OtherDonorLevel = 9, OtherDonorIndex = 10;

    /// <summary>The free orb a level's placed orbs are copies of.</summary>
    public static (int Level, int Index) DonorFor(Spyro2Level level) => level.TemplateIndex == OrbDonorLevel ? (OtherDonorLevel, OtherDonorIndex) : (OrbDonorLevel, OrbDonorIndex);

    private static bool IsDonor(Spyro2ImportedObject o) => (o.SourceLevel, o.SourceIndex) is (OrbDonorLevel, OrbDonorIndex) or (OtherDonorLevel, OtherDonorIndex);
    /// <summary>The own-data word holding the orb's number (the halfword +0x12: the word's high half).</summary>
    public const int OrbWord = 4;
    /// <summary>A placed orb floats this far over the floor (the homeworlds' own: 19 units).</summary>
    public const float OrbLift = 19, TalismanLift = 6;
    /// <summary>Rewards stand at least this far apart (editor units) and this far from objects, doorways and the start.</summary>
    public const float Apart = 420, ClearOfObjects = 96, ClearOfDoorways = 320, ClearOfStart = 600;

    /// <summary>Each orb of the progression map (<c>spyro2.logic.json</c>) by the orb number the game gives it in its level
    /// (the talk's script byte less 2, read from every level's talkers; the homeworlds' free orbs from their settings).</summary>
    public static readonly IReadOnlyDictionary<string, int> OrbBits = new Dictionary<string, int>
    {
        ["summerforest.orb1"] = 0, ["summerforest.orb2"] = 1, ["summerforest.orb3"] = 2, ["summerforest.orb4"] = 3,
        ["glimmer.orb1"] = 0, ["glimmer.orb2"] = 1, ["glimmer.orb3"] = 2,
        ["idolsprings.orb1"] = 0, ["idolsprings.orb2"] = 1,
        ["colossus.orb1"] = 0, ["colossus.orb2"] = 1, ["colossus.orb3"] = 2,
        ["hurricos.orb1"] = 1, ["hurricos.orb2"] = 0, ["hurricos.orb3"] = 2,
        ["aquariatowers.orb1"] = 0, ["aquariatowers.orb2"] = 1, ["aquariatowers.orb3"] = 2,
        ["sunnybeach.orb1"] = 0, ["sunnybeach.orb2"] = 1, ["sunnybeach.orb3"] = 2,
        ["oceanspeedway.orb1"] = 0,
        ["autumnplains.orb1"] = 0, ["autumnplains.orb2"] = 1,
        ["skelosbadlands.orb1"] = 0, ["skelosbadlands.orb2"] = 1, ["skelosbadlands.orb3"] = 2,
        ["crystalglacier.orb1"] = 0, ["crystalglacier.orb2"] = 1,
        ["breezeharbor.orb1"] = 0, ["breezeharbor.orb2"] = 1,
        ["zephyr.orb1"] = 0, ["zephyr.orb2"] = 1, ["zephyr.orb3"] = 3, ["zephyr.orb4"] = 2,
        ["metrospeedway.orb1"] = 0,
        ["scorch.orb1"] = 1, ["scorch.orb2"] = 0,
        ["shadyoasis.orb1"] = 0, ["shadyoasis.orb2"] = 1,
        ["magmacone.orb1"] = 0, ["magmacone.orb2"] = 1, ["magmacone.orb3"] = 2,
        ["fracturehills.orb1"] = 0, ["fracturehills.orb2"] = 2, ["fracturehills.orb3"] = 1,
        ["icyspeedway.orb1"] = 0,
        ["wintertundra.orb1"] = 0, ["wintertundra.orb2"] = 1, ["wintertundra.orb3"] = 2,
        ["mysticmarsh.orb1"] = 0, ["mysticmarsh.orb2"] = 1, ["mysticmarsh.orb3"] = 2,
        ["cloudtemples.orb1"] = 0, ["cloudtemples.orb2"] = 1, ["cloudtemples.orb3"] = 2,
        ["canyonspeedway.orb1"] = 0,
        ["roboticafarms.orb1"] = 2, ["roboticafarms.orb2"] = 0, ["roboticafarms.orb3"] = 1,
        ["metropolis.orb1"] = 0, ["metropolis.orb2"] = 3, ["metropolis.orb3"] = 1, ["metropolis.orb4"] = 2,
    };

    /// <summary>The game's own free-standing orbs (class 113, placed only in the homeworlds): level, object number, orb.</summary>
    public static readonly IReadOnlyList<(int Level, int Index, int Bit)> FreeOrbs =
        [(0, 125, 1), (0, 126, 2), (0, 127, 3), (9, 10, 0), (9, 140, 1), (21, 12, 0), (21, 13, 1)];

    /// <summary>A level's key in the progression map (its name's letters, lower case: "summerforest"); an extra homeworld's
    /// place: its template's, after the place's prefix ("newworld1.mysticmarsh", <see cref="Spyro2NewWorldLogic.IdPrefix"/>).</summary>
    public static string Key(Spyro2Level level) =>
        Spyro2NewWorldLogic.IdPrefix(level) + new string([.. Spyro2Levels.All[level.TemplateIndex].Name.ToLowerInvariant().Where(char.IsLetter)]);

    /// <summary>The map's orb of a level with this orb number, or null.</summary>
    public static string? OrbId(Spyro2Level level, int bit)
    {
        string key = Spyro2NewWorldLogic.Bare(Key(level)) + ".orb";
        var bare = OrbBits.FirstOrDefault(kv => kv.Key.StartsWith(key, StringComparison.Ordinal) && kv.Value == bit).Key;
        return bare is null ? null : Spyro2NewWorldLogic.IdPrefix(level) + bare;
    }

    /// <summary>Orb records still to be written before the foreign objects. Count all possible
    /// task conversions here because the reachability check can still displace a giver.
    /// The homeworld's free orbs move in place and already allocated rewards count only once.</summary>
    internal static int PendingOrbRows(Spyro2Level level, Spyro2LevelEdits edits, IReadOnlyList<Spyro2Object> objects)
    {
        var placed = Placed(level, edits);
        string prefix = Spyro2NewWorldLogic.Bare(Key(level)) + ".orb";
        return OrbBits.Count(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal)
            && !placed.Contains(Spyro2NewWorldLogic.IdPrefix(level) + kv.Key)
            && !FreeOrbs.Any(f => f.Level == level.TemplateIndex && f.Bit == kv.Value &&
                objects.Any(o => o.Index == f.Index && o.Class == Spyro2ObjectImport.OrbGiver)));
    }

    internal static void AddOrb(Spyro2Level level, Spyro2LevelEdits edits, int bit, Vector3f at)
    {
        edits.Imported ??= new Spyro2ImportEdits();
        var (donorLevel, donorIndex) = DonorFor(level);
        var o = edits.Imported.Add(Spyro2Levels.All[donorLevel], donorIndex, at with { Z = at.Z + OrbLift }, 0);
        o.OwnWords = new Dictionary<int, int> { [OrbWord] = bit << 16 };
    }

    // Only the disposable writer preview receives these rows. Include the
    // models, textures and memory of displaced tasks before fitting optional
    // imports. The real placement pass chooses the actual spots afterwards.
    internal static void PreviewPending(Spyro2Level level, Spyro2LevelEdits trial)
    {
        if (trial.NewGround?.CheckCompletion != true || level.IsHomeworld || level.IsExtraPlace ||
            trial.Start?.Position is not { } at) return;
        var placed = Placed(level, trial);
        foreach (string id in Logic.Spyro2GameLogic.ToPlace(level, carried: NativeTasks(level, trial)))
        {
            if (placed.Contains(id)) continue;
            if (id == TalismanId(level))
                Spyro2Objectives.Add(trial.FromSpyro1 ??= new(), Spyro2ObjectiveKind.Talisman, "", at, 0);
            else if (OrbBits.TryGetValue(id, out int bit)) AddOrb(level, trial, bit, at);
        }
    }

    /// <summary>The map's talisman of a level ("glimmer.talisman").</summary>
    public static string TalismanId(Spyro2Level level) => Key(level) + ".talisman";

    /// <summary>Whether a map id is an orb or talisman the rewards can place (an extra homeworld's copy too).</summary>
    public static bool CanPlace(string id) => OrbBits.ContainsKey(Spyro2NewWorldLogic.Bare(id)) || id.EndsWith(".talisman", StringComparison.Ordinal);

    /// <summary>The orbs somebody hands over for a new objective (<see cref="Spyro2Tasks"/>; map ids).</summary>
    public static IReadOnlySet<string> Asked(Spyro2Level level, Spyro2LevelEdits? edits) =>
        (edits?.Tasks ?? []).Select(t => OrbId(level, t.Orb)).OfType<string>().ToHashSet(StringComparer.Ordinal);

    /// <summary>The orbs and talismans placed as collectibles in a level's edits (map ids): copies of a free orb with their
    /// orb number set, the level's own free orbs moved (a homeworld's), and a placed talisman.</summary>
    public static IReadOnlySet<string> Placed(Spyro2Level level, Spyro2LevelEdits? edits)
    {
        HashSet<string> ids = [];
        if (edits is null) return ids;
        foreach (var o in edits.Imported?.Objects ?? [])
            if (IsDonor(o) && o.OwnWords is { } words && words.TryGetValue(OrbWord, out int w) && OrbId(level, w >> 16) is { } id)
                ids.Add(id);
        foreach (var (l, index, bit) in FreeOrbs)
            if (l == level.TemplateIndex && edits.Find(index) is { Position: not null, Removed: false } && OrbId(level, bit) is { } id)
                ids.Add(id);
        ids.UnionWith(Asked(level, edits));
        if (edits.FromSpyro1?.Objects.Any(o => o.Objective == true && o.Class == Spyro2Objectives.TalismanId) == true) ids.Add(TalismanId(level));
        return ids;
    }

    /// <summary>Read the finished level, including replacements that the native gem counter cannot see.
    /// Only run on playable random layouts. Partial previews are still needed while fitting missions.</summary>
    /// <param name="entry">The finished level's bytes, for what its containers hide (null: that is not looked at).</param>
    public static void CheckRoute(Spyro2Level level, Spyro2LevelEdits edits, Spyro2LevelData data, byte[]? entry = null)
    {
        if (edits.NewGround is not { CheckCompletion: true }) return;
        // Every gem in reach counts only if what holds it opens on this ground too.
        if (entry is not null && edits.NewGround.TaskRules >= 1 && Spyro2Containers.Locked(data, entry, ownGround: false) is { Count: > 0 } locked)
            throw new InvalidDataException($"{level.Name}: {locked.Sum(l => l.Gems)} of its gems can't be collected, because {string.Join(" and ", locked.Select(l => $"container #{l.Container}"))} can't be opened on this ground. Make this random level again.");
        var floor = Spyro2ScatterFloor.From(data);
        var walk = floor.Walk(data.Start, requireReturn: true);
        HashSet<Spyro2ScatterFloor.Place>? dives = null;
        void Require(Vector3f position, string what, bool dive = false)
        {
            if (floor.Under(position, 24, 96) is { } at && (walk.ContainsKey(at) ||
                dive && (dives ??= floor.DiveSites(walk)).Contains(at))) return;
            throw new InvalidDataException($"{level.Name} has no return route to {what} at ({position.X:0}, {position.Y:0}, {position.Z:0}). Move it onto accessible ground or try another seed.");
        }
        foreach (var o in data.Objects)
        {
            if (o.Removed) continue;
            if (o.Gems > 0) Require(o.Position, $"treasure #{o.Index}", true);
            if (o.Class == Spyro2RewardGround.ExitClass && o.Position.Z >= 0) Require(o.Position, "the exit");
        }
        foreach (var o in edits.FromSpyro1?.Objects ?? [])
        {
            if (o.Objective == true || Universal.CrossoverBonus.IsJapanese(o.Class)) Require(o.Position, $"guest collectible #{o.Id}");
            else if (Spyro2Spyro1Catalog.Gems(o) > 0) Require(o.Position, $"imported treasure #{o.Id}", true);
            // A locked chest's gems count only with its key in reach.
            else if (o.Class == ChestGuard.ChestKey) Require(o.Position, $"chest key #{o.Id}");
        }
        foreach (var orb in edits.Imported?.Objects ?? [])
            if (IsDonor(orb) && orb.OwnWords?.ContainsKey(OrbWord) == true) Require(orb.Position, $"orb #{orb.Id}");
        foreach (var (l, index, _) in FreeOrbs)
            if (l == level.TemplateIndex && edits.Find(index) is { Position: { } at, Removed: false }) Require(at, $"orb #{index}");
        foreach (var task in edits.Tasks ?? [])
        {
            Require(task.Position, $"whoever gives orb {task.Orb + 1}");
            if (task.FriendAt is { } friend) Require(friend, "the friend an orb is given for");
            foreach (var at in task.Places ?? []) Require(at, "a lost animal");
        }
        foreach (var arrival in Spyro2Homeworlds.Arrivals(edits.NewGround.Returns))
            Require(arrival, "a homeworld return or load point");
        if (Spyro2LampChase.Active(level, edits) is { } lamps)
        {
            Require(lamps.Bruno, "Bruno");
            foreach (var thief in lamps.Thieves)
            {
                Require(thief.At, "a brass lamp thief");
                foreach (var point in thief.Run) Require(point, "a brass lamp chase");
                foreach (var point in thief.Return) Require(point, "a returning lamp");
            }
            if (OrbId(level, 0) is { } id && Placed(level, edits).Contains(id))
                throw new InvalidDataException($"{level.Name} already awards an orb for Bruno's lamps. Remove the duplicate orb or rebuild the level.");
        }
        if (level.IsExtraPlace) return;
        var missing = Missing(level, edits);
        if (missing.Count > 0)
            throw new InvalidDataException($"{level.Name} needs replacements for {string.Join(", ", missing)} to reach 100%. Make this random level again.");
    }

    /// <summary>Rewards the new terrain has preserved as original tasks. (A level made before 2026-12-22 kept Hunter of
    /// Fracture Hills and laid out one of his two orbs: it still opens and builds as it was made.)</summary>
    public static IReadOnlySet<string> NativeTasks(Spyro2Level level, Spyro2LevelEdits? edits) =>
        level.TemplateIndex == 18 && edits is not null && edits.Find(FractureHunter) is not { Removed: true } ? new HashSet<string>(StringComparer.Ordinal) { "fracturehills.orb1" } :
        (Spyro2GlimmerHunt.Active(level, edits) is not null || Spyro2LampChase.Active(level, edits) is not null) && OrbId(level, 0) is { } hunt
            ? new HashSet<string>(StringComparer.Ordinal) { hunt } : new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The rewards a level made by an older list of lost tasks (<see cref="Spyro2NewGround.TaskRules"/>) neither laid
    /// out nor lost by that list: they stay with whoever gives them, as the level was made. Only what was found since
    /// (<see cref="Spyro2OldThings.LostSince"/>); anything else missing is refused in an older level too.</summary>
    public static IReadOnlySet<string> AsMadeBefore(Spyro2Level level, Spyro2LevelEdits? edits)
    {
        HashSet<string> none = new(StringComparer.Ordinal);
        if (edits?.NewGround is not { TaskRules: < Spyro2NewGround.CurrentTaskRules and var rules }) return none;
        var placed = Placed(level, edits);
        return Logic.Spyro2GameLogic.ToPlace(level, carried: NativeTasks(level, edits))
            .Where(id => !placed.Contains(id) && Spyro2OldThings.LostSince(Spyro2NewWorldLogic.Bare(id)) > rules).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The rewards a made level asks for and does not have laid out (none is right).</summary>
    public static IReadOnlyList<string> Missing(Spyro2Level level, Spyro2LevelEdits? edits)
    {
        var placed = Placed(level, edits);
        return [.. Logic.Spyro2GameLogic.ToPlace(level, carried: Carried(level, edits)).Where(id => !placed.Contains(id))];
    }

    /// <summary>Every reward of a level that is not asked to be laid out: its original tasks that came along, and what an
    /// older level left as it was.</summary>
    public static IReadOnlySet<string> Carried(Spyro2Level level, Spyro2LevelEdits? edits) =>
        NativeTasks(level, edits).Concat(AsMadeBefore(level, edits)).ToHashSet(StringComparer.Ordinal);

    /// <summary>One line for Create BIN about a game made by an older version (none: nothing to say). <paramref name="levels"/>:
    /// each older level's rewards left as they were, and those of them nobody can win (<see cref="Spyro2OldThings.Waiting"/>:
    /// their giver waits for something that is not there).</summary>
    public static IReadOnlyList<string> OldGameNotes(IEnumerable<(Spyro2Level Level, IReadOnlySet<string> Left, IReadOnlyList<string> Waiting)> levels)
    {
        var rows = levels.Select(x => (x.Level.Name, x.Left.Count, Lost: x.Left.Count(id => x.Waiting.Contains(Spyro2NewWorldLogic.Bare(id))))).Where(x => x.Count > 0).ToList();
        if (rows.Count == 0) return [];
        string Names(IEnumerable<string> list) { var n = list.ToList(); return n.Count == 1 ? n[0] : string.Join(", ", n.SkipLast(1)) + " and " + n[^1]; }
        var lost = rows.Where(r => r.Lost > 0).ToList();
        var kept = rows.Where(r => r.Lost < r.Count).ToList();
        int n = lost.Sum(r => r.Lost);
        string line = "This game was made with an older version and is built as it was.";
        if (n > 0) line += $" {n} {(n == 1 ? "orb" : "orbs")} can't be won in it, because the task waits for something the new ground doesn't have: {Names(lost.Select(r => r.Name))}. Make {(lost.Count == 1 ? "that level" : "those levels")} again to find {(n == 1 ? "it" : "them")} laid out for Spyro.";
        if (kept.Count > 0) line += $" An orb of {Names(kept.Select(r => r.Name))} stays with its own task.";
        return [line];
    }

    /// <summary>Hunter in Fracture Hills (his object's number on the USA disc).</summary>
    private const int FractureHunter = 45;

    /// <summary>Takes the rewards placed before out of a level's edits (a game made again); a homeworld's own free orbs
    /// stay where they were moved.</summary>
    public static int Clear(Spyro2LevelEdits edits)
    {
        int n = edits.Imported?.Objects.RemoveAll(o => IsDonor(o) && o.OwnWords is not null) ?? 0;
        n += edits.FromSpyro1?.Objects.RemoveAll(o => o.Objective == true && o.Class == Spyro2Objectives.TalismanId) ?? 0;
        n += edits.Tasks?.Count ?? 0;
        edits.Tasks = null;
        return n;
    }

    /// <summary>The placed orb of that number in a level's edits (null: it doesn't lie there).</summary>
    internal static Spyro2ImportedObject? OrbLying(Spyro2LevelEdits edits, int bit) =>
        edits.Imported?.Objects.FirstOrDefault(o => IsDonor(o) && o.OwnWords is { } words && words.TryGetValue(OrbWord, out int w) && w >> 16 == bit);

    /// <summary>Places the rewards of <paramref name="ids"/> (map ids of the level's orbs and talisman) on the level's new
    /// ground, as Create BIN writes it (<paramref name="data"/>, <see cref="Spyro2Export.Preview"/>), into its edits: the
    /// spots chosen from <paramref name="seed"/> (<see cref="Spots"/>). Returns what was placed, and what found no spot.</summary>
    public static (List<Spyro2PlacedReward> Placed, List<string> NoRoom) Place(Spyro2Level level, Spyro2LevelEdits edits, Spyro2LevelData data, IEnumerable<string> ids, long seed) =>
        Place(level, edits, data.Objects, new Spyro2RewardGround(data, requireReturn: edits.NewGround is { IsEmpty: false }), ids, seed);

    /// <summary><see cref="Place(Spyro2Level, Spyro2LevelEdits, Spyro2LevelData, IEnumerable{string}, long)"/> on a ground
    /// already looked at (<paramref name="objects"/>: the level's objects as Create BIN writes them).</summary>
    public static (List<Spyro2PlacedReward> Placed, List<string> NoRoom) Place(Spyro2Level level, Spyro2LevelEdits edits, IReadOnlyList<Spyro2Object> objects, Spyro2RewardGround ground,
        IEnumerable<string> ids, long seed)
    {
        var wanted = ids.Where(CanPlace).Distinct().OrderBy(id => id.EndsWith(".talisman", StringComparison.Ordinal) ? 0 : 1).ThenBy(id => id, StringComparer.Ordinal).ToList();
        List<Spyro2PlacedReward> placed = [];
        List<string> noRoom = [];
        if (wanted.Count == 0) return (placed, noRoom);
        var spots = ground.Spots(wanted.Count, seed, objects, landmarks: edits.NewGround?.RewardSites, routes: (level, edits), kept: edits.NewGround?.RewardSpots);
        for (int i = 0; i < wanted.Count; i++)
        {
            string id = wanted[i];
            if (i >= spots.Count) { noRoom.Add(id); continue; }
            var (at, where, stage) = spots[i];
            if (id.EndsWith(".talisman", StringComparison.Ordinal))
            {
                edits.FromSpyro1 ??= new Spyro2Spyro1Edits();
                Spyro2Objectives.Add(edits.FromSpyro1, Spyro2ObjectiveKind.Talisman, "", at with { Z = at.Z + TalismanLift }, 0);
                placed.Add(new(id, true, 0, at, where, stage));
                continue;
            }
            int bit = OrbBits[Spyro2NewWorldLogic.Bare(id)];
            var free = FreeOrbs.FirstOrDefault(f => f.Level == level.TemplateIndex && f.Bit == bit);
            if (free.Level == level.TemplateIndex && free.Index > 0 && objects.Any(o => o.Index == free.Index && o.Class == Spyro2ObjectImport.OrbGiver))
            {
                // The homeworld's own free orb: moved.
                edits.Move(free.Index, at with { Z = at.Z + OrbLift });
                edits.Change(free.Index).Removed = false;
            }
            else
            {
                AddOrb(level, edits, bit, at);
            }
            placed.Add(new(id, false, bit, at, where, stage));
        }
        return (placed, noRoom);
    }

    /// <summary>Spots for <paramref name="count"/> rewards on a level (floor points, editor units, the kind of place in
    /// words and the stage of the search that let it in), as Spyro 2 places its own (<see cref="Spyro2RewardGround.Spots"/>:
    /// the measured share on ledges, the rest on reachable ground off the main way, spread along the walk; the rules eased
    /// step by step for a reward that finds no spot). Fewer than asked when even the easiest rules find none.</summary>
    public static List<(Vector3f At, string Where, int Stage)> Spots(Spyro2LevelData data, int count, long seed, IEnumerable<Vector3f>? avoid = null) =>
        new Spyro2RewardGround(data).Spots(count, seed, data.Objects, avoid);
}
