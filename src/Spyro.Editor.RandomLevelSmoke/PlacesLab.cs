using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Lab modes for real places (need the user's level cache and discs; never part of the gate):
/// <c>--places-maps &lt;cache&gt; &lt;s1 disc&gt; &lt;s2 disc&gt; &lt;s3 disc&gt; &lt;repo&gt; &lt;out folder&gt; [level ...]</c>: every level from above.</summary>
internal static partial class PlacesLab
{
    public static List<PlaceLevel> Levels(string cache, string s1, string s2, string s3, string repo, IReadOnlyCollection<string> only)
    {
        var catalog = LevelCatalog.Load(repo);
        var inputs = new SceneryInputs(cache, s1 == "-" ? null : s1, s2 == "-" ? null : s2, s3 == "-" ? null : s3);
        string N(string s) => new string([.. s.Where(char.IsLetterOrDigit)]).ToLowerInvariant();
        var wanted = only.Select(o => o.Split(':')).ToList();
        bool Want(SceneryGame game, string level) => only.Count == 0 || wanted.Any(w => (w.Length == 1 || w[0] == game switch { SceneryGame.Spyro2 => "s2", SceneryGame.YearOfTheDragon => "s3", _ => "s1" }) && (w[^1] == "all" || N(w[^1]) == N(level)));
        // The levels as read are kept on disk (scratch only), so a later run reads the discs again only for what is missing.
        string kept = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(cache))!, "levels-" + SceneryLibrary.CurrentVersion);
        Directory.CreateDirectory(kept);
        string names = Path.Combine(kept, "all.txt");
        if (!File.Exists(names))
        {
            var jobs = PlaceLevel.All(catalog, inputs).ToList();
            var lines = new string?[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => { if (jobs[i]() is { } l) { Keep(l, Path.Combine(kept, FileKey(l) + ".level")); lines[i] = $"{(int)l.Game}\t{l.Level}\t{FileKey(l)}"; } });
            File.WriteAllLines(names, lines.OfType<string>());
        }
        return [.. File.ReadAllLines(names).Select(l => l.Split('\t')).Where(l => Want((SceneryGame)int.Parse(l[0]), l[1])).Select(l => Read(Path.Combine(kept, l[2] + ".level")))];
    }

    private static void Keep(PlaceLevel l, string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write((int)l.Game); w.Write(l.Level); w.Write(l.Name); w.Write(l.Index); w.Write(l.Entry); w.Write(l.UpSign);
        w.Write(l.Faces.Count);
        foreach (var f in l.Faces)
        {
            w.Write((byte)f.Corners.Length); w.Write((short)f.Picture); w.Write((byte)((f.TwoSided ? 1 : 0) | (f.FrontReversed ? 2 : 0) | (f.Solid ? 4 : 0)));
            foreach (var c in f.Corners) { w.Write(c.X); w.Write(c.Y); w.Write(c.Z); }
            foreach (var c in f.Paint) { w.Write(c.R); w.Write(c.G); w.Write(c.B); w.Write(c.A); }
        }
        var ids = l.Faces.Select(f => f.Picture).Distinct().Order().ToList();
        w.Write(ids.Count);
        foreach (int t in ids)
        {
            w.Write(t); w.Write(l.Usable(t)); var p = l.Pixels(t); w.Write(p?.Length ?? 0);
            if (p != null) foreach (var c in p) { w.Write(c.R); w.Write(c.G); w.Write(c.B); w.Write(c.A); }
        }
    }

    private static PlaceLevel Read(string path)
    {
        using var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(path)));
        var game = (SceneryGame)r.ReadInt32(); string level = r.ReadString(), name = r.ReadString(); int index = r.ReadInt32(), entry = r.ReadInt32(), up = r.ReadInt32();
        var faces = new List<CutFace>(); int n = r.ReadInt32();
        for (int k = 0; k < n; k++)
        {
            int c = r.ReadByte(), t = r.ReadInt16(), flags = r.ReadByte();
            var corners = new Vector3f[c]; for (int i = 0; i < c; i++) corners[i] = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var paint = new ColorRgba[c]; for (int i = 0; i < c; i++) paint[i] = new(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            faces.Add(new(corners, t, paint, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0));
        }
        var usable = new HashSet<int>(); var pixels = new Dictionary<int, Rgba32[]?>();
        n = r.ReadInt32();
        for (int k = 0; k < n; k++)
        {
            int t = r.ReadInt32(); if (r.ReadBoolean()) usable.Add(t); int len = r.ReadInt32();
            var p = new Rgba32[len]; for (int i = 0; i < len; i++) p[i] = new(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            pixels[t] = len == 0 ? null : p;
        }
        return new() { Game = game, Level = level, Name = name, Index = index, Entry = entry, UpSign = up, Faces = faces, Usable = usable.Contains, Pixels = t => pixels.GetValueOrDefault(t) };
    }

    public static string FileKey(PlaceLevel l) => (l.Game switch { SceneryGame.Spyro2 => "s2-", SceneryGame.YearOfTheDragon => "s3-", _ => "s1-" }) + new string([.. l.Level.Where(char.IsLetterOrDigit)]).ToLowerInvariant();

    public static int Maps(string[] a)
    {
        string folder = a[6]; Directory.CreateDirectory(folder);
        var levels = Levels(a[1], a[2], a[3], a[4], a[5], a[7..]);
        Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 3 }, l =>
        {
            float x0 = l.Faces.Min(f => f.Corners.Min(c => c.X)) - 100, x1 = l.Faces.Max(f => f.Corners.Max(c => c.X)) + 100, y0 = l.Faces.Min(f => f.Corners.Min(c => c.Y)) - 100, y1 = l.Faces.Max(f => f.Corners.Max(c => c.Y)) + 100;
            double scale = Math.Min(0.16, 1500.0 / Math.Max(x1 - x0, y1 - y0));
            var v = new PlacesView((int)((x1 - x0) * scale), (int)((y1 - y0) * scale));
            v.Map(l.Faces, l.UpSign, l.Pixels, x0, y0, scale);
            for (int x = (int)Math.Ceiling(x0 / 1000) * 1000; x < x1; x += 1000) { v.Line((x - x0) * scale, 0, (x - x0) * scale, v.H, new(255, 255, 255, 255)); v.Text((x - x0) * scale + 3, 3, (x / 1000).ToString(), new(255, 255, 0, 255), 3); }
            for (int y = (int)Math.Ceiling(y0 / 1000) * 1000; y < y1; y += 1000) { v.Line(0, v.H - (y - y0) * scale, v.W, v.H - (y - y0) * scale, new(255, 255, 255, 255)); v.Text(3, v.H - (y - y0) * scale + 3, (y / 1000).ToString(), new(0, 255, 255, 255), 3); }
            v.Save(Path.Combine(folder, FileKey(l) + ".png"));
            double floor = l.Faces.Where(f => l.UpSign * SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.7).Sum(f => SceneryCutter.Area(f.Corners));
            lock (levels) Console.WriteLine($"{FileKey(l)} {l.Name}: {l.Faces.Count} faces, {l.Faces.Count(f => f.Solid)} solid, x {x0 + 100:0}..{x1 - 100:0} y {y0 + 100:0}..{y1 - 100:0} z {l.Faces.Min(f => f.Corners.Min(c => c.Z)):0}..{l.Faces.Max(f => f.Corners.Max(c => c.Z)):0}, floor {floor / 1e6:0.0}M, textures {l.Faces.Select(f => f.Picture).Distinct().Count()} usable {l.Faces.Select(f => f.Picture).Distinct().Count(l.Usable)}, faces unusable {l.Faces.Count(f => !l.Usable(f.Picture))}");
        });
        return 0;
    }

    /// <summary><c>--places-find &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out folder&gt; [level ...]</c>: the levels' rooms as the finder
    /// tells them apart, drawn over the maps with their numbers, and a list of them.</summary>
    public static int Find(string[] a)
    {
        string folder = a[6]; Directory.CreateDirectory(folder);
        var levels = Levels(a[1], a[2], a[3], a[4], a[5], a[7..]);
        Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 3 }, l =>
        {
            var find = new PlaceFinder(l);
            float x0 = l.Faces.Min(f => f.Corners.Min(c => c.X)) - 100, x1 = l.Faces.Max(f => f.Corners.Max(c => c.X)) + 100, y0 = l.Faces.Min(f => f.Corners.Min(c => c.Y)) - 100, y1 = l.Faces.Max(f => f.Corners.Max(c => c.Y)) + 100;
            double scale = Math.Min(0.16, 1500.0 / Math.Max(x1 - x0, y1 - y0));
            var v = new PlacesView((int)((x1 - x0) * scale), (int)((y1 - y0) * scale));
            v.Map(l.Faces, l.UpSign, l.Pixels, x0, y0, scale);
            var parts = find.Parts.Where(p => p.Nodes.Count * PlaceFinder.Cell * PlaceFinder.Cell >= 200_000).ToList();
            var lines = new List<string>();
            foreach (var p in parts)
            {
                int hash = p.Id * 7919 + 13;
                var colour = new Rgba32((byte)(80 + hash % 176), (byte)(80 + hash / 7 % 176), (byte)(80 + hash / 53 % 176), 255);
                foreach (int n in p.Nodes)
                    if (find.Near[n].Count < 4 || find.Near[n].Any(m => find.Region[m] != p.Id))
                    {
                        var (x, y, _) = find.Pos(n);
                        bool neck = find.Near[n].Any(m => find.Region[m] != p.Id);
                        v.Dot((x - x0) * scale, v.H - (y - y0) * scale, neck ? 2 : 1, neck ? new Rgba32(255, 255, 255, 255) : colour);
                    }
                var (tx, ty, tz) = find.Pos(p.Top);
                v.Text((tx - x0) * scale - 6, v.H - (ty - y0) * scale - 6, p.Id.ToString(), new(255, 255, 0, 255), 3);
                double cx = p.Nodes.Average(n => find.Pos(n).X), cy = p.Nodes.Average(n => find.Pos(n).Y), far = p.Nodes.Max(n => Math.Sqrt(Math.Pow(find.Pos(n).X - cx, 2) + Math.Pow(find.Pos(n).Y - cy, 2)));
                lines.Add($"{FileKey(l)} {p.Id}: at {tx:0},{ty:0},{tz:0} area {p.Nodes.Count * PlaceFinder.Cell * PlaceFinder.Cell / 1e6:0.00}M peak {p.Peak:0} far {far:0} z {p.Nodes.Min(n => find.Nodes[n].Z):0}..{p.Nodes.Max(n => find.Nodes[n].Z):0} necks {string.Join(" ", p.Necks.OrderByDescending(n => n.Value.Count).Select(n => $"{n.Key}:{n.Value.Select(e => e.A).Distinct().Count() * PlaceFinder.Cell:0}"))}");
            }
            v.Save(Path.Combine(folder, FileKey(l) + ".png"));
            File.WriteAllLines(Path.Combine(folder, FileKey(l) + ".txt"), lines);
            lock (levels) foreach (var line in lines) Console.WriteLine(line);
        });
        return 0;
    }

    /// <summary><c>--places-vram &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out folder&gt;</c>: how many different pictures a built Spyro the
    /// Dragon level holds with the objects' share kept free, in a new level and in each level's place.</summary>
    public static async Task<int> Vram(string[] a)
    {
        var catalog = LevelCatalog.Load(a[5]);
        var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!;
        var lib = new Spyro.Editor.Core.Universal.UniversalSourceLibrary(a[2], catalog);
        var slots = Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(lib, catalog, catalog.Levels.Select(l => l.Key), a[2]).ToList();
        Console.WriteLine($"{slots.Count} carrier slots");
        var pictures = library.Pictures.Where(p => p.Game != SceneryGame.SpyroTheDragon && library.PicturePath(p) is { } f && File.Exists(f)).OrderBy(p => (p.Key.GetHashCode(StringComparison.Ordinal) * 7919L) & 0xFFFF).ThenBy(p => p.Key, StringComparer.Ordinal).ToList();
        foreach (string? place in new string?[] { null, "stonehill", "icecavern", "treetops", "townsquare", "darkhollow", "magiccrafters", "mistybog" })
            foreach (int n in new[] { 40, 50, 60, 70, 80, 90 })
            {
                var materials = pictures.Take(n).Select((p, k) => new AuthoredMaterial(slots[k].Wad, slots[k].Id) { Image = Path.GetFullPath(library.PicturePath(p)!) }).ToList();
                string? why = await RandomLevelTextureCheck.CheckAsync(a[2], catalog, materials, place);
                Console.WriteLine($"{place ?? "new level"} {n}: {why ?? "fit"}");
                if (why != null) break;
            }
        return 0;
    }

    private static readonly Rgba32 Red = new(255, 60, 60, 255), Green = new(60, 255, 90, 255), Blue = new(90, 160, 255, 255), White = new(255, 255, 255, 255), Yellow = new(255, 240, 80, 255);

    /// <summary>One place drawn: from above in its level's colours with its outline (walls blue, floor's edges red, openings
    /// green), and from Spyro's eye height inside, turning, and from each opening looking in.</summary>
    public static PlacesView Card(PlaceLevel l, PlaceFinder find, PlaceDefinition def, PlaceCutter.Result cut, int w, int h, string label)
    {
        var faces = cut.Faces.Select(f => l.Faces[f]).ToList();
        var all = new PlacesView(w * 4, h * 2, new(20, 20, 26, 255));
        double x0 = cut.Outline.Min(e => e.A.X) - 40, x1 = cut.Outline.Max(e => e.A.X) + 40, y0 = cut.Outline.Min(e => e.A.Y) - 40, y1 = cut.Outline.Max(e => e.A.Y) + 40;
        double scale = Math.Min(w / (x1 - x0), h / (y1 - y0));
        var top = new PlacesView(w, h);
        top.Map(faces, l.UpSign, l.Pixels, x0, y0, scale);
        foreach (var e in cut.Outline) top.Line((e.A.X - x0) * scale, h - (e.A.Y - y0) * scale, (e.B.X - x0) * scale, h - (e.B.Y - y0) * scale, e.On ? Green : e.Floor ? Red : Blue, 1);
        foreach (var o in cut.Openings) top.Line((o.Middle.X - x0) * scale, h - (o.Middle.Y - y0) * scale, (o.Middle.X + 90 * o.Dx - x0) * scale, h - (o.Middle.Y + 90 * o.Dy - y0) * scale, Yellow, 1);
        top.Text(4, 4, label, Yellow, 2);
        all.Paste(top, 0, 0);
        // Inside: from the floor's most open point, four ways; from each opening in.
        int open = cut.Nodes.OrderByDescending(n => find.Room[n]).First();
        var (ox, oy, oz) = find.Pos(open);
        for (int k = 0; k < 3; k++)
        {
            double a = 2 * Math.PI * k / 3 + 0.4;
            // Back from the middle, as his camera stands.
            var eye = new Vector3f((float)(ox - 120 * Math.Cos(a)), (float)(oy - 120 * Math.Sin(a)), (float)(oz + 130));
            var v = new PlacesView(w, h, new(90, 120, 180, 255));
            v.Look(faces, l.UpSign, l.Pixels, eye, new((float)(ox + 300 * Math.Cos(a)), (float)(oy + 300 * Math.Sin(a)), (float)(oz + 90)), 1.15);
            all.Paste(v, (k + 1) * w, 0);
        }
        // A bird's view from over one side.
        var bird = new PlacesView(w, h, new(90, 120, 180, 255));
        double size = Math.Max(x1 - x0, y1 - y0);
        bird.Look(faces, l.UpSign, l.Pixels, new((float)(cut.Middle.X - 0.75 * size), (float)(cut.Middle.Y - 0.5 * size), (float)(cut.Base + 0.75 * size)), new((float)cut.Middle.X, (float)cut.Middle.Y, (float)cut.Base), 0.95);
        all.Paste(bird, 0, h);
        for (int k = 0; k < 3; k++)
        {
            var v = new PlacesView(w, h, new(90, 120, 180, 255));
            if (k < cut.Openings.Count)
            {
                var o = cut.Openings[k];
                v.Look(faces, l.UpSign, l.Pixels, new(o.Middle.X + 200 * o.Dx, o.Middle.Y + 200 * o.Dy, o.Middle.Z + 130), new(o.Middle.X - 300 * o.Dx, o.Middle.Y - 300 * o.Dy, o.Middle.Z + 90), 1.15);
            }
            all.Paste(v, (k + 1) * w, h);
        }
        return all;
    }

    /// <summary><c>--places-cards &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out folder&gt; [level ...]</c>: every room the finder tells
    /// apart that is of a size for a random level, cut out and drawn (<see cref="Card"/>).</summary>
    public static int Cards(string[] a)
    {
        string folder = a[6]; Directory.CreateDirectory(folder);
        var levels = Levels(a[1], a[2], a[3], a[4], a[5], a[7..]);
        Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 3 }, l =>
        {
            var find = new PlaceFinder(l);
            foreach (var p in find.Parts.Where(p => p.Nodes.Count * PlaceFinder.Cell * PlaceFinder.Cell is >= 250_000 and <= 3_200_000 && p.Peak >= 120))
            {
                var (x, y, z) = find.Pos(p.Top);
                var def = new PlaceDefinition(l.Game, l.Level, p.Id.ToString(), [((int)x, (int)y, (int)z)]);
                string? wrong = null;
                var cut = PlaceCutter.Cut(find, def, w => wrong = w);
                string key = $"{FileKey(l)}-{p.Id:00}";
                if (cut == null) { lock (levels) Console.WriteLine($"{key}: {wrong}"); continue; }
                double floorArea = p.Nodes.Count * PlaceFinder.Cell * PlaceFinder.Cell / 1e6;
                double length = cut.Outline.Sum(e => Math.Sqrt(Math.Pow(e.B.X - e.A.X, 2) + Math.Pow(e.B.Y - e.A.Y, 2)));
                double wall = cut.Outline.Where(e => !e.Floor && e.TopA - cut.Base > 90).Sum(e => Math.Sqrt(Math.Pow(e.B.X - e.A.X, 2) + Math.Pow(e.B.Y - e.A.Y, 2))) / length;
                int textures = cut.Faces.Select(f => l.Faces[f].Picture).Distinct().Count();
                double span = Math.Max(cut.Outline.Max(e => e.A.X) - cut.Outline.Min(e => e.A.X), cut.Outline.Max(e => e.A.Y) - cut.Outline.Min(e => e.A.Y));
                lock (levels) Console.WriteLine($"{key}: at {x:0},{y:0},{z:0} floor {floorArea:0.00}M span {span:0} faces {cut.Faces.Count} textures {textures} walled {wall:0.00} openings {string.Join(" ", cut.Openings.Select(o => $"{o.Width:0}"))} rim {cut.Rim.Length}");
                Card(l, find, def, cut, 380, 285, $"{p.Id}").Save(Path.Combine(folder, key + ".png"));
            }
        });
        return 0;
    }

    /// <summary>The places named (a level and a room's number, "s1:darkhollow/2"), cut from the levels kept in the lab's folder, and the
    /// library with their pictures.</summary>
    public static (PlaceDeal Deal, SceneryLibrary Library) Deal(SceneryLibrary library, string cache, string s1, string s2, string s3, string repo, IReadOnlyList<string> names)
    {
        var pictures = new SceneryLibrary.PicturesOf(library);
        var places = new List<RealPlace>();
        foreach (string name in names)
        {
            var parts = name.Split('/');
            var level = Levels(cache, s1, s2, s3, repo, [parts[0]]).Single();
            var find = new PlaceFinder(level);
            var part = find.Parts.Single(p => p.Id == int.Parse(parts[1]));
            var (x, y, z) = find.Pos(part.Top);
            var def = new PlaceDefinition(level.Game, level.Level, "room " + part.Id, [((int)x, (int)y, (int)z)]);
            var cut = PlaceCutter.Cut(find, def, w => Console.WriteLine($"{name}: {w}"));
            if (cut == null) continue;
            var place = PlaceCutter.Make(find, def, cut, t => pictures.Of(level, t), t => SceneryLibrary.PicturesOf.Average(level, t), w => Console.WriteLine($"{name}: {w}"));
            if (place == null) continue;
            Console.WriteLine($"{name}: {place.Faces.Count} faces, {place.Pictures.Count} pictures, up {level.UpSign}, radius {place.Radius:0}, openings {string.Join(" ", place.Openings.Select((o, i) => $"{o.Width:0}@{o.Middle.Z:0}[{string.Concat(place.Through[i].Select(t => t ? '1' : '0'))}]"))}");
            // How clear the ground is straight out of each opening (the place's own edge beside the way): at 200, 350, 500 and 800.
            var edge = place.Rim.Select(r => ((double)r.At.X, (double)r.At.Y)).ToArray();
            foreach (var o in place.Openings)
                Console.WriteLine($"   opening {o.Width:0} at {o.Middle.X:0},{o.Middle.Y:0} looking {Math.Atan2(o.Dy, o.Dx) * 180 / Math.PI:0} front {o.Front:0}: clear {string.Join(" ", new[] { 200, 350, 500, 800 }.Select(d => TerrainHull.Distance(edge, o.Middle.X + o.Dx * d, o.Middle.Y + o.Dy * d).ToString("0")))}");
            if (Environment.GetEnvironmentVariable("PLACES_EDGE") != null) Console.WriteLine("   edge " + string.Join(" ", place.Rim.Select(r => $"{r.At.X:0},{r.At.Y:0},{r.At.Z:0}{(r.Floor ? "f" : "")}")));
            places.Add(place);
        }
        return (new(places), pictures.Library());
    }

    /// <summary>A made level drawn: from above, and from Spyro's camera along its ways.</summary>
    public static void Draw(RandomLevelResult result, SceneryLibrary? library, LevelCatalog catalog, string cache, string path)
    {
        var (faces, Pixels) = Shown(result, catalog, cache);
        double x0 = faces.Min(f => f.Corners.Min(c => c.X)), x1 = faces.Max(f => f.Corners.Max(c => c.X)), y0 = faces.Min(f => f.Corners.Min(c => c.Y)), y1 = faces.Max(f => f.Corners.Max(c => c.Y));
        double scale = Math.Min(1400 / (x1 - x0), 1400 / (y1 - y0));
        var map = new PlacesView((int)((x1 - x0) * scale), (int)((y1 - y0) * scale));
        map.Map(faces, 1, Pixels, x0, y0, scale);
        // (Solid ground flat enough to stand on: how near a hole is to it says whether Spyro can come to it.)
        var flat = faces.Where(f => f.Solid && SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.9).Select(f => f.Corners.Select(c => ((double)c.X, (double)c.Y)).ToArray()).Select(c => Enumerable.Range(0, c.Length).Sum(k => c[k].Item1 * c[(k + 1) % c.Length].Item2 - c[(k + 1) % c.Length].Item1 * c[k].Item2) < 0 ? [.. c.Reverse()] : c).ToList();
        // (Where it is: inside a place's own edge, less than nothing; in the seam, up to about its margin; further out, in the made land.)
        string Side(double x, double y)
        {
            if (result.Report.Places.Count == 0) return "";
            var p = result.Report.Places.MinBy(p => p.Where!.Sdf(x, y))!; double door = p.Where!.Used.Select(u => p.Where.Opening(u.Opening)).Select(o => Math.Sqrt((o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y))).DefaultIfEmpty(9999).Min();
            return $", {p.Where.Sdf(x, y):0} from the edge of {p.Name}, {door:0} from its opening";
        }
        foreach (var (hx, hy, area) in Holes(faces)) { double near = flat.Min(f => TerrainHull.Distance(f, hx, hy)); Console.WriteLine($"hole at {hx:0},{hy:0}: {area:0} square units, {near:0} from ground to stand on{Side(hx, hy)}{(near < 90 && area > 200 ? " <--" : "")}"); map.Dot((hx - x0) * scale, map.H - (hy - y0) * scale, 6, new(255, 0, 255, 255)); }
        var s = result.Scene.Spawn;
        map.Dot((s.X - x0) * scale, map.H - (s.Y - y0) * scale, 5, Red);
        int number = 0;
        var links = result.Report.Links;
        foreach (var l in links)
        {
            map.Line((l.From.X - x0) * scale, map.H - (l.From.Y - y0) * scale, (l.To.X - x0) * scale, map.H - (l.To.Y - y0) * scale, Yellow);
            map.Text((l.From.X - x0) * scale, map.H - (l.From.Y - y0) * scale, (number++).ToString(), White, 2);
        }
        map.Save(path + "-map.png");
        Sky(result, faces, Pixels, path);
        Seen(result, faces);
        // PLACES_ZOOM=<x>,<y>,<size>;...: parts of the map larger, and each seen from above at a slant from four sides.
        if (Environment.GetEnvironmentVariable("PLACES_ZOOM") is { Length: > 0 } zooms)
        {
            var spots = zooms.Split(';').Select(z => z.Split(',').Select(double.Parse).ToArray()).ToList();
            var zoomed = new PlacesView(5 * 400, spots.Count * 400);
            for (int k = 0; k < spots.Count; k++)
            {
                double zx = spots[k][0], zy = spots[k][1], size = spots[k][2];
                var near = new PlacesView(400, 400);
                near.Map(faces, 1, Pixels, zx - size / 2, zy - size / 2, 400 / size);
                foreach (var f in faces) for (int i = 0; i < f.Corners.Length; i++) { var p = f.Corners[i]; var q = f.Corners[(i + 1) % f.Corners.Length]; near.Line((p.X - zx + size / 2) * 400 / size, 400 - (p.Y - zy + size / 2) * 400 / size, (q.X - zx + size / 2) * 400 / size, 400 - (q.Y - zy + size / 2) * 400 / size, new(255, 255, 255, 120)); }
                zoomed.Paste(near, 0, k * 400);
                double z = faces.Where(f => SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.5).MinBy(f => Math.Pow(f.Corners.Average(c => c.X) - zx, 2) + Math.Pow(f.Corners.Average(c => c.Y) - zy, 2))!.Corners.Average(c => c.Z);
                for (int i = 0; i < 4; i++)
                {
                    double turn = i * Math.PI / 2 + 0.4;
                    var v = new PlacesView(400, 400, new(255, 0, 255, 255));
                    v.Look(faces, 1, Pixels, new((float)(zx - size * 0.55 * Math.Cos(turn)), (float)(zy - size * 0.55 * Math.Sin(turn)), (float)(z + 0.5 * size)), new((float)zx, (float)zy, (float)z), 1.0);
                    zoomed.Paste(v, (i + 1) * 400, k * 400);
                }
            }
            zoomed.Save(path + "-zoom.png");
        }
        // Along the ways: from behind and over Spyro where each starts, looking on.
        const int w = 512, h = 384;
        var eyes = new List<(Vector3f Eye, Vector3f At)>();
        void See(Vector3f from, Vector3f to)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)); dx /= d; dy /= d;
            eyes.Add((new((float)(from.X - 240 * dx), (float)(from.Y - 240 * dy), from.Z + 170), new((float)(from.X + 300 * dx), (float)(from.Y + 300 * dy), from.Z + 90)));
        }
        double angle = result.Scene.Heading * Math.PI / 128;
        See(s, new((float)(s.X + 400 * Math.Cos(angle)), (float)(s.Y + 400 * Math.Sin(angle)), s.Z));
        foreach (var l in links) { See(l.From, l.To); See(l.To, l.From); }
        int cols = 5, rows = (Math.Min(eyes.Count, 30) + cols - 1) / cols;
        var sheet = new PlacesView(cols * w, rows * h);
        for (int k = 0; k < Math.Min(eyes.Count, 30); k++)
        {
            var v = new PlacesView(w, h, new(110, 140, 200, 255));
            v.Look(faces, 1, Pixels, eyes[k].Eye, eyes[k].At, 1.0);
            v.Text(4, 4, k == 0 ? "start" : $"{(k - 1) / 2}{((k - 1) % 2 == 0 ? "" : " back")}", Yellow, 2);
            sheet.Paste(v, k % cols * w, k / cols * h);
        }
        sheet.Save(path + "-views.png");
    }

    /// <summary><c>--places-level &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out&gt; &lt;seed&gt; &lt;style&gt; &lt;size&gt; &lt;look or -&gt; &lt;place&gt; ...</c>: a level made
    /// of the places named, drawn (<see cref="Draw"/>), without a disc.</summary>
    public static int Level(string[] a)
    {
        var catalog = LevelCatalog.Load(a[5]);
        var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!;
        // ("many" or "some" in place of places: dealt as the editor does.)
        PlacesMix asked = PlacesMix.None; bool dealt = a.Length == 12 && Enum.TryParse(a[11], true, out asked); PlacesMix mix = dealt ? asked : PlacesMix.None;
        // (Or kept places by a part of their id: =castle court,=tea garden.)
        bool named = a.Length > 11 && a[11].StartsWith('=');
        var (deal, full) = dealt ? (new PlaceDeal([]), library) : named ? (new PlaceDeal([.. a[11..].Select(n => library.Places.First(p => p.Id.Contains(n[1..], StringComparison.OrdinalIgnoreCase)))]), library) : Deal(library, a[1], a[2], a[3], a[4], a[5], a[11..]);
        string output = Path.GetFullPath(a[6]); Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var options = new RandomLevelOptions { Seed = long.Parse(a[7]), Style = Enum.Parse<LevelStyle>(a[8]), Size = Enum.Parse<LevelSize>(a[9]), Theme = a[10] == "-" ? null : a[10], Places = mix, Looks = dealt && a[10] == "-" ? LookGames.AllGames : null, SceneryFrom = dealt || named ? SceneryFrom.AllGames : new RandomLevelOptions().SceneryFrom, GivenPlaces = deal.Places.Count == 0 ? null : deal };
        // (Slots enough for any number of pictures; only drawn, never built.)
        var carriers = new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(Path.GetDirectoryName(output)!, "pictures"));
        SpyroPlanner.JoinOff = Environment.GetEnvironmentVariable("PLACES_JOIN") == "0";
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = RandomLevelGenerator.Generate(options, catalog, carriers, int.TryParse(Environment.GetEnvironmentVariable("PLACES_BUDGET"), out int textures) ? textures : RandomLevelGenerator.TextureBudget, compile: Environment.GetEnvironmentVariable("PLACES_COMPILE") != "0", source: RandomLevelCases.LookSource(), scenery: full, looks: RandomLevelCases.Looks());
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:0.0} s; {result.Report.Faces} faces, {result.Materials.Count} materials, unreached {result.Report.Unreached}/{result.Report.RequiredFloors}, no way back {result.Report.NoWayBack}, attempts {result.Report.Attempts}, layout {result.Report.Layout}");
        foreach (string note in result.Report.Notes) Console.WriteLine("note: " + note);
        // PLACES_AT=x,y;…: every face over a point, with whether it is solid.
        foreach (var spot in (Environment.GetEnvironmentVariable("PLACES_AT") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var q = spot.Split(','); double px = double.Parse(q[0]) + 0.37, py = double.Parse(q[1]) + 0.61;
            foreach (var f in result.Scene.Surfaces)
            {
                bool In(int k) { var (c, d) = (f.Vertices[k], f.Vertices[(k + 1) % f.Vertices.Length]); return (d.X - c.X) * (py - c.Y) - (d.Y - c.Y) * (px - c.X) >= 0; }
                bool all = Enumerable.Range(0, f.Vertices.Length).All(In), noneOf = !Enumerable.Range(0, f.Vertices.Length).Any(In);
                if (all || noneOf) Console.WriteLine($"at {spot}: up {SceneryCutter.Up(f.Vertices, f.FrontReversed):0.00} z {f.Vertices.Min(v => v.Z):0}..{f.Vertices.Max(v => v.Z):0} {(f.NoCollision ? "NOT SOLID" : "solid")} two-sided {f.TwoSided} kind {f.Kind} {f.Id}");
            }
        }
        Console.WriteLine(result.Report.Summary);
        foreach (var p in result.Report.Places) Console.WriteLine($"place: {p.Id} at {p.At.X:0},{p.At.Y:0},{p.At.Z:0}");
        var walk = Route(result, output + ".route.json"); { var (shown, pixels) = Shown(result, catalog, a[1]); Along(result, shown, pixels, walk, output); }
        Draw(result, full, catalog, a[1], output);
        return 0;
    }

    /// <summary>Holes in a level seen from above: spots (8 apart) inside its land with no face over or under them that looks up.</summary>
    public static List<(double X, double Y, double Area)> Holes(List<CutFace> faces)
    {
        const double cell = 8;
        double x0 = faces.Min(f => f.Corners.Min(c => c.X)) - 3 * cell, x1 = faces.Max(f => f.Corners.Max(c => c.X)) + 3 * cell, y0 = faces.Min(f => f.Corners.Min(c => c.Y)) - 3 * cell, y1 = faces.Max(f => f.Corners.Max(c => c.Y)) + 3 * cell;
        int nx = (int)((x1 - x0) / cell) + 1, ny = (int)((y1 - y0) / cell) + 1;
        var on = new bool[nx * ny];
        foreach (var f in faces)
        {
            if (SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.02 && !f.TwoSided) continue;
            var c = f.Corners;
            for (int t = 2; t < c.Length; t++)
            {
                var (a, b, d) = (c[0], c[t - 1], c[t]);
                double area = (b.X - a.X) * (double)(d.Y - a.Y) - (b.Y - a.Y) * (double)(d.X - a.X); if (Math.Abs(area) < 1) continue;
                for (int j = (int)((Math.Min(a.Y, Math.Min(b.Y, d.Y)) - y0) / cell); j <= (int)((Math.Max(a.Y, Math.Max(b.Y, d.Y)) - y0) / cell) + 1; j++)
                    for (int i = (int)((Math.Min(a.X, Math.Min(b.X, d.X)) - x0) / cell); i <= (int)((Math.Max(a.X, Math.Max(b.X, d.X)) - x0) / cell) + 1; i++)
                    {
                        double x = x0 + i * cell, y = y0 + j * cell, e = 0.6 * Math.Sqrt(Math.Abs(area));
                        double u = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) * Math.Sign(area), v = ((d.X - b.X) * (y - b.Y) - (d.Y - b.Y) * (x - b.X)) * Math.Sign(area), w = ((a.X - d.X) * (y - d.Y) - (a.Y - d.Y) * (x - d.X)) * Math.Sign(area);
                        if (u >= -e && v >= -e && w >= -e && i >= 0 && j >= 0 && i < nx && j < ny) on[j * nx + i] = true;
                    }
            }
        }
        var seen = new bool[nx * ny]; var holes = new List<(double, double, double)>();
        for (int s = 0; s < on.Length; s++)
        {
            if (on[s] || seen[s]) continue;
            var part = new List<int> { s }; seen[s] = true; bool edge = false;
            for (int k = 0; k < part.Count; k++)
            {
                int i = part[k] % nx, j = part[k] / nx;
                if (i == 0 || j == 0 || i == nx - 1 || j == ny - 1) { edge = true; }
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= nx || b >= ny) continue;
                    int m = b * nx + a; if (!on[m] && !seen[m]) { seen[m] = true; part.Add(m); }
                }
            }
            if (!edge) holes.Add((x0 + part.Average(m => m % nx) * cell, y0 + part.Average(m => m / nx) * cell, part.Count * cell * cell));
        }
        return holes;
    }

    /// <summary><c>--places-holes &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out&gt; &lt;place&gt; ...</c>: the holes in each place's own faces seen from above: those its
    /// level has there too, and what is over the others in the level that the cut left out.</summary>
    public static int CutHoles(string[] a)
    {
        foreach (string name in a[7..])
        {
            var parts = name.Split('/');
            var level = Levels(a[1], a[2], a[3], a[4], a[5], [parts[0]]).Single();
            var find = new PlaceFinder(level);
            foreach (var part in find.Parts.Where(p => parts.Length < 2 || p.Id == int.Parse(parts[1])))
            {
                var (x, y, z) = find.Pos(part.Top);
                var cut = PlaceCutter.Cut(find, new(level.Game, level.Level, "room " + part.Id, [((int)x, (int)y, (int)z)]), _ => { });
                if (cut == null) continue;
                var outline = cut.Outline.Select(e => ((double)e.A.X, (double)e.A.Y)).ToArray();
                double Total(IEnumerable<int> of) => Holes([.. of.Select(f => level.UpSign < 0 ? level.Faces[f] with { FrontReversed = !level.Faces[f].FrontReversed } : level.Faces[f])]).Where(h => TerrainHull.Distance(outline, h.X, h.Y) < 0).Sum(h => h.Area);
                var kept = cut.Faces.ToHashSet();
                // The level's faces that look up inside the outline and are not in the cut, by why.
                var left = Enumerable.Range(0, level.Faces.Count).Where(f => !kept.Contains(f) && level.UpSign * SceneryCutter.Up(level.Faces[f].Corners, level.Faces[f].FrontReversed) > 0.3
                    && TerrainHull.Distance(outline, level.Faces[f].Corners.Average(c => c.X), level.Faces[f].Corners.Average(c => c.Y)) < -4).ToList();
                Console.WriteLine($"{name} room {part.Id}: holes in the cut {Total(cut.Faces):0}, with the left-out faces {Total(cut.Faces.Concat(left)):0}, in the whole level {Total(Enumerable.Range(0, level.Faces.Count)):0}; left out {left.Count}");
                if (parts.Length > 1)
                    foreach (int f in left.Take(12))
                    {
                        var c = level.Faces[f].Corners; int on = Enumerable.Range(0, find.Nodes.Count).Count(n => find.Nodes[n].Face == f);
                        Console.WriteLine($"   face {f}: {c.Length} corners at {c.Average(p => p.X):0},{c.Average(p => p.Y):0},{c.Average(p => p.Z):0}, area {SceneryCutter.Area(c):0}, floor points {on}, solid {level.Faces[f].Solid}");
                    }
            }
        }
        return 0;
    }

    /// <summary>A walk over a made level's solid faces, found by the floor alone (nothing of the plan): from the start to every place and
    /// every way's ends and back to the start, as points for the pad, written as JSON; says what the walk cannot come to.</summary>
    public static List<Vector3f> Route(RandomLevelResult result, string path)
    {
        var faces = result.Scene.Surfaces.Select(f => new CutFace(f.Vertices, 0, [.. f.Vertices.Select(_ => f.Color)], f.TwoSided, f.FrontReversed, !f.NoCollision && f.Kind == null)).ToList();
        var find = new PlaceFinder(new PlaceLevel { Game = SceneryGame.SpyroTheDragon, Level = "made", Name = "made", Index = 0, Entry = 0, Faces = faces, UpSign = 1, Usable = _ => true, Pixels = _ => null });
        var spawn = result.Scene.Spawn;
        int start = find.NodeAt(spawn.X, spawn.Y, spawn.Z, 300);
        if (start < 0) { Console.WriteLine("route: no floor under the start"); return []; }
        var stops = new List<(string Name, Vector3f At)>();
        foreach (var p in result.Report.Places) stops.Add(($"{p.Name} of {p.LevelName}", p.At));
        int number = 0;
        foreach (var l in result.Report.Links) { stops.Add(($"link {number} from", l.From)); stops.Add(($"link {number} to", l.To)); number++; }
        var steep = faces.Select(f => SceneryCutter.Up(f.Corners, f.FrontReversed) < 0.915).ToArray();
        // Steps up cost a jump and are kept few; the middle of the floor is preferred to its edges.
        (Dictionary<int, double> Far, Dictionary<int, int> Back) From(int s)
        {
            var far = new Dictionary<int, double> { [s] = 0 }; var back = new Dictionary<int, int>(); var queue = new PriorityQueue<int, double>(); queue.Enqueue(s, 0);
            while (queue.TryDequeue(out int n, out double d))
            {
                if (d > far[n]) continue;
                foreach (int m in find.Near[n])
                {
                    // (Uphill he walks slopes of up to about 22 degrees; steeper ground is a bank, not a way.)
                    if (find.Nodes[m].Z > find.Nodes[n].Z + 4 && steep[find.Nodes[m].Face]) continue;
                    double up = find.Nodes[m].Z - find.Nodes[n].Z, e = d + PlaceFinder.Cell * (1 + 40 / Math.Max(16, find.Room[m])) + (up > 24 ? 400 : 0);
                    if (!far.TryGetValue(m, out double o) || e < o) { far[m] = e; back[m] = n; queue.Enqueue(m, e); }
                }
            }
            return (far, back);
        }
        var walked = new List<Vector3f>(); var legs = new List<object>(); var left = stops.Select(s => (s.Name, s.At, Node: find.NodeAt(s.At.X, s.At.Y, s.At.Z, 160))).ToList();
        foreach (var (name, at, node) in left.Where(l => l.Node < 0)) Console.WriteLine($"route: no floor at {name} ({at.X:0},{at.Y:0},{at.Z:0})");
        left.RemoveAll(l => l.Node < 0);
        int here = start;
        while (left.Count > 0)
        {
            var (far, back) = From(here);
            var next = left.Where(l => far.ContainsKey(l.Node)).OrderBy(l => far[l.Node]).FirstOrDefault();
            if (next.Name == null) break;
            legs.Add(Leg(next.Name, back, here, next.Node)); here = next.Node; left.Remove(next);
        }
        foreach (var l in left) Console.WriteLine($"route: {l.Name} is not walked to ({l.At.X:0},{l.At.Y:0},{l.At.Z:0})");
        // Where the walk stops: the walked floor nearest each of them, and the floor it cannot step on to there.
        if (left.Count > 0)
        {
            var (far, _) = From(here);
            foreach (var l in left)
            {
                var (nx, ny, nz) = find.Pos(l.Node);
                var seen = new HashSet<int> { l.Node }; var queue = new Queue<int>(seen); int edge = -1, into = -1;
                while (edge < 0 && queue.TryDequeue(out int n)) foreach (int m in find.Near[n]) { if (far.ContainsKey(m)) { edge = m; into = n; break; } if (seen.Add(m)) queue.Enqueue(m); }
                if (edge < 0) { int near = far.Keys.MinBy(n => { var p = find.Pos(n); return Math.Pow(p.X - nx, 2) + Math.Pow(p.Y - ny, 2) + Math.Pow(p.Z - nz, 2); }); Console.WriteLine($"route:   {seen.Count} points shut off; nearest walked {find.Pos(near)}, nearest of them {seen.Select(find.Pos).MinBy(p => Math.Pow(p.X - find.Pos(near).X, 2) + Math.Pow(p.Y - find.Pos(near).Y, 2) + Math.Pow(p.Z - find.Pos(near).Z, 2))}"); }
                else Console.WriteLine($"route:   stops at {find.Pos(edge)} before {find.Pos(into)}, up {SceneryCutter.Up(faces[find.Nodes[into].Face].Corners, faces[find.Nodes[into].Face].FrontReversed):0.00}");
            }
        }
        var home = From(here);
        if (home.Far.ContainsKey(start)) legs.Add(Leg("back to the start", home.Back, here, start)); else Console.WriteLine("route: no walk back to the start");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { start = new[] { spawn.X, spawn.Y, spawn.Z }, legs }));
        Console.WriteLine($"route: {legs.Count} legs, {stops.Count - left.Count} of {stops.Count} stops walked to");
        return walked;

        object Leg(string name, Dictionary<int, int> back, int a, int b)
        {
            var line = new List<int> { b }; while (line[^1] != a) line.Add(back[line[^1]]);
            line.Reverse(); foreach (int n in line) { var p = find.Pos(n); walked.Add(new((float)p.X, (float)p.Y, (float)p.Z)); }
            var points = new List<double[]>();
            for (int k = 0; k < line.Count; k++)
                if (k == line.Count - 1 || k % 3 == 2 || k > 0 && Math.Abs(find.Nodes[line[k]].Z - find.Nodes[line[k - 1]].Z) > 24) { var p = find.Pos(line[k]); points.Add([Math.Round(p.X), Math.Round(p.Y), Math.Round(p.Z)]); }
            return new { name, points };
        }
    }

    /// <summary>What a ray from an eye comes to first among faces drawn towards it (their distance; the face), and the first back it
    /// passes through on the way (a face drawn only from its other side).</summary>
    private static (double Hit, int Face, double Back) Ray(List<CutFace> faces, List<int> of, int upSign, double ex, double ey, double ez, double dx, double dy, double dz)
    {
        double hit = double.MaxValue, back = double.MaxValue; int face = -1;
        foreach (int f in of)
        {
            var c = faces[f].Corners;
            for (int t = 2; t < c.Length; t++)
            {
                var (a, b, d) = (c[0], c[t - 1], c[t]);
                double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = d.X - a.X, vy = d.Y - a.Y, vz = d.Z - a.Z;
                double px = dy * vz - dz * vy, py = dz * vx - dx * vz, pz = dx * vy - dy * vx, det = ux * px + uy * py + uz * pz;
                if (Math.Abs(det) < 1e-6) continue;
                double tx = ex - a.X, ty = ey - a.Y, tz = ez - a.Z, u = (tx * px + ty * py + tz * pz) / det;
                if (u < 0 || u > 1) continue;
                double qx = ty * uz - tz * uy, qy = tz * ux - tx * uz, qz = tx * uy - ty * ux, v = (dx * qx + dy * qy + dz * qz) / det;
                if (v < 0 || u + v > 1) continue;
                double at = (vx * qx + vy * qy + vz * qz) / det;
                if (at < 1) continue;
                // (det > 0: the corners run counter-clockwise as the eye sees them.)
                bool front = det > 0 == (faces[f].FrontReversed ? upSign < 0 : upSign > 0);
                if (front || faces[f].TwoSided) { if (at < hit) { hit = at; face = f; } } else if (at < back) back = at;
            }
        }
        return (hit, face, back);
    }

    /// <summary><c>--places-score &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out.tsv&gt; [level] ...</c>: every room of the levels cut and measured: what is missing
    /// that its level showed from its floor, what is seen through, how much of it is built, its openings; one line each.</summary>
    public static int Score(string[] a)
    {
        var levels = Levels(a[1], a[2], a[3], a[4], a[5], a[7..]);
        var lines = new List<string>();
        Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 3 }, l =>
        {
            var find = new PlaceFinder(l);
            foreach (var p in find.Parts.Where(p => p.Nodes.Count * PlaceFinder.Cell * PlaceFinder.Cell is >= 200_000 and <= 3_000_000 && p.Peak >= 110))
            {
                var (x, y, z) = find.Pos(p.Top);
                var def = new PlaceDefinition(l.Game, l.Level, p.Id.ToString(), [((int)x, (int)y, (int)z)]);
                var cut = PlaceCutter.Cut(find, def);
                if (cut == null) continue;
                var outline = cut.Outline.Select(e => ((double)e.A.X, (double)e.A.Y)).ToArray();
                double span = Math.Max(outline.Max(e => e.Item1) - outline.Min(e => e.Item1), outline.Max(e => e.Item2) - outline.Min(e => e.Item2));
                // Eyes over its floor, spread, and outside each opening looking in.
                var eyes = new List<(double X, double Y, double Z, double? Way)>();
                foreach (int n in p.Nodes.Where(n => find.Room[n] >= 48).OrderBy(n => (n * 7919L) % 10007)) { var q = find.Pos(n); if (eyes.All(e => Math.Pow(e.X - q.X, 2) + Math.Pow(e.Y - q.Y, 2) > 300 * 300)) eyes.Add((q.X, q.Y, q.Z + 100, null)); if (eyes.Count >= 16) break; }
                foreach (var o in cut.Openings) eyes.Add((o.Middle.X + 150 * o.Dx, o.Middle.Y + 150 * o.Dy, o.Middle.Z + 110, Math.Atan2(-o.Dy, -o.Dx)));
                var box = Enumerable.Range(0, l.Faces.Count).Where(f => l.Faces[f].Corners.Any(c => c.X > outline.Min(e => e.Item1) - 900 && c.X < outline.Max(e => e.Item1) + 900 && c.Y > outline.Min(e => e.Item2) - 900 && c.Y < outline.Max(e => e.Item2) + 900)).ToList();
                var kept = cut.Faces.ToHashSet();
                int rays = 0, lost = 0, through = 0;
                foreach (var eye in eyes)
                    for (int k = 0; k < 24; k++)
                    {
                        double turn = eye.Way is { } w ? w + (k - 11.5) / 24 * 1.6 : k * Math.PI / 12;
                        foreach (double up in new[] { -0.06, 0.16, 0.4 })
                        {
                            double c = Math.Cos(turn) * Math.Cos(up), s0 = Math.Sin(turn) * Math.Cos(up), v = Math.Sin(up);
                            var whole = Ray(l.Faces, box, l.UpSign, eye.X, eye.Y, eye.Z, c, s0, v);
                            var mine = Ray(l.Faces, cut.Faces, l.UpSign, eye.X, eye.Y, eye.Z, c, s0, v);
                            rays++;
                            // A back the level hid.
                            if (mine.Back < mine.Hit && whole.Hit < mine.Back - 4) through++;
                            // Something of the place's own (inside its edge) that is gone.
                            else if (whole.Face >= 0 && !kept.Contains(whole.Face) && TerrainHull.Distance(outline, eye.X + c * whole.Hit, eye.Y + s0 * whole.Hit) < 30) lost++;
                        }
                    }
                double area = 0, built = 0, wet = 0;
                foreach (int f in cut.Faces)
                {
                    double s0 = SceneryCutter.Area(l.Faces[f].Corners); area += s0;
                    var role = TextureRoles.RoleOf(l.RoleKey, l.Faces[f].Picture);
                    if (TextureRoles.IsBuiltRole(role) || TextureRoles.IsOnePurpose(role)) built += s0;
                    if (!l.Usable(l.Faces[f].Picture)) wet += s0;
                }
                double length = cut.Outline.Sum(e => Math.Sqrt(Math.Pow(e.B.X - e.A.X, 2) + Math.Pow(e.B.Y - e.A.Y, 2)));
                double wall = cut.Outline.Where(e => !e.Floor && e.TopA - cut.Base > 90).Sum(e => Math.Sqrt(Math.Pow(e.B.X - e.A.X, 2) + Math.Pow(e.B.Y - e.A.Y, 2))) / length;
                int good = cut.Openings.Count(o => o.Width is >= 110 and <= 700);
                string line = string.Join('\t', $"{FileKey(l)}", p.Id, cut.Faces.Count, cut.Faces.Select(f => l.Faces[f].Picture).Distinct().Count(), $"{p.Nodes.Count * PlaceFinder.Cell * PlaceFinder.Cell / 1e6:0.00}", $"{span:0}", cut.Openings.Count, good,
                    $"{100.0 * lost / rays:0.0}", $"{100.0 * through / rays:0.0}", $"{100 * built / area:0}", $"{100 * wet / area:0}", $"{100 * wall:0}", $"{x:0},{y:0},{z:0}");
                lock (lines) lines.Add(line);
            }
        });
        File.WriteAllLines(a[6], new[] { "level\troom\tfaces\ttextures\tfloor\tspan\topenings\tgood\tlost\tthrough\tbuilt\tuncarried\twalled\tat" }.Concat(lines.Order(StringComparer.Ordinal)));
        Console.WriteLine($"{levels.Count} levels, {lines.Count} rooms measured");
        return 0;
    }

    /// <summary><c>--places-review &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out folder&gt; &lt;list.tsv&gt; [rooms a sheet]</c>: the rooms listed (level file key, room), each as
    /// a strip (from over it, the richest view from its floor, the view in through its widest opening), sixteen a sheet.</summary>
    public static int Review(string[] a)
    {
        const int w = 300, h = 225;
        string folder = a[6]; Directory.CreateDirectory(folder);
        int each = a.Length > 8 ? int.Parse(a[8]) : 16;
        var rooms = File.ReadAllLines(a[7]).Where(l => l.Length > 0).Select(l => l.Split('\t')).Select(p => (Level: p[0], Room: int.Parse(p[1]))).ToList();
        var levels = Levels(a[1], a[2], a[3], a[4], a[5], [.. rooms.Select(r => r.Level.Replace('-', ':')).Distinct()]).ToDictionary(FileKey);
        var strips = new PlacesView?[rooms.Count];
        Parallel.ForEach(rooms.Select((r, i) => (r, i)).GroupBy(x => x.r.Level), new ParallelOptions { MaxDegreeOfParallelism = 3 }, group =>
        {
            var l = levels[group.Key]; var find = new PlaceFinder(l);
            foreach (var ((level, room), at) in group)
            {
                var part = find.Parts.Single(p => p.Id == room); var (x, y, z) = find.Pos(part.Top);
                var cut = PlaceCutter.Cut(find, new(l.Game, l.Level, room.ToString(), [((int)x, (int)y, (int)z)])); if (cut == null) continue;
                var faces = cut.Faces.Select(f => l.Faces[f]).ToList(); var all = Enumerable.Range(0, faces.Count).ToList();
                var strip = new PlacesView(3 * w, h, new(20, 20, 26, 255));
                double size = Math.Max(cut.Outline.Max(e => e.A.X) - cut.Outline.Min(e => e.A.X), cut.Outline.Max(e => e.A.Y) - cut.Outline.Min(e => e.A.Y));
                var bird = new PlacesView(w, h, new(90, 120, 180, 255));
                bird.Look(faces, l.UpSign, l.Pixels, new((float)(cut.Middle.X - 0.7 * size), (float)(cut.Middle.Y - 0.45 * size), (float)(cut.Base + 0.75 * size)), new((float)cut.Middle.X, (float)cut.Middle.Y, (float)cut.Base), 0.95);
                bird.Text(4, 4, $"{level} {room}", Yellow, 2); strip.Paste(bird, 0, 0);
                // The richest view: the most different faces met by a fan of rays.
                double turn = 0; int most = -1;
                for (int k = 0; k < 10; k++)
                {
                    double t = k * Math.PI / 5; var seen = new HashSet<int>();
                    for (int i = -4; i <= 4; i++) foreach (double up in new[] { -0.1, 0.05, 0.2, 0.4 }) { var hit = Ray(faces, all, l.UpSign, x, y, z + 110, Math.Cos(t + i * 0.11) * Math.Cos(up), Math.Sin(t + i * 0.11) * Math.Cos(up), Math.Sin(up)); if (hit.Face >= 0) seen.Add(hit.Face); }
                    if (seen.Count > most) { most = seen.Count; turn = t; }
                }
                var inside = new PlacesView(w, h, new(90, 120, 180, 255));
                inside.Look(faces, l.UpSign, l.Pixels, new((float)(x - 130 * Math.Cos(turn)), (float)(y - 130 * Math.Sin(turn)), (float)(z + 130)), new((float)(x + 300 * Math.Cos(turn)), (float)(y + 300 * Math.Sin(turn)), (float)(z + 100)), 1.15);
                strip.Paste(inside, w, 0);
                if (cut.Openings.OrderByDescending(o => Math.Min(o.Width, 500)).FirstOrDefault() is { } o)
                {
                    var v = new PlacesView(w, h, new(90, 120, 180, 255));
                    v.Look(faces, l.UpSign, l.Pixels, new(o.Middle.X + 220 * o.Dx, o.Middle.Y + 220 * o.Dy, o.Middle.Z + 130), new(o.Middle.X - 300 * o.Dx, o.Middle.Y - 300 * o.Dy, o.Middle.Z + 90), 1.15);
                    v.Text(4, 4, $"{cut.Openings.Count} op  {cut.Faces.Count} f", Yellow, 2); strip.Paste(v, 2 * w, 0);
                }
                strips[at] = strip;
            }
        });
        for (int from = 0, n = 0; from < rooms.Count; from += each, n++)
        {
            var sheet = new PlacesView(6 * w, (each + 1) / 2 * h, new(20, 20, 26, 255));
            for (int k = 0; k < each && from + k < rooms.Count; k++) if (strips[from + k] is { } s) sheet.Paste(s, k % 2 * 3 * w, k / 2 * h);
            sheet.Save(Path.Combine(folder, $"sheet-{n:00}.png"));
        }
        Console.WriteLine($"{rooms.Count} rooms, {strips.Count(s => s != null)} drawn");
        return 0;
    }
}
