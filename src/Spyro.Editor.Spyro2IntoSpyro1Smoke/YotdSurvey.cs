using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Research: Year of the Dragon's object models level by level (class, name, animated or static, animations and
/// frames, stored height and width), to choose the kinds that come into the other games; and the sizes that settle how
/// Year of the Dragon draws a static model (its gems beside Spyro 2's).</summary>
static class YotdSurvey
{
    /// <summary><c>--yotd-survey YOTD.bin [class ...]</c>: every level's models (only those classes when given).</summary>
    public static void Run(string yotdPath, IReadOnlyList<int> only)
    {
        var disc = new YearOfTheDragonDisc(yotdPath);
        var shift = YearOfTheDragonModelPictures.ShiftTable(disc);
        foreach (var level in YearOfTheDragonLevels.All)
        {
            YearOfTheDragonAreaData area;
            try { area = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(disc, level)); }
            catch (InvalidDataException e) { Console.WriteLine($"{level.Name}: {e.Message}"); continue; }
            var placed = area.Objects.GroupBy(o => o.Class).ToDictionary(g => g.Key, g => g.Count());
            Console.WriteLine($"== {level.Index:00} {level.Name}: {area.Models.Count} models, {area.Objects.Count} objects");
            foreach (var m in area.Models.Where(m => m.Slot > 0 && (only.Count == 0 || only.Contains(m.Class))))
            {
                var c = YearOfTheDragonClasses.Find(m.Class);
                string what;
                try
                {
                    if (m.Animated)
                    {
                        var anims = YearOfTheDragonModelsAccess.Animated(area, shift, m.Offset);
                        var first = anims.Count > 0 && anims[0].Frames.Count > 0 ? anims[0].Frames[0] : [];
                        var (h, w) = first.Length > 0 ? Sizes.Measure(first) : (0, 0);
                        what = $"animated {anims.Count} anims [{string.Join(",", anims.Select(a => a.Frames.Count))}] shifts [{string.Join(",", anims.Select(a => a.Shift).Distinct())}] faces {anims.FirstOrDefault()?.Faces.Count} h/w {h}/{w}";
                    }
                    else
                    {
                        var parts = Spyro2StaticModels.Read(area.ModelBytes(m));
                        what = $"static {parts.Count} parts: " + string.Join(" ", parts.Select(p => { var (h, w) = Sizes.Measure(p.Vertices); return $"{p.Faces.Count}f {h}/{w}"; }));
                    }
                }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { what = "unreadable: " + e.Message; }
                Console.WriteLine($"  0x{m.Class:X3} {c.Name,-24} {c.Kind,-10} placed {placed.GetValueOrDefault(m.Class),3}  {what}");
            }
        }
    }

    /// <summary><c>--yotd-sizes YOTD.bin SPYRO2.bin</c>: the gems and holders of both games as stored, and both Spyros.</summary>
    public static void Compare(string yotdPath, string spyro2Path)
    {
        var s2 = new Spyro2Disc(spyro2Path);
        var glimmer = Spyro2Models.Read(s2, Spyro2Levels.Find("Glimmer"));
        foreach (int cls in new[] { 1, 200 })
            if (glimmer.Find(cls) is { Animated: false } e)
                Console.WriteLine($"Spyro 2 Glimmer class {cls}: " + string.Join(" ", Spyro2StaticModels.Read(glimmer.ModelBytes(e)).Select(p => { var (h, w) = Sizes.Measure(p.Vertices); return $"{h}/{w}"; })));
        var s2spyro = Spyro2SpyroModel.Read(s2, Spyro2SpyroModel.SwimmingLevel);
        Console.WriteLine($"Spyro 2 Spyro idle stored h/w {Sizes.Measure(s2spyro.Frames(Spyro2SpyroModel.Idle)[0])} drawn x{Spyro2SpyroModel.Size}");
        var disc = new YearOfTheDragonDisc(yotdPath);
        var villa = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(YearOfTheDragonLevels.Find("Sunny Villa"), 0), YearOfTheDragonLevels.ReadEntry(disc, YearOfTheDragonLevels.Find("Sunny Villa")));
        foreach (int cls in new[] { 0x001, 0x0C8, 0x0C9, 0x0D1, 0x084 })
            if (villa.FindModel(cls) is { Animated: false } e)
                Console.WriteLine($"YOTD Sunny Villa class 0x{cls:X3}: " + string.Join(" ", Spyro2StaticModels.Read(villa.ModelBytes(e)).Select(p => { var (h, w) = Sizes.Measure(p.Vertices); return $"{h}/{w}"; })));
            else if (villa.FindModel(cls) is { } a) Console.WriteLine($"YOTD Sunny Villa class 0x{cls:X3}: animated");
    }
}

/// <summary>The Year of the Dragon decoder (internal to Core) through its public face.</summary>
static class YearOfTheDragonModelsAccess
{
    public static IReadOnlyList<YotdAnimation> Animated(YearOfTheDragonAreaData area, uint[] shift, int offset) => YotdIntoSpyro1.Animations(area, shift, offset);
}
