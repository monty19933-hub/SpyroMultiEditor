using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The game an object put into a Year of the Dragon level comes from.</summary>
public enum YotdForeignGame { SpyroTheDragon, Spyro2 }

/// <summary>What an object of another game does in a Year of the Dragon level: the job of a Year of the Dragon kind the
/// level already runs (its donor), whose code and settings it takes; it keeps its own game's look.</summary>
public enum YotdForeignRole
{
    /// <summary>A Year of the Dragon gem (class 1) of the same value: Spyro collects it by touching it, it counts toward the
    /// level's gems and the game remembers it.</summary>
    Gem,
    /// <summary>A Year of the Dragon basket (class 200): a flame or a charge breaks it and its gems come out.</summary>
    Holder,
    /// <summary>One of the level's own animals that run from Spyro and turn into a butterfly when flamed.</summary>
    Fodder,
    /// <summary>One of the level's own creatures that attack Spyro and are defeated.</summary>
    Enemy,
    /// <summary>Scenery: drawn where it is put, with its own animation, and nothing else.</summary>
    Prop,
    /// <summary>A collectible of another game's own (Spyro the Dragon's dragon, Spyro 2's orb): the editor's code collects,
    /// counts and remembers it (<see cref="YearOfTheDragonObjectives"/>).</summary>
    Objective,
}

/// <summary>A kind of Spyro the Dragon or Spyro 2 object the Year of the Dragon tab can add: <see cref="Key"/> names it in
/// the edits; <see cref="SourceClass"/> is its class in its own game and <see cref="SourceLevel"/> the level whose model it
/// takes (Spyro the Dragon: the level key, empty for a model every level shares; Spyro 2: the level's name).
/// <see cref="GemValue"/>: a gem's own value. <see cref="Part"/>: the part of a Spyro 2 still model it shows.
/// <see cref="Animations"/>: per animation of the Year of the Dragon creature whose code it runs, its own animation shown
/// (null: matched by what they do, <see cref="Spyro2.Spyro2Spyro1Convert.Match"/>).</summary>
public sealed record YotdForeignKind(string Id, string Name, YotdForeignGame Game, YotdForeignRole Role, int SourceClass, string SourceLevel, string Description)
{
    public string Key => (Game == YotdForeignGame.SpyroTheDragon ? YearOfTheDragonForeign.Spyro1Prefix : YearOfTheDragonForeign.Spyro2Prefix) + Id;
    public int? GemValue { get; init; }
    public int Part { get; init; }
    public IReadOnlyList<int>? Animations { get; init; }
    public string GameName => CrossoverBonus.IsBonus(this)
        ? CrossoverBonus.Flag(SourceClass) == Generation.BonusAssets.Crash ? "Crash Warped" : "Japanese Spyro"
        : Game == YotdForeignGame.SpyroTheDragon ? "Spyro the Dragon" : "Spyro 2";
    /// <summary>The tab's kind words (gem, container, fodder, enemy, other), as Year of the Dragon's own kinds use.</summary>
    public string KindWord => Role switch
    {
        YotdForeignRole.Gem => "gem", YotdForeignRole.Holder => "container", YotdForeignRole.Fodder => "fodder",
        YotdForeignRole.Enemy => "enemy", YotdForeignRole.Objective => "collectible", _ => "other",
    };
}

/// <summary>A kind of another game for one Year of the Dragon level: the level's own kind whose job it does (its class
/// and name; 0 for scenery) and why it can't come in (null: it can).</summary>
public sealed record YotdForeignChoice(YotdForeignKind Kind, int DonorClass, string DonorName, string? Refusal)
{
    public bool CanAdd => Refusal is null;
}

/// <summary>A kind of another game that is not offered, and why, in words for the owner.</summary>
public sealed record YotdForeignRefused(YotdForeignGame Game, string Name, string Reason);

/// <summary>An object of Spyro the Dragon or Spyro 2 put into a Year of the Dragon area (<see cref="YotdAreaEdits.Foreign"/>):
/// its kind (<see cref="YotdForeignKind.Key"/>), place (editor units), heading and, for a gem holder, the gems it gives
/// (null: a gem's own value, a holder's 5). <see cref="Id"/> is unique within the area and never reused.</summary>
public sealed class YotdForeignObject
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public Vector3f Position { get; set; }
    public int Heading { get; set; }
    public int? GemValue { get; set; }
    /// <summary>Optional message for a Japanese sign. Null selects a hint for the level.</summary>
    public string? SignText { get; set; }
    /// <summary>The main area's own object (its index) whose record and own data this one copies, when it takes that object's
    /// place (Random objects' swaps: a creature then wakes, walks and gives its gems as the one it replaces did); it must be
    /// of the kind's donor class. Null: the first of the donor's kind the area places.</summary>
    public int? Donor { get; set; }
    /// <summary>A power-up's or power shrine's settings (<see cref="Powers.YotdPowerSettings.Encode"/>); null for other kinds.</summary>
    public string? Power { get; set; }
    /// <summary>True for generated imports, false for hand placements, null for older projects.</summary>
    public bool? Random { get; set; }
    /// <summary>The exact native row replaced by a random swap, including gems and holders which have no Donor.</summary>
    public int? Replaces { get; set; }
}

/// <summary>Changes Add Object makes to a record it copies for an object of another game: its class (the one given to the
/// kind in this level) and, for scenery, the fields of a plain decoration (never collected, no gems, animated). Not saved:
/// <see cref="YearOfTheDragonForeignWriter"/> makes them each time the level is written.</summary>
public sealed record YotdRecordPatch(int Class, bool Prop)
{
    /// <summary>How the writer's refusals name the object ("The Tree from Spyro the Dragon"); null: by its donor.</summary>
    public string? Name { get; init; }

    /// <summary>A spring chest's gem: the gems that chest holds (its colour); it waits far under the chest.</summary>
    public int? SpringValue { get; init; }

    /// <summary>The pose the object starts in (a spring chest's: the colour of the gem on its lid).</summary>
    public int Pose { get; init; }

    internal void ApplyTo(byte[] r)
    {
        r[0x36] = (byte)Class; r[0x37] = (byte)(Class >> 8);
        // The animation fields start on the converted model's first animation (a gem's colour is set by its code).
        r[0x3C] = r[0x3D] = (byte)Pose; r[0x3E] = 0; r[0x3F] = 0; r[0x40] = 0;
        if (r[0x48] == YearOfTheDragonLevelWriter.RemovedState) r[0x48] = 0;
        if (!Prop) return;
        if (SpringValue is { } v)
        {
            r[0x3C] = r[0x3D] = (byte)Spyro2.ChestGuard.GemColour(v);
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(0x14)) - Spyro2.ChestGuard.KeyDrop);
        }
        r[0x3A] = 0; r[0x3B] = 0x7F; r[0x41] = 1; r[0x43] = 0xFF; r[0x48] = 0; r[0x50] = 0xFF;
    }
}

/// <summary>The kinds of Spyro the Dragon and Spyro 2 that the Year of the Dragon tab's Add Object offers, what each becomes
/// (<see cref="YotdForeignRole"/>), the ones it does not offer (<see cref="Refused"/>), and the edit methods for them.
/// Behaviour comes from Year of the Dragon itself (a kind the level already runs: the level's own code does the work); the
/// look comes from the other game (its model, colours and pictures, converted; <see cref="YearOfTheDragonForeignWriter"/>).</summary>
public static class YearOfTheDragonForeign
{
    public const string Spyro1Prefix = "spyro1:", Spyro2Prefix = "spyro2:";
    /// <summary>What a gem holder gives when no value is chosen (a blue gem, 5).</summary>
    public const int DefaultHolderGems = 5;

    private const YotdForeignGame S1 = YotdForeignGame.SpyroTheDragon, S2 = YotdForeignGame.Spyro2;
    private const YotdForeignRole G = YotdForeignRole.Gem, H = YotdForeignRole.Holder, F = YotdForeignRole.Fodder, E = YotdForeignRole.Enemy, P = YotdForeignRole.Prop;

    private static YotdForeignKind S1Gem(string id, string name, int cls, int value) =>
        new(id, name, S1, G, cls, "", $"Spyro the Dragon's {name.ToLowerInvariant()}: Spyro collects it by touching it, it counts toward the level's gems as a Year of the Dragon gem worth {value} and the game remembers it.")
        { GemValue = value };

    /// <summary>Every kind offered, by game: gems, gem holders, animals, creatures, scenery.</summary>
    public static IReadOnlyList<YotdForeignKind> Kinds { get; } =
    [
        S1Gem("red-gem", "Red gem (1)", 0x053, 1), S1Gem("green-gem", "Green gem (2)", 0x054, 2), S1Gem("blue-gem", "Blue gem (5)", 0x055, 5),
        S1Gem("gold-gem", "Gold gem (10)", 0x056, 10), S1Gem("purple-gem", "Purple gem (25)", 0x057, 25),
        new("chest", "Flame/charge chest", S1, H, 0x0C2, "",
            "Spyro the Dragon's wicker chest, as a Year of the Dragon basket: a flame or a charge breaks it and it gives the gems it holds (choose how many), counted toward the level's gems; it stays broken."),
        new("charge-chest", "Charge chest", S1, H, 0x0C3, "",
            "Spyro the Dragon's charge chest, opening as in its own game: only a charge breaks it (a flame makes it shake), and it gives the gems it holds."),
        new("metal-chest", "Metal chest", S1, H, 0x191, "",
            "Spyro the Dragon's metal chest, as a Year of the Dragon basket: only a supercharged Spyro breaks it (a flame or a charge bounces off) and it gives the gems it holds. It goes only into a level with supercharge ground (a random level made with supercharge tracks)."),
        new("sheep", "Sheep", S1, F, 0x00A, "", "Spyro the Dragon's sheep, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("rabbit", "Rabbit", S1, F, 0x0C1, "", "Spyro the Dragon's rabbit, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("chicken", "Chicken", S1, F, 0x19D, "", "Spyro the Dragon's chicken, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("gnorc", "Gnorc", S1, E, 0x072, "", "Spyro the Dragon's gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with the gnorc's own moves."),
        new("ram", "Ram", S1, E, 0x079, "", "Spyro the Dragon's ram, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with the ram's own moves."),
        new("tree", "Tree", S1, P, 0x0DE, "", "Scenery: one of Spyro the Dragon's trees, drawn where you put it."),
        new("lamp-post", "Lamp post", S1, P, 0x081, "", "Scenery: Spyro the Dragon's lamp post."),
        new("torch", "Torch", S1, P, 0x04A, "", "Scenery: Spyro the Dragon's torch, with its flame."),
        new("red-flag", "Red flag", S1, P, 0x0F3, "", "Scenery: Spyro the Dragon's red flag."),
        new("cactus", "Short cactus", S1, P, 0x0CE, "", "Scenery: Spyro the Dragon's short cactus."),
        // More of Spyro the Dragon's kinds (2026-11-24, as the Spyro 2 tab offers them: the same conversion of their models).
        new("firework-chest", "Firework chest", S1, H, 0x138, "", "Spyro the Dragon's firework chest, opening as in its own game: a flame lights its fuse and it bursts two seconds later, a charge bursts it at once, and it gives the gems it holds (choose how many), counted toward the level's gems; it stays broken."),
        new("spring-chest", "Spring chest", S1, H, 0x149, "", "Spyro the Dragon's spring chest, opening as in its own game: a flame or a charge springs its gem up for a second and a half, and Spyro has to jump and take it (else the chest shuts again); then it breaks and gives the gems it holds (choose how many), counted toward the level's gems; it stays broken."),
        new("strong-chest", "Strong chest (three flames)", S1, H, 0x186, "", "Spyro the Dragon's three-flame chest, opening as in its own game: three flames in quick succession open it, a charge does nothing, and it gives the gems it holds (choose how many), counted toward the level's gems; it stays broken."),
        new("locked-chest", "Locked chest (needs the chest key)", S1, H, 0x0AE, "", "Spyro the Dragon's locked chest, opening as in its own game: once Spyro has a chest key any hit opens it, and it gives the gems it holds (choose how many), counted toward the level's gems; it stays broken. Each key opens one chest; in a level with too few keys the hit alone is enough."),
        new("chest-key", "Chest key", S1, P, 0x0AD, "", "The key of Spyro the Dragon's locked chests: it turns in the air and Spyro takes it by touching it."),
        new("goat", "Goat", S1, F, 0x024, "", "Spyro the Dragon's goat, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("bat", "Bat", S1, F, 0x0D5, "", "Spyro the Dragon's bat, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("frilled-lizard", "Frilled lizard", S1, F, 0x0EE, "", "Spyro the Dragon's frilled lizard, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("spotted-chicken", "Spotted chicken", S1, F, 0x1C5, "", "Spyro the Dragon's spotted chicken, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("small-gnorc", "Small gnorc", S1, E, 0x0A5, "", "Spyro the Dragon's small gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("large-gnorc", "Large gnorc", S1, E, 0x073, "", "Spyro the Dragon's large gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("shepherd", "Shepherd", S1, E, 0x071, "", "Spyro the Dragon's shepherd, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("rat", "Rat", S1, E, 0x0EC, "", "Spyro the Dragon's rat, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("bull", "Bull", S1, E, 0x017, "", "Spyro the Dragon's bull, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("dog", "Dog", S1, E, 0x14F, "", "Spyro the Dragon's dog, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("spear-gnorc", "Spear gnorc", S1, E, 0x0D8, "", "Spyro the Dragon's spear gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("snow-gnorc", "Snow gnorc", S1, E, 0x0C6, "", "Spyro the Dragon's snow gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("armored-gnorc", "Armored gnorc", S1, E, 0x0E7, "", "Spyro the Dragon's armored gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("gun-gnorc", "Gnorc with gun", S1, E, 0x0BA, "", "Spyro the Dragon's gnorc with gun, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("banana-boy", "Banana boy", S1, E, 0x064, "", "Spyro the Dragon's banana boy, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("strongarm", "Strongarm", S1, E, 0x065, "", "Spyro the Dragon's strongarm, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("crocodile", "Crocodile", S1, E, 0x1DB, "", "Spyro the Dragon's crocodile, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("attack-frog", "Attack frog", S1, E, 0x193, "", "Spyro the Dragon's attack frog, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("green-druid", "Green druid", S1, E, 0x10E, "", "Spyro the Dragon's green druid, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("armored-druid", "Armored druid", S1, E, 0x10F, "", "Spyro the Dragon's armored druid, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("snowballer", "Snowballer", S1, E, 0x0D3, "", "Spyro the Dragon's snowballer, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("cannon-gnorc", "Cannon gnorc", S1, E, 0x0D6, "", "Spyro the Dragon's cannon gnorc, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("dockworker", "Dockworker", S1, E, 0x0C8, "", "Spyro the Dragon's dockworker, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("lamp-fool", "Lamp fool", S1, E, 0x07A, "", "Spyro the Dragon's lamp fool, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("fat-bat", "Fat bat", S1, E, 0x03E, "", "Spyro the Dragon's fat bat, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with its own moves."),
        new("tree-2", "Tree (2)", S1, P, 0x0DF, "", "Scenery: Spyro the Dragon's tree (2), drawn where you put it."),
        new("tree-3", "Tree (3)", S1, P, 0x0E0, "", "Scenery: Spyro the Dragon's tree (3), drawn where you put it."),
        new("skinny-tree", "Skinny tree", S1, P, 0x162, "", "Scenery: Spyro the Dragon's skinny tree, drawn where you put it."),
        new("two-ball-tree", "Tall 2-ball tree", S1, P, 0x163, "", "Scenery: Spyro the Dragon's tall 2-ball tree, drawn where you put it."),
        new("wider-tree", "Wider tree", S1, P, 0x164, "", "Scenery: Spyro the Dragon's wider tree, drawn where you put it."),
        new("broad-alpine-tree", "Broad alpine tree", S1, P, 0x1F3, "", "Scenery: Spyro the Dragon's broad alpine tree, drawn where you put it."),
        new("swaying-alpine-tree", "Small swaying alpine tree", S1, P, 0x1F4, "", "Scenery: Spyro the Dragon's small swaying alpine tree, drawn where you put it."),
        new("large-alpine-tree", "Large alpine tree", S1, P, 0x1F7, "", "Scenery: Spyro the Dragon's large alpine tree, drawn where you put it."),
        new("slender-alpine-tree", "Slender alpine tree", S1, P, 0x1F8, "", "Scenery: Spyro the Dragon's slender alpine tree, drawn where you put it."),
        new("wall-lamp", "Wall lamp", S1, P, 0x080, "", "Scenery: Spyro the Dragon's wall lamp, drawn where you put it."),
        new("dw-lamp-post", "Lamp post (Dream Weavers)", S1, P, 0x040, "", "Scenery: Spyro the Dragon's lamp post (dream weavers), drawn where you put it."),
        new("lantern-post", "Lantern post", S1, P, 0x192, "", "Scenery: Spyro the Dragon's lantern post, drawn where you put it."),
        new("tower-flag", "Tower flag", S1, P, 0x0AC, "", "Scenery: Spyro the Dragon's tower flag, drawn where you put it."),
        new("banner", "Beast Makers banner", S1, P, 0x006, "", "Scenery: Spyro the Dragon's beast makers banner, drawn where you put it."),
        new("tall-cactus", "Tall cactus", S1, P, 0x0EF, "", "Scenery: Spyro the Dragon's tall cactus, drawn where you put it."),
        new("stubby-cactus", "Stubby cactus", S1, P, 0x0F2, "", "Scenery: Spyro the Dragon's stubby cactus, drawn where you put it."),
        new("stalactite", "Ice stalactite", S1, P, 0x0F0, "", "Scenery: Spyro the Dragon's ice stalactite, drawn where you put it."),
        new("tent", "Tent", S1, P, 0x092, "", "Scenery: Spyro the Dragon's tent, drawn where you put it."),
        new("tulip", "Tulip flower", S1, P, 0x050, "", "Scenery: Spyro the Dragon's tulip flower, drawn where you put it."),
        new("tulips", "Tulip flowers", S1, P, 0x156, "", "Scenery: Spyro the Dragon's tulip flowers, drawn where you put it."),
        new("swamp-grass", "Swamp grass clump", S1, P, 0x005, "", "Scenery: Spyro the Dragon's swamp grass clump, drawn where you put it."),
        new("grass", "Grass", S1, P, 0x1F5, "", "Scenery: Spyro the Dragon's grass, drawn where you put it."),
        new("pedestal", "Dragon pedestal", S1, P, 0x14B, "", "Scenery: Spyro the Dragon's dragon pedestal, drawn where you put it."),

        new("pot", "Pot (Glimmer)", S2, H, 200, "Glimmer", "Spyro 2's pot, as a Year of the Dragon basket: a flame or a charge breaks it and it gives the gems it holds (choose how many), counted toward the level's gems; it stays broken."),
        new("vase", "Vase (Summer Forest)", S2, H, 201, "Summer Forest", "Spyro 2's vase, as a Year of the Dragon basket: here a flame breaks it too, and it gives the gems it holds."),
        new("jar", "Gem jar (Summer Forest)", S2, H, 209, "Summer Forest", "Spyro 2's gem jar, as a Year of the Dragon basket: a flame or a charge breaks it and it gives the gems it holds."),
        new("chest", "Chest (Skelos Badlands)", S2, H, 207, "Skelos Badlands", "Spyro 2's chest, as a Year of the Dragon basket: a flame or a charge breaks it open and it gives the gems it holds."),
        new("frog", "Frog", S2, F, 454, "Summer Forest", "Spyro 2's frog, doing the job of this level's own animal: it hops about, runs from Spyro, and a flame turns it into a butterfly.")
        { Animations = null },
        new("ladybird", "Ladybird", S2, F, 189, "Glimmer", "Spyro 2's ladybird, doing the job of this level's own animal: it scuttles about, runs from Spyro, and a flame turns it into a butterfly."),
        new("rat", "Rat", S2, F, 166, "Hurricos", "Spyro 2's rat, doing the job of this level's own animal: it scurries about, runs from Spyro, and a flame turns it into a butterfly."),
        new("sheep", "Sheep", S2, F, 300, "Summer Forest", "Spyro 2's sheep, doing the job of this level's own animal: it runs from Spyro, and a flame turns it into a butterfly."),
        new("bone-warrior", "Bone warrior (Skelos Badlands)", S2, E, 89, "Skelos Badlands", "Spyro 2's bone warrior, doing the job of this level's own creature: it comes at Spyro and is defeated as that creature is, with the bone warrior's own moves."),
        new("torch", "Torch (Glimmer)", S2, P, 140, "Glimmer", "Scenery: Glimmer's torch with its flickering flame."),
        new("lamp", "Lamp post (Glimmer)", S2, P, 540, "Glimmer", "Scenery: Glimmer's lamp post."),
        new("hunter", "Hunter (figure)", S2, P, 444, "Summer Forest", "A figure: Hunter stands and moves as in Summer Forest, but does not talk (his lines are Spyro 2's)."),
        new("elora", "Elora (figure)", S2, P, 365, "Summer Forest", "A figure: Elora stands and moves as in Summer Forest, but does not talk."),
        new("moneybags", "Moneybags (figure)", S2, P, 119, "Summer Forest", "A figure: Moneybags stands as in Summer Forest, but does not talk or sell anything."),
        // (2026-11-24, as the Spyro the Dragon tab offers them.)
        new("boulder", "Gem boulder (Winter Tundra)", S2, H, 680, "Winter Tundra", "Spyro 2's gem boulder, as a Year of the Dragon basket: a flame or a charge breaks it and it gives the gems it holds."),
        new("caveman", "Caveman (figure)", S2, P, 57, "Skelos Badlands", "A figure: Skelos Badlands' caveman stands and shifts about as in Spyro 2. He is not a creature: his model has no attack, hurt or defeat moves."),
    ];

    /// <summary>Kinds not offered, with the reason in words.</summary>
    public static IReadOnlyList<YotdForeignRefused> Refused { get; } =
    [
        new(S2, "Gems", "Spyro 2's gems are the very same model as Year of the Dragon's own (the games share it, byte for byte), so a Spyro 2 gem would look exactly like this level's gems: add one of the level's own gems instead."),
        new(S1, "Dragons, the balloonist and the fairies", "Spyro the Dragon's dragons, balloonist and fairies belong to its own story (rescues, saving, travel); Year of the Dragon has no code to run them."),
        new(S2, "Orbs, talismans, Zoe and the talking characters", "They belong to Spyro 2's challenges and story code, which Year of the Dragon does not have; Hunter, Elora and Moneybags come in as figures only."),
        new(S1, "Life chests", "Spyro the Dragon's life chest gives a life, and Year of the Dragon's gem holders give gems: it would mislead. (Its other chests, the strong and metal ones too, come in as baskets: Year of the Dragon's own charge-only vase checks its own number in its code, so a flame or a charge breaks them.)"),
        new(S1, "The wavy-shield gnorc, the green wizard and Beast Makers' torch", "Their models change their faces from frame to frame (a shield, a hat, a flame) or use a face command the editor does not convert yet, so no level could take them."),
    ];

    /// <summary>Whether this is Spyro the Dragon's spring chest.</summary>
    internal static bool IsSpringChest(YotdForeignObject o) => Find(o.Kind) is { } kind && IsSpringChest(kind);
    internal static bool IsSpringChest(YotdForeignKind kind) => kind is { Game: YotdForeignGame.SpyroTheDragon, SourceClass: Spyro2.ChestGuard.SpringChest };

    /// <summary>The gem a spring chest springs up (<see cref="ChestGuard"/>): one more object for each such chest, made as the level is
    /// written and never offered. Its model holds the five gem colours.</summary>
    internal static readonly YotdForeignKind SpringGem = new("spring-gem", "Spring chest's gem", S1, P, 0x053, "", "");

    public static YotdForeignKind? Find(string key) => key == SpringGem.Key ? SpringGem : Kinds.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.Ordinal))
        ?? Universal.CrossoverBonus.Third.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.Ordinal))
        ?? YearOfTheDragonObjectives.Kinds.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.Ordinal))
        ?? Powers.YotdPowers.Kinds.FirstOrDefault(k => string.Equals(k.Key, key, StringComparison.Ordinal));

    /// <summary>The gems an object of another game is or holds (its value, a gem's own, a holder's <see cref="DefaultHolderGems"/>; 0 for
    /// anything else).</summary>
    public static int Gems(YotdForeignObject o)
    {
        var kind = Find(o.Kind);
        if (kind is null) return 0;
        return kind.Role switch
        {
            YotdForeignRole.Gem => o.GemValue ?? kind.GemValue ?? 1,
            YotdForeignRole.Holder => o.GemValue ?? DefaultHolderGems,
            _ => 0,
        };
    }

    /// <summary>Class numbers no level of Year of the Dragon (USA Rev 1) uses: no level places, draws or runs them, the
    /// executable and the levels' code never compare an object's class with them, and they are below 768 (the game draws
    /// objects of 768 and up without their model, 0x8002C370). Measured over the 37 levels' code tables, model
    /// registrations (main and sub-areas) and object lists; given out from the top.</summary>
    public static IReadOnlyList<int> FreeClasses { get; } =
    [
        0x2FE, 0x2E6, 0x2DB, 0x2D7, 0x2D3, 0x2C7, 0x2BE, 0x2B1, 0x2AA, 0x2A6, 0x292, 0x281, 0x275, 0x26A, 0x266, 0x265, 0x25F,
        0x223, 0x219, 0x201, 0x1FF, 0x1FE, 0x1E5, 0x1E0, 0x1C9, 0x1C8, 0x1C6, 0x1B5,
    ];

    /// <summary>The class of what is on the disc and not there yet: the fly-in's basket and gems, the people and animals of new objectives,
    /// an animal put away from its keeper. From 768 on the game gives an object no model and no place in its grid of solid objects
    /// (0x8002C370) as it sets a level up; whoever shows it gives it its real class then. With one of <see cref="FreeClasses"/> it had an
    /// entry of the model table instead (0x8006EF0C), and the game never clears that table, neither between levels nor between the areas
    /// of one: where another level had an object of the same free class the entry still named that one's model, in memory filled with
    /// something else since, and the game stopped as the level opened or as Spyro came near (2026-12-28; Spyro 2's the same, 2026-11-29:
    /// <see cref="Spyro2.Spyro2FlyIn.InertClass"/>). No level places, draws, runs or names 0x302, nor does the executable.</summary>
    public const int InertClass = 0x302;

    /// <summary>The ones of them for what no fire opens (<see cref="Spyro2.ChestGuard.Shut"/>, Spyro 2's striped vase and the like); any other kind gets one only when nothing else is left.</summary>
    internal static IReadOnlyList<int> ShutClasses { get; } = [0x1E0, 0x1C9, 0x1C8, 0x1C6];
    internal static bool Shut(YotdForeignKind kind) => kind.Game == YotdForeignGame.SpyroTheDragon ? Spyro2.ChestGuard.Shut(kind.SourceClass) : Spyro2.Spyro2Containers.Shut.Contains(kind.SourceClass);

    /// <summary>One more of them, kept for the arrow of Hunter's bow (<see cref="Hunter.HunterBow"/>).</summary>
    public const int ArrowClass = 0x25E;

    // Edits (kept beside YotdAreaEdits' own).

    /// <summary>Adds an object of another game to the area and returns it.</summary>
    public static YotdForeignObject AddForeign(this YotdAreaEdits edits, string kind, Vector3f position, int heading, int? gemValue = null)
    {
        if (Find(kind) is not { } k) throw new ArgumentException($"No kind {kind} of another game.", nameof(kind));
        if (gemValue is not null && k.Role is not (YotdForeignRole.Gem or YotdForeignRole.Holder)) throw new ArgumentException($"The {k.Name} holds no gems.", nameof(gemValue));
        var added = new YotdForeignObject
        {
            Random = false, Id = edits.Foreign.Count == 0 ? 1 : edits.Foreign.Max(o => o.Id) + 1, Kind = kind, Position = position,
            Heading = YotdEdits.CheckHeading(heading), GemValue = gemValue is { } v ? YotdEdits.CheckGemValue(v) : null,
        };
        edits.Foreign.Add(added);
        return added;
    }

    public static YotdForeignObject ForeignObject(this YotdAreaEdits edits, int id) =>
        edits.Foreign.FirstOrDefault(o => o.Id == id) ?? throw new ArgumentException($"No object {id} from another game.", nameof(id));
    public static void MoveForeign(this YotdAreaEdits edits, int id, Vector3f position) => edits.ForeignObject(id).Position = position;
    public static void TurnForeign(this YotdAreaEdits edits, int id, int heading) => edits.ForeignObject(id).Heading = YotdEdits.CheckHeading(heading);
    public static void SetForeignGemValue(this YotdAreaEdits edits, int id, int value) => edits.ForeignObject(id).GemValue = YotdEdits.CheckGemValue(value);
    public static bool RemoveForeign(this YotdAreaEdits edits, int id) => edits.Foreign.RemoveAll(o => o.Id == id) > 0;
}
