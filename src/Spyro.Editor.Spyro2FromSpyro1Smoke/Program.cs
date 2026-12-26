using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

// Spyro 2: objects of Spyro the Dragon.
//   --source-free                         synthetic models and levels (no disc)
//   --list SPYRO2.bin level               the level's start and objects (for test edits)
//   --plan SPYRO2.bin SPYRO1.bin repo edits.json         what Create BIN would write (no image)
//   --build SPYRO2.bin SPYRO1.bin repo edits.json out.bin [--any-gems]
//   --catalog SPYRO2.bin SPYRO1.bin repo level           the kinds and refusals for one level
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return FromSpyro1Checks.Run();
if (args.Length == 2 && args[0] == "--free-classes")
{
    var disc = new Spyro2Disc(args[1]);
    var used = new HashSet<int>();
    foreach (var level in Spyro2Levels.Read(disc))
    {
        var o = Spyro2Overlay.Read(disc, level);
        used.UnionWith(o.Update.Cases.Keys); used.UnionWith(o.Spawn.Cases.Keys);
        used.UnionWith(Spyro2LevelData.Read(disc, level).Objects.Select(x => x.Class));
        used.UnionWith(Spyro2Models.Registered(Spyro2Levels.ReadEntry(disc, level)).Select(r => r.Class));
    }
    Console.WriteLine($"free: {string.Join(",", Enumerable.Range(1, 767).Where(c => !used.Contains(c)))}");
    return 0;
}
if (args.Length == 3 && args[0] == "--list")
{
    var data = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    Console.WriteLine($"start {data.Start.X:0.#},{data.Start.Y:0.#},{data.Start.Z:0.#} heading {data.StartHeading}");
    foreach (var o in data.Objects) Console.WriteLine($"{o.Index,4} {o.Class,5} {Spyro2Classes.Find(o.Class).Name,-34} {o.Position.X,8:0.#} {o.Position.Y,8:0.#} {o.Position.Z,7:0.#} v50 {o.Byte50}");
    return 0;
}
// YOTD_DISC: the Year of the Dragon disc is attached too, so objects whose "level" is a Year of the Dragon kind ("yotd:frog")
// come in as their Spyro the Dragon conversions.
UniversalSourceLibrary Library(string disc, string repo)
{
    var lib = new UniversalSourceLibrary(disc, LevelCatalog.Load(repo));
    if (Environment.GetEnvironmentVariable("YOTD_DISC") is { Length: > 0 } yotd) Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Attach(lib, new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd));
    return lib;
}
if (args.Length == 5 && args[0] == "--plan")
{
    var disc = new Spyro2Disc(args[1]);
    var lib = Library(args[2], args[3]);
    foreach (var l in Spyro2Edits.Read(args[4]).Levels)
    {
        var level = Spyro2Levels.All[l.Level];
        try
        {
            var (write, r) = Spyro2Spyro1Import.Preview(disc, level, l, lib);
            Console.WriteLine($"{level.Name}: gems {write.Gems}/{write.ReleaseGems}, memory +{write.MemoryGrowth:N0} of {write.MemoryRoom:N0}, entry {write.Entry.Length:N0}, overlay {(write.Overlay is null ? "unchanged" : write.Overlay.Length.ToString("N0"))}");
            Console.WriteLine($"   from Spyro the Dragon: {r.Objects} objects, code from [{string.Join(", ", r.CodeFrom)}] texels {r.TextureHalfwords} palettes {r.Palettes} overlay +{r.OverlayGrowth:N0} models +{r.ModelBytes:N0} data +{r.DataBytes:N0} memory +{r.MemoryGrowth:N0} gems {r.Gems}");
            foreach (var k in r.Kinds) Console.WriteLine($"   0x{k.Spyro1Class:X3} ({k.SourceLevel}) {k.Role} -> class {k.Class}, behaviour of {k.HostClass} from {k.HostLevel}; model {k.ModelBytes:N0} bytes; animations [{string.Join(",", k.Animations)}]; own-class tests renamed {k.ClassTests}");
            if (r.Code is { } code)
                for (int i = 0; i < code.Copies.Count; i++)
                {
                    var (a, map, dataAt) = code.Copies[i];
                    Console.WriteLine($"   piece {i} from {a.Level.Name}: update 0x{a.Update.Function:X8} -> 0x{map.GetValueOrDefault(a.Update.Function):X8}, chain 0x{map.GetValueOrDefault(a.Update.TreeStart):X8}, return 0x{map.GetValueOrDefault(a.UpdateReturn):X8} classes [{string.Join(",", code.Sources[i].Classes)}]");
                }
            foreach (var w in r.Warnings) Console.WriteLine("   warning: " + w);
        }
        catch (InvalidDataException e) { Console.WriteLine($"{level.Name}: REFUSED: {e.Message}"); }
    }
    return 0;
}
if (args.Length >= 6 && args[0] == "--build")
{
    var edits = Spyro2Edits.Read(args[4]);
    var result = Spyro2Export.Build(args[1], edits, args[5], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 7 && args[6] == "--any-gems", Spyro1 = Library(args[2], args[3]),
        YearOfTheDragonDisc = Environment.GetEnvironmentVariable("YOTD_DISC") is { Length: > 0 } yotdDisc ? yotdDisc : null });
    foreach (var l in result.Levels) Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, gems {l.Gems}/{l.ReleaseGems}, memory +{l.MemoryGrowth} of {l.MemoryRoom}, drawing lists {l.DrawingKiB} KB, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}");
    return 0;
}
if (args.Length == 5 && args[0] == "--size-survey") return SizeSurvey.Run(args[1], args[2], args[3], args[4]);
if (args.Length == 5 && args[0] == "--yotd-catalog")
{
    // --yotd-catalog SPYRO2.bin SPYRO1.bin repo level (YOTD_DISC set): Year of the Dragon's kinds for one level.
    var disc = new Spyro2Disc(args[1]);
    var lib = Library(args[2], args[3]);
    foreach (var (y, c) in Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Spyro2Choices(disc, Spyro2Levels.Find(args[4]), lib))
        Console.WriteLine($"{y.Id,-12} {y.Name,-44} {c.Kind.Role,-11} donor {c.Kind.ClassHex} host {c.HostClass,4} {c.HostName,-28} {c.HostLevel,-16} {(c.CanAdd ? "ok" : "NO: " + c.Refusal)}");
    return 0;
}
if (args.Length == 5 && args[0] == "--catalog")
{
    var disc = new Spyro2Disc(args[1]);
    var lib = Library(args[2], args[3]);
    foreach (var c in Spyro2Spyro1Catalog.ForLevel(disc, Spyro2Levels.Find(args[4]), lib))
        Console.WriteLine($"{c.Kind.ClassHex} {c.Kind.Name,-36} {c.Kind.Role,-11} from {(c.SourceLevel.Length == 0 ? "(shared)" : c.SourceLevel),-15} host {c.HostClass,4} {c.HostName,-28} {c.HostLevel,-16} {(c.CanAdd ? "ok" : "NO: " + c.Refusal)}");
    return 0;
}
if (args.Length >= 7 && args[0] == "--render")
{
    // --render SPYRO2.bin SPYRO1.bin repo level class sourceLevel out.png [hostClass anim]: converted vs original vs a native model
    var disc = new Spyro2Disc(args[1]);
    var lib = Library(args[2], args[3]);
    var level = Spyro2Levels.Find(args[4]);
    int cls = Convert.ToInt32(args[5], 16);
    var kind = Spyro2Spyro1Catalog.Find(cls) ?? new(cls, "test", Spyro2Spyro1Role.Prop);
    byte[] entry = Spyro2Levels.ReadEntry(disc, level);
    var subs = Spyro2LevelData.Subfile(entry, level.Name);
    byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
    var space = new Spyro2TextureSpace(vram);
    foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
    var models = Spyro2Models.Parse(level, entry, disc.Executable());
    var regs = Spyro2Models.Registered(entry);
    var levelModels = models.Entries.Where(e => e.Slot > 0).Select(e => entry.AsSpan(subs[2].Offset + e.Offset, e.Length).ToArray()).ToList();
    foreach (var lm in levelModels) { space.MarkModel(lm); Spyro2PaletteStacks.MarkModel(space, lm); }
    var fade = Spyro2PaletteStacks.Read(vram, levelModels);
    uint[] steps = Spyro2Models.ShiftTable(disc.Executable());
    var (package, sourceVram) = Spyro2Spyro1Import.Model(lib, kind.Role == Spyro2Spyro1Role.Gem ? 0x53 : cls, args[6] == "-" ? "" : args[6]);
    var s1 = Spyro1Models.Read(package);
    byte[]? host = args.Length >= 9 && int.TryParse(args[8], out int hc) && models.Find(hc) is { } he ? entry.AsSpan(subs[2].Offset + he.Offset, he.Length).ToArray() : null;
    var spec = Spyro2Spyro1Convert.Spec(s1, sourceVram, space, vram, fade, kind, host, steps, kind.Name, level.Name, out var map, out int texels, out int pals);
    byte[] model = Spyro2ModelWriter.Write(spec, steps);
    int anim = args.Length >= 10 ? int.Parse(args[9]) : 0;
    List<List<Render.Tri>> views = [Render.Spyro2(model, vram, steps, Math.Min(anim, spec.Animations.Count - 1)), Render.Spyro1(s1, sourceVram)];
    var native = models.Entries.FirstOrDefault(e => e.Class == 555 && e.Animated) ?? models.Entries.First(e => e.Animated && e.Slot > 0);
    views.Add(Render.Spyro2(entry.AsSpan(subs[2].Offset + native.Offset, native.Length).ToArray(), vram, steps));
    var front = Render.Png(args[7], views);
    Console.WriteLine($"{kind.Name}: {s1.Animations.Count} animations, {s1.Animations[0].VertexCount} vertices, {s1.Animations[0].Faces.Count} faces -> model {model.Length} bytes, {spec.Faces.Count} triangles, texels {texels}, palettes {pals}, animations [{string.Join(",", map)}]; facing triangles converted/original/native {string.Join("/", front)}");
    return 0;
}
if (args.Length == 4 && args[0] == "--code")
{
    // --code SPYRO2.bin level class: what a class's code makes, turns into and reads, and whether the level runs all of it
    var disc = new Spyro2Disc(args[1]);
    var o = Spyro2Overlay.Read(disc, Spyro2Levels.Find(args[2]));
    var c = Spyro2CodeReach.Analyse(o, int.Parse(args[3]), withSpawn: false);
    Console.WriteLine($"handles {o.Update.Handles(int.Parse(args[3]))}; spawns [{string.Join(",", c.Spawns.Select(s => $"{s}:{o.Update.Handles(s)}"))}] becomes [{string.Join(",", c.BecomesClasses)}] models [{string.Join(",", c.ModelReads)}] particles [{string.Join(",", c.ParticleKinds)}] problems [{string.Join("; ", c.Problems)}] bytes {c.Bytes}");
    return 0;
}
if (args.Length >= 4 && args[0] == "--whose")
{
    // --whose SPYRO2.bin level address...: which class's code (update or spawn case) holds each address
    var disc = new Spyro2Disc(args[1]);
    var o = Spyro2Overlay.Read(disc, Spyro2Levels.Find(args[2]));
    foreach (var a in args.Skip(3).Select(x => Convert.ToUInt32(x, 16)))
    {
        var owners = o.Update.Cases.Keys.Where(c => Spyro2CodeReach.Analyse(o, c, withSpawn: true).Code.Contains(a)).ToList();
        Console.WriteLine($"0x{a:X8}: {string.Join(", ", owners.Select(c => $"{c} {Spyro2Classes.Find(c).Name}"))}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--room")
{
    // --room SPYRO2.bin: per level, the texture memory left for pictures (empty and unread halfwords) and memory room
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        var space = new Spyro2TextureSpace(vram);
        foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
        var models = Spyro2Models.Parse(level, entry, disc.Executable());
        foreach (var e in models.Entries.Where(e => e.Slot > 0)) { var m = entry.AsSpan(subs[2].Offset + e.Offset, e.Length); space.MarkModel(m); Spyro2PaletteStacks.MarkModel(space, m); }
        int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, entry);
        int big = 0; for (int h = 256; h >= 8; h /= 2) if (space.Find(16, h, 64, 1) is not null) { big = h; break; }
        Console.WriteLine($"{level.Index,2} {level.Name,-18} texture room {space.FreeHalfwords,7:N0} halfwords (tallest 16-wide block {big}), memory {room,9:N0}, models {models.Entries.Count(e => e.Slot > 0)}");
    }
    return 0;
}
if (args.Length >= 6 && args[0] == "--anims")
{
    // --anims SPYRO2.bin SPYRO1.bin repo out.png (s1 class level | s2 level class): each animation's first, middle and last frame
    var disc = new Spyro2Disc(args[1]);
    var lib = Library(args[2], args[3]);
    List<List<Render.Tri>> views = [];
    List<string> rows = [];
    if (args[5] == "s1")
    {
        int cls = Convert.ToInt32(args[6], 16);
        var (package, vram) = Spyro2Spyro1Import.Model(lib, cls, args[7]);
        var m = Spyro1Models.Read(package);
        for (int a = 0; a < m.Animations.Count; a++)
        {
            var an = m.Animations[a];
            rows.Add($"anim {a}: {an.Frames.Count} frames{(an.Problem is null ? "" : " (" + an.Problem + ")")}");
            if (an.Frames.Count == 0) continue;
            foreach (int f in new[] { 0, an.Frames.Count / 2, an.Frames.Count - 1 })
                views.Add(Render.Spyro1(m with { Animations = [an with { Frames = [an.Frames[f]] }] }, vram));
        }
    }
    else
    {
        var level = Spyro2Levels.Find(args[6]);
        int cls = int.Parse(args[7]);
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        var models = Spyro2Models.Parse(level, entry, disc.Executable());
        var e = models.Find(cls)!;
        byte[] model = entry.AsSpan(subs[2].Offset + e.Offset, e.Length).ToArray();
        uint[] steps = Spyro2Models.ShiftTable(disc.Executable());
        var anims = models.Animations(e);
        for (int a = 0; a < anims.Count; a++)
        {
            rows.Add($"anim {a}: {anims[a].Frames.Count} frames");
            foreach (int f in new[] { 0, anims[a].Frames.Count / 2, anims[a].Frames.Count - 1 })
                views.Add(Render.Spyro2(model, vram, steps, a, f));
        }
    }
    // Three views per animation, one animation per row.
    int n = views.Count / 3;
    for (int r = 0; r < n; r++) Render.Png(args[4] + $".{r}.png", views.Skip(3 * r).Take(3).ToList(), 160);
    Console.WriteLine(string.Join("\n", rows));
    return 0;
}
if (args.Length == 8 && args[0] == "--match")
{
    // --match SPYRO2.bin SPYRO1.bin repo s1class s1level s2level s2class: the measured shapes and the matching
    var disc = new Spyro2Disc(args[1]);
    var lib = Library(args[2], args[3]);
    var (package, _) = Spyro2Spyro1Import.Model(lib, Convert.ToInt32(args[4], 16), args[5]);
    var m = Spyro1Models.Read(package);
    var level = Spyro2Levels.Find(args[6]);
    byte[] entry = Spyro2Levels.ReadEntry(disc, level);
    var subs = Spyro2LevelData.Subfile(entry, level.Name);
    var models = Spyro2Models.Parse(level, entry, disc.Executable());
    var e = models.Find(int.Parse(args[7]))!;
    var host = Spyro2Spyro1Convert.Host(entry.AsSpan(subs[2].Offset + e.Offset, e.Length).ToArray(), Spyro2Models.ShiftTable(disc.Executable()));
    var usable = Enumerable.Range(0, m.Animations.Count).Where(a => m.Animations[a].VertexCount == m.Animations[0].VertexCount).ToList();
    var scale = Spyro2Spyro1Convert.Scale(usable.SelectMany(a => m.Animations[a].Frames));
    foreach (int a in usable) Console.WriteLine($"spyro1 {a}: {Spyro2Spyro1Convert.Measure(m.Animations[a].Frames, scale)}");
    for (int h = 0; h < host.Count; h++) Console.WriteLine($"spyro2 {h}: {host[h].Shape}");
    Console.WriteLine("match: " + string.Join(",", Spyro2Spyro1Convert.Match(m, usable, host)));
    return 0;
}
if (args.Length == 4 && args[0] == "--case")
{
    // --case SPYRO2.bin level class: the class's update case, disassembled (for reading what it checks)
    var disc = new Spyro2Disc(args[1]);
    var o = Spyro2Overlay.Read(disc, Spyro2Levels.Find(args[2]));
    var c = Spyro2CodeReach.Analyse(o, int.Parse(args[3]), withSpawn: false);
    foreach (uint a in c.Code.Order()) Console.WriteLine($"{a:X8}: {o.Word(a):X8}");
    return 0;
}
return Fail("usage: --source-free | --list | --plan | --build | --catalog | --render | --code");
