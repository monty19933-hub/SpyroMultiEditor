using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

internal static partial class PlacesLab
{
    /// <summary>A made level's faces as the lab's views draw them, and their pictures.</summary>
    private static (List<CutFace> Faces, Func<int, Rgba32[]?> Pixels) Shown(RandomLevelResult result, LevelCatalog catalog, string cache)
    {
        var ids = new Dictionary<AuthoredMaterial, int>(); var pixels = new List<Rgba32[]?>();
        int Id(AuthoredMaterial? m)
        {
            if (m == null) return -1;
            if (ids.TryGetValue(m, out int at)) return at;
            Rgba32[]? p = null;
            string? file = m.Image ?? (catalog.Levels.FirstOrDefault(l => l.SourceWadEntry == m.SourceWadEntry) is { } level ? Path.Combine(cache, "terrain-textures", level.Key, $"{level.Key}-texture-{m.TextureId:000}-close.png") : null);
            if (result.Pictures.FirstOrDefault(q => q.Path == m.Image) is { } own) p = own.Pixels;
            else if (file != null && File.Exists(file)) p = PngRgbaImage.ReadResizedRgba(file, 64, 64).ToArray();
            pixels.Add(p); return ids[m] = pixels.Count - 1;
        }
        var faces = result.Scene.Surfaces.Select(f => new CutFace(f.Vertices, Id(f.Material), f.NearColors ?? [.. f.Vertices.Select(_ => f.Color)], f.TwoSided, f.FrontReversed, !f.NoCollision)).ToList();
        return (faces, t => t < 0 ? null : pixels[t]);
    }

    /// <summary>Written at once, in order.</summary>
    private sealed class Said : IProgress<string> { public void Report(string value) => Console.WriteLine("· " + value); }

    /// <summary><c>--places-keep &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;ignored&gt;</c>: the table's places made and kept in the cache's scenery library, as the
    /// editor does it; one line a place.</summary>
    public static int Keep(string[] a)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string folder = SceneryLibrary.FolderIn(a[1]);
        var library = SceneryLibraryMaking.LoadOrBuild(folder, LevelCatalog.Load(a[5]), new(a[1], a[2], a[3], a[4]), new Said())!;
        Console.WriteLine($"{library.Places.Count} places of {PlaceTable.All.Count}, {library.Pictures.Count} pictures, {clock.Elapsed.TotalSeconds:0.0} s, {new FileInfo(Path.Combine(folder, PlaceStore.FileName)).Length / 1024} KB");
        clock.Restart(); library = SceneryLibrary.Load(folder)!;
        Console.WriteLine($"read again in {clock.Elapsed.TotalMilliseconds:0} ms");
        Console.WriteLine($"without a picture's file: {library.WithoutFiles().Count} of {library.Pieces.Count} pieces and {library.Places.Count} places {string.Join(", ", library.WithoutFiles().Take(8))}");
        foreach (var p in library.Places) Console.WriteLine($"{p.Id}\t{p.LevelName}\t{p.Faces.Count} faces\t{p.Pictures.Count} pictures\tradius {p.Radius:0}\topenings {p.Openings.Count}\troles {string.Join(" ", p.Roles.Values.GroupBy(r => r).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}"))}");
        return 0;
    }

    /// <summary><c>--places-try &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;out folder&gt; [part/parts] [text in the id]</c>: every kept place stood alone in a made level
    /// of the look nearest it, drawn as Spyro comes to it, from inside and from above, eight a sheet; a line of numbers each.</summary>
    public static int Try(string[] a)
    {
        const int w = 440, h = 330, each = 8;
        string folder = Path.GetFullPath(a[6]); Directory.CreateDirectory(folder);
        var catalog = LevelCatalog.Load(a[5]); var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!; var looks = RandomLevelCases.Looks()!;
        var themes = LevelThemes.All.Concat(looks.Spyro2).Concat(looks.Yotd).DistinctBy(t => t.Key).ToList();
        int part = 0, parts = 1;
        if (a.Length > 7) { var p = a[7].Split('/'); part = int.Parse(p[0]); parts = int.Parse(p[1]); }
        var places = library.Places.Select((p, i) => (Place: p, Index: i)).Where(p => a.Length <= 8 || p.Place.Id.Contains(a[8], StringComparison.OrdinalIgnoreCase)).Where((_, i) => i / each % parts == part).ToList();
        PlacesView? sheet = null; int row = 0, number = 0;
        void Save() { if (sheet != null && row > 0) sheet.Save(Path.Combine(folder, $"try-{part}-{number++:00}.png")); sheet = null; row = 0; }
        foreach (var (place, index) in places)
        {
            var near = themes.Select(t => (Theme: t, Apart: PlaceDealer.Apart(place, library, t))).OrderBy(t => t.Apart).ToList();
            RandomLevelResult? result = null; int seed = 0; string trouble = "";
            for (seed = 1; seed <= 3; seed++)
            {
                var options = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = near[0].Theme.Key, GivenPlaces = new([place]) };
                var carriers = new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(folder, "pictures"));
                try { result = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: RandomLevelCases.LookSource(), scenery: library, looks: looks); }
                catch (InvalidDataException e) { trouble = e.Message; result = null; continue; }
                if (result.Report.Places.Count > 0 && result.Report.Unreached + result.Report.NoWayBack == 0) break;
                trouble = $"{result.Report.Places.Count} stood, unreached {result.Report.Unreached}, no way back {result.Report.NoWayBack}";
            }
            Console.WriteLine($"{index}\t{place.Id}\t{place.LevelName}\t{(seed > 3 ? "NOT CLEAN: " + trouble : $"seed {seed}")}\t{result?.Report.Faces} faces\t{result?.Report.Materials} textures\tplace {place.Faces.Count}\tlook {near[0].Theme.Key} {near[0].Apart:0.0}\tlooks near {near.Count(n => n.Apart < 15)}/{near.Count(n => n.Apart < 25)}/{near.Count(n => n.Apart < 34)}");
            if (result == null || result.Report.Places.Count == 0) continue;
            var (faces, pixels) = Shown(result, catalog, a[1]);
            sheet ??= new PlacesView(4 * w, each * h, new(20, 20, 26, 255));
            // Where ways come to it, and from there in.
            var stood = result.Report.Places[0]; var links = result.Report.Links;
            var ways = links.SelectMany(l => new[] { (At: l.From, Other: l.To), (At: l.To, Other: l.From) }).Select(l => (l.At, l.Other, D: Math.Sqrt(Math.Pow(l.At.X - stood.At.X, 2) + Math.Pow(l.At.Y - stood.At.Y, 2)))).Where(l => l.D < place.Radius + 300).OrderBy(l => l.D).ToList();
            var from = ways.Count > 0 ? ways[0] : (At: stood.At, Other: result.Scene.Spawn, D: 0);
            void See(int column, double ex, double ey, double ez, double tx, double ty, double tz, double fov)
            {
                var v = new PlacesView(w, h, new(110, 140, 200, 255));
                v.Look(faces, 1, pixels, new((float)ex, (float)ey, (float)ez), new((float)tx, (float)ty, (float)tz), fov); sheet!.Paste(v, column * w, row * h);
            }
            double dx = from.At.X - from.Other.X, dy = from.At.Y - from.Other.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)); dx /= d; dy /= d;
            See(0, from.At.X - 520 * dx, from.At.Y - 520 * dy, from.At.Z + 190, from.At.X + 200 * dx, from.At.Y + 200 * dy, from.At.Z + 110, 1.0);
            // From its middle: back to the way in, and on.
            double bx = stood.At.X - from.At.X, by = stood.At.Y - from.At.Y, b = Math.Max(1, Math.Sqrt(bx * bx + by * by)); bx /= b; by /= b;
            See(1, stood.At.X - 170 * bx, stood.At.Y - 170 * by, stood.At.Z + 150, stood.At.X + 400 * bx, stood.At.Y + 400 * by, stood.At.Z + 100, 1.15);
            See(2, stood.At.X + 170 * bx, stood.At.Y + 170 * by, stood.At.Z + 150, stood.At.X - 400 * bx, stood.At.Y - 400 * by, stood.At.Z + 100, 1.15);
            double size = 1.5 * place.Radius;
            See(3, stood.At.X - size * dx * 1.1, stood.At.Y - size * dy * 1.1, stood.At.Z + size * 0.95, stood.At.X, stood.At.Y, stood.At.Z, 0.95);
            var text = new PlacesView(90, 24, new(20, 20, 26, 255)); text.Text(3, 3, $"{index}", Yellow, 3); sheet.Paste(text, 0, row * h);
            if (++row == each) Save();
        }
        Save();
        return 0;
    }
}
