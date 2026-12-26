using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Spyro2CompilerSmoke;

// Spyro 2 terrain compiler checks and research.
//   --objects SPYRO2.bin level [x y r]   a level's objects (editor units), optionally near a point
static int Usage() { Console.WriteLine("usage: --objects SPYRO2.bin level [x y r]"); return 2; }

if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
if (args.Length == 3 && args[0] == "--hurt-hosts") return HurtWaterLab.Hosts(args[1], args[2]);
if (args.Length == 4 && args[0] == "--hurt-spots") return HurtWaterLab.Spots(args[1], args[2], args[3]);
if (args.Length == 3 && args[0] == "--hurt-spyro1") return HurtWaterLab.Spyro1(args[1], args[2]);
if (args.Length == 4 && args[0] == "--drown-spyro1") return HurtWaterLab.Shores(args[1], args[2], args[3]);
if (args.Length == 1 && args[0] == "--homeworlds-free") return Homeworlds.Run();
if (args.Length is 2 or 3 && args[0] == "--disc") return Disc.Run(args[1], args.Length == 3 ? args[2] : null);
if (args.Length >= 3 && args[0] == "--objects") return Research.Objects(args[1], args[2], args.Length >= 6 ? [float.Parse(args[3]), float.Parse(args[4]), float.Parse(args[5])] : null);
if (args.Length == 4 && args[0] == "--combine")
{
    // --combine SPYRO2.bin ground-edits.json out-edits.json: Part 1's edits (all merged tracks in Glimmer and Colossus),
    // the memory figures stage by stage and Spyro2Export.Check's verdict
    var disc = new Spyro2Disc(args[1]);
    var edits = Combined.Edits(disc, args[2]);
    edits.Write(args[3]);
    int bad = Combined.Memory(disc, edits);
    var problems = Spyro2Export.Check(disc, edits);
    foreach (var p in problems) Console.WriteLine("PROBLEM: " + p);
    Console.WriteLine(bad == 0 && problems.Count == 0 ? "COMBINE_OK" : $"COMBINE_FAILED {bad} memory, {problems.Count} problems");
    return bad == 0 && problems.Count == 0 ? 0 : 1;
}
if (args.Length >= 3 && args[0] == "--enemies") return Research.Enemies(args[1], args[2], args.Length >= 4 && args[3] != "-" ? args[3] : null, args.Length >= 5 ? args[4] : null);
if (args.Length == 2 && args[0] == "--skies") return Research.Skies(args[1]);
if (args.Length is 4 or 5 && args[0] == "--build")
{
    // --build SPYRO2.bin edits.json out.bin [--any-gems]: a playable image with the edits (for the emulator); SPYRO1_IMAGE and
    // YOTD_IMAGE: the discs of the objects brought from the other two games, in a folder with the repository's level list
    var edits = Spyro2Edits.Read(args[2]);
    string? three = Environment.GetEnvironmentVariable("YOTD_IMAGE");
    var library = Environment.GetEnvironmentVariable("SPYRO1_IMAGE") is { Length: > 0 } one ? new Spyro.Editor.Core.Universal.UniversalSourceLibrary(one, Spyro.Editor.Core.Levels.LevelCatalog.Load(Environment.CurrentDirectory)) : null;
    if (library != null && three is { Length: > 0 }) Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Attach(library, new Spyro.Editor.Core.Music.YearOfTheDragonDisc(three));
    var result = Spyro2Export.Build(args[1], edits, args[3], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 5 && args[4] == "--any-gems", Spyro1 = library, YearOfTheDragonDisc = three });
    foreach (var l in result.Levels.Where(l => l.EntryBytes != l.ReleaseEntryBytes || l.AddedObjects > 0 || l.MemoryGrowth != 0))
        Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, {l.RemovedObjects} removed, gems {l.Gems}/{l.ReleaseGems}, memory +{l.MemoryGrowth} of {l.MemoryRoom}, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}, room left {result.WadRoomSectors} sectors");
    return 0;
}
if (args.Length >= 6 && args[0] == "--compile") return CompileCommands.Compile(args[1], args[2], args[3], args[4], args[5], [.. args.Skip(6)]);
if (args.Length == 2 && args[0] == "--movers") return Research.Movers(args[1]);
if (args.Length == 4 && args[0] == "--case")
{
    // --case SPYRO2.bin level class: where a class's update and spawn cases start in the level's overlay (research).
    var level = Spyro2Levels.Find(args[2]);
    var o = Spyro2Overlay.Read(new Spyro2Disc(args[1]), level);
    int cls = int.Parse(args[3]);
    Console.WriteLine($"{level.Name} class {cls}: update case {(o.Update.Cases.TryGetValue(cls, out var u) ? $"0x{u:X8}" : "none")}, spawn case {(o.Spawn.Cases.TryGetValue(cls, out var s) ? $"0x{s:X8}" : "none")}");
    if (cls < 0) foreach (var (c, at) in o.Update.Cases.OrderBy(x => x.Value)) Console.WriteLine($"  update {c}: 0x{at:X8}");
    if (o.Update.Traces.TryGetValue(cls, out var trace)) Console.WriteLine("  trace: " + string.Join(" ", trace.Select(a => $"{a:X8}")));
    Console.WriteLine($"  update function 0x{o.Update.Function:X8}, tree 0x{o.Update.TreeStart:X8}, class register {o.Update.ClassRegister}");
    return 0;
}
if (args.Length >= 4 && args[0] == "--home-places")
{
    // --home-places repo DOORWAYS SIZE [seeds]: how many doorway places random homeworlds get (research).
    var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(args[1]);
    int want = int.Parse(args[2]); var size = Enum.Parse<Spyro.Editor.Core.Generation.LevelSize>(args[3], true);
    int n = args.Length > 4 ? int.Parse(args[4]) : 12, full = 0;
    for (int seed = 1; seed <= n; seed++)
    {
        var r = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(new Spyro.Editor.Core.Generation.RandomLevelOptions { Seed = seed, Size = size, Doorways = want, Hazards = false, Rivers = false, ForGame = Spyro.Editor.Core.Generation.SceneryGame.Spyro2 }, catalog, compile: false);
        if (r.Doorways.Count >= want) full++;
        Console.WriteLine($"seed {seed}: {r.Doorways.Count} of {want} ({r.Report.Style}, {r.Report.Layout}, {r.Scene.Surfaces.Count} faces)");
    }
    Console.WriteLine($"{full} of {n} seeds have all {want}");
    return 0;
}
return Usage();
