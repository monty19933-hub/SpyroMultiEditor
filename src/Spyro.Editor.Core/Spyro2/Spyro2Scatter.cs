using System.Text.Json.Serialization;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What Random objects does with an object of a Spyro 2 level.</summary>
public enum Spyro2ScatterRole
{
    /// <summary>Left where it is: characters, orbs and talismans, portals and the exit, Spyro's helpers, the level's
    /// machinery and scenery, bosses, and objects whose code moves pieces of the ground.</summary>
    Fixed,
    /// <summary>A loose gem (class 1).</summary>
    Gem,
    /// <summary>A gem holder that stands on the floor: a basket, a vase or a chest.</summary>
    Holder,
    /// <summary>Fodder (sheep, frogs, ladybirds...): what Sparx eats when Spyro flames it.</summary>
    Fodder,
    Enemy,
}

/// <summary>What Random objects does with a level's enemies or its fodder.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Spyro2ScatterCreatures>))]
public enum Spyro2ScatterCreatures
{
    /// <summary>Placed afresh, the way the game's levels place them (each with its home and path).</summary>
    Arrange,
    /// <summary>Left where they are.</summary>
    Keep,
    /// <summary>Taken out of the level (sent away whole, as the Objects tab's Delete does).</summary>
    TakeOut,
}

/// <summary>Choices for <see cref="Spyro2Scatter.Arrange"/>.</summary>
public sealed record Spyro2ScatterOptions
{
    /// <summary>The same seed gives the same arrangement.</summary>
    public long Seed { get; init; } = 1;
    /// <summary>The share (0-1) of the level's gems, baskets, vases and chests that stays where it is; the rest is placed
    /// afresh.</summary>
    public double KeepTreasure { get; init; }
    public Spyro2ScatterCreatures Enemies { get; init; } = Spyro2ScatterCreatures.Arrange;
    public Spyro2ScatterCreatures Fodder { get; init; } = Spyro2ScatterCreatures.Arrange;
    /// <summary>Place things only where Spyro walks or glides from his start. Off (the default), a level's own ground
    /// also counts the places the game's own gems stand at, and what is walked from them, as reachable: the game reaches
    /// them, some only after Spyro has paid Moneybags or learnt a move. A new ground always uses the walk from the start.</summary>
    public bool FromStartOnly { get; init; }
}

/// <summary>One object placed by <see cref="Spyro2Scatter.Arrange"/> (index in the level's object list, release
/// numbering): where, which way it faces, its gem value (null: not a gem or holder), and the kind of place it went to.</summary>
public sealed record Spyro2ScatterPlacement(int Index, int Class, Spyro2ScatterRole Role, Vector3f Position, int Heading, int? GemValue, Spyro2ScatterWhere At, int Group);

/// <summary>What <see cref="Spyro2Scatter.Arrange"/> came to: the placements (<see cref="ApplyTo"/> writes them into the
/// level's edits), the objects taken out, and in words what was left where it is and why.</summary>
public sealed record Spyro2ScatterResult(Spyro2Level Level, IReadOnlyList<Spyro2ScatterPlacement> Placed, IReadOnlyList<int> TakenOut,
    IReadOnlyList<int> Kept, int Gems, int Groups, IReadOnlyList<string> Words)
{
    /// <summary>The placed objects as moves, turns and gem values (creatures with their homes and paths), and the
    /// creatures taken out, in <paramref name="edits"/> (the edits the arrangement was made from).</summary>
    public void ApplyTo(Spyro2LevelEdits edits)
    {
        if (edits.Level != Level.Index) throw new InvalidDataException($"This arrangement was made for {Level.Name}, not {Spyro2Levels.All[Math.Clamp(edits.Level, 0, Spyro2Levels.Count - 1)].Name}.");
        foreach (var p in Placed)
        {
            var change = edits.Change(p.Index);
            change.Removed = false;
            change.Position = p.Position;
            change.Heading = p.Heading;
            if (p.GemValue is { } v) change.GemValue = v;
            change.PlacesFollow = p.Role is Spyro2ScatterRole.Enemy or Spyro2ScatterRole.Fodder ? true : null;
        }
        foreach (int i in TakenOut) edits.Remove(i);
    }
}

/// <summary>Random objects for the Spyro 2 tab: a level's own gems, baskets, vases and chests, fodder and enemies placed
/// afresh over its current ground (its own, its edited one, or a new ground made with Create › Random Level Here), the
/// way Spyro 2's own levels place theirs (measured by <see cref="Spyro2ScatterStudy"/>):
/// <list type="bullet">
/// <item>a group at a time from the game's own groups (<see cref="Spyro2Arrangements"/>), each at a place of the kind it
/// stands at in the game: in corners and on raised places most of all, by walls, on narrow ways, now and then out in the
/// open; gems in ones, twos and threes and in short lines, baskets and vases in twos and threes by the walls;</item>
/// <item>the better gem colours at the harder places (raised, far along the walk), a group's gems one colour where the
/// level's colours allow; the level's own gem values are dealt out again, so its total stays exactly as it was (400);</item>
/// <item>enemies at their posts facing the way Spyro comes, with their homes and paths moved with them (a creature's path
/// must fit the ground where it goes), fodder in the open and on the ways;</item>
/// <item>only on plain, level floor Spyro reaches on foot, by a held jump or a glide from his start (see
/// <see cref="Spyro2ScatterOptions.FromStartOnly"/>), never in or against a wall, over a drop, in a homeworld's doorways
/// or on the floor before them, nor crowding the level's characters.</item>
/// </list>
/// It writes only through the edits model: moves, turns, gem values and <see cref="Spyro2ObjectChange.PlacesFollow"/>;
/// it adds no objects, so the object numbers, the level's memory and its save marks stay as they were. Refusals are
/// <see cref="InvalidDataException"/>s in words for the user.</summary>
public static partial class Spyro2Scatter
{
    /// <summary>The gem holders Random objects moves: basket (200), vase (201), chest (207). The others stay: the gem
    /// balloons (208) float on strings, the water levels' holder (209) lies in water, Winter Tundra's boulders (680) come
    /// in pieces, and the shared-model holder (128) keeps its own place in its settings.</summary>
    public static readonly IReadOnlySet<int> MovingHolders = new HashSet<int> { 200, 201, 207 };

    /// <summary>Enemies the class catalog files under "other" (named by their models): Glimmer's blue lizards (496).</summary>
    public static readonly IReadOnlySet<int> MoreEnemies = new HashSet<int> { 496 };

    /// <summary>The bosses (never moved; their arenas are not offered anyway).</summary>
    public static readonly IReadOnlySet<int> Bosses = new HashSet<int> { 143, 401, 687, 688 };

    /// <summary>Creatures that live in the water and swim its paths (fish 95, 368 and 415, Mystic Marsh's duck-fish 509,
    /// Aquaria Towers' sharks 156, shark submarine 160 and divers 163, Idol Springs' spotted rays 286): they stay in their
    /// water even where one stands at its edge.</summary>
    public static readonly IReadOnlySet<int> Swimmers = new HashSet<int> { 95, 156, 160, 163, 286, 368, 415, 509 };

    /// <summary>What Random objects does with objects of class <paramref name="cls"/> (before it looks at where each one
    /// stands: only those standing on plain floor move).</summary>
    public static Spyro2ScatterRole Role(int cls)
    {
        if (cls == 1) return Spyro2ScatterRole.Gem;
        if (MovingHolders.Contains(cls)) return Spyro2ScatterRole.Holder;
        if (Bosses.Contains(cls) || Swimmers.Contains(cls)) return Spyro2ScatterRole.Fixed;
        if (MoreEnemies.Contains(cls)) return Spyro2ScatterRole.Enemy;
        return Spyro2Classes.Find(cls).Category switch
        {
            Spyro2ClassCategory.Fodder => Spyro2ScatterRole.Fodder,
            Spyro2ClassCategory.Enemy => Spyro2ScatterRole.Enemy,
            _ => Spyro2ScatterRole.Fixed,
        };
    }

    /// <summary>Why a level can't be arranged (null: it can).</summary>
    public static string? Refusal(Spyro2Level level) => level.Kind switch
    {
        Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld => null,
        Spyro2LevelKind.Speedway => $"{level.Name} is a speedway: its gems come from its targets, not from objects to arrange.",
        Spyro2LevelKind.Boss => $"{level.Name} is a boss arena: it has no gems or creatures of its own to arrange.",
        _ => $"{level.Name} is the bonus level: Random objects arranges the game's ordinary levels and homeworlds.",
    };

    /// <summary>Groups keep this far apart (editor units), measured from their places: Spyro 2's own gems lie 134 units
    /// from the next (half of them), its groups a few hundred.</summary>
    public const float GroupsApart = 300;
    /// <summary>Nothing goes nearer Spyro's start than this, nor nearer a character than <see cref="PeopleRoom"/>.</summary>
    public const float StartRoom = 180, PeopleRoom = 130, ThingRoom = 70;

    /// <summary>Arranges the level's movable objects (see the class summary) over its ground as <paramref name="edits"/>
    /// leave it (null: the level as the game has it). Nothing is changed until <see cref="Spyro2ScatterResult.ApplyTo"/>.</summary>
    public static Spyro2ScatterResult Arrange(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits? edits, Spyro2ScatterOptions? options = null)
    {
        options ??= new();
        if (Refusal(level) is { } no) throw new InvalidDataException(no);
        if (edits is not null && edits.Level != level.Index) throw new InvalidDataException($"These edits belong to {Spyro2Levels.All[Math.Clamp(edits.Level, 0, Spyro2Levels.Count - 1)].Name}, not {level.Name}.");
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var release = Spyro2LevelData.Parse(level, entry);
        Spyro2LevelData now;
        try { now = edits is null || edits.IsEmpty ? release : Spyro2Export.Preview(disc, level, edits).Level; }
        catch (InvalidDataException e) { throw new InvalidDataException($"{level.Name}'s changes can't be written as they are, so there is no ground to arrange on yet: {e.Message}"); }
        var movers = Spyro2TerrainCompiler.MovingClasses(level, Spyro2Levels.ReadOverlay(disc, level));
        return Arrange(level, release, now, edits, options, movers, Spyro2ScatterPlaces.Of(level, entry));
    }

    /// <summary>The arrangement on decoded levels (tests): the release (classes, places, values as the game has them) and
    /// the level as the edits leave it (its ground and where everything is now).</summary>
    public static Spyro2ScatterResult Arrange(Spyro2Level level, Spyro2LevelData release, Spyro2LevelData now, Spyro2LevelEdits? edits, Spyro2ScatterOptions options,
        IReadOnlySet<int>? moving = null, IReadOnlyDictionary<int, List<(int X, int Y, int Z)>>? places = null)
    {
        if (options.KeepTreasure is < 0 or > 1 || double.IsNaN(options.KeepTreasure)) throw new ArgumentOutOfRangeException(nameof(options), "The share of treasure that stays is 0 to 1.");
        moving ??= new HashSet<int>();
        places ??= new Dictionary<int, List<(int X, int Y, int Z)>>();
        string name = level.Name;
        var rnd = new LevelRandom(options.Seed ^ (level.Index * 7919L));
        bool newGround = edits?.NewGround is { IsEmpty: false };
        var floor = Spyro2ScatterFloor.From(now);
        var seeds = newGround || options.FromStartOnly ? null : release.Objects.Where(o => o.Gems > 0).Select(o => o.Position).ToList();
        var survey = floor.Survey(now.Start, seeds);
        if (survey.Walk.Count == 0) throw new InvalidDataException($"{name} has no floor under Spyro's start, so there is nowhere to arrange its objects.");
        List<string> words = [];

        // Each class's height over the floor as the game stands it (most stand on it; a few float a little over it).
        var releaseFloor = Spyro2ScatterFloor.From(release);
        var lift = release.Objects.GroupBy(o => o.Class).ToDictionary(g => g.Key, g =>
        {
            var over = g.Select(o => releaseFloor.Under(o.Position, 16, 120) is { } u && releaseFloor.IsPlain(u) ? o.Position.Z - releaseFloor.Point(u).Z : float.NaN).Where(float.IsFinite).Order().ToList();
            return over.Count == 0 ? 0f : Math.Clamp(over[over.Count / 2], 0, 64);
        });

        // Which objects move. Only the level's own placed objects (copies and objects brought from elsewhere stay), only
        // those still in the level, only the kinds Random objects moves, only where they stand on plain floor now.
        int count = release.Objects.Count;
        var removed = new HashSet<int>(Enumerable.Range(0, count).Where(i => now.Objects[i].Removed || edits?.Find(i)?.Removed == true));
        List<Spyro2Object> treasure = [], enemies = [], fodder = [];
        var stays = new Dictionary<string, List<string>>();
        void Stay(string why, Spyro2Object o) { if (!stays.TryGetValue(why, out var l)) stays[why] = l = []; l.Add(Spyro2Classes.Find(o.Class).Name); }
        var fixedObjects = new List<Spyro2Object>();
        for (int i = 0; i < count; i++)
        {
            if (removed.Contains(i)) continue;
            var o = now.Objects[i] with { Class = release.Objects[i].Class };
            var role = Role(o.Class);
            if (role != Spyro2ScatterRole.Fixed && moving.Contains(o.Class)) role = Spyro2ScatterRole.Fixed;
            if (role == Spyro2ScatterRole.Fixed) { fixedObjects.Add(o); continue; }
            var under = floor.Under(o.Position, up: 16, down: 96 + lift.GetValueOrDefault(o.Class));
            bool standing = under is { } u && floor.IsPlain(u);
            if (!standing)
            {
                fixedObjects.Add(o);
                Stay(role switch
                {
                    Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder => "treasure off dry floor (in or over water, in the air)",
                    _ => "creatures in water or in the air",
                }, o);
                continue;
            }
            (role switch { Spyro2ScatterRole.Enemy => enemies, Spyro2ScatterRole.Fodder => fodder, _ => treasure }).Add(o);
        }

        // The options: what stays, what goes.
        List<int> takenOut = [], kept = [];
        void Creatures(List<Spyro2Object> list, Spyro2ScatterCreatures what, string label)
        {
            if (what == Spyro2ScatterCreatures.Arrange || list.Count == 0) return;
            if (what == Spyro2ScatterCreatures.TakeOut) { takenOut.AddRange(list.Select(o => o.Index)); words.Add($"{list.Count} {label} taken out (an orb that asks Spyro to beat or feed them may then not be won)."); }
            else { kept.AddRange(list.Select(o => o.Index)); fixedObjects.AddRange(list); words.Add($"{list.Count} {label} left where they are."); }
            list.Clear();
        }
        Creatures(enemies, options.Enemies, "enemies");
        Creatures(fodder, options.Fodder, "fodder creatures");
        int keepTreasure = (int)Math.Round(options.KeepTreasure * treasure.Count);
        if (keepTreasure > 0)
        {
            // The treasure that stays: the seed's choice among what stands where Spyro reaches.
            var reachable = treasure.Where(o => floor.Under(o.Position, 16, 96) is { } u && survey.Reached(u)).ToList();
            rnd.Shuffle(reachable);
            foreach (var o in reachable.Take(keepTreasure)) { kept.Add(o.Index); fixedObjects.Add(o); treasure.Remove(o); }
            words.Add($"{Math.Min(keepTreasure, reachable.Count)} of the level's gems, baskets, vases and chests stay where they are, as asked.");
        }

        // The places: plain level floor Spyro reaches, clear of walls, of the start, of doorways and of what stays.
        var taken = new List<(Vector3f P, float Room)>();
        foreach (var o in fixedObjects)
        {
            var c = Spyro2Classes.Find(o.Class);
            float room = c.Category is Spyro2ClassCategory.Npc or Spyro2ClassCategory.Portal ? PeopleRoom : Role(o.Class) == Spyro2ScatterRole.Fixed && !c.Known ? 40 : ThingRoom;
            taken.Add((o.Position, room));
        }
        // Objects added or brought in by the user (after the placed ones) keep their room too.
        for (int i = count; i < now.Objects.Count; i++) if (!now.Objects[i].Removed) taken.Add((now.Objects[i].Position, ThingRoom));
        taken.Add((now.Start, StartRoom));
        bool homeworld = level.IsHomeworld;
        bool Free(Vector3f p, float room) => taken.All(t => Dist2(t.P, p) >= Math.Max(room, t.Room) * Math.Max(room, t.Room)) &&
            (!homeworld || !floor.NearDoorway(p, 420));
        var order = survey.Order.Where(c => survey.Openness(c) >= 1).ToList();
        if (order.Count == 0) throw new InvalidDataException($"Spyro reaches no open floor in {name} from his start, so its objects can't be arranged.");
        var reachedShare = 100.0 * survey.Walk.Count / Math.Max(1, floor.FloorCells);

        // Where Spyro comes from at each place: the way back along the walk (for enemies to face).
        var walkColumns = survey.Walk.GroupBy(w => (w.Key.X, w.Key.Y)).ToDictionary(g => g.Key, g => { var m = g.MinBy(w => w.Value); return (m.Value, m.Key); });
        Vector3f Coming(Vector3f p)
        {
            var (cx, cy) = Spyro2ScatterFloor.CellOf(p.X, p.Y);
            Vector3f? best = null; int bestWalk = int.MaxValue;
            for (int dx = -9; dx <= 9; dx += 3)
                for (int dy = -9; dy <= 9; dy += 3)
                    if (walkColumns.TryGetValue((cx + dx, cy + dy), out var w) && w.Value < bestWalk) { bestWalk = w.Value; best = floor.Point(w.Key); }
            return best is { } b && Dist2(b, p) > 1 ? b : now.Start;
        }

        // Group anchors: every third cell, sorted by kind of place.
        var spotsAt = Enum.GetValues<Spyro2ScatterWhere>().ToDictionary(w => w, _ => new List<(Spyro2ScatterFloor.Place C, Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall)>());
        foreach (var c in order)
        {
            if (c.X % 3 != 0 || c.Y % 3 != 0) continue;
            var q = floor.Point(c);
            if (!Free(q, ThingRoom)) continue;
            var s = survey.Spot(c);
            spotsAt[s.At].Add((c, q, s.FootX, s.FootY, s.OutX, s.OutY, s.Wall));
        }
        // Spyro 2 spreads its treasure along the way through a level, not by floor area (its gems lie a quarter, half and
        // two thirds of the way along at the quartiles over all its levels): each tenth of the walk gets the share of the
        // groups the level's own treasure has there on its own ground (on a new ground an even share), however much floor
        // it has, so a wide start area does not gather them.
        int Tenth(Spyro2ScatterFloor.Place c) => Math.Min(9, (int)(survey.Depth(c) * 10));
        var spotsByTenth = spotsAt.Values.SelectMany(l => l).GroupBy(s => Tenth(s.C)).ToDictionary(g => g.Key, g => g.Count());
        var wantByTenth = new double[10];
        Array.Fill(wantByTenth, 1);
        if (seeds is not null)
            foreach (var o in release.Objects.Where(o => o.Gems > 0))
                if (floor.Under(o.Position, 16, 120) is { } u && survey.Reached(u)) wantByTenth[Tenth(u)] += 1;
        double SpotWeight(Spyro2ScatterFloor.Place c) => wantByTenth[Tenth(c)] / Math.Max(1, spotsByTenth.GetValueOrDefault(Tenth(c)));

        // A creature's places (home, path) moved to a new place must lie over ground and out of walls there.
        bool PathFits(Spyro2Object o, Vector3f at)
        {
            if (!places.TryGetValue(o.Index, out var list)) return true;
            var home = release.Objects[o.Index].WorldPosition;
            foreach (var (x, y, z) in list)
            {
                var p = new Vector3f((x - home.X) / 16f + at.X, (y - home.Y) / 16f + at.Y, (z - home.Z) / 16f + at.Z);
                if (p.X < 0 || p.Y < 0 || p.Z < 0 || p.X >= 16383 || p.Y >= 16383) return false;
                if (floor.Under(p, up: 48, down: 600) is not { } u || !floor.IsPlain(u) || floor.WallNear(p, 12, -30, 40)) return false;
            }
            return true;
        }

        // The arrangement: the game's groups, one at a time, at places of their kind.
        var gemPool = treasure.Where(o => Role(o.Class) == Spyro2ScatterRole.Gem).OrderBy(o => o.Index).ToList();
        var holderPool = treasure.Where(o => Role(o.Class) == Spyro2ScatterRole.Holder).OrderBy(o => o.Index).ToList();
        var enemyPool = enemies.OrderBy(o => o.Index).ToList();
        var fodderPool = fodder.OrderBy(o => o.Index).ToList();
        int gem0 = gemPool.Count, holder0 = holderPool.Count, enemy0 = enemyPool.Count, fodder0 = fodderPool.Count;
        List<(Spyro2Object O, Vector3f P, int Heading, Spyro2ScatterWhere At, int Group, double Hard)> placed = [];
        int group = 0;
        double Hardness(Spyro2ScatterFloor.Place c, Spyro2ScatterWhere at) =>
            (survey.Raised(c) ? 0.6 : 0) + 0.7 * survey.Depth(c) + (at == Spyro2ScatterWhere.Corner ? 0.15 : 0) + (survey.Openness(c) <= 1 ? 0.15 : 0);
        Vector3f Stand(Spyro2Object o, float x, float y, float z) => new(x, y, z + lift.GetValueOrDefault(o.Class));
        bool Clear(Vector3f at, char kind) => kind switch
        {
            'g' => !floor.WallNear(at, 20, 6, 60) && Free(at, 50),
            'E' => !floor.WallNear(at, 48, 10, 80) && Free(at, 110),
            'A' => !floor.WallNear(at, 40, 10, 80) && Free(at, 90),
            _ => !floor.WallNear(at, 30, 10, 70) && Free(at, ThingRoom),
        };
        // Where a member would stand: plain level floor within 24 units of the anchor's height, open all round.
        Vector3f? Ground(float x, float y, float z)
        {
            if (floor.Under(new(x, y, z + 30), up: 0, down: 54) is not { } u || !floor.IsPlain(u) || !floor.IsLevel(u) || !survey.Reached(u) || survey.Openness(u) < 1) return null;
            var p = floor.Point(u);
            return Math.Abs(p.Z - z) <= 24 ? new(x, y, p.Z) : null;
        }
        Spyro2Object? Take(char kind, Vector3f at)
        {
            switch (kind)
            {
                case 'g': return gemPool.Count > 0 ? gemPool[0] : null;
                case 'E': return enemyPool.FirstOrDefault(o => PathFits(o, Stand(o, at.X, at.Y, at.Z)));
                case 'A': return fodderPool.FirstOrDefault(o => PathFits(o, Stand(o, at.X, at.Y, at.Z)));
                default:
                    int want = kind switch { 'V' => 201, 'C' => 207, _ => 200 };
                    return holderPool.FirstOrDefault(o => o.Class == want) ?? holderPool.FirstOrDefault();
            }
        }
        void Put(Spyro2Object o, Vector3f p, int heading, Spyro2ScatterWhere at, int g, double hard)
        {
            placed.Add((o, p, heading, at, g, hard));
            gemPool.Remove(o); holderPool.Remove(o); enemyPool.Remove(o); fodderPool.Remove(o);
            taken.Add((p, Role(o.Class) switch { Spyro2ScatterRole.Gem => 40, Spyro2ScatterRole.Enemy => 120, Spyro2ScatterRole.Fodder => 80, _ => 60 }));
        }
        double Need(char k) => k switch
        {
            'g' => gemPool.Count / (double)Math.Max(1, gem0), 'E' => enemyPool.Count / (double)Math.Max(1, enemy0),
            'A' => fodderPool.Count / (double)Math.Max(1, fodder0), _ => holderPool.Count / (double)Math.Max(1, holder0),
        };
        // The kinds of place groups stand at, as often as the game's groups stand there.
        var share = Enum.GetValues<Spyro2ScatterWhere>().Select(w => (w, (double)Spyro2Arrangements.By[w].Count())).Where(x => x.Item2 > 0).ToList();
        for (int tries = 0; tries < 1500 && gemPool.Count + holderPool.Count + enemyPool.Count + fodderPool.Count > 0; tries++)
        {
            var kinds = share.Where(k => spotsAt[k.w].Count > 0).ToList();
            if (kinds.Count == 0) break;
            var where = rnd.Pick<Spyro2ScatterWhere>(kinds);
            var spots = spotsAt[where];
            var spot = rnd.Pick<(Spyro2ScatterFloor.Place C, Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall)>([.. spots.Select(s => (s, SpotWeight(s.C)))]);
            var pool = Spyro2Arrangements.By[where].Select(a => (a, 0.01 + Math.Pow(a.Members.Average(m => Need(m.Kind)), 2))).ToList();
            var arrangement = rnd.Pick<Spyro2Arrangements.Arrangement>(pool);
            List<(Spyro2Arrangements.Member M, Vector3f P)>? stood = null;
            foreach (bool mirror in rnd.Chance(0.5) ? new[] { false, true } : [true, false])
            {
                stood = Fit(arrangement, spot, mirror, rnd.NextDouble() * Math.PI * 2);
                if (stood != null) break;
            }
            if (stood == null) continue;
            int id = group++;
            double hard = Hardness(spot.C, where);
            foreach (var (m, at) in stood)
            {
                if (Take(m.Kind, at) is not { } o) continue;
                var p = Stand(o, at.X, at.Y, at.Z);
                int heading = Role(o.Class) switch
                {
                    Spyro2ScatterRole.Enemy => Facing(p, Coming(p)),
                    Spyro2ScatterRole.Fodder => rnd.Next(256),
                    Spyro2ScatterRole.Holder => spot.Wall ? Facing(p, new(p.X + spot.OutX * 100, p.Y + spot.OutY * 100, p.Z)) : rnd.Next(256),
                    _ => release.Objects[o.Index].Heading,
                };
                Put(o, p, heading, where, id, hard);
            }
            foreach (var list in spotsAt.Values) list.RemoveAll(o => Dist2(o.P, spot.P) < GroupsApart * GroupsApart);
        }
        int groups = group;

        // One arrangement at one place, turned one way: where each member would stand (null: most of it does not fit).
        List<(Spyro2Arrangements.Member M, Vector3f P)>? Fit(Spyro2Arrangements.Arrangement a, (Spyro2ScatterFloor.Place C, Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall) spot, bool mirror, double turn)
        {
            bool fromWall = a.FromWall && spot.Wall;
            float ox = spot.OutX, oy = spot.OutY;
            if (!fromWall) { ox = (float)Math.Cos(turn); oy = (float)Math.Sin(turn); }
            float tx = -oy, ty = ox, baseX = fromWall ? spot.FootX : spot.P.X, baseY = fromWall ? spot.FootY : spot.P.Y;
            double middle = fromWall ? 0 : a.FromWall ? a.MiddleV : 0;
            List<(Spyro2Arrangements.Member, Vector3f)> fitted = [];
            int wanted = 0;
            var claimed = new Dictionary<char, int>();
            foreach (var m in a.Members)
            {
                char k = m.Kind is 'B' or 'V' or 'C' ? 'B' : m.Kind;
                int left = k switch { 'g' => gemPool.Count, 'E' => enemyPool.Count, 'A' => fodderPool.Count, _ => holderPool.Count } - claimed.GetValueOrDefault(k);
                if (left <= 0) continue;
                wanted++;
                float u = mirror ? -m.U : m.U, v = (float)(m.V - middle);
                float x = baseX + u * tx + v * ox, y = baseY + u * ty + v * oy;
                if (Ground(x, y, spot.P.Z) is not { } at || !Clear(at, m.Kind) || fitted.Any(f => Dist2(f.Item2, at) < 40 * 40)) continue;
                fitted.Add((m, at));
                claimed[k] = claimed.GetValueOrDefault(k) + 1;
            }
            return wanted > 0 && fitted.Count >= Math.Max(1, (int)Math.Ceiling(0.7 * wanted)) ? fitted : null;
        }

        // What no group took: one at a time at a place of the kind its own kind stands at most in the game.
        var lone = new (List<Spyro2Object> Pool, Spyro2ScatterWhere[] Prefer, char Kind)[]
        {
            (holderPool, [Spyro2ScatterWhere.Corner, Spyro2ScatterWhere.Raised, Spyro2ScatterWhere.Wall], 'B'),
            (enemyPool, [Spyro2ScatterWhere.Way, Spyro2ScatterWhere.Open, Spyro2ScatterWhere.Wall, Spyro2ScatterWhere.Corner, Spyro2ScatterWhere.Raised], 'E'),
            (fodderPool, [Spyro2ScatterWhere.Open, Spyro2ScatterWhere.Way, Spyro2ScatterWhere.Corner], 'A'),
            (gemPool, [Spyro2ScatterWhere.Corner, Spyro2ScatterWhere.Raised, Spyro2ScatterWhere.Way, Spyro2ScatterWhere.Wall, Spyro2ScatterWhere.Open], 'g'),
        };
        foreach (var (pool, prefer, kind) in lone)
        {
            // In the order of the kinds of place it prefers, and along the walk as the groups are (a random order
            // weighted by each place's share).
            var candidates = order.Where(c => (c.X + c.Y) % 2 == 0).Select(c => (C: c, Key: Math.Pow(rnd.NextDouble(), 1.0 / SpotWeight(c)))).ToList();
            candidates = [.. candidates.OrderBy(c => Array.IndexOf(prefer, survey.Spot(c.C).At) is int k && k >= 0 ? k : prefer.Length).ThenByDescending(c => c.Key)];
            foreach (var (c, _) in candidates)
            {
                if (pool.Count == 0) break;
                var at = floor.Point(c);
                if (!Clear(at, kind) || Take(kind, at) is not { } o) continue;
                var p = Stand(o, at.X, at.Y, at.Z);
                var s = survey.Spot(c);
                Put(o, p, kind == 'E' ? Facing(p, Coming(p)) : kind == 'g' ? release.Objects[o.Index].Heading : rnd.Next(256), s.At, group++, Hardness(c, s.At));
            }
        }
        foreach (var o in gemPool.Concat(holderPool).Concat(enemyPool).Concat(fodderPool)) { kept.Add(o.Index); Stay("no room left for them", o); }

        // Gem values: the level's own, dealt out again (so the total stays exactly), the better ones to the harder groups.
        var values = new Dictionary<int, int>();
        Deal(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Gem).ToList(), values, rnd);
        Deal(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Holder && p.O.Byte50 is 1 or 2 or 5 or 10 or 25).ToList(), values, rnd);
        int before = now.Objects.Take(count).Where((o, i) => !removed.Contains(i)).Sum(o => o.Gems);
        int after = now.Objects.Take(count).Where((o, i) => !removed.Contains(i)).Sum(o => values.TryGetValue(o.Index, out int v) ? v : o.Gems);
        if (before != after) throw new InvalidOperationException($"Random objects changed {name}'s gems from {before} to {after}.");

        var result = placed.Select(p => new Spyro2ScatterPlacement(p.O.Index, p.O.Class, Role(p.O.Class), p.P, p.Heading,
            values.TryGetValue(p.O.Index, out int v) ? v : null, p.At, p.Group)).OrderBy(p => p.Index).ToList();

        // In words: what was placed, what stays and why.
        // The level's whole total: its own objects (with their values dealt out again) and the copies and objects brought from
        // other levels after them, which stay where the user put them.
        int gems = now.Objects.Take(count).Where((o, i) => !removed.Contains(i)).Sum(o => values.TryGetValue(o.Index, out int v) ? v : o.Gems)
            + now.Objects.Skip(count).Where(o => !o.Removed).Sum(o => o.Gems);
        var byRole = result.GroupBy(p => p.Role).ToDictionary(g => g.Key, g => g.Count());
        words.Insert(0, $"{name}: {byRole.GetValueOrDefault(Spyro2ScatterRole.Gem)} gems, {byRole.GetValueOrDefault(Spyro2ScatterRole.Holder)} baskets, vases and chests, {byRole.GetValueOrDefault(Spyro2ScatterRole.Enemy)} enemies and {byRole.GetValueOrDefault(Spyro2ScatterRole.Fodder)} fodder placed afresh in {groups} groups, the way Spyro 2's own levels place them. Its gems still add up to {gems}.");
        if (newGround || options.FromStartOnly) words.Add($"Everything is where Spyro walks or glides to from his start ({reachedShare:0}% of the level's floor).");
        else words.Add($"Everything is where Spyro walks or glides to from his start or from the places the game's own gems stood (some of those only after paying Moneybags or learning a move); {reachedShare:0}% of the level's floor.");
        var why = new List<string>();
        var people = fixedObjects.Where(o => Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc).Select(o => Spyro2Classes.Find(o.Class).Name).Distinct().ToList();
        if (people.Count > 0) why.Add($"the characters ({string.Join(", ", people.Take(6))}{(people.Count > 6 ? ", …" : "")}), who talk, sell, teach or give orbs where they stand, and whatever they sell (Moneybags' bridges and gates are part of him or of the ground)");
        if (fixedObjects.Any(o => Spyro2Classes.Find(o.Class).Category is Spyro2ClassCategory.Portal or Spyro2ClassCategory.Orb or Spyro2ClassCategory.Talisman))
            why.Add("the exit vortex, portals, orbs and talismans");
        if (fixedObjects.Any(o => moving.Contains(o.Class))) why.Add("objects that move pieces of the ground (lifts, bridges)");
        var holdersStay = fixedObjects.Where(o => o.Gems > 0 && Role(o.Class) == Spyro2ScatterRole.Fixed).Select(o => Spyro2Classes.Find(o.Class).Name).Distinct().ToList();
        if (holdersStay.Count > 0) why.Add($"the gem holders that float, lie in water or come in pieces ({string.Join(", ", holdersStay)}), with their gems");
        var others = fixedObjects.Where(o => Role(o.Class) == Spyro2ScatterRole.Fixed && Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Other).Select(o => Spyro2Classes.Find(o.Class)).ToList();
        if (others.Count > 0)
        {
            var named = others.Where(c => c.Known && c.Id != 3).Select(c => c.Name).Distinct().ToList();
            why.Add("Spyro's helpers, the level's unseen controllers, its scenery and machinery" + (named.Count > 0 ? $" ({string.Join(", ", named.Take(6))}{(named.Count > 6 ? ", …" : "")})" : "") +
                (others.Any(c => c.Id == 559) ? ", and the little red creatures, which live in their holes" : ""));
        }
        if (fixedObjects.Any(o => Bosses.Contains(o.Class))) why.Add("bosses");
        var swimmers = fixedObjects.Where(o => Swimmers.Contains(o.Class)).Select(o => Spyro2Classes.Find(o.Class).Name).Distinct().ToList();
        if (swimmers.Count > 0) why.Add($"creatures that live in the water ({string.Join(", ", swimmers)})");
        words.Add("Left where they are: " + string.Join("; ", why) + ".");
        foreach (var (reason, names) in stays.OrderBy(s => s.Key))
            words.Add($"Also left where they are, {reason}: {string.Join(", ", names.GroupBy(n => n).Select(g => g.Count() > 1 ? $"{g.Count()} × {g.Key}" : g.Key).Take(8))}.");
        return new(level, result, takenOut, kept, gems, groups, words);
    }

    /// <summary>The gem values of <paramref name="items"/> dealt out again among them: the same values (so the same
    /// total), the better ones more often to the harder groups (Spyro 2's own lean that way only a little: its gems are
    /// worth 2.0 by walls and 2.4 on raised places on average, 2.3 near the start and 2.5 at the end), and a group's gems
    /// one colour where the values allow (68% of the game's groups are).</summary>
    private static void Deal(List<(Spyro2Object O, Vector3f P, int Heading, Spyro2ScatterWhere At, int Group, double Hard)> items, Dictionary<int, int> values, LevelRandom rnd)
    {
        if (items.Count == 0) return;
        var bag = items.Select(i => i.O.Byte50).OrderByDescending(v => v).ToList();
        var groups = items.GroupBy(i => i.Group).Select(g => (Items: g.ToList(), Hard: g.Average(i => i.Hard) + rnd.NextDouble() * 1.6))
            .OrderByDescending(g => g.Hard).ToList();
        foreach (var (members, _) in groups)
        {
            int k = members.Count;
            // The best value left, as one colour when enough of it (or of the nearest colour) is left for the group.
            int target = bag[0];
            var colour = bag.GroupBy(v => v).Where(g => g.Count() >= k).OrderBy(g => Math.Abs(g.Key - target)).ThenByDescending(g => g.Key).Select(g => (int?)g.Key).FirstOrDefault();
            foreach (var m in members.OrderByDescending(m => m.Hard))
            {
                int pick = colour is { } c && bag.Contains(c) ? c : bag.OrderBy(v => Math.Abs(v - target)).First();
                bag.Remove(pick);
                values[m.O.Index] = pick;
            }
        }
    }

    private static float Dist2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z) / 4;

    /// <summary>The heading byte that turns an object at <paramref name="from"/> to face <paramref name="to"/>.</summary>
    public static int Facing(Vector3f from, Vector3f to) => (int)Math.Round(Math.Atan2(to.Y - from.Y, to.X - from.X) / (2 * Math.PI) * 256) & 0xFF;
}
