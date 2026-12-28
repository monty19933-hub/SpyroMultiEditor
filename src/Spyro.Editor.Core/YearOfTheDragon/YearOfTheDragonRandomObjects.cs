using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Which of a level's own kinds of object Random objects may swap for kinds of the other two games.</summary>
[Flags]
public enum YotdMixRoles
{
    None = 0,
    Gems = 1,
    Holders = 2,
    Fodder = 4,
    Enemies = 8,
    All = Gems | Holders | Fodder | Enemies,
}

/// <summary>What Random objects did to a Year of the Dragon main area: the objects placed afresh, the level's own objects
/// swapped for kinds of the other games (and which kinds, in words), and notes.</summary>
public sealed record YotdObjectsReport(int Placed, int Swapped, IReadOnlyList<string> Kinds, IReadOnlyList<string> Notes)
{
    /// <summary>"6 Spyro the Dragon gems, 2 pots (Spyro 2), 3 sheep (Spyro the Dragon)" (empty: none).</summary>
    public string KindWords => string.Join(", ", Kinds);
}

/// <summary>Random objects for a Year of the Dragon level's main area (the tab's Create › Random Objects…, Random Level
/// Here's "All three games" and Random Game):
/// <list type="bullet">
/// <item>placed afresh (<see cref="Fill"/>): on the level's own ground its gems, gem baskets, vases and bottles, animals and
/// creatures (the rest stays where the game puts it: eggs, people, props, keys, the unseen helpers, so nothing a task or a
/// skill point needs moves); on a new ground every object, as Random Level Here places them
/// (<see cref="YearOfTheDragonNewGroundObjects"/>). Floors under the level's fall height (Spyro dies there) are left out.</item>
/// <item>the other games' kinds mixed in (<see cref="Mix"/>): some of the level's own gems become Spyro the Dragon's gems of
/// the same value, some baskets become chests or pots of the other games giving the same gems, some animals and creatures
/// become the other games' animals and creatures doing their job. Each is a swap: the level's own object is taken out (a
/// creature sent away whole) and the other game's put where it stood, a copy of the level's own kind (its code, its
/// settings: <see cref="YearOfTheDragonForeignWriter"/>). A creature is swapped only for one of its donor's own kind giving
/// the same gems when defeated, so the gems the level gives, placed and dropped, still add up to the game's total; eggs are
/// never swapped (the game counts them in its code).</item>
/// </list>
/// The same seed makes the same places and swaps.</summary>
public static class YearOfTheDragonRandomObjects
{
    /// <summary>The roles placed afresh on a level's own ground.</summary>
    public static readonly IReadOnlySet<string> OwnGroundRoles = new HashSet<string>(StringComparer.Ordinal) { "gem", "container", "enemy", "fodder" };

    /// <summary>Floors reaching this far over the fall height at least are used (Spyro lower than the fall height dies; the
    /// game's own floors lie close over it: Sunny Villa's start 63 units over).</summary>
    public const float FallClearance = 8;

    /// <summary>The share of each role swapped for the other games' kinds (at least one where the level has any).</summary>
    public const double GemShare = 0.3, HolderShare = 0.4, CreatureShare = 0.5;

    /// <summary>How often a level that can take one gets a locked chest with its key, and the most kinds of chest and pot of the
    /// other games in one level.</summary>
    public const double LockedShare = 0.5;
    public const int WideHolderKinds = 5;
    /// <summary>The most kinds of other games' animals, and of their creatures, a level gets where it has the memory for them (else one).</summary>
    public const int WideCreatureKinds = 3;

    /// <summary>The floors and walls of an area's collision (its kinds' liquids and doorways marked), leaving out every
    /// triangle lying wholly under <paramref name="lowest"/>.</summary>
    public static Spyro2ScatterFloor FloorOf(YearOfTheDragonAreaData data, float lowest = float.MinValue, bool allowTracks = false)
    {
        var kinds = data.GroundKinds;
        return new(data.Collision.Where(t => MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)) >= lowest).Select(t =>
        {
            var ground = t.Water ? Spyro2ScatterFloor.Ground.Water : t.Kind >= 0 && t.Kind < kinds.Count ? kinds[t.Kind].Type switch
            {
                SuperchargeGround.KindType when allowTracks => Spyro2ScatterFloor.Ground.ChargeRun,
                0 or 1 or SuperchargeGround.KindType => Spyro2ScatterFloor.Ground.Hazard, 6 => Spyro2ScatterFloor.Ground.Doorway, _ => Spyro2ScatterFloor.Ground.Plain,
            } : Spyro2ScatterFloor.Ground.Plain;
            return (t.A, t.B, t.C, ground);
        }));
    }

    // In the original level and in older projects the mayor waits for this specific guard.
    // Generated maps additionally remember every actor or fixture that belongs to a set piece.
    private static bool Linked(YotdAreaEdits main, YotdAreaObject o) =>
        main.NewGround?.OnThiefChase(o.Index) == true || main.NewGround?.LinkedObjects?.Contains(o.Index) == true ||
        main.Level == 1 && (o is { Index: 58, Class: 0xEE } or { Class: 0x1BB or 0x1A3 });

    /// <summary>The main area as written with its new ground (when it has one): the area Random objects places over.</summary>
    public static YearOfTheDragonAreaData MainArea(YearOfTheDragonLevel level, byte[] entry, YotdAreaEdits? main) =>
        YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), main?.NewGround is { IsEmpty: false } ground ? YearOfTheDragonTerrainCompiler.Write(level, entry, ground) : entry);

    /// <summary>The main area's objects placed afresh with <paramref name="seed"/>: on its own ground the roles of
    /// <see cref="OwnGroundRoles"/>, on a new ground (<paramref name="data"/> read with it) all of them. Earlier swaps are
    /// taken back first (the other games' objects go, the level's own come back). Throws <see cref="InvalidDataException"/>
    /// when the ground has no floor Spyro reaches from his start.</summary>
    public static YotdObjectsReport Fill(YotdAreaEdits main, YearOfTheDragonAreaData data, long seed, float fallHeight = 0)
    {
        if (main.Area != 0 || main.Level != data.Level.Index) throw new ArgumentException("Random objects fill a level's main area.", nameof(main));
        var original = main;
        main = new YotdAreaEdits
        {
            Level = original.Level, Start = original.Start, NewGround = original.NewGround,
            Foreign = [.. original.Foreign], Objects = [.. original.Objects.Select(o => o.Copy())], Added = original.Added,
        };
        Unmix(main);
        bool own = main.NewGround is null or { IsEmpty: true };
        var start = main.Start?.Position ?? data.Start;
        int heading = main.Start?.Heading ?? data.StartHeading;
        // A homeworld's doorway markers and a friend's level's friend stay where the level (or its new ground) has them:
        // in the doorways' openings, ahead of the start.
        int? friend = YearOfTheDragonTerrainCompiler.FriendClass(data.Level);
        var objects = data.Objects.Where(o => o.Class != YearOfTheDragonTerrainCompiler.DoorwayMarker && o.Class != friend)
            .Where(o => own ? OwnGroundRoles.Contains(YearOfTheDragonNewGroundObjects.Role(o)) : YearOfTheDragonNewGroundObjects.Role(o) is not "start" and not "helper")
            .Where(o => !Linked(main, o))
            .Where(o => main.Find(o.Index)?.Removed != true)
            .ToList();
        List<string> notes = [];
        var floor = FloorOf(data, fallHeight > 0 ? fallHeight + FallClearance : float.MinValue);
        // Re-laying a retail level must not empty a swimming section, a gated wing or a
        // companion's route onto the opening island. Only move objects from the dry round trip.
        Spyro2ScatterSurvey? survey = null;
        if (own && floor.FloorCells != 0)
        {
            survey = floor.Survey(start, requireReturn: true);
            bool OnWalk(YotdAreaObject o) => floor.Under(o.Position, 24, 96) is { } cell &&
                floor.IsPlain(cell) && floor.IsLevel(cell) && survey.Reached(cell);
            var keep = objects.Where(o => !OnWalk(o)).ToList();
            if (keep.Count > 0)
            {
                objects.RemoveAll(o => !OnWalk(o));
                int changed = DealLocalTreasure(main, keep, seed);
                notes.Add($"{keep.Count} objects keep their positions beyond the dry return route. " +
                    $"{changed} gems change colour within their own sections. Each section keeps its treasure total.");
            }
        }
        var moving = objects.Select(o => o.Index).ToHashSet();
        var reserved = data.Objects.Where(o => !moving.Contains(o.Index) && main.Find(o.Index)?.Removed != true
                && YearOfTheDragonNewGroundObjects.Role(o) is not ("helper" or "start"))
            .Select(o => main.Find(o.Index)?.Position ?? o.Position)
            .Concat(main.Foreign.Select(f => f.Position)).Concat(main.Added.Select(a => a.Position)).Concat(YearOfTheDragonTasks.Places(main.NewGround));
        var eggs = YearOfTheDragonEverythingNew.TaskEggsOf(data.Level, main.NewGround).Select(e => e.At).ToList();
        var placed = objects.Count == 0 && survey != null ? [] :
            YearOfTheDragonNewGroundObjects.Place(objects, floor, start, heading, seed, data.Level.Name, notes,
                level: data.Level.Index, landmarks: main.NewGround?.RewardSites, reserved: reserved, survey: survey, subDoors: main.NewGround?.SubDoors, chases: main.NewGround?.ThiefChases, generated: !own, sourceStart: data.Start, rewards: eggs,
                ends: [.. data.Objects.Where(o => o.Class == 0xB6 && !moving.Contains(o.Index)).Select(o => main.Find(o.Index)?.Position ?? o.Position)]);
        foreach (var p in own ? placed : YearOfTheDragonNewGroundObjects.OverFloor(placed, floor, data.Level.Name, _ => false))
        {
            var change = main.Change(p.Index);
            change.Removed = false;
            change.Position = p.Position;
            change.Heading = p.Heading;
            change.PlacesFollow = p.PlacesFollow ? true : null;
        }
        original.Objects = main.Objects;
        original.Foreign = main.Foreign;
        notes.Add(own
            ? $"{placed.Count} of {data.Level.Name}'s gems, gem holders, animals and creatures were placed afresh over its own ground; its eggs, people and everything else stay where the game puts them."
            : $"{placed.Count} of {data.Level.Name}'s objects were placed afresh over its new ground.");
        return new(placed.Count, 0, [], notes);
    }

    /// <summary>Recheck the main area's actual collision and stored positions after the final swaps.
    /// Sub-area challenges keep their original terrain. Check the return from each of their doors.</summary>
    internal static void CheckRoute(YotdLevelWriteResult result, IReadOnlyList<YotdAreaEdits> edits)
    {
        if (edits.FirstOrDefault(a => a.Area == 0) is not { NewGround: { CheckCompletion: true } ground } main) return;
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(result.Level, 0), result.Entry);
        var floor = FloorOf(data);
        var walk = floor.Walk(data.Start, requireReturn: true);
        void Require(Vector3f p, string what)
        {
            if (floor.Under(p, 24, 96) is { } cell && walk.ContainsKey(cell)) return;
            throw new InvalidDataException($"{result.Level.Name} has no return route to {what} at ({p.X:0}, {p.Y:0}, {p.Z:0}). Move it onto accessible ground or try another seed.");
        }
        foreach (var o in data.Objects)
        {
            if (o.Position.Z < -4096 || main.Find(o.Index)?.Removed == true || ground.OnThiefChase(o.Index)) continue;
            if (YearOfTheDragonClasses.Gems(o) > 0) Require(o.Position, $"treasure #{o.Index}");
            else if (o.Class == YearOfTheDragonEverythingNew.EggClass) Require(o.Position, $"egg #{o.Index}");
        }
        // Every chest: how it opens, its gems, its key.
        if (ground.HolderGems is { } holderGems)
        {
            var file = YearOfTheDragonAreaData.Subfiles(result.Entry, result.Level.Name)[3];
            YearOfTheDragonHolders.Check(result.Level, data, result.Entry.AsSpan(file.Offset, file.Size).ToArray(), main, result.Areas.First(a => a.Area.Main).PlacedObjects, result.OwnHolderGems ?? holderGems, Require);
        }
        Spyro2ScatterSurvey? track = null;
        foreach (var obj in main.Foreign)
        {
            if (obj.Kind == YearOfTheDragonSupercharge.MetalChestKind)
            {
                // Tracks are excluded from ordinary placement. Test the actual charge line, plus
                // a return via the ramp or another path, before counting the gems inside.
                track ??= FloorOf(data, allowTracks: true).Survey(data.Start, requireReturn: true);
                if (!YearOfTheDragonSupercharge.Runs(ground, result.Level.Name).Any(r => r.CanChargeTo(track, obj.Position)))
                    throw new InvalidDataException($"{result.Level.Name} needs a clear run and a way back from metal chest #{obj.Id}.");
                continue;
            }
            // (A locked chest's gems count only with its key in reach.)
            if (YearOfTheDragonForeign.Gems(obj) > 0 || YearOfTheDragonObjectives.IsObjective(obj.Kind) ||
                YearOfTheDragonForeign.Find(obj.Kind) is { } kind && (CrossoverBonus.IsJapanese(kind.SourceClass) || kind is { Game: YotdForeignGame.SpyroTheDragon, SourceClass: ChestGuard.ChestKey }))
                Require(obj.Position, $"{obj.Kind} #{obj.Id}");
        }
        foreach (var door in ground.Returns ?? [])
            Require(new(door[1] / 16f, door[2] / 16f, door[3] / 16f), $"the return from level {door[0]}");
        foreach (var door in ground.SubDoors ?? [])
            Require(new(door[1] / 16f, door[2] / 16f, door[3] / 16f), $"sub-area {door[0]}");
        // Count actual egg numbers, not just models. Two pickups writing the same
        // Atlas bit cannot replace two different tasks. The thief carries his own bit.
        var want = (ground.Eggs ?? []).Concat((ground.ThiefChases ?? []).Select(t => t.EggNumber)).Where(e => !YearOfTheDragonTasks.Gives(ground, e)).Distinct().ToArray();
        YearOfTheDragonTasks.Check(result, ground, data, p => floor.Under(p, 24, 128) is { } cell && walk.ContainsKey(cell), Require);
        if (want.Length > 0)
        {
            var logic = YearOfTheDragonAreaData.Subfiles(result.Entry, result.Level.Name)[3];
            var bytes = result.Entry.AsSpan(logic.Offset, logic.Size).ToArray();
            foreach (var chase in ground.ThiefChases ?? [])
                YearOfTheDragonThiefChase.Verify(bytes, result.Level.Name, chase, p => Require(p, "the egg thief’s route"));
            var own = YearOfTheDragonEverythingNew.OwnWords(bytes, result.Level.Name, 1);
            var numbers = data.Objects.Where(o => o.Class == YearOfTheDragonEverythingNew.EggClass && o.Position.Z >= -4096 &&
                    main.Find(o.Index)?.Removed != true && own.ContainsKey(o.Index))
                .Select(o => own[o.Index][0]).ToHashSet();
            foreach (int egg in want)
                if (!numbers.Contains(egg))
                    throw new InvalidDataException($"{result.Level.Name} is missing '{YearOfTheDragonEverythingNew.EggName(result.Level, egg)}' in the written level.");
        }
        if (YearOfTheDragonRandomGameLogic.Breaks(result.Level, ground).FirstOrDefault() is { } broken)
            throw new InvalidDataException($"{result.Level.Name} needs a new layout. {broken.Why}");
    }

    // Keep the actual gem slots on authored swimming, flying and gated routes. A local
    // deal leaves each section's value and colour counts intact. Sort before shuffling
    // so the same seed also reproduces an already shuffled and reloaded level.
    private static int DealLocalTreasure(YotdAreaEdits main, List<YotdAreaObject> kept, long seed)
    {
        int changed = 0;
        var gems = kept.Where(o => YearOfTheDragonNewGroundObjects.Role(o) == "gem" &&
            YotdEdits.GemValues.Contains(o.Byte50)).OrderBy(o => o.Index);
        foreach (var section in gems.GroupBy(o => ((int)MathF.Floor(o.Position.X / 1280),
                     (int)MathF.Floor(o.Position.Y / 1280), (int)MathF.Floor(o.Position.Z / 160))))
        {
            int Value(YotdAreaObject o) => main.Find(o.Index)?.GemValue ?? o.Byte50;
            var values = section.Select(Value).Order().ToList();
            if (values.Count < 2 || values[0] == values[^1]) continue;
            new LevelRandom(seed).Aside("local-treasure-" + section.First().Index).Shuffle(values);
            int i = 0;
            foreach (var gem in section)
            {
                int value = values[i++];
                if (Value(gem) == value) continue;
                main.SetGemValue(gem.Index, value);
                changed++;
            }
        }
        return changed;
    }

    /// <summary>How far (editor units, across and up) an object of another game may stand from the place of the object its swap
    /// took out and still be known as that swap: the grounding pass stands it on the floor, a step at most from there.</summary>
    public const float UnmixReach = 128;

    /// <summary>Restore the original row even after grounding, editing, or saving a swap.
    /// Older files only recorded a position and, for creatures, a donor.</summary>
    public static void Unmix(YotdAreaEdits main)
    {
        foreach (var f in main.Foreign.Where(f => f.Random == true && f.Replaces != null).ToArray())
        {
            if (main.Find(f.Replaces!.Value) is { Removed: true } row) row.Removed = false;
            main.Foreign.Remove(f);
        }
        main.Foreign.RemoveAll(f => f.Random == true && f.GemValue == null && YearOfTheDragonForeign.Find(f.Kind) is { } kind &&
            CrossoverBonus.IsBonus(kind) && CrossoverBonus.IsJapanese(kind.SourceClass));
        // Only untagged legacy swaps need the position heuristic. A sign or a decorative prop
        // beside a removed row must never count as a swap.
        var removed = main.Objects.Where(c => c.Removed && c.Position is not null).ToList();
        var foreign = main.Foreign.Where(f => f.Random == null && (f.Donor != null || f.GemValue != null)).ToList();
        List<(YotdForeignObject Foreign, YotdObjectChange Change)> pairs = [];
        foreach (var f in foreign.ToArray())
            if (removed.FirstOrDefault(c => c.Position == f.Position && (f.Donor == null || f.Donor == c.Index)) is { } exact) { pairs.Add((f, exact)); removed.Remove(exact); foreign.Remove(f); }
        static float Off(YotdForeignObject f, YotdObjectChange c) =>
            MathF.Abs(c.Position!.Value.Z - f.Position.Z) > UnmixReach ? float.MaxValue : MathF.Sqrt(MathF.Pow(c.Position.Value.X - f.Position.X, 2) + MathF.Pow(c.Position.Value.Y - f.Position.Y, 2));
        foreach (var (f, c, _) in foreign.SelectMany(f => removed.Select(c => (f, c, d: Off(f, c)))).Where(x => x.d <= UnmixReach && (x.f.Donor == null || x.f.Donor == x.c.Index))
                     .OrderBy(x => x.f.Donor == x.c.Index ? 0 : 1).ThenBy(x => x.d).ToList())
            if (foreign.Contains(f) && removed.Contains(c)) { pairs.Add((f, c)); foreign.Remove(f); removed.Remove(c); }
        foreach (var (f, c) in pairs) { c.Removed = false; main.Foreign.Remove(f); }
    }

    /// <summary>What leaves a main area with its ground, before another ground or its own takes its place: the other games'
    /// objects swapped in for its own (<see cref="Unmix"/>) and the metal chests at its supercharge tracks
    /// (<see cref="YearOfTheDragonSupercharge.TakeOutChests"/>). Left in, their gems count twice and the level is refused.
    /// The metal chests beside power-ups go too, for the same reason; they are returned, to stand on the next ground.</summary>
    public static List<YotdForeignObject> GroundGoes(YotdAreaEdits main)
    {
        Unmix(main);
        YearOfTheDragonSupercharge.TakeOutChests(main);
        var beside = main.Foreign.Where(f => f.Kind == Powers.YotdPowers.Box.Key).ToList();
        main.Foreign.RemoveAll(beside.Contains);
        return beside;
    }

    /// <summary>Swaps some of the main area's own objects for kinds of the other games (<paramref name="choices"/>: what the
    /// level can take, <see cref="YearOfTheDragonForeignWriter.ForArea"/>), the roles in <paramref name="roles"/>, by
    /// <paramref name="seed"/>. <paramref name="objects"/> is the area's objects as released (their numbers).</summary>
    public static YotdObjectsReport Mix(YotdAreaEdits main, IReadOnlyList<YotdAreaObject> objects, IReadOnlyList<YotdForeignChoice> choices, long seed, YotdMixRoles roles = YotdMixRoles.All, RandomGemSource gemSource = RandomGemSource.MatchObjects, double? gemShare = null, RandomSources? sources = null, YearOfTheDragonAreaData? data = null, float fallHeight = 0, int holderCount = WideHolderKinds, int creatureCount = WideCreatureKinds)
    {
        if (main.Area != 0) throw new ArgumentException("Objects of other games come into a level's main area.", nameof(main));
        var rnd = new LevelRandom(seed ^ 0x464F_5245);
        List<string> kinds = [], notes = [];
        int swapped = 0, placed = 0;
        // Room: the game remembers collected gems and gem holders among an area's first 255 objects, and counts defeated
        // objects among its first 256; the swaps come after its objects and the copies added before.
        int room = YearOfTheDragonLevelWriter.MaxRememberedIndex + 1 - objects.Count - main.Added.Count - main.Foreign.Count - (main.NewGround?.TaskEggs?.Count ?? 0) - YearOfTheDragonTasks.RowsKeptFree(main);
        var usable = choices.Where(c =>
        {
            if (CrossoverBonus.IsBonus(c.Kind)) return false;
            if (!c.CanAdd || sources == null) return c.CanAdd;
            var allowed = c.Kind.Role switch
            {
                YotdForeignRole.Gem => sources.Gems,
                YotdForeignRole.Enemy => sources.Enemies,
                _ => sources.Objects,
            };
            return allowed.HasFlag(c.Kind.Game == YotdForeignGame.Spyro2 ? SourceGames.Spyro2 : SourceGames.Spyro1);
        }).ToList();
        bool Present(YotdAreaObject o) => main.Find(o.Index) is not { Removed: true };
        bool Standing(YotdAreaObject o) => Present(o) && !Linked(main, o);
        Vector3f At(YotdAreaObject o) => main.Find(o.Index)?.Position ?? o.Position;
        int Heading(YotdAreaObject o) => main.Find(o.Index)?.Heading ?? o.Heading;
        int Value(YotdAreaObject o) => main.Find(o.Index)?.GemValue ?? o.Byte50;
        string Kind(YotdAreaObject o) => YearOfTheDragonClasses.Find(o.Class).Kind;
        // Positions already taken by another game's object (two swaps never share a place).
        var taken = main.Foreign.Select(f => f.Position).ToHashSet();

        int Take(List<YotdAreaObject> candidates, double share)
        {
            // Callers enumerate the retained candidates, even when the count is zero.
            if (room <= 0) candidates.Clear();
            if (candidates.Count == 0) return 0;
            int n = Math.Clamp((int)Math.Round(share * candidates.Count), 1, Math.Min(room, candidates.Count));
            rnd.Shuffle(candidates);
            candidates.RemoveRange(n, candidates.Count - n);
            candidates.Sort((a, b) => a.Index.CompareTo(b.Index));
            return n;
        }
        void Swap(YotdAreaObject o, YotdForeignKind kind, int? gems, bool copyIt = false)
        {
            var at = At(o);
            if (!taken.Add(at)) return;
            main.Remove(o.Index);
            main.Change(o.Index).Position = at;
            var added = main.AddForeign(kind.Key, at, Heading(o), gems);
            added.Random = true;
            added.Replaces = o.Index;
            if (copyIt) added.Donor = o.Index;
            room--; swapped++;
        }
        // "2 gem jars (Spyro 2)": the kind's name without the level its model comes from.
        string Plural(int n, YotdForeignKind k)
        {
            string name = k.Name.ToLowerInvariant();
            if (name.IndexOf(" (", StringComparison.Ordinal) is > 0 and var cut) name = name[..cut];
            return $"{n} {(n == 1 ? name : Many(name))} ({k.GameName})";
        }

        // Optional art has a separate opt-in. Never trade a story character, task or egg for it.
        if (sources is { Extras: not BonusAssets.None })
        {
            var bonus = choices.Where(c => c.CanAdd && CrossoverBonus.IsBonus(c.Kind) &&
                sources.Extras.HasFlag(CrossoverBonus.Flag(c.Kind.SourceClass))).ToList();
            int egg = CrossoverBonus.Pick(bonus.Select(c => c.Kind.SourceClass), seed, creature: false);
            int enemy = CrossoverBonus.Pick(bonus.Select(c => c.Kind.SourceClass), seed, creature: true);
            var lanes = YearOfTheDragonThiefChase.Lanes(main.NewGround?.ThiefChases);
            Spyro2Hunt? hunt = null;
            foreach (var c in bonus.Where(c => c.Kind.SourceClass is CrossoverBonus.Sign or CrossoverBonus.Crate ||
                         c.Kind.SourceClass == egg || c.Kind.SourceClass == enemy).OrderByDescending(c => c.Kind.SourceClass == CrossoverBonus.Sign))
            {
                if (room <= 0) break;
                int cls = c.Kind.SourceClass;
                if (CrossoverBonus.IsJapanese(cls))
                {
                    if (data == null) continue;
                    // The host stores a generated fall plane in sixteenths. Reuse
                    // the main placement margin for the route and for both endpoints.
                    float plane = main.NewGround?.FallHeight / 16f ?? fallHeight;
                    float low = plane > 0 ? plane + FallClearance : float.MinValue;
                    hunt ??= new(FloorOf(data, low).Survey(main.Start?.Position ?? data.Start, requireReturn: true), seed, main.NewGround?.RewardSites);
                    var occupied = objects.Where(Present).Select(At).Concat(taken).Concat(main.Added.Select(o => o.Position))
                        .Concat(YearOfTheDragonEverythingNew.TaskEggsOf(data.Level, main.NewGround).Select(e => e.At)).Concat(YearOfTheDragonTasks.Places(main.NewGround)).ToList();
                    static float D2(Vector3f a, Vector3f b) => (a.X-b.X)*(a.X-b.X) + (a.Y-b.Y)*(a.Y-b.Y);
                    int wanted = cls == egg ? sources.HuntSize : 1;
                    var sites = hunt.Plan(cls == egg, Math.Min(room, wanted), (p, space) => p.Z >= low && lanes.Clear(p, 150) &&
                        !YearOfTheDragonSubDoorways.InApproach(main.NewGround?.SubDoors, p, 96) && occupied.All(q => D2(p, q) >= space * space));
                    if (sites.Count < wanted) notes.Add(cls == egg
                        ? $"Room for {sites.Count} of {wanted} dragonfly eggs on clear return routes."
                        : "No clear flame stance for a guide sign.");
                    foreach (var site in sites)
                    {
                        main.AddForeign(c.Kind.Key, site.At, site.Heading).Random = true;
                        taken.Add(site.At);
                        room--; placed++;
                    }
                    if (sites.Count > 0) kinds.Add(cls == egg ? Plural(sites.Count, c.Kind) : c.Kind.Name);
                    continue;
                }
                if (cls == enemy && !roles.HasFlag(YotdMixRoles.Enemies) ||
                    cls == CrossoverBonus.Crate && !roles.HasFlag(YotdMixRoles.Holders)) continue;
                var candidates = objects.Where(o => Standing(o) && !taken.Contains(At(o)) && (cls switch
                {
                    CrossoverBonus.Crate => Kind(o) == "container" && YotdEdits.GemValues.Contains(Value(o)),
                    _ when cls == enemy => Kind(o) == "enemy" && o.Class == c.DonorClass,
                    _ => false,
                })).ToList();
                if (candidates.Count == 0) continue;
                var pick = rnd.Aside("bonus-" + cls).Pick(candidates);
                Swap(pick, c.Kind, cls == enemy ? null : Value(pick), cls == enemy);
                kinds.Add(c.Kind.Name);
            }
        }
        // Gems and gem holders first: they are remembered, so they take the lowest new numbers.
        if (roles.HasFlag(YotdMixRoles.Gems) && usable.Where(c => c.Kind.Role == YotdForeignRole.Gem).ToList() is { Count: > 0 } gemKinds)
        {
            var own = objects.Where(o => Kind(o) == "gem" && Standing(o) && gemKinds.Any(c => c.Kind.GemValue == Value(o))).ToList();
            int before = swapped;
            Take(own, gemShare ?? (gemSource == RandomGemSource.SpyroTheDragon ? 1 : GemShare));
            foreach (var o in own) Swap(o, gemKinds.First(c => c.Kind.GemValue == Value(o)).Kind, Value(o));
            int count = swapped - before;
            if (count > 0) kinds.Add($"{count} Spyro the Dragon gem{(count == 1 ? "" : "s")}");
        }
        // (Never the metal chest: only a supercharged Spyro breaks it; it stands only at a supercharge track's foot.)
        static ChestGuard.Need Needs(YotdForeignKind k) => k.Game == YotdForeignGame.SpyroTheDragon ? ChestGuard.Needs(k.SourceClass) : ChestGuard.Need.None;
        // A chest that needs dry ground takes the place of one that stands on it (unknown ground: it isn't used).
        Spyro2ScatterFloor? ground = null;
        bool Fits(YotdForeignKind k, YotdAreaObject o) => (Needs(k) & (ChestGuard.Need.Dry | ChestGuard.Need.RoomAbove)) == 0 || data != null && (ground ??= FloorOf(data)).Meets(Needs(k), At(o));
        if (roles.HasFlag(YotdMixRoles.Holders) && usable.Where(c => c.Kind.Role == YotdForeignRole.Holder && c.Kind.Key != YearOfTheDragonSupercharge.MetalChestKind && !Needs(c.Kind).HasFlag(ChestGuard.Need.Key)).ToList() is { Count: > 0 } holderKinds)
        {
            var own = objects.Where(o => Kind(o) == "container" && Standing(o) && YotdEdits.GemValues.Contains(Value(o))).ToList();
            int n = Take(own, sources?.Objects.HasFlag(SourceGames.Spyro3) == false ? 1 : HolderShare);
            // Now and then a locked chest, with its key where a loose gem far from it stood (the chest holds that gem too).
            var locked = usable.FirstOrDefault(c => Needs(c.Kind).HasFlag(ChestGuard.Need.Key))?.Kind;
            var key = usable.FirstOrDefault(c => c.Kind.Game == YotdForeignGame.SpyroTheDragon && c.Kind.SourceClass == ChestGuard.ChestKey)?.Kind;
            // The key only where Spyro walks from his start and back: a gem's place may need a gate, or an ability learnt later.
            Spyro2ScatterSurvey? walked = null;
            bool Walked(YotdAreaObject o)
            {
                walked ??= FloorOf(data!).Survey(main.Start?.Position ?? data!.Start, requireReturn: true);
                return walked.Floor.Under(At(o), 24, 96) is { } cell && walked.Reached(cell);
            }
            if (holderCount >= 3 && locked != null && key != null && data != null && room > 1 && rnd.Aside("locked-chest").Chance(LockedShare) &&
                ChestGuard.LockedPair(own.Where(o => Fits(locked, o) && !taken.Contains(At(o))), objects.Where(o => Kind(o) == "gem" && Standing(o) && !taken.Contains(At(o)) && Fits(locked, o) && Walked(o)), At, Value) is { } pair)
            {
                Swap(pair.Holder, locked, pair.Value); Swap(pair.Gem, key, null);
                own.Remove(pair.Holder); kinds.Add("a locked chest and its key (Spyro the Dragon)");
            }
            // Several kinds of chest and pot (a level without the room for them: one or two), one of them a chest of Spyro the Dragon's
            // that opens in its own way (the owner, 2026-12-23: every ordinary level should show one).
            rnd.Shuffle(holderKinds);
            if (holderKinds.FirstOrDefault(c => OwnWay(c.Kind) && own.Any(o => Fits(c.Kind, o))) is { } first) { holderKinds.Remove(first); holderKinds.Insert(0, first); }
            var pick = holderKinds.Take(Math.Clamp(own.Count, 1, holderCount)).Select(c => c.Kind).ToList();
            var counts = new Dictionary<YotdForeignKind, int>();
            for (int i = 0; i < own.Count && room > 0; i++)
            {
                if (Enumerable.Range(0, pick.Count).Select(j => pick[(i + j) % pick.Count]).FirstOrDefault(x => Fits(x, own[i])) is not { } k) continue;
                Swap(own[i], k, Value(own[i]));
                counts[k] = counts.GetValueOrDefault(k) + 1;
            }
            kinds.AddRange(counts.Select(c => Plural(c.Value, c.Key)));
        }
        // Animals and creatures: up to three kinds each, both games' where they offer some (a level without the memory: one), swapped only for objects of the donor's own kind, each a copy of the very
        // creature it replaces (its settings, the way it wakes and walks, the gems it gives when defeated), so the level's
        // gems still add up and it behaves as that one did (Sunny Villa's rhynocs alone do seven things).
        void Creatures(YotdForeignRole role, string word)
        {
            var options = usable.Where(c => c.Kind.Role == role && c.DonorClass != 0).ToList();
            if (options.Count == 0) return;
            var choice = rnd.Pick(options);
            List<YotdForeignChoice> pick = [choice];
            if (creatureCount > 1)
            {
                var more = options.Where(c => c.Kind.Key != choice.Kind.Key).ToList();
                rnd.Aside("more-" + word).Shuffle(more);
                while (pick.Count < creatureCount && more.Count > 0)
                {
                    var next = more.FirstOrDefault(c => pick.All(p => p.Kind.Game != c.Kind.Game)) ?? more[0];
                    pick.Add(next); more.Remove(next);
                }
            }
            double share = (role == YotdForeignRole.Enemy ? sources?.Enemies : sources?.Objects)?.HasFlag(SourceGames.Spyro3) == false ? 1 : CreatureShare;
            foreach (var job in pick.GroupBy(c => c.DonorClass))
            {
                var own = objects.Where(o => o.Class == job.Key && Standing(o) && Kind(o) == word).ToList();
                int n = Take(own, share);
                var guests = job.Select(c => c.Kind).ToList();
                for (int i = 0; i < own.Count; i++) Swap(own[i], guests[i % guests.Count], null, copyIt: true);
                for (int g = 0; g < guests.Count && g < n; g++) kinds.Add(Plural((n - g + guests.Count - 1) / guests.Count, guests[g]));
            }
        }
        if (roles.HasFlag(YotdMixRoles.Fodder)) Creatures(YotdForeignRole.Fodder, "fodder");
        if (roles.HasFlag(YotdMixRoles.Enemies)) Creatures(YotdForeignRole.Enemy, "enemy");
        if (swapped > 0) notes.Add($"Of the other games' kinds, in place of some of the level's own (doing their jobs, giving the same gems): {string.Join(", ", kinds)}.");
        return new(placed, swapped, kinds, notes);
    }

    private static string Many(string name) => name switch
    {
        _ when name.EndsWith("sheep", StringComparison.Ordinal) => name,
        _ when name.EndsWith('x') || name.EndsWith("ch", StringComparison.Ordinal) => name + "es",
        _ when name.EndsWith("y", StringComparison.Ordinal) && !name.EndsWith("ey", StringComparison.Ordinal) => name[..^1] + "ies",
        _ => name + "s",
    };

    /// <summary>Spyro the Dragon's chests that open in their own way (all but the plain one).</summary>
    internal static bool OwnWay(YotdForeignKind k) => k.Game == YotdForeignGame.SpyroTheDragon && k.SourceClass is 0x0C3 or 0x186 or 0x138 or ChestGuard.SpringChest or ChestGuard.LockedChest;

    /// <summary>The roles to try, most first, when a level can't take all the swaps (memory, texture room, model slots), and the most
    /// kinds of gem holder and of creature: creatures cost the most, then animals; a chest or two outlast even the gems.</summary>
    public static IReadOnlyList<(YotdMixRoles Roles, int Holders, int Creatures)> Fallbacks { get; } =
        [(YotdMixRoles.All, WideHolderKinds, WideCreatureKinds), (YotdMixRoles.All, 3, 1), (YotdMixRoles.Gems | YotdMixRoles.Holders | YotdMixRoles.Fodder, 3, 1),
         (YotdMixRoles.Gems | YotdMixRoles.Holders, WideHolderKinds, 1), (YotdMixRoles.Gems | YotdMixRoles.Holders, 2, 1), (YotdMixRoles.Gems | YotdMixRoles.Holders, 1, 1),
         (YotdMixRoles.Holders, 2, 1), (YotdMixRoles.Holders, 1, 1), (YotdMixRoles.Gems, 1, 1), (YotdMixRoles.None, 1, 1)];

    /// <summary><see cref="Mix"/> with the most roles the level can take: after each try <paramref name="refusal"/> says why
    /// the level as edited can't be written (null: it can); a refused try is taken back and fewer roles are tried. Returns the
    /// report of the try kept and the refusals met on the way.</summary>
    public static (YotdObjectsReport Report, IReadOnlyList<string> Refused) MixWithin(YotdAreaEdits main, IReadOnlyList<YotdAreaObject> objects, IReadOnlyList<YotdForeignChoice> choices,
        long seed, Func<string?> refusal, bool mixObjects = true, RandomGemSource gemSource = RandomGemSource.MatchObjects, RandomSources? sources = null, YearOfTheDragonAreaData? data = null, float fallHeight = 0)
    {
        List<string> refused = [];
        var (changes, foreign) = (Snapshot(main.Objects), main.Foreign.Select(Copy).ToList());
        var exclusive = gemSource == RandomGemSource.SpyroTheDragon;
        var enabled = mixObjects ? YotdMixRoles.All : YotdMixRoles.None;
        if (gemSource is RandomGemSource.Spyro2 or RandomGemSource.YearOfTheDragon) enabled &= ~YotdMixRoles.Gems;
        if (exclusive || gemSource == RandomGemSource.Mixed) enabled |= YotdMixRoles.Gems;
        // (Gems the player asked for are never what gives way.)
        bool gemsWanted = exclusive || gemSource == RandomGemSource.Mixed;
        var attempts = Fallbacks.Where(r => !gemsWanted || r.Roles != YotdMixRoles.Holders).Select(r => r with { Roles = r.Roles & enabled }).Where(r => r.Roles != YotdMixRoles.None).Distinct()
            .Select(r => (r.Roles, r.Holders, r.Creatures, Share: (double?)null)).ToList();
        if (exclusive) attempts.Add((YotdMixRoles.Gems, 1, 1, GemShare));
        if (attempts.Count == 0 && sources is { Extras: not BonusAssets.None }) attempts.Add((YotdMixRoles.None, 1, 1, null));
        // If guest models are too expensive, keep the hunt (then just its eggs)
        // before retrying without bonuses. Never mutate the saved recipe.
        IEnumerable<RandomSources?> Recipes()
        {
            yield return sources;
            if (sources is not { Extras: not BonusAssets.None }) yield break;
            var flags = sources.Extras;
            foreach (var drop in new[] { BonusAssets.Crash, BonusAssets.Signs, BonusAssets.DragonflyEggs })
                if (flags.HasFlag(drop))
                {
                    flags &= ~drop;
                    yield return sources with { Extras = flags };
                }
        }
        // (A try that comes out as one refused already is not asked about again.)
        HashSet<string> met = [];
        string Made() => string.Join(";", main.Foreign.Select(f => $"{f.Kind},{f.Position},{f.GemValue},{f.Donor}"));
        foreach (var recipe in Recipes())
        foreach (var (roles, holders, creatures, share) in attempts)
        {
            main.Objects = Snapshot(changes); main.Foreign = [.. foreign.Select(Copy)];
            var report = Mix(main, objects, choices, seed, roles, gemSource, share, recipe, data, fallHeight, holders, creatures);
            if (report.Swapped + report.Placed == 0 || !met.Add(Made())) continue;
            if (refusal() is not { } why) return (report, refused);
            refused.Add(why);
        }
        main.Objects = changes; main.Foreign = foreign;
        return (new(0, 0, [], []), refused);
    }

    private static List<YotdObjectChange> Snapshot(IEnumerable<YotdObjectChange> changes) => [.. changes.Select(c => new YotdObjectChange
    {
        Index = c.Index, Position = c.Position, Heading = c.Heading, GemValue = c.GemValue, Removed = c.Removed, PlacesFollow = c.PlacesFollow,
    })];

    private static YotdForeignObject Copy(YotdForeignObject o) => new()
    {
        Id = o.Id, Kind = o.Kind, Position = o.Position, Heading = o.Heading, GemValue = o.GemValue, Donor = o.Donor, Random = o.Random, Power = o.Power, SignText = o.SignText, Replaces = o.Replaces,
    };
}
