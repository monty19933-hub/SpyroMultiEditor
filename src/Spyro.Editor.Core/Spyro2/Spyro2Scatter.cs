using System.Text.Json.Serialization;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Universal;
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
    /// <summary>How many orbs and talismans will be laid out on a new ground (null: as many as its own tasks lose).</summary>
    public int? Rewards { get; init; }
    public Spyro2ScatterCreatures Enemies { get; init; } = Spyro2ScatterCreatures.Arrange;
    public Spyro2ScatterCreatures Fodder { get; init; } = Spyro2ScatterCreatures.Arrange;
    /// <summary>Place things only where Spyro walks or glides from his start. Off (the default), a level's own ground
    /// also counts the places the game's own gems stand at, and what is walked from them, as reachable: the game reaches
    /// them, some only after Spyro has paid Moneybags or learnt a move. A new ground always uses the walk from the start.</summary>
    public bool FromStartOnly { get; init; }
    /// <summary>Use round trips from the real start when sampling candidate sites for collectibles.</summary>
    public bool RequireReturn { get; init; }
    /// <summary>Objects from both games: Spyro the Dragon's kinds the level can take (<see cref="Spyro2Spyro1Catalog.ForLevel"/>;
    /// null or empty: the level's own only, as before). Its creatures join the level's own in the game's groups (a few
    /// enemies and animals), and a share of the treasure groups (<see cref="Spyro1Share"/>) become Spyro the Dragon's gems,
    /// baskets and chests holding the same gems as the level's own they stand in for, so the level's gems still add up.</summary>
    public IReadOnlyList<Spyro2Spyro1Choice>? Spyro1 { get; init; }
    /// <summary>The share (0-1) of the arranged groups of gems and holders that become Spyro the Dragon's.</summary>
    public double Spyro1Share { get; init; } = 0.35;
    /// <summary>Which of Spyro the Dragon's jobs come in (for the back-off when the level has no room for them all).</summary>
    public bool Spyro1Gems { get; init; } = true;
    public RandomSources? Sources { get; init; }
    public RandomGemSource GemSource { get; init; }
    internal double? GemImportShare { get; init; }
    public bool Spyro1Holders { get; init; } = true;
    /// <summary>All the kinds of chest the level can take, in turn, and now and then a locked chest with its key; off: one kind for each
    /// of Spyro 2's own (<see cref="Spyro2Scatter.Spyro1HolderClass"/>).</summary>
    public bool Spyro1WideHolders { get; init; } = true;
    /// <summary>The most kinds of his chests in the level (a level short of room: fewer, those that open in their own way before the
    /// plain one; a locked chest with its key from three on).</summary>
    public int Spyro1ChestKinds { get; init; } = 5;
    /// <summary>The most kinds of his enemies, and of his animals.</summary>
    public int Spyro1CreatureKinds { get; init; } = 3;
    public bool Spyro1Enemies { get; init; } = true;
    public bool Spyro1Fodder { get; init; } = true;
    /// <summary>A few of the level's loose gems on the bottoms of its deep water, next to where Spyro walks (a random level's
    /// lakes): only a dive reaches them. Off (the default): every gem on dry floor, as before.</summary>
    public bool UnderWater { get; init; }
}

/// <summary>A Spyro the Dragon object Random objects brings into a Spyro 2 level (both games): its class, the level its
/// model comes from, where it stands, which way it faces, the gems it is or holds, its group, and the level's own gem or
/// holder it stands in for (null: an added creature).</summary>
public sealed record Spyro2ScatterBrought(int Spyro1Class, string SourceLevel, Vector3f Position, int Heading, int? GemValue, int Group, int? Replaces)
{
    /// <summary>The gems the level's own one was dealt, where they are not <see cref="GemValue"/>: a locked chest holds its own and those of
    /// the gem its key lies in place of.</summary>
    public int? OwnGems { get; init; }
}

/// <summary>One object placed by <see cref="Spyro2Scatter.Arrange"/> (index in the level's object list, release
/// numbering): where, which way it faces, its gem value (null: not a gem or holder), and the kind of place it went to.</summary>
public sealed record Spyro2ScatterPlacement(int Index, int Class, Spyro2ScatterRole Role, Vector3f Position, int Heading, int? GemValue, Spyro2ScatterWhere At, int Group);

/// <summary>What <see cref="Spyro2Scatter.Arrange"/> came to: the placements (<see cref="ApplyTo"/> writes them into the
/// level's edits), the objects taken out, and in words what was left where it is and why.</summary>
public sealed record Spyro2ScatterResult(Spyro2Level Level, IReadOnlyList<Spyro2ScatterPlacement> Placed, IReadOnlyList<int> TakenOut,
    IReadOnlyList<int> Kept, int Gems, int Groups, IReadOnlyList<string> Words)
{
    /// <summary>Spyro the Dragon's objects brought in (both games); the level's own that some of them stand in for are
    /// taken out (<see cref="Spyro2ScatterBrought.Replaces"/>).</summary>
    public IReadOnlyList<Spyro2ScatterBrought> Brought { get; init; } = [];

    /// <summary>The places kept free for the orbs and talisman to be laid out (null: none are).</summary>
    public IReadOnlyList<Vector3f>? RewardSpots { get; init; }

    /// <summary>The pieces its treasure and enemies were set out in, by name (<see cref="SetPieces"/>; null: they were not).</summary>
    internal IReadOnlyList<(string Piece, int Members)>? Pieces { get; init; }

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
        if (edits.NewGround is { IsEmpty: false } ground) ground.RewardSpots = RewardSpots is { Count: > 0 } ? [.. RewardSpots] : null;
        if (Brought.Count > 0)
        {
            var mine = edits.FromSpyro1 ??= new Spyro2Spyro1Edits();
            foreach (var b in Brought)
            {
                if (b.Replaces is int own)
                {
                    // The level's own one keeps the place and gems it was dealt (so, put back, the level still adds up).
                    var change = edits.Change(own);
                    change.Position = b.Position; change.Heading = b.Heading; change.GemValue = b.OwnGems ?? b.GemValue; change.Removed = true;
                }
                var added = mine.Add(b.Spyro1Class, b.SourceLevel, b.Position, b.Heading, b.GemValue);
                added.Random = true; added.Replaces = b.Replaces; added.InPlace = b.Replaces is null ? null : true;
            }
        }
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
    /// <summary>Where along the walk from the start Spyro 2's levels have their gems, holders and enemies: the share in
    /// each tenth of the walk, pooled over its 18 ordinary levels (study/insomniac.py, 2026-11-21). Used on a new ground
    /// (Random Level Here), which has no treasure of its own to follow.</summary>
    public static readonly double[] NewGroundAlong = [0.07, 0.08, 0.12, 0.12, 0.10, 0.14, 0.15, 0.11, 0.07, 0.04];
    /// <summary>On a new ground enemies stand at least this far from Spyro's start (the game's own nearest enemy is a
    /// walk of 520 to 650 from the start in most of its levels).</summary>
    public const float NewGroundEnemyRoom = 520;

    /// <summary>Check the final actor positions, including those whose patrol did not
    /// fit a new site. They keep the ground compiler's position and bypass Clear.</summary>
    /// <param name="people">Objects of an enemy's class who talk to Spyro and do him no harm (<see cref="Spyro2OldThings.Speakers"/>):
    /// one of them may well greet him at the start.</param>
    public static Spyro2Object? ArrivalConflict(Vector3f start, IEnumerable<Spyro2Object> actors, IReadOnlySet<int>? people = null)
    {
        foreach (var o in actors)
        {
            if (o.Removed || Role(o.Class) != Spyro2ScatterRole.Enemy || people?.Contains(o.Index) == true) continue;
            float dx = o.Position.X - start.X, dy = o.Position.Y - start.Y;
            if (dx * dx + dy * dy < NewGroundEnemyRoom * NewGroundEnemyRoom) return o;
        }
        return null;
    }
    /// <summary>The same for a level made from the player's disc: whoever talks to Spyro in it is no enemy.</summary>
    public static Spyro2Object? ArrivalConflict(Spyro2Disc disc, Spyro2LevelData data) => ArrivalConflict(data.Start, data.Objects, Spyro2OldThings.Speakers(disc, data.Level));

    /// <summary>On a new ground (since 2026-11-28) gems lie at least this far from Spyro's start: the game's own first gem
    /// is a walk of about 320 from the start and four lie within 900 of it, where a new ground had twelve.</summary>
    public const float NewGroundGemRoom = 400;
    /// <summary>On a new ground (since 2026-11-30) no more than this many gems lie within <see cref="NearStartCells"/> of
    /// the start along the walk: Spyro 2's own levels have four within a walk of 900 of it (median of 21), where a new
    /// ground had ten (its walk is shorter than the game's, so the first tenth of it lay round the start).</summary>
    public const int NearStartGems = 4;
    /// <summary>The walk (in 32-unit cells, about 900 units) counted as near the start.</summary>
    public const int NearStartCells = 30;
    /// <summary>Nothing goes nearer Spyro's start than this, nor nearer a character than <see cref="PeopleRoom"/>.</summary>
    public const float StartRoom = 180, PeopleRoom = 130, ThingRoom = 70;

    /// <summary>Arranges the level's movable objects (see the class summary) over its ground as <paramref name="edits"/>
    /// leave it (null: the level as the game has it). Nothing is changed until <see cref="Spyro2ScatterResult.ApplyTo"/>.</summary>
    public static Spyro2ScatterResult Arrange(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits? edits, Spyro2ScatterOptions? options = null, Universal.UniversalSourceLibrary? spyro1 = null)
    {
        options ??= new();
        if (Refusal(level) is { } no) throw new InvalidDataException(no);
        if (edits is not null && edits.Level != level.Index) throw new InvalidDataException($"These edits belong to {Spyro2Levels.All[Math.Clamp(edits.Level, 0, Spyro2Levels.Count - 1)].Name}, not {level.Name}.");
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var release = Spyro2LevelData.Parse(level, entry);
        Spyro2LevelData now;
        try { now = edits is null || edits.IsEmpty ? release : Spyro2Export.Preview(disc, level, edits, spyro1).Level; }
        catch (InvalidDataException e) { throw new InvalidDataException($"{level.Name}'s changes can't be written as they are, so there is no ground to arrange on yet: {e.Message}"); }
        var movers = Spyro2TerrainCompiler.MovingClasses(level, Spyro2Levels.ReadOverlay(disc, level));
        return Arrange(level, release, now, edits, options, movers, Spyro2ScatterPlaces.Of(level, entry), edits?.NewGround is { IsEmpty: false } ? Spyro2OldThings.Speakers(release, entry) : null);
    }

    /// <summary>The arrangement on decoded levels (tests): the release (classes, places, values as the game has them) and
    /// the level as the edits leave it (its ground and where everything is now).</summary>
    public static Spyro2ScatterResult Arrange(Spyro2Level level, Spyro2LevelData release, Spyro2LevelData now, Spyro2LevelEdits? edits, Spyro2ScatterOptions options,
        IReadOnlySet<int>? moving = null, IReadOnlyDictionary<int, List<(int X, int Y, int Z)>>? places = null, IReadOnlySet<int>? speakers = null)
    {
        if (options.KeepTreasure is < 0 or > 1 || double.IsNaN(options.KeepTreasure)) throw new ArgumentOutOfRangeException(nameof(options), "The share of treasure that stays is 0 to 1.");
        if (options.Spyro1 is { } donors)
        {
            bool Allowed(Spyro2Spyro1Choice c)
            {
                if (CrossoverBonus.IsBonus(c.Kind.Class))
                    return options.Sources?.Extras.HasFlag(CrossoverBonus.Flag(c.Kind.Class)) == true;
                if (options.Sources is not { } pools) return true;
                var game = Spyro2ToSpyro1.YotdIntoSpyro1.IsKey(c.SourceLevel) ? SourceGames.Spyro3 : SourceGames.Spyro1;
                return (c.Kind.Role switch
                {
                    Spyro2Spyro1Role.Gem => pools.Gems,
                    Spyro2Spyro1Role.Enemy => pools.Enemies,
                    _ => pools.Objects,
                }).HasFlag(game);
            }
            options = options with { Spyro1 = [.. donors.Where(Allowed)] };
        }
        moving ??= new HashSet<int>();
        places ??= new Dictionary<int, List<(int X, int Y, int Z)>>();
        string name = level.Name;
        var rnd = new LevelRandom(options.Seed ^ (level.Index * 7919L));
        bool newGround = edits?.NewGround is { IsEmpty: false };
        var floor = Spyro2ScatterFloor.From(now);
        var seeds = newGround || options.FromStartOnly || options.RequireReturn ? null : release.Objects.Where(o => o.Gems > 0).Select(o => o.Position).ToList();
        var survey = floor.Survey(now.Start, seeds, newGround || options.RequireReturn);
        if (survey.Walk.Count == 0) throw new InvalidDataException($"{name} has no floor under Spyro's start, so there is nowhere to arrange its objects.");
        List<string> words = [];

        // Each class's height over the floor as the game stands it (most stand on it; a few float a little over it).
        var releaseFloor = Spyro2ScatterFloor.From(release);
        var lift = release.Objects.GroupBy(o => o.Class).ToDictionary(g => g.Key, g =>
        {
            var over = g.Select(o => releaseFloor.Under(o.Position, 16, 120) is { } u && releaseFloor.IsPlain(u) ? o.Position.Z - releaseFloor.Point(u).Z : float.NaN).Where(float.IsFinite).Order().ToList();
            // (None over plain floor: Crystal Glacier's bugs are all on ice, and stood in the new ground up to their eyes.)
            return g.Key == Spyro2Containers.Balloon && newGround ? 0f : over.Count == 0 ? Math.Min(64, Grounding.ObjectRest.OverFloor(Grounding.RestGame.Spyro2, g.Key, name)) : Math.Clamp(over[over.Count / 2], 0, 64);
        });

        // Which objects move. Only the level's own placed objects (copies and objects brought from elsewhere stay), only
        // those still in the level, only the kinds Random objects moves, only where they stand on plain floor now.
        int count = release.Objects.Count;
        var removed = new HashSet<int>(Enumerable.Range(0, count).Where(i => now.Objects[i].Removed || edits?.Find(i)?.Removed == true));
        List<Spyro2Object> treasure = [], enemies = [], fodder = [];
        var stays = new Dictionary<string, List<string>>();
        void Stay(string why, Spyro2Object o) { if (!stays.TryGetValue(why, out var l)) stays[why] = l = []; l.Add(Spyro2Classes.Find(o.Class).Name); }
        var fixedObjects = new List<Spyro2Object>();
        var lampHunt = Spyro2LampChase.Active(level, edits);
        for (int i = 0; i < count; i++)
        {
            if (removed.Contains(i)) continue;
            var o = now.Objects[i] with { Class = release.Objects[i].Class };
            var role = Role(o.Class);
            if (role != Spyro2ScatterRole.Fixed && moving.Contains(o.Class)) role = Spyro2ScatterRole.Fixed;
            // (Who talks to Spyro is of a level's people even where the class is its enemies' or animals': the Electrolls, the
            // Skelos villagers, the Icebuilders, the wizards. The new ground gave them their places.)
            if (role == Spyro2ScatterRole.Fixed || lampHunt?.Includes(i) == true || speakers?.Contains(i) == true) { fixedObjects.Add(o); continue; }
            var under = floor.Under(o.Position, up: 16, down: 96 + lift.GetValueOrDefault(o.Class));
            // (On a new ground every gem, holder and creature is placed afresh: where the ground's compiler left one
            // that no longer stood on it says nothing of the level's design, and many may wait in a heap at the edge
            // nearest where they stood before.)
            bool standing = newGround || under is { } u && floor.IsPlain(u);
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
        // Both games: a few of Spyro the Dragon's enemies and animals join the level's own in the game's groups. They are
        // placed as the level's own are (they stand for numbers below 0 until they are brought in), each doing the job
        // of the Spyro 2 kind whose behaviour it takes.
        var bring = new LevelRandom(options.Seed ^ 0x5331_4252 ^ level.Index);
        var spyro1Creatures = new Dictionary<int, Spyro2Spyro1Choice>();
        if (options.Spyro1 is { Count: > 0 } offered)
        {
            void Join(List<Spyro2Object> pool, Spyro2ScatterCreatures how, Spyro2Spyro1Role role, int stand, int count)
            {
                if (how != Spyro2ScatterCreatures.Arrange || count <= 0) return;
                var kinds = offered.Where(c => c.CanAdd && c.Kind.Role == role && c.HostClass > 0).OrderBy(c => c.Kind.Class).ToList();
                int guest = CrossoverBonus.Pick(kinds.Select(k => k.Kind.Class), options.Seed, creature: true);
                kinds.RemoveAll(k => CrossoverBonus.IsCreature(k.Kind.Class) && k.Kind.Class != guest);
                bring.Shuffle(kinds);
                kinds = [.. kinds.OrderByDescending(k => k.Kind.Class == guest).Take(options.Spyro1CreatureKinds)];
                for (int k = 0; k < count && kinds.Count > 0; k++)
                {
                    int index = -1 - spyro1Creatures.Count;
                    spyro1Creatures[index] = kinds[k % kinds.Count];
                    pool.Add(new Spyro2Object(index, stand, now.Start, 0, new byte[Spyro2Object.RecordBytes]));
                }
            }
            if (options.Spyro1Enemies) Join(enemies, options.Enemies, Spyro2Spyro1Role.Enemy, StandInEnemy, Math.Clamp(enemies.Count / 4 + 1, 1, 3));
            if (options.Spyro1Fodder) Join(fodder, options.Fodder, Spyro2Spyro1Role.Fodder, StandInFodder, Math.Clamp(fodder.Count / 3 + 1, 2, 4));
        }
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
            float room = c.Category is Spyro2ClassCategory.Npc or Spyro2ClassCategory.Portal || speakers?.Contains(o.Index) == true ? PeopleRoom : Role(o.Class) == Spyro2ScatterRole.Fixed && !c.Known ? 40 : ThingRoom;
            taken.Add((o.Position, room));
        }
        // Objects added or brought in by the user (after the placed ones) keep their room too.
        for (int i = count; i < now.Objects.Count; i++) if (!now.Objects[i].Removed) taken.Add((now.Objects[i].Position, ThingRoom));
        taken.Add((now.Start, StartRoom));
        bool homeworld = level.IsHomeworld, byDoor = false; // (byDoor: a pair that belongs before a doorway, SetPieces.)
        bool Free(Vector3f p, float room) => taken.All(t => Dist2(t.P, p) >= Math.Max(room, t.Room) * Math.Max(room, t.Room)) &&
            (!homeworld || byDoor || !floor.NearDoorway(p, 420));
        var order = survey.Order.Where(c => survey.Openness(c) >= 1).ToList();
        if (order.Count == 0) throw new InvalidDataException($"Spyro reaches no open floor in {name} from his start, so its objects can't be arranged.");
        var reachedShare = 100.0 * survey.Walk.Count / Math.Max(1, floor.FloorCells);

        // Where Spyro comes from at each place: the way back along the walk (for enemies to face).
        Vector3f Coming(Vector3f p) => survey.Approach(p);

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
        // A new ground: the share Spyro 2's own levels have in each tenth of their walk (NewGroundAlong), not an even
        // one, so the start is not crowded and the far end is not bare.
        if (newGround) wantByTenth = [.. NewGroundAlong];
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
        // Separate encounters, retaining the relative positions within a fitted formation.
        // Read the unedited source so rerolling never learns from the last roll.
        var enemySites = new List<Vector3f>();
        var holderSites = new List<Vector3f>();
        float spacing = newGround ? EncounterLayout.Measure(enemies.Where(o => o.Index >= 0)
            .Select(o => release.Objects[o.Index].Position).ToList()).Spacing : 0;
        bool BetweenFights(Vector3f at, float gap)
        {
            foreach (var p in enemySites)
                if (Math.Abs(p.Z - at.Z) <= 90 && Dist2(at, p) < gap * gap) return false;
            // An encounter can defend its own cache. Avoid turning unrelated treasure
            // stops into extra fights just because they share the same open floor.
            if (gap >= spacing)
                foreach (var h in holderSites)
                    if (Math.Abs(h.Z - at.Z) <= 90 && Dist2(at, h) < 350 * 350) return false;
            return true;
        }
        var enemyPool = enemies.OrderBy(o => o.Index).ToList();
        var fodderPool = fodder.OrderBy(o => o.Index).ToList();
        int gem0 = gemPool.Count, holder0 = holderPool.Count, enemy0 = enemyPool.Count, fodder0 = fodderPool.Count;
        List<(Spyro2Object O, Vector3f P, int Heading, Spyro2ScatterWhere At, int Group, double Hard)> placed = [];
        int group = 0;
        double Hardness(Spyro2ScatterFloor.Place c, Spyro2ScatterWhere at) =>
            (survey.Raised(c) ? 0.6 : 0) + 0.7 * survey.Depth(c) + (at == Spyro2ScatterWhere.Corner ? 0.15 : 0) + (survey.Openness(c) <= 1 ? 0.15 : 0);
        Vector3f Stand(Spyro2Object o, float x, float y, float z) => new(x, y, z + lift.GetValueOrDefault(o.Class));
        // (A new ground's gems near the start: no more than the game's own levels have there.)
        bool nearCap = newGround && LevelFeel.On;
        int nearGems = 0;
        bool NearStart(Vector3f at) => nearCap && floor.Under(at with { Z = at.Z + 16 }, 16, 64) is { } nu && survey.Walk.TryGetValue(nu, out int nw) && nw <= NearStartCells;
        var lanes = Spyro2LampChase.Lanes(level, edits);
        bool Clear(Vector3f at, char kind) => kind switch
        {
            'g' => !floor.WallNear(at, 20, 6, 60) && Free(at, 50) && (!newGround || !TrueSpyro.On || Dist2(at, now.Start) >= NewGroundGemRoom * NewGroundGemRoom)
                && (!nearCap || nearGems < NearStartGems || !NearStart(at)),
            'E' => lanes.Clear(at, 190) && !floor.WallNear(at, 48, 10, 80) && Free(at, 110) && (!newGround || EncounterLayout.ClearStart(at, now.Start, NewGroundEnemyRoom)),
            'A' => lanes.Clear(at, 132) && !floor.WallNear(at, 40, 10, 80) && Free(at, 90),
            _ => lanes.Clear(at, 132) && !floor.WallNear(at, 30, 10, 70) && Free(at, ThingRoom),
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
            if (newGround && Role(o.Class) == Spyro2ScatterRole.Enemy) enemySites.Add(p);
            if (newGround && Role(o.Class) == Spyro2ScatterRole.Holder) holderSites.Add(p);
            if (nearCap && Role(o.Class) == Spyro2ScatterRole.Gem && NearStart(p)) nearGems++;
            gemPool.Remove(o); holderPool.Remove(o); enemyPool.Remove(o); fodderPool.Remove(o);
            taken.Add((p, Role(o.Class) switch { Spyro2ScatterRole.Gem => 40, Spyro2ScatterRole.Enemy => 120, Spyro2ScatterRole.Fodder => 80, _ => 60 }));
        }
        double Need(char k) => k switch
        {
            'g' => gemPool.Count / (double)Math.Max(1, gem0), 'E' => enemyPool.Count / (double)Math.Max(1, enemy0),
            'A' => fodderPool.Count / (double)Math.Max(1, fodder0), _ => holderPool.Count / (double)Math.Max(1, holder0),
        };
        // The places of the orbs and talisman to be laid out, chosen before anything else takes the room: each in its own part of
        // the level, far from the others along the walk and from the level's end. Gems lead there, enemies stand before them.
        List<Vector3f> prizeSpots = [];
        if (newGround && LevelFeel.On && Math.Max(0, options.Rewards ?? RewardsToLay(level, edits!)) is > 0 and var prizes0)
        {
            prizeSpots = [.. new Spyro2RewardGround(floor, now.Start, now.Objects, requireReturn: true)
                .Spots(prizes0, options.Seed ^ 0x50525A45, now.Objects.Where((o, i) => i >= count || !removed.Contains(i) && fixedObjects.Any(f => f.Index == o.Index)),
                    landmarks: edits!.NewGround!.RewardSites, routes: (level, edits)).Select(s => s.At)];
            foreach (var p in prizeSpots) taken.Add((p, 120));
        }
        // Treasure under water (asked for): a few loose gems on pool bottoms deep enough to dive to, by water Spyro walks
        // into, apart from each other; with their own random numbers.
        if (options.UnderWater && gemPool.Count >= 6)
        {
            var deep = new LevelRandom(options.Seed ^ 0x53574D2L ^ level.Index);
            var connected = floor.DiveSites(survey.Walk);
            var bottoms = floor.PoolBottoms(70).Where(b => b.Bottom.X % 2 == 0 && b.Bottom.Y % 2 == 0 && Free(floor.Point(b.Bottom), ThingRoom) && connected.Contains(b.Bottom)).ToList();
            deep.Shuffle(bottoms);
            int want = Math.Min(4, gemPool.Count / 6), made = 0;
            foreach (var (b, water) in bottoms.OrderByDescending(b => b.Water - floor.Point(b.Bottom).Z > 120 ? 1 : 0))
            {
                if (made >= want || gemPool.Count == 0) break;
                var at = floor.Point(b);
                if (placed.Any(p => p.At == Spyro2ScatterWhere.Open && p.Hard >= 2 && Dist2(p.P, at) < 240 * 240)) continue;
                Put(gemPool[0], Stand(gemPool[0], at.X, at.Y, at.Z), deep.Next(256), Spyro2ScatterWhere.Open, group++, 2.5);
                made++;
            }
            if (made > 0) words.Add($"{made} gem{(made == 1 ? "" : "s")} on the bottom of its deep water, where only a dive reaches.");
        }
        // A new ground's dead ends (its side branches: a path out to a nook, an alcove, a perch): a gem waits at each, as
        // Insomniac rewards the ends of its levels' branches. The walk's own ends (no floor within 256 units farther
        // along), from the farthest, apart from each other; no random numbers of their own, so the rest is as it was.
        if (newGround && gemPool.Count >= 8)
        {
            var byColumn = survey.Order.GroupBy(c => (c.X, c.Y)).ToDictionary(g => g.Key, g => g.ToList());
            List<Vector3f> ends = [];
            int want = Math.Min(14, gemPool.Count / 6), made = 0;
            // Start with the real branches in the design. Distance maxima alone can
            // mistake a corner of the main plaza for the end of a side path.
            int clues = LevelFeel.On ? gemPool.Count / 20 : 0;
            foreach (var c in survey.Detours(edits?.NewGround?.RewardSites, p => Clear(p, 'g') && Free(p, ThingRoom), LevelFeel.On).Take(want))
            {
                var at = floor.Point(c);
                ends.Add(at);
                int id = group++;
                Put(gemPool[0], Stand(gemPool[0], at.X, at.Y, at.Z), Facing(at, survey.Arrival(at)), Spyro2ScatterWhere.Corner, id, 2.2);
                if (clues > 0 && survey.ApproachGem(c, 136) is { } lead && Clear(lead, 'g') &&
                    Free(lead, ThingRoom) && lanes.Clear(lead, 128))
                {
                    Put(gemPool[0], Stand(gemPool[0], lead.X, lead.Y, lead.Z), Facing(lead, at), Spyro2ScatterWhere.Way, id, 0.7);
                    clues--;
                }
                made++;
            }
            foreach (var c in survey.Order.Where(c => survey.Depth(c) >= 0.15).OrderByDescending(c => survey.Walk[c]).ThenBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Layer))
            {
                if (made >= want || gemPool.Count == 0) break;
                var at = floor.Point(c);
                if (ends.Any(e => Dist2(e, at) < 640 * 640 && Math.Abs(e.Z - at.Z) < 300)) continue;
                int w = survey.Walk[c];
                bool end = true;
                for (int dx = -8; dx <= 8 && end; dx++)
                    for (int dy = -8; dy <= 8 && end; dy++)
                        if (byColumn.TryGetValue((c.X + dx, c.Y + dy), out var list))
                            foreach (var n in list)
                                if (Math.Abs(floor.Point(n).Z - at.Z) < 90 && survey.Walk[n] > w) { end = false; break; }
                if (!end || !Clear(at, 'g') || !Free(at, ThingRoom)) continue;
                ends.Add(at);
                Put(gemPool[0], Stand(gemPool[0], at.X, at.Y, at.Z), Facing(at, now.Start), Spyro2ScatterWhere.Corner, group++, 2.2);
                made++;
            }
            if (made > 0) words.Add($"{made} gem{(made == 1 ? "" : "s")} at the ends of its side ways, where the walk ends.");
        }
        HashSet<int> stairs = [];
        IReadOnlyList<(string, int)>? pieces = null;
        if (newGround && LevelFeel.On)
        {
            foreach (var run in StairTrails.Find(survey, StairTrails.Budget(gemPool.Count),
                p => Clear(p, 'g') && Free(p, ThingRoom) && lanes.Clear(p, 128)))
            {
                if (nearGems + run.Count(NearStart) > NearStartGems) continue;
                int id = group++;
                stairs.Add(id);
                foreach (var p in run)
                    Put(gemPool[0], Stand(gemPool[0], p.X, p.Y, p.Z), Facing(p, survey.Arrival(p)), Spyro2ScatterWhere.Way, id, 0.5);
            }
        }
        // Reserve a share of the source level's unguarded approaches before
        // filling open floor with treasure. Let the remaining groups keep
        // their measured combinations of enemies, animals and prizes.
        var patrol = new List<Vector3f>();
        if (nearCap && enemyPool.Count > 1)
        {
            var source = enemies.Where(o => o.Index >= 0).Select(o => release.Objects[o.Index].Position).ToArray();
            var originalGems = treasure.Where(o => o.Index >= 0).Select(o => release.Objects[o.Index].Position).ToArray();
            var (want, pairs) = EncounterLayout.ApproachCounts(source, originalGems, enemyPool.Count);
            var prizes = placed.Where(p => Role(p.O.Class) is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder).Select(p => p.P).ToList();
            var pick = new LevelRandom(options.Seed ^ 0x415050524F41L ^ level.Index);
            var clearings = order.Where(c => survey.Depth(c) is >= 0.17 and <= 0.93 && survey.Openness(c) >= 3).ToList();
            pick.Shuffle(clearings);
            bool Open(Vector3f p) => !EncounterLayout.Nearby(p, prizes, 384) &&
                BetweenFights(p, spacing) && !floor.NearDoorway(p, 210) && Clear(p, 'E');
            Spyro2Object? FindFighter(Vector3f p, Spyro2Object? other = null) =>
                enemyPool.FirstOrDefault(o => o != other && PathFits(o, Stand(o, p.X, p.Y, p.Z)));
            void Patrol(Spyro2Object o, Vector3f p, int id)
            {
                var at = Stand(o, p.X, p.Y, p.Z);
                patrol.Add(at);
                Put(o, at, Facing(at, survey.Arrival(p)), Spyro2ScatterWhere.Open, id, 1);
            }
            foreach (var c in clearings)
            {
                if (patrol.Count >= want || enemyPool.Count == 0) break;
                var at = floor.Point(c);
                if (!Open(at) || FindFighter(at) is not { } fighter) continue;
                if (pairs > 0 && want - patrol.Count >= 2)
                {
                    var from = survey.Arrival(at);
                    float x = at.X - from.X, y = at.Y - from.Y;
                    float length = MathF.Sqrt(x * x + y * y);
                    if (length > 1)
                    {
                        float side = (pick.Chance(0.5) ? 1 : -1) * pick.Next(190, 280) / length;
                        foreach (float offset in new[] { side, -side })
                        {
                            if (Ground(at.X - y * offset, at.Y + x * offset, at.Z) is not { } beside ||
                                !Open(beside) || !survey.ClearWalk(at, beside) ||
                                FindFighter(beside, fighter) is not { } partner) continue;
                            Patrol(partner, beside, group);
                            pairs--;
                            break;
                        }
                    }
                }
                Patrol(fighter, at, group++);
            }
        }
        // This buffer only guides the first pass. Stragglers can use it if
        // needed, subject to all the normal interaction and path clearances.
        bool OnPatrol(Vector3f p) => EncounterLayout.Nearby(p, patrol, 390);
        // The kinds of place groups stand at, as often as the game's groups stand there.
        var share = Enum.GetValues<Spyro2ScatterWhere>().Select(w => (w, (double)Spyro2Arrangements.By[w].Count())).Where(x => x.Item2 > 0).ToList();
        for (int tries = 0; tries < 1500 && gemPool.Count + holderPool.Count + enemyPool.Count + fodderPool.Count > 0; tries++)
        {
            var kinds = share.Where(k => spotsAt[k.w].Count > 0).ToList();
            if (kinds.Count == 0) break;
            var where = rnd.Pick<Spyro2ScatterWhere>(kinds);
            var spots = spotsAt[where];
            var spot = rnd.Pick<(Spyro2ScatterFloor.Place C, Vector3f P, float FootX, float FootY, float OutX, float OutY, bool Wall)>([.. spots.Select(s => (s, SpotWeight(s.C)))]);
            // Teach with a short trail first. Save mixed fights and defended caches for broader floor.
            double progress = survey.Depth(spot.C);
            double Rhythm(Spyro2Arrangements.Arrangement a)
            {
                int foes = a.Members.Count(m => m.Kind == 'E');
                if (foes == 0) return progress < 0.16 && a.Members.All(m => m.Kind == 'g') ? 2.5 : 1;
                if (progress < 0.14 || foes > 1 && survey.Openness(spot.C) < 3) return 0.08;
                if (foes > 1 && progress < 0.35) return 0.45;
                return !newGround && a.Members.Any(m => m.Kind is 'B' or 'V' or 'C') ? 1.8 : 1;
            }
            var pool = Spyro2Arrangements.By[where].Select(a => (a, Rhythm(a) * (0.01 + Math.Pow(a.Members.Average(m => Need(m.Kind)), 2)))).ToList();
            var arrangement = rnd.Pick<Spyro2Arrangements.Arrangement>(pool);
            List<(Spyro2Arrangements.Member M, Vector3f P)>? stood = null;
            foreach (bool mirror in rnd.Chance(0.5) ? new[] { false, true } : [true, false])
            {
                double turn = EncounterLayout.Turn(arrangement.Members.Select(m => (m.Kind, m.U, m.V)), mirror,
                    Coming(spot.P), spot.P, where == Spyro2ScatterWhere.Way, rnd.NextDouble() * Math.PI * 2);
                stood = Fit(arrangement, spot, mirror, turn);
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
                    Spyro2ScatterRole.Enemy => Facing(p, survey.Arrival(p)),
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
            int nearHere = 0;
            foreach (var m in a.Members)
            {
                char k = m.Kind is 'B' or 'V' or 'C' ? 'B' : m.Kind;
                int left = k switch { 'g' => gemPool.Count, 'E' => enemyPool.Count, 'A' => fodderPool.Count, _ => holderPool.Count } - claimed.GetValueOrDefault(k);
                if (left <= 0) continue;
                wanted++;
                float u = mirror ? -m.U : m.U, v = (float)(m.V - middle);
                float x = baseX + u * tx + v * ox, y = baseY + u * ty + v * oy;
                if (Ground(x, y, spot.P.Z) is not { } at ||
                    m.Kind == 'E' && newGround && !BetweenFights(at, spacing) ||
                    (m.Kind is not ('E' or 'A') && OnPatrol(at)) ||
                    m.Kind == 'g' && nearCap && !Free(at, 88) || !Clear(at, m.Kind) || fitted.Any(f => Dist2(f.Item2, at) < (f.Item1.Kind == 'E' || m.Kind == 'E' ? 100 * 100 : 40 * 40))) continue;
                if (m.Kind == 'g' && nearCap && NearStart(at)) { if (nearGems + nearHere >= NearStartGems) continue; nearHere++; }
                fitted.Add((m, at));
                claimed[k] = claimed.GetValueOrDefault(k) + 1;
            }
            return wanted > 0 && fitted.Count >= Math.Max(1, (int)Math.Ceiling(0.7 * wanted)) &&
                EncounterLayout.Together(fitted, survey.ClearWalk) ? fitted : null;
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
            // On new ground the old coordinates are not a safe fallback. Try the other
            // half of the grid too before asking the generator to choose another layout.
            var sites = candidates.Select(candidate => candidate.C);
            if (newGround && kind is 'B' or 'g') sites = sites.Concat(order.Where(c => (c.X + c.Y) % 2 != 0));
            // Exhaust the preferred gaps before fitting stragglers more closely.
            // The original spawn, patrol and room checks still apply at every site.
            // Prefer enough room to read loose gems individually, then use
            // the original clearance if the level is too crowded.
            float[] gaps = newGround && kind == 'E' ? [spacing, 320f, 0f] :
                nearCap && kind == 'g' ? [112f, 0f] : patrol.Count > 0 && kind == 'B' ? [ThingRoom, 0f] : [0f];
            foreach (var gap in gaps)
            foreach (var c in sites)
            {
                if (pool.Count == 0) break;
                var at = floor.Point(c);
                if (gap > 0 && (kind == 'E' ? !BetweenFights(at, gap) :
                    OnPatrol(at) || !Free(at, gap))) continue;
                if (!Clear(at, kind) || Take(kind, at) is not { } o) continue;
                var p = Stand(o, at.X, at.Y, at.Z);
                var s = survey.Spot(c);
                Put(o, p, kind == 'E' ? Facing(p, Coming(p)) : kind == 'g' ? release.Objects[o.Index].Heading : rnd.Next(256), s.At, group++, Hardness(c, s.At));
            }
        }
        if (newGround && gemPool.Concat(holderPool).Any(o => o.Index >= 0 && o.Gems > 0))
            throw new InvalidDataException($"{name} needs more reachable floor for all its treasure. Try a larger layout or a different seed.");
        foreach (var o in gemPool.Concat(holderPool).Concat(enemyPool).Concat(fodderPool).Where(o => o.Index >= 0)) { kept.Add(o.Index); Stay("no room left for them", o); }

        if (newGround && LevelFeel.On)
        {
            // In pieces that belong to their rooms (SetPieces), the kinds of enemies at home in their areas before; else the treasure in
            // order (TreasureLayout) and the fights apart.
            if (SetPieces.On) Territories();
            if (!SetPieces.On || !Pieces())
            {
                Compose();
                SpaceFights();
                Territories();
            }
            var food = placed.Select((p, i) => (p, i)).Where(q => Role(q.p.O.Class) == Spyro2ScatterRole.Fodder).ToList();
            var buddies = EncounterLayout.Measure(food.Select(q => q.p.O.Index < 0 ? default : release.Objects[q.p.O.Index].Position).ToList()).Partners;
            // The terrain compiler can retain patrols when a whole path will
            // not fit elsewhere. They still threaten a healing stop, even
            // though they were never added to the new encounter groups.
            var threats = new List<Vector3f>(enemySites);
            threats.AddRange(fixedObjects.Where(o => Role(o.Class) == Spyro2ScatterRole.Enemy).Select(o => o.Position));
            threats.AddRange(enemyPool.Where(o => o.Index >= 0).Select(o => o.Position));
            var stops = EncounterLayout.RestStops(options.Seed, now.Start, order, food.Select(q => q.p.P).ToArray(),
                threats, buddies, floor.Point, survey.Depth,
                (i, c) =>
                {
                    var at = floor.Point(c);
                    var o = food[i].p.O;
                    return survey.Openness(c) >= 3 && Clear(at, 'A') && !floor.NearDoorway(at, 180) &&
                        PathFits(o, Stand(o, at.X, at.Y, at.Z));
                }, survey.ClearWalk);
            for (int i = 0; i < food.Count; i++)
            {
                var (p, row) = food[i];
                var at = stops[i];
                if (at == p.P) continue;
                p.P = Stand(p.O, at.X, at.Y, at.Z);
                p.At = Spyro2ScatterWhere.Open;
                p.Group = group++;
                placed[row] = p;
                taken.Add((p.P, 80));
            }
        }

        // Everything Spyro 2 moves onto the new ground set out in pieces (SetPieces): the treasure and the enemies together. False: it
        // did not all find room, and all stands as it stood.
        bool Pieces()
        {
            var rows = placed.Select((p, i) => (p, i)).Where(q => Role(q.p.O.Class) is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder or Spyro2ScatterRole.Enemy
                && q.p.Hard < 2.45 && !stairs.Contains(q.p.Group) && floor.Under(q.p.P, 24, 144) is { } c && survey.Reached(c)).ToList();
            var row = new Dictionary<SetPieces.Thing, int>();
            var things = new List<SetPieces.Thing>();
            foreach (var (p, i) in rows)
            {
                var role = Role(p.O.Class) switch { Spyro2ScatterRole.Gem => SetPieces.Role.Gem, Spyro2ScatterRole.Holder => SetPieces.Role.Holder, _ => SetPieces.Role.Enemy };
                var thing = new SetPieces.Thing(p.P with { Z = p.P.Z - lift.GetValueOrDefault(p.O.Class) }, p.O.Index < 0 ? -1 - spyro1Creatures[p.O.Index].Kind.Class : p.O.Class, role);
                row[thing] = i; things.Add(thing);
            }
            var before = placed.ToList(); var beforeTaken = taken.ToList(); int beforeNear = nearGems;
            enemySites.Clear(); holderSites.Clear(); patrol.Clear();
            var doors = !homeworld ? [] : now.Objects.Where(o => !o.Removed && o.Class == Spyro2Homeworlds.DoorwayObject).Select(o => (o.Position, o.Heading / 128.0 * Math.PI)).ToList();
            var ends = survey.Detours(edits?.NewGround?.RewardSites, _ => true, LevelFeel.On).Select(floor.Point).ToList();
            bool all = new SetPieces(survey, options.Seed) { Doors = doors, Ends = ends, Trails = true, Opening = nearCap ? (NearStart, NearStartGems, true) : null }.Compose(things,
                thing =>
                {
                    var was = placed[row[thing]].P;
                    int at = taken.FindIndex(t => t.P == was && t.Room is 40 or 60 or 120);
                    if (at >= 0) taken.RemoveAt(at);
                    if (nearCap && thing.Role == SetPieces.Role.Gem && NearStart(was)) nearGems--;
                },
                (thing, at) => (byDoor = thing.Piece == "door") is var _ && Clear(at, thing.Role switch { SetPieces.Role.Gem => 'g', SetPieces.Role.Holder => 'B', _ => 'E' }) &&
                    (thing.Role != SetPieces.Role.Enemy || survey.Depth(floor.Under(at, 24, 48) ?? default) >= 0.14 && !floor.NearDoorway(at, 210)
                        && PathFits(placed[row[thing]].O, Stand(placed[row[thing]].O, at.X, at.Y, at.Z))),
                thing =>
                {
                    var p = placed[row[thing]];
                    p.P = Stand(p.O, thing.At.X, thing.At.Y, thing.At.Z);
                    if (floor.Under(thing.At, 24, 48) is { } c)
                    {
                        var s = survey.Spot(c);
                        p.At = s.At; p.Hard = Hardness(c, s.At);
                        p.Heading = thing.Role == SetPieces.Role.Holder && thing.Toward is { } front ? Facing(p.P, front) : Facing(p.P, survey.Arrival(thing.At));
                    }
                    p.Group = groups + thing.Group;
                    placed[row[thing]] = p;
                    if (nearCap && thing.Role == SetPieces.Role.Gem && NearStart(p.P)) nearGems++;
                    taken.Add((p.P, thing.Role switch { SetPieces.Role.Gem => 40, SetPieces.Role.Enemy => 120, _ => 60 }));
                }, survey.ClearWalk);
            byDoor = false;
            if (!all)
            {
                placed.Clear(); placed.AddRange(before); taken.Clear(); taken.AddRange(beforeTaken); nearGems = beforeNear;
            }
            else
            {
                group = groups = groups + things.Select(t => t.Group + 1).DefaultIfEmpty(0).Max();
                pieces = [.. things.GroupBy(t => t.Group).Select(g => (g.First().Role + " " + g.First().Piece, g.Count()))];
            }
            enemySites.AddRange(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Enemy).Select(p => p.P));
            holderSites.AddRange(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Holder).Select(p => p.P));
            return all;
        }

        void SpaceFights()
        {
            var fighters = placed.Select((p, i) => (p, i)).Where(q => Role(q.p.O.Class) == Spyro2ScatterRole.Enemy).ToList();
            // Keep enemy formations and guarded containers intact. A loose gem
            // on the same trail need not pin a lone guard to that spot.
            var grouped = placed.Where(p => Role(p.O.Class) is Spyro2ScatterRole.Enemy or Spyro2ScatterRole.Holder)
                .GroupBy(p => p.Group).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            var prizes = placed.Where(p => Role(p.O.Class) is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder).Select(p => p.P).Concat(prizeSpots).ToList();
            EncounterLayout.SpaceFights(options.Seed, order, prizes,
                enemies.Where(o => o.Index >= 0).Select(o => release.Objects[o.Index].Position).ToList(),
                treasure.Where(o => o.Index >= 0).Select(o => release.Objects[o.Index].Position).ToList(), enemySites,
                i => !grouped.Contains(fighters[i].p.Group), floor.Point,
                p => floor.Under(p, 24, 144) is { } c ? survey.Depth(c) : 0,
                (i, c) =>
                {
                    var at = floor.Point(c);
                    var o = fighters[i].p.O;
                    return survey.Openness(c) >= 3 && survey.Depth(c) >= 0.14 &&
                        !floor.NearDoorway(at, 210) && Clear(at, 'E') && PathFits(o, Stand(o, at.X, at.Y, at.Z));
                },
                (i, c) =>
                {
                    var (p, row) = fighters[i];
                    var at = floor.Point(c);
                    p.P = Stand(p.O, at.X, at.Y, at.Z);
                    p.Heading = Facing(p.P, survey.Arrival(at));
                    p.At = survey.Spot(c).At;
                    placed[row] = p;
                    enemySites[i] = p.P;
                    taken.Add((p.P, 120));
                }, survey.ClearWalk, survey.Arrival);
        }

        void Territories()
        {
            // One kind of enemy to an area, two where areas meet, each about where on the way its own level has it.
            List<((Spyro2Object O, Vector3f P, int Heading, Spyro2ScatterWhere At, int Group, double Hard) p, int i)> fighters = [.. placed.Select((p, i) => (p, i)).Where(q => Role(q.p.O.Class) == Spyro2ScatterRole.Enemy)];
            int KindOf(Spyro2Object o) => o.Index < 0 ? -1 - spyro1Creatures[o.Index].Kind.Class : o.Class;
            double AlongNow(Vector3f p) => floor.Under(p, 24, 144) is { } c && survey.Reached(c) ? survey.Depth(c) : 0.5;
            var reach = release.Objects.Where(o => o.Gems > 0).Select(o => Math.Sqrt(Dist2(o.Position, release.Start))).DefaultIfEmpty(1).Max();
            var homes = fighters.GroupBy(f => KindOf(f.p.O)).ToDictionary(g => g.Key, g =>
            {
                var far = g.Select(f => f.p.O.Index < 0 ? 0.5 : Math.Min(1, Math.Sqrt(Dist2(release.Objects[f.p.O.Index].Position, release.Start)) / reach)).Order().ToList();
                return far[far.Count / 2];
            });
            var ground = fighters.Select(f => f.p.P with { Z = f.p.P.Z - lift.GetValueOrDefault(f.p.O.Class) }).ToList();
            var who = EncounterLayout.Territories(ground, [.. fighters.Select(f => KindOf(f.p.O))], [.. ground.Select(AlongNow)], [.. fighters.Select(f => homes[KindOf(f.p.O)])],
                (i, site) => PathFits(fighters[i].p.O, Stand(fighters[i].p.O, ground[site].X, ground[site].Y, ground[site].Z)), EncounterLayout.OwnKindBeside2);
            for (int site = 0; site < who.Length; site++)
            {
                if (who[site] == site) continue;
                var there = fighters[site].p; var o = fighters[who[site]].p.O;
                placed[fighters[site].i] = there with { O = o, P = Stand(o, ground[site].X, ground[site].Y, ground[site].Z) };
            }
        }

        // The treasure put in order (TreasureLayout): chests and baskets in little groups by walls and in corners, loose gems in
        // trails that lead to the rewards, the groups and the ends of side ways.
        void Compose()
        {
            var rows = placed.Select((p, i) => (p, i)).Where(q => Role(q.p.O.Class) is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder && q.p.Hard < 2.45
                && floor.Under(q.p.P, 24, 144) is { } c && survey.Reached(c)).ToList();
            var things = rows.Select(q => new TreasureLayout.Thing(q.p.P with { Z = q.p.P.Z - lift.GetValueOrDefault(q.p.O.Class) }, q.p.O.Class, Role(q.p.O.Class) == Spyro2ScatterRole.Holder)).ToList();
            TreasureLayout.Compose(options.Seed, survey, things, prizeSpots, now.Objects.Where((o, i) => o.Class == Spyro2RewardGround.ExitClass && !removed.Contains(i)).Select(o => o.Position).ToList(), enemySites,
                (thing, at) => !OnPatrol(at) && Clear(at, thing.Holder ? 'B' : 'g') && (thing.Holder || !NearStart(at)),
                (thing, was) => { taken.RemoveAll(t => Dist2(t.P, was) < 4 && t.Room <= 60); taken.Add((thing.At, thing.Holder ? 60 : 40)); });
            for (int k = 0; k < things.Count; k++)
            {
                if (!things[k].Moved) continue;
                var (p, i) = rows[k];
                var at = things[k].At;
                p.P = Stand(p.O, at.X, at.Y, at.Z);
                if (floor.Under(at, 24, 48) is { } c)
                {
                    var s = survey.Spot(c);
                    p.At = s.At; p.Hard = Hardness(c, s.At);
                    p.Heading = s.Wall ? Facing(p.P, new(p.P.X + s.OutX * 100, p.P.Y + s.OutY * 100, p.P.Z)) : Facing(p.P, survey.Arrival(at));
                }
                p.Group = groups + things[k].Group;
                placed[i] = p;
            }
            group = groups = Math.Max(group, groups + things.Select(t => t.Group + 1).DefaultIfEmpty(0).Max());
            holderSites.Clear();
            holderSites.AddRange(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Holder).Select(p => p.P));
        }

        // Gem values: the level's own, dealt out again (so the total stays exactly), the better ones to the harder groups.
        var values = new Dictionary<int, int>();
        Deal(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Gem).ToList(), values, rnd);
        Deal(placed.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Holder && p.O.Byte50 is 1 or 2 or 5 or 10 or 25).ToList(), values, rnd);
        int before = now.Objects.Take(count).Where((o, i) => !removed.Contains(i)).Sum(o => o.Gems);
        int after = now.Objects.Take(count).Where((o, i) => !removed.Contains(i)).Sum(o => values.TryGetValue(o.Index, out int v) ? v : o.Gems);
        if (before != after) throw new InvalidOperationException($"Random objects changed {name}'s gems from {before} to {after}.");

        // Both games: a share of the treasure groups become Spyro the Dragon's, each gem or holder the same gems as the
        // level's own one it stands in for (which is taken out), so the total stays as it is.
        List<Spyro2ScatterBrought> brought = [];
        var replaced = new HashSet<int>();
        if (options.Spyro1 is { Count: > 0 } kindsOffered && options.Spyro1Share > 0)
        {
            Spyro2Spyro1Choice? Offer(int cls) => kindsOffered.FirstOrDefault(c => c.Kind.Class == cls && c.CanReplace);
            // (What takes the place of one of the level's own takes over its number too, so the 255 the game remembers are no limit.)
            // Preserve the native treasure budget. Only a Crash crate replaces a holder.
            if (options.Spyro1Holders && Offer(CrossoverBonus.Crate) is { } crate)
            {
                foreach (var p in placed.Where(p => p.O.Index >= 0 && p.O.Class == 200).OrderByDescending(p => p.Hard))
                {
                    int value = values.GetValueOrDefault(p.O.Index, p.O.Gems);
                    if (value is not (1 or 2 or 5 or 10 or 25) || floor.Under(p.P, 16, 128) is not { } cell ||
                        !survey.Reached(cell) || survey.Depth(cell) < 0.18) continue;
                    replaced.Add(p.O.Index);
                    brought.Add(new(crate.Kind.Class, crate.SourceLevel, p.P, p.Heading, value, p.Group, p.O.Index));
                    break;
                }
            }
            int egg = CrossoverBonus.Pick(kindsOffered.Where(c => c.CanAdd).Select(c => c.Kind.Class), options.Seed, creature: false);
            Spyro2Hunt? hunt = null;
            foreach (int cls in new[] { CrossoverBonus.Sign, egg })
            {
                if (cls == 0 || Offer(cls) is not { CanAdd: true } item) continue;
                hunt ??= new(newGround || options.RequireReturn ? survey : floor.Survey(now.Start, requireReturn: true), options.Seed, edits?.NewGround?.RewardSites);
                bool Available(Vector3f p, float space) => lanes.Clear(p, 150) && Free(p, space) && brought.All(b => Dist2(p, b.Position) >= space * space);
                int wanted = cls == egg ? options.Sources?.HuntSize ?? 1 : 1;
                var sites = hunt.Plan(cls == egg, wanted, Available);
                if (sites.Count < wanted) words.Add(cls == egg
                    ? $"Room for {sites.Count} of {wanted} dragonfly eggs on clear return routes."
                    : "No clear flame stance for a guide sign.");
                foreach (var site in sites)
                    brought.Add(new(item.Kind.Class, item.SourceLevel, site.At, site.Heading, null, group++, null));
            }
            // Spyro the Dragon's chests in turn, each where Spyro can open it.
            List<int> chests = [.. new[] { 0x0C2, 0x0C3, 0x186, 0x138, ChestGuard.SpringChest }.Where(c => Offer(c) is not null)];
            var chestDraw = bring.Aside("chests"); chestDraw.Shuffle(chests);
            // (Those that open in their own way first, so that a level with room for one or two shows them.)
            if (options.Spyro1ChestKinds < chests.Count) chests = [.. chests.OrderBy(c => c == 0x0C2).Take(Math.Max(1, options.Spyro1ChestKinds))];
            else if (chests.Count > 1 && chests[0] == 0x0C2) { chests.RemoveAt(0); chests.Add(0x0C2); }
            int turn = 0;
            Dictionary<int, int> kindOf = [];
            int? Chest(int own, Vector3f at, int piece)
            {
                if (!options.Spyro1WideHolders || chests.Count == 0) return Spyro1HolderClass(own);
                if (SetPieces.On && newGround)
                {
                    // One kind to a piece: the next in turn that Spyro can open at every place of it.
                    if (!kindOf.TryGetValue(piece, out int shared))
                    {
                        var spots = placed.Where(p => p.Group == piece && p.O.Index >= 0 && Role(p.O.Class) == Spyro2ScatterRole.Holder).Select(p => p.P).ToList();
                        for (int i = 0; i < chests.Count && shared == 0; i++)
                            if (chests[(turn + i) % chests.Count] is var next && spots.All(q => floor.Meets(ChestGuard.Needs(next), q))) { shared = next; turn += i + 1; }
                        kindOf[piece] = shared;
                    }
                    if (shared != 0 && floor.Meets(ChestGuard.Needs(shared), at)) return shared;
                }
                for (int i = 0; i < chests.Count; i++)
                    if (floor.Meets(ChestGuard.Needs(chests[(turn + i) % chests.Count]), at)) { int cls = chests[(turn + i) % chests.Count]; turn += i + 1; return cls; }
                return null;
            }
            // Now and then a locked chest, with its key where a loose gem far from it stood (the chest holds that gem too).
            if (options.Spyro1WideHolders && options.Spyro1ChestKinds >= 3 && options.Spyro1Holders && Offer(ChestGuard.LockedChest) is { } locked && Offer(ChestGuard.ChestKey) is { } key && chestDraw.Chance(LockedShare))
            {
                var own = placed.Where(p => p.O.Index >= 0 && !replaced.Contains(p.O.Index) && floor.Dry(p.P)).ToList();
                // The key only where Spyro walks from his start and back: a gem's place may need a gate paid with gems, or an ability learnt later.
                var walked = newGround || options.RequireReturn ? survey : floor.Survey(now.Start, requireReturn: true);
                if (ChestGuard.LockedPair(own.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Holder),
                    own.Where(p => Role(p.O.Class) == Spyro2ScatterRole.Gem && floor.Under(p.P, 24, 96) is { } at && walked.Reached(at)),
                    p => p.P, p => values.TryGetValue(p.O.Index, out int v) ? v : p.O.Gems) is { } pair)
                {
                    replaced.Add(pair.Holder.O.Index); replaced.Add(pair.Gem.O.Index);
                    int Dealt(Spyro2Object o) => values.TryGetValue(o.Index, out int v) ? v : o.Gems;
                    brought.Add(new(locked.Kind.Class, locked.SourceLevel, pair.Holder.P, pair.Holder.Heading, pair.Value, pair.Holder.Group, pair.Holder.O.Index) { OwnGems = Dealt(pair.Holder.O) });
                    brought.Add(new(key.Kind.Class, key.SourceLevel, pair.Gem.P, pair.Gem.Heading, null, pair.Gem.Group, pair.Gem.O.Index) { OwnGems = Dealt(pair.Gem.O) });
                }
            }
            // A level without a gem holder of its own: some of its loose gems lie in his chests.
            var loose = placed.Where(p => p.O.Index >= 0 && Role(p.O.Class) == Spyro2ScatterRole.Gem).ToList();
            HashSet<int> boxed = [];
            if (options.Spyro1Holders && options.Spyro1WideHolders && chests.Count > 0 && loose.Count > 0 && placed.All(p => Role(p.O.Class) != Spyro2ScatterRole.Holder))
            {
                var some = loose.Where(p => !replaced.Contains(p.O.Index) && chests.Any(c => floor.Meets(ChestGuard.Needs(c), p.P))).ToList();
                chestDraw.Shuffle(some);
                foreach (var p in some.Take(Math.Max(2, loose.Count / LooseInChests)))
                    if ((values.TryGetValue(p.O.Index, out int v) ? v : p.O.Gems) is 1 or 2 or 5 or 10 or 25) boxed.Add(p.O.Index);
            }
            var gemDraw = new LevelRandom(options.Seed ^ 0x47454D53);
            foreach (var g in placed.Where(p => p.O.Index >= 0 && Role(p.O.Class) is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder).GroupBy(p => p.Group).OrderBy(g => g.Key))
            {
                bool holders = options.Sources?.Objects.HasFlag(SourceGames.Spyro2) == false || bring.Chance(options.Spyro1Share);
                bool importGems = options.GemSource switch
                {
                    RandomGemSource.SpyroTheDragon => gemDraw.Chance(options.GemImportShare ?? 1),
                    RandomGemSource.Mixed => gemDraw.Chance(Math.Min(0.5, options.Spyro1Share)),
                    RandomGemSource.MatchObjects => holders,
                    _ => false,
                };
                if (!importGems && !holders && !g.Any(p => boxed.Contains(p.O.Index))) continue;
                List<Spyro2ScatterBrought> substitutes = [];
                foreach (var p in g)
                {
                    int value = values.TryGetValue(p.O.Index, out int dealt) ? dealt : p.O.Gems;
                    bool box = boxed.Contains(p.O.Index), gem = !box && Role(p.O.Class) == Spyro2ScatterRole.Gem;
                    if (!box && replaced.Contains(p.O.Index)) continue;
                    if (box) { if (Chest(p.O.Class, p.P, p.Group) is int one && Offer(one) is { } boxChoice) substitutes.Add(new(one, boxChoice.SourceLevel, p.P, p.Heading, value, p.Group, p.O.Index)); continue; }
                    if (replaced.Contains(p.O.Index) || value is not (1 or 2 or 5 or 10 or 25) || (gem ? !options.Spyro1Gems || !importGems : !options.Spyro1Holders || !holders)) continue;
                    if ((gem ? Spyro1GemClass(value) : Chest(p.O.Class, p.P, p.Group)) is not int cls || Offer(cls) is not { } choice) continue;
                    substitutes.Add(new(cls, choice.SourceLevel, p.P, p.Heading, value, p.Group, p.O.Index));
                }
                foreach (var item in substitutes) replaced.Add(item.Replaces!.Value);
                brought.AddRange(substitutes);
            }
        }
        foreach (var p in placed.Where(p => p.O.Index < 0))
        {
            var choice = spyro1Creatures[p.O.Index];
            brought.Add(new(choice.Kind.Class, choice.SourceLevel, new Vector3f(p.P.X, p.P.Y, p.P.Z - lift.GetValueOrDefault(p.O.Class)), p.Heading, null, p.Group, null));
        }
        int replacedGems = replaced.Sum(i => values.TryGetValue(i, out int v1) ? v1 : now.Objects[i].Gems), broughtGems = brought.Sum(b => b.GemValue ?? 0);
        if (replacedGems != broughtGems) throw new InvalidOperationException($"Random objects would change {name}'s gems by {broughtGems - replacedGems}.");
        var result = placed.Where(p => p.O.Index >= 0 && !replaced.Contains(p.O.Index)).Select(p => new Spyro2ScatterPlacement(p.O.Index, p.O.Class, Role(p.O.Class), p.P, p.Heading,
            values.TryGetValue(p.O.Index, out int v) ? v : null, p.At, p.Group)).OrderBy(p => p.Index).ToList();

        // In words: what was placed, what stays and why.
        // The level's whole total: its own objects (with their values dealt out again) and the copies and objects brought from
        // other levels after them, which stay where the user put them.
        int gems = now.Objects.Take(count).Where((o, i) => !removed.Contains(i)).Sum(o => values.TryGetValue(o.Index, out int v) ? v : o.Gems)
            + now.Objects.Skip(count).Where(o => !o.Removed).Sum(o => o.Gems);
        var byRole = result.GroupBy(p => p.Role).ToDictionary(g => g.Key, g => g.Count());
        words.Insert(0, $"{name}: {byRole.GetValueOrDefault(Spyro2ScatterRole.Gem)} gems, {byRole.GetValueOrDefault(Spyro2ScatterRole.Holder)} baskets, vases and chests, {byRole.GetValueOrDefault(Spyro2ScatterRole.Enemy)} enemies and {byRole.GetValueOrDefault(Spyro2ScatterRole.Fodder)} fodder placed afresh in {groups} groups, the way Spyro 2's own levels place them. Its gems still add up to {gems}.");
        if (brought.Count > 0)
        {
            string Kind(int cls) => Spyro2Spyro1Catalog.Find(cls)?.Name.ToLowerInvariant() ?? $"object 0x{cls:X3}";
            words.Insert(1, $"From Spyro the Dragon, in the same groups: {string.Join(", ", brought.GroupBy(b => b.Spyro1Class).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} × {Kind(g.Key)}"))}" +
                (replaced.Count > 0 ? $"; its gems and chests hold the {broughtGems} gems of the level's own {replaced.Count} they stand in for, so the level still adds up to {gems}." : "."));
        }
        else if (options.Spyro1 is { Count: > 0 }) words.Insert(1, "No Spyro the Dragon objects came in this time.");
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
        return new(level, result, takenOut, kept, gems, groups, words) { Brought = brought, RewardSpots = prizeSpots, Pieces = pieces };
    }

    /// <summary>How many orbs and talismans are laid out on a level's new ground (0: a ground whose rewards aren't, or one that has
    /// them already).</summary>
    private static int RewardsToLay(Spyro2Level level, Spyro2LevelEdits edits)
    {
        if (edits.NewGround is not { IsEmpty: false, CheckCompletion: true }) return 0;
        return Spyro.Editor.Core.Logic.Spyro2GameLogic.ToPlace(level, carried: Spyro2Rewards.NativeTasks(level, edits)).Count;
    }

    /// <summary>The Spyro 2 classes the placement stands Spyro the Dragon's creatures in for while it arranges them (a
    /// Glimmer lizard's job for an enemy, a sheep's for an animal); they are brought in as their own kinds.</summary>
    internal const int StandInEnemy = 496, StandInFodder = 300;

    /// <summary>Spyro the Dragon's gem of a value (red 0x53 … purple 0x57).</summary>
    public static int? Spyro1GemClass(int value) => value switch { 1 => 0x53, 2 => 0x54, 5 => 0x55, 10 => 0x56, 25 => 0x57, _ => null };

    /// <summary>How often a level that can take one gets a locked chest with its key.</summary>
    public const double LockedShare = 0.5;
    /// <summary>One loose gem in this many lies in a chest where a level has no gem holder of its own (two at the least).</summary>
    internal const int LooseInChests = 8;

    /// <summary>The Spyro the Dragon holder that does a Spyro 2 holder's job: a basket (flame or charge) for a basket, a
    /// charge chest for a vase, a three-flame strong chest for a chest.</summary>
    public static int? Spyro1HolderClass(int spyro2Class) => spyro2Class switch { 200 => 0x0C2, 201 => 0x0C3, 207 => 0x186, _ => null };

    /// <summary>Takes out what an earlier arrangement with both games brought from Spyro the Dragon and puts back the
    /// level's own gems and holders they stood in for (the next arrangement places them again).</summary>
    public static void TakeOutBrought(Spyro2LevelEdits edits)
    {
        if (edits.FromSpyro1 is not { } mine) return;
        foreach (var b in mine.Objects.Where(o => o.Random == true).ToList())
        {
            if (b.Replaces is int own && edits.Find(own) is { } change) change.Removed = false;
            mine.Remove(b.Id);
        }
        edits.Tidy();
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
