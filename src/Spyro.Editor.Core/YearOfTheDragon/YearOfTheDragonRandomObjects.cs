using Spyro.Editor.Core.Generation;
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

    /// <summary>The floors and walls of an area's collision (its kinds' liquids and doorways marked), leaving out every
    /// triangle lying wholly under <paramref name="lowest"/>.</summary>
    public static Spyro2ScatterFloor FloorOf(YearOfTheDragonAreaData data, float lowest = float.MinValue)
    {
        var kinds = data.GroundKinds;
        return new(data.Collision.Where(t => MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)) >= lowest).Select(t =>
        {
            var ground = t.Water ? Spyro2ScatterFloor.Ground.Water : t.Kind >= 0 && t.Kind < kinds.Count ? kinds[t.Kind].Type switch
            {
                0 or 1 or SuperchargeGround.KindType => Spyro2ScatterFloor.Ground.Hazard, 6 => Spyro2ScatterFloor.Ground.Doorway, _ => Spyro2ScatterFloor.Ground.Plain,
            } : Spyro2ScatterFloor.Ground.Plain;
            return (t.A, t.B, t.C, ground);
        }));
    }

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
        Unmix(main);
        bool own = main.NewGround is null or { IsEmpty: true };
        var start = main.Start?.Position ?? data.Start;
        int heading = main.Start?.Heading ?? data.StartHeading;
        // A homeworld's doorway markers and a friend's level's friend stay where the level (or its new ground) has them:
        // in the doorways' openings, ahead of the start.
        int? friend = YearOfTheDragonTerrainCompiler.FriendClass(data.Level);
        var objects = data.Objects.Where(o => o.Class != YearOfTheDragonTerrainCompiler.DoorwayMarker && o.Class != friend)
            .Where(o => own ? OwnGroundRoles.Contains(YearOfTheDragonNewGroundObjects.Role(o)) : YearOfTheDragonNewGroundObjects.Role(o) is not "start" and not "helper")
            .Where(o => main.NewGround?.OnThiefChase(o.Index) != true)
            .Where(o => own || !YearOfTheDragonEverythingNew.ThiefClasses.Contains(o.Class) || main.Find(o.Index)?.Removed != true)
            // A spot the new ground left out because it hid an egg (Lost Fleet's treasure) stays out: its egg lies to pick up.
            .Where(o => own || !(YearOfTheDragonEverythingNew.EggHolders.TryGetValue(data.Level.Index, out var holder) && holder.Class == o.Class && main.Objects.Any(c => c.Index == o.Index && c.Removed))).ToList();
        List<string> notes = [];
        var floor = FloorOf(data, fallHeight > 0 ? fallHeight + FallClearance : float.MinValue);
        var placed = YearOfTheDragonNewGroundObjects.Place(objects, floor, start, heading, seed, data.Level.Name, notes, level: data.Level.Index);
        foreach (var p in placed)
        {
            var change = main.Change(p.Index);
            change.Removed = false;
            change.Position = p.Position;
            change.Heading = p.Heading;
            change.PlacesFollow = p.PlacesFollow ? true : null;
        }
        notes.Add(own
            ? $"{placed.Count} of {data.Level.Name}'s gems, gem holders, animals and creatures were placed afresh over its own ground; its eggs, people and everything else stay where the game puts them."
            : $"{placed.Count} of {data.Level.Name}'s objects were placed afresh over its new ground.");
        return new(placed.Count, 0, [], notes);
    }

    /// <summary>How far (editor units, across and up) an object of another game may stand from the place of the object its swap
    /// took out and still be known as that swap: the grounding pass stands it on the floor, a step at most from there.</summary>
    public const float UnmixReach = 128;

    /// <summary>Takes back the swaps of an earlier <see cref="Mix"/>: the other games' objects swapped in go and the level's own
    /// objects taken out for them come back. A swap is known by its place: the object taken out stood where the other game's
    /// stands, or within <see cref="UnmixReach"/> of it (the nearest, the creature it copies first), as the grounding pass may
    /// have stood it a few units off (a swap left behind kept its gems: a level made again then held more gems than the game
    /// counts, and Create BIN refused it; seen 2026-11-29, Sunrise Spring made again the same way, 420 of 400). Objects of
    /// other games added by hand (Add Object) stay.</summary>
    public static void Unmix(YotdAreaEdits main)
    {
        var removed = main.Objects.Where(c => c.Removed && c.Position is not null).ToList();
        var foreign = main.Foreign.ToList();
        List<(YotdForeignObject Foreign, YotdObjectChange Change)> pairs = [];
        foreach (var f in main.Foreign)
            if (removed.FirstOrDefault(c => c.Position == f.Position) is { } exact) { pairs.Add((f, exact)); removed.Remove(exact); foreign.Remove(f); }
        static float Off(YotdForeignObject f, YotdObjectChange c) =>
            MathF.Abs(c.Position!.Value.Z - f.Position.Z) > UnmixReach ? float.MaxValue : MathF.Sqrt(MathF.Pow(c.Position.Value.X - f.Position.X, 2) + MathF.Pow(c.Position.Value.Y - f.Position.Y, 2));
        foreach (var (f, c, _) in foreign.SelectMany(f => removed.Select(c => (f, c, d: Off(f, c)))).Where(x => x.d <= UnmixReach)
                     .OrderBy(x => x.f.Donor == x.c.Index ? 0 : 1).ThenBy(x => x.d).ToList())
            if (foreign.Contains(f) && removed.Contains(c)) { pairs.Add((f, c)); foreign.Remove(f); removed.Remove(c); }
        foreach (var (f, c) in pairs) { c.Removed = false; main.Foreign.Remove(f); }
    }

    /// <summary>Swaps some of the main area's own objects for kinds of the other games (<paramref name="choices"/>: what the
    /// level can take, <see cref="YearOfTheDragonForeignWriter.ForArea"/>), the roles in <paramref name="roles"/>, by
    /// <paramref name="seed"/>. <paramref name="objects"/> is the area's objects as released (their numbers).</summary>
    public static YotdObjectsReport Mix(YotdAreaEdits main, IReadOnlyList<YotdAreaObject> objects, IReadOnlyList<YotdForeignChoice> choices, long seed, YotdMixRoles roles = YotdMixRoles.All, RandomGemSource gemSource = RandomGemSource.MatchObjects, double? gemShare = null)
    {
        if (main.Area != 0) throw new ArgumentException("Objects of other games come into a level's main area.", nameof(main));
        var rnd = new LevelRandom(seed ^ 0x464F_5245);
        List<string> kinds = [], notes = [];
        int swapped = 0;
        // Room: the game remembers collected gems and gem holders among an area's first 255 objects, and counts defeated
        // objects among its first 256; the swaps come after its objects and the copies added before.
        int room = YearOfTheDragonLevelWriter.MaxRememberedIndex + 1 - objects.Count - main.Added.Count - main.Foreign.Count - (main.NewGround?.TaskEggs?.Count ?? 0);
        var usable = choices.Where(c => c.CanAdd).ToList();
        bool Standing(YotdAreaObject o) => main.Find(o.Index) is not { Removed: true } && main.NewGround?.OnThiefChase(o.Index) != true;
        Vector3f At(YotdAreaObject o) => main.Find(o.Index)?.Position ?? o.Position;
        int Heading(YotdAreaObject o) => main.Find(o.Index)?.Heading ?? o.Heading;
        int Value(YotdAreaObject o) => main.Find(o.Index)?.GemValue ?? o.Byte50;
        string Kind(YotdAreaObject o) => YearOfTheDragonClasses.Find(o.Class).Kind;
        // Positions already taken by another game's object (two swaps never share a place).
        var taken = main.Foreign.Select(f => f.Position).ToHashSet();

        int Take(List<YotdAreaObject> candidates, double share)
        {
            if (candidates.Count == 0 || room <= 0) return 0;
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
        if (roles.HasFlag(YotdMixRoles.Holders) && usable.Where(c => c.Kind.Role == YotdForeignRole.Holder && c.Kind.Key != YearOfTheDragonSupercharge.MetalChestKind).ToList() is { Count: > 0 } holderKinds)
        {
            var own = objects.Where(o => Kind(o) == "container" && Standing(o) && YotdEdits.GemValues.Contains(Value(o))).ToList();
            int n = Take(own, HolderShare);
            // One or two kinds of chest or pot.
            rnd.Shuffle(holderKinds);
            var pick = holderKinds.Take(own.Count > 3 ? 2 : 1).Select(c => c.Kind).ToList();
            var counts = new Dictionary<YotdForeignKind, int>();
            for (int i = 0; i < own.Count; i++)
            {
                var k = pick[i % pick.Count];
                Swap(own[i], k, Value(own[i]));
                counts[k] = counts.GetValueOrDefault(k) + 1;
            }
            kinds.AddRange(counts.Select(c => Plural(c.Value, c.Key)));
        }
        // Animals and creatures: one kind each, swapped only for objects of the donor's own kind, each a copy of the very
        // creature it replaces (its settings, the way it wakes and walks, the gems it gives when defeated), so the level's
        // gems still add up and it behaves as that one did (Sunny Villa's rhynocs alone do seven things).
        void Creatures(YotdForeignRole role, string word)
        {
            var options = usable.Where(c => c.Kind.Role == role && c.DonorClass != 0).ToList();
            if (options.Count == 0) return;
            var choice = rnd.Pick(options);
            var own = objects.Where(o => o.Class == choice.DonorClass && Standing(o) && Kind(o) == word).ToList();
            int n = Take(own, CreatureShare);
            foreach (var o in own) Swap(o, choice.Kind, null, copyIt: true);
            if (n > 0) kinds.Add(Plural(n, choice.Kind));
        }
        if (roles.HasFlag(YotdMixRoles.Fodder)) Creatures(YotdForeignRole.Fodder, "fodder");
        if (roles.HasFlag(YotdMixRoles.Enemies)) Creatures(YotdForeignRole.Enemy, "enemy");
        if (swapped > 0) notes.Add($"Of the other games' kinds, in place of some of the level's own (doing their jobs, giving the same gems): {string.Join(", ", kinds)}.");
        return new(0, swapped, kinds, notes);
    }

    private static string Many(string name) => name switch
    {
        _ when name.EndsWith("sheep", StringComparison.Ordinal) => name,
        _ when name.EndsWith('x') || name.EndsWith("ch", StringComparison.Ordinal) => name + "es",
        _ when name.EndsWith("y", StringComparison.Ordinal) && !name.EndsWith("ey", StringComparison.Ordinal) => name[..^1] + "ies",
        _ => name + "s",
    };

    /// <summary>The roles to try, most first, when a level can't take all the swaps (memory, texture room, model slots):
    /// creatures cost the most, then animals, then gem holders.</summary>
    public static IReadOnlyList<YotdMixRoles> Fallbacks { get; } =
        [YotdMixRoles.All, YotdMixRoles.Gems | YotdMixRoles.Holders | YotdMixRoles.Fodder, YotdMixRoles.Gems | YotdMixRoles.Holders, YotdMixRoles.Gems, YotdMixRoles.None];

    /// <summary><see cref="Mix"/> with the most roles the level can take: after each try <paramref name="refusal"/> says why
    /// the level as edited can't be written (null: it can); a refused try is taken back and fewer roles are tried. Returns the
    /// report of the try kept and the refusals met on the way.</summary>
    public static (YotdObjectsReport Report, IReadOnlyList<string> Refused) MixWithin(YotdAreaEdits main, IReadOnlyList<YotdAreaObject> objects, IReadOnlyList<YotdForeignChoice> choices,
        long seed, Func<string?> refusal, bool mixObjects = true, RandomGemSource gemSource = RandomGemSource.MatchObjects)
    {
        List<string> refused = [];
        var (changes, foreign) = (Snapshot(main.Objects), main.Foreign.Select(Copy).ToList());
        var exclusive = gemSource == RandomGemSource.SpyroTheDragon;
        var enabled = mixObjects ? YotdMixRoles.All : YotdMixRoles.None;
        if (gemSource is RandomGemSource.Spyro2 or RandomGemSource.YearOfTheDragon) enabled &= ~YotdMixRoles.Gems;
        if (exclusive || gemSource == RandomGemSource.Mixed) enabled |= YotdMixRoles.Gems;
        var attempts = Fallbacks.Select(r => r & enabled).Where(r => r != YotdMixRoles.None).Distinct()
            .Select(r => (Roles: r, Share: (double?)null)).ToList();
        if (exclusive) attempts.Add((YotdMixRoles.Gems, GemShare));
        foreach (var (roles, share) in attempts)
        {
            main.Objects = Snapshot(changes); main.Foreign = [.. foreign.Select(Copy)];
            var report = Mix(main, objects, choices, seed, roles, gemSource, share);
            if (report.Swapped == 0) continue;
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
        Id = o.Id, Kind = o.Kind, Position = o.Position, Heading = o.Heading, GemValue = o.GemValue, Donor = o.Donor, Random = o.Random,
    };
}
