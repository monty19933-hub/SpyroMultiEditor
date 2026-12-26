using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The games' own pieces a level stands (<see cref="SceneryLibrary"/>): chosen once per level by its look, from
/// the games <see cref="RandomLevelOptions.SceneryFrom"/> allows, within the pictures the level has room for; trees for its
/// groves, rocks and crystals for its rock places; and, for what the level's plan builds (<see cref="WithBuildings"/>),
/// buildings: houses and huts where it puts houses, towers where paths leave rooms and at castle walls' ends, a tall
/// landmark on its hilltops and at the back of its deepest room, arches and pillars by its rooms' edges.</summary>
internal sealed partial class SceneryPalette
{
    public required SceneryLibrary Library { get; init; }
    public List<SceneryPiece> Trees { get; } = [];
    public List<SceneryPiece> Rocks { get; } = [];
    /// <summary>Buildings for the plan's houses (houses, huts, temples: one or two models, as a game's village repeats its
    /// house), its towers, its landmarks and its small things (arches, pillars, statues).</summary>
    public List<SceneryPiece> Houses { get; } = [];
    public List<SceneryPiece> Towers { get; } = [];
    public List<SceneryPiece> Landmarks { get; } = [];
    public List<SceneryPiece> Small { get; } = [];
    /// <summary>The games' own arch round each of a homeworld's doorways, with the doorway opening it holds
    /// (<see cref="RealArches"/>; null: the doorways have their made frames).</summary>
    public RealArches.Fit? Doorway { get; set; }
    /// <summary>All the arches chosen for a homeworld's doorways, each with the look of its own level (since 2026-12-22; before,
    /// <see cref="Doorway"/> stood at every one).</summary>
    public List<(RealArches.Fit Fit, SceneryLook Look)> Doorways { get; } = [];
    /// <summary>The games' own bridges for the plan's bridges (<see cref="RealBridges"/>; since 2026-11-30): one model and
    /// the others painted with its pictures, any of which fits a gap.</summary>
    public List<SceneryPiece> Bridges { get; } = [];
    /// <summary>The library's pictures the chosen pieces need.</summary>
    public HashSet<int> Pictures { get; } = [];
    public List<string> Notes { get; } = [];
    /// <summary>How many of each piece stand in the level, by id.</summary>
    public Dictionary<string, int> Used { get; } = new(StringComparer.Ordinal);
    /// <summary>Trees and rocks made here because the games' own ran out (no room, faces or pictures for more).</summary>
    public int MadeTrees { get; set; }
    public int MadeRocks { get; set; }
    /// <summary>Every tree and rock made here, also where the look has none of the games' own.</summary>
    public int AllMadeTrees { get; set; }
    public int AllMadeRocks { get; set; }
    /// <summary>Buildings made here (a house's roof on a block, a round tower, a keep) where the games' own could not
    /// stand, by what they are ("house", "tower", "landmark"), and why ("no piece of the look", "no room", "faces").</summary>
    public Dictionary<string, int> Made { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> MadeWhy { get; } = new(StringComparer.Ordinal);
    /// <summary>Faces of the games' buildings standing in the level so far (they have a budget of their own,
    /// <see cref="BuildingFaces"/>).</summary>
    public int BuildingFacesUsed { get; set; }
    public int BuildingFaceBudget { get; private set; } = BuildingFaces(LevelSize.Medium);
    /// <summary>The look has pieces of the games' own, but the level has no room for their pictures.</summary>
    public bool Starved { get; private set; }
    /// <summary>The look the pieces suit, the game the level is for, and what the level's options allow.</summary>
    private SceneryLook _look;
    private RandomLevelOptions _options = new();
    private bool _carried;
    private int _treePictures;
    private string? _lookLevel, _theme;
    /// <summary>The look's level (<see cref="_lookLevel"/>) is a Year of the Dragon level's.</summary>
    private bool _lookYotd;
    /// <summary>Pieces with fewer pictures (<see cref="Reduced"/>) by their own ids.</summary>
    private readonly Dictionary<string, SceneryPiece> _made = new(StringComparer.Ordinal);
    /// <summary>Matching textures (<see cref="TextureMix.Matching"/>): the family of the level's look (its own levels, the
    /// colours its textures and those levels' own pieces are drawn in, and the level's textures by surface), the levels the
    /// pieces chosen so far come from, and the pieces painted with the level's own textures because theirs would clash.</summary>
    private Family? _family;
    public int Repainted => Used.Where(u => u.Key.EndsWith(RepaintMark, StringComparison.Ordinal)).Sum(u => u.Value);
    public const string RepaintMark = "~paint";
    /// <summary>Most levels the pieces of a level with matching textures come from (the look's own among them), how close a
    /// piece's colours must be to the family's (ΔE), and how much of it must be that close.</summary>
    public const int MaxSources = 3;
    public const double MatchDistance = 24, MatchShare = 0.75;

    private sealed class Family
    {
        public required HashSet<string> Own { get; init; }
        public required List<(double L, double A, double B)> Colours { get; init; }
        public required Dictionary<SurfaceRole, ColorRgba> Roles { get; init; }
        public required SceneryGame Game { get; init; }
        /// <summary>The look has planks of its own (else its Wood is some paving's picture).</summary>
        public bool Timber { get; init; }
        public HashSet<string> Sources { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, double> Share { get; } = new(StringComparer.Ordinal);
        public Family Copy()
        {
            var copy = new Family { Own = Own, Colours = Colours, Roles = Roles, Game = Game, Timber = Timber };
            copy.Sources.UnionWith(Sources);
            foreach (var (id, share) in Share) copy.Share[id] = share;
            return copy;
        }
    }

    /// <summary>Most pictures the games' trees and rocks may add to a level (a level that must use fewer textures gets fewer:
    /// <paramref name="textureBudget"/> is the generator's, <see cref="RandomLevelGenerator.TextureBudget"/> as a rule).</summary>
    public static int PictureBudget(int textureBudget, SceneryGame game) => game == SceneryGame.Spyro2 ? MaxPictures : Math.Clamp(textureBudget - 16, 0, MaxPictures);
    /// <summary>Most pictures the games' buildings may add on top: the textures a level may have over the terrain's own
    /// 24 (none when it must use fewer, so the terrain keeps its textures last). The level's texture memory decides the
    /// rest (the editor makes the level again with fewer when they do not fit).</summary>
    public static int BuildingPictureBudget(int textureBudget, SceneryGame game) => game == SceneryGame.Spyro2 ? MaxBuildingPictures : Math.Clamp(textureBudget - 24, 0, MaxBuildingPictures);
    public const int MaxPictures = 8, MaxBuildingPictures = 16, MaxTrees = 5, MaxRocks = 4, MaxPieceFaces = 90;
    public const float MaxTreeRadius = 300, MaxTreeHeight = 700, MaxRockRadius = 260;
    /// <summary>Most faces one building may have, and most the buildings of a level may have together (by its size).</summary>
    public const int MaxBuildingFaces = 300;
    public static int BuildingFaces(LevelSize size) => size switch { LevelSize.Small => 800, LevelSize.Large => 1400, _ => 1100 };

    /// <summary>The look of each of the generator's looks that its trees and rocks must suit.</summary>
    public static SceneryLook LookOf(string theme) => theme switch
    {
        "artisans" or "stonehill" or "townsquare" or "treetops" => SceneryLook.Grassy,
        "darkhollow" or "mistybog" or "hauntedtowers" or "darkpassage" => SceneryLook.Dark,
        "peacekeepers" or "drycanyon" => SceneryLook.Desert,
        "clifftown" or "twilightharbor" => SceneryLook.Seaside,
        "icecavern" or "wizardpeak" => SceneryLook.Snowy,
        "magiccrafters" or "dreamweavers" => SceneryLook.Magical,
        "loftycastle" or "highcaves" => SceneryLook.Castle,
        _ => SceneryLook.Grassy,
    };

    /// <summary>The kinds of tree a look grows (a meadow its leafy trees, a bog its stumps and mushroom trees, a beach its
    /// palms); crystals among the rocks of icy, magical and dark looks.</summary>
    public static SceneryKind[] TreeKinds(SceneryLook look) => look switch
    {
        SceneryLook.Snowy => [SceneryKind.Pine],
        SceneryLook.Dark => [SceneryKind.Tree, SceneryKind.DeadTree],
        SceneryLook.Desert => [SceneryKind.Palm, SceneryKind.DeadTree],
        SceneryLook.Seaside => [SceneryKind.Palm, SceneryKind.Tree],
        _ => [SceneryKind.Tree, SceneryKind.Bush],
    };
    public static SceneryKind[] RockKinds(SceneryLook look) => look is SceneryLook.Snowy or SceneryLook.Magical or SceneryLook.Dark ? [SceneryKind.Rock, SceneryKind.Crystal] : [SceneryKind.Rock];

    /// <summary>The kinds of building a kind of level puts where its plan builds a house: a village's houses and huts, a
    /// castle's houses and keeps, a temple town's temples, a canyon's huts (with their weights).</summary>
    public static (SceneryKind Kind, double Weight)[] HouseKinds(LevelStyle kind) => kind switch
    {
        LevelStyle.TempleTown => [(SceneryKind.Temple, 3), (SceneryKind.House, 1)],
        LevelStyle.Ruins => [(SceneryKind.Temple, 3), (SceneryKind.Castle, 1), (SceneryKind.House, 0.5)],
        LevelStyle.Swamp => [(SceneryKind.Hut, 3), (SceneryKind.House, 1)],
        LevelStyle.Mountain => [(SceneryKind.Hut, 2), (SceneryKind.House, 1), (SceneryKind.Temple, 1)],
        LevelStyle.Castle => [(SceneryKind.House, 2), (SceneryKind.Castle, 1.5), (SceneryKind.Temple, 1), (SceneryKind.Hut, 0.5)],
        LevelStyle.Canyon or LevelStyle.Badlands => [(SceneryKind.Hut, 2), (SceneryKind.House, 1), (SceneryKind.Temple, 1)],
        LevelStyle.Lagoon or LevelStyle.Coast or LevelStyle.Islands => [(SceneryKind.Hut, 2), (SceneryKind.House, 2), (SceneryKind.Temple, 0.5)],
        _ => [(SceneryKind.House, 2), (SceneryKind.Hut, 2), (SceneryKind.Temple, 0.7)],
    };

    /// <summary>Pieces cut without some of their sides, seen through from half the ways round (since 2026-12-21, with
    /// <see cref="LevelPaint"/>): a Fracture Hills hut whose middle storey has two of its six walls. Its neighbour s2:18:23 is whole.</summary>
    internal static readonly HashSet<string> SeenThrough = new(StringComparer.Ordinal) { "s2:18:22" };

    /// <summary>A Spyro 2 or Year of the Dragon piece's pictures come from files in the library: the game it is cut from
    /// may give them to this level (the options' choice), and the files are there.</summary>
    private bool Allowed(SceneryPiece p) => Allowed(p, false);
    private bool Allowed(SceneryPiece p, bool anyLook)
    {
        if (LevelPaint.On && SeenThrough.Contains(p.Id)) return false;
        var home = _options.ForGame;
        var from = _options.SceneryFrom;
        var ownGame = _options.SceneryHome ?? home;
        bool own = home == SceneryGame.Spyro2 && p.Game == SceneryGame.Spyro2 && string.Equals(p.Level, _options.HostLevel, StringComparison.OrdinalIgnoreCase);
        bool files = p.Game == SceneryGame.SpyroTheDragon || own || p.Pictures.All(t => Library.PicturePath(Library.Pictures[t]) is { } f && File.Exists(f));
        bool game = _options.SceneryGames is { } games ? (games & RandomSources.Bit(p.Game)) != 0 : p.Game == ownGame || from switch
        {
            SceneryFrom.ThisGame => false,
            // As before Year of the Dragon came in: the other of the first two games.
            SceneryFrom.BothGames => p.Game != SceneryGame.YearOfTheDragon,
            _ => true,
        };
        // (A rock or crystal with a side missing; buildings are looked at once their own missing sides are put back.)
        if (!p.Building && !SceneryStanding.Free(SceneryStanding.Mended(p))) return false;
        return p.Reviewed && (anyLook || p.Look.HasFlag(_look)) && game && (p.Game == SceneryGame.SpyroTheDragon || home == SceneryGame.Spyro2 || _carried) && files;
    }

    /// <summary>A Spyro 2 level's own pieces need no pictures of their own (they are its textures).</summary>
    private bool Own(SceneryPiece p) => _options.ForGame == SceneryGame.Spyro2 && p.Game == SceneryGame.Spyro2 && string.Equals(p.Level, _options.HostLevel, StringComparison.OrdinalIgnoreCase);
    /// <summary>What a piece costs: the pictures it needs that the palette has not got.</summary>
    private int Cost(SceneryPiece p) => Own(p) ? 0 : p.Pictures.Count(t => !Pictures.Contains(t));

    /// <summary>The level's pieces, or null when the library gives none. <paramref name="spyro2Pictures"/>: a Spyro the Dragon
    /// level can carry Spyro 2's and Year of the Dragon's pictures (texture slots were given for them).
    /// <paramref name="lookLevel"/>: the Spyro 2 level a look of Spyro 2 is taken from (its own pieces are likelier, as a
    /// Spyro the Dragon look's level's are).</summary>
    public static SceneryPalette? Choose(SceneryLibrary? library, string theme, RandomLevelOptions options, bool spyro2Pictures, int textureBudget, LevelRandom rnd, string? lookLevel = null,
        LevelStyle? kind = null, LevelRandom? houseRandom = null, LevelTheme? matching = null)
    {
        if (library == null || library.Pieces.Count == 0) return null;
        var look = LookOf(theme);
        var home = options.ForGame;
        var from = options.SceneryFrom;
        var palette = new SceneryPalette { Library = library, _look = look, _options = options, _carried = spyro2Pictures, _lookLevel = lookLevel ?? matching?.YotdLevel, _lookYotd = lookLevel == null && matching?.YotdLevel != null, _theme = theme };
        if (matching != null && options.TextureMix == TextureMix.Matching) palette._family = FamilyOf(library, matching);
        int budget = PictureBudget(textureBudget, home);
        // Every game asked for: a game none of whose pieces is chosen yet comes first (so they are mixed in).
        bool mix = from is SceneryFrom.BothGames or SceneryFrom.AllGames;
        var ownGame = options.SceneryHome ?? home;
        // The usual ("all three games, where they suit the look") and always mixed: each game as likely as the others
        // (its pieces share its weight, so a game with more pieces that suit the look is not likelier), the look's own
        // level's pieces twice as likely as the rest of their game's.
        bool fair = !TextureNature.RuleOff && from != SceneryFrom.ThisGame;
        double Weight(SceneryPiece p) => (fair || p.Game == ownGame ? 1 : mix ? 1 : 0.5) * palette.Home(p)
            * (mix && !palette.Trees.Concat(palette.Rocks).Any(q => q.Game == p.Game) ? 4 : 1)
            // (An island has room for a slim tree, seldom for a wide one: a bog's islands stood bare.)
            * (LevelPaint.On && kind is LevelStyle.Islands or LevelStyle.SkyIslands && p.Radius <= 165 ? 4 : 1);
        void Fill(List<SceneryPiece> into, IEnumerable<SceneryPiece> candidates, int most, int budget)
        {
            // In a weighted random order (the seed's), each piece whose pictures still fit; a piece sharing the pictures of
            // one already chosen (another of its level's trees) comes almost free.
            var left = candidates.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
            var perGame = left.GroupBy(p => p.Game).ToDictionary(g => g.Key, g => (double)g.Count());
            double Share(SceneryPiece p) => fair ? Weight(p) / perGame[p.Game] : Weight(p);
            while (into.Count < most && left.Count > 0)
            {
                var fits = left.Where(p => palette.Pictures.Count + palette.Cost(p) <= budget).ToList();
                if (fits.Count == 0) break;
                var cheap = fits.Where(p => palette.Cost(p) == 0).ToList();
                var pick = cheap.Count > 0 && into.Count > 0 && rnd.Chance(0.7) ? rnd.Pick(cheap) : rnd.Pick<SceneryPiece>([.. fits.Select(p => (p, Share(p)))]);
                into.Add(pick); left.Remove(pick);
                if (!palette.Own(pick)) palette.Pictures.UnionWith(pick.Pictures);
                palette.Took(pick);
                // (Matching textures: once a level's third source is taken, only pieces of those levels.)
                if (palette._family is { } fam && fam.Sources.Count >= MaxSources) left.RemoveAll(p => !fam.Sources.Contains(SourceOf(p)));
            }
        }
        var standing = library.Pieces.Where(p => palette.Allowed(p) && p.Faces.Count <= MaxPieceFaces && TreeKinds(look).Contains(p.Kind) && p.Radius <= MaxTreeRadius && p.Height <= MaxTreeHeight).ToList();
        var trees = palette.TreesOf(palette.Matching(standing, 3), kind is LevelStyle.Islands or LevelStyle.SkyIslands, standing);
        var rocks = palette.RocksOf([.. library.Pieces.Where(p => palette.Allowed(p) && p.Faces.Count <= MaxPieceFaces && RockKinds(look).Contains(p.Kind) && p.Radius <= MaxRockRadius)]);
        // A grove looks best of one level's trees: the first tree's level's trees first. (A few pictures are kept for the
        // rocks, so a look with both has both.)
        Fill(palette.Trees, trees, MaxTrees, rocks.Count > 0 ? Math.Max(budget - 3, budget / 2) : LevelPaint.On ? Math.Max(0, budget - 1) : budget);
        Fill(palette.Rocks, rocks, MaxRocks, LevelPaint.On ? Math.Max(0, budget - 1) : budget);
        palette.AddBoulders(matching, budget);
        palette._treePictures = palette.Pictures.Count;
        if (home == SceneryGame.SpyroTheDragon && !spyro2Pictures && from != SceneryFrom.ThisGame
            && library.Pieces.Any(p => p.Reviewed && p.Game != SceneryGame.SpyroTheDragon && p.Look.HasFlag(look)))
            palette.Notes.Add("Spyro 2's and Year of the Dragon's scenery need texture slots of the original disc to carry their pictures; none were given, so only Spyro the Dragon's own were used.");
        if ((trees.Count > 0 || rocks.Count > 0) && palette.Trees.Count + palette.Rocks.Count == 0)
        {
            palette.Starved = true;
            palette.Notes.Add("The level has no room for more textures, so its trees and rocks are made ones.");
        }
        bool buildings = library.Pieces.Any(p => p.Building && p.Reviewed);
        // The house models, before the level is planned (its houses' blocks are planned their size).
        if (kind is { } k && houseRandom != null) palette.ChooseHouses(k, textureBudget, houseRandom);
        return palette.Trees.Count + palette.Rocks.Count > 0 || palette.Starved || buildings ? palette : null;
    }

    /// <summary>The buildings a kind of level may put where its plan builds a house, of the look, within the pictures.</summary>
    private List<SceneryPiece> HouseCandidates(LevelStyle kind)
    {
        var weights = HouseKinds(kind);
        // (A made house's block is 240 to 390 long and 190 to 280 deep: buildings much bigger find room only in big rooms.)
        return Matching(Library.Pieces.Where(p => p.Reviewed && weights.Any(w => w.Kind == p.Kind) && p.Faces.Count <= MaxBuildingFaces && Allowed(p)
            && p.Height is >= 150 and <= 900).Select(TowerGeometry.Freestanding).Select(SceneryStanding.Mended).Where(SceneryStanding.Free).Select(SceneryStanding.Grounded)
            .Where(p => p.HalfWidth is > 60 and <= 340 && (LevelPaint.On ? p.HalfDepth is > 50 and <= 310 : p.HalfDepth is > 60 and <= 300)).OrderBy(p => p.Id, StringComparer.Ordinal), 4);
    }

    /// <summary>The level's house models: one (a village repeats its house, as the games' do), and a second of the same
    /// set or a smaller one where pictures are left; within half the buildings' pictures.</summary>
    private void ChooseHouses(LevelStyle kind, int textureBudget, LevelRandom rnd)
    {
        var fit = HouseCandidates(kind);
        if (fit.Count == 0) return;
        var weights = HouseKinds(kind);
        int share = BuildingPictureBudget(textureBudget, _options.ForGame), budget = Pictures.Count + share / 2;
        double W(SceneryPiece p) => Home(p) * weights.First(w => w.Kind == p.Kind).Weight / (1 + Math.Max(0, Math.Max(p.HalfWidth - 190, p.HalfDepth - 150)) / 90);
        for (int k = 0; k < 2; k++)
        {
            int left = Math.Max(0, budget - Pictures.Count);
            // The first a size most rooms hold (where the look has one), the second of the same set or smaller.
            List<SceneryPiece> from = k > 0 ? [.. fit.Where(p => p.Id != Houses[0].Id && (p.Level == Houses[0].Level || p.HalfWidth < Houses[0].HalfWidth - 40))]
                : fit.Any(p => Math.Max(p.HalfWidth, p.HalfDepth) <= 200) ? [.. fit.Where(p => Math.Max(p.HalfWidth, p.HalfDepth) <= 200)]
                : fit.Any(p => Math.Max(p.HalfWidth, p.HalfDepth) <= 250) ? [.. fit.Where(p => Math.Max(p.HalfWidth, p.HalfDepth) <= 250)] : fit;
            var fits = from.Where(p => Cost(p) <= left).ToList();
            SceneryPiece? pick = null;
            if (fits.Count > 0) pick = rnd.Pick<SceneryPiece>([.. fits.Select(p => (p, W(p) / (1 + 0.15 * Cost(p))))]);
            else if (left >= 2 && from.Select(p => Reduced(p, left)).OfType<SceneryPiece>().ToList() is { Count: > 0 } reduced) pick = rnd.Pick<SceneryPiece>([.. reduced.Select(p => (p, W(p)))]);
            if (pick == null) break;
            Houses.Add(pick);
            if (!Own(pick)) Pictures.UnionWith(pick.Pictures);
            Took(pick);
        }
        // The rest of the chosen models' set (painted only with their pictures), smaller first after them: for the places
        // the chosen ones find no room.
        if (Houses.Count > 0)
            foreach (var p in fit.Where(p => !Houses.Any(h => h.Id.Split('~')[0] == p.Id) && (Own(p) || p.Pictures.All(Pictures.Contains))).OrderBy(p => Math.Max(p.HalfWidth, p.HalfDepth)).ThenBy(p => p.Id, StringComparer.Ordinal))
                Houses.Add(p);
    }

    /// <summary>A piece of the look's own level (or of the Spyro 2 level the level is made in, or a Spyro 2 look's level) is
    /// likelier.</summary>
    private double Home(SceneryPiece p) =>
        p.Game == SceneryGame.SpyroTheDragon && p.Level == _theme || p.Game == SceneryGame.Spyro2 && string.Equals(p.Level, _options.HostLevel, StringComparison.OrdinalIgnoreCase)
            // (The look's own level's pieces, of Spyro 2's or Year of the Dragon's look: the Year of the Dragon level's too.)
            || p.Game != SceneryGame.SpyroTheDragon && _lookLevel != null && string.Equals(p.Level, _lookLevel, StringComparison.OrdinalIgnoreCase)
            && (p.Game == SceneryGame.Spyro2) == !_lookYotd ? 2 : 1;

    /// <summary>This palette with buildings chosen for a level's plan (<paramref name="L"/>): a model for its houses (and a
    /// second for a village of three or more), a tower for its path mouths and castle walls, a landmark for its hilltops
    /// and centrepiece, and a few small things; within the pictures left (<see cref="BuildingPictureBudget"/>), the
    /// cheapest first where they share pictures, a building with too many pictures painted with fewer of its own
    /// (<see cref="Reduced"/>). Its own random numbers, so a level's trees and rocks are those it always had.</summary>
    public SceneryPalette WithBuildings(PlannedLevel L, LevelStyle kind, int textureBudget, LevelRandom rnd)
    {
        var palette = new SceneryPalette { Library = Library, _look = _look, _options = _options, _carried = _carried, _lookLevel = _lookLevel, _lookYotd = _lookYotd, _theme = _theme, _treePictures = _treePictures, Starved = Starved,
            BuildingFaceBudget = BuildingFaces(_options.Size), _family = _family?.Copy() };
        palette.Trees.AddRange(Trees); palette.Rocks.AddRange(Rocks); palette.Pictures.UnionWith(Pictures); palette.Notes.AddRange(Notes);
        palette.Houses.AddRange(Houses);
        foreach (var (id, made) in _made) palette._made[id] = made;
        int budget = Pictures.Count + BuildingPictureBudget(textureBudget, _options.ForGame);
        var all = Library.Pieces.Where(p => p.Reviewed && (p.Building || p.Kind == SceneryKind.Statue) && p.Faces.Count <= MaxBuildingFaces && palette.Allowed(p))
            .Select(TowerGeometry.Freestanding).Select(SceneryStanding.Mended).Where(p => p.Kind == SceneryKind.Arch || SceneryStanding.Free(p)).Select(SceneryStanding.Grounded).OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
        if (all.Count == 0) return palette;
        // (Matching textures: each kind of building from the family's levels where it has one, else painted with the level's
        // own textures; the same by kind below.)
        IEnumerable<SceneryPiece> M(IEnumerable<SceneryPiece> list, int repaint = 3) => palette._family == null ? list : palette.Matching(list, repaint);
        var style = LevelKinds.Base(kind);
        bool castle = style == LevelStyle.Castle, free = L.Plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky;
        int houses = L.Plan.Zones.Count(z => z.Kind == "house"), ramparts = L.Plan.Zones.Count(z => z.Kind == "rampart");
        bool paths = !free && style is not (LevelStyle.Canyon or LevelStyle.Caverns) && L.Plan.Zones.Any(z => z.Kind == "path");
        bool landmark = style != LevelStyle.Caverns;
        // One model of a kind, chosen by weight among those whose pictures fit what is left (cheapest when they share), else
        // painted with fewer of its pictures.
        SceneryPiece? Pick(IEnumerable<SceneryPiece> from, Func<SceneryPiece, double> weight, int allowance)
        {
            var list = M(from).ToList();
            if (list.Count == 0) return null;
            int left = Math.Max(0, Math.Min(allowance, budget - palette.Pictures.Count));
            var fits = list.Where(p => palette.Cost(p) <= left).ToList();
            SceneryPiece? pick = null;
            if (fits.Count > 0)
            {
                var free = fits.Where(p => palette.Cost(p) == 0).ToList();
                pick = free.Count > 0 && rnd.Chance(0.6) ? rnd.Pick<SceneryPiece>([.. free.Select(p => (p, weight(p)))]) : rnd.Pick<SceneryPiece>([.. fits.Select(p => (p, weight(p) / (1 + 0.15 * palette.Cost(p))))]);
            }
            else if (left >= 2)
            {
                // Too many pictures for what is left: the ones with most of their faces in a few pictures, painted with those.
                var reduced = list.Select(p => palette.Reduced(p, left)).OfType<SceneryPiece>().ToList();
                if (reduced.Count > 0) pick = rnd.Pick<SceneryPiece>([.. reduced.Select(p => (p, weight(p)))]);
            }
            if (pick == null) return null;
            if (!palette.Own(pick)) palette.Pictures.UnionWith(pick.Pictures);
            palette.Took(pick);
            return pick;
        }
        double W(SceneryPiece p) => Home(p) * (_options.SceneryFrom is SceneryFrom.BothGames or SceneryFrom.AllGames && !palette.Houses.Concat(palette.Towers).Concat(palette.Landmarks).Any(q => q.Game == p.Game) ? 3 : 1);
        int share = BuildingPictureBudget(textureBudget, _options.ForGame);
        // A homeworld's doorways first (Spyro the Dragon's, whose doorways the editor builds): one of the games' own arches
        // round each, the biggest doorway opening that fits inside it (made frames where none fits).
        if (L.Doors.Count > 0 && DoorwayStyles.On)
        {
            // Two for each look behind the doorways, whatever the homeworld's own look: with their own pictures while a third of
            // the buildings' share lasts, the others in the level's own stone under the colour of their look (a sequel's
            // doorway holds an opening of five points).
            bool five = _options.ForGame != SceneryGame.SpyroTheDragon;
            var arches = Library.Pieces.Where(p => p.Reviewed && p.Kind == SceneryKind.Arch && p.Faces.Count <= MaxBuildingFaces && palette.Allowed(p, anyLook: true))
                .Select(TowerGeometry.Freestanding).Select(SceneryStanding.Mended).Select(SceneryStanding.Grounded).Select(RealArches.Footed).OfType<SceneryPiece>().Where(p => RealArches.Measure(p, five) != null)
                .OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => (Piece: p, Look: DoorwayStyles.LookOf(p))).ToList();
            int most = palette.Pictures.Count + Math.Max(3, share / 3);
            var wanted = DoorwayStyles.Looks(_options.DoorwayLooks).Take(L.Doors.Count).Where(l => l != SceneryLook.None).Distinct().ToList();
            if (wanted.Count == 0) wanted = [.. arches.Select(a => a.Look).Distinct()];
            var behind = DoorwayStyles.Looks(_options.DoorwayLooks); bool Stands(SceneryPiece p, SceneryLook look) => !five || Enumerable.Range(0, L.Doors.Count).Any(k => (behind[k] == look || behind[k] == SceneryLook.None)
                && RealArches.Sized(RealArches.Measure(p, true)!, DoorwayStyles.SizeOf(_options.DoorwayLooks, k, _options.SceneryHome == SceneryGame.YearOfTheDragon)) != null);
            for (int turn = 0; turn < 2; turn++)
                foreach (var look in wanted)
                {
                    var suit = arches.Where(a => a.Look == look && Stands(a.Piece, look) && !palette.Doorways.Any(d => d.Fit.Piece.Id.Split('~')[0] == a.Piece.Id.Split('~')[0])).Select(a => a.Piece).ToList();
                    if (suit.Count == 0) continue;
                    var own = suit.Where(p => palette.Pictures.Count + palette.Cost(p) <= Math.Min(most, budget)).ToList();
                    var arch = own.Count > 0 ? rnd.Pick(own) : palette._family != null ? palette.Repaint(rnd.Pick(suit)) : null;
                    if (arch == null || RealArches.Measure(arch, five) is not { } fit) continue;
                    if (own.Count > 0 && !palette.Own(arch)) palette.Pictures.UnionWith(arch.Pictures);
                    palette.Doorways.Add((fit, look));
                }
        }
        else if (L.Doors.Count > 0 && _options.ForGame == SceneryGame.SpyroTheDragon &&
            Pick(all.Where(p => p.Kind == SceneryKind.Arch && RealArches.Measure(p) != null), W, Math.Max(3, share / 3)) is { } arch)
            palette.Doorway = RealArches.Measure(arch);
        // (Since 2026-11-30 the plan's bridges are the games' own: one chosen, the others of its pictures free.)
        if (LevelFeel.On && L.Plan.Zones.Any(z => z.Kind == "bridge") && Pick(all.Where(RealBridges.Usable), W, Math.Max(3, share / 3)) is { } bridge)
        {
            palette.Bridges.Add(bridge);
            foreach (var p in all.Where(p => RealBridges.Usable(p) && p != bridge && p.Pictures.All(palette.Pictures.Contains))) palette.Bridges.Add(p);
        }
        // The landmark first (seen from everywhere), then the houses, the towers, the small things.
        if (landmark)
        {
            // (Landmarks stand on hilltops and at the back of a big room: not too broad for one.)
            double room = L.Areas.Where(a => a.Kind is "clearing" or "start").Select(a => a.R).DefaultIfEmpty(500).Max();
            double most = Math.Min(480, Math.Max(L.Landmarks.Select(m => m.Room - 60).DefaultIfEmpty(0).Max(), room * 0.38));
            var tall = all.Where(p => p.Kind is SceneryKind.Tower or SceneryKind.Temple or SceneryKind.Castle or SceneryKind.Statue && p.Height is >= 380 and <= 1300 && p.Radius >= 90 && p.Radius <= most);
            if (Pick(tall, p => W(p) * (castle && p.Kind == SceneryKind.Castle ? 2 : 1), Math.Max(4, share / 3)) is { } mark) palette.Landmarks.Add(mark);
        }
        if (paths || ramparts > 0)
        {
            var towers = all.Where(p => p.Kind == SceneryKind.Tower && p.Height is >= 250 and <= 900 && p.Radius is >= 60 and <= 300
                || castle && p.Kind == SceneryKind.Castle && p.Radius <= 320 && p.Height is >= 250 and <= 900);
            if (Pick(towers, W, Math.Max(3, share / 3)) is { } tower) palette.Towers.Add(tower);
        }
        // Small things where pictures are left (or free: sharing the chosen pieces' pictures).
        var small = all.Where(p => p.Kind is SceneryKind.Arch or SceneryKind.Statue && SceneryStanding.Free(p) && p.Radius <= 260 && p.Height is >= 120 and < 520 && p.Faces.Count <= 120);
        // (An arch that leads nowhere (RealArches.Leads) is not stood in a room: another is chosen in its place, so every other level stays
        // as its seed had it.)
        var pictures = palette.Pictures.ToHashSet();
        var thing = Pick(small, W, Math.Max(2, share / 4));
        if (thing != null && !RealArches.Leads(thing)) { palette.Pictures.IntersectWith(pictures); thing = Pick(small.Where(RealArches.Leads), W, Math.Max(2, share / 4)); }
        if (thing != null) palette.Small.Add(thing);
        // Every other building of the same kinds painted only with pictures already chosen comes free (a level's other
        // huts and towers of the same set), for the places the chosen ones are too big for.
        void Free(List<SceneryPiece> into, IEnumerable<SceneryPiece> kinds)
        {
            if (into.Count == 0) return;
            static string Base(string id) => id.Split('~')[0];
            foreach (var p in kinds.Where(p => !palette.Own(p) && p.Pictures.All(palette.Pictures.Contains) || palette.Own(p)))
                if (into.All(q => Base(q.Id) != p.Id && q.Id != p.Id)) into.Add(p);
            into.Sort((a, b) => a.Radius.CompareTo(b.Radius) != 0 ? b.Radius.CompareTo(a.Radius) : string.CompareOrdinal(a.Id, b.Id));
        }
        if (houses > 0 && palette.Houses.Count > 0)
        {
            var first = palette.Houses.ToList();
            Free(palette.Houses, palette.HouseCandidates(kind));
            // The chosen models first (a village repeats them), the free ones after, biggest first.
            palette.Houses.RemoveAll(first.Contains); palette.Houses.InsertRange(0, first);
        }
        if (palette.Towers.Count > 0)
        {
            var first = palette.Towers[0];
            Free(palette.Towers, M(all.Where(p => p.Kind == first.Kind && p.Height is >= 250 and <= 900 && p.Radius is >= 60 and <= 320), 0));
            palette.Towers.Remove(first); palette.Towers.Insert(0, first);
        }
        return palette;
    }

    /// <summary>The level a piece comes from ("s1:stonehill", "s2:glimmer"…, as the texture coherence measure names them).</summary>
    public static string SourceOf(SceneryPiece p) => RandomLevelGenerator.SourceKey(p.Game, p.Level);

    /// <summary>The family of a look: its own levels (a mix's both), the colours its textures are drawn in by surface, and the
    /// colours of those levels' own pieces.</summary>
    private static Family FamilyOf(SceneryLibrary library, LevelTheme look)
    {
        // (A look's own level, a mix's two: the levels of its ground, paths and rock.)
        var own = look.Textures.Where(t => t.Key is SurfaceRole.Ground or SurfaceRole.Cliff or SurfaceRole.Rock or SurfaceRole.Path)
            .Select(t => RandomLevelGenerator.SourceKey(t.Value.Level)).ToHashSet(StringComparer.Ordinal);
        var roles = new Dictionary<SurfaceRole, ColorRgba>();
        foreach (var (role, t) in look.Textures)
        {
            if (role is SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo or SurfaceRole.Charge || t.Average is not { } average) continue;
            var paint = t.Ramp is { Count: > 0 } ramp ? ramp[ramp.Count / 2] : new ColorRgba(128, 128, 128);
            roles[role] = TextureCoherence.Drawn(average, paint);
        }
        var colours = roles.Values.Select(TextureCoherence.Lab).ToList();
        foreach (var p in library.Pieces.Where(p => p.Reviewed && own.Contains(SourceOf(p))))
            foreach (var f in p.Faces) colours.Add(TextureCoherence.Lab(TextureCoherence.Drawn(library.Pictures[f.Picture].Average, TextureCoherence.Mean(f.Paint))));
        var family = new Family { Own = own, Colours = [.. colours.Distinct()], Roles = roles, Game = look.Game,
            Timber = look.Textures.TryGetValue(SurfaceRole.Wood, out var planks) && TextureRoles.RoleOf(planks) == TextureRole.Wood };
        family.Sources.UnionWith(own);
        return family;
    }

    /// <summary>How much of a piece is drawn in colours near the family's (its own levels' pieces: all of it).</summary>
    private double MatchOf(SceneryPiece p)
    {
        var fam = _family!;
        string source = SourceOf(p);
        if (fam.Own.Contains(source)) return 1;
        if (fam.Share.TryGetValue(p.Id, out double known)) return known;
        double near = 0, all = 0;
        foreach (var f in p.Faces)
        {
            if (f.Picture < 0) continue;
            double area = SceneryCutter.Area(f.Corners);
            var lab = TextureCoherence.Lab(TextureCoherence.Drawn(Library.Pictures[f.Picture].Average, TextureCoherence.Mean(f.Paint)));
            all += area;
            if (fam.Colours.Any(c => TextureCoherence.Distance(c, lab) <= MatchDistance)) near += area;
        }
        return fam.Share[p.Id] = all <= 0 ? 0 : near / all;
    }

    /// <summary>Matching textures: of the pieces a level could take, those of the family (its own levels' pieces, and pieces
    /// of other levels drawn in the family's colours, at most <see cref="MaxSources"/> levels in all, the look's own game's
    /// first); where none is, the <paramref name="repaint"/> nearest in colour painted with the level's own textures
    /// (<see cref="Repaint"/>). Anything goes: all of them, as before.</summary>
    private List<SceneryPiece> Matching(IEnumerable<SceneryPiece> candidates, int repaint)
    {
        var list = candidates.ToList();
        if (_family is not { } fam) return list;
        bool Room(SceneryPiece p) => fam.Sources.Count < MaxSources || fam.Sources.Contains(SourceOf(p));
        var matching = list.Where(p => Room(p) && (MatchOf(p) >= MatchShare && (p.Game == fam.Game || MatchOf(p) >= 0.9 || fam.Own.Contains(SourceOf(p))))).ToList();
        if (matching.Count > 0 || repaint <= 0) return matching;
        return [.. list.OrderByDescending(MatchOf).ThenBy(p => p.Id, StringComparer.Ordinal).Take(repaint).Select(Repaint)];
    }

    /// <summary>A piece taken into the level (its level is one of the level's sources).</summary>
    private void Took(SceneryPiece p)
    {
        if (_family != null && !p.Id.EndsWith(RepaintMark, StringComparison.Ordinal)) _family.Sources.Add(SourceOf(p));
    }

    /// <summary>A piece whose pictures would clash, painted with the level's own textures instead, by what each face is made
    /// of and the nearest colour (wood as wood, stone as stone, leaves as leaves, roofs as roofs; its shape, how it is lit and
    /// where Spyro bumps into it as they were). Its faces name a surface (<see cref="SceneryFace.Picture"/> -1 - the role)
    /// and keep their light as a grey (<see cref="SpyroStructures.PlaceReal"/>).</summary>
    private SceneryPiece Repaint(SceneryPiece p)
    {
        string id = p.Id + RepaintMark;
        if (_made.TryGetValue(id, out var known)) return known;
        var faces = PaintedWith(p, _family!.Roles, k => Library.Pictures[k].Average, _family.Timber);
        // (A new piece, not a copy: a copy would keep the pictures the first one worked out it needs.)
        return _made[id] = new SceneryPiece(id, p.Game, p.Level, p.LevelName, p.Kind, p.Look, faces, p.Radius, p.Height, p.Trunk, p.Copies, p.At)
        { Front = p.Front, HalfWidth = p.HalfWidth, HalfDepth = p.HalfDepth, Reviewed = p.Reviewed };
    }

    /// <summary><see cref="Repaint"/>'s faces: each with the surface it takes, among those the look has a texture for (<paramref
    /// name="roles"/>, with their colours). A doorway's arch is looked at from the front, both its halves at once: each of its
    /// pictures takes one surface, whatever light falls on it where. (Sunrise Spring's arch, its left half in the shade, stood
    /// round a doorway with planks and cobbles on the left and bare plaster on the right.)</summary>
    internal static List<SceneryFace> PaintedWith(SceneryPiece p, IReadOnlyDictionary<SurfaceRole, ColorRgba> roles, Func<int, ColorRgba> average, bool timber)
    {
        var whole = DoorwayStyles.On && p.Kind == SceneryKind.Arch
            ? p.Faces.GroupBy(f => f.Picture).ToDictionary(g => g.Key, g => TextureCoherence.Mean(g.SelectMany(f => f.Paint))) : null;
        static double Y(ColorRgba c) => 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;
        var lights = p.Faces.SelectMany(f => f.Paint.Select(Y)).Order().ToList();
        double lo = lights.Count == 0 ? 0 : lights[lights.Count / 20], hi = lights.Count == 0 ? 255 : lights[Math.Min(lights.Count - 1, lights.Count * 19 / 20)];
        SurfaceRole Nearest(ColorRgba colour, params SurfaceRole[] options) =>
            options.Where(roles.ContainsKey).OrderBy(r => TextureCoherence.DeltaE(roles[r], colour)).ThenBy(r => r).DefaultIfEmpty(options[0]).First();
        bool tree = p.Kind is SceneryKind.Tree or SceneryKind.Pine or SceneryKind.Palm or SceneryKind.Bush or SceneryKind.DeadTree;
        // (A building keeps its parts apart, with LevelPaint: a steep spire is roof too, its walls are the look's brick and not
        // the cliff's stone behind it, and its timber brick where the look has no planks. A house of Town Square's cobbles and
        // cliff was a stump with scraps floating over it.)
        bool building = LevelPaint.On && p.Kind is SceneryKind.House or SceneryKind.Hut or SceneryKind.Tower or SceneryKind.Castle or SceneryKind.Temple or SceneryKind.Windmill;
        var faces = p.Faces.Select(f =>
        {
            var colour = TextureCoherence.Drawn(average(f.Picture), whole?[f.Picture] ?? TextureCoherence.Mean(f.Paint));
            var (hue, chroma, lightness) = TextureCoherence.Hcl(average(f.Picture));
            double z = f.Corners.Average(c => c.Z), up = Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed));
            bool green = hue is > 95 and < 175 && chroma > 12, wood = hue is > 35 and < 95 && chroma > 9 && lightness < 62;
            SurfaceRole role = p.Kind switch
            {
                SceneryKind.Rock or SceneryKind.Crystal => Nearest(colour, SurfaceRole.Rock, SurfaceRole.Cliff, SurfaceRole.CliffTop),
                _ when tree => green || p.Kind != SceneryKind.DeadTree && z > 0.45 * p.Height ? (p.Kind == SceneryKind.Pine ? SurfaceRole.Needles : SurfaceRole.Leaves) : SurfaceRole.Bark,
                _ when up > 0.45 && z > 0.5 * p.Height && !green => Nearest(colour, SurfaceRole.Roof, SurfaceRole.Brick),
                _ when building && PartOf(up, z / Math.Max(1, p.Height), green, wood, roles.ContainsKey(SurfaceRole.Roof), timber) is { } part => part,
                _ when up > 0.8 && z < 0.2 * p.Height => Nearest(colour, SurfaceRole.Paving, SurfaceRole.Path, SurfaceRole.Rock),
                _ when green => Nearest(colour, SurfaceRole.Leaves, SurfaceRole.GroundAlt, SurfaceRole.Ground),
                _ when wood => Nearest(colour, SurfaceRole.Wood, SurfaceRole.Bark),
                _ => Nearest(colour, SurfaceRole.Brick, SurfaceRole.Rock, SurfaceRole.Cliff, SurfaceRole.Paving),
            };
            var light = f.Paint.Select(c => (byte)Math.Clamp(Math.Round(255 * (0.12 + 0.83 * Math.Clamp((Y(c) - lo) / Math.Max(1, hi - lo), 0, 1))), 0, 255))
                .Select(g => new ColorRgba(g, g, g)).ToArray();
            return f with { Picture = -1 - (int)role, Paint = light };
        }).ToList();
        if (building) Trim(faces, roles.ContainsKey(SurfaceRole.BrickFoot), roles.ContainsKey(SurfaceRole.BrickLip));
        return faces;
    }

    /// <summary>A repainted building's walls get the look's own trim as the level's walls have it: their foot at the ground, and
    /// the lip under the roof where they are more than one face high. A hut of Fracture Hills stood in a castle as a plain
    /// pink stump.</summary>
    internal static void Trim(List<SceneryFace> faces, bool foot, bool lip)
    {
        bool Upright(SceneryFace f) => f.Picture == -1 - (int)SurfaceRole.Brick && f.Corners.Length == 4 && Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) < 0.5;
        var walls = Enumerable.Range(0, faces.Count).Where(k => Upright(faces[k])).Select(k => (k, Low: faces[k].Corners.Min(c => c.Z), High: faces[k].Corners.Max(c => c.Z))).Where(w => w.High - w.Low >= 48).ToList();
        if (walls.Count == 0) return;
        double ground = walls.Min(w => w.Low), eaves = walls.Max(w => w.High);
        foreach (var (k, low, high) in walls)
        {
            SurfaceRole? part = foot && low <= ground + 40 && high <= ground + 260 ? SurfaceRole.BrickFoot : lip && high >= eaves - 24 && low > ground + 40 && high - low <= 200 ? SurfaceRole.BrickLip : null;
            if (part is not { } role) continue;
            // (Upright: the picture's top edge is a face's first two corners.)
            var f = faces[k]; int first = Enumerable.Range(0, 4).MaxBy(i => f.Corners[i].Z + f.Corners[(i + 1) % 4].Z);
            faces[k] = f with { Picture = -1 - (int)role, Corners = [.. Enumerable.Range(0, 4).Select(i => f.Corners[(first + i) % 4])], Paint = [.. Enumerable.Range(0, 4).Select(i => f.Paint[(first + i) % 4])] };
        }
    }

    /// <summary>What a building's face is painted as in the look's own textures: a sloping one (<paramref name="up"/>) in its
    /// upper half (<paramref name="height"/>, 0-1) roof, however steep; a wall brick; timber brick where the look has no
    /// planks. Null: as any other piece's (its floor, its greenery, its timber).</summary>
    internal static SurfaceRole? PartOf(double up, double height, bool green, bool wood, bool roof, bool timber) =>
        green ? null : roof && up > 0.12 && height > 0.5 ? SurfaceRole.Roof : wood ? timber ? null : SurfaceRole.Brick : up <= 0.8 ? SurfaceRole.Brick : null;

    /// <summary>The piece painted with at most <paramref name="keep"/> new pictures: those the palette has, then the ones
    /// with most of its faces' area; the rest of its faces take the kept picture nearest theirs in colour. Null when the
    /// kept pictures cover less than two thirds of it (it would not look itself).</summary>
    private SceneryPiece? Reduced(SceneryPiece p, int keep)
    {
        if (Own(p) || p.Pictures.Count <= keep) return null;
        var area = new Dictionary<int, double>();
        foreach (var f in p.Faces) area[f.Picture] = area.GetValueOrDefault(f.Picture) + SceneryCutter.Area(f.Corners);
        double total = area.Values.Sum();
        var have = area.Keys.Where(Pictures.Contains).ToHashSet();
        var kept = have.Concat(area.Keys.Where(t => !have.Contains(t)).OrderByDescending(t => area[t]).ThenBy(t => t).Take(keep)).ToHashSet();
        if (total <= 0 || kept.Sum(t => area[t]) < 0.66 * total) return null;
        string id = $"{p.Id}~{keep}";
        if (_made.TryGetValue(id, out var known)) return known;
        int Nearest(int t)
        {
            var c = Library.Pictures[t].Average;
            return kept.OrderBy(k => Math.Pow(Library.Pictures[k].Average.R - c.R, 2) + Math.Pow(Library.Pictures[k].Average.G - c.G, 2) + Math.Pow(Library.Pictures[k].Average.B - c.B, 2)).ThenBy(k => k).First();
        }
        var map = area.Keys.ToDictionary(t => t, t => kept.Contains(t) ? t : Nearest(t));
        var made = p with { Id = id, Faces = [.. p.Faces.Select(f => f with { Picture = map[f.Picture] })] };
        return _made[id] = made;
    }

    /// <summary>A piece by its id (one of the library's, or one painted with fewer pictures).</summary>
    public SceneryPiece? Piece(string id) => _made.TryGetValue(id, out var made) ? made : Library.Pieces.FirstOrDefault(p => p.Id == id)
        ?? Houses.Concat(Towers).Concat(Landmarks).Concat(Small).FirstOrDefault(p => p.Id == id) ?? (Doorway?.Piece.Id == id ? Doorway.Piece : null)
        ?? Doorways.FirstOrDefault(d => d.Fit.Piece.Id == id).Fit?.Piece;

    /// <summary>The games' own pieces standing in the level, by what they are and their game ("house (Spyro 2)").</summary>
    public Dictionary<string, int> RealCounts() => Used.Select(u => (Piece: Piece(u.Key), Count: u.Value)).Where(x => x.Piece != null)
        .GroupBy(x => $"{SceneryLibrary.Name(x.Piece!.Kind)} ({SceneryLibrary.GameName(x.Piece.Game)})").OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(x => x.Count));

    /// <summary>What was made here: buildings where none of the games' own fitted, trees and rocks.</summary>
    public Dictionary<string, int> MadeCounts()
    {
        var made = new Dictionary<string, int>(Made, StringComparer.Ordinal);
        if (AllMadeTrees > 0) made["tree"] = AllMadeTrees;
        if (AllMadeRocks > 0) made["rock"] = AllMadeRocks;
        return made;
    }

    /// <summary>One more made building, and why.</summary>
    public void MadeOne(string what, string why)
    {
        Made[what] = Made.GetValueOrDefault(what) + 1;
        MadeWhy[why] = MadeWhy.GetValueOrDefault(why) + 1;
    }

    /// <summary>The words for the level's report: what stands and where it comes from.</summary>
    public string? Describe()
    {
        if (Used.Count == 0 && Made.Count == 0) return null;
        var byPiece = Used.Select(u => (Piece: Piece(u.Key)!, Count: u.Value)).Where(x => x.Piece != null).ToList();
        var parts = byPiece.GroupBy(x => (x.Piece.LevelName, x.Piece.Game, x.Piece.Kind)).OrderByDescending(g => g.Sum(x => x.Count)).ThenBy(g => g.Key.LevelName, StringComparer.Ordinal)
            .Select(g => $"{g.Sum(x => x.Count)} {(g.Sum(x => x.Count) == 1 ? SceneryLibrary.Name(g.Key.Kind) : Plural(SceneryLibrary.Name(g.Key.Kind)))} of {g.Key.LevelName} ({SceneryLibrary.GameName(g.Key.Game)})");
        string made = MadeTrees + MadeRocks == 0 ? "" : $" Made {(MadeTrees > 0 ? $"{MadeTrees} {(MadeTrees == 1 ? "tree" : "trees")}" : "")}{(MadeTrees > 0 && MadeRocks > 0 ? " and " : "")}{(MadeRocks > 0 ? $"{MadeRocks} {(MadeRocks == 1 ? "rock" : "rocks")}" : "")} where the games' own ran out (no room, faces or pictures for more).";
        string built = Made.Count == 0 ? "" : $" Made {string.Join(", ", Made.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => $"{m.Value} {(m.Value == 1 ? m.Key : Plural(m.Key))}"))} where none of the games' own fitted ({string.Join(", ", MadeWhy.OrderByDescending(m => m.Value).Select(m => m.Key))}).";
        string repainted = Repainted == 0 ? "" : $" {(Repainted == 1 ? "One of them is" : $"{Repainted} of them are")} painted with the level's own textures, as {(Repainted == 1 ? "its own" : "theirs")} would clash with them.";
        return (byPiece.Count > 0 ? "The games' own scenery stands in it: " + string.Join(", ", parts) + "." : "") + repainted + made + built;
    }

    private static string Plural(string name) => name switch { "bush" => "bushes", "dead tree" => "dead trees", "crystal" => "crystals", "landmark" => "landmarks", _ => name + "s" };
}

internal static partial class SpyroStructures
{
    /// <summary>A piece of the games' own stood at (x, y) on <paramref name="ground"/> (its foot sunk
    /// <paramref name="sink"/> into it), turned by <paramref name="angle"/>: its faces as its level has them, its pictures named
    /// by the library (<see cref="TerrainPiece.Scenery"/>), solid where Spyro bumps into it in its own game.</summary>
    public static IEnumerable<TerrainPiece> PlaceReal(SceneryPiece piece, double x, double y, double ground, double angle, double sink, string group,
        LevelRandom? variation = null, Func<double, double, double>? land = null)
    {
        double c = SpyroPlanner.Cos(angle), s = SpyroPlanner.Sin(angle);
        bool rock = piece.Kind == SceneryKind.Rock, boulder = piece.Id.Contains(SceneryPalette.BoulderMark, StringComparison.Ordinal);
        // A repeated tall stack reads like a row of towers. Give each a shoulder and
        // an uneven, narrower summit. Keep the footprint, topology and collision mesh
        // together. Never enlarge a piece beyond the space already tested for it.
        bool shape = rock && piece.Height >= 180 && variation != null;
        double height = shape ? 0.60 + 0.40 * variation!.NextDouble() : 1;
        double taper = shape ? 0.22 + 0.38 * variation!.NextDouble() : 0;
        double slope = shape ? (variation!.NextDouble() - 0.5) * 0.28 : 0;
        Vector3f Position(Vector3f v)
        {
            double u = shape ? Math.Clamp(v.Z / piece.Height, 0, 1) : 0;
            double size = 1 - taper * u * u;
            if (!shape) return new((float)Math.Round(x + v.X * c - v.Y * s), (float)Math.Round(y + v.X * s + v.Y * c),
                (float)Math.Round(ground - sink + v.Z));
            double z = Math.Clamp(v.Z * height + slope * u * v.X, 0, piece.Height);
            return new((float)Math.Round(x + (v.X * c - v.Y * s) * size),
                (float)Math.Round(y + (v.X * s + v.Y * c) * size), (float)Math.Round(ground - sink + z));
        }
        if (shape && piece.Faces.Any(f => Degenerate(f.Corners.Select(Position).ToArray()))) shape = false;
        foreach (var f in piece.Faces)
        {
            var corners = f.Corners.Select(Position).ToArray();
            // (A boulder's lowest corners go well into the ground where each of them is, on a slope too: the land as laid is a little lower here and there than as planned.)
            if (boulder && land != null)
                for (int k = 0; k < corners.Length; k++)
                    if (f.Corners[k].Z <= 0.12 * piece.Height) corners[k] = corners[k] with { Z = (float)Math.Round(Math.Min(corners[k].Z, land(corners[k].X, corners[k].Y) - sink - 16)) };
            if (corners.Distinct().Count() != corners.Length) continue;
            if (Degenerate(corners)) continue;
            // (A face painted with one of the level's own textures (SceneryPalette.Repaint): that surface, lit as it was.)
            if (f.Picture < 0)
                yield return new TerrainPiece(corners, (SurfaceRole)(-1 - f.Picture), [.. f.Paint.Select(p => p.R / 255.0)], null, TerrainPlan.None, true)
                { TwoSided = f.TwoSided, FrontReversed = f.FrontReversed, Collides = f.Solid, Group = group, Natural = rock, Tower = piece.Kind == SceneryKind.Tower, Boulder = boulder };
            else
                yield return new TerrainPiece(corners, SurfaceRole.Brick, [.. corners.Select(_ => 0.5)], null, TerrainPlan.None, true)
                { Scenery = f.Picture, Paint = f.Paint, TwoSided = f.TwoSided, FrontReversed = f.FrontReversed, Collides = f.Solid, Group = group, Natural = rock, Tower = piece.Kind == SceneryKind.Tower, Boulder = boulder };
        }
    }

    internal static bool Degenerate(Vector3f[] c)
    {
        static bool Flat(Vector3f a, Vector3f b, Vector3f d)
        {
            double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = d.X - a.X, vy = d.Y - a.Y, vz = d.Z - a.Z;
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            return x * x + y * y + z * z < 4;
        }
        return Flat(c[0], c[1], c[2]) || c.Length == 4 && Flat(c[0], c[2], c[3]);
    }
}
