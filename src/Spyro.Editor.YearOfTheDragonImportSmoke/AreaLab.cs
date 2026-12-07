using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab (needs the disc): --areas YOTD.bin [out folder]: every area of every level decoded and built as the Year of
/// the Dragon tab shows it (one line each, timings), and with an out folder each class's picture from the first area that
/// registers its model, plus contact sheets of the most placed classes (sheet-NN.png, 10 x 10, numbered in sheet-NN.txt).</summary>
static class AreaLab
{
    public static async Task<int> Run(string disc, string? output)
    {
        var yotd = new YearOfTheDragonDisc(disc);
        uint[] shift = YearOfTheDragonModelPictures.ShiftTable(yotd);
        string pictures = output != null ? Path.Combine(output, "ground") : Path.Combine(Path.GetTempPath(), "yotd-area-lab-" + Guid.NewGuid().ToString("N"));
        var counts = new Dictionary<int, int>();
        var firstModel = new Dictionary<int, (YearOfTheDragonAreaData Area, YotdAreaObject Object)>();
        int failures = 0, areas = 0;
        try
        {
            foreach (var level in YearOfTheDragonLevels.Read(yotd))
            {
                byte[] entry = YearOfTheDragonLevels.ReadEntry(yotd, level);
                foreach (var area in YearOfTheDragonAreas.Read(level, entry))
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    try
                    {
                        var data = YearOfTheDragonAreaData.Parse(area, entry);
                        double read = watch.Elapsed.TotalMilliseconds;
                        var scene = await YearOfTheDragonScene.BuildAsync(data, Path.Combine(pictures, level.Index.ToString("00")));
                        areas++;
                        int withModel = data.Objects.Count(o => data.FindModel(o.Class) != null);
                        Console.WriteLine($"{level.Index,2}.{area.Number} {area.Name,-36} faces {scene.Scene.Surfaces.Count,5} objects {data.Objects.Count,4} (model {withModel,4}) models {data.Models.Count(m => m.Slot > 0),3} " +
                            $"sky {(data.SkyBlock == null ? "none" : data.SkyBlock.Length.ToString())} read {read,4:0} ms build {watch.Elapsed.TotalMilliseconds,5:0} ms start {data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}");
                        foreach (var o in data.Objects)
                        {
                            counts[o.Class] = counts.GetValueOrDefault(o.Class) + 1;
                            if (!firstModel.ContainsKey(o.Class) && data.FindModel(o.Class) != null) firstModel[o.Class] = (data, o);
                        }
                    }
                    catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException)
                    {
                        failures++;
                        Console.WriteLine($"{level.Index,2}.{area.Number} {area.Name,-36} FAILED {e.GetType().Name}: {e.Message}");
                    }
                }
            }
            Console.WriteLine($"areas {areas}, failed {failures}, classes {counts.Count}, with a model somewhere {firstModel.Count}, objects {counts.Values.Sum()}");
            if (output != null)
            {
                string icons = Path.Combine(output, "icons");
                Directory.CreateDirectory(icons);
                var order = counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key).Select(c => c.Key).ToList();
                var drawn = new Dictionary<int, Rgba32[]>();
                int none = 0;
                foreach (int cls in order)
                {
                    if (!firstModel.TryGetValue(cls, out var first)) continue;
                    var key = YearOfTheDragonModelPictures.KeyFor(first.Object);
                    if (YearOfTheDragonModelPictures.Render(first.Area, shift, cls, key.Part, key.Light) is { } pixels)
                    {
                        drawn[cls] = pixels;
                        await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(icons, $"{cls:X3}.png"), YearOfTheDragonModelPictures.Size, YearOfTheDragonModelPictures.Size, pixels);
                    }
                    else none++;
                }
                Console.WriteLine($"pictures {drawn.Count}, models that drew nothing {none}");
                // Contact sheets: 10 x 10 of the most placed drawn classes.
                var sheetClasses = order.Where(drawn.ContainsKey).ToList();
                const int Cell = 96, Across = 10;
                for (int s = 0; s * 100 < sheetClasses.Count; s++)
                {
                    var page = sheetClasses.Skip(s * 100).Take(100).ToList();
                    int rows = (page.Count + Across - 1) / Across;
                    var sheet = new Rgba32[Cell * Across * Cell * rows];
                    for (int i = 0; i < sheet.Length; i++) sheet[i] = new Rgba32(200, 200, 200, 255);
                    for (int k = 0; k < page.Count; k++)
                    {
                        var p = drawn[page[k]];
                        int ox = k % Across * Cell, oy = k / Across * Cell;
                        for (int y = 0; y < Cell; y++)
                            for (int x = 0; x < Cell; x++)
                            {
                                var c = p[y * Cell + x];
                                ref var d = ref sheet[(oy + y) * Cell * Across + ox + x];
                                d = new Rgba32((byte)((c.R * c.A + d.R * (255 - c.A)) / 255), (byte)((c.G * c.A + d.G * (255 - c.A)) / 255), (byte)((c.B * c.A + d.B * (255 - c.A)) / 255), 255);
                            }
                    }
                    await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(output, $"sheet-{s:00}.png"), Cell * Across, Cell * rows, sheet);
                    File.WriteAllLines(Path.Combine(output, $"sheet-{s:00}.txt"), page.Select((c, k) =>
                        $"row {k / Across} col {k % Across}: 0x{c:X3} ({c}) placed {counts[c]} first in {firstModel[c].Area.Area.Name}"));
                }
            }
        }
        finally { if (output == null && Directory.Exists(pictures)) Directory.Delete(pictures, true); }
        return failures == 0 ? 0 : 1;
    }
}
