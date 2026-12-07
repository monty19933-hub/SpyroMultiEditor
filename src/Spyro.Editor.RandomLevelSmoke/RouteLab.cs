using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab (never part of the gate): how the games' own levels show the way from place to place, measured from their
/// floors. <c>--route-study &lt;editor-cache&gt; &lt;repo&gt; &lt;spyro2 disc&gt; &lt;yotd disc&gt; &lt;out.tsv&gt;</c>: for every Spyro the Dragon level
/// in the cache and every Spyro 2 and Year of the Dragon level (homeworlds and levels), its floor faces by texture; the
/// ground (the floor it has most of); for every other floor texture, its pieces (faces joined at their corners) and
/// whether each is a strip (a path: at least 600 long, at most 360 wide, three and a half times as long as wide; width =
/// twice its area over its outline, length = half its outline), a plaza (a broad paved patch of 200,000 square units or
/// more) or small; a strip lying over or beside the level's water, lava or ooze is a bridge or boardwalk; small pieces
/// over water in a row are stepping stones. A strip's texture drawn in an earthy colour (sand, dirt, worn grass: CIELAB hue
/// 30-110, chroma 16 or more) is a trodden path, else (stone greys, tiles, carpets) a paved road. The level's route is
/// the kind its strips cover most of (2.5% of its floor or more), else stepping stones or bridges where it has them,
/// else none.</summary>
internal static class RouteLab
{
    private sealed record Face(Vector3f[] Corners, int Texture, ColorRgba Drawn, bool Liquid);

    public static int Run(string cache, string repo, string spyro2Disc, string yotdDisc, string output)
    {
        var rows = new List<string> { "game\tlevel\troute\ttrodden\tpaved\tbridges\tstones\tplazas\tground\tstrips" };
        var catalog = LevelCatalog.Load(repo);
        foreach (var level in catalog.Levels)
        {
            string overlay = Path.Combine(cache, level.Key + "-runtime-scene-editor-overlay.json");
            if (!File.Exists(overlay)) continue;
            var source = LevelPropSource.FromGeometry(level.Key, Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(overlay));
            var averages = new Dictionary<int, ColorRgba>();
            ColorRgba AverageOf(int id)
            {
                if (averages.TryGetValue(id, out var known)) return known;
                string png = Path.Combine(cache, "terrain-textures", level.Key, $"{level.Key}-texture-{id:000}-close.png");
                var a = LevelDna.Average(level.Key, id) ?? (File.Exists(png) ? SceneryLibrary.AverageOf(Spyro.Editor.Core.Editing.PngRgbaImage.ReadResizedRgba(png, 16, 16).ToArray()) : new ColorRgba(128, 128, 128));
                return averages[id] = a;
            }
            var faces = source.Faces.Select(f => new Face(f.Corners, f.TextureId, TextureCoherence.Drawn(AverageOf(f.TextureId), TextureCoherence.Mean(f.Near)), false)).ToList();
            // (Its water: a texture lying flat, drawn blue.)
            var water = faces.GroupBy(f => f.Texture).Where(g => g.All(f => Math.Abs(SceneryCutter.Up(f.Corners, false)) > 0.9) && TextureCoherence.Hcl(TextureCoherence.Mean(g.Select(f => f.Drawn))) is { Hue: > 200 and < 310, Chroma: > 20 }).Select(g => g.Key).ToHashSet();
            faces = [.. faces.Select(f => water.Contains(f.Texture) ? f with { Liquid = true } : f)];
            rows.Add(Measure("Spyro the Dragon", level.DisplayName, faces));
        }
        if (File.Exists(spyro2Disc))
        {
            var disc = new Spyro2Disc(spyro2Disc);
            foreach (var level in Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld))
            {
                try
                {
                    var data = Spyro2LevelData.Read(disc, level);
                    rows.Add(Measure("Spyro 2", level.Name, FromSectors(data.Sectors, data.Collision, data.GroundKinds, id => data.Picture(id))));
                }
                catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
            }
        }
        if (File.Exists(yotdDisc))
        {
            var disc = new YearOfTheDragonDisc(yotdDisc);
            YearOfTheDragonLevels.Read(disc);
            foreach (var level in YearOfTheDragonLevels.All.Where(l => l.Kind is YearOfTheDragonLevelKind.Level or YearOfTheDragonLevelKind.Homeworld))
            {
                try
                {
                    var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level));
                    rows.Add(Measure("Year of the Dragon", level.Name, FromSectors(data.Sectors, data.Collision, data.GroundKinds, id => data.Picture(id))));
                }
                catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or IndexOutOfRangeException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
            }
        }
        File.WriteAllLines(output, rows);
        Console.WriteLine($"ROUTE_STUDY {rows.Count - 1} levels -> {output}");
        return 0;
    }

    /// <summary>A Spyro 2 or Year of the Dragon level's near faces with their textures' colours under their paint, and which
    /// lie on its water, burning or sinking ground (by the collision triangles that have their corners).</summary>
    private static List<Face> FromSectors(IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<YotdGroundKind> kinds, Func<int, Rgba32[]> picture)
    {
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(sectors);
        var byXY = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < pieces.Count; i++)
            foreach (var p in pieces[i].Points)
            {
                var key = ((int)p.X, (int)p.Y);
                if (!byXY.TryGetValue(key, out var list)) byXY[key] = list = [];
                if (list.Count == 0 || list[^1] != i) list.Add(i);
            }
        bool Has(YearOfTheDragonLevelImport.Piece p, Vector3f v) => p.Points.Any(q => q.X == v.X && q.Y == v.Y && Math.Abs(q.Z - v.Z) <= 1);
        var liquid = new bool[pieces.Count];
        foreach (var t in collision)
        {
            bool wet = t.Water || t.Kind != 0x3F && t.Kind < kinds.Count && kinds[t.Kind].Type is 0 or 1;
            if (!wet || !byXY.TryGetValue(((int)t.A.X, (int)t.A.Y), out var list)) continue;
            foreach (int i in list) if (Has(pieces[i], t.A) && Has(pieces[i], t.B) && Has(pieces[i], t.C)) liquid[i] = true;
        }
        var averages = new Dictionary<int, ColorRgba>();
        ColorRgba Average(int id)
        {
            if (averages.TryGetValue(id, out var a)) return a;
            try { a = picture(id).Length > 0 ? SceneryLibrary.AverageOf(picture(id)) : new(128, 128, 128); }
            catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidDataException) { a = new(128, 128, 128); }
            return averages[id] = a;
        }
        return [.. pieces.Select((p, i) => new Face(p.FrontReversed ? [.. p.Points.Reverse()] : p.Points, p.Texture, TextureCoherence.Drawn(Average(p.Texture), TextureCoherence.Mean(p.Near)), liquid[i]))];
    }

    private static string Measure(string game, string name, List<Face> faces)
    {
        // Which way floors look: most of a level's level area looks up.
        double sum = 0;
        foreach (var f in faces) { double up = SceneryCutter.Up(f.Corners, false); if (Math.Abs(up) >= 0.9) sum += Math.Sign(up) * SceneryCutter.Area(f.Corners); }
        int sign = sum < 0 ? -1 : 1;
        var floors = faces.Where(f => sign * SceneryCutter.Up(f.Corners, false) >= 0.75).ToList();
        var dry = floors.Where(f => !f.Liquid).ToList();
        var wet = floors.Where(f => f.Liquid).ToList();
        double total = dry.Sum(f => SceneryCutter.Area(f.Corners));
        if (total <= 0) return $"{game}\t{name}\tnone\t0\t0\t0\t0\t0\t-\t-";
        var byTexture = dry.GroupBy(f => f.Texture).Select(g => (Texture: g.Key, Faces: g.ToList(), Area: g.Sum(f => SceneryCutter.Area(f.Corners)))).OrderByDescending(g => g.Area).ToList();
        int ground = byTexture[0].Texture;
        // Wet floors by square, to tell a strip lying over or beside them.
        var wetCells = new HashSet<(int, int)>();
        foreach (var f in wet)
        {
            double minX = f.Corners.Min(c => c.X), maxX = f.Corners.Max(c => c.X), minY = f.Corners.Min(c => c.Y), maxY = f.Corners.Max(c => c.Y);
            for (int x = (int)Math.Floor(minX / 128); x <= (int)Math.Floor(maxX / 128); x++)
                for (int y = (int)Math.Floor(minY / 128); y <= (int)Math.Floor(maxY / 128); y++) wetCells.Add((x, y));
        }
        bool NearWet(Vector3f[] c)
        {
            double x = c.Average(v => v.X), y = c.Average(v => v.Y);
            int cx = (int)Math.Floor(x / 128), cy = (int)Math.Floor(y / 128);
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (wetCells.Contains((cx + dx, cy + dy))) return true;
            return false;
        }
        // Every floor edge, by the textures of the floor faces that have it (a path's outline lies against other floor; a
        // ledge's or a corridor's against walls and drops).
        // (Looked for beside each edge of a piece's outline, a little way out on both sides: the game's floors meet at
        // T-junctions as often as at shared corners.)
        var grid = new Dictionary<(int, int), List<Face>>();
        foreach (var f in dry)
        {
            double minX = f.Corners.Min(c => c.X), maxX = f.Corners.Max(c => c.X), minY = f.Corners.Min(c => c.Y), maxY = f.Corners.Max(c => c.Y);
            for (int x = (int)Math.Floor(minX / 128); x <= (int)Math.Floor(maxX / 128); x++)
                for (int y = (int)Math.Floor(minY / 128); y <= (int)Math.Floor(maxY / 128); y++)
                {
                    if (!grid.TryGetValue((x, y), out var list)) grid[(x, y)] = list = [];
                    list.Add(f);
                }
        }
        // Every surface that is not overhead (floors, banks, slopes), for what lies beside a piece.
        var all = new Dictionary<(int, int), List<Face>>();
        foreach (var f in faces.Where(f => !f.Liquid && sign * SceneryCutter.Up(f.Corners, false) > -0.2))
        {
            double minX = f.Corners.Min(c => c.X), maxX = f.Corners.Max(c => c.X), minY = f.Corners.Min(c => c.Y), maxY = f.Corners.Max(c => c.Y);
            for (int x = (int)Math.Floor(minX / 128); x <= (int)Math.Floor(maxX / 128); x++)
                for (int y = (int)Math.Floor(minY / 128); y <= (int)Math.Floor(maxY / 128); y++)
                {
                    if (!all.TryGetValue((x, y), out var list)) all[(x, y)] = list = [];
                    list.Add(f);
                }
        }
        // The surface nearest in height to z at (x, y), within 1,500 above or below (null: none).
        double? FloorZ(double x, double y, double z, HashSet<Face> not)
        {
            if (!all.TryGetValue(((int)Math.Floor(x / 128), (int)Math.Floor(y / 128)), out var list)) return null;
            double? best = null;
            foreach (var f in list)
            {
                if (not.Contains(f) || !Inside(f.Corners, x, y)) continue;
                double fz = f.Corners.Average(c => c.Z);
                if (Math.Abs(fz - z) <= 1500 && (best == null || Math.Abs(fz - z) < Math.Abs(best.Value - z))) best = fz;
            }
            return best;
        }
        int? FloorAt(double x, double y, double z)
        {
            if (!grid.TryGetValue(((int)Math.Floor(x / 128), (int)Math.Floor(y / 128)), out var list)) return null;
            foreach (var f in list)
                if (Inside(f.Corners, x, y) && Math.Abs(f.Corners.Average(c => c.Z) - z) <= 48) return f.Texture;
            return null;
        }
        double trodden = 0, paved = 0, bridges = 0; int plazas = 0, stones = 0;
        var strips = new List<string>();
        var groundColour = TextureCoherence.Mean(byTexture[0].Faces.Select(f => f.Drawn));
        foreach (var (texture, list, area) in byTexture.Skip(1))
        {
            if (area < 0.01 * total) continue;
            var colour = TextureCoherence.Mean(list.Select(f => f.Drawn));
            // (A path shows: drawn another colour than the ground, ΔE 15 or more; a floor much like the ground is more of it.)
            bool shows = TextureCoherence.DeltaE(colour, groundColour) >= 15;
            var (hue, chroma, _) = TextureCoherence.Hcl(colour);
            bool earthy = hue is >= 30 and <= 110 && chroma >= 10, green = hue is > 110 and < 175 && chroma >= 16;
            List<(double Area, double Length, double Width, bool Wet)> small = [];
            foreach (var piece in Pieces(list))
            {
                double a = piece.Sum(f => SceneryCutter.Area(f.Corners));
                double outline = Outline(piece);
                double width = outline > 0 ? 2 * a / outline : 0, length = outline / 2;
                bool wetPiece = piece.Count(f => NearWet(f.Corners)) >= 0.4 * piece.Count;
                double embedded = Embedded(piece, texture, FloorAt);
                var (level, up) = Sides(piece, FloorZ);
                if (Environment.GetEnvironmentVariable("ROUTE_DEBUG") == name && a > 300000)
                {
                    var f0 = piece[0];
                    if (texture == 44)
                        foreach (var g in grid.GetValueOrDefault(((int)Math.Floor(f0.Corners[0].X / 128), (int)Math.Floor(f0.Corners[0].Y / 128))) ?? [])
                            Console.WriteLine($"   cell face t{g.Texture} z {g.Corners.Average(c => c.Z):0} {string.Join(" ", g.Corners.Select(c => $"({c.X},{c.Y},{c.Z})"))}");
                    Console.WriteLine($"  self-test: {FloorAt(f0.Corners.Average(c => c.X), f0.Corners.Average(c => c.Y), f0.Corners.Average(c => c.Z))} corners {string.Join(" ", f0.Corners.Select(c => $"({c.X},{c.Y},{c.Z})"))}");
                }
                if (Environment.GetEnvironmentVariable("ROUTE_DEBUG") == name && a > 20000)
                    Console.WriteLine($"{name} t{texture} piece {piece.Count} faces area {a:0} {length:0}x{width:0} embedded {embedded:0.00} level {level:0.00} up {up:0.00} wet {wetPiece} earthy {earthy} green {green} colour {colour}");
                if (length >= 600 && width <= 360 && length >= 3.5 * width)
                {
                    // (A path lies in the ground, or between banks or walls rising either side of it, and runs on into
                    // floor at its ends; a ledge's or a rim's edge drops away.)
                    if (wetPiece) bridges += a;
                    else if (!shows || !(embedded >= 0.5 || level >= 0.05 && level + up >= 0.6)) continue;
                    else if (green) continue;
                    else if (earthy) trodden += a;
                    else paved += a;
                    strips.Add($"t{texture}:{(wetPiece ? "bridge" : earthy ? "trodden" : green ? "grass" : "paved")} {length:0}x{width:0}");
                }
                else if (!earthy && !green && a >= 200_000 && !wetPiece && embedded >= 0.55) plazas++;
                else if (a < 60_000 && wetPiece) small.Add((a, length, width, true));
            }
            if (small.Count >= 4) stones += small.Count;
        }
        double t = trodden / total, p = paved / total, b = bridges / total;
        string route = Math.Max(t, p) >= 0.04 ? (t >= p ? "trodden" : "paved") : b >= 0.04 ? "bridges" : stones >= 4 ? "stones" : "none";
        return string.Join('\t', game, name, route, t.ToString("0.000"), p.ToString("0.000"), b.ToString("0.000"), stones, plazas, $"t{ground}", string.Join("; ", strips.Take(6)));
    }

    private static IEnumerable<(((int, int, int), (int, int, int)) Key, double Length)> Edges(Vector3f[] corners)
    {
        for (int k = 0; k < corners.Length; k++)
        {
            var a = corners[k]; var b = corners[(k + 1) % corners.Length];
            var ka = ((int)Math.Round(a.X / 4), (int)Math.Round(a.Y / 4), (int)Math.Round(a.Z / 8));
            var kb = ((int)Math.Round(b.X / 4), (int)Math.Round(b.Y / 4), (int)Math.Round(b.Z / 8));
            if (ka == kb) continue;
            yield return (ka.CompareTo(kb) < 0 ? (ka, kb) : (kb, ka), Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)));
        }
    }

    /// <summary>How much of a piece's outline lies against floor of another texture (a path laid in the ground: most of it).</summary>
    private static double Embedded(List<Face> piece, int texture, Func<double, double, double, int?> floorAt)
    {
        var count = new Dictionary<((int, int, int), (int, int, int)), (int Count, Vector3f A, Vector3f B)>();
        foreach (var f in piece)
            for (int k = 0; k < f.Corners.Length; k++)
            {
                var a = f.Corners[k]; var b = f.Corners[(k + 1) % f.Corners.Length];
                var ka = ((int)Math.Round(a.X / 4), (int)Math.Round(a.Y / 4), (int)Math.Round(a.Z / 8));
                var kb = ((int)Math.Round(b.X / 4), (int)Math.Round(b.Y / 4), (int)Math.Round(b.Z / 8));
                if (ka == kb) continue;
                var key = ka.CompareTo(kb) < 0 ? (ka, kb) : (kb, ka);
                count[key] = count.TryGetValue(key, out var e) ? (e.Count + 1, a, b) : (1, a, b);
            }
        double outline = 0, against = 0;
        foreach (var e in count.Values)
        {
            if (e.Count != 1) continue;
            double dx = e.B.X - e.A.X, dy = e.B.Y - e.A.Y, length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1) continue;
            outline += length;
            double nx = -dy / length * 28, ny = dx / length * 28, mx = (e.A.X + e.B.X) / 2, my = (e.A.Y + e.B.Y) / 2, mz = (e.A.Z + e.B.Z) / 2;
            if (floorAt(mx + nx, my + ny, mz) is int t1 && t1 != texture || floorAt(mx - nx, my - ny, mz) is int t2 && t2 != texture) against += length;
        }
        return outline <= 0 ? 0 : against / outline;
    }

    /// <summary>What lies 100 units out from a piece's outline, by length: floor at its own height (within 40) and floor
    /// rising above it (a bank, a wall's top); the rest drops away or is open.</summary>
    private static (double Level, double Up) Sides(List<Face> piece, Func<double, double, double, HashSet<Face>, double?> floorZ)
    {
        var own = piece.ToHashSet();
        var count = new Dictionary<((int, int, int), (int, int, int)), (int Count, Vector3f A, Vector3f B)>();
        foreach (var f in piece)
            for (int k = 0; k < f.Corners.Length; k++)
            {
                var a = f.Corners[k]; var b = f.Corners[(k + 1) % f.Corners.Length];
                var ka = ((int)Math.Round(a.X / 4), (int)Math.Round(a.Y / 4), (int)Math.Round(a.Z / 8));
                var kb = ((int)Math.Round(b.X / 4), (int)Math.Round(b.Y / 4), (int)Math.Round(b.Z / 8));
                if (ka == kb) continue;
                var key = ka.CompareTo(kb) < 0 ? (ka, kb) : (kb, ka);
                count[key] = count.TryGetValue(key, out var e) ? (e.Count + 1, a, b) : (1, a, b);
            }
        double outline = 0, level = 0, up = 0;
        foreach (var e in count.Values)
        {
            if (e.Count != 1) continue;
            double dx = e.B.X - e.A.X, dy = e.B.Y - e.A.Y, length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1) continue;
            double mx = (e.A.X + e.B.X) / 2, my = (e.A.Y + e.B.Y) / 2, mz = (e.A.Z + e.B.Z) / 2, nx = -dy / length, ny = dx / length;
            // The side away from the piece.
            if (piece.Any(f => Inside(f.Corners, mx + nx * 20, my + ny * 20))) { nx = -nx; ny = -ny; }
            outline += length;
            // The first surface out from the edge (a bank's slope, a wall's top, the floor going on).
            for (double d = 40; d <= 400; d += 40)
                if (floorZ(mx + nx * d, my + ny * d, mz, own) is double z)
                {
                    if (Math.Abs(z - mz) <= 40) level += length;
                    else if (z > mz) up += length;
                    break;
                }
        }
        return outline <= 0 ? (0, 0) : (level / outline, up / outline);
    }

    /// <summary>Whether (x, y) lies inside a face seen from above (its corners in either turn).</summary>
    private static bool Inside(Vector3f[] c, double x, double y)
    {
        int sign = 0;
        for (int k = 0; k < c.Length; k++)
        {
            var a = c[k]; var b = c[(k + 1) % c.Length];
            double cross = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
            int s = cross > 0 ? 1 : cross < 0 ? -1 : 0;
            if (s == 0) continue;
            if (sign == 0) sign = s; else if (s != sign) return false;
        }
        return true;
    }

    /// <summary>A texture's floor faces in pieces joined at their corners.</summary>
    private static List<List<Face>> Pieces(List<Face> faces)
    {
        var parent = Enumerable.Range(0, faces.Count).ToArray();
        int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var at = new Dictionary<(int, int, int), int>();
        for (int i = 0; i < faces.Count; i++)
            foreach (var c in faces[i].Corners)
            {
                var key = ((int)Math.Round(c.X / 4), (int)Math.Round(c.Y / 4), (int)Math.Round(c.Z / 8));
                if (at.TryGetValue(key, out int j)) parent[Find(i)] = Find(j); else at[key] = i;
            }
        return [.. Enumerable.Range(0, faces.Count).GroupBy(Find).Select(g => g.Select(i => faces[i]).ToList())];
    }

    /// <summary>The length of a piece's outline: the edges only one of its faces has.</summary>
    private static double Outline(List<Face> piece)
    {
        var edges = new Dictionary<((int, int, int), (int, int, int)), (int Count, double Length)>();
        foreach (var f in piece)
            for (int k = 0; k < f.Corners.Length; k++)
            {
                var a = f.Corners[k]; var b = f.Corners[(k + 1) % f.Corners.Length];
                var ka = ((int)Math.Round(a.X / 4), (int)Math.Round(a.Y / 4), (int)Math.Round(a.Z / 8));
                var kb = ((int)Math.Round(b.X / 4), (int)Math.Round(b.Y / 4), (int)Math.Round(b.Z / 8));
                if (ka == kb) continue;
                var key = ka.CompareTo(kb) < 0 ? (ka, kb) : (kb, ka);
                double length = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
                edges[key] = edges.TryGetValue(key, out var e) ? (e.Count + 1, length) : (1, length);
            }
        return edges.Values.Where(e => e.Count == 1).Sum(e => e.Length);
    }
}
