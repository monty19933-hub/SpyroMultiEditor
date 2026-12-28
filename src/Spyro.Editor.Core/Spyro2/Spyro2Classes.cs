using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a Spyro 2 object class is, for colouring and labelling its marker.</summary>
public enum Spyro2ClassCategory { Gem, Orb, Talisman, Container, Fodder, Enemy, Npc, Portal, Other }

/// <summary>A named Spyro 2 object class: its id (the object record's +0x36), name, category and the evidence for the
/// name. Evidence words: "model" = the class's own model as the level registers it, drawn from the disc (first frame of
/// its first animation; the sheets are in the reader's evidence folder); "placed" = where and how often the levels place
/// it; "gem values" = its +0x50 byte adds up to the game's gem totals; "RAM" = seen in the running game. A name marked
/// "(likely)" is the best reading of that evidence, not confirmed in play.</summary>
public sealed record Spyro2Class(int Id, string Name, Spyro2ClassCategory Category, string Evidence)
{
    /// <summary>False for a class the catalog does not name ("Object 0xNNN").</summary>
    public bool Known => Evidence.Length > 0;
}

/// <summary>Names for Spyro 2: Ripto's Rage! (USA) object classes, by evidence. Class numbers are the same in every
/// level (the gem is 1, Zoe 272 everywhere); some characters have a class per level (Moneybags, Hunter). Classes the
/// catalog does not name are "Object 0xNNN" in <see cref="Spyro2ClassCategory.Other"/>.</summary>
public static class Spyro2Classes
{
    private const Spyro2ClassCategory G = Spyro2ClassCategory.Gem, O = Spyro2ClassCategory.Orb, C = Spyro2ClassCategory.Container,
        F = Spyro2ClassCategory.Fodder, E = Spyro2ClassCategory.Enemy, N = Spyro2ClassCategory.Npc, P = Spyro2ClassCategory.Portal, X = Spyro2ClassCategory.Other;

    /// <summary>Evidence for the gem classes: every level with gems holds 400 in the game (10,000 in the 25 levels that have
    /// gems); in all 21 ground levels the gem values (+0x50; 255 = none) of these classes' placed objects add up to exactly
    /// 400. The four speedways' 400 gems come from their targets, not from placed gems.</summary>
    public const string GemTotalsEvidence = "gem values (+0x50) of the gem classes add up to the game's 400 in all 21 ground levels";

    private const string M = "model";

    private static readonly Spyro2Class[] Catalog =
    [
        // Gems and what holds them.
        new(1, "Gem", G, "loose gem: +0x50 is its value (1 red, 2 green, 5 blue, 10 gold, 25 pink); placed in all 21 ground levels; " + GemTotalsEvidence),
        new(128, "Gem holder (shared model)", C, "+0x50 holds a gem value; " + GemTotalsEvidence + "; the levels register no model of their own for it"),
        new(200, "Basket (likely)", C, "+0x50 holds a gem value; " + GemTotalsEvidence + "; static model (not decoded); with the vase the commonest gem holder, placed in 19 levels"),
        new(201, "Vase", C, M + ": a striped vase; +0x50 holds a gem value; " + GemTotalsEvidence),
        new(207, "Chest (likely)", C, "+0x50 holds a gem value (255: none); " + GemTotalsEvidence + "; static model registered only with parts 210 and 309, in Autumn Plains and Winter Tundra levels"),
        new(208, "Gem balloon", C, M + ": a red balloon on a string with a weight; +0x50 holds a gem value; " + GemTotalsEvidence),
        new(209, "Gem holder (water levels)", C, "+0x50 holds a gem value; " + GemTotalsEvidence + "; static model registered with part 310 in levels with swimming water"),
        new(680, "Boulder with gems", C, M + ": a blue boulder (pieces 681, 682); +0x50 holds a gem value; " + GemTotalsEvidence + "; Winter Tundra"),
        new(129, "Orb (likely)", O, M + ": a white-blue glow; registered in all 26 levels that have orbs and in none of the three boss arenas, which have none; never placed (the game makes orbs when they are won)"),

        // Spyro's companions and the helpers every level has.
        new(3, "Spyro's marker (likely)", X, "RAM: in Glimmer's running game it sits exactly at Spyro's position; placed once near the start of every ground level; no model"),
        new(120, "Sparx (likely)", X, M + ": a dragonfly; registered in all 29 levels; RAM: the game adds one after the placed objects"),
        new(16, "Butterfly", F, M + ": a yellow-pink butterfly; registered in every level with fodder; never placed (fodder turns into it)"),
        new(272, "Zoe (checkpoint fairy)", N, M + ": the fairy; placed 1-3 per level in 20 levels (checkpoints)"),
        new(648, "Zoe (boss arenas)", N, M + ": the fairy; placed once in each boss arena"),
        new(426, "Exit vortex", P, M + ": the arch Spyro enters to return to the homeworld"),
        new(1031, "Level controller (likely)", X, "placed once in every level (twice in Metropolis); no model"),
        new(1026, "Speedway controller (likely)", X, "placed once in each of the four speedways and nowhere else; no model"),

        // Avalar's people.
        new(365, "Elora", N, M + ": the faun; homeworlds"),
        new(444, "Hunter", N, M + ": the cheetah; Summer Forest"),
        new(334, "Hunter (diving)", N, M + ": the cheetah in a diving helmet; Aquaria Towers"),
        new(441, "Hunter (Scorch)", N, M + ": the cheetah with a barrel; Scorch"),
        new(330, "Hunter (Magma Cone)", N, M + ": the cheetah; Magma Cone"),
        new(81, "Hunter (Metro Speedway)", N, M + ": the cheetah; Metro Speedway"),
        new(651, "Hunter (Icy Speedway)", N, M + ": the cheetah; Icy Speedway"),
        new(709, "Hunter (Canyon Speedway)", N, M + ": the cheetah; Canyon Speedway"),
        new(119, "Moneybags", N, M + ": the bear in a dinner jacket with a money bag; homeworlds"),
        new(544, "Moneybags (Glimmer)", N, M + ": the bear with the money bag; Glimmer"),
        new(329, "Moneybags (Aquaria Towers)", N, M + ": the bear with the money bag; Aquaria Towers"),
        new(174, "Moneybags (Crystal Glacier)", N, M + ": the bear in a winter coat; Crystal Glacier"),
        new(254, "Moneybags (Magma Cone)", N, M + ": the bear with the money bag; Magma Cone"),
        new(438, "The Professor", N, M + ": the mole in a lab coat; Autumn Plains and Winter Tundra"),
        new(197, "Mole in a lab coat (Zephyr)", N, M + ": a mole like the Professor; Zephyr"),
        new(403, "Old mole (Colossus)", N, M + ": an old mole in a lab coat with a cane; Colossus"),
        new(604, "Mole in a lab coat (Mystic Marsh)", N, M + ": a mole like the Professor; Mystic Marsh"),
        new(420, "Ripto", N, M + ": the little sorcerer with the sceptre; Crush's Dungeon and Gulp's Overlook (the boss introductions)"),
        new(687, "Ripto (final battle)", E, M + ": Ripto; Ripto's Arena"),

        // Bosses.
        new(143, "Crush", E, M + ": the blue ogre with a club; Crush's Dungeon"),
        new(401, "Gulp", E, M + ": the green dinosaur; Gulp's Overlook"),
        new(688, "Horned beast (Ripto's Arena)", E, M + ": a grey horned beast; Ripto's Arena"),

        // Glimmer.
        new(554, "Gemcutter (likely)", N, M + ": a miner mouse with a lamp helmet; Glimmer"),
        new(578, "Gemcutter foreman (likely)", N, M + ": a miner mouse with a red helmet; Glimmer"),
        new(555, "Club-wielding brute", E, M + ": a furry brute with a club; Glimmer"),
        new(496, "Blue lizard", X, M + ": a blue lizard standing upright; Glimmer (9)"),
        new(559, "Little red dragon creature", X, M + ": a small red horned creature; Glimmer (6)"),
        new(540, "Lamp", X, M + ": a lamp post; Glimmer (12)"),
        new(189, "Ladybird", F, M + ": a ladybird; Glimmer (4) (fodder, likely)"),
        new(574, "Hole", X, M + ": a hole in the ground; Glimmer (6)"),
        new(580, "Banner", X, M + ": a banner on a pole; Glimmer"),
        // Idol Springs.
        new(278, "Masked native with a torch", E, M + ": Idol Springs"),
        new(285, "Tiki mask creature", E, M + ": Idol Springs"),
        new(286, "Spotted ray", E, M + ": a blue spotted ray; Idol Springs"),
        new(289, "Idol Springs native in a barrel", N, M + ": Idol Springs"),
        new(292, "Idol Springs native with a hard hat", N, M + ": Idol Springs"),
        new(562, "Idol Springs native in a barrel (2)", N, M + ": Idol Springs"),
        new(294, "Tiki totem", X, M + ": Idol Springs"),
        new(415, "Fish (Idol Springs)", F, M + ": an orange fish; Idol Springs (17) (fodder, likely)"),
        new(485, "Stone block", X, M + ": Idol Springs"),
        new(547, "Idol puzzle piece (blue star)", X, M + ": Idol Springs"),
        new(548, "Idol puzzle piece (green star)", X, M + ": Idol Springs"),
        new(549, "Idol puzzle piece (orange square)", X, M + ": Idol Springs"),
        new(550, "Idol puzzle piece (moon)", X, M + ": Idol Springs"),
        new(551, "Idol puzzle piece (crescent)", X, M + ": Idol Springs"),
        new(552, "Idol puzzle piece (blue circle)", X, M + ": Idol Springs"),
        // Colossus.
        new(271, "Colossus monk (likely)", N, M + ": a yellow figure in a white robe; Colossus"),
        new(273, "Goat", F, M + ": a goat; Colossus (fodder, likely)"),
        new(275, "Hockey player", N, M + ": a red creature with a hockey stick; Colossus"),
        new(279, "Hooded swordsman", E, M + ": Colossus"),
        new(280, "Yak", E, M + ": Colossus"),
        new(281, "Penguin (Colossus)", F, M + ": a penguin; Colossus (fodder, likely)"),
        new(282, "Yeti", E, M + ": Colossus"),
        new(484, "Golden statue", X, M + ": Colossus (10)"),
        // Hurricos.
        new(44, "Knife-wielding thief", E, M + ": Hurricos"),
        new(47, "Purple bird", E, M + ": Hurricos"),
        new(48, "Robot", E, M + ": Hurricos"),
        new(49, "Robot penguin", E, M + ": Hurricos"),
        new(52, "Lightning orb", X, M + ": a crystal ball; Hurricos (8)"),
        new(60, "Windmill", X, M + ": Hurricos"),
        new(65, "Windmill (small)", X, M + ": Hurricos"),
        new(166, "Rat", F, M + ": a grey rat; Hurricos (fodder, likely)"),
        // Aquaria Towers.
        new(155, "Crab", F, M + ": a red crab; Aquaria Towers (fodder, likely)"),
        new(156, "Shark", E, M + ": Aquaria Towers"),
        new(160, "Shark submarine", E, M + ": Aquaria Towers"),
        new(161, "Seahorse", N, M + ": Aquaria Towers"),
        new(163, "Diver", E, M + ": a creature in a diving suit; Aquaria Towers"),
        new(164, "Seahorse with a crown", N, M + ": Aquaria Towers"),
        new(168, "Sheep (Aquaria Towers)", F, M + ": a sheep; Aquaria Towers"),
        new(172, "Submarine", X, M + ": Aquaria Towers"),
        // Sunny Beach.
        new(176, "Pink bird with a spear", E, M + ": Sunny Beach"),
        new(177, "Trumpet bird", E, M + ": Sunny Beach"),
        new(178, "Grey hippo", E, M + ": Sunny Beach"),
        new(179, "Turtle shell", X, M + ": Sunny Beach (21)"),
        new(181, "Turtle", N, M + ": Sunny Beach"),
        new(182, "Turtle in a basin", N, M + ": Sunny Beach"),
        new(183, "Starfish", F, M + ": a pink starfish; Sunny Beach (fodder, likely)"),
        new(186, "Metal box", X, M + ": Sunny Beach (7)"),
        new(187, "Chef", N, M + ": a bird in a chef's hat; Sunny Beach"),
        new(293, "Cauldron", X, M + ": Sunny Beach"),
        // Skelos Badlands.
        new(38, "Cat-headed lizard", E, M + ": Skelos Badlands"),
        new(40, "Flame-headed creature", E, M + ": Skelos Badlands"),
        new(57, "Caveman", E, M + ": Skelos Badlands"),
        new(73, "Red raptor", E, M + ": Skelos Badlands"),
        new(89, "Dark creature with a bone", E, M + ": Skelos Badlands"),
        new(98, "Skull-masked warrior", E, M + ": Skelos Badlands"),
        new(122, "Lizard (Skelos Badlands)", F, M + ": an orange lizard; Skelos Badlands (fodder, likely)"),
        new(506, "Cactus", X, M + ": Skelos Badlands"),
        // Crystal Glacier.
        new(79, "Ice creature", E, M + ": Crystal Glacier"),
        new(80, "Green bug", E, M + ": Crystal Glacier"),
        new(94, "Snow leopard", N, M + ": Crystal Glacier"),
        new(97, "Hooded guard", E, M + ": Crystal Glacier"),
        new(127, "Snow creature", X, M + ": a white round creature; Crystal Glacier (12)"),
        new(140, "Torch", X, M + ": Glimmer and Crystal Glacier"),
        new(198, "Skull-masked warrior (Crystal Glacier)", E, M + ": Crystal Glacier"),
        // Breeze Harbor.
        new(32, "Gear", X, "Breeze Harbor (50 placed); static model"),
        new(361, "Bird in a bucket", E, M + ": Breeze Harbor"),
        new(362, "Fireman bird", E, M + ": Breeze Harbor"),
        new(367, "Round-faced creature", E, M + ": Breeze Harbor"),
        new(368, "Fish (Breeze Harbor)", F, M + ": Breeze Harbor (fodder, likely)"),
        new(384, "Pelican", N, M + ": Breeze Harbor"),
        new(370, "Crane", X, M + ": Breeze Harbor"),
        new(374, "Boat", X, M + ": Breeze Harbor"),
        // Zephyr.
        new(190, "Purple miner", E, M + ": Zephyr"),
        new(191, "Round bird", F, M + ": Zephyr (fodder, likely)"),
        new(192, "Bird (Zephyr)", E, M + ": Zephyr"),
        new(195, "Worm with a staff", N, M + ": Zephyr"),
        new(196, "Armadillo", E, M + ": Zephyr"),
        new(199, "Blue bird", E, M + ": Zephyr"),
        new(259, "Caterpillar", F, M + ": Zephyr (fodder, likely)"),
        // Scorch.
        new(419, "Swordsman", E, M + ": a purple swordsman in a turban; Scorch"),
        new(422, "Turbaned boy", N, M + ": Scorch"),
        new(423, "Camel", X, M + ": Scorch"),
        new(424, "Boar", E, M + ": Scorch"),
        new(431, "Boy (Scorch)", N, M + ": Scorch"),
        new(432, "Girl (Scorch)", N, M + ": Scorch"),
        new(436, "Snake in a basket", E, M + ": Scorch"),
        new(476, "Brute with a club (Scorch)", E, M + ": Scorch"),
        // Shady Oasis.
        new(263, "Masked hammer guard", E, M + ": Shady Oasis"),
        new(264, "Lamp creature", E, M + ": Shady Oasis"),
        new(265, "Wizard", E, M + ": Shady Oasis"),
        new(332, "Genie", N, M + ": Shady Oasis"),
        new(392, "Hippo with a fez", N, M + ": Shady Oasis"),
        new(393, "Hippo", N, M + ": Shady Oasis"),
        new(404, "Peacock", F, M + ": Shady Oasis (fodder, likely)"),
        // Magma Cone.
        new(296, "Lava creature", E, M + ": Magma Cone"),
        new(315, "Little eared creature", F, M + ": Magma Cone (fodder, likely)"),
        new(317, "Snail", E, M + ": Magma Cone"),
        new(318, "Grey troll", E, M + ": Magma Cone"),
        new(328, "Rock monster", E, M + ": Magma Cone"),
        // Fracture Hills.
        new(96, "Green blob", E, M + ": Fracture Hills"),
        new(133, "Faun", N, M + ": Fracture Hills"),
        new(134, "Ogre with a club", E, M + ": Fracture Hills"),
        new(138, "Statue", X, M + ": Fracture Hills"),
        // Winter Tundra.
        new(748, "Penguin", F, M + ": a penguin; Winter Tundra (fodder, likely)"),
        // Mystic Marsh.
        new(26, "Fox", N, M + ": Mystic Marsh"),
        new(454, "Frog", F, M + ": a green frog; Summer Forest, Autumn Plains, Mystic Marsh (fodder, likely)"),
        new(499, "Purple shell creature", E, M + ": Mystic Marsh"),
        new(507, "Old woman", N, M + ": Mystic Marsh"),
        new(508, "Crystal monster", E, M + ": Mystic Marsh"),
        new(509, "Duck-fish", F, M + ": Mystic Marsh (fodder, likely)"),
        new(510, "Explorer", N, M + ": a man in a pith helmet; Mystic Marsh"),
        // Cloud Temples.
        new(455, "Hatted creature", E, M + ": Cloud Temples"),
        new(457, "Red monster", E, M + ": Cloud Temples"),
        new(487, "Strongman", N, M + ": Cloud Temples"),
        new(494, "Tongue creature", E, M + ": Cloud Temples"),
        // Robotica Farms.
        new(86, "Scarecrow robot", E, M + ": Robotica Farms"),
        new(125, "Beetle", E, M + ": Robotica Farms"),
        new(269, "Farmer", N, M + ": Robotica Farms"),
        new(372, "Green bug (Robotica Farms)", E, M + ": Robotica Farms"),
        new(373, "Leafy bug", E, M + ": Robotica Farms"),
        new(545, "Sheep (Autumn Plains, Robotica Farms)", F, M + ": a sheep"),
        // Metropolis.
        new(591, "Invading cow", E, M + ": a cow with a ray gun; Metropolis"),
        new(592, "Metropolis citizen", N, M + ": Metropolis"),
        new(593, "Metropolis citizen (2)", N, M + ": Metropolis"),
        new(594, "Flying saucer", E, M + ": Metropolis"),
        new(595, "Ox", E, M + ": Metropolis"),
        new(596, "Rocket pig", E, M + ": Metropolis"),
        // Summer Forest and the homeworlds.
        new(300, "Sheep", F, M + ": a sheep; Summer Forest (fodder, likely)"),
        new(95, "Fish", F, M + ": an orange fish; Summer Forest, Aquaria Towers, Sunny Beach (fodder, likely)"),
        new(205, "Ripto banner", X, M + ": a banner with Ripto's face; homeworlds"),
        new(571, "Star pad", X, M + ": a round pad with a star; four in each homeworld"),
        new(543, "Sheep (boss arenas)", F, M + ": a sheep; Crush's Dungeon and Ripto's Arena"),
        // Speedways.
        new(322, "Speedway ring", X, M + ": a red ring; Ocean Speedway"),
        new(656, "Speedway ring (Icy Speedway)", X, M + ": a red ring; Icy Speedway (50)"),
        new(712, "Speedway ring (Canyon Speedway)", X, M + ": a blue ring; Canyon Speedway"),
        new(711, "Speedway balloon", X, M + ": a green balloon; Canyon Speedway"),
        // Dragon Shores.
        new(660, "Balloon (Dragon Shores)", X, M + ": a green balloon; Dragon Shores (72)"),
        new(658, "Bumper car", X, M + ": Dragon Shores"),
    ];

    private static readonly Dictionary<int, Spyro2Class> ById = Catalog.ToDictionary(c => c.Id);
    private static readonly HashSet<int> GemHolders = [1, 128, 200, 201, 207, 208, 209, 680];

    /// <summary>The named classes.</summary>
    public static IReadOnlyList<Spyro2Class> All => Catalog;

    /// <summary>The class's entry ("Object 0xNNN", <see cref="Spyro2ClassCategory.Other"/>, no evidence, when unnamed).</summary>
    public static Spyro2Class Find(int id) => ById.TryGetValue(id, out var c) ? c : new(id, $"Object 0x{id:X3}", Spyro2ClassCategory.Other, "");

    /// <summary>The enemies Spyro's flame or charge defeats, each tried in the game itself (2026-12-27: walked up to on all sides, in
    /// its own level). The others need something more than Spyro has everywhere: a power-up, a friend, the headbash, a machine of the
    /// level, or they only act with each other or stay under the ground. What asks for enemies to be defeated counts only these.</summary>
    public static readonly IReadOnlySet<int> Beatable = new HashSet<int>
    {
        496, 555,       // Glimmer
        278, 285,       // Idol Springs
        280,            // Colossus
        44, 48,         // Hurricos
        176, 177,       // Sunny Beach
        38, 40, 89,     // Skelos Badlands
        79,             // Crystal Glacier
        361, 362,       // Breeze Harbor
        192, 199,       // Zephyr
        419, 436, 476,  // Scorch
        263, 265,       // Shady Oasis
        317, 318, 328,  // Magma Cone
        96, 134,        // Fracture Hills (the ogres only by a charge from behind)
        499, 508,       // Mystic Marsh
        457,            // Cloud Temples
        372, 373,       // Robotica Farms
        591, 596,       // Metropolis
    };

    /// <summary>True for a class whose +0x50 byte is a gem value (a loose gem or a gem holder).</summary>
    public static bool IsGemHolder(int id) => GemHolders.Contains(id);

    /// <summary>A gem value's colour name (1 red, 2 green, 5 blue, 10 gold, 25 pink), null for other values.</summary>
    public static string? GemColour(int value) => value switch { 1 => "red", 2 => "green", 5 => "blue", 10 => "gold", 25 => "pink", _ => null };

    /// <summary>An object's marker label: its class name, a gem's colour and value, a holder's gems.</summary>
    public static string Label(Spyro2Object o)
    {
        var c = Find(o.Class);
        if (o.Class == 1 && GemColour(o.Byte50) is { } colour) return $"{char.ToUpperInvariant(colour[0])}{colour[1..]} gem ({o.Byte50})";
        return o.Gems > 0 ? $"{c.Name} ({o.Gems} gems)" : c.Name;
    }

    /// <summary>A marker colour per category (a gem in its own colour).</summary>
    public static ColorRgba Colour(Spyro2Object o)
    {
        if (o.Class == 1)
            return o.Byte50 switch
            {
                1 => new(220, 40, 40), 2 => new(40, 200, 60), 5 => new(60, 110, 240), 10 => new(240, 200, 40), 25 => new(230, 90, 220), _ => new(200, 200, 200),
            };
        return Colour(Find(o.Class).Category);
    }

    /// <summary>The marker colour of a category.</summary>
    public static ColorRgba Colour(Spyro2ClassCategory category) => category switch
    {
        Spyro2ClassCategory.Gem => new(240, 200, 40),
        Spyro2ClassCategory.Orb => new(250, 140, 30),
        Spyro2ClassCategory.Talisman => new(250, 230, 120),
        Spyro2ClassCategory.Container => new(170, 120, 70),
        Spyro2ClassCategory.Fodder => new(130, 220, 230),
        Spyro2ClassCategory.Enemy => new(230, 60, 60),
        Spyro2ClassCategory.Npc => new(90, 160, 250),
        Spyro2ClassCategory.Portal => new(180, 110, 250),
        _ => new(160, 160, 160),
    };
}
