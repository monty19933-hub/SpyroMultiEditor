using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What an object of Spyro the Dragon does once it is in a Spyro 2 level: the job of the nearest Spyro 2 kind.</summary>
public enum Spyro2Spyro1Role
{
    /// <summary>A Spyro 2 gem (class 1) of the same value, with Spyro the Dragon's gem shape and colour.</summary>
    Gem,
    /// <summary>A Spyro 2 basket (class 200): flame or charge breaks it and its gems come out.</summary>
    Basket,
    /// <summary>A Spyro 2 vase (class 201): only a charge breaks it and its gems come out.</summary>
    Vase,
    /// <summary>Spyro the Dragon's metal and many-flame chests: a Spyro 2 vase (class 201), which only a charge opens.</summary>
    StrongChest,
    /// <summary>Spyro the Dragon's life chest: Spyro 2's life jar (class 563), whose blue butterfly gives a life.</summary>
    LifeChest,
    /// <summary>An animal that turns into a butterfly (the level's own fodder, or Summer Forest's sheep).</summary>
    Fodder,
    /// <summary>A creature that attacks Spyro and is defeated (the level's own enemy, or one from another level).</summary>
    Enemy,
    /// <summary>A figure (pedestals, the balloonist, the life statue): it stands where it is put.</summary>
    Statue,
    /// <summary>Spyro the Dragon's crystal dragon statue: Spyro 2 has no dragons to free, so it talks the way Spyro 2's
    /// characters do (Glimmer's Gemcutters' code: Spyro walks up and the words show), saying
    /// <see cref="Spyro2Spyro1Catalog.DragonWords"/>.</summary>
    Talker,
    /// <summary>Scenery (trees, lamps, flags, rocks): drawn where it is put, with its own animation.</summary>
    Prop,
    /// <summary>An objective of another game counted in Spyro 2 (Spyro the Dragon's dragon to free, Year of the Dragon's
    /// egg): the editor's own code collects and counts it (<see cref="Spyro2Objectives"/>).</summary>
    Objective,
}

/// <summary>One Spyro the Dragon class as the Spyro 2 tab can offer it: its name, what it becomes and the Spyro 2 kind
/// whose behaviour it takes (0 for props and statues, which need none).</summary>
public sealed record Spyro2Spyro1Kind(int Class, string Name, Spyro2Spyro1Role Role)
{
    public string ClassHex => $"0x{Class:X3}";
}

/// <summary>One Spyro the Dragon kind for one Spyro 2 level: where its model comes from (<see cref="SourceLevel"/>,
/// Spyro the Dragon's level key; empty: the game's shared models), the Spyro 2 kind whose code and settings it takes
/// (<see cref="HostClass"/>, from <see cref="HostLevel"/>), and why it can't come in (null: it can).</summary>
public sealed record Spyro2Spyro1Choice(Spyro2Spyro1Kind Kind, string SourceLevel, int HostClass, string HostName, string HostLevel, string? Refusal)
{
    public bool CanAdd => Refusal is null;
    /// <summary>It can take the place of one of the level's own gems or gem holders, number and all (a level whose numbers are used up
    /// takes nothing more, but this).</summary>
    public bool CanReplace { get => replaces || CanAdd; init => replaces = value; }
    private readonly bool replaces;
}

/// <summary>The kinds of Spyro the Dragon that the Spyro 2 tab's Add Object can offer, and what each becomes in Spyro 2
/// (<see cref="Spyro2Spyro1Role"/>). Behaviour comes from the Spyro 2 game (its own code does the work); look comes from
/// Spyro the Dragon (its model, colours and pictures are converted, <see cref="Spyro2Spyro1Import"/>).</summary>
public static class Spyro2Spyro1Catalog
{
    public const string LifeChestNote = "The life chest does the job of Spyro 2's life jar: broken, it lets out the blue butterfly that gives a life.";

    private const Spyro2Spyro1Role G = Spyro2Spyro1Role.Gem, B = Spyro2Spyro1Role.Basket, V = Spyro2Spyro1Role.Vase, M = Spyro2Spyro1Role.StrongChest,
        L = Spyro2Spyro1Role.LifeChest, F = Spyro2Spyro1Role.Fodder, E = Spyro2Spyro1Role.Enemy, S = Spyro2Spyro1Role.Statue, P = Spyro2Spyro1Role.Prop, T = Spyro2Spyro1Role.Talker;

    /// <summary>Haunted Towers' class 0x086, offered as a chest until 2026-12-22: its model is a creature. Projects that have one
    /// still open; it is not offered any more.</summary>
    public const int MistakenChest = 0x086;

    /// <summary>Spyro the Dragon (USA) classes by what they become; names as Spyro the Dragon's own tab calls them.</summary>
    public static IReadOnlyList<Spyro2Spyro1Kind> Kinds { get; } =
    [
        new(0x053, "Red gem (1)", G), new(0x054, "Green gem (2)", G), new(0x055, "Blue gem (5)", G), new(0x056, "Gold gem (10)", G), new(0x057, "Purple gem (25)", G),
        new(0x0C2, "Flame/charge chest", B), new(0x138, "Firework chest", B), new(0x149, "Spring chest", B),
        new(0x0C3, "Charge chest", V),
        new(0x191, "Metal chest (super flame)", M), new(0x186, "Strong chest (three flames)", M), new(MistakenChest, "Haunted Towers creature (stands still, breaks like a vase)", M),
        new(0x0AE, "Locked chest (needs the chest key)", M), new(0x0AD, "Chest key", P),
        new(0x1A5, "Life chest", L),
        new(0x00A, "Sheep", F), new(0x024, "Goat", F), new(0x0C1, "Rabbit", F), new(0x0D5, "Bat", F), new(0x0EE, "Frilled lizard", F),
        new(0x19D, "Chicken", F), new(0x1C5, "Spotted chicken", F), new(0x1D2, "Spotted chicken (Beast Makers)", F), new(0x0A0, "Mushroom", F), new(0x19C, "Fodder (Dark Hollow)", F),
        new(0x072, "Gnorc", E), new(0x0A5, "Small gnorc", E), new(0x073, "Large gnorc", E), new(0x079, "Ram", E), new(0x071, "Shepherd", E),
        new(0x0EC, "Rat", E), new(0x017, "Bull", E), new(0x14F, "Dog", E), new(0x0D8, "Spear gnorc", E), new(0x0C6, "Snow gnorc", E),
        new(0x0E7, "Armored gnorc", E), new(0x0E2, "Wavy-shield gnorc", E), new(0x0BA, "Gnorc with gun", E), new(0x064, "Banana boy", E), new(0x065, "Strongarm", E),
        new(0x1DB, "Crocodile", E), new(0x193, "Attack frog", E), new(0x10E, "Green druid", E), new(0x10F, "Armored druid", E), new(0x11B, "Green wizard", E),
        new(0x0D3, "Snowballer", E), new(0x0D6, "Cannon gnorc", E), new(0x0C8, "Dockworker", E), new(0x07A, "Lamp fool", E), new(0x03E, "Fat bat", E),
        new(0x0FA, "Dragon statue", T), new(0x14B, "Dragon pedestal", S), new(0x14C, "Dragon pedestal (Peace Keepers)", S), new(0x14D, "Dragon pedestal (Magic Crafters)", S),
        new(0x0BB, "Balloonist", S), new(0x00E, "Life statue", S),
        new(0x0DE, "Tree", P), new(0x0DF, "Tree (2)", P), new(0x0E0, "Tree (3)", P), new(0x162, "Skinny tree", P), new(0x163, "Tall 2-ball tree", P), new(0x164, "Wider tree", P),
        new(0x1F3, "Broad alpine tree", P), new(0x1F4, "Small swaying alpine tree", P), new(0x1F7, "Large alpine tree", P), new(0x1F8, "Slender alpine tree", P),
        new(0x080, "Wall lamp", P), new(0x081, "Lamp post", P), new(0x040, "Lamp post (Dream Weavers)", P), new(0x192, "Lantern post", P), new(0x04A, "Torch", P), new(0x1E6, "Torch (Beast Makers)", P),
        new(0x0AC, "Tower flag", P), new(0x0F3, "Red flag", P), new(0x006, "Beast Makers banner", P), new(0x0CE, "Short cactus", P), new(0x0EF, "Tall cactus", P), new(0x0F2, "Stubby cactus", P),
        new(0x0F0, "Ice stalactite", P), new(0x092, "Tent", P), new(0x050, "Tulip flower", P), new(0x156, "Tulip flowers", P), new(0x005, "Swamp grass clump", P), new(0x1F5, "Grass", P),
    ];

    /// <summary>What a talking dragon statue is called and says (Spyro 2's dialogue box: a name, then the words).</summary>
    public const string DragonName = "Crystal Dragon", DragonWords = "Thank you for stopping by, young Spyro! I came all the way from the Dragon Worlds to see you. Good luck!";

    /// <summary>The gem a spring chest springs up (<see cref="ChestGuard"/>): one more object for each such chest, made as the level is
    /// built and never offered. Its model holds the five gem colours.</summary>
    internal static readonly Spyro2Spyro1Kind SpringGem = new(0x1053, "Spring chest's gem", P);

    public static Spyro2Spyro1Kind? Find(int spyro1Class) => spyro1Class == SpringGem.Class ? SpringGem : Kinds.FirstOrDefault(k => k.Class == spyro1Class) ?? CrossoverBonus.Kinds.FirstOrDefault(k => k.Class == spyro1Class);

    /// <summary>The gem value of Spyro the Dragon's gem classes (0x53 red 1 … 0x57 purple 25), or null.</summary>
    public static int? GemValue(int spyro1Class) => spyro1Class switch { 0x53 => 1, 0x54 => 2, 0x55 => 5, 0x56 => 10, 0x57 => 25, _ => null };

    /// <summary>What a chest holds when no value is given (a blue gem, 5).</summary>
    public const int DefaultHolderGems = 5;

    /// <summary>The gems an object from Spyro the Dragon adds to its Spyro 2 level (for the level's gem line): a gem its
    /// value (its own colour's when none is given), a chest its value (<see cref="DefaultHolderGems"/> when none is
    /// given), anything else none.</summary>
    public static int Gems(Spyro2Spyro1Object o)
    {
        var kind = Find(o.Class);
        if (kind is null || !HoldsGems(kind.Role)) return 0;
        return o.GemValue ?? (kind.Role == Spyro2Spyro1Role.Gem ? GemValue(o.Class) ?? 1 : DefaultHolderGems);
    }

    public static bool HoldsGems(Spyro2Spyro1Role role) => role is Spyro2Spyro1Role.Gem or Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest;

    /// <summary>Every kind of <see cref="Kinds"/> for the Spyro 2 level <paramref name="level"/>: from which Spyro the
    /// Dragon level its model comes (the first that registers it, or the shared models), the Spyro 2 kind it takes the
    /// behaviour of, and the refusal in words when it can't come in on its own (memory, model slots, pictures, code).
    /// The level's other edits are not counted (see <see cref="Spyro2Spyro1Import.Refusal"/> for that).</summary>
    public static IReadOnlyList<Spyro2Spyro1Choice> ForLevel(Spyro2Disc disc, Spyro2Level level, UniversalSourceLibrary spyro1)
    {
        List<Spyro2Spyro1Choice> result = [];
        int? given = null;
        int Given() => given ??= Spyro2LevelData.Parse(level, Spyro2Levels.ReadEntry(disc, level)).Objects.FirstOrDefault(o => o.Class is 1 or 200 or 201 && o.Index <= Spyro2LevelWriter.MaxGemObjectIndex)?.Index ?? -1;
        foreach (var kind in Kinds.Where(k => k.Class != MistakenChest).Concat(CrossoverBonus.Kinds))
        {
            bool bonus = CrossoverBonus.IsBonus(kind.Class);
            string source = bonus ? CrossoverBonus.Key(kind.Class) : Spyro2Spyro1Import.ModelLevel(spyro1, kind.Class) ?? "";
            string? refusal = source.Length == 0 && !Spyro2Spyro1Import.IsShared(spyro1, kind.Class)
                ? $"No level of Spyro the Dragon on your disc has a model for the {kind.Name}." : null;
            if (bonus && !spyro1.BonusDiscs.HasFlag(CrossoverBonus.Flag(kind.Class))) continue;
            var host = refusal is null ? Spyro2Spyro1Import.HostFor(disc, level, kind) : null;
            if (refusal is null && host is null && kind.Role is not (Spyro2Spyro1Role.Prop or Spyro2Spyro1Role.Statue)) refusal = $"{level.Name} has nothing a {kind.Name} could do there: no Spyro 2 level's code fits it.";
            bool replaces = false;
            if (refusal is null)
            {
                var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, FromSpyro1 = new() };
                edits.FromSpyro1.Add(kind.Class, source, new(4096, 4096, 64), 0);
                refusal = Spyro2Spyro1Import.Refusal(disc, level, edits, spyro1);
                if (refusal != null && !bonus && (HoldsGems(kind.Role) || kind.Class == ChestGuard.ChestKey) && Given() is >= 0 and var own)
                {
                    edits.Change(own).Removed = true;
                    (edits.FromSpyro1.Objects[0].Replaces, edits.FromSpyro1.Objects[0].InPlace) = (own, true);
                    replaces = Spyro2Spyro1Import.Refusal(disc, level, edits, spyro1) is null;
                }
            }
            result.Add(new(kind, source, host?.Class ?? 0, host is { } h ? Spyro2Classes.Find(h.Class).Name : "", host?.Level.Name ?? "", refusal) { CanReplace = replaces });
        }
        return result;
    }
}
