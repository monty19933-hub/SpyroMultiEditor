using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>What grows and lies on the land: trees after the game's own (Stone Hill's bushy trees, tiered pines, round
/// crowns: about twenty faces each), boulders at the feet of the banks, rock spires where nothing grows. Made here in the look's own ground and
/// rock, so every look has them (most of the game's levels have no free-standing trees to lift). They stand the way the
/// game sets its scenery: trees in twos and threes along the inside of a room's edge and up on the hills round the
/// level, never on a way through; boulders in the corners at the walls' feet.</summary>
internal static partial class SpyroStructures
{
    /// <summary>Looks whose ground nothing green grows on (sand, rock, metal): they get spires and boulders, no trees.</summary>
    private static readonly HashSet<string> Barren = new(StringComparer.OrdinalIgnoreCase) { "peacekeepers", "drycanyon", "clifftown", "twilightharbor" };

    /// <summary>Most faces of made scenery in a level (a small level has fewer: by its ground).</summary>
    public const int SceneryFaces = 860;

    /// <summary>The kinds of tree made here, after the game's own: Stone Hill's bushy trees (a crown flaring out to the
    /// ground and tapering up, no trunk to see), pines in drooping tiers on a short trunk (icy and high places), and round
    /// crowns on a bent trunk (meadows, bogs, dusk).</summary>
    public enum TreeKind { Bush, Pine, Round }

    /// <summary>A ring of a lathed shape: its height, its radius (0: a point), its light, and how far it leans.</summary>
    private readonly record struct Band(double Z, double R, double Light, double Dx = 0, double Dy = 0);

    /// <summary>Faces between rings stacked upward (quads, triangles to a point), each corner a little in or out
    /// (<paramref name="jitter"/>, by ring and side) so no two trees are alike; lit from one side.</summary>
    private static IEnumerable<TerrainPiece> Lathe(double cx, double cy, double turn, int sides, IReadOnlyList<Band> rings, double[,]? jitter, SurfaceRole role, bool collides, double tint)
    {
        var ring = Ring(sides, turn);
        Vector3f P(int b, int k)
        {
            var band = rings[b]; int s = k % sides;
            double r = band.R * (jitter?[b, s] ?? 1);
            return new((float)Math.Round(cx + band.Dx + ring[s].X * r), (float)Math.Round(cy + band.Dy + ring[s].Y * r), (float)Math.Round(band.Z));
        }
        for (int b = 0; b + 1 < rings.Count; b++)
        {
            var low = rings[b]; var high = rings[b + 1];
            for (int k = 0; k < sides; k++)
            {
                double side = (0.74 + 0.26 * ring[k].X) * tint;
                TerrainPiece? face = high.R <= 0.01
                    ? TerrainMesher.Clean([P(b + 1, k), P(b, k), P(b, k + 1)], role, [high.Light * side, low.Light * side, low.Light * side], null, TerrainPlan.None, true)
                    : TerrainMesher.Clean([P(b + 1, k + 1), P(b + 1, k), P(b, k), P(b, k + 1)], role, [high.Light * side, high.Light * side, low.Light * side, low.Light * side], null, TerrainPlan.None, true);
                if (face != null) yield return collides ? face : face with { Collides = false };
            }
        }
    }

    private static double[,] Jitter(LevelRandom rnd, int bands, int sides, double amount)
    {
        var j = new double[bands, sides];
        for (int b = 0; b < bands; b++) for (int k = 0; k < sides; k++) j[b, k] = 1 + Range(rnd, -amount, amount);
        return j;
    }

    /// <summary>A tree of a kind, standing on <paramref name="foot"/>: its crown in leaves (pines in needles), its trunk in
    /// bark (<see cref="LevelThemes"/> gives each look the game's leafiest pictures); leaning a little, a little lighter or darker than the
    /// next one.</summary>
    public static IEnumerable<TerrainPiece> MakeTree(TreeKind kind, double cx, double cy, double foot, double height, double radius, double turn, LevelRandom rnd)
    {
        // Each one a little lighter or darker than the next; shaded underneath, lit on top.
        double tint = Range(rnd, 0.92, 1.06), angle = Range(rnd, 0, 6.2832), lean = Range(rnd, 0, 0.12) * radius;
        double lx = SpyroPlanner.Cos(angle) * lean, ly = SpyroPlanner.Sin(angle) * lean;
        switch (kind)
        {
            case TreeKind.Bush:
            {
                // Stone Hill's: a skirt flaring to the ground, a tapering crown, a blunt top; solid like a rock.
                Band[] bands =
                [
                    new(foot - 6, radius * 1.15, 0.52), new(foot + height * 0.2, radius * 0.66, 0.72, lx * 0.3, ly * 0.3),
                    new(foot + height * 0.82, radius * 0.46, 0.94, lx, ly), new(foot + height, 0, 1.0, lx * 1.1, ly * 1.1),
                ];
                foreach (var f in Lathe(cx, cy, turn, 6, bands, Jitter(rnd, bands.Length, 6, 0.14), SurfaceRole.Leaves, true, tint)) yield return f;
                break;
            }
            case TreeKind.Pine:
            {
                foreach (var f in Trunk(cx, cy, foot, foot + height * 0.3, radius * 0.16, turn, 0, 0)) yield return f;
                // Three drooping tiers, each narrower, the last to a point.
                double droop = height * 0.08;
                Band[] tier1 = [new(foot + height * 0.16 - droop, radius * 1.08, 0.5), new(foot + height * 0.42, radius * 0.3, 0.9, lx * 0.4, ly * 0.4)];
                Band[] tier2 = [new(foot + height * 0.38 - droop, radius * 0.8, 0.56, lx * 0.4, ly * 0.4), new(foot + height * 0.66, radius * 0.24, 0.95, lx * 0.7, ly * 0.7)];
                Band[] tier3 = [new(foot + height * 0.6 - droop, radius * 0.56, 0.62, lx * 0.7, ly * 0.7), new(foot + height, 0, 1.0, lx, ly)];
                foreach (var tier in new[] { tier1, tier2, tier3 })
                    foreach (var f in Lathe(cx, cy, turn, 6, tier, Jitter(rnd, 2, 6, 0.1), SurfaceRole.Needles, false, tint)) yield return f;
                break;
            }
            default:
            {
                // A round crown, lumpy, on a trunk that bends towards where the crown leans.
                double crown = foot + height * 0.28;
                foreach (var f in Trunk(cx, cy, foot, crown + height * 0.1, radius * 0.27, turn, lx * 0.8, ly * 0.8)) yield return f;
                Band[] bands =
                [
                    new(crown, radius * 0.58, 0.5, lx * 0.8, ly * 0.8), new(crown + height * 0.22, radius * 1.05, 0.76, lx, ly),
                    new(crown + height * 0.5, radius * 0.8, 0.94, lx, ly), new(foot + height, radius * 0.22, 1.0, lx, ly),
                ];
                foreach (var f in Lathe(cx, cy, turn, 6, bands, Jitter(rnd, bands.Length, 6, 0.18), SurfaceRole.Leaves, false, tint)) yield return f;
                // The crown's top, closed.
                foreach (var f in Lathe(cx, cy, turn, 6, [bands[^1], new(foot + height * 1.03, 0, 1.0, lx, ly)], null, SurfaceRole.Leaves, false, tint)) yield return f;
                break;
            }
        }
    }

    /// <summary>A trunk: three faces, wider at the foot, its top moved by (dx, dy) so it bends under its crown; the only
    /// part of a pine or a round tree Spyro bumps into.</summary>
    private static IEnumerable<TerrainPiece> Trunk(double cx, double cy, double foot, double top, double radius, double turn, double dx, double dy)
    {
        var stem = Ring(3, turn);
        Vector3f T(int k, double r, double z, double ox, double oy) => new((float)Math.Round(cx + ox + stem[k % 3].X * r), (float)Math.Round(cy + oy + stem[k % 3].Y * r), (float)Math.Round(z));
        for (int k = 0; k < 3; k++)
        {
            double side = 0.7 + 0.3 * stem[k].X;
            var bark = TerrainMesher.Clean([T(k + 1, radius * 0.7, top, dx, dy), T(k, radius * 0.7, top, dx, dy), T(k, radius, foot - 8, 0, 0), T(k + 1, radius, foot - 8, 0, 0)], SurfaceRole.Bark,
                [0.5 * side, 0.5 * side, 0.64 * side, 0.64 * side], null, TerrainPlan.None, true);
            if (bark != null) yield return bark;
        }
    }

    /// <summary>A boulder (or, tall and narrow, a rock spire): an uneven ring of faces leaning in to a small top.</summary>
    public static IEnumerable<TerrainPiece> Boulder(double cx, double cy, double foot, double height, double radius, double turn, LevelRandom rnd, SurfaceRole role, int sides = 5)
    {
        var ring = Ring(sides, turn);
        var low = new double[sides]; var high = new double[sides];
        for (int k = 0; k < sides; k++) { low[k] = radius * Range(rnd, 0.8, 1.15); high[k] = radius * Range(rnd, 0.3, 0.55); }
        double lean = Range(rnd, -0.2, 0.2) * radius;
        Vector3f Low(int k) => new((float)Math.Round(cx + ring[k % sides].X * low[k % sides]), (float)Math.Round(cy + ring[k % sides].Y * low[k % sides]), (float)Math.Round(foot - 10));
        Vector3f High(int k) => new((float)Math.Round(cx + lean + ring[k % sides].X * high[k % sides]), (float)Math.Round(cy + ring[k % sides].Y * high[k % sides]), (float)Math.Round(foot + height * (0.86 + 0.14 * ring[k % sides].Y)));
        var top = new Vector3f((float)Math.Round(cx + lean), (float)Math.Round(cy), (float)Math.Round(foot + height * 1.06));
        for (int k = 0; k < sides; k++)
        {
            double side = 0.72 + 0.28 * ring[k].X;
            var face = TerrainMesher.Clean([High(k + 1), High(k), Low(k), Low(k + 1)], role, [0.7 * side, 0.7 * side, 0.3 * side, 0.3 * side], null, TerrainPlan.None, true);
            if (face != null) yield return face;
            var cap = TerrainMesher.Clean([top, High(k), High(k + 1)], role, [0.9 * side, 0.75 * side, 0.75 * side], null, TerrainPlan.None, true);
            if (cap != null) yield return cap;
        }
    }

    private static (double X, double Y)[] Ring(int sides, double turn)
    {
        var ring = new (double X, double Y)[sides];
        for (int k = 0; k < sides; k++)
        {
            double a = turn + 2 * 3.14159265358979 * (k + 0.5) / sides;
            ring[k] = (SpyroPlanner.Cos(a), SpyroPlanner.Sin(a));
        }
        return ring;
    }

    /// <summary>Trees and rocks for the whole level, where there is room for them (<paramref name="placed"/>: what
    /// already stands, with its clearance). The game stands its trees in twos and threes just inside a field's edge, a
    /// few out in a big field, and more up on the hills round it; its boulders lie at the walls' feet. With
    /// <paramref name="real"/> (the games' own pieces chosen for the level) those stand first, made ones only where they
    /// run out.</summary>
    private static void Scenery(PlannedLevel L, LevelStyle style, string? look, LevelRandom rnd, List<TerrainPiece> pieces, List<(double X, double Y, double R)> placed, SceneryPalette? real = null)
    {
        var plan = L.Plan;
        if (style == LevelStyle.Caverns) return;
        bool free = plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky, castle = style == LevelStyle.Castle;
        // Trees are made of the look's second ground: they grow where that is green (or snow), not where it is sand,
        // stone or metal.
        bool trees = !castle && (look == null || !Barren.Contains(look)), snowy = look is "icecavern" or "wizardpeak";
        // (A bog's second ground is bare earth: its first is the green one.)
        if (trees && look != null && LevelThemes.All.FirstOrDefault(t => t.Key == look) is { } own && (LevelPaint.On ? own : LevelThemes.Before(own)) is var theme
            && (LevelPaint.On && look == "mistybog" && theme.Textures.TryGetValue(SurfaceRole.Ground, out var leaf) || theme.Textures.TryGetValue(SurfaceRole.GroundAlt, out leaf) || theme.Textures.TryGetValue(SurfaceRole.Ground, out leaf))
            && LevelDna.Average(leaf.Level, leaf.Id) is { } hue)
        {
            bool green = hue.G > hue.R * 1.1 && hue.G > hue.B * 1.1, snow = Math.Min(hue.R, Math.Min(hue.G, hue.B)) >= 140 && hue.B >= hue.R;
            trees = green || snow;
            snowy = snow;
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "scenery") Console.Error.WriteLine($"scenery: {look} second ground {hue.R},{hue.G},{hue.B}: {(trees ? "trees" : "no trees")}");
        }
        var rock = plan.Kind == EnclosureKind.Cliff && !castle ? SurfaceRole.Cliff : SurfaceRole.Rock;
        int faces = 0, treeCount = 0, rockCount = 0;
        // The games' own trees grow where the look grows them (a desert's palms too), never in a castle's yards.
        bool realTrees = real is { Trees.Count: > 0 } && !castle, realRocks = real is { Rocks.Count: > 0 };
        bool madeTrees = trees;
        trees = trees || realTrees;
        var named = new Dictionary<string, int>(StringComparer.Ordinal);
        string Name(string what) => $"{what} {(named[what] = named.GetValueOrDefault(what) + 1)}";
        bool debug = Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "scenery";
        // What was stood on a room's floor (clear of the paths as first laid, TerrainPlan.KeepClear): its group, where, how
        // far clear it keeps, what it is (as counted) and the games' piece it is (null: made).
        var stood = new List<(string Group, double X, double Y, double Clear, string What, string? Piece, bool Tree, bool Made)>();
        int firstPiece = pieces.Count;
        var areaOf = new Dictionary<int, PlannedArea>();
        foreach (var a in L.Areas) if (a.Zone != null) areaOf.TryAdd(a.Zone.Id, a);
        // (Since 2026-11-28 a clump's trees or rocks stand close, their crowns touching, as the games' own do: what was
        // stood from index `clump` on is the clump being stood.)
        bool on = TrueSpyro.On, feel = LevelFeel.On;
        int clump = int.MaxValue;
        bool Room(double x, double y, double r)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                var p = placed[i];
                double need = i >= clump ? (p.R + r) * 0.72 : p.R + r + 40;
                if ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < need * need) return false;
            }
            return true;
        }
        // On a room's own open floor, clear of what is laid on it (paths, ledges, pools, houses), of where Spyro arrives
        // and of the ways through the room. The room it is in, or null.
        PlannedArea? OnFloor(double x, double y, double clear)
        {
            int zone = plan.ZoneAt(x, y);
            if (zone < 0 || !areaOf.TryGetValue(zone, out var a) || a.Zone.Kind != "room" || a.Zone.Roof > 0 || a.Want == "cut") return null;
            if (plan.Zones.Any(z => z.Kind != "room" && z.Sdf(x, y, plan.Noise) < clear + 70)) return null;
            if (plan.KeepClear.Any(d => d.Sdf(x, y, plan.Noise) < clear + 30)) return null;
            if ((x - L.Start.X) * (x - L.Start.X) + (y - L.Start.Y) * (y - L.Start.Y) < 380 * 380) return null;
            // (Since 2026-11-28 nor in Spyro's first view: from his camera behind him to well ahead of him.)
            if (on && StartView(x, y) < clear + 200) return null;
            return SpyroPlanner.OnWay(L, a, x, y, clear + 90) ? null : a;
        }
        // How far a point is from the line Spyro first looks along (his camera 330 behind him to 800 ahead of him).
        double StartView(double x, double y)
        {
            double fx = L.Facing.X - L.Start.X, fy = L.Facing.Y - L.Start.Y, fl = Math.Sqrt(fx * fx + fy * fy);
            if (fl < 1) return Math.Sqrt((x - L.Start.X) * (x - L.Start.X) + (y - L.Start.Y) * (y - L.Start.Y));
            fx /= fl; fy /= fl;
            double t = Math.Clamp((x - L.Start.X) * fx + (y - L.Start.Y) * fy, -330, 800);
            double px = L.Start.X + fx * t, py = L.Start.Y + fy * t;
            return Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
        }
        // Every place of the land on a grid, with how far inside its edge (negative) or out on the hills round it.
        double x0 = L.Areas.Min(a => a.X - a.R) - 500, x1 = L.Areas.Max(a => a.X + a.R) + 500, y0 = L.Areas.Min(a => a.Y - a.R) - 500, y1 = L.Areas.Max(a => a.Y + a.R) + 500;
        double hillFrom = plan.Kind == EnclosureKind.Cliff ? plan.CapWidth * 0.35 : plan.BankWidth * 0.45, hillTo = plan.Kind == EnclosureKind.Cliff ? plan.CapWidth * 0.95 : plan.BankWidth + plan.CapWidth * 0.6;
        var edge = new List<(double X, double Y)>(); var open = new List<(double X, double Y)>(); var hill = new List<(double X, double Y)>(); var foot = new List<(double X, double Y)>();
        const double step = 64;
        for (double gy = y0; gy <= y1; gy += step)
            for (double gx = x0; gx <= x1; gx += step)
            {
                double x = gx + Range(rnd, -22, 22), y = gy + Range(rnd, -22, 22), land = plan.Land(x, y);
                if (land > 0) { if (!free && land >= hillFrom && land <= hillTo) hill.Add((x, y)); continue; }
                if (land > -64) continue;
                if (land > -140) foot.Add((x, y));
                if (land > -110) continue;
                (land > -330 ? edge : open).Add((x, y));
            }
        rnd.Shuffle(edge); rnd.Shuffle(open); rnd.Shuffle(hill); rnd.Shuffle(foot);
        // The games stand their clumps in the corners of a floor, where its edge turns round them: the places with the
        // most land's edge round them first (the shuffled order kept among equals).
        if (on)
        {
            int Corner((double X, double Y) p)
            {
                int n = 0;
                for (int k = 0; k < 12; k++) if (plan.Land(p.X + SpyroPlanner.Cos(k * 0.5236) * 400, p.Y + SpyroPlanner.Sin(k * 0.5236) * 400) > 0) n++;
                return n;
            }
            edge = [.. edge.Select((p, i) => (p, i, c: Math.Min(Corner(p), 7))).OrderByDescending(t => t.c).ThenBy(t => t.i).Select(t => t.p)];
            foot = [.. foot.Select((p, i) => (p, i, c: Math.Min(Corner(p), 7))).OrderByDescending(t => t.c).ThenBy(t => t.i).Select(t => t.p)];
        }
        // A small level has less of it than a big one (as it has less of everything).
        int most = (int)Math.Clamp((edge.Count + open.Count) * 0.31, 140, SceneryFaces);
        // (Islands have little land and no walls to look at: what stands on them is most of the view.)
        bool islands = LevelPaint.On && style is LevelStyle.Islands or LevelStyle.SkyIslands;
        if (islands) most = (int)Math.Clamp((edge.Count + open.Count) * 0.62, 280, SceneryFaces);
        var groups = new List<(double X, double Y)>();
        bool Apart(double x, double y, double d) => groups.All(g => (g.X - x) * (g.X - x) + (g.Y - y) * (g.Y - y) >= d * d);
        // Which trees: pines where the ground is snow or the look is high and cold; round crowns in bogs and at dusk;
        // elsewhere mostly Stone Hill's bushy trees with some round ones and a few pines. A grove is mostly one kind.
        (TreeKind Kind, double Weight)[] kinds = snowy ? [(TreeKind.Pine, 0.85), (TreeKind.Bush, 0.15)]
            : look is "mistybog" or "darkhollow" or "darkpassage" or "hauntedtowers" ? [(TreeKind.Round, 0.6), (TreeKind.Bush, 0.25), (TreeKind.Pine, 0.15)]
            : [(TreeKind.Bush, 0.5), (TreeKind.Round, 0.3), (TreeKind.Pine, 0.2)];
        TreeKind grove = TreeKind.Bush;
        SceneryPiece? grovePiece = null;
        // Where a piece's foot meets the ground: the lowest ground under its trunk (it is sunk a little into it), or null
        // where the ground under it falls away too steeply to stand it.
        double? Foot(SceneryPiece piece, double x, double y, int layer)
        {
            double lo = double.MaxValue, hi = double.MinValue, r = Math.Max(16, piece.Trunk * 0.8);
            for (int k = 0; k <= 6; k++)
            {
                double px = k == 0 ? x : x + SpyroPlanner.Cos(k * 1.0472) * r, py = k == 0 ? y : y + SpyroPlanner.Sin(k * 1.0472) * r;
                double z = plan.Height(layer, px, py);
                lo = Math.Min(lo, z); hi = Math.Max(hi, z);
            }
            // On a bank the trunk may go into the slope on its uphill side (as the game's own trees do), not too far.
            return hi - lo > Math.Max(70, 0.3 * piece.Height) ? null : lo;
        }
        // One of the games' trees here, if one fits (room for its crown, faces left, ground under it).
        var misses = new Dictionary<string, int>(StringComparer.Ordinal);
        bool Miss(string why) { misses[why] = misses.GetValueOrDefault(why) + 1; return false; }
        double clearOf = 0;
        // (A clump's tree at a floor's edge may stand at the bank's foot too, since 2026-11-30.)
        bool footOfBank = false;
        bool Real(SceneryPiece piece, double x, double y, bool onHill, int budget)
        {
            if (faces + piece.Faces.Count > budget) return Miss("faces");
            // (On islands crowns may touch, as in the games' groves: beside a path and a rock nothing broad found room.)
            double crown = islands ? Math.Max(piece.Trunk, piece.Radius * 0.5) : piece.Radius * 0.85;
            if (!Room(x, y, crown)) return Miss("room");
            double? ground;
            if (onHill)
            {
                double land = plan.Land(x, y);
                if (plan.ZoneAt(x, y) >= 0 || land < (footOfBank ? 30 : hillFrom) || land > hillTo) return Miss("hill");
                // (A wall's top is narrow: nothing stands there whose foot would hang over its edge.)
                if (LevelPaint.On && plan.Kind == EnclosureKind.Cliff && (land < 0.8 * piece.Trunk || land > plan.CapWidth - 0.5 * piece.Trunk)) return Miss("edge");
                ground = Foot(piece, x, y, TerrainPlan.Enclosure);
            }
            else
            {
                // Paths and ways are kept clear of the trunk and the crown's lower half (the games' crowns overhang a little).
                // (On an island they hang out over the water: none of a bog's own trees found room else.)
                double clear = Math.Max(piece.Trunk, crown * (islands ? 0.3 : 0.55));
                if (OnFloor(x, y, clear) is not { } a) return Miss("floor");
                clearOf = clear;
                if (plan.Land(x, y) > -(piece.Trunk + (islands ? 34 : 60))) return Miss("edge");
                ground = Foot(piece, x, y, a.Zone.Id);
            }
            if (ground is not double g) return Miss("slope");
            double turn = Range(rnd, 0, 6.2832);
            string group = Name(piece.Name);
            if (!onHill) stood.Add((group, x, y, clearOf, piece.Name, piece.Id, true, false));
            var made = PlaceReal(piece, x, y, g, turn, 10, group).ToList();
            pieces.AddRange(made); faces += made.Count;
            real!.Used[piece.Id] = real.Used.GetValueOrDefault(piece.Id) + 1;
            placed.Add((x, y, crown));
            return true;
        }
        bool Tree(double x, double y, bool onHill, int budget)
        {
            if (realTrees)
            {
                var piece = grovePiece != null && rnd.Chance(0.8) ? grovePiece : rnd.Pick(real!.Trees);
                if (Real(piece, x, y, onHill, budget)) return true;
                // A smaller one of the level's trees, where that one is too broad (the next smaller one first).
                if (LevelPaint.On) return real!.Trees.Where(t => t.Radius < piece.Radius * 0.9).OrderByDescending(t => t.Radius).ThenBy(t => t.Id, StringComparer.Ordinal).Any(t => Real(t, x, y, onHill, budget));
                if (real!.Trees.Where(t => t.Radius < piece.Radius * 0.85).OrderBy(t => t.Radius).ThenBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault() is { } smaller && Real(smaller, x, y, onHill, budget)) return true;
                // No made trees among the games' own (a few broad trees of the game look better than many made ones
                // among them): made ones only when none of the look's own fit the level (below).
                return false;
            }
            var kind = rnd.Chance(0.8) ? grove : rnd.Pick<TreeKind>(kinds);
            double radius = Range(rnd, 56, 92) * (kind == TreeKind.Pine ? 0.82 : 1), ground;
            double height = radius * (kind switch { TreeKind.Bush => Range(rnd, 1.5, 2.0), TreeKind.Pine => Range(rnd, 2.7, 3.5), _ => Range(rnd, 2.1, 2.7) });
            if (!Room(x, y, radius)) return false;
            if (onHill)
            {
                double land = plan.Land(x, y);
                if (plan.ZoneAt(x, y) >= 0 || land < (footOfBank ? 30 : hillFrom) || land > hillTo) return false;
                ground = plan.Height(TerrainPlan.Enclosure, x, y);
            }
            else
            {
                if (OnFloor(x, y, radius) is not { } a || plan.Land(x, y) > -(radius + 36)) return false;
                ground = plan.Height(a.Zone.Id, x, y);
            }
            string treeGroup = real == null ? $"tree {treeCount + 1}" : Name("tree");
            if (!onHill) stood.Add((treeGroup, x, y, radius, "tree", null, true, realTrees));
            var made = MakeTree(kind, x, y, ground, height, radius, Range(rnd, 0, 6.2832), rnd).Select(p => p with { Group = treeGroup }).ToList();
            pieces.AddRange(made); faces += made.Count; treeCount++;
            if (realTrees) real!.MadeTrees++;
            if (real != null) real.AllMadeTrees++;
            placed.Add((x, y, radius));
            return true;
        }
        // A group: one tree and up to three more a few steps from it.
        void Grove(List<(double X, double Y)> from, int want, double apart, bool onHill, int budget)
        {
            int made = 0;
            foreach (var (x, y) in from)
            {
                if (made >= want || faces >= budget) break;
                grove = rnd.Pick<TreeKind>(kinds);
                if (realTrees) grovePiece = rnd.Pick(real!.Trees);
                if (!Apart(x, y, apart) || !Tree(x, y, onHill, budget)) continue;
                groups.Add((x, y)); made++;
                // (Since 2026-11-28: clumps of two to five, close together, as the games' own measure: a third alone, a
                // third in twos and threes, a third in fours and more.)
                if (on) clump = placed.Count - 1;
                int more = feel ? rnd.Pick<int>([(0, 1.0), (1, 2.2), (2, 2.6), (3, 2.4), (4, 1.6), (5, 0.8)])
                    : on ? rnd.Pick<int>([(0, 1.2), (1, 3.0), (2, 3.4), (3, 2.2), (4, 1.0)]) : rnd.Pick<int>([(0, 2.5), (1, 4.0), (2, 3.0), (3, 1.0)]);
                double px = x, py = y;
                if (feel)
                {
                    // (Since 2026-11-30 clumps of four and more as often as the games': each next tree a crown's width on
                    // from any of the clump's, tried many ways round; at a floor's edge one may stand up the bank behind.)
                    var members = new List<(double X, double Y)> { (x, y) };
                    for (int n = 0, tries = 0; n < more && tries < 64 && faces < budget; tries++)
                    {
                        var (bx, by) = members[rnd.Next(members.Count)];
                        // (Mostly along the floor's edge, as the games' clumps follow it, some in from it, a few any way.)
                        double gx = plan.Land(bx + 24, by) - plan.Land(bx - 24, by), gy = plan.Land(bx, by + 24) - plan.Land(bx, by - 24), way = rnd.NextDouble();
                        double at = gx * gx + gy * gy < 1e-6 || way >= 0.85 ? Range(rnd, 0, 6.2832)
                            : way < 0.6 ? Math.Atan2(gx, -gy) + (rnd.Chance(0.5) ? 0 : Math.PI) + Range(rnd, -0.45, 0.45)
                            : Math.Atan2(-gy, -gx) + Range(rnd, -0.6, 0.6);
                        double far = grovePiece != null ? grovePiece.Radius * Range(rnd, 1.1, 1.4) : Range(rnd, 100, 150);
                        double qx = bx + SpyroPlanner.Cos(at) * far, qy = by + SpyroPlanner.Sin(at) * far;
                        bool stoodHere = Tree(qx, qy, onHill, budget);
                        if (!stoodHere && !onHill && !(LevelPaint.On && plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky) && plan.Land(qx, qy) > 30) { footOfBank = true; stoodHere = Tree(qx, qy, true, budget); footOfBank = false; }
                        if (!stoodHere) continue;
                        members.Add((qx, qy)); n++;
                    }
                    if (debug) Console.Error.WriteLine($"grove {(onHill ? "hill" : "floor")} at {x:0},{y:0}: {1 + more} wanted, {placed.Count - clump} stood; misses {string.Join(" ", misses.Select(m => $"{m.Key} {m.Value}"))}");
                    clump = int.MaxValue;
                    continue;
                }
                for (int n = 0, tries = 0; n < more && tries < (on ? 14 : 8) && faces < budget; tries++)
                {
                    double at = Range(rnd, 0, 6.2832), far = Range(rnd, 120, 190);
                    // The games' trees are broader: the next one a crown's width on.
                    if (grovePiece != null) far = on ? grovePiece.Radius * Range(rnd, 1.15, 1.45) : Math.Max(far, grovePiece.Radius * 1.6);
                    else if (on) far = Range(rnd, 100, 160);
                    double qx = px + SpyroPlanner.Cos(at) * far, qy = py + SpyroPlanner.Sin(at) * far;
                    if (!Tree(qx, qy, onHill, budget)) continue;
                    n++; if (rnd.Chance(0.5)) { px = qx; py = qy; }
                }
                if (debug) Console.Error.WriteLine($"grove {(onHill ? "hill" : "floor")} at {x:0},{y:0}: {1 + more} wanted, {placed.Count - clump} stood; misses {string.Join(" ", misses.Select(m => $"{m.Key} {m.Value}"))}");
                clump = int.MaxValue;
            }
        }
        if (trees)
        {
            // Just inside the edges: a group about every 420 along them. Out in the open: one for a big field's worth
            // of ground. The rest of what the level can draw goes up on the hills round it.
            int within = (int)Math.Round(edge.Count * step * step / (420.0 * 220) * Range(rnd, 0.8, 1.15));
            Grove(edge, within, 330, false, most * 5 / 10);
            Grove(open, (int)Math.Round(open.Count * step * step / (1000.0 * 1000) * Range(rnd, 0.6, 1.3)), 520, false, most * 6 / 10);
            Grove(hill, (int)Math.Round(hill.Count * step * step / (460.0 * 260) * Range(rnd, 0.8, 1.15)), 300, true, most * 82 / 100);
            // None of the look's own trees fitted anywhere: made ones after all.
            if (realTrees && real!.Used.Count(u => real.Trees.Any(t => t.Id == u.Key)) == 0 && madeTrees)
            {
                realTrees = false;
                real.Notes.Add("None of the look's own trees found room in this level, so its trees are made ones.");
                Grove(edge, within, 330, false, most * 5 / 10);
                Grove(open, (int)Math.Round(open.Count * step * step / (1000.0 * 1000) * Range(rnd, 0.6, 1.3)), 520, false, most * 6 / 10);
                Grove(hill, (int)Math.Round(hill.Count * step * step / (460.0 * 260) * Range(rnd, 0.8, 1.15)), 300, true, most * 82 / 100);
            }
        }
        // Boulders and spires at the foot of the land's edge, one or two together; in a barren look more of them, some
        // tall, and some out in the open.
        int rocks = (int)Math.Round(foot.Count * step * step / ((castle ? 1500.0 : trees ? 900 : 420) * 76) * Range(rnd, 0.7, 1.3)), rocksMade = 0;
        var stones = new List<(double X, double Y)>();
        // (With LevelPaint: a walled town or a castle has few, as the games' have next to none; and none where the level found
        // no picture for a real one.)
        // (Never three boulders to a view: they are what is met here and there, not what a level is full of.)
        bool few = LevelPaint.On && realRocks;
        if (LevelPaint.On && real != null) rocks = !realRocks ? 0 : castle ? (rocks + 1) / 2 : (rocks * 2 + 2) / 3;
        double apart = few ? 1100 : 300;
        foreach (var (x, y) in trees || castle ? foot : [.. foot, .. open.Take(open.Count / 6)])
        {
            if (rocksMade >= rocks || faces >= most) break;
            if (stones.Any(g => (g.X - x) * (g.X - x) + (g.Y - y) * (g.Y - y) < apart * apart)) continue;
            // (Islands with more boulders than trees are a quarry, not a bog.)
            if (islands && realRocks && stood.Count(s => !s.Item7) >= 5 + 0.6 * stood.Count(s => s.Item7)) break;
            // (Since 2026-11-30 heaps of four and five too, as the games' boulders lie.)
            int size = feel ? rnd.Pick<int>([(1, 2.2), (2, 3.2), (3, 2.6), (4, 1.6), (5, 0.8)]) : on ? rnd.Pick<int>([(1, 3.0), (2, 4.0), (3, 2.5)]) : rnd.Chance(0.4) ? 2 : 1; bool any = false;
            if (few) size = size > 3 ? 2 : 1;
            if (on) clump = placed.Count;
            // (Since 2026-11-30 a heap's stone that does not fit is tried again elsewhere round it.)
            bool ok = false;
            for (int n = 0, tries = 0; n < size && faces < most && (!feel || tries < size * 5); tries++, n += !feel || ok ? 1 : 0)
            {
                ok = false;
                bool first = feel ? n == 0 && tries == 0 : n == 0;
                if (realRocks)
                {
                    // One of the games' rocks or crystals, where it fits (the smallest of them where the one picked does
                    // not); none where none does (the games' own are not mixed with made boulders).
                    var piece = rnd.Pick(real!.Rocks);
                    double rx = x + (first ? 0 : Range(rnd, -1, 1) * 140), ry = y + (first ? 0 : Range(rnd, -1, 1) * 140), rr = piece.Radius * 0.85;
                    bool Near(SceneryPiece p, PlannedArea a) => few && p.Radius > 62 && (!first || SpyroPlanner.OnWay(L, a, rx, ry, 270)); // (beside a way, and beside another, small ones)
                    bool Laid(SceneryPiece p) => few && castle && p.Id.Contains(SceneryPalette.BoulderMark, StringComparison.Ordinal); // (no boulders on a town's paved yards)
                    bool Fits(SceneryPiece p) => !Laid(p) && faces + p.Faces.Count <= most && Room(rx, ry, p.Radius * 0.85) && OnFloor(rx, ry, p.Radius * 0.6) is { } on && !Near(p, on) && plan.Land(rx, ry) <= -(p.Trunk * 0.5 + 14) && Foot(p, rx, ry, on.Zone.Id) is double;
                    if (!Fits(piece) && real.Rocks.OrderBy(r => r.Radius).ThenBy(r => r.Id, StringComparer.Ordinal).First() is var smallest && smallest != piece && Fits(smallest))
                    { piece = smallest; rr = piece.Radius * 0.85; }
                    // (With LevelPaint: the shape the level has fewest of that fits. The smallest rock fits everywhere, and 45 of
                    // a castle's 48 rocks were one cone.)
                    if (LevelPaint.On && real.RocksByNeed(rnd.Aside("rock shape")).FirstOrDefault(Fits) is { } wanted) { piece = wanted; rr = piece.Radius * 0.85; }
                    if (!Laid(piece) && faces + piece.Faces.Count <= most && Room(rx, ry, rr) && OnFloor(rx, ry, rr * 0.7) is { } at && plan.Land(rx, ry) <= -(piece.Trunk * 0.5 + 14) && Foot(piece, rx, ry, at.Zone.Id) is double g)
                    {
                        double turn = Range(rnd, 0, 6.2832);
                        string group = Name(piece.Name);
                        stood.Add((group, rx, ry, rr * 0.7, piece.Name, piece.Id, false, false));
                        var lifted = PlaceReal(piece, rx, ry, g, turn, 8, group, rnd.Aside("outcrop"), (px, py) => plan.Height(OnFloor(px, py, 0)?.Zone.Id ?? at.Zone.Id, px, py)).ToList();
                        pieces.AddRange(lifted); faces += lifted.Count; any = true; ok = true;
                        real.Used[piece.Id] = real.Used.GetValueOrDefault(piece.Id) + 1;
                        placed.Add((rx, ry, rr));
                        continue;
                    }
                    continue;
                }
                bool spire = !trees && !castle && rnd.Chance(0.45);
                double radius = spire ? Range(rnd, 42, 60) : Range(rnd, 38, 72) * (n == 1 ? 0.7 : 1), height = spire ? Range(rnd, 190, 300) : radius * Range(rnd, 0.8, 1.5);
                double px = x + (first ? 0 : Range(rnd, -1, 1) * 120), py = y + (first ? 0 : Range(rnd, -1, 1) * 120);
                if (!Room(px, py, radius) || OnFloor(px, py, radius) is not { } a || plan.Land(px, py) > -(radius + 14)) continue;
                string rockGroup = real == null ? $"rock {rockCount + 1}" : Name("rock");
                stood.Add((rockGroup, px, py, radius, "rock", null, false, realRocks));
                var made = Boulder(px, py, plan.Height(a.Zone.Id, px, py), height, radius, Range(rnd, 0, 6.2832), rnd, rock).Select(p => p with { Group = rockGroup, Natural = true }).ToList();
                pieces.AddRange(made); faces += made.Count; rockCount++; any = true; ok = true;
                if (realRocks) real!.MadeRocks++;
                if (real != null) real.AllMadeRocks++;
                placed.Add((px, py, radius));
            }
            clump = int.MaxValue;
            if (any) { stones.Add((x, y)); rocksMade++; }
        }
        // The paths as laid are wider than they were first planned: what stands where they run now is taken out, so no
        // tree or rock stands in a path (and everything else stands where it did).
        var gone = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in stood)
        {
            if (!plan.Decals.Any(d => d.Sdf(t.X, t.Y, plan.Noise) < t.Clear + 30) || !gone.Add(t.Group)) continue;
            if (real == null) { if (t.Tree) treeCount--; else rockCount--; }
            else
            {
                named[t.What]--;
                if (t.Piece is { } id && --real.Used[id] <= 0) real.Used.Remove(id);
                if (t.Made && t.Tree) real.MadeTrees--;
                if (t.Made && !t.Tree) real.MadeRocks--;
                if (t.Piece == null && t.Tree) real.AllMadeTrees--;
                if (t.Piece == null && !t.Tree) real.AllMadeRocks--;
            }
        }
        if (gone.Count > 0)
        {
            var kept = pieces.Skip(firstPiece).Where(p => p.Group == null || !gone.Contains(p.Group)).ToList();
            pieces.RemoveRange(firstPiece, pieces.Count - firstPiece);
            pieces.AddRange(kept);
        }
        if (debug) Console.Error.WriteLine($"scenery: {edge.Count} edge, {open.Count} open, {hill.Count} hill, {foot.Count} foot places; {treeCount} trees, {rockCount} rocks, {faces} faces" +
            (real == null ? "" : $"; misses {string.Join(" ", misses.Select(m => $"{m.Key} {m.Value}"))}; real: trees {string.Join(" ", real.Trees.Select(t => $"{t.Id}(r{t.Radius:0})"))}, rocks {string.Join(" ", real.Rocks.Select(t => t.Id))}, {real.Pictures.Count} pictures, used {real.Used.Values.Sum()}"));
        if (real != null && real.Trees.Count == 0 && !real.Starved && treeCount > 0)
            real.Notes.Add("Neither game has trees of this look to lift (their pines and snowy trees are objects, not ground), so its trees are made ones.");
        if (real == null)
        {
            if (treeCount > 0) L.Count("tree", treeCount);
            if (rockCount > 0) L.Count("rock", rockCount);
        }
        else foreach (var (what, n) in named.OrderBy(x => x.Key, StringComparer.Ordinal)) L.Count(what, n);
    }
}
