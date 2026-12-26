using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What becomes of a level's own things when its ground is replaced. The gems, holders, enemies and animals are
/// placed afresh (<see cref="Spyro2Scatter"/>); this is about the rest: the people, the checkpoint fairies, the chests and
/// jars, and everything that was built for the old ground.
/// <para>Until 2.0 every one of them was kept: a thing that happened to have any floor under it stayed, the others went
/// onto the nearest floor, reached or not, at the floor's own height. In a game with all 21 levels new, 497 things stood out
/// of bounds, 79 fish, sharks and water plants stood on dry land, and every fairy hung with her legs in the ground (she
/// floats 96 over it).</para>
/// By rule now (<see cref="Of"/>):
/// <list type="bullet">
/// <item><b>scenery and machines of the old ground</b> (<see cref="Built"/>: lamps, torches, trees, statues, doors, buttons,
/// pressure plates, windmills, fences) are put away, and so are the <b>parts of a task the new ground loses</b> and its
/// power-up gates; the parts of a task that still works stay (<see cref="Parts"/>);</item>
/// <item><b>who starts a game the new ground loses</b> (<see cref="OldGames"/>: the cook with his turtles, the monk of the
/// ice hockey, Hunter's popcorn race) is put away with it: its parts are gone, and the game would begin all the same (the
/// cook's turtle set off for the pot that was put away). Their orb is laid out;</item>
/// <item><b>who waits for a thing that was put away</b> (<see cref="WaitsFor"/>) goes too: they would wait for ever;</item>
/// <item><b>who speaks up as soon as a thing is gone</b> (<see cref="SpeaksWhenGone"/>) goes with it: they would at once;</item>
/// <item><b>things of the water</b> (<see cref="Water"/>) go to the bottom of water Spyro can dive in, or are put away;</item>
/// <item><b>people, fairies, chests and jars</b> stand on floor Spyro reaches, as high over it as they stood on their own
/// ground, and as far along the way through the level as they stood there: who greets Spyro at the start still does;</item>
/// <item><b>the banners</b> at the start and the way out go along with those (<see cref="Banners"/>).</item>
/// </list>
/// The classes are read off the levels' own models (the picture sheets of the USA disc, 2026-12-22).</summary>
internal static class Spyro2OldThings
{
    public enum Fate
    {
        /// <summary>An unseen helper of the level's scripts, or a thing placed elsewhere (gems, creatures): not judged here.</summary>
        Leave,
        /// <summary>Stands on reached floor, at its place along the way.</summary>
        Stand,
        /// <summary>A fairy: over reached floor beside the way.</summary>
        Hover,
        /// <summary>In deep water, else put away.</summary>
        Swim,
        /// <summary>Beside the start or the way out, else put away.</summary>
        Banner,
        /// <summary>Put away with the old ground.</summary>
        Gone,
    }

    /// <summary>Scenery and machines built for the old ground.</summary>
    public static readonly IReadOnlySet<int> Built = new HashSet<int>
    {
        // Summer Forest's and the other homeworlds': buttons on the walls, Ripto's banners high on the castle.
        325, 205,
        // Glimmer: torches, the crystal lamps of Kanga's and Roo's tasks.
        140, 540,
        // Idol Springs: the native held in the vines, totems, pillars, signs, the block floor, the tool box, the idol's puzzle stones.
        290, 294, 416, 421, 485, 489, 547, 548, 549, 550, 551, 552,
        // Colossus: the rink's glass and puck, the grey crystals (Winter Tundra has them too).
        33, 35, 397,
        // Hurricos: plants, stones, insulators, sparks, windmills, sand, barriers, buttons.
        51, 52, 53, 56, 59, 60, 62, 64, 65, 72, 77, 91, 92, 115, 121, 123, 124, 139, 185,
        // Aquaria Towers: buttons and the towers' doors.
        321, 337, 349, 350, 351, 352, 353,
        // Sunny Beach: shells, the turtles' glass tanks, pressure plates, the pot.
        179, 186, 188, 293, 472,
        // Skelos Badlands: the grid, the bones, cacti.
        102, 103, 108, 114, 506,
        // Crystal Glacier: ice spikes, the frozen fish, the rope bridge's posts, the snowball.
        78, 90, 142, 147, 153,
        // Breeze Harbor: gears, the propeller, cannons and their targets, crates, cranes, the trolley, boats, log piles, mines, signs.
        32, 167, 268, 270, 366, 369, 370, 371, 374, 376, 379, 381, 479,
        // Zephyr: seeds, planks and the pen's gates, barrels.
        299, 301, 302, 333, 493,
        // Scorch: the doors and buttons, camels, flags, palms, Hunter's springboards.
        50, 382, 423, 427, 428, 495, 505,
        // Shady Oasis: bushes, railings, the lava rocks' door.
        390, 500, 525, 526, 536,
        // Magma Cone: the chain, lava rocks, the elevator, crystals.
        83, 145, 267, 331,
        // Fracture Hills: hives, trees, the Earthshapers' stones, doors.
        17, 105, 136, 276, 283, 492,
        // Mystic Marsh: eggs, the pot, the bird bath, the stork, the jeep, the cauldron, shells.
        21, 23, 304, 377, 498, 511, 515,
        // Cloud Temples: idols, shelves, whirlwinds, bells, wands, stone animals, plants, the fire, trees.
        30, 31, 118, 335, 336, 456, 491, 528, 546, 601, 603, 632,
        // Robotica Farms: plates, tubes, pillars, plants, pumpkins, ramps, the electric fences.
        602, 605, 617, 633, 640, 641, 642, 643,
        // Metropolis: the round platforms, banners.
        646, 647, 654,
    };

    /// <summary>A level's banners, a pair at the start or one each at the start and the way out.</summary>
    public static readonly IReadOnlySet<int> Banners = new HashSet<int> { 580, 581, 46, 347, 348, 341, 117, 342, 346, 345, 582, 583, 344, 343, 635, 636, 637, 638 };

    /// <summary>The power-up gates of the levels' tasks (the pair of cones).</summary>
    public static readonly IReadOnlySet<int> PowerGates = new HashSet<int> { 460, 461, 462, 463, 464, 465, 466, 467 };

    /// <summary>What lives or grows in water: fish and ducks, sharks and divers, water plants, the submarine, the seahorses
    /// and Hunter in his diving gear.</summary>
    public static readonly IReadOnlySet<int> Water = new HashSet<int> { 95, 368, 415, 509, 42, 43, 156, 160, 163, 286, 165, 172, 161, 164, 334 };

    /// <summary>How deep the water must be for each: a shark and its like need more than a pond.</summary>
    public static float WaterFor(int cls) => cls is 156 or 160 or 163 or 172 ? 260 : cls == 165 ? 150 : 110;

    /// <summary>The parts of the tasks that work on any ground (<see cref="Spyro2GameLogic.Lost"/> does not name them): they
    /// stay while their task does.</summary>
    public static readonly IReadOnlyList<(string Task, int Level, int[] Classes)> Parts =
    [
        ("colossus.orb3", 3, [484]),
        ("sunnybeach.orb1", 6, [186, 462]),
        ("skelosbadlands.orb3", 10, [463]),
        ("scorch.orb1", 15, [427]),
        ("fracturehills.orb1", 18, [136, 466]),
        ("fracturehills.orb3", 18, [276, 283]),
        ("mysticmarsh.orb1", 22, [304, 515]),
        ("mysticmarsh.orb3", 22, [23, 42, 43, 377, 515]),
        ("cloudtemples.orb3", 23, [30, 31, 456]),
        ("roboticafarms.orb1", 25, [378]),
        ("roboticafarms.orb2", 25, [378]),
        ("metropolis.orb2", 26, [620]),
    ];

    /// <summary>A thing another waits for at its side: the ox of Metropolis throws the bombs a thing nobody sees (class 654)
    /// makes for him, and does nothing at all without it (played, 2026-12-23). On a new ground it stands where the original
    /// has it, seen from the other: level, thing, its class, the other, its class, how far beside.</summary>
    public static readonly IReadOnlyList<(int Level, int Index, int Class, int Other, int OtherClass, Vector3f Away)> AtTheSide =
        [(26, 41, 654, 28, 595, new Vector3f(49, -28, 0))];

    /// <summary>The changes of a level on a new ground with every such thing at its side, wherever the other went by whatever
    /// hand: the new ground, Random objects or the person at the editor. (A level made earlier gets it back the same way.)</summary>
    public static IReadOnlyList<Spyro2ObjectChange> Beside(Spyro2Level level, IReadOnlyList<(int Class, Vector3f Position)> own, IReadOnlyList<Spyro2ObjectChange> placed)
    {
        foreach (var (l, index, cls, other, otherClass, away) in AtTheSide)
        {
            if (l != level.TemplateIndex || index >= own.Count || other >= own.Count || own[index].Class != cls || own[other].Class != otherClass) continue;
            var lead = placed.FirstOrDefault(c => c.Index == other && !c.IsEmpty);
            if (lead?.Removed == true) continue;
            var at = lead?.Position ?? own[other].Position;
            placed = [.. placed.Where(c => c.Index != index), new Spyro2ObjectChange { Index = index, Position = new(at.X + away.X, at.Y + away.Y, at.Z + away.Z), PlacesFollow = true }];
        }
        return placed;
    }

    /// <summary>Things a task waits for: the word in its giver's own data that names them, and the giver's code that reads
    /// their state, were found on the player's disc for every person of the 21 levels (2026-12-23). Whoever waits for a thing
    /// that was put away waits for ever, and a scene never ends: the Professor of Colossus turned the camera to the spirit
    /// behind the statues, and Spyro could not move again. So a task here is lost with its thing (<see cref="MissesAPart"/>),
    /// unless the thing is one of the task's <see cref="Parts"/>. <c>Index</c> is the thing's number in the level, or -1 for
    /// everything of the class (Bartle walks past the walls and doors Spyro breaks).</summary>
    public static readonly IReadOnlyList<(string Task, int Level, int Giver, int Index, int Class)> WaitsFor =
    [
        ("colossus.orb3", 3, 24, 71, 35),
        // (Fisher looks for his trolley from the first frame, without a talk, and starts the level again for ever without it.)
        ("breezeharbor.orb1", 12, 99, 26, 371),
        ("skelosbadlands.orb3", 10, 56, 151, 102),
        ("scorch.orb1", 15, 48, 44, 460),
        ("magmacone.orb3", 17, 43, 33, 460),
        ("mysticmarsh.orb3", 22, 63, 55, 21),
        ("cloudtemples.orb3", 23, 56, -1, 528),
        ("roboticafarms.orb2", 25, 50, 3, 460),
    ];

    /// <summary>People who start a scene of their own as soon as a thing is gone: the warlocks of Cloud Temples stole the
    /// wizards' wands, and a wizard whose wand is no longer with its warlock (the number at +0x30 of his data) takes Spyro to
    /// him and lifts his spell from an idol. On a new ground the wands were put away and the wizards were not: 40 frames after
    /// Spyro landed the nearest one fetched him over 1,360 units, and with no idol there the scene never ended (played,
    /// 2026-12-24). The warlocks are ordinary enemies without them. Level, person, their class, the thing, its class.</summary>
    public static readonly IReadOnlyList<(int Level, int Person, int PersonClass, int Thing, int ThingClass)> SpeaksWhenGone =
        [(23, 1, 455, 33, 456), (23, 35, 455, 34, 456), (23, 36, 455, 37, 456), (23, 38, 455, 39, 456), (23, 56, 455, 55, 456)];

    /// <summary>The changes of a level on a new ground without those whose thing is taken out (<see cref="SpeaksWhenGone"/>):
    /// a level made earlier has them standing about still.</summary>
    public static IReadOnlyList<Spyro2ObjectChange> WithoutEarlySpeakers(Spyro2Level level, IReadOnlyList<int> classes, IReadOnlyList<Spyro2ObjectChange> placed)
    {
        foreach (var (l, person, personClass, thing, thingClass) in SpeaksWhenGone)
        {
            if (l != level.TemplateIndex || person >= classes.Count || thing >= classes.Count || classes[person] != personClass || classes[thing] != thingClass) continue;
            if (!placed.Any(c => c.Index == thing && c.Removed) || placed.Any(c => c.Index == person && c.Removed)) continue;
            placed = [.. placed.Where(c => c.Index != person), new Spyro2ObjectChange { Index = person, Removed = true }];
        }
        return placed;
    }

    /// <summary>Whether a task waits for something that goes with the old ground.</summary>
    public static bool MissesAPart(string task) => WaitsFor.Any(w => w.Task == task && (Built.Contains(w.Class) || PowerGates.Contains(w.Class))
        && !Parts.Any(p => p.Task == task && p.Classes.Contains(w.Class)));

    /// <summary>Tasks that need a way of the old ground nobody would look for there, without which they can't be won: Bo Peep's
    /// cowleks find their pen by a map of about 100 points of the old meadow, of which 9 have floor on a new ground; Gobble's
    /// eight targets swim a round that lies under the new floor; Winter Tundra's rock breaks only when Spyro comes down on its
    /// top with the headbash, and that is higher than he jumps from the floor beside it; the code of Metropolis breaks the
    /// saucer hunt off when Spyro is lower than the old tower and within about 1,500 units of it, which is most of a new ground,
    /// so the Inventor Droid goes with all he gives (made levels played, 2026-12-23). The
    /// map's <c>reliesOn</c> names the way, so <see cref="Spyro2GameLogic.Lost"/> has them; here is who holds the reward, for a
    /// level made before that.</summary>
    public static readonly IReadOnlyList<(string Task, int Level, int Giver)> OldWays =
        [("zephyr.orb1", 13, 28), ("zephyr.orb2", 13, 28), ("breezeharbor.orb2", 12, 100), ("wintertundra.orb3", 21, 20), ("metropolis.orb1", 26, 29), ("metropolis.orb3", 26, 29)];

    /// <summary>The list of lost tasks (<see cref="Spyro2NewGround.TaskRules"/>) a task is on for the first time; 0: it always was.</summary>
    public static int LostSince(string task) => OldWays.Any(w => w.Task == task) ? 2 : task != TrolleyTask && MissesAPart(task) ? 1 : 0;

    /// <summary>Fisher's gears were on the first list already, for the tracks they lie on.</summary>
    private const string TrolleyTask = "breezeharbor.orb1";

    /// <summary>The tasks of a level on a new ground that would be started and never end: the giver is there, a thing they wait
    /// for is not, or can't come. None is right; the Random Game makes such a level again.</summary>
    public static IReadOnlyList<string> Waiting(Spyro2LevelData data) => Waiting(data.Level.TemplateIndex, data.Objects);

    internal static IReadOnlyList<string> Waiting(int level, IReadOnlyList<Spyro2Object> objects)
    {
        static bool Away(Spyro2Object o) => o.Removed || o.Position.Z < -4096;
        return [.. WaitsFor.Where(w => w.Level == level && w.Giver < objects.Count && !Away(objects[w.Giver])
            && (w.Index >= 0 ? w.Index < objects.Count && Away(objects[w.Index]) : objects.Where(o => o.Class == w.Class).All(Away))).Select(w => w.Task)
            .Concat(OldWays.Where(w => w.Level == level && w.Giver < objects.Count && !Away(objects[w.Giver])).Select(w => w.Task))];
    }

    /// <summary>People the class list does not call people: the Electrolls, the Skelos villagers, the Icebuilders and their
    /// shamans, the Land Blubbers, the wizards, the fauns of Magma Cone, Juliet, the Alchemist, Hunter on the bone rider and
    /// the Satyrs. They are of a level's enemies' or animals' classes, so only those of them who have something to say.</summary>
    private static readonly HashSet<int> TalkingKinds = [49, 98, 97, 198, 190, 455, 315, 312, 141, 137, 138];

    /// <summary>The same, read from the player's disc.</summary>
    public static IReadOnlySet<int> Speakers(Spyro2Disc disc, Spyro2Level level)
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        return Speakers(Spyro2LevelData.Parse(level, entry), entry);
    }

    /// <summary>The objects of a level who talk to Spyro (by their lines in the level's object file).</summary>
    public static IReadOnlySet<int> Speakers(Spyro2LevelData data, byte[] entry)
    {
        var talking = data.Objects.Where(o => !o.Removed && TalkingKinds.Contains(o.Class)).Select(o => o.Index).ToHashSet();
        if (talking.Count == 0) return talking;
        var logic = Spyro2LevelData.Subfile(entry, data.Level.Name)[3];
        try
        {
            var lines = Spyro2Talk.Lines(data.Level.TemplateIndex, entry.AsSpan(logic.Offset, logic.Size).ToArray(), data.Level.Name);
            talking.IntersectWith(lines.Where(l => l.Speaker.Length > 0).SelectMany(l => l.Objects));
        }
        catch (InvalidDataException) { talking.Clear(); }
        return talking;
    }

    public static bool IsPerson(Spyro2Object o, IReadOnlySet<int> speakers) =>
        speakers.Contains(o.Index) || Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc && !Fairies.Contains(o.Class);

    private static readonly HashSet<int> Fairies = [272, 648];

    /// <summary>The lost orbs whose giver has something to say without their game (<see cref="Spyro2Talk.Table"/>), asks
    /// nothing, starts nothing and stays where they are (each talked to twice and watched in the running game, 2026-12-22):
    /// Summer Forest's Hunter (how to jump, glide and hover), King Flippy, Amper, Spike and Watt, Lumpy, Shaman Tok, Basil.
    /// (Juliet is not one of them: after her first words she walks off to her Romeo, through the new ground.)</summary>
    public static readonly IReadOnlySet<string> OnlyTalk = new HashSet<string>(StringComparer.Ordinal)
    {
        "summerforest.orb1", "aquariatowers.orb1", "hurricos.orb1", "hurricos.orb2", "hurricos.orb3", "skelosbadlands.orb1", "skelosbadlands.orb2",
        "crystalglacier.orb2", "mysticmarsh.orb2",
    };

    /// <summary>Who has a part in a lost game besides its giver, and starts it by talking: the second Professor with his seeds,
    /// the Alchemist who asks to be brought past the Earthshapers; and what it is played with: the cowleks, Gobble's targets, the rock, the saucers.</summary>
    public static readonly IReadOnlyList<(string Task, int Level, int Class)> Players =
        [("zephyr.orb3", 13, 197), ("fracturehills.orb2", 18, 141), ("zephyr.orb1", 13, 196), ("breezeharbor.orb2", 12, 367), ("wintertundra.orb3", 21, 682), ("metropolis.orb3", 26, 594)];

    /// <summary>Givers whose game a new ground can bring along (<see cref="Spyro2GlimmerHunt"/>, <see cref="Spyro2LampChase"/>):
    /// they go only when it could not.</summary>
    public static bool MayCome(Spyro2Level level, int index) =>
        level.TemplateIndex == Spyro2GlimmerHunt.Level && index == Spyro2GlimmerHunt.Guide || level.TemplateIndex == Spyro2LampChase.Level && index == Spyro2LampChase.Bruno;

    /// <summary>The people whose games are all lost on a new ground (<see cref="Spyro2GameLogic.Lost"/>): every reward they
    /// hand over is an orb whose task needs the old ground, and more than a talk (<see cref="OnlyTalk"/>). Someone who hands
    /// over a talisman stays (they thank Spyro at the end of the level), and so does who has another game that works.</summary>
    public static IReadOnlySet<int> OldGames(Spyro2LevelData data, byte[] entry)
    {
        var home = Spyro2Levels.All[data.Level.TemplateIndex];
        var sub = Spyro2LevelData.Subfile(entry, data.Level.Name)[3];
        try { return OldGames(home, Spyro2Talk.Givers(home, entry.AsSpan(sub.Offset, sub.Size).ToArray()), data.Objects.Select(o => (o.Index, o.Class))); }
        catch (InvalidDataException) { return new HashSet<int>(); }
    }

    /// <summary>The same from who hands over what (<see cref="Spyro2Talk.Givers"/>) and the level's objects.</summary>
    internal static IReadOnlySet<int> OldGames(Spyro2Level home, IReadOnlyDictionary<int, IReadOnlySet<string>> givers, IEnumerable<(int Index, int Class)> objects)
    {
        var lost = Spyro2GameLogic.Lost(home).Where(l => l.Kind == "orb" && !OnlyTalk.Contains(l.Id)).Select(l => l.Id).ToHashSet(StringComparer.Ordinal);
        var kinds = Players.Where(p => p.Level == home.Index && lost.Contains(p.Task)).Select(p => p.Class).ToHashSet();
        return givers.Where(g => g.Value.Count > 0 && g.Value.All(lost.Contains)).Select(g => g.Key)
            .Concat(objects.Where(o => kinds.Contains(o.Class) || SpeaksWhenGone.Any(s => s.Level == home.Index && s.Person == o.Index && s.PersonClass == o.Class && !Kept(home, s.ThingClass)))
                .Select(o => o.Index)).ToHashSet();
    }

    /// <summary>Places of the old ground that nothing marks and that take hold of Spyro when he comes there: the whirlwinds up to
    /// its ledges (1024), the currents that push him (1030 swimming, 1051 on foot as well), the stretches where his glide ends
    /// (1037: no height asked, up to 9,000 units long), the camera of Magma Cone's lift (1025). On a new ground they lay anywhere,
    /// across the way too.</summary>
    public static readonly IReadOnlySet<int> Zones = new HashSet<int> { 1024, 1025, 1030, 1037, 1051 };

    /// <summary>What becomes of an object of a level whose ground is replaced.</summary>
    /// <param name="games">Who starts a game the new ground loses (<see cref="OldGames"/>).</param>
    public static Fate Of(Spyro2Level level, Spyro2Object o, IReadOnlySet<int> speakers, IReadOnlySet<int>? games = null)
    {
        if (Zones.Contains(o.Class)) return Fate.Gone;
        if (Spyro2TerrainCompiler.Helpers.Contains(o.Class)) return Fate.Leave;
        if (games?.Contains(o.Index) == true) return Fate.Gone;
        if (Water.Contains(o.Class) && !Kept(level, o.Class)) return Fate.Swim;
        if (Fairies.Contains(o.Class)) return Fate.Hover;
        if (IsPerson(o, speakers)) return Fate.Stand;
        if (Banners.Contains(o.Class)) return Fate.Banner;
        if (Built.Contains(o.Class) || PowerGates.Contains(o.Class)) return Kept(level, o.Class) ? Fate.Stand : Fate.Gone;
        if (Spyro2Scatter.Role(o.Class) != Spyro2ScatterRole.Fixed) return Fate.Leave;
        return Seen(o.Class) ? Fate.Stand : Fate.Leave;
    }

    /// <summary>Whether a kind is part of a task its level keeps on a new ground.</summary>
    public static bool Kept(Spyro2Level level, int cls)
    {
        var tasks = Parts.Where(p => p.Level == level.TemplateIndex && p.Classes.Contains(cls)).Select(p => p.Task).ToHashSet();
        if (tasks.Count == 0) return false;
        tasks.ExceptWith(Spyro2GameLogic.Lost(Spyro2Levels.All[level.TemplateIndex]).Select(l => l.Id));
        return tasks.Count > 0;
    }

    /// <summary>A kind that is seen: named in the class list, or one of the parts above.</summary>
    private static bool Seen(int cls) => Spyro2Classes.Find(cls) is { Known: true } || SeenUnnamed.Contains(cls) || Parts.Any(p => p.Classes.Contains(cls));

    /// <summary>Kinds the class list has no name for that stand about for Spyro: the strong chests and the "?" vase, the life
    /// jar, Idol Springs' workers, Winter Tundra's boulder, the creatures of Robotica Farms and Metropolis.</summary>
    private static readonly HashSet<int> SeenUnnamed = [202, 203, 204, 206, 563, 284, 682, 378, 620, 657];
}

/// <summary>A level's own ground, asked how its things stood on it: how high over the floor and how far along the way.</summary>
internal sealed class Spyro2OldGround
{
    private readonly Spyro2LevelData _data;
    private readonly Spyro2ScatterFloor _floor;
    private readonly Dictionary<Spyro2ScatterFloor.Place, int> _walk;
    private readonly int _far;
    private readonly float _reach;

    /// <summary>A thing higher than this over the floor stood over a drop or on something that is not collision.</summary>
    public const float MostHeight = 128;

    public Spyro2OldGround(Spyro2LevelData data)
    {
        _data = data;
        _floor = Spyro2ScatterFloor.From(data);
        _walk = _floor.Walk(data.Start, data.Objects.Where(o => o.Gems > 0).Select(o => o.Position));
        // (The things a glide from a gem reaches start a walk of their own: the farthest is the ninety-eighth hundredth.)
        var steps = _walk.Values.Order().ToList();
        _far = steps.Count == 0 ? 0 : steps[(int)(steps.Count * 0.98)];
        _reach = data.Objects.Where(o => !o.Removed && o.Position.Z > -4096).Select(o => Flat(o.Position, data.Start)).DefaultIfEmpty(1).Max();
    }

    private static float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private float? Over(Vector3f p) => _floor.Under(p, 24, 2048) is { } at ? p.Z - _floor.Point(at).Z : null;

    /// <summary>Whether there was no floor under it at all, however far down.</summary>
    public bool Nowhere(Vector3f p) => Over(p) is null;

    /// <summary>How high an object stood over its floor; a higher one than <see cref="MostHeight"/>, or one without a floor,
    /// takes the middle height of its kind in the level.</summary>
    public float Height(Spyro2Object o)
    {
        if (Over(o.Position) is float h && h <= MostHeight) return MathF.Max(0, h);
        var kin = _data.Objects.Where(k => k.Class == o.Class && !k.Removed).Select(k => Over(k.Position)).OfType<float>().Where(k => k <= MostHeight).Order().ToList();
        // (All of its kind high in the air or over no plain floor: Zephyr's birds, Crystal Glacier's bugs on the ice.)
        return kin.Count > 0 ? MathF.Max(0, kin[kin.Count / 2]) : Grounding.ObjectRest.OverFloor(Grounding.RestGame.Spyro2, o.Class, _data.Level.Name);
    }

    /// <summary>How far along the way through the level it stood (0 at the start, 1 at the far end); off the walk, by its
    /// distance from the start.</summary>
    public double Along(Vector3f p) =>
        _far > 0 && _floor.Under(p, 24, 400) is { } at && _walk.TryGetValue(at, out int steps) ? Math.Min(1, steps / (double)_far)
            : Math.Min(1, Flat(p, _data.Start) / Math.Max(1, _reach));

    /// <summary>Whether it stood in the first part of the level, before Spyro.</summary>
    public bool AtStart(Vector3f p) => Flat(p, _data.Start) <= 660 && MathF.Abs(p.Z - _data.Start.Z) <= 280;

    /// <summary>Whether two things stood together.</summary>
    public static bool Beside(Vector3f p, Vector3f q, float reach) => Flat(p, q) <= reach && MathF.Abs(p.Z - q.Z) <= 128;
}

/// <summary>The places of a new ground for a level's own things: floor Spyro reaches (and comes back from), beside the way
/// for those he meets and off it for what he finds, as far along the way as each stood on the level's own ground.</summary>
internal sealed class Spyro2NewPlaces
{
    /// <summary>What a place is for.</summary>
    public enum For { Person, Fairy, Find, Thing }

    public Spyro2ScatterFloor Floor { get; }
    public Spyro2ScatterSurvey Survey { get; }
    private readonly Vector3f _start;
    private readonly int _heading;
    private readonly List<(Vector3f At, float Room)> _used = [];
    private readonly Lazy<Spyro2RewardGround> _ground;
    private readonly Lazy<List<(Vector3f Bed, float Top, double Along)>> _pools;
    private readonly Lazy<Dictionary<Spyro2ScatterFloor.Place, (bool Way, bool End)>> _kind;

    public Spyro2NewPlaces(Spyro2ScatterFloor floor, Vector3f start, int heading, Spyro2ScatterSurvey? survey = null)
    {
        Floor = floor; _start = start; _heading = heading;
        Survey = survey ?? floor.Survey(start, requireReturn: true);
        _ground = new(() => new Spyro2RewardGround(floor, start, [], requireReturn: true));
        _kind = new(() => Survey.Order.Where(c => Survey.Openness(c) >= 1).ToDictionary(c => c, c => (_ground.Value.OnWay(c), _ground.Value.DeadEnd(c))));
        _pools = new(() =>
        {
            var reached = floor.DiveSites(Survey.Walk);
            return [.. floor.PoolBottoms(110).Where(p => reached.Contains(p.Bottom)).Select(p => (floor.Point(p.Bottom), p.Water, 0.0))];
        });
    }

    /// <summary>False: Spyro reaches next to no floor (a ground too small to place anything by).</summary>
    public bool Any => Survey.Order.Count > 0;

    public void Take(Vector3f p, float room) => _used.Add((p, room));
    /// <summary>What already has its place.</summary>
    public IReadOnlyCollection<Vector3f> Taken => [.. _used.Select(u => u.At)];

    private static float Flat2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    public bool Free(Vector3f p, float room) => _used.All(u => MathF.Abs(u.At.Z - p.Z) > 200 || Flat2(u.At, p) >= Math.Max(room, u.Room) * Math.Max(room, u.Room));

    /// <summary>Whether a thing already stands well on this ground: on reached floor, at its own height over it.</summary>
    public bool Stands(Vector3f p, float height) => Floor.Under(p, 16, height + 64) is { } at && Survey.Reached(at) && Floor.IsPlain(at) && MathF.Abs(p.Z - height - Floor.Point(at).Z) <= 12;

    private bool Good(Spyro2ScatterFloor.Place c, int open) =>
        Survey.Reached(c) && Floor.IsPlain(c) && Floor.IsLevel(c) && Survey.Openness(c) >= open && !Floor.NearDoorway(Floor.Point(c), 200) && !Floor.WallNear(Floor.Point(c), 40);

    /// <summary>The place for a thing that stood <paramref name="along"/> the way through its level.</summary>
    /// <param name="salt">A number of its own, so things do not all take the same corner of a room.</param>
    public Vector3f? Along(double along, For what, float room, int salt, Func<Vector3f, bool>? may = null)
    {
        double want = Math.Clamp(along, 0.1, 0.96);
        float fromStart = what == For.Person ? 420 : 300;
        foreach (int stage in new[] { 0, 1, 2 })
        {
            Vector3f? best = null; double score = double.MaxValue;
            foreach (var (c, (way, end)) in _kind.Value)
            {
                double s = Math.Abs(Survey.Depth(c) - want) * 12;
                if (s >= score) continue;
                s += what switch
                {
                    For.Person or For.Fairy => way ? 0 : 1.6,
                    For.Find => (way ? 1.5 : 0) + (end ? -0.9 : 0),
                    _ => way ? 0.4 : 0,
                };
                s += ((uint)(c.X * 73856093 ^ c.Y * 19349663 ^ (salt + 1) * 83492791) >> 7 & 1023) / 1023.0 * 0.5;
                if (s >= score) continue;
                int open = stage == 2 ? 1 : what is For.Person ? 3 : 2;
                if (!Good(c, open)) continue;
                var q = Floor.Point(c);
                if (Flat2(q, _start) < fromStart * fromStart || !Free(q, stage == 0 ? room : room * 0.6f) || stage < 2 && may?.Invoke(q) == false) continue;
                if (what == For.Person && Spyro2TalkGround.Facing(Floor, q, 0) is null) continue;
                best = q; score = s;
            }
            if (best is { } found) { Take(found, room); return found; }
        }
        return null;
    }

    /// <summary>The way a person looks: down the stretch Spyro comes by, where there is floor in front of them to talk on.</summary>
    public int Looks(Vector3f at) => Looks(at, Survey.Arrival(at));
    public int Looks(Vector3f at, Vector3f to)
    {
        int way = Spyro2Scatter.Facing(at, to);
        return Spyro2TalkGround.Facing(Floor, at, way) ?? way;
    }

    /// <summary>A place turned and moved with a thing it belongs to (the start, the way out): <paramref name="offset"/> on the
    /// old ground, turned by <paramref name="turn"/>. Only where floor joins it to <paramref name="anchor"/>.</summary>
    private Vector3f? Beside(Vector3f anchor, double angle, float distance, float room, int open)
    {
        var p = new Vector3f(anchor.X + distance * (float)Math.Cos(angle), anchor.Y + distance * (float)Math.Sin(angle), anchor.Z);
        if (Floor.Under(p, 56, 72) is not { } c || !Good(c, open)) return null;
        var q = new Vector3f(MathF.Round(p.X), MathF.Round(p.Y), Floor.Point(c).Z);
        return Free(q, room) && Survey.ClearWalk(q, Floor.Under(anchor, 40, 72) is { } a ? Floor.Point(a) : anchor) ? q : null;
    }

    /// <summary>Who greets Spyro at the start: ahead of him and a little to one side, in his view, as in the game (164 to 600
    /// units from him, half of them within 300, at most thirty degrees off the way he faces).</summary>
    public (Vector3f At, int Heading)? Greeter(double angle, float distance, Func<Vector3f, bool>? canTalk = null)
    {
        double ahead = _heading / 128.0 * Math.PI;
        double side = angle < 0 ? -1 : 1;
        List<(double Angle, float Distance)> tries = [(Math.Clamp(angle, -0.6, 0.6), Math.Clamp(distance, 190, 420))];
        foreach (float d in new[] { 300f, 260f, 350f, 220f, 410f, 480f, 560f })
            foreach (double a in new[] { 0.42, 0.3, 0.55, 0.7 }) { tries.Add((side * a, d)); tries.Add((-side * a, d)); }
        foreach (var (a, d) in tries)
            if (Beside(_start, ahead + a, d, 120, 2) is { } at && (canTalk?.Invoke(at) ?? Spyro2TalkGround.Facing(Floor, at, 0) is not null))
            {
                Take(at, 200);
                return (at, Looks(at, _start));
            }
        return null;
    }

    /// <summary>Who stands by the way out when the last room has no stage for both (<see cref="Spyro2ScatterSurvey.FindFinish"/>):
    /// beside it, on the side Spyro comes from.</summary>
    public (Vector3f At, int Heading)? Closer(Vector3f exit, Func<Vector3f, bool>? canTalk = null)
    {
        var from = Survey.Arrival(exit);
        double way = Math.Atan2(from.Y - exit.Y, from.X - exit.X);
        foreach (float d in new[] { 150f, 190f, 240f, 300f, 380f })
            foreach (double a in new[] { 0.75, -0.75, 0.5, -0.5, 1.0, -1.0, 1.4, -1.4 })
                if (Beside(exit, way + a, d, 110, 1) is { } at && (canTalk?.Invoke(at) ?? Spyro2TalkGround.Facing(Floor, at, 0) is not null))
                {
                    Take(at, 200);
                    return (at, Looks(at, from));
                }
        return null;
    }

    /// <summary>A banner beside the start or the way out (<paramref name="anchor"/>, facing <paramref name="heading"/>), at its
    /// own angle and distance or mirrored, else nearer; null: no floor for it.</summary>
    public Vector3f? Flank(Vector3f anchor, int heading, double angle, float distance)
    {
        double way = heading / 128.0 * Math.PI;
        foreach (float d in new[] { distance, distance * 0.75f, distance * 1.25f, 180f, 130f })
            foreach (double a in new[] { angle, -angle, angle * 0.6, -angle * 0.6 })
                if (d is >= 110 and <= 520 && Beside(anchor, way + a, d, 70, 1) is { } at) { Take(at, 70); return at; }
        return null;
    }

    /// <summary>The bottom of deep water Spyro dives in, away from the others; null: this ground has none.</summary>
    /// <param name="round">Where a swimmer goes from its own place: the water must hold all of it (a fish swims up to 64 under
    /// the surface; over a shallower lake it swam through the air).</param>
    public (Vector3f Bed, float Top)? Pool(float depth, int salt, IReadOnlyList<Vector3f>? round = null)
    {
        (Vector3f Bed, float Top)? best = null; double score = double.MaxValue;
        foreach (var (bed, top, _) in _pools.Value)
        {
            if (top - bed.Z < depth || !Free(bed, 90)) continue;
            if (round is { Count: > 0 } && !Holds(bed, top, round)) continue;
            double s = ((uint)((int)bed.X * 73856093 ^ (int)bed.Y * 19349663 ^ (salt + 1) * 83492791) >> 7 & 0xFFFF);
            if (s < score) { score = s; best = (bed, top); }
        }
        if (best is { } b) Take(b.Bed, 90);
        return best;
    }

    /// <summary>How far under the surface a swimmer's round has its highest place.</summary>
    public const float UnderSurface = 64;

    /// <summary>A swimmer's own height over a pool's bed: its round's highest place <see cref="UnderSurface"/> under the surface.</summary>
    public static float Swims(Vector3f bed, float top, IReadOnlyList<Vector3f> round) => top - UnderSurface - Math.Max(0, round.Max(p => p.Z));

    private bool Holds(Vector3f bed, float top, IReadOnlyList<Vector3f> round)
    {
        float own = Swims(bed, top, round);
        foreach (var p in round)
        {
            int steps = 1 + (int)(MathF.Sqrt(p.X * p.X + p.Y * p.Y) / 48);
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps, z = own + p.Z * t;
                bool wet = false;
                foreach (var f in Floor.Floors(bed.X + p.X * t, bed.Y + p.Y * t))
                {
                    if (f.Ground == Spyro2ScatterFloor.Ground.Water) wet |= MathF.Abs(f.Z - top) <= 8;
                    else if (f.Z > z - 24 && f.Z < top + 16) return false;
                }
                if (!wet) return false;
            }
        }
        return true;
    }
}
