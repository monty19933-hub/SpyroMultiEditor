using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The games' own pieces a level stands (<see cref="SceneryLibrary"/>): chosen once per level by its look, from
/// the games <see cref="RandomLevelOptions.SceneryFrom"/> allows, within the pictures the level has room for; trees for its
/// groves, rocks and crystals for its rock places.</summary>
internal sealed class SceneryPalette
{
    public required SceneryLibrary Library { get; init; }
    public List<SceneryPiece> Trees { get; } = [];
    public List<SceneryPiece> Rocks { get; } = [];
    /// <summary>The library's pictures the chosen pieces need.</summary>
    public HashSet<int> Pictures { get; } = [];
    public List<string> Notes { get; } = [];
    /// <summary>How many of each piece stand in the level, by id.</summary>
    public Dictionary<string, int> Used { get; } = new(StringComparer.Ordinal);
    /// <summary>Trees and rocks made here because the games' own ran out (no room, faces or pictures for more).</summary>
    public int MadeTrees { get; set; }
    public int MadeRocks { get; set; }
    /// <summary>The look has pieces of the games' own, but the level has no room for their pictures.</summary>
    public bool Starved { get; private set; }

    /// <summary>Most pictures the games' pieces may add to a level (a level that must use fewer textures gets fewer:
    /// <paramref name="textureBudget"/> is the generator's, 24 as a rule).</summary>
    public static int PictureBudget(int textureBudget, SceneryGame game) => game == SceneryGame.Spyro2 ? MaxPictures : Math.Clamp(textureBudget - 16, 0, MaxPictures);
    public const int MaxPictures = 8, MaxTrees = 5, MaxRocks = 4, MaxPieceFaces = 90;
    public const float MaxTreeRadius = 300, MaxTreeHeight = 700, MaxRockRadius = 260;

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

    /// <summary>The level's pieces, or null when the library gives none. <paramref name="spyro2Pictures"/>: a Spyro the Dragon
    /// level can carry Spyro 2's pictures (texture slots were given for them).</summary>
    public static SceneryPalette? Choose(SceneryLibrary? library, string theme, RandomLevelOptions options, bool spyro2Pictures, int textureBudget, LevelRandom rnd)
    {
        if (library == null || library.Pieces.Count == 0) return null;
        var look = LookOf(theme);
        var home = options.ForGame;
        var from = options.SceneryFrom;
        var palette = new SceneryPalette { Library = library };
        int budget = PictureBudget(textureBudget, home);
        bool Own(SceneryPiece p) => home == SceneryGame.Spyro2 && p.Game == SceneryGame.Spyro2 && string.Equals(p.Level, options.HostLevel, StringComparison.OrdinalIgnoreCase);
        // A Spyro 2 picture that is not the level's own is brought from its file in the library.
        bool Files(SceneryPiece p) => p.Game == SceneryGame.SpyroTheDragon || Own(p) || p.Pictures.All(t => library.PicturePath(library.Pictures[t]) is { } f && File.Exists(f));
        bool Allowed(SceneryPiece p) => p.Reviewed && p.Look.HasFlag(look) && p.Faces.Count <= MaxPieceFaces && (p.Game == home || from != SceneryFrom.ThisGame)
            && (p.Game == SceneryGame.SpyroTheDragon || home == SceneryGame.Spyro2 || spyro2Pictures) && Files(p);
        // What a piece costs: the pictures it needs that the palette has not got (a Spyro 2 level's own pieces need none).
        int Cost(SceneryPiece p) => Own(p) ? 0 : p.Pictures.Count(t => !palette.Pictures.Contains(t));
        // Both games asked for: a game none of whose pieces is chosen yet comes first (so both are mixed in).
        double Weight(SceneryPiece p) => (p.Game == home ? 1 : from == SceneryFrom.BothGames ? 1 : 0.5)
            * (p.Game == SceneryGame.SpyroTheDragon && p.Level == theme || p.Game == SceneryGame.Spyro2 && string.Equals(p.Level, options.HostLevel, StringComparison.OrdinalIgnoreCase) ? 2 : 1)
            * (from == SceneryFrom.BothGames && !palette.Trees.Concat(palette.Rocks).Any(q => q.Game == p.Game) ? 4 : 1);
        void Fill(List<SceneryPiece> into, IEnumerable<SceneryPiece> candidates, int most)
        {
            // In a weighted random order (the seed's), each piece whose pictures still fit; a piece sharing the pictures of
            // one already chosen (another of its level's trees) comes almost free.
            var left = candidates.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
            while (into.Count < most && left.Count > 0)
            {
                var fits = left.Where(p => palette.Pictures.Count + Cost(p) <= budget).ToList();
                if (fits.Count == 0) break;
                var cheap = fits.Where(p => Cost(p) == 0).ToList();
                var pick = cheap.Count > 0 && into.Count > 0 && rnd.Chance(0.7) ? rnd.Pick(cheap) : rnd.Pick<SceneryPiece>([.. fits.Select(p => (p, Weight(p)))]);
                into.Add(pick); left.Remove(pick);
                if (!Own(pick)) palette.Pictures.UnionWith(pick.Pictures);
            }
        }
        var trees = library.Pieces.Where(p => Allowed(p) && TreeKinds(look).Contains(p.Kind) && p.Radius <= MaxTreeRadius && p.Height <= MaxTreeHeight).ToList();
        var rocks = library.Pieces.Where(p => Allowed(p) && RockKinds(look).Contains(p.Kind) && p.Radius <= MaxRockRadius).ToList();
        // A grove looks best of one level's trees: the first tree's level's trees first.
        Fill(palette.Trees, trees, MaxTrees);
        Fill(palette.Rocks, rocks, MaxRocks);
        if (home == SceneryGame.SpyroTheDragon && !spyro2Pictures && from != SceneryFrom.ThisGame
            && library.Pieces.Any(p => p.Reviewed && p.Game == SceneryGame.Spyro2 && p.Look.HasFlag(look)))
            palette.Notes.Add("Spyro 2's trees and rocks need texture slots of the original disc to carry their pictures; none were given, so only Spyro the Dragon's own were used.");
        if ((trees.Count > 0 || rocks.Count > 0) && palette.Trees.Count + palette.Rocks.Count == 0)
        {
            palette.Starved = true;
            palette.Notes.Add("The level has no room for more textures, so its trees and rocks are made ones.");
        }
        return palette.Trees.Count + palette.Rocks.Count > 0 || palette.Starved ? palette : null;
    }

    /// <summary>The words for the level's report: what stands and where it comes from.</summary>
    public string? Describe()
    {
        if (Used.Count == 0) return null;
        var byPiece = Used.Select(u => (Piece: Library.Pieces.First(p => p.Id == u.Key), Count: u.Value)).ToList();
        string Game(SceneryGame g) => g == SceneryGame.Spyro2 ? "Spyro 2" : "Spyro the Dragon";
        var parts = byPiece.GroupBy(x => (x.Piece.LevelName, x.Piece.Game, x.Piece.Kind)).OrderByDescending(g => g.Sum(x => x.Count)).ThenBy(g => g.Key.LevelName, StringComparer.Ordinal)
            .Select(g => $"{g.Sum(x => x.Count)} {(g.Sum(x => x.Count) == 1 ? SceneryLibrary.Name(g.Key.Kind) : Plural(SceneryLibrary.Name(g.Key.Kind)))} of {g.Key.LevelName} ({Game(g.Key.Game)})");
        string made = MadeTrees + MadeRocks == 0 ? "" : $" Made {(MadeTrees > 0 ? $"{MadeTrees} {(MadeTrees == 1 ? "tree" : "trees")}" : "")}{(MadeTrees > 0 && MadeRocks > 0 ? " and " : "")}{(MadeRocks > 0 ? $"{MadeRocks} {(MadeRocks == 1 ? "rock" : "rocks")}" : "")} where the games' own ran out (no room, faces or pictures for more).";
        return "The games' own scenery stands in it: " + string.Join(", ", parts) + "." + made;
    }

    private static string Plural(string name) => name switch { "bush" => "bushes", "dead tree" => "dead trees", "crystal" => "crystals", _ => name + "s" };
}

internal static partial class SpyroStructures
{
    /// <summary>A piece of the games' own stood at (x, y) on <paramref name="ground"/> (its foot sunk
    /// <paramref name="sink"/> into it), turned by <paramref name="angle"/>: its faces as its level has them, its pictures named
    /// by the library (<see cref="TerrainPiece.Scenery"/>), solid where Spyro bumps into it in its own game.</summary>
    public static IEnumerable<TerrainPiece> PlaceReal(SceneryPiece piece, double x, double y, double ground, double angle, double sink, string group)
    {
        double c = SpyroPlanner.Cos(angle), s = SpyroPlanner.Sin(angle);
        foreach (var f in piece.Faces)
        {
            var corners = f.Corners.Select(v => new Vector3f((float)Math.Round(x + v.X * c - v.Y * s), (float)Math.Round(y + v.X * s + v.Y * c), (float)Math.Round(ground - sink + v.Z))).ToArray();
            if (corners.Distinct().Count() != corners.Length) continue;
            if (Degenerate(corners)) continue;
            yield return new TerrainPiece(corners, SurfaceRole.Brick, [.. corners.Select(_ => 0.5)], null, TerrainPlan.None, true)
            { Scenery = f.Picture, Paint = f.Paint, TwoSided = f.TwoSided, FrontReversed = f.FrontReversed, Collides = f.Solid, Group = group };
        }
    }

    private static bool Degenerate(Vector3f[] c)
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
