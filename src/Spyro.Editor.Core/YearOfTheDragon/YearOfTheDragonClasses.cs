namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A Year of the Dragon object class as the editor names it: its number, a name, a kind (gem, egg, container,
/// fodder, enemy, character, portal, start, controller, other) and whether the name is known (false: only its number).</summary>
public sealed record YearOfTheDragonClass(int Class, string Name, string Kind, bool Known);

/// <summary>Names for Spyro: Year of the Dragon's object classes. The game stores no names: these come from the classes'
/// own models (drawn from the disc and looked at: a name says what the model shows), where they stand in the levels and
/// what their records hold (the gem values in +0x50, the start object). A class not listed shows as "Object 0x…" with its picture
/// from its model; classes 0x3E0 and up that no level gives a model are the levels' unseen helpers (controllers and
/// triggers).</summary>
public static class YearOfTheDragonClasses
{
    private static readonly Dictionary<int, (string Name, string Kind)> Named = new()
    {
        // Measured: gem values in +0x50 (1, 2, 5, 10, 25) on the gems and on the three gem holders.
        [0x001] = ("Gem", "gem"),
        [0x0C8] = ("Gem basket", "container"), [0x0C9] = ("Gem vase", "container"), [0x0D1] = ("Gem bottle", "container"),
        [0x084] = ("Dragon egg", "egg"),
        [YearOfTheDragonAreaData.StartClass] = ("Where Spyro begins", "start"),
        // By their models (the picture the editor draws from the disc) and where they stand.
        [0x110] = ("Zoe (fairy)", "character"), [0x121] = ("Zoe (fairy)", "character"), [0x0C6] = ("Moneybags", "character"),
        [0x00B] = ("Panda", "character"),
        // The friends who greet Spyro at their own level's start (each stands 104 units ahead of it; Sheila seen there in the game).
        [0x039] = ("Sheila", "character"), [0x059] = ("Sgt. Byrd", "character"), [0x00F] = ("Bentley", "character"), [0x063] = ("Agent 9", "character"),
        [0x0FD] = ("Rhynoc", "enemy"), [0x0EE] = ("Rhynoc", "enemy"), [0x12D] = ("Rhynoc", "enemy"), [0x1B6] = ("Rhynoc", "enemy"),
        [0x02B] = ("Big rhynoc", "enemy"), [0x08A] = ("Rhynoc miner", "enemy"), [0x0AF] = ("Rhynoc with a gun", "enemy"),
        [0x0A1] = ("Rhynoc with a gun", "enemy"), [0x19A] = ("Rhynoc with a spear", "enemy"), [0x26C] = ("Rhynoc with a crossbow", "enemy"),
        [0x233] = ("Ranged rhynoc", "enemy"),
        [0x25D] = ("Cowboy rhynoc", "enemy"), [0x240] = ("Cowboy dinosaur", "enemy"), [0x24D] = ("Dinosaur", "enemy"),
        [0x16E] = ("Cat witch", "enemy"), [0x1F0] = ("Scorpion", "enemy"), [0x09B] = ("Crab", "enemy"),
        [0x1A2] = ("Ninja", "enemy"), [0x1B1] = ("Ninja", "enemy"), [0x25A] = ("Spider", "enemy"), [0x258] = ("Spider", "enemy"),
        [0x176] = ("Crawdad", "enemy"), [0x2D0] = ("Ladybird", "enemy"),
        [0x108] = ("Lizard", "fodder"), [0x07A] = ("Bunny", "fodder"), [0x262] = ("Butterfly", "fodder"), [0x0E7] = ("Sheep", "fodder"),
        [0x0F1] = ("Frog", "fodder"), [0x2CF] = ("Frog", "fodder"),
        [0x226] = ("Starfish", "other"), [0x22D] = ("Starfish", "other"), [0x28F] = ("Starfish", "other"), [0x227] = ("Fish", "other"),
        [0x26E] = ("Manta ray", "other"), [0x153] = ("Key", "other"), [0x2CE] = ("Bee", "other"), [0x2A8] = ("Seagull", "other"),
        [0x15D] = ("Ring", "other"), [0x149] = ("Ring", "other"), [0x152] = ("Star", "other"), [0x16C] = ("Star", "other"),
        [0x0E0] = ("Flying saucer", "other"), [0x29B] = ("Flying saucer", "other"), [0x12F] = ("Biplane", "other"),
        [0x048] = ("Torch", "other"), [0x256] = ("TNT box", "other"), [0x14E] = ("TNT box", "other"), [0x13C] = ("TNT box", "other"),
        [0x2E3] = ("Cactus", "other"), [0x082] = ("Pine tree", "other"), [0x284] = ("Flower pot", "other"), [0x032] = ("Spider web", "other"),
        [0x20E] = ("Pillar", "other"), [0x0B6] = ("Stone arch", "other"), [0x210] = ("Rock", "other"), [0x285] = ("Rock", "other"),
        [0x06E] = ("Boulder", "other"), [0x080] = ("Log", "other"), [0x009] = ("Reeds", "other"),
    };

    /// <summary>Creatures named later (2026-12-23), so that new ground treats them as what they are: by their models, and only
    /// where their code agrees: it calls the engine routines that the enemies (or the animals) above call and people and
    /// things don't. A level that has an enemy or an animal from the list above keeps it as the one whose job another game's
    /// creature does (<see cref="NamedLater"/>), so games already made stay as they are.</summary>
    private static readonly Dictionary<int, (string Name, string Kind)> Later = new()
    {
        [0x004] = ("Rhynoc with a parasol", "enemy"), [0x011] = ("Rhynoc with a parasol", "enemy"), [0x040] = ("Rhynoc with a parasol", "enemy"),
        [0x005] = ("Rhynoc in a robe", "enemy"), [0x012] = ("Rhynoc with a lantern", "enemy"), [0x013] = ("Rhynoc with a straw hat", "enemy"),
        [0x015] = ("Mosquito", "enemy"), [0x01A] = ("Swamp hog", "enemy"), [0x03E] = ("Small mammoth", "enemy"), [0x043] = ("Snowman", "enemy"),
        [0x049] = ("Boxing rhynoc", "enemy"), [0x085] = ("Yak", "enemy"), [0x229] = ("Water buffalo", "enemy"), [0x088] = ("Rhynoc with a fire stick", "enemy"),
        [0x08B] = ("Rhynoc in overalls", "enemy"), [0x094] = ("Rhynoc in a helmet", "enemy"), [0x099] = ("Flying rhynoc", "enemy"),
        [0x0A8] = ("Ladybird", "enemy"), [0x0B7] = ("Rhynoc with a spear", "enemy"), [0x0BC] = ("Winged rhynoc", "enemy"), [0x0BD] = ("Armored imp", "enemy"),
        [0x0E1] = ("Boar", "enemy"), [0x101] = ("Rhynoc in an undershirt", "enemy"), [0x106] = ("Rhynoc with a hammer", "enemy"), [0x236] = ("Rhynoc with a hammer", "enemy"),
        [0x127] = ("Rhynoc with a shovel", "enemy"), [0x1AD] = ("Rhynoc with a shovel", "enemy"), [0x168] = ("Rhynoc in flippers", "enemy"), [0x2FA] = ("Rhynoc in flippers", "enemy"),
        [0x16D] = ("Rhynoc with a jackhammer", "enemy"), [0x1D2] = ("Scorpion", "enemy"), [0x20D] = ("Scorpion", "enemy"), [0x1EA] = ("Jackal", "enemy"),
        [0x1EC] = ("Stone tortoise", "enemy"), [0x1FB] = ("Mummy with a hook", "enemy"), [0x1DD] = ("Mummy with a hook", "enemy"), [0x222] = ("Crystal crab", "enemy"),
        [0x225] = ("Gargoyle", "enemy"), [0x22B] = ("Flower creature", "enemy"), [0x27A] = ("Rhynoc with a pickaxe", "enemy"), [0x28C] = ("Stone golem", "enemy"),
        [0x018] = ("Crayfish", "fodder"), [0x02E] = ("Hermit crab", "fodder"), [0x257] = ("Hermit crab", "fodder"), [0x03C] = ("Kiwi", "fodder"),
        [0x071] = ("Goose", "fodder"), [0x0C4] = ("Slug", "fodder"), [0x0E4] = ("Bird", "fodder"), [0x10D] = ("Sheep", "fodder"), [0x1AF] = ("Sheep", "fodder"),
        [0x12E] = ("Duck", "fodder"), [0x187] = ("Frog", "fodder"), [0x1EF] = ("Beetle", "fodder"), [0x232] = ("Turtle", "fodder"),
    };

    /// <summary>Whether the class got its name only later: where a level's own enemy or animal is chosen, one from the first
    /// list goes first.</summary>
    public static bool NamedLater(int cls) => Later.ContainsKey(cls);

    /// <summary>The class's entry (an unnamed class: "Object 0x…", kind "other", or "controller" for an unseen helper).</summary>
    public static YearOfTheDragonClass Find(int cls) => Named.TryGetValue(cls, out var n) || Later.TryGetValue(cls, out n) ? new(cls, n.Name, n.Kind, true)
        : new(cls, $"Object 0x{cls:X3}", cls >= 0x3E0 ? "controller" : "other", false);

    /// <summary>An object's label: its class's name, with a gem's or gem holder's value ("Gem (5)", "Gem vase (10)").</summary>
    public static string Label(YotdAreaObject o)
    {
        var c = Find(o.Class);
        return c.Kind is "gem" or "container" && o.Byte50 is 1 or 2 or 5 or 10 or 25 ? $"{c.Name} ({o.Byte50})" : c.Name;
    }

    /// <summary>The gems an object is or holds (0: none).</summary>
    public static int Gems(YotdAreaObject o) => Find(o.Class).Kind is "gem" or "container" && o.Byte50 is 1 or 2 or 5 or 10 or 25 ? o.Byte50 : 0;

    /// <summary>How many classes have a name.</summary>
    public static int NamedCount => Named.Count + Later.Count;
}
