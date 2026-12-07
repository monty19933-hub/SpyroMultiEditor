using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

// The fly-in "like Spyro the Dragon" (Spyro2FlyIn).
//   (no arguments) / --source-free                        checks that need no disc (the regression gate's)
//   --build SPYRO2.bin out.bin LEVEL[,LEVEL…] [USA.bin repo]  a test image with the fly-in in those levels (and, with
//                                                          Spyro the Dragon's disc, three of its gems ahead of the first one's start)
//   --read image.bin [SPYRO2.bin]                          which levels carry a fly-in and what it shows (with the release:
//                                                          a stand-in class the level's own code handles marked)
//   --program                                              the program's size and labels
if (args.Length == 0 || args[0] == "--source-free") { Console.WriteLine($"FLYIN_FREE_OK checks={SourceFree.Run()}"); return 0; }
if (args.Length >= 4 && args[0] == "--build")
{
    var disc = new Spyro2Disc(args[1]);
    UniversalSourceLibrary? lib = args.Length >= 6 ? new UniversalSourceLibrary(args[4], LevelCatalog.Load(args[5])) : null;
    var edits = new Spyro2Edits();
    bool first = true;
    foreach (string name in args[3].Split(','))
    {
        var level = Spyro2Levels.Find(name);
        Spyro2LookEditing.SetFlyIn(edits, level, true);
        if (first && lib is not null)
        {
            var data = Spyro2LevelData.Read(disc, level);
            var l = edits.For(level);
            l.FromSpyro1 ??= new();
            double a = data.StartHeading / 256.0 * 2 * Math.PI;
            int[] gems = [0x53, 0x55, 0x57];
            for (int i = 0; i < gems.Length; i++)
            {
                float d = 120 * (i + 1);
                var at = new Vector3f(data.Start.X + d * (float)Math.Cos(a), data.Start.Y + d * (float)Math.Sin(a), data.Start.Z);
                l.FromSpyro1.Add(gems[i], "stonehill", at, 0);
                Console.WriteLine($"{name}: Spyro the Dragon gem {gems[i]:X2} at {at.X:0},{at.Y:0},{at.Z:0}");
            }
        }
        first = false;
    }
    var options = new Spyro2ExportOptions { Spyro1 = lib, AllowGemTotalChange = true };
    foreach (var p in Spyro2Export.Check(disc, edits, options)) Console.WriteLine("problem: " + p);
    var result = Spyro2Export.Build(args[1], edits, args[2], options);
    foreach (var l in result.Levels) Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, memory +{l.MemoryGrowth} of {l.MemoryRoom}");
    Report(new Spyro2Disc(args[2], false));
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors)");
    return 0;
}
if (args.Length == 2 && args[0] == "--fit")
{
    // Whether each offered level takes the fly-in alone (its own refusal words otherwise).
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc).Where(l => Spyro2FlyIn.Offered(l.Index)))
    {
        var edits = new Spyro2Edits();
        Spyro2LookEditing.SetFlyIn(edits, level, true);
        string? problem = null;
        try { var r = Spyro2Export.WriteLevel(disc, level, edits.For(level), new Spyro2ExportOptions { AllowGemTotalChange = true }); var plan = Spyro2FlyIn.Read(r.Overlay!)!; problem = $"fits: gems into class {plan.Pairs[0].Source}, {plan.Entries.Count} gems listed"; }
        catch (InvalidDataException e) { problem = e.Message; }
        Console.WriteLine($"{level.Index,2} {level.Name,-18} {problem}");
    }
    return 0;
}
if (args.Length == 3 && args[0] == "--doors")
{
    // A homeworld's doorways (for the emulator harness: walk into one): param, destination level id, bottom middle and
    // the way out (radians, the harness's convention), editor units.
    var disc = new Spyro2Disc(args[1]);
    var level = Spyro2Levels.Find(args[2]);
    var data = Spyro2LevelData.Read(disc, level);
    byte[] entry = Spyro2Levels.ReadEntry(disc, level);
    var subs = Spyro2LevelData.Subfile(entry, level.Name);
    var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
    var table = Spyro2Homeworlds.PortalTable(file.Rest);
    foreach (var door in Spyro2Homeworlds.Doorways(data, file))
    {
        if (door.Outline.Count < 5 || table is not { } t) continue;
        int id = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(file.Rest.AsSpan(t.At + 8 + 68 * door.Record + 64)) >> 16;
        var a = door.Outline[0]; var b = door.Outline[^1];
        double out_ = Math.Atan2(-(b.X - a.X), b.Y - a.Y);
        Console.WriteLine($"param {door.Param} id {id} bottom {(a.X + b.X) / 2:0} {(a.Y + b.Y) / 2:0} {Math.Min(a.Z, b.Z):0} out {out_:0.000}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--rooms")
{
    // Every level's memory room in a built image, as Create BIN measures it (Spyro2Memory.Room).
    var built = new Spyro2Disc(args[1], false);
    foreach (var level in Spyro2Levels.Read(built))
        Console.WriteLine($"{level.Index,2} {level.Name}: room {Spyro2Memory.Room(built.Executable(), built.WadEntry(0), built.WadEntrySize(level.OverlayEntry), level, built.WadEntry(level.DataEntry)):N0} bytes (overlay {built.WadEntrySize(level.OverlayEntry):N0}, data {built.WadEntrySize(level.DataEntry):N0})");
    return 0;
}
if (args.Length is 2 or 3 && args[0] == "--read") { Report(new Spyro2Disc(args[1], false), args.Length == 3 ? new Spyro2Disc(args[2]) : null); return 0; }
if (args.Length == 1 && args[0] == "--program")
{
    var plan = SourceFree.SamplePlan();
    var (words, labels) = Spyro2FlyIn.Program(plan, 0x80090000);
    Console.WriteLine($"program {words.Length * 4} bytes with the sample table");
    foreach (var (k, v) in labels.OrderBy(p => p.Value)) Console.WriteLine($"  {v:X8} {k}");
    return 0;
}
Console.Error.WriteLine("usage: --source-free | --build SPYRO2.bin out.bin LEVELS [USA.bin repo] | --read image.bin | --program");
return 2;

static void Report(Spyro2Disc built, Spyro2Disc? release = null)
{
    foreach (var level in Spyro2Levels.Read(built))
    {
        if (Spyro2FlyIn.Read(built.WadEntry(level.OverlayEntry)) is not { } plan) continue;
        // (With the release disc: a stand-in class the level's own code handles is marked "HAS CODE".)
        var own = release is null ? null : Spyro2Overlay.Parse(level, Spyro2Levels.ReadOverlay(release, level));
        string Mark(int c) => own is not null && (own.Update.Handles(c) || own.Spawn.Handles(c)) ? " HAS CODE" : "";
        Console.WriteLine($"{level.Name}: fly-in \"{plan.Title}\", {plan.ObjectCount} objects (chest #{plan.ChestRecord}, gems from #{plan.FirstSlot}), " +
            $"stand-ins {string.Join(" ", plan.Pairs.Select(p => $"{p.Alias}<-{p.Source}{Mark(p.Alias)}"))}, {plan.Entries.Count} gems ({plan.ForeignEntries} of another game)");
    }
}
