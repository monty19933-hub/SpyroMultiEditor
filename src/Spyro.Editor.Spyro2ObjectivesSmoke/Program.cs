using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

// Spyro 2 as the objectives' host: Spyro the Dragon's dragons and Year of the Dragon's eggs counted in Spyro 2.
//   (no arguments) / --source-free                 checks that need no disc (the regression gate's)
//   --build SPYRO2.bin USA.bin repo YOTD.bin out.bin   a test image: dragons and eggs in Glimmer and Hurricos
//   --fit SPYRO2.bin USA.bin repo YOTD.bin            whether a dragon and an egg fit into each level
//   --space SPYRO2.bin LEVEL [ROW] | all              a level's texture half as the import sees it (or every level's room)
//   --vram-diff SPYRO2.bin IMAGE.bin LEVEL            which texels of a level a built image changed
//   --read image.bin SPYRO2.bin                    which levels carry the program and how many objectives
//   --program                                      the code's size and labels
//   --talk SPYRO2.bin [out.tsv]                    every person's line measured: kept, or said otherwise on a new ground
//   --waits SPYRO2.bin                             whom the people wait for, and that nobody with a reward waits for a thing put away
//   --talk-built IMAGE.bin SPYRO2.bin             a built image's lines that say the new words
if (args.Length == 0 || args[0] == "--source-free") { Console.WriteLine($"SPYRO2_OBJECTIVES_FREE_OK checks={SourceFree.Run()}"); return 0; }
if (args.Length == 4 && args[0] == "--objective-models")
{
    // The dragon's and the egg's models as Spyro the Dragon packages: animations, frames, vertices, faces.
    var lib = new UniversalSourceLibrary(args[1], Spyro.Editor.Core.Levels.LevelCatalog.Load(args[2]));
    Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Attach(lib, new Spyro.Editor.Core.Music.YearOfTheDragonDisc(args[3]));
    foreach (var (name, cls, src) in new[] { ("dragon", Spyro2Objectives.DragonModelClass, Spyro2Objectives.DragonSource(lib)!), ("egg", Spyro2Objectives.EggId, Spyro2Objectives.EggSource) })
    {
        var (package, _) = Spyro2Spyro1Import.Model(lib, cls, src);
        var m = Spyro1Models.Read(package);
        Console.WriteLine($"{name}: package {package.Length} bytes, still {m.Still}, animations {m.Animations.Count}: " + string.Join("; ", m.Animations.Select(a => $"{a.Frames.Count} frames x {a.VertexCount} vertices, {a.Faces.Count} faces ({a.Faces.Count(f => f.Textured)} textured, {a.Faces.Count(f => f.Corners.Length == 4)} quads)")));
    }
    return 0;
}
if (args.Length >= 4 && args[0] == "--kinds-fit")
{
    // Every kind from Spyro the Dragon alone in each level (or the levels named after the repo): fits as it is, fits with its
    // pictures smaller or in plain colours (the fallbacks), or refused (and why).
    var disc = new Spyro2Disc(args[1]);
    var lib = new UniversalSourceLibrary(args[2], Spyro.Editor.Core.Levels.LevelCatalog.Load(args[3]));
    var only = args.Skip(4).ToHashSet(StringComparer.OrdinalIgnoreCase);
    int fit = 0, half = 0, plain = 0, refusedTexture = 0, refusedOther = 0;
    foreach (var level in Spyro2Levels.Read(disc).Where(l => only.Count == 0 || only.Contains(l.Name)))
    {
        List<string> rows = [];
        foreach (var kind in Spyro2Spyro1Catalog.Kinds.Where(k => k.Role is Spyro2Spyro1Role.Enemy or Spyro2Spyro1Role.Fodder))
        {
            string source = Spyro2Spyro1Import.ModelLevel(lib, kind.Class) ?? "";
            if (source.Length == 0 && !Spyro2Spyro1Import.IsShared(lib, kind.Class)) continue;
            if (Spyro2Spyro1Import.HostFor(disc, level, kind) is null) continue;
            var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, FromSpyro1 = new() };
            edits.FromSpyro1.Add(kind.Class, source, new(4096, 4096, 64), 0);
            string verdict;
            try
            {
                var (_, report) = Spyro2Spyro1Import.Preview(disc, level, edits, lib);
                bool h = report.Warnings.Any(w => w.Contains("smaller pictures")), p = report.Warnings.Any(w => w.Contains("plain colours"));
                if (p) plain++; else if (h) half++; else fit++;
                verdict = p ? "plain colours" : h ? "smaller pictures" : "fits";
            }
            catch (InvalidDataException e)
            {
                bool t = e.Message.Contains("texture memory");
                if (t) refusedTexture++; else refusedOther++;
                verdict = "refused: " + e.Message;
            }
            rows.Add($"  {kind.Name}: {verdict}");
        }
        Console.WriteLine($"{level.Name}"); foreach (var r in rows) Console.WriteLine(r);
    }
    Console.WriteLine($"KINDS fits {fit}, smaller pictures {half}, plain colours {plain}, refused for texture memory {refusedTexture}, refused otherwise {refusedOther}");
    return 0;
}
if (args.Length == 4 && args[0] == "--spawns")
{
    // What a class's code in a level makes (spawns), and those classes' models (static parts).
    var disc = new Spyro2Disc(args[1]);
    var level = Spyro2Levels.Find(args[2]);
    var overlay = Spyro2Overlay.Parse(level, Spyro2Levels.ReadOverlay(disc, level));
    int cls = int.Parse(args[3]);
    var c = Spyro2CodeReach.Analyse(overlay, cls, withSpawn: false);
    Console.WriteLine($"{level.Name} class {cls}: spawns [{string.Join(", ", c.Spawns)}], becomes [{string.Join(", ", c.BecomesClasses)}], reads models [{string.Join(", ", c.ModelReads)}]");
    var models = Spyro2Models.Read(disc, level);
    foreach (int s2 in c.Spawns.Concat(c.ModelReads).Distinct())
        if (models.Find(s2) is { } e)
        {
            byte[] whole = Spyro2Levels.ReadEntry(disc, level);
            var (start, _) = Spyro2LevelData.Subfile(whole, level.Name)[2];
            string parts = e.Animated ? "" : $", {Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2StaticModels.Read(whole.AsSpan(start + e.Offset, e.Length).ToArray()).Count} parts";
            Console.WriteLine($"  class {s2}: model {e.Length} bytes, {(e.Animated ? "animated" : "static")}{parts}");
        }
    return 0;
}
if (args.Length == 3 && args[0] == "--talk-built")
{
    // A built image (and the release it was built from): each level's lines that now say the new words (and whether they
    // still carry a recorded speech). The new words are made from the release's lines, as Create BIN makes them.
    var disc = new Spyro2Disc(args[1], false);
    var release = new Spyro2Disc(args[2], false);
    int n = 0;
    foreach (var level in Spyro2Levels.Read(disc))
    {
        IReadOnlyList<Spyro2TalkLine> Read(Spyro2Disc d) { byte[] e = d.WadEntry(level.DataEntry); var s = Spyro2LevelData.Subfile(e, level.Name); return Spyro2Talk.Lines(level.Index, e.AsSpan(s[3].Offset, s[3].Size).ToArray(), level.Name); }
        var was = Read(release);
        var newWords = was.Select(l => Spyro2Talk.RewriteOf(level.Index, l.Text)?.Words(l.Text, was.Select(o => o.Text))).OfType<string>().ToHashSet();
        foreach (var l in Read(disc))
            if (newWords.Contains(l.Text)) { n++; Console.WriteLine($"{level.Name} | {l.Speaker} #{string.Join(",", l.Objects)} | voiced {l.Voiced} | {l.Text}"); }
    }
    Console.WriteLine($"TALK_BUILT {n} lines say the new words");
    return 0;
}
if (args.Length == 2 && args[0] == "--waits") { Waits.Lab(args[1]); return 0; }
if (args.Length is 2 or 3 && args[0] == "--talk") { Talk.Lab(args[1], args.Length == 3 ? args[2] : null); return 0; }
if (args.Length == 6 && args[0] == "--build") { DiscBuild.Run(args[1], args[2], args[3], args[4], args[5]); return 0; }
if (args.Length == 5 && args[0] == "--fit") { DiscBuild.Fit(args[1], args[2], args[3], args[4]); return 0; }
if (args.Length == 4 && args[0] == "--vram-diff")
{
    // Which texels of a level's half a built image changed (runs of x per 8-row band).
    var level = Spyro2Levels.Find(args[3]);
    byte[] Vram(Spyro2Disc d) { byte[] e = d.WadEntry(level.DataEntry); var subs = Spyro2LevelData.Subfile(e, level.Name); return e.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray(); }
    byte[] a = Vram(new Spyro2Disc(args[1])), b = Vram(new Spyro2Disc(args[2], false));
    for (int y0 = 0; y0 < 512; y0 += 8)
    {
        var xs = new SortedSet<int>();
        for (int y = y0; y < y0 + 8; y++) for (int x = 0; x < 512; x++) { int i = (y * 512 + x) * 2; if (a[i] != b[i] || a[i + 1] != b[i + 1]) xs.Add(x); }
        if (xs.Count == 0) continue;
        var runs = new List<string>(); int s0 = -2, prev = -2;
        foreach (int x in xs) { if (x != prev + 1) { if (s0 >= 0) runs.Add($"{s0}-{prev}"); s0 = x; } prev = x; }
        runs.Add($"{s0}-{prev}");
        Console.WriteLine($"rows {y0}-{y0 + 7}: {string.Join(", ", runs)}");
    }
    return 0;
}
if (args.Length == 3 && args[0] == "--read")
{
    var disc = new Spyro2Disc(args[1], false);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        var list = Spyro2ObjectiveExe.Read(disc.WadEntry(level.OverlayEntry), Spyro2Overlay.Parse(level, Spyro2Levels.ReadOverlay(new Spyro2Disc(args[2]), level)).UpdateReturn);
        Console.WriteLine($"{level.Name}: {(list.Count == 0 ? "no program" : $"program with {list.Count} objectives")}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--counts")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        var data = Spyro2LevelData.Read(disc, level);
        int remembered = data.Objects.Count(o => o.Index < 256 && o.Record[0x3B] == 125), others = data.Objects.Count(o => o.Index < 256 && o.Record[0x3B] != 125);
        Console.WriteLine($"{level.Index,2} {level.Name,-18} objects {data.Objects.Count,4}  below 256: remembered {remembered,3}, others {others,3}");
    }
    return 0;
}
if (args.Length == 3 && args[0] == "--vram-users")
{
    // Which terrain pictures and palettes of a level read rows 470-511 of its texture memory (x by the level's half).
    var disc = new Spyro2Disc(args[1]);
    var data = Spyro2LevelData.Read(disc, Spyro2Levels.Find(args[2]));
    for (int t = 0; t < data.Textures.Count; t++)
        for (int k = 0; k < data.Textures[t].Quads.Count; k++)
        {
            var q = data.Textures[t].Quads[k];
            int depth = q.Depth, div = depth == 8 ? 2 : depth == 4 ? 4 : 1;
            int px = (q.Page & 15) * 64 - 512, py = (q.Page >> 4 & 1) * 256;
            int cx = (q.Clut & 0x3F) * 16 - 512, cy = q.Clut >> 6 & 0x1FF;
            bool pic = py + q.Bottom + 1 >= 470, pal = cy + 16 >= 470;
            if (pic || pal) Console.WriteLine($"texture {t} quad {k} depth {depth}: picture x {px + q.Left / div}-{px + (q.Right + 1) / div} y {py + q.Top}-{py + q.Bottom + 1}; palette x {cx} y {cy}");
        }
    return 0;
}
if (args.Length >= 3 && args[0] == "--space")
{
    // A level's texture half as the import sees it, 4x4 cells from row FROM (default 384): '#' read by its terrain or
    // models, 'd' data nobody known reads, 'o' marked and data, '.' free.
    var disc = new Spyro2Disc(args[1]);
    if (args[2] == "all")
    {
        foreach (var each in Spyro2Levels.Read(disc))
        {
            var room = LabSpace(disc, each);
            Console.WriteLine($"{each.Index,2} {each.Name,-18} free {room.FreeHalfwords,7:N0}  32x32 room {(room.Find(32, 32, 64, 16) is { } at ? $"at {at.X},{at.Y}" : "none")}");
        }
        return 0;
    }
    var level = Spyro2Levels.Find(args[2]);
    var space = LabSpace(disc, level);
    int from = args.Length > 3 ? int.Parse(args[3]) : 384;
    for (int y = from; y < 512; y += 4)
    {
        var line = new System.Text.StringBuilder($"{y,3} ");
        for (int x = 0; x < 512; x += 4)
        {
            bool used = false, data = false;
            for (int yy = y; yy < y + 4; yy++) for (int xx = x; xx < x + 4; xx++) { used |= !space.Free(xx, yy, 1, 1) && space.Texel(xx, yy) == 0; data |= space.Texel(xx, yy) != 0; }
            bool marked = false;
            for (int yy = y; yy < y + 4; yy++) for (int xx = x; xx < x + 4; xx++) marked |= space.IsMarked(xx, yy);
            line.Append(marked ? (data ? 'o' : '#') : data ? 'd' : '.');
        }
        Console.WriteLine(line);
    }
    return 0;
}
if (args.Length == 1 && args[0] == "--program")
{
    var (words, labels) = Spyro2ObjectiveExe.Program([], Spyro2ObjectiveExe.TestBase);
    Console.WriteLine($"{words.Length * 4} bytes (at the test address)");
    foreach (var (k, v) in labels.OrderBy(kv => kv.Value)) Console.WriteLine($"  {v:X8} {k}");
    return 0;
}
Console.WriteLine("usage: see Program.cs");
return 1;

static Spyro2TextureSpace LabSpace(Spyro2Disc disc, Spyro2Level level)
{
    byte[] entry = Spyro2Levels.ReadEntry(disc, level);
    var subs = Spyro2LevelData.Subfile(entry, level.Name);
    byte[] vram = entry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
    var space = new Spyro2TextureSpace(vram);
    foreach (var t in Spyro2LevelData.Parse(level, entry).Textures) space.MarkTerrain(t);
    var regs = Spyro2Models.Registered(entry);
    int modelEnd = regs.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).DefaultIfEmpty(-1).First();
    foreach (var r in regs.Where(r => r.Slot > 0 && r.Class != 0))
    {
        int next = regs.Where(x => x.EntryOffset > r.EntryOffset).Select(x => x.EntryOffset).DefaultIfEmpty(modelEnd).Min();
        byte[] model = entry.AsSpan(r.EntryOffset, next - r.EntryOffset).ToArray();
        space.MarkModel(model); Spyro2PaletteStacks.MarkModel(space, model);
    }
    return space;
}
