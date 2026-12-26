using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Lab modes for the scenery library (need the user's level cache and discs; never part of the gate):
/// <c>--scenery-library &lt;cache&gt; &lt;spyro1 disc|-&gt; &lt;spyro2 disc|-&gt; &lt;repo&gt; &lt;out folder&gt; [yotd disc]</c> makes and saves the library and
/// prints what it holds (SCENERY_KEEP_ALL=1: with every building candidate, looked at or not, for the sheets); <c>--scenery-sheet &lt;library folder&gt; &lt;cache&gt; &lt;out folder&gt; [kind]</c> draws every piece (one
/// sheet per kind and game, numbered, with an index of what each number is).</summary>
internal static class SceneryLab
{
    public static int Library(string cache, string? spyro1, string? spyro2, string repo, string folder, string? yotd = null)
    {
        var catalog = LevelCatalog.Load(repo);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var progress = new Progress<string>(s => Console.Error.WriteLine(s));
        SceneryLibrary.KeepEveryBuilding = Environment.GetEnvironmentVariable("SCENERY_KEEP_ALL") == "1";
        var library = SceneryLibrary.Build(catalog, new SceneryInputs(cache, spyro1, spyro2, yotd), progress, default, out var pictures);
        library.Save(folder, pictures);
        Console.WriteLine($"made in {watch.Elapsed.TotalSeconds:0.0} s");
        foreach (var line in library.Summary()) Console.WriteLine(line);
        var again = SceneryLibrary.Load(folder);
        Console.WriteLine(again != null && again.Pieces.Count == library.Pieces.Count && again.Pieces.Zip(library.Pieces).All(p => p.First.Faces.Count == p.Second.Faces.Count && p.First.Kind == p.Second.Kind)
            ? "read back: same" : "read back: DIFFERENT");
        foreach (var g in library.Pieces.GroupBy(p => p.LevelName)) Console.WriteLine($"  {g.Key}: {g.Count()} pieces ({string.Join(", ", g.GroupBy(p => p.Kind).Select(k => $"{k.Count()} {k.Key}"))})");
        return 0;
    }

    /// <summary><c>--scenery-counts &lt;scenery library&gt;</c></summary>
    public static int Counts(string folder)
    {
        // How many buildings of each game a random level of each look may choose from, with and without LevelPaint's rules.
        var library = SceneryLibrary.Load(folder) ?? throw new InvalidDataException("No scenery library of this version there.");
        List<SceneryPiece> Kept() => [.. library.Pieces.Where(p => p.Reviewed && p.Building && p.Faces.Count <= SceneryPalette.MaxBuildingFaces && !(LevelPaint.On && SceneryPalette.SeenThrough.Contains(p.Id)))
            .Select(TowerGeometry.Freestanding).Select(SceneryStanding.Mended).Where(p => p.Kind == SceneryKind.Arch || SceneryStanding.Free(p))];
        var now = Kept(); LevelPaint.Off = true; var was = Kept(); LevelPaint.Off = false;
        string Row(Func<SceneryPiece, bool> which) => string.Join("   ", Enum.GetValues<SceneryGame>().Select(g => $"{was.Count(p => p.Game == g && which(p)),3} -> {now.Count(p => p.Game == g && which(p)),3}"));
        Console.WriteLine($"{"",-10}   Spyro 1      Spyro 2      Year of the Dragon   (without -> with)");
        foreach (var look in Enum.GetValues<SceneryLook>().Where(l => l != SceneryLook.None)) Console.WriteLine($"{look,-10} {Row(p => p.Look.HasFlag(look))}");
        Console.WriteLine($"{"all",-10} {Row(_ => true)}");
        return 0;
    }

    public static async Task<int> Sheet(string folder, string cache, string outFolder, string? onlyKind)
    {
        var library = SceneryLibrary.Load(folder) ?? throw new InvalidDataException("no library in " + folder);
        Directory.CreateDirectory(outFolder);
        var textures = new Dictionary<int, (Rgba32[] Pixels, int W, int H)?>();
        (Rgba32[] Pixels, int W, int H)? Texture(int at)
        {
            if (textures.TryGetValue(at, out var t)) return t;
            var p = library.Pictures[at];
            string? path = p.Game != SceneryGame.SpyroTheDragon ? library.PicturePath(p)
                : Path.Combine(cache, "terrain-textures", p.Level, $"{p.Level}-texture-{p.Texture:000}-close.png");
            if (path == null || !File.Exists(path)) return textures[at] = null;
            var px = PngRgbaImage.ReadRgba(path, out int w, out int h);
            return textures[at] = (px, w, h);
        }
        if (onlyKind is "big" or "small-new" or "bridges") { BigSheets(library, Texture, outFolder, onlyKind == "big", onlyKind == "bridges"); return 0; }
        using var index = new StreamWriter(Path.Combine(outFolder, "index.txt"));
        var ids = onlyKind != null && onlyKind.StartsWith("ids=") ? onlyKind[4..].Split(',').ToHashSet() : null;
        var pieces = ids != null ? library.Pieces.Where(p => ids.Contains(p.Id)).OrderBy(p => onlyKind!.IndexOf(p.Id, StringComparison.Ordinal)).ToList() : library.Pieces.ToList();
        foreach (var group in pieces.GroupBy(p => ids != null ? (SceneryGame.SpyroTheDragon, SceneryKind.Other) : (p.Game, p.Kind)).OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2))
        {
            if (ids == null && onlyKind != null && !string.Equals(onlyKind, group.Key.Item2.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
            var list = group.ToList();
            const int Cell = 150, Columns = 10;
            for (int page = 0; page * 60 < list.Count; page++)
            {
                var part = list.Skip(page * 60).Take(60).ToList();
                int rows = (part.Count + Columns - 1) / Columns, w = Columns * Cell, h = rows * Cell;
                var image = new Rgba32[w * h];
                Array.Fill(image, new Rgba32(40, 44, 56, 255));
                var depth = new float[w * h];
                for (int k = 0; k < part.Count; k++)
                {
                    var piece = part[k];
                    int ox = (k % Columns) * Cell, oy = (k / Columns) * Cell;
                    Draw(piece, Texture, image, depth, w, ox, oy, Cell);
                    Number(image, w, ox + 3, oy + 3, page * 60 + k);
                    index.WriteLine($"{piece.Game} {piece.Kind} #{page * 60 + k}: {piece.Id} at {piece.At.X:0},{piece.At.Y:0} {piece.LevelName} look {piece.Look} faces {piece.Faces.Count} pictures {piece.Pictures.Count} r {piece.Radius:0} h {piece.Height:0} trunk {piece.Trunk:0} copies {piece.Copies} solid {piece.Faces.Count(f => f.Solid)}");
                }
                string name = ids != null ? $"review-{page}.png" : $"{(group.Key.Item1 == SceneryGame.Spyro2 ? "s2" : "s1")}-{group.Key.Item2}-{page}.png".ToLowerInvariant();
                await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(outFolder, name), w, h, image);
            }
        }
        Console.WriteLine($"sheets in {outFolder}");
        return 0;
    }

    /// <summary>The building candidates (cut as buildings: <paramref name="big"/>; else the small pieces of Year of the
    /// Dragon and the small pieces not listed of the other games, to look for huts and towers among them), by game and
    /// level, each drawn twice: from its front (as the cutter read it) and from behind; numbered, with an index.</summary>
    private static void BigSheets(SceneryLibrary library, Func<int, (Rgba32[] Pixels, int W, int H)?> texture, string outFolder, bool big, bool bridges = false)
    {
        using var index = new StreamWriter(Path.Combine(outFolder, bridges ? "index-bridges.txt" : big ? "index-big.txt" : "index-small.txt"));
        static bool Big(SceneryPiece p) => p.Id[(p.Id.LastIndexOf(':') + 1)..].StartsWith('b') || p.Id[(p.Id.LastIndexOf(':') + 1)..].StartsWith('r');
        var list = library.Pieces.Where(p => bridges ? p.Kind == SceneryKind.Bridge : big ? Big(p) : !Big(p) && !p.Reviewed && p.Faces.Count >= 10
                && (p.Game == SceneryGame.YearOfTheDragon ? p.Height >= 100 : p.Height >= 200 && p.Kind is SceneryKind.Tower or SceneryKind.Statue or SceneryKind.Arch or SceneryKind.Other))
            .OrderBy(p => p.Game).ThenBy(p => p.Level, StringComparer.Ordinal).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
        int Cell = int.TryParse(Environment.GetEnvironmentVariable("SHEET_CELL"), out int asked) ? asked : 180;
        const int Columns = 10, PerPage = 50;
        int n = 0;
        foreach (var game in list.GroupBy(p => p.Game))
        {
            var part = game.ToList();
            for (int page = 0; page * PerPage < part.Count; page++)
            {
                var on = part.Skip(page * PerPage).Take(PerPage).ToList();
                int rows = (on.Count + Columns / 2 - 1) / (Columns / 2), w = Columns * Cell, h = rows * Cell;
                var image = new Rgba32[w * h];
                Array.Fill(image, new Rgba32(40, 44, 56, 255));
                var depth = new float[w * h];
                for (int k = 0; k < on.Count; k++)
                {
                    var piece = on[k];
                    int ox = (k % (Columns / 2)) * 2 * Cell, oy = (k / (Columns / 2)) * Cell;
                    double f = piece.Front ?? 0, az = Math.Atan2(-Math.Cos(f), -Math.Sin(f)) + 0.45;
                    Draw(piece, texture, image, depth, w, ox, oy, Cell, az);
                    Draw(piece, texture, image, depth, w, ox + Cell, oy, Cell, az + Math.PI);
                    for (int y = oy; y < oy + Cell; y++) image[y * w + ox + Cell] = new Rgba32(90, 90, 100, 255);
                    Number(image, w, ox + 3, oy + 3, n);
                    index.WriteLine($"#{n} {piece.Id} {SceneryLibrary.GameName(piece.Game)} {piece.LevelName} at {piece.At.X:0},{piece.At.Y:0} kind {piece.Kind} faces {piece.Faces.Count} pictures {piece.Pictures.Count} r {piece.Radius:0} h {piece.Height:0} w {piece.HalfWidth:0} d {piece.HalfDepth:0} front {(piece.Front is { } fr ? $"{fr:0.00}" : "-")} solid {piece.Faces.Count(x => x.Solid)} copies {piece.Copies}");
                    n++;
                }
                string name = $"{(bridges ? "bridges" : big ? "big" : "small")}-{game.Key switch { SceneryGame.Spyro2 => "s2", SceneryGame.YearOfTheDragon => "s3", _ => "s1" }}-{page}.png";
                TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(outFolder, name), w, h, image).GetAwaiter().GetResult();
            }
        }
        Console.WriteLine($"{n} pieces drawn in {outFolder}");
    }

    /// <summary>A piece drawn in its cell from a little above, its pictures under its colours (as the game draws them).</summary>
    public static void Draw(SceneryPiece piece, Func<int, (Rgba32[] Pixels, int W, int H)?> texture, Rgba32[] image, float[] depth, int width, int ox, int oy, int cell, double az = 0.6)
    {
        double el = 0.35, ca = Math.Cos(az), sa = Math.Sin(az), ce = Math.Cos(el), se = Math.Sin(el);
        float size = Math.Max(piece.Radius * 2.2f, piece.Height * 1.15f);
        double scale = (cell - 12) / Math.Max(1, size);
        (double X, double Y, double D) P(Vector3f v)
        {
            double sx = v.X * ca - v.Y * sa, d = v.X * sa + v.Y * ca;
            double sy = v.Z * ce - d * se;
            return (ox + cell / 2 + sx * scale, oy + cell - 8 - (sy + piece.Radius * se) * scale * 0.95, d * ce + v.Z * se);
        }
        for (int y = oy; y < oy + cell; y++) for (int x = ox; x < ox + cell; x++) depth[y * width + x] = float.MaxValue;
        foreach (var f in piece.Faces)
        {
            var t = texture(f.Picture);
            (double U, double V)[] uv = f.Corners.Length == 4 ? [(1, 0), (0, 0), (0, 1), (1, 1)] : [(0, 0), (0, 1), (1, 1)];
            var s = f.Corners.Select(P).ToArray();
            for (int k = 1; k + 1 < s.Length; k++)
            {
                int[] tri = [0, k, k + 1];
                double minX = tri.Min(i => s[i].X), maxX = tri.Max(i => s[i].X), minY = tri.Min(i => s[i].Y), maxY = tri.Max(i => s[i].Y);
                var (a, b, c) = (s[tri[0]], s[tri[1]], s[tri[2]]);
                double det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(det) < 1e-9) continue;
                for (int y = Math.Max(oy, (int)minY); y <= Math.Min(oy + cell - 1, (int)maxY); y++)
                    for (int x = Math.Max(ox, (int)minX); x <= Math.Min(ox + cell - 1, (int)maxX); x++)
                    {
                        double px = x + 0.5, py = y + 0.5;
                        double l1 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / det, l2 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / det, l3 = 1 - l1 - l2;
                        if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                        double d = l1 * a.D + l2 * b.D + l3 * c.D;
                        if (d >= depth[y * width + x]) continue;
                        double u = l1 * uv[tri[0]].U + l2 * uv[tri[1]].U + l3 * uv[tri[2]].U, v = l1 * uv[tri[0]].V + l2 * uv[tri[1]].V + l3 * uv[tri[2]].V;
                        double pr = l1 * f.Paint[tri[0]].R + l2 * f.Paint[tri[1]].R + l3 * f.Paint[tri[2]].R;
                        double pg = l1 * f.Paint[tri[0]].G + l2 * f.Paint[tri[1]].G + l3 * f.Paint[tri[2]].G;
                        double pb = l1 * f.Paint[tri[0]].B + l2 * f.Paint[tri[1]].B + l3 * f.Paint[tri[2]].B;
                        Rgba32 texel = new(128, 128, 128, 255);
                        if (t is { } tx)
                        {
                            int tu = Math.Clamp((int)(u * tx.W), 0, tx.W - 1), tv = Math.Clamp((int)(v * tx.H), 0, tx.H - 1);
                            texel = tx.Pixels[tv * tx.W + tu];
                            if (texel.A == 0) continue;
                        }
                        depth[y * width + x] = (float)d;
                        image[y * width + x] = new((byte)Math.Min(255, texel.R * pr / 128), (byte)Math.Min(255, texel.G * pg / 128), (byte)Math.Min(255, texel.B * pb / 128), 255);
                    }
            }
        }
    }

    private static readonly string[] Digits = ["111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001", "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111"];
    private static void Number(Rgba32[] image, int width, int x, int y, int n)
    {
        string s = n.ToString();
        for (int i = 0; i < s.Length; i++)
        {
            var d = Digits[s[i] - '0'];
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 3; c++)
                    if (d[r * 3 + c] == '1')
                        for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++)
                        {
                            int px = x + i * 8 + c * 2 + sx, py = y + r * 2 + sy;
                            if (px >= 0 && px < width && py >= 0 && py * width + px < image.Length) image[py * width + px] = new(255, 240, 80, 255);
                        }
        }
    }
}

internal static class SceneryWhy
{
    /// <summary><c>--scenery-why &lt;cache&gt; &lt;level key&gt; [picture ...]</c>: every group of a Spyro the Dragon level's faces the
    /// cutter turned down and why (only groups with one of the pictures, when given), and how many faces each picture has.</summary>
    public static int Run(string cache, string key, int[] only)
    {
        var geometry = Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(Path.Combine(cache, key + "-runtime-scene-editor-overlay.json"));
        var faces = SceneryLibrary.Spyro1Faces(key, geometry);
        Console.WriteLine($"{faces.Count} faces, {faces.Count(f => f.Solid)} solid");
        foreach (var g in faces.GroupBy(f => f.Picture).OrderBy(g => g.Key)) if (only.Length == 0 || only.Contains(g.Key)) Console.WriteLine($"  picture {g.Key}: {g.Count()} faces");
        var cut = SceneryCutter.Cut(faces, _ => true, 1, w => { if (only.Length == 0 || only.Any(p => w.Contains($"pictures {p},") || w.Contains($",{p},") || w.EndsWith($",{p}") || w.EndsWith($"pictures {p}"))) Console.WriteLine("  no: " + w); });
        SceneryAffinity.Print(only, faces.Select(f => f.Picture));
        foreach (var p in cut) Console.WriteLine($"  yes: {p.Faces.Count} faces at {p.At.X:0},{p.At.Y:0},{p.At.Z:0} r {p.Radius:0} h {p.Height:0} pictures {string.Join(",", p.Faces.Select(f => f.Picture).Distinct().Order())}");
        return 0;
    }
}

internal static class SceneryAffinity
{
    public static void Print(int[] pictures, IEnumerable<int> all)
    {
        if (SceneryCutter.Affinity is not { } f) return;
        foreach (int p in pictures)
            Console.WriteLine($"  affinity {p}: " + string.Join(", ", all.Distinct().Where(q => q != p).Select(q => (q, a: f(p, q))).Where(x => x.a > 0.01).OrderByDescending(x => x.a).Take(8).Select(x => $"{x.q} {x.a:0.00}")));
    }
}

internal static class SceneryWhy2
{
    /// <summary><c>--scenery-why2 &lt;spyro2 disc&gt; &lt;level name&gt; [picture ...]</c>: the Spyro 2 level's pictures (faces, upright
    /// faces, average colour) and the groups the cutter turned down that hold one of the given pictures.</summary>
    public static int Run(string disc, string name, int[] only)
    {
        var d = new Spyro.Editor.Core.Spyro2.Spyro2Disc(disc);
        Spyro.Editor.Core.Spyro2.Spyro2Levels.Read(d);
        var level = Spyro.Editor.Core.Spyro2.Spyro2Levels.All.First(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        var data = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Read(d, level);
        var (raw, _, _, _, _) = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Pieces(data.Sectors);
        var (covered, _) = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Cover(data.Collision, raw);
        var faces = raw.Select((p, i) => new CutFace(p.Points, p.Texture, p.Near, p.TwoSided, p.FrontReversed, covered.Contains(i))).ToList();
        double sum = 0;
        foreach (var f in faces) { double u = SceneryCutter.Up(f.Corners, f.FrontReversed); if (Math.Abs(u) >= 0.9) sum += Math.Sign(u) * SceneryCutter.Area(f.Corners); }
        int sign = sum < 0 ? -1 : 1;
        Console.WriteLine($"{faces.Count} faces, {faces.Count(f => f.Solid)} solid, up sign {sign}");
        foreach (var g in faces.GroupBy(f => f.Picture).OrderBy(g => g.Key))
        {
            if (only.Length > 0 && !only.Contains(g.Key)) continue;
            var a = SceneryLibrary.AverageOf(data.Picture(g.Key));
            Console.WriteLine($"  picture {g.Key}: {g.Count()} faces, {g.Count(f => sign * SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.72)} not floor, colour {a.R},{a.G},{a.B}{(data.Textures[g.Key].SeeThrough ? " see-through" : "")}");
        }
        var cut = SceneryCutter.Cut(faces, t => !data.Textures[t].SeeThrough, sign, w => { if (only.Length > 0 && only.Any(p => System.Text.RegularExpressions.Regex.IsMatch(w, $"pictures (.*,)?{p}(,|$)"))) Console.WriteLine("  no: " + w); });
        foreach (var p in cut.Where(p => only.Length == 0 || p.Faces.Any(f => only.Contains(f.Picture))))
            Console.WriteLine($"  yes: {p.Faces.Count} faces at {p.At.X:0},{p.At.Y:0},{p.At.Z:0} r {p.Radius:0} h {p.Height:0} pictures {string.Join(",", p.Faces.Select(f => f.Picture).Distinct().Order())}");
        return 0;
    }
}

internal static class SceneryOnSpyro2
{
    /// <summary><c>--spyro2-random &lt;spyro2 disc&gt; &lt;spyro1 disc&gt; &lt;repo&gt; &lt;level&gt; &lt;seed&gt; &lt;style&gt; &lt;look&gt; &lt;out.bin&gt; [ThisGame|BothGames]</c>:
    /// the Spyro 2 tab's Create › Random Level Here, as the editor makes it (liquids only of the level's own kinds), with the
    /// games' own scenery (RANDOM_SCENERY or RANDOM_LOOK_CACHE), compiled into the level and built into a playable image;
    /// beside it the scene, the edits and the report.</summary>
    public static int Run(string spyro2, string spyro1, string repo, string levelName, long seed, string style, string look, string output, string? from)
    {
        var catalog = LevelCatalog.Load(repo);
        var disc = new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2);
        var level = Spyro.Editor.Core.Spyro2.Spyro2Levels.Find(levelName);
        var options = new RandomLevelOptions
        {
            Seed = seed, Style = Enum.Parse<LevelStyle>(style), Size = LevelSize.Small, Theme = look, ForGame = SceneryGame.Spyro2, HostLevel = level.Name,
            SceneryFrom = from == null ? null : Enum.Parse<SceneryFrom>(from),
        };
        var grounds = Spyro.Editor.Core.Spyro2.Spyro2TerrainMap.Read(disc, level).Grounds;
        bool swim = grounds.Contains(Spyro.Editor.Core.Spyro2.Spyro2Ground.Water), sink = grounds.Contains(Spyro.Editor.Core.Spyro2.Spyro2Ground.Sink) || grounds.Contains(Spyro.Editor.Core.Spyro2.Spyro2Ground.DeadlySink),
            hot = grounds.Contains(Spyro.Editor.Core.Spyro2.Spyro2Ground.Hot);
        if (!swim && !sink && !hot) options = options with { Hazards = false, Rivers = false };
        else if (!swim && !sink) options = options with { Liquid = SurfaceRole.Lava };
        else options = options with { Liquid = SurfaceRole.Water };
        // RANDOM_LOOK_GAMES: the seed's look from these games; RANDOM_LOOKS / RANDOM_YOTD_LOOKS / RANDOM_LOOK_CACHE: the
        // other games' looks (a "spyro2:" or "yotd:" look as the look argument).
        options = options with { Looks = RandomLevelCases.LookGamesFromEnvironment() };
        var made = RandomLevelGenerator.Generate(options, catalog, compile: false, source: RandomLevelCases.LookSource(), scenery: RandomLevelCases.Scenery(), looks: RandomLevelCases.Looks());
        // Beside it, the level's faces with what each is (as --dump writes them), for the study tools.
        File.WriteAllText(Path.ChangeExtension(Path.GetFullPath(output), ".study.json"), System.Text.Json.JsonSerializer.Serialize(new
        {
            counts = made.Report.Counts,
            faces = made.Scene.Surfaces.Select((f, i) => new
            {
                p = f.Vertices.Select(v => new[] { v.X, v.Y, v.Z }).ToArray(),
                r = i < made.Faces.Count ? made.Faces[i].Role.ToString() : "Doorway", u = i < made.Faces.Count && made.Faces[i].Wall ? 1 : 0,
                z = i < made.Faces.Count ? made.Faces[i].Zone : "doorway", g = i < made.Faces.Count ? made.Faces[i].Group : null,
            }),
        }));
        Console.WriteLine(made.Report.Summary);
        foreach (var n in made.Report.Notes) Console.WriteLine("note: " + n);
        var compiled = Spyro.Editor.Core.Spyro2.Spyro2TerrainCompiler.Compile(disc, level, made.Scene, new Spyro.Editor.Core.Spyro2.Spyro2TerrainCompileOptions
        {
            MaterialColour = Spyro.Editor.Core.Spyro2.Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro.Editor.Core.Spyro2.Spyro2WaterRule.Swim,
            Name = $"a random level ({made.Scene.Name}, seed {seed})", MaterialPicture = Spyro.Editor.Core.Spyro2.Spyro2TerrainCompiler.Pictures(spyro1),
        });
        var r = compiled.Report;
        Console.WriteLine($"compiled into {r.Level}: {r.Faces} faces in {r.Sectors} sectors, {r.Triangles} collision triangles, memory +{r.MemoryGrowth:N0} of {r.MemoryRoom:N0}; start {compiled.Start.X:0},{compiled.Start.Y:0},{compiled.Start.Z:0}");
        foreach (var n in r.Notes) Console.WriteLine("compile note: " + n);
        output = Path.GetFullPath(output);
        made.Scene.SaveAsync(Path.ChangeExtension(output, ".scene.json")).GetAwaiter().GetResult();
        var edits = new Spyro.Editor.Core.Spyro2.Spyro2Edits();
        compiled.ApplyTo(edits.For(level));
        edits.Write(Path.ChangeExtension(output, ".edits.json"));
        var built = Spyro.Editor.Core.Spyro2.Spyro2Export.Build(spyro2, edits, output);
        Console.WriteLine($"wrote {built.BinPath}");
        return 0;
    }
}

internal static class SceneryStill
{
    /// <summary><c>--scenery-still &lt;disc&gt; &lt;repo&gt; &lt;key ...&gt;</c>: the textures one reading of the disc finds a built level
    /// can carry (<c>NativeStaticTerrainTextureSource.CapturableIds</c>, what the library uses for levels without a table)
    /// against the generator's table of them (made one texture at a time with Capture).</summary>
    public static int Run(string disc, string repo, string[] keys)
    {
        var catalog = LevelCatalog.Load(repo);
        int bad = 0;
        foreach (string key in keys)
        {
            var ids = Spyro.Editor.Core.Exporting.NativeStaticTerrainTextureSource.CapturableIds(disc, catalog.FindByKey(key)!.SourceWadEntry);
            var table = LevelDnaTable.Static[key].ToHashSet();
            bool same = ids.SetEquals(table);
            if (!same) bad++;
            Console.WriteLine($"{key}: {ids.Count} found, {table.Count} in the table: {(same ? "same" : $"only found {string.Join(",", ids.Except(table))}; only table {string.Join(",", table.Except(ids))}")}");
        }
        return bad == 0 ? 0 : 1;
    }
}
