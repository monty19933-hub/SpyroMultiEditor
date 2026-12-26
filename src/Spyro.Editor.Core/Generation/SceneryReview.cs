namespace Spyro.Editor.Core.Generation;

/// <summary>The pieces of the games' levels that were looked at one by one (drawn from the user's own discs, 2026-11-15)
/// and found to be what the random level generator stands in its levels: trees, palms, stumps, rocks, crystals. A piece is
/// named by its game, its level and where its foot stands there (editor units, within two), never by anything of the
/// games' own: the library is made from the user's discs and this only says which of its pieces are which. Pieces not
/// listed keep the kind their shape and pictures give them (<see cref="SceneryClassifier"/>), and the generator leaves
/// them out: most of the levels' free-standing things are parts of buildings, walls and machines.</summary>
internal static partial class SceneryReview
{
    private const SceneryGame S1 = SceneryGame.SpyroTheDragon, S2 = SceneryGame.Spyro2;
    private const SceneryKind Tree = SceneryKind.Tree, Palm = SceneryKind.Palm, Dead = SceneryKind.DeadTree, Rock = SceneryKind.Rock, Crystal = SceneryKind.Crystal;

    internal static readonly (SceneryGame Game, string Level, int X, int Y, SceneryKind Kind, SceneryLook Look)[] Pieces =
    [
        // Spyro 2. Summer Forest's broad trees (bark and leaves, a flat leafy top) and its big round tree.
        (S2, "Summer Forest", 8992, 1736, Tree, SceneryLook.None), (S2, "Summer Forest", 1861, 4036, Tree, SceneryLook.None),
        (S2, "Summer Forest", 7700, 1923, Tree, SceneryLook.None), (S2, "Summer Forest", 7812, 1350, Tree, SceneryLook.None),
        (S2, "Summer Forest", 7082, 1050, Tree, SceneryLook.None), (S2, "Summer Forest", 8337, 1810, Tree, SceneryLook.None),
        (S2, "Summer Forest", 7231, 1709, Tree, SceneryLook.None), (S2, "Summer Forest", 6625, 1259, Tree, SceneryLook.None),
        (S2, "Summer Forest", 6822, 2040, Tree, SceneryLook.None),
        // Autumn Plains' autumn trees (gold leaves) and broad trees.
        (S2, "Autumn Plains", 5099, 4261, Tree, SceneryLook.None), (S2, "Autumn Plains", 6205, 5089, Tree, SceneryLook.None),
        (S2, "Autumn Plains", 4865, 5016, Tree, SceneryLook.None), (S2, "Autumn Plains", 6264, 4638, Tree, SceneryLook.None),
        // Mystic Marsh's mushroom trees.
        (S2, "Mystic Marsh", 4987, 2210, Tree, SceneryLook.None), (S2, "Mystic Marsh", 4831, 4029, Tree, SceneryLook.None),
        (S2, "Mystic Marsh", 3576, 3897, Tree, SceneryLook.None), (S2, "Mystic Marsh", 6658, 1152, Tree, SceneryLook.None),
        (S2, "Mystic Marsh", 6532, 2103, Tree, SceneryLook.None), (S2, "Mystic Marsh", 6884, 4094, Tree, SceneryLook.None),
        // Idol Springs' tall tropical tree.
        (S2, "Idol Springs", 4506, 3757, Palm, SceneryLook.None),
        // Rocks: Skelos Badlands' stacks and its glowing lava rock.
        (S2, "Skelos Badlands", 6842, 4223, Rock, SceneryLook.None), (S2, "Skelos Badlands", 7202, 4530, Rock, SceneryLook.None),
        (S2, "Skelos Badlands", 11129, 3701, Rock, SceneryLook.Dark),
        // Crystals: Colossus' ice spikes, Aquaria Towers' crystal, Glimmer's gems.
        (S2, "Colossus", 8290, 5594, Crystal, SceneryLook.Snowy), (S2, "Colossus", 8503, 5961, Crystal, SceneryLook.Snowy),
        (S2, "Aquaria Towers", 3858, 4162, Crystal, SceneryLook.Magical), (S2, "Glimmer", 1770, 6595, Crystal, SceneryLook.Magical),
        (S2, "Glimmer", 2302, 5318, Crystal, SceneryLook.Magical), (S2, "Glimmer", 1658, 5215, Crystal, SceneryLook.Magical),

        // Spyro the Dragon. Rock spires: Artisans' and Peace Keepers'.
        (S1, "artisans", 4927, 7112, Rock, SceneryLook.None), (S1, "artisans", 5249, 6549, Rock, SceneryLook.None),
        (S1, "artisans", 5320, 6978, Rock, SceneryLook.None), (S1, "peacekeepers", 2018, 6428, Rock, SceneryLook.None),
        (S1, "peacekeepers", 3794, 5420, Rock, SceneryLook.None), (S1, "peacekeepers", 1622, 7820, Rock, SceneryLook.None),
        (S1, "peacekeepers", 4869, 6054, Rock, SceneryLook.None),
        // Stone Hill's mossy stones (grey stone painted green).
        (S1, "stonehill", 5428, 8838, Rock, SceneryLook.None), (S1, "stonehill", 5443, 7936, Rock, SceneryLook.None),
        (S1, "stonehill", 5769, 9715, Rock, SceneryLook.None), (S1, "stonehill", 7456, 6159, Rock, SceneryLook.None),
        // Misty Bog's painted posts (they stand in its look only: SceneryPalette.HomeTrees).
        (S1, "mistybog", 5839, 7498, Dead, SceneryLook.None), (S1, "mistybog", 6270, 6913, Dead, SceneryLook.None),
        (S1, "mistybog", 6161, 6429, Dead, SceneryLook.None), (S1, "mistybog", 8898, 5847, Dead, SceneryLook.None),
        // Misty Bog's tree stumps.
        (S1, "mistybog", 5898, 5712, Dead, SceneryLook.None), (S1, "mistybog", 10354, 5323, Dead, SceneryLook.None),
        (S1, "mistybog", 10445, 5653, Dead, SceneryLook.None), (S1, "mistybog", 6030, 5986, Dead, SceneryLook.None),
        // Crystals: ice (Sunny Flight, Ice Cavern), blue (Night Flight), purple and green (Wild Flight, Night Flight).
        (S1, "sunnyflight", 11199, 9019, Crystal, SceneryLook.Snowy | SceneryLook.Magical), (S1, "sunnyflight", 11137, 9078, Crystal, SceneryLook.Snowy | SceneryLook.Magical),
        (S1, "sunnyflight", 6710, 6376, Crystal, SceneryLook.Snowy | SceneryLook.Magical), (S1, "sunnyflight", 11092, 6413, Crystal, SceneryLook.Snowy | SceneryLook.Magical),
        (S1, "sunnyflight", 8809, 7439, Crystal, SceneryLook.Snowy | SceneryLook.Magical), (S1, "icecavern", 3231, 6483, Crystal, SceneryLook.Snowy),
        (S1, "nightflight", 9884, 6962, Crystal, SceneryLook.Magical),
        (S1, "nightflight", 11170, 8349, Crystal, SceneryLook.Magical), (S1, "nightflight", 10088, 8442, Crystal, SceneryLook.Magical),
        (S1, "nightflight", 12070, 5346, Crystal, SceneryLook.Magical | SceneryLook.Grassy), (S1, "nightflight", 5117, 5184, Crystal, SceneryLook.Magical | SceneryLook.Grassy),
        (S1, "wildflight", 605, 3024, Crystal, SceneryLook.Magical), (S1, "wildflight", 1601, 5000, Crystal, SceneryLook.Magical),
        (S1, "wildflight", 4211, 684, Crystal, SceneryLook.Magical | SceneryLook.Grassy), (S1, "wildflight", 1054, 2868, Crystal, SceneryLook.Magical | SceneryLook.Grassy),
    ];

    /// <summary>The listed kind of a piece and the looks it adds (null: not listed). <paramref name="big"/>: the piece was
    /// cut as a building (<see cref="CutRules.Structures"/>); <paramref name="faces"/>: its face count (for the few pieces
    /// that share their foot with another).</summary>
    public static (SceneryKind Kind, SceneryLook Look)? Find(SceneryGame game, string level, Primitives.Vector3f at, bool big = false, int faces = 0)
    {
        foreach (var p in Buildings)
            if (p.Big == big && p.Game == game && string.Equals(p.Level, level, StringComparison.OrdinalIgnoreCase) && Math.Abs(p.X - at.X) <= 2 && Math.Abs(p.Y - at.Y) <= 2
                && (p.Faces == 0 || p.Faces == faces))
                return (p.Kind, p.Look);
        if (big)
        {
            foreach (var p in Bridges)
                if (p.Game == game && string.Equals(p.Level, level, StringComparison.OrdinalIgnoreCase) && Math.Abs(p.X - at.X) <= 2 && Math.Abs(p.Y - at.Y) <= 2 && p.Faces == faces)
                    return (SceneryKind.Bridge, SceneryLook.None);
            return null;
        }
        foreach (var p in Pieces)
            if (p.Game == game && string.Equals(p.Level, level, StringComparison.OrdinalIgnoreCase) && Math.Abs(p.X - at.X) <= 2 && Math.Abs(p.Y - at.Y) <= 2)
                return (p.Kind, p.Look);
        return null;
    }
}
