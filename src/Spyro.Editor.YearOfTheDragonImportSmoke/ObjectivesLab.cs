using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab modes for Spyro the Dragon's dragons and Spyro 2's orbs in Year of the Dragon (discs needed; not in the gate):
/// <c>--yotd-objectives-models S1.bin catalog-folder S2.bin</c> prints the converted models' sizes (and a Spyro 2 lamp post's,
/// to see which way is up); <c>--yotd-objectives-read out.bin</c> lists what a built image's overlays and Atlas carry.</summary>
static class ObjectivesLab
{
    public static int Models(string s1, string catalog, string s2)
    {
        var sources = new YotdForeignSources(new UniversalSourceLibrary(s1, LevelCatalog.Load(catalog)), new Spyro2Disc(s2));
        void Show(YotdForeignKind kind)
        {
            var (m, _) = YearOfTheDragonForeignWriter.SourceModel(kind, sources, kind.Name);
            var v = m.Animations[0].Frames[0];
            Console.WriteLine($"{kind.Key,-22} x {v.Min(p => p.X)}..{v.Max(p => p.X)}  y {v.Min(p => p.Y)}..{v.Max(p => p.Y)}  z {v.Min(p => p.Z)}..{v.Max(p => p.Z)}  animations {m.Animations.Count} still {m.Still}");
        }
        foreach (var k in YearOfTheDragonObjectives.Kinds) Show(k);
        foreach (var key in new[] { "spyro2:lamp", "spyro2:torch", "spyro2:pot", "spyro1:tree", "spyro1:lamp-post" }) Show(YearOfTheDragonForeign.Find(key)!);
        return 0;
    }

    /// <summary>Random objects' dragons and orbs in a level's main area (positions printed; the edits are not kept).</summary>
    public static int Spread(string yotd, string levelName, int dragons, int orbs, long seed)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        var level = YearOfTheDragonLevels.Find(levelName);
        var edits = new YotdEdits();
        var main = edits.For(new YearOfTheDragonArea(level, 0));
        var data = YearOfTheDragonRandomObjects.MainArea(level, YearOfTheDragonLevels.ReadEntry(disc, level), main);
        float fall = YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level);
        int put = YearOfTheDragonObjectives.Spread(main, data, dragons, orbs, seed, fall);
        Console.WriteLine($"{level.Name}: start {data.Start}, put {put} of {dragons + orbs}");
        foreach (var o in main.Foreign) Console.WriteLine($"  {o.Kind,-14} {o.Position}");
        Console.WriteLine(YearOfTheDragonExport.Refusal(disc, level, [main]) ?? "the level can be written");
        return 0;
    }

    public static int Sizes()
    {
        var (words, labels) = YearOfTheDragonObjectiveCode.Program([], 0x80100000);
        foreach (var (name, at) in labels.OrderBy(kv => kv.Value)) Console.WriteLine($"{at - 0x80100000,6} {name}");
        Console.WriteLine($"{words.Length * 4} bytes");
        return 0;
    }

    public static int Read(string image)
    {
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] overlay = YearOfTheDragonExport.ReadBuiltEntry(image, level.WadEntry + 1);
            var placed = YearOfTheDragonObjectiveCode.Read(overlay);
            var mine = placed.Where(p => p.Level == level.Index).ToList();
            Console.WriteLine($"{level.Index,2} {level.Name,-24} overlay {overlay.Length,7:N0}  game table {placed.Count}  own {string.Join(" ", mine.Select(p => $"{p.Kind}@{p.Bit}"))}");
        }
        byte[] atlas = YearOfTheDragonExport.ReadBuiltEntry(image, YearOfTheDragonObjectiveCode.AtlasEntry);
        Console.WriteLine($"Atlas: {(YearOfTheDragonObjectiveCode.AtlasRefusal(atlas) is { } why ? why : "release (no hooks)")}");
        return 0;
    }
}
