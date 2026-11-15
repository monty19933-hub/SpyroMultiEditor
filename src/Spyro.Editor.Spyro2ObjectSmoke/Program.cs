using Spyro.Editor.Core.Spyro2;

// Spyro 2: objects from other levels.
//   --source-free           synthetic overlays and levels (no disc): switches, code analysis, the brought code run on a
//                           test CPU, model faces, texture room, sounds, the edits file, a whole bring loaded as the game would
//   --disc SPYRO2.bin       every level's program read; every class's travel needs; real brings checked and loaded
//   --survey SPYRO2.bin     per level: its switches, then per class what its code reaches and needs
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return SourceFree.Run();
if (args.Length == 2 && args[0] == "--disc") return DiscBacked.Run(args[1]);
if (args.Length >= 2 && args[0] == "--survey")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        var o = Spyro2Overlay.Read(disc, level);
        Console.WriteLine($"== {level.Index} {level.Name}: update 0x{o.Update.Function:X8} {o.Update.Cases.Count} cases (default 0x{o.Update.Default:X8}), spawn 0x{o.Spawn.Function:X8} {o.Spawn.Cases.Count} cases (default 0x{o.Spawn.Default:X8}), particles {o.ParticleKinds.Count}/{o.ParticleKindCount}, data {o.CodeStart - Spyro2Overlay.Base} bytes");
        if (args.Length == 3 && args[2] == "--brief") continue;
        foreach (var cls in o.Update.Cases.Keys.Order())
        {
            var c = Spyro2CodeReach.Analyse(o, cls, withSpawn: true);
            Console.WriteLine($"  {cls,4} {Spyro2Classes.Find(cls).Name,-32} {c.Bytes,6} B calls {c.OverlayCalls.Count} tables {c.JumpTables.Count} spawns [{string.Join(",", c.Spawns.Order())}]{(c.UnknownSpawns > 0 ? $"+{c.UnknownSpawns}?" : "")} becomes [{string.Join(",", c.BecomesClasses.Order())}] models [{string.Join(",", c.ModelReads.Order())}] particles [{string.Join(",", c.ParticleKinds.Order())}] sounds {c.Sounds.Count}{(c.Problems.Count > 0 ? " PROBLEMS: " + string.Join("; ", c.Problems.Distinct().Take(3)) : "")}");
        }
    }
    return 0;
}
if (args.Length >= 3 && args[0] == "--plan")
{
    // --plan SPYRO2.bin edits.json : what Create BIN would write for each level with brought objects (no image written)
    var disc = new Spyro2Disc(args[1]);
    var edits = Spyro2Edits.Read(args[2]);
    foreach (var l in edits.Levels)
    {
        var level = Spyro2Levels.All[l.Level];
        try
        {
            var (data, write) = Spyro2Export.Preview(disc, level, l);
            Print(write);
            foreach (var o in data.Objects.Skip(data.Objects.Count - (l.Imported?.Objects.Count ?? 0)))
                Console.WriteLine($"   object {o.Index}: class {o.Class} {Spyro2Classes.Label(o)} at {o.Position.X:0},{o.Position.Y:0},{o.Position.Z:0}");
        }
        catch (InvalidDataException e) { Console.WriteLine($"{level.Name}: REFUSED: {e.Message}"); }
    }
    return 0;
}
if (args.Length == 4 && args[0] == "--pairs")
{
    // --pairs SPYRO2.bin level class: the address pairs of a class's code
    var disc = new Spyro2Disc(args[1]);
    var o = Spyro2Overlay.Read(disc, Spyro2Levels.Find(args[2]));
    var c = Spyro2CodeReach.Analyse(o, int.Parse(args[3]), withSpawn: false);
    foreach (var p in c.Pairs.Where(p => p.Uses.Count > 0))
        Console.WriteLine($"lui 0x{p.Lui:X8}: " + string.Join(", ", p.Uses.Select(u => $"0x{u.At:X8}->0x{u.Address:X8}")));
    foreach (var t in c.JumpTables) Console.WriteLine($"table 0x{t.Table:X8} x{t.Count} at jr 0x{t.Jr:X8}");
    Console.WriteLine($"code {c.Bytes} bytes, from 0x{c.Code.Min():X8} to 0x{c.Code.Max():X8}; data area ends 0x{o.CodeStart:X8}");
    return 0;
}
if (args.Length == 3 && args[0] == "--who-calls")
{
    // --who-calls SPYRO2.bin address: per level, the classes whose code calls an executable function
    var disc = new Spyro2Disc(args[1]);
    uint target = Convert.ToUInt32(args[2], 16);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        var o = Spyro2Overlay.Read(disc, level);
        var hits = o.Update.Cases.Keys.Where(c => Spyro2CodeReach.Analyse(o, c, withSpawn: false).Code.Any(a => (o.Word(a) >> 26) == 3 && Spyro.Editor.Core.Universal.UniversalMips.BranchTarget(o.Word(a), a) == target)).ToList();
        if (hits.Count > 0) Console.WriteLine($"{level.Name}: " + string.Join(", ", hits.Select(c => $"{c} {Spyro2Classes.Find(c).Name}")));
    }
    return 0;
}
if (args.Length == 3 && args[0] == "--map")
{
    // --map SPYRO2.bin edits.json : where each brought class's code went (for emulator breakpoints)
    var disc = new Spyro2Disc(args[1]);
    foreach (var l in Spyro2Edits.Read(args[2]).Levels)
    {
        var (_, write) = Spyro2Export.Preview(disc, Spyro2Levels.All[l.Level], l);
        if (write.Imported?.Code is not { } code) continue;
        Console.WriteLine($"{write.Level.Name}: bundle at 0x{code.BundleAddress:X8} ({code.BundleBytes} bytes)");
        for (int i = 0; i < code.Copies.Count; i++)
        {
            var (a, map, dataAt) = code.Copies[i];
            Console.WriteLine($"  {a.Level.Name}: data 0x{dataAt:X8}, update 0x{a.Update.Function:X8} -> 0x{map.GetValueOrDefault(a.Update.Function):X8}, chain 0x{map.GetValueOrDefault(a.Update.TreeStart):X8}, return 0x{map.GetValueOrDefault(a.UpdateReturn):X8}");
            foreach (int c in code.Sources[i].Classes)
                Console.WriteLine($"    class {c}: update case 0x{a.Update.Cases.GetValueOrDefault(c):X8} -> 0x{map.GetValueOrDefault(a.Update.Cases.GetValueOrDefault(c)):X8}" + (a.Spawn.Cases.TryGetValue(c, out uint s) ? $", spawn case 0x{s:X8} -> 0x{map.GetValueOrDefault(s):X8}" : ""));
        }
    }
    return 0;
}
if (args.Length == 3 && args[0] == "--catalog")
{
    // --catalog SPYRO2.bin out.md : what each level's objects need to travel (the per-class table)
    var rows = Spyro2ObjectCatalog.Read(new Spyro2Disc(args[1]));
    List<string> lines = ["| Level | Class | Name | Kind | Placed | Levels with its code | Code it brings (bytes) | Makes | Model bytes | Picture area (halfwords) | Sounds | Settings bytes | Travels |", "|---|---|---|---|---|---|---|---|---|---|---|---|---|"];
    foreach (var r in rows)
        lines.Add($"| {r.Level.Name} | {r.Class} | {r.Name} | {r.Category} | {r.Placed} | {r.LevelsWithCode} | {(r.LevelsWithCode == 29 ? "none (every level has it)" : r.CodeBytes.ToString())} | {string.Join(", ", r.Makes)} | {r.ModelBytes} | {r.TextureHalfwords} | {r.Sounds} | {r.SettingsBytes} | {(r.CanTravel ? "yes" : "no: " + r.Refusal)} |");
    File.WriteAllLines(args[2], lines);
    Console.WriteLine($"{rows.Count} classes, {rows.Count(r => r.CanTravel)} can travel");
    foreach (var g in rows.Where(r => !r.CanTravel).GroupBy(r => r.Refusal!.Split(':')[0])) Console.WriteLine($"  {g.Count()} x {g.Key}");
    return 0;
}
if (args.Length == 5 && args[0] == "--ground")
{
    // --ground SPYRO2.bin level x y (world units): heights (world units) of the collision under the point
    var data = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    float px = float.Parse(args[3]) / 16, py = float.Parse(args[4]) / 16;
    foreach (var tri in data.Collision)
    {
        var (a, b, c) = (tri.A, tri.B, tri.C);
        float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
        if (MathF.Abs(d) < 1e-6f) continue;
        float l1 = ((b.Y - c.Y) * (px - c.X) + (c.X - b.X) * (py - c.Y)) / d, l2 = ((c.Y - a.Y) * (px - c.X) + (a.X - c.X) * (py - c.Y)) / d, l3 = 1 - l1 - l2;
        if (l1 < 0 || l2 < 0 || l3 < 0) continue;
        Console.WriteLine($"ground at {(l1 * a.Z + l2 * b.Z + l3 * c.Z) * 16:0} (kind {tri.Kind})");
    }
    return 0;
}
if (args.Length >= 4 && args[0] == "--build")
{
    // --build SPYRO2.bin edits.json out.bin [--any-gems]
    var edits = Spyro2Edits.Read(args[2]);
    var result = Spyro2Export.Build(args[1], edits, args[3], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 5 && args[4] == "--any-gems" });
    foreach (var l in result.Levels) Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, gems {l.Gems}/{l.ReleaseGems}, memory +{l.MemoryGrowth} of {l.MemoryRoom}, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}");
    return 0;
}
return Fail("usage: --survey SPYRO2.bin [--brief] | --plan SPYRO2.bin edits.json | --build SPYRO2.bin edits.json out.bin");

static void Print(Spyro2LevelWriteResult w)
{
    Console.WriteLine($"{w.Level.Name}: gems {w.Gems}/{w.ReleaseGems}, memory +{w.MemoryGrowth:N0} of {w.MemoryRoom:N0}, entry {w.Entry.Length:N0}, overlay {(w.Overlay is null ? "unchanged" : w.Overlay.Length.ToString("N0"))}");
    if (w.Imported is { } r)
        Console.WriteLine($"   brought {r.Objects}: code from [{string.Join(", ", r.CodeFrom)}] classes [{string.Join(",", r.CodeClasses)}] spawn set-ups [{string.Join(",", r.SpawnClasses)}] models [{string.Join(",", r.Models)}] texels {r.TextureHalfwords} palettes {r.Palettes} sounds {r.Sounds} ({r.SoundBytes:N0} B) overlay +{r.OverlayGrowth:N0} models +{r.ModelBytes:N0} data +{r.DataBytes:N0} memory +{r.MemoryGrowth:N0} gems {r.Gems}" +
            (r.Warnings.Count > 0 ? "\n   warnings: " + string.Join(" | ", r.Warnings) : ""));
}
