using System.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;

/// <summary>--icons SPYRO2.bin out-folder: the editor's object pictures (<see cref="Spyro2ModelPictures"/>) for every kind
/// of object every level places, a sheet per level, and how many kinds and objects get one (the rest keep the editor's
/// coloured marker). Lab only: it needs the user's disc; nothing is kept but the sheets.</summary>
internal static class IconSurvey
{
    private const int Cell = Spyro2ModelPictures.Size + 8;

    public static async Task<int> RunAsync(string discPath, string folder)
    {
        var disc = new Spyro2Disc(discPath);
        Directory.CreateDirectory(folder);
        int kinds = 0, drawn = 0, objects = 0, objectsDrawn = 0;
        var time = Stopwatch.StartNew();
        List<string> lines = [];
        var modelLevels = Spyro2ModelPictures.ModelLevels(disc);
        var cache = new Dictionary<int, Spyro2Models?>();
        Spyro2Models? ModelsOf(int l) => cache.TryGetValue(l, out var m) ? m : cache[l] = Spyro2Models.Read(disc, Spyro2Levels.All[l]);
        foreach (var level in Spyro2Levels.Read(disc))
        {
            var levelTime = Stopwatch.StartNew();
            var data = Spyro2LevelData.Read(disc, level);
            var models = Spyro2Models.Read(disc, level);
            var keys = data.Objects.GroupBy(o => Normalise(models, Spyro2ModelPictures.KeyFor(o))).ToList();
            var pictures = new List<(string Name, Rgba32[]? Picture, int Count)>();
            foreach (var group in keys)
            {
                var key = group.Key;
                var picture = Spyro2ModelPictures.Render(level.Index, key.Class, key.Part, key.Light, ModelsOf, modelLevels);
                pictures.Add(($"{Spyro2Classes.Find(key.Class).Name} {Spyro2ModelPictures.FileName(key)}", picture, group.Count()));
                if (picture != null)
                    await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, "each", $"{level.Index:00}", Spyro2ModelPictures.FileName(key) + ".png"), Spyro2ModelPictures.Size, Spyro2ModelPictures.Size, picture);
                kinds++; objects += group.Count();
                if (picture != null) { drawn++; objectsDrawn += group.Count(); }
            }
            // The level's distinct classes (what "kinds" means to the owner: the Objects list's names).
            int classes = data.Objects.Select(o => o.Class).Distinct().Count();
            int classesDrawn = keys.Where(g => pictures.Any(p => p.Picture != null && p.Name.EndsWith(Spyro2ModelPictures.FileName(g.Key)))).Select(g => g.Key.Class).Distinct().Count();
            string line = $"{level.Index,2} {level.Name,-16} {keys.Count,3} pictures needed, {pictures.Count(p => p.Picture != null),3} drawn; classes {classesDrawn}/{classes}; objects {pictures.Where(p => p.Picture != null).Sum(p => p.Count)}/{data.Objects.Count}; {levelTime.ElapsedMilliseconds} ms";
            Console.WriteLine(line); lines.Add(line);
            foreach (var p in pictures.Where(p => p.Picture == null)) lines.Add($"     no picture: {p.Name} (x{p.Count})");
            await Sheet(pictures, Path.Combine(folder, $"{level.Index:00}-{Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevelImport.Slug(level.Name)}-icons.png"));
        }
        string total = $"ALL: {drawn}/{kinds} pictures ({100.0 * drawn / Math.Max(1, kinds):0.0}%), covering {objectsDrawn}/{objects} placed objects ({100.0 * objectsDrawn / Math.Max(1, objects):0.0}%); {time.Elapsed.TotalSeconds:0.0} s";
        Console.WriteLine(total); lines.Add(total);
        File.WriteAllLines(Path.Combine(folder, "icons.txt"), lines);
        Console.WriteLine("SPYRO2_ICON_SURVEY_OK");
        return 0;
    }

    private static (int Class, int Part, (byte R, byte G, byte B)? Light) Normalise(Spyro2Models models, (int Class, int Part, (byte R, byte G, byte B)? Light) key) =>
        models.Find(key.Class) is { Animated: true } ? key with { Part = 0 } : key;

    private static async Task Sheet(List<(string Name, Rgba32[]? Picture, int Count)> pictures, string path)
    {
        int cols = 10, rows = Math.Max(1, (pictures.Count + cols - 1) / cols), w = cols * Cell, h = rows * Cell;
        var img = new Rgba32[w * h];
        for (int i = 0; i < img.Length; i++) img[i] = (i / w / 8 + i % w / 8) % 2 == 0 ? new(118, 132, 104, 255) : new(98, 112, 86, 255);
        for (int k = 0; k < pictures.Count; k++)
        {
            if (pictures[k].Picture is not { } p) continue;
            int ox = k % cols * Cell + 4, oy = k / cols * Cell + 4, s = Spyro2ModelPictures.Size;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var src = p[y * s + x];
                    if (src.A == 0) continue;
                    int o = (oy + y) * w + ox + x;
                    var dst = img[o];
                    float a = src.A / 255f;
                    img[o] = new((byte)(src.R * a + dst.R * (1 - a)), (byte)(src.G * a + dst.G * (1 - a)), (byte)(src.B * a + dst.B * (1 - a)), 255);
                }
        }
        await TerrainTexturePngWriter.WriteRgbaAsync(path, w, h, img);
    }
}

/// <summary>--icons-spyro1 USA.bin catalog-folder out-folder: the pictures of Spyro the Dragon's kinds that can go into Spyro
/// 2 levels (<see cref="Spyro2Spyro1Catalog"/>), drawn from their Spyro the Dragon models, in one sheet.</summary>
internal static class IconSurveySpyro1
{
    public static async Task<int> RunAsync(string usa, string catalogRoot, string folder)
    {
        var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(catalogRoot);
        var library = new Spyro.Editor.Core.Universal.UniversalSourceLibrary(usa, catalog);
        Directory.CreateDirectory(Path.Combine(folder, "spyro1"));
        int drawn = 0, total = 0;
        foreach (var kind in Spyro2Spyro1Catalog.Kinds)
        {
            total++;
            string source = Spyro2Spyro1Import.IsShared(library, kind.Class) ? "" : Spyro2Spyro1Import.ModelLevel(library, kind.Class) ?? "";
            Rgba32[]? picture = null;
            try { var (package, vram) = Spyro2Spyro1Import.Model(library, kind.Class, source); picture = Spyro2ModelPictures.RenderSpyro1(package, vram); }
            catch (InvalidDataException e) { Console.WriteLine($"  {kind.Name}: {e.Message}"); }
            Console.WriteLine($"{kind.Class:X3} {kind.Name} ({(source.Length == 0 ? "shared" : source)}): {(picture == null ? "no picture" : "drawn")}");
            if (picture == null) continue;
            drawn++;
            await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(folder, "spyro1", $"{kind.Class:X3}.png"), Spyro2ModelPictures.Size, Spyro2ModelPictures.Size, picture);
        }
        Console.WriteLine($"SPYRO1_ICONS drawn {drawn}/{total}");
        return 0;
    }
}
