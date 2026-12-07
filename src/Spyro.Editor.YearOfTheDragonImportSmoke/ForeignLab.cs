using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab modes for objects of Spyro the Dragon and Spyro 2 in Year of the Dragon (discs needed; not in the gate):
/// <c>--yotd-foreign-choices YOTD.bin S1.bin catalog-folder S2.bin level</c> lists every kind for the level's main area with its
/// donor or refusal; <c>--yotd-foreign-build YOTD.bin S1.bin catalog-folder S2.bin edits.json out.bin</c> builds a disc image
/// (the discs are only read) and prints what each kind became; <c>--yotd-foreign-all YOTD.bin S1.bin catalog-folder S2.bin</c>
/// tries every kind alone in every level's main area and counts what comes in.</summary>
static class ForeignLab
{
    static YotdForeignSources Sources(string s1, string catalog, string s2) =>
        new(new UniversalSourceLibrary(s1, LevelCatalog.Load(catalog)), new Spyro2Disc(s2));

    public static int Choices(string yotd, string s1, string catalog, string s2, string levelName)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        var level = YearOfTheDragonLevels.Find(levelName);
        var sources = Sources(s1, catalog, s2);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var choices = YearOfTheDragonForeignWriter.ForArea(level, YearOfTheDragonLevels.ReadEntry(disc, level), disc.WadEntry(level.WadEntry + 1), 0, sources);
        foreach (var c in choices)
        {
            string? why = c.Refusal;
            if (why is null)
            {
                var edits = new YotdAreaEdits { Level = level.Index, Area = 0 };
                edits.AddForeign(c.Kind.Key, new(4000, 1500, 760), 0);
                why = YearOfTheDragonExport.Refusal(disc, level, [edits], sources);
            }
            Console.WriteLine($"{c.Kind.Key,-26} {c.Kind.Name,-32} donor 0x{c.DonorClass:X3} {c.DonorName,-14} {(why is null ? "OK" : "REFUSED: " + why)}");
        }
        Console.WriteLine($"{watch.Elapsed.TotalSeconds:0.0}s");
        return 0;
    }

    public static int Build(string yotd, string s1, string catalog, string s2, string editsPath, string output)
    {
        var edits = YotdEdits.Read(editsPath);
        var sources = Sources(s1, catalog, s2);
        var disc = new YearOfTheDragonDisc(yotd);
        foreach (var level in YearOfTheDragonLevels.All.Where(l => edits.OfLevel(l.Index).Count > 0))
        {
            var r = YearOfTheDragonExport.Preview(disc, level, edits.OfLevel(level.Index), sources);
            foreach (var a in r.Areas) Console.WriteLine($"  {a.Area.Name}: placed {a.PlacedObjects}, added {a.AddedObjects}, removed {a.RemovedObjects}, gems {a.Gems}/{a.ReleaseGems}");
            Console.WriteLine($"{level.Name}: gems {r.Gems}/{r.ReleaseGems}, memory growth {r.MemoryGrowth:N0} of room {r.MemoryRoom:N0}, overlay {(r.Overlay is null ? "kept" : "class table changed")}");
            if (r.Foreign is { } f)
            {
                Console.WriteLine($"  other games: {f.Objects} objects, {f.Kinds.Count} kinds, models {f.ModelBytes:N0} bytes, texture {f.Texels:N0} halfwords, {f.Palettes} palettes, gems {f.Gems}");
                foreach (var k in f.Kinds) Console.WriteLine($"    {k.Kind,-24} class 0x{k.Class:X3} does 0x{k.DonorClass:X3} {k.DonorName,-12} model {k.ModelBytes:N0} anims [{string.Join(",", k.Animations)}] x{k.Objects}");
                foreach (var w in f.Warnings) Console.WriteLine("    warning: " + w);
            }
        }
        var problems = YearOfTheDragonExport.Check(disc, edits, sources);
        foreach (string p in problems) Console.WriteLine("PROBLEM: " + p);
        if (problems.Count > 0) return 1;
        var built = YearOfTheDragonExport.Build(yotd, edits, output, sources);
        Console.WriteLine($"built {built.BinPath}: WAD {built.WadBytes:N0} (release {built.ReleaseWadBytes:N0}), {built.SectorsWritten} sectors written");
        return 0;
    }

    public static int All(string yotd, string s1, string catalog, string s2)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        var sources = Sources(s1, catalog, s2);
        int ok = 0, refused = 0, failed = 0;
        Dictionary<string, int> perKind = [];
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level), overlay = disc.WadEntry(level.WadEntry + 1);
            foreach (var c in YearOfTheDragonForeignWriter.ForArea(level, entry, overlay, 0, sources))
            {
                if (c.Refusal is not null) { refused++; continue; }
                var edits = new YotdAreaEdits { Level = level.Index, Area = 0 };
                edits.AddForeign(c.Kind.Key, new(4000, 1500, 760), 0);
                try
                {
                    string? why = YearOfTheDragonExport.Refusal(disc, level, [edits], sources);
                    if (why is null) { ok++; perKind[c.Kind.Key] = perKind.GetValueOrDefault(c.Kind.Key) + 1; }
                    else { refused++; Console.WriteLine($"{level.Name}: {c.Kind.Key}: {why}"); }
                }
                catch (Exception e) { failed++; Console.WriteLine($"FAIL {level.Name}: {c.Kind.Key}: {e.GetType().Name}: {e.Message}"); }
            }
        }
        foreach (var (k, n) in perKind.OrderBy(p => p.Key)) Console.WriteLine($"{k,-26} fits {n} levels");
        Console.WriteLine($"YOTD_FOREIGN_ALL ok={ok} refused={refused} failed={failed}");
        return failed == 0 ? 0 : 1;
    }
}
