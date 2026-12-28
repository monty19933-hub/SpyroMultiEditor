using System.Buffers.Binary;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>An egg whose task can't be done on a new ground, put on the ground as an egg to pick up: its number in its level
/// (0-5), the game's name for it (the Atlas's) and why it became an egg to pick up.</summary>
public sealed record YotdTaskEgg(int Egg, string Name, string Why);

/// <summary>An object an "everything new" ground leaves out (a thief whose egg now lies on the ground, Moneybags selling a
/// piece of the old ground): its number, class, what it is and why.</summary>
public sealed record YotdTakenOut(int Index, int Class, string What, string Why);

/// <summary>What an "everything new" ground (<see cref="YearOfTheDragonEverythingNew"/>) does with a level's tasks: the eggs
/// put on the ground to pick up, the objects left out, the Moneybags price-table rows no longer sold (their gates opened),
/// own-data words changed (a homeworld doorway that no longer waits for a piece of the old ground) and the plain words for
/// each.</summary>
public sealed record YotdEverythingNewPlan(IReadOnlyList<YotdTaskEgg> Eggs, IReadOnlyList<YotdTakenOut> TakenOut, IReadOnlyList<int> OpenedRows,
    IReadOnlyList<(int Index, int Word, int Value)> OwnWords, IReadOnlyList<string> Words)
{
    public static YotdEverythingNewPlan None { get; } = new([], [], [], [], []);
    /// <summary>The eggs the main area places itself (placed afresh over the new ground), by their number in the level.</summary>
    public IReadOnlyList<int> Lying { get; init; } = [];
}

/// <summary>"Everything new" (Year of the Dragon, USA Rev 1, measured 2026-11-24): every level that can take a new ground
/// gets one, and each task that needed the level's own ground has its egg put on the new ground as an egg to pick up, the
/// game's own kind:
/// <list type="bullet">
/// <item><b>The egg.</b> A placed egg is class 0x084 (every level's code runs it and every main area but the Super Bonus
/// Round's holds its model), its own data six words [its number in the level, -1, 0, 0, 0, 0]. Its code (e.g. 0x8007C66C in
/// Sunny Villa's) puts itself away while the level's egg bit (0x800703E0 + level, bit = its number) is set, and when picked
/// up sets that bit and adds one to the egg counter 0x8006C740 only if the bit was clear: so the Atlas, the egg totals and
/// every doorway count it as the game's own, a save keeps it, and an egg given twice (the task done after all, the thief
/// caught) counts once.</item>
/// <item><b>Where.</b> As Insomniac's levels hide their eggs: at the ends of side ways (a floor no further floor follows),
/// off the main way from the start to its far end, on raised places (a glide or a held jump), near a sub-area doorway's
/// yard or a creature that guards it, far from the other eggs (<see cref="YearOfTheDragonNewGroundObjects.PlaceTaskEggs"/>).</item>
/// <item><b>People's tasks</b> the map has played on a new ground (the mayor of Sunny Villa, Molten Crater's chief) stay
/// tasks (<see cref="YearOfTheDragonRandomGameLogic.Tasks"/>); the others' people stay on the ground (a task done after
/// all gives the same egg, counted once).</item>
/// <item><b>Thieves.</b> Their native chase is relocated with the egg where it fits. If the layout has no safe route,
/// the thief is left out and its egg is placed for pickup.</item>
/// <item><b>Moneybags' ground-piece gates</b> (Cloud Spires' bellows, Charmed Ridge's steps, Crystal Islands' bridge, Desert
/// Ruins' tomb door) are pieces of the old ground: their egg lies on the new ground and Moneybags is left out with them, so
/// no one pays for nothing (the chase gives back only what was paid).</item>
/// </list></summary>
public static class YearOfTheDragonEverythingNew
{
    public const int EggClass = 0x084, EggOwnBytes = 24;
    /// <summary>Moneybags' classes (0x0C6 in most levels, 0x0B4 in Spooky Swamp and Charmed Ridge): own byte 1 = 0x80 | the
    /// price-table row.</summary>
    public static readonly IReadOnlySet<int> MoneybagsClasses = new HashSet<int> { 0x0C6, 0x0B4 };
    /// <summary>The egg thieves who carry a placed egg (Midday Garden 0x207, Bamboo Terrace 0x246, Midnight Mountain 0x1FA:
    /// own data names the egg's record).</summary>
    public static readonly IReadOnlySet<int> ThiefClasses = new HashSet<int> { 0x207, 0x246, 0x1FA };
    /// <summary>Moneybags' rows that sell a piece of the level's own ground (and the map's cost for each).</summary>
    public static readonly IReadOnlyDictionary<int, string> GroundGates = new Dictionary<int, string>
    {
        [0] = "cloudspires.moneybags.bellows", [5] = "charmedridge.moneybags.steps", [8] = "desertruins.moneybags.tomb", [11] = "crystalislands.moneybags.bridge",
    };
    /// <summary>The homeworld doorway marker (class 0x3DC) own word that names a door flag the doorway waits for (-1: none).</summary>
    public const int MarkerFlagWord = 3;
    /// <summary>Homeworld doorways that wait for a piece of the old ground: the map's event, the marker's level id and the
    /// words (Enchanted Towers' doorway opens when Spyro spits a rock at the doodad above it: flag 21).</summary>
    public static readonly IReadOnlyList<(string Event, int LevelId, string Words)> GroundDoorFlags =
    [
        ("middaygarden.doodad", 22, "Enchanted Towers' doorway opens without the doodad Spyro spits a rock at (it stood over the doorway on Midday Garden's own ground); it still needs its eggs"),
    ];

    /// <summary>Sunrise Spring's egg record #173 as the game has it (a template for a level with no egg of its own: every
    /// main area's code runs class 0x084 and every main area but the Super Bonus Round's holds its model).</summary>
    private static readonly byte[] TemplateRecord = Convert.FromHexString(
        "f8ae00000000000000000000714901003d8c0000003d000000000000000000800000000000000000000000000000000000000000000084000000007f00000000000100ff0000ce040000100020001000ff00010700000000");

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    /// <summary>An egg's own data: [its number, -1, 0, 0, 0, 0].</summary>
    public static byte[] EggOwnData(int egg)
    {
        if (egg is < 0 or > 7) throw new ArgumentOutOfRangeException(nameof(egg), "A level's eggs are numbered 0-7.");
        var data = new byte[EggOwnBytes];
        BinaryPrimitives.WriteInt32LittleEndian(data, egg);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), -1);
        return data;
    }

    /// <summary>Objects that hide one of the level's eggs until a person's walk ends at them, by level index: Lost Fleet's
    /// treasure spot (class 0x18E, own word 0 = the egg's record: on Spyro's first visit its code puts the egg in state 6, out
    /// of sight and out of reach, until Crazy Ed, walking his path to it, sets its +0x49 and it throws the egg out; measured
    /// in the emulator 2026-11-29). Ed's path is laid over the level's own ground, so on a new ground the spot is left out and
    /// its egg lies on the floor to pick up, as the Random Game's logic has it (the egg's record is placed with the others).</summary>
    public static readonly IReadOnlyDictionary<int, (int Class, string What)> EggHolders = new Dictionary<int, (int, string)>
    {
        [20] = (0x18E, "Crazy Ed's treasure spot"),
    };

    /// <summary>The level's egg holders (<see cref="EggHolders"/>) on a new ground, to be left out: each one whose own word 0
    /// names one of the area's egg records.</summary>
    public static List<YotdTakenOut> HiddenEggs(YearOfTheDragonLevel level, byte[] mainLogic, IReadOnlyList<YotdAreaObject> objects)
    {
        if (!EggHolders.TryGetValue(level.Index, out var holder)) return [];
        var own = OwnWords(mainLogic, level.Name, 1);
        var eggs = objects.Where(o => o.Class == EggClass).Select(o => o.Index).ToHashSet();
        return [.. objects.Where(o => o.Class == holder.Class && own.TryGetValue(o.Index, out var w) && eggs.Contains(w[0]))
            .Select(o => new YotdTakenOut(o.Index, o.Class, holder.What, "it hid an egg until a person walking a path laid over the level's own ground came to it: the egg lies on the new ground to pick up"))];
    }

    /// <summary>An egg record to copy: one of the area's own eggs when it has one, else Sunrise Spring's.</summary>
    internal static byte[] EggRecord(IEnumerable<byte[]> records) =>
        (byte[])(records.FirstOrDefault(r => BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)) == EggClass) ?? TemplateRecord).Clone();

    /// <summary>Each object's own data words (up to <paramref name="words"/>) in an area's object file, by index (none when
    /// its own data lies outside block 13).</summary>
    internal static Dictionary<int, int[]> OwnWords(byte[] logic, string name, int words = 4)
    {
        var file = YearOfTheDragonLogicFile.Parse(logic, name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        Dictionary<int, int[]> result = [];
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int own = I32(logic, objectsAt + 8 + i * YotdAreaObject.RecordBytes);
            if (own <= ownAt || own + 4 * words > ownAt + ownLength) continue;
            result[i] = [.. Enumerable.Range(0, words).Select(k => I32(logic, own + 4 * k))];
        }
        return result;
    }

    /// <summary>The Atlas's name for a level's egg by its number (the map's; "egg 3" where the map has none).</summary>
    public static string EggName(YearOfTheDragonLevel level, int egg)
    {
        var map = _map ??= LogicMap.Load("yotd");
        string id = YearOfTheDragonSubDoorways.Key(level) + ".egg" + egg;
        return map.Locations.FirstOrDefault(l => l.Id == id)?.Name ?? $"egg {egg}";
    }
    private static LogicMap? _map;

    /// <summary>The eggs a main area's "everything new" ground lays to pick up (<see cref="YotdNewGround.TaskEggs"/>), as the
    /// editor shows them among the area's objects: the egg's number, its Atlas name, its place (editor units) and heading.
    /// They come and go with the new ground (written after the area's objects at Create BIN), so the editor shows them but
    /// does not move them.</summary>
    public static IReadOnlyList<(int Egg, string Name, Vector3f At, int Heading)> TaskEggsOf(YearOfTheDragonLevel level, YotdNewGround? ground) =>
        ground?.TaskEggs is not { Count: > 0 } rows ? []
        : [.. rows.Where(r => r.Length >= 5 && !YearOfTheDragonTasks.Gives(ground, r[0])).Select(r => (r[0], EggName(level, r[0]), new Vector3f(r[1] / 16f, r[2] / 16f, r[3] / 16f), r[4] & 0xFF))];

    /// <summary>The egg's number in its level from a map location id ("seashellshore.egg0" → 0; null: not an egg of the level).</summary>
    public static int? EggOf(string id, string key) =>
        id.StartsWith(key + ".egg", StringComparison.Ordinal) && int.TryParse(id.AsSpan(key.Length + 4), out int k) && k is >= 0 and <= 7 ? k : null;

    /// <summary>The plan for a level's main area on an "everything new" ground: which eggs go on the ground to pick up (each
    /// main-area egg whose task the map does not have working on a new ground and that has no egg record of its own there),
    /// which objects are left out (thieves whose egg lies on the ground; Moneybags selling a piece of the old ground) and
    /// which homeworld doorway stops waiting for a piece of the old ground.</summary>
    public static YotdEverythingNewPlan Plan(YearOfTheDragonLevel level, byte[] mainLogic, IReadOnlyList<YotdAreaObject> objects,
        LogicMap? map = null, IReadOnlySet<int>? keptThieves = null)
    {
        map ??= LogicMap.Load("yotd");
        string key = YearOfTheDragonSubDoorways.Key(level), main = key + ".main";
        if (!map.Regions.Any(r => r.Id == main)) return YotdEverythingNewPlan.None;
        var grounds = YearOfTheDragonRandomGameLogic.GroundTypes(map);
        var own = OwnWords(mainLogic, level.Name);
        var lying = objects.Where(o => o.Class == EggClass && own.TryGetValue(o.Index, out var w) && w[0] is >= 0 and <= 7).Select(o => own[o.Index][0]).ToHashSet();
        List<YotdTaskEgg> eggs = [];
        List<string> words = [];
        foreach (var l in map.Locations.Where(l => l.Region == main && l.Kind == "egg"))
        {
            if (EggOf(l.Id, key) is not int k || lying.Contains(k)) continue;
            if (YearOfTheDragonRandomGameLogic.TaskOf(l, grounds.GetValueOrDefault(l.Id)) is not { On: not YotdTaskOnNewGround.Works } fact) continue;
            string name = l.Name ?? $"egg {k}";
            eggs.Add(new(k, name, fact.Why));
            words.Add($"'{name}' is an egg to pick up ({fact.Why}).");
        }
        List<YotdTakenOut> taken = [];
        List<int> rows = [];
        foreach (var o in objects)
        {
            if (ThiefClasses.Contains(o.Class))
            {
                if (keptThieves?.Contains(o.Index) == true) continue;
                var fallback = ThiefWithoutRoute(o);
                taken.Add(fallback);
                words.Add($"The egg thief is left out ({fallback.Why}).");
            }
            else if (MoneybagsClasses.Contains(o.Class) && own.TryGetValue(o.Index, out var w) && (w[0] >> 8 & 0x80) != 0
                && GroundGates.TryGetValue(w[0] >> 8 & 0x7F, out string? cost) && map.Costs.FirstOrDefault(c => c.Id == cost) is { } price)
            {
                string why = $"he asked {price.Gems:N0} gems to {price.Name ?? cost}, a piece of the level's own ground: its egg waits on the new ground instead, so no one pays for nothing";
                taken.Add(new(o.Index, o.Class, "Moneybags", why));
                rows.Add(w[0] >> 8 & 0x7F);
                words.Add($"Moneybags is left out ({why}).");
            }
        }
        // A homeworld doorway that waits for a piece of the old ground opens on its eggs alone.
        List<(int, int, int)> ownWords = [];
        foreach (var (ev, id, said) in GroundDoorFlags)
        {
            if (!map.Locations.Any(l => l.Id == ev && l.Region == main)) continue;
            foreach (var marker in objects.Where(o => o.Class == YearOfTheDragonTerrainCompiler.DoorwayMarker))
                if (own.TryGetValue(marker.Index, out var w) && w[0] == id && w[MarkerFlagWord] >= 0)
                {
                    ownWords.Add((marker.Index, MarkerFlagWord, -1));
                    words.Add(said + ".");
                }
        }
        return new(eggs, taken, rows, ownWords, words) { Lying = [.. lying.Order()] };
    }

    internal static YotdTakenOut ThiefWithoutRoute(YotdAreaObject thief) =>
        new(thief.Index, thief.Class, "the egg thief", "there is no clear course for both routes. Pick up his egg on the ground");

    // -----------------------------------------------------------------------------------------------------------------
    // Homeworlds: what must stay together on a new ground.

    /// <summary>A homeworld vehicle's pieces (measured 2026-11-24 on the four homeworlds): 0x204 where Spyro boards (the
    /// leader), 0x28B the vehicle, 0x202 and 0x238 its helpers (0x238 shares 0x202's data in Midday Garden); in Sunrise
    /// Spring all three stand at one spot, in Midday Garden and Evening Lake 460-1,270 units apart.</summary>
    public static readonly IReadOnlySet<int> VehicleClasses = new HashSet<int> { 0x204, 0x28B, 0x202, 0x238 };
    public const int VehicleBoard = 0x204;
    /// <summary>Midnight Mountain's way to the Sorceress: 0x3B6 the gate (own word 0 = the 100 eggs it waits for), 0x3B5 the
    /// portal (own words 0-2 the place it opens, loading her lair), Bianca 0x029 who opens it.</summary>
    public const int SorceressGate = 0x3B6, SorceressPortal = 0x3B5, Bianca = 0x029;
    /// <summary>Moneybags' chase (Midnight Mountain, after the Sorceress): class 0x0B3; own data holds two runs, each a
    /// header [count, 0, 0x10000, offset of its points] and count points [x, y, z, 0] in world units (16 and 6 in the release).</summary>
    public const int ChaseClass = 0x0B3;
    /// <summary>Pieces this far from their leader (across) stay with it; people this near a vehicle's boarding place too.</summary>
    public const float GroupReach = 1400, GroupPeople = 420;

    /// <summary>A group of a homeworld's objects kept together on a new ground: what it is ("vehicle", "portal"), its leader
    /// and every member (the leader too) with its place and heading as the game has them.</summary>
    public sealed record Together(string Kind, int Leader, IReadOnlyList<YotdAreaObject> Members, string Words);

    /// <summary>The homeworld's groups that must stay together (none for an ordinary level): its vehicle (the boarding place,
    /// the vehicle and its helpers, the people standing at it) and Midnight Mountain's way to the Sorceress (her gate, the
    /// portal, the Bianca nearest it). Objects already given a place (<paramref name="fixedPlaces"/>: doorway markers and
    /// what stands at a doorway) stay out of them.</summary>
    public static List<Together> Groups(YearOfTheDragonLevel level, IReadOnlyList<YotdAreaObject> objects, IReadOnlySet<int> fixedPlaces)
    {
        List<Together> groups = [];
        if (YearOfTheDragonAreas.Play(level) != YearOfTheDragonPlay.Homeworld) return groups;
        var free = objects.Where(o => !fixedPlaces.Contains(o.Index)).ToList();
        float D(YotdAreaObject a, YotdAreaObject b) => MathF.Sqrt((a.Position.X - b.Position.X) * (a.Position.X - b.Position.X) + (a.Position.Y - b.Position.Y) * (a.Position.Y - b.Position.Y));
        if (free.FirstOrDefault(o => o.Class == VehicleBoard) is { } board)
        {
            var members = free.Where(o => o.Index == board.Index || VehicleClasses.Contains(o.Class) && D(o, board) <= GroupReach
                || YearOfTheDragonNewGroundObjects.Role(o) is "character" or "other" && o.Class is not (0x110 or 0x121 or 0x3F3 or YearOfTheDragonTerrainCompiler.DoorwayMarker) && D(o, board) <= GroupPeople).ToList();
            groups.Add(new("vehicle", board.Index, members, $"{level.Name}'s vehicle stands whole on the new ground: where Spyro boards it, the vehicle and its helpers{(members.Count > 3 ? ", and the people at it," : "")} keep their places to each other"));
        }
        if (free.FirstOrDefault(o => o.Class == SorceressGate) is { } gate)
        {
            var portal = free.Where(o => o.Class == SorceressPortal).MinBy(o => D(o, gate));
            var bianca = free.Where(o => o.Class == Bianca).MinBy(o => D(o, gate));
            List<YotdAreaObject> members = [gate];
            if (portal is not null && D(portal, gate) <= GroupReach) members.Add(portal);
            if (bianca is not null && D(bianca, gate) <= GroupReach) members.Add(bianca);
            groups.Add(new("portal", gate.Index, members, $"{level.Name}'s way to the Sorceress stands whole on the new ground: her gate (100 eggs), the portal (and where it opens, kept in its own data) and Bianca keep their places to each other"));
        }
        return groups;
    }

    /// <summary>Places a group on the new ground: its leader on reached, plain, open floor (<paramref name="cells"/> in a
    /// random order), far enough from the start and from <paramref name="avoid"/>, where every member finds floor at the
    /// height it had over the leader's floor (within 48 units); each member as high over its floor as it stood over the old
    /// one, its heading kept. Null: no such place (the homeworld is made again with another seed).</summary>
    public static Dictionary<int, (Vector3f At, int Heading)>? Place(Together group, YearOfTheDragonAreaData data, Spyro2ScatterFloor floor, Spyro2ScatterSurvey survey,
        Vector3f start, IReadOnlyList<Vector3f> avoid, long seed)
    {
        var leader = group.Members.First(m => m.Index == group.Leader);
        float OldFloor(YotdAreaObject o) => YearOfTheDragonHomeworlds.FloorBelow(data, o.Position with { Z = o.Position.Z + 32 }) ?? o.Position.Z;
        float leadFloor = OldFloor(leader);
        var rnd = new Generation.LevelRandom(seed ^ 0x544F_4745);
        var cells = survey.Order.ToList();
        for (int k = 0; k < Math.Min(4000, cells.Count * 2); k++)
        {
            var c = cells[rnd.Next(cells.Count)];
            var at = floor.Point(c);
            if (Far(at, start) < 700 || avoid.Any(a => Far(at, a) < 450) || survey.Openness(c) < 4) continue;
            Dictionary<int, (Vector3f, int)> placed = [];
            foreach (var m in group.Members)
            {
                float dx = m.Position.X - leader.Position.X, dy = m.Position.Y - leader.Position.Y;
                float want = at.Z + OldFloor(m) - leadFloor;
                var target = new Vector3f(at.X + dx, at.Y + dy, want);
                if (floor.Under(target with { Z = want + 48 }, 8, 96) is not { } p || !floor.IsPlain(p) || MathF.Abs(floor.Point(p).Z - want) > 48) { placed.Clear(); break; }
                float z = floor.Point(p).Z + (m.Position.Z - OldFloor(m));
                placed[m.Index] = (new(MathF.Round(target.X), MathF.Round(target.Y), MathF.Round(z)), m.Heading);
            }
            if (placed.Count == group.Members.Count) return placed;
        }
        return null;
    }

    private static float Far(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>Moneybags' chase laid over the new ground: each run's points from the chase's new place out along floor
    /// Spyro walks (steps up of at most 24 units, so Moneybags never floats or sinks between two points), a cell in from
    /// every edge where the ground allows, to about the run's own length and, for the first run, back again (a loop, as
    /// the game's); he runs straight from point to point, so every leg lies over floor all the way with room either side
    /// (<c>Clear</c>); the points on the floor. Returns own-data words to write [word, value] (empty: no chase or no room
    /// to run).</summary>
    public static List<(int Word, int Value)> ChasePath(byte[] mainLogic, string name, int index, Vector3f at, Spyro2ScatterFloor floor, Spyro2ScatterSurvey survey)
    {
        List<(int, int)> words = [];
        var file = YearOfTheDragonLogicFile.Parse(mainLogic, name);
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int own = I32(mainLogic, objectsAt + 8 + index * YotdAreaObject.RecordBytes);
        if (own <= ownAt || own >= ownAt + ownLength) return words;
        int end = ownAt + ownLength;
        var starts = Enumerable.Range(0, file.ObjectCount).Select(i => I32(mainLogic, objectsAt + 8 + i * YotdAreaObject.RecordBytes)).Where(o => o > own && o < end);
        if (starts.Any()) end = starts.Min();
        // The runs: a header [count, 0, 0x10000, offset] whose offset names the word right after it.
        List<(int Word, int Count)> runs = [];
        for (int w = 0; own + 4 * (w + 4) <= end; w++)
        {
            int a = own + 4 * w;
            if (I32(mainLogic, a + 4) == 0 && I32(mainLogic, a + 8) == 0x10000 && I32(mainLogic, a + 12) == a + 16 && I32(mainLogic, a) is > 1 and <= 64 && a + 16 + 16 * I32(mainLogic, a) <= end)
                runs.Add((w + 4, I32(mainLogic, a)));
        }
        if (runs.Count == 0 || floor.Under(at with { Z = at.Z + 48 }, 8, 200) is not { } first) return words;
        // Floor Spyro walks from the chase's place: steps of one cell, up at most 24 units, down at most 64; first only
        // over floor a cell in from every edge and wall (Moneybags runs fast and swings wide at a turn: a run laid along an
        // edge sent him off it and down into the water, emulator 2026-11-28), else over any such floor.
        bool Inner(Spyro2ScatterFloor.Place c)
        {
            float z = floor.Point(c).Z;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if ((dx != 0 || dy != 0) && (!floor.FloorsIn(c.X + dx, c.Y + dy).Any(f => !f.Steep && f.Ground == Spyro2ScatterFloor.Ground.Plain && MathF.Abs(f.Z - z) <= 24)
                        || floor.WallIn(c.X + dx, c.Y + dy, z + 8, z + 64)))
                        return false;
            return true;
        }
        (Dictionary<Spyro2ScatterFloor.Place, Spyro2ScatterFloor.Place> Parent, Dictionary<Spyro2ScatterFloor.Place, int> Dist) Walk(bool inner)
        {
            var parent = new Dictionary<Spyro2ScatterFloor.Place, Spyro2ScatterFloor.Place>();
            var dist = new Dictionary<Spyro2ScatterFloor.Place, int> { [first] = 0 };
            var queue = new Queue<Spyro2ScatterFloor.Place>([first]);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (dist[c] > 90) continue;
                float z = floor.Point(c).Z;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        foreach (var (nz, ground, steep) in floor.FloorsIn(c.X + dx, c.Y + dy))
                        {
                            if (steep || ground != Spyro2ScatterFloor.Ground.Plain || nz - z > 24 || z - nz > 64) continue;
                            if (floor.Under(new Vector3f((c.X + dx + 0.5f) * Spyro2ScatterFloor.Cell, (c.Y + dy + 0.5f) * Spyro2ScatterFloor.Cell, nz + 8), 8, 16) is not { } n || dist.ContainsKey(n) || !survey.Reached(n)
                                || inner && !Inner(n)) continue;
                            dist[n] = dist[c] + 1; parent[n] = c; queue.Enqueue(n);
                        }
                    }
            }
            return (parent, dist);
        }
        static Spyro2ScatterFloor.Place? Far(Dictionary<Spyro2ScatterFloor.Place, int> dist) =>
            dist.Where(p => p.Value >= 20 && p.Value <= 70).OrderByDescending(p => p.Value).ThenBy(p => p.Key.X).ThenBy(p => p.Key.Y).Select(p => (Spyro2ScatterFloor.Place?)p.Key).FirstOrDefault();
        var (parentOf, distOf) = Walk(true);
        if (distOf.Count < 40 || Far(distOf) is null) (parentOf, distOf) = Walk(false);
        if (distOf.Count < 40 || Far(distOf) is not { } far) return words;
        List<Vector3f> route = [];
        for (var c = far; ; c = parentOf[c]) { route.Add(floor.Point(c)); if (!parentOf.ContainsKey(c)) break; }
        route.Reverse();
        // Moneybags runs straight from point to point, so each leg must lie over the floor all the way (a leg cutting a
        // corner of the winding route crossed a drop), with room either side and no wall across it.
        bool Clear(Vector3f a, Vector3f b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 1) return true;
            float sx = -dy / len * 24, sy = dx / len * 24;
            int steps = Math.Max(1, (int)MathF.Ceiling(len / (Spyro2ScatterFloor.Cell / 2)));
            for (int s = 1; s < steps; s++)
            {
                float t = s / (float)steps, z = a.Z + (b.Z - a.Z) * t;
                foreach (float side in new[] { 0f, 1f, -1f })
                {
                    var q = new Vector3f(a.X + dx * t + sx * side, a.Y + dy * t + sy * side, z);
                    if (floor.Under(q with { Z = z + 40 }, 8, 80) is not { } f || !floor.IsPlain(f) || MathF.Abs(floor.Point(f).Z - z) > 40
                        || floor.WallIn(f.X, f.Y, floor.Point(f).Z + 8, floor.Point(f).Z + 64)) return false;
                }
            }
            return true;
        }
        // The legs: from each point the farthest point of the route still in a clear straight line; then exactly as many
        // points as the run holds (a shorter run where the legs are more, a leg halved where they are fewer).
        List<Vector3f> Legs(int want)
        {
            List<int> at = [0];
            for (int i = 0; i < route.Count - 1 && at.Count < want;)
            {
                int j = route.Count - 1;
                while (j > i + 1 && !Clear(route[i], route[j])) j--;
                at.Add(j); i = j;
            }
            List<Vector3f> legs = [.. at.Select(i => route[i])];
            while (legs.Count < want)
            {
                int longest = Enumerable.Range(0, legs.Count - 1).MaxBy(k => (legs[k + 1].X - legs[k].X) * (legs[k + 1].X - legs[k].X) + (legs[k + 1].Y - legs[k].Y) * (legs[k + 1].Y - legs[k].Y));
                var mid = new Vector3f((legs[longest].X + legs[longest + 1].X) / 2, (legs[longest].Y + legs[longest + 1].Y) / 2, (legs[longest].Z + legs[longest + 1].Z) / 2);
                if (floor.Under(mid with { Z = mid.Z + 40 }, 8, 80) is { } f) mid = mid with { Z = floor.Point(f).Z };
                legs.Insert(longest + 1, mid);
            }
            return legs;
        }
        float lift = 0;
        foreach (var (word, count) in runs)
        {
            // The first run a loop (out to the far point and back the same way), the others one way out.
            bool loop = word == runs[0].Word;
            var legs = Legs(loop ? count / 2 + 1 : count);
            for (int k = 0; k < count; k++)
            {
                var p = !loop || k < legs.Count ? legs[k] : legs[Math.Max(1, 2 * (legs.Count - 1) - k)];
                words.Add((word + 4 * k, (int)MathF.Round(p.X * 16)));
                words.Add((word + 4 * k + 1, (int)MathF.Round(p.Y * 16)));
                words.Add((word + 4 * k + 2, (int)MathF.Round((p.Z + lift) * 16)));
            }
        }
        return words;
    }

    /// <summary>The ground's eggs to pick up as written (<see cref="YotdNewGround.TaskEggs"/>: [egg, x, y, z world units,
    /// heading]).</summary>
    public static List<int[]> Rows(IEnumerable<(int Egg, Vector3f At, int Heading)> placed, string name) =>
        [.. placed.Select(p =>
        {
            var (x, y, z) = YearOfTheDragonLevelWriter.World(p.At, $"An egg to pick up in {name}");
            return (int[])[p.Egg, x, y, z, p.Heading & 0xFF];
        })];
}
