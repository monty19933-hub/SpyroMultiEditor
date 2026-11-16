using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Spyro2CompilerSmoke;

// Spyro 2 terrain compiler checks and research.
//   --objects SPYRO2.bin level [x y r]   a level's objects (editor units), optionally near a point
static int Usage() { Console.WriteLine("usage: --objects SPYRO2.bin level [x y r]"); return 2; }

if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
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
    // --build SPYRO2.bin edits.json out.bin [--any-gems]: a playable image with the edits (for the emulator)
    var edits = Spyro2Edits.Read(args[2]);
    var result = Spyro2Export.Build(args[1], edits, args[3], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 5 && args[4] == "--any-gems" });
    foreach (var l in result.Levels.Where(l => l.EntryBytes != l.ReleaseEntryBytes || l.AddedObjects > 0 || l.MemoryGrowth != 0))
        Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, {l.RemovedObjects} removed, gems {l.Gems}/{l.ReleaseGems}, memory +{l.MemoryGrowth} of {l.MemoryRoom}, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}, room left {result.WadRoomSectors} sectors");
    return 0;
}
if (args.Length >= 6 && args[0] == "--compile") return CompileCommands.Compile(args[1], args[2], args[3], args[4], args[5], [.. args.Skip(6)]);
if (args.Length == 2 && args[0] == "--movers") return Research.Movers(args[1]);
return Usage();
