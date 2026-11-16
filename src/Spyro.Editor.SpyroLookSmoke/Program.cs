// Spyro's look (Spyro 2's Spyro drawn in Spyro the Dragon): checks and manual tools.
//   (no arguments)                      source-free checks
//   --source USA.bin                    the executable hook and a level's install on the original game (read only)
//   --spyro2 SPYRO2.bin                 manual: his model read from the user's Spyro 2 disc and packaged
//   --build IMAGE USA SPYRO2 WORKSPACE OUT [--8mb] [--start LEVEL]   manual: Create BIN's game-settings step with the look
//   --room / --vram IMAGE WORKSPACE      research: each level's free memory / free texture memory
//   --template USA.bin                  research: Dark Hollow's basket object row (the puppet's template)
//   --package SPYRO2.bin [out folder]   research: Spyro 2's Spyro as a Spyro the Dragon package (stats, files)
using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Universal;

if (args.Length >= 2 && args[0] == "--template")
{
    var disc = UniversalDiscImage.Read(args[1]);
    var data = new UniversalLevelData(disc.EntryBytes(14));
    for (int i = 0; i < data.Scene().RowCount; i++)
    {
        byte[] row = data.Row(i);
        if (BinaryPrimitives.ReadUInt16LittleEndian(row.AsSpan(0x36)) == UniversalCrashBoxes.BasketClass)
        {
            Console.WriteLine($"row {i}: {Convert.ToHexString(row)}");
            return 0;
        }
    }
    Console.WriteLine("no basket");
    return 1;
}
if (args.Length >= 5 && args[0] == "--build")
{
    // manual: the game-settings step of Create BIN on an image (Hover on, Spyro's look Spyro 2), as the app runs it:
    //   --build IMAGE ORIGINAL_USA SPYRO2 WORKSPACE(catalog) OUT [--8mb]
    string image = args[1], usa = args[2], spyro2 = args[3], workspace = args[4], output = args[5];
    bool eight = args.Contains("--8mb");
    var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(workspace);
    using var ram = GameRam.Use(eight ? GameMemoryMode.Emulator8MB : GameMemoryMode.PlayStation2MB);
    using var hover = NativeHover.Use(true);
    using var look = NativeSpyroLook.Use(SpyroLook.Spyro2, spyro2);
    var disc = UniversalDiscImage.Read(image);
    byte[] exe = disc.Exe.ToArray();
    NativeHover.ApplyForExport(exe);
    int startAt = Array.IndexOf(args, "--start");
    if (startAt > 0) NativeClearedRetailBinding.ApplyNewGameStart(UniversalDiscImage.Read(usa).Exe, exe, int.Parse(args[startAt + 1]));
    Dictionary<int, byte[]> replacements = [];
    await NativeHoverFlap.ApplyForExportAsync(usa, replacements, disc.EntryBytes, exe, catalog.Levels);
    await NativeSpyroLook.ApplyForExportAsync(usa, replacements, disc.EntryBytes, exe, catalog.Levels);
    byte[] Entry(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : disc.EntryBytes(entry);
    if (GameRam.Extended) NativeExtendedRam.ApplyForExport(exe, Entry, catalog.Levels, UniversalDiscImage.Read(usa));
    byte[] wad = replacements.Count == 0 ? disc.Wad.ToArray() : disc.RebuildWad(replacements);
    disc.WriteImage(output, wad, exe);
    File.WriteAllText(Path.ChangeExtension(output, ".cue"), $"FILE \"{Path.GetFileName(output)}\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
    Console.WriteLine("look costs: " + string.Join(", ", NativeSpyroLook.CurrentCosts.Select(c => $"{c.Level} {c.Bytes:N0}")));
    foreach (var (name, inst) in NativeSpyroLook.CurrentInstalls)
        Console.WriteLine($"  {name}: entry 0x{inst.Addresses.Entry:X8} draw 0x{inst.Addresses.Draw:X8} data 0x{inst.Addresses.Data:X8} package 0x{inst.Addresses.Package:X8} swim mode 0x{inst.Addresses.SwimMode:X8} animations {string.Join(",", inst.Animations)} left {inst.BytesLeft:N0}");
    Console.WriteLine("without the look: " + string.Join(", ", NativeSpyroLook.CurrentLevelsWithout));
    foreach (var r in NativeSpyroLook.CurrentReasons) Console.WriteLine("  " + r);
    Console.WriteLine("painted, without pictures: " + string.Join(", ", NativeSpyroLook.CurrentPlainLevels));
    Console.WriteLine("without the flap: " + string.Join(", ", NativeHover.CurrentLevelsWithoutFlap));
    return 0;
}
if (args.Length >= 3 && args[0] == "--vram")
{
    // research: each level's free texture memory by the ownership scan (bytes; free halfword columns per row band)
    var disc = UniversalDiscImage.Read(args[1]);
    var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(args[2]);
    foreach (var level in catalog.Levels)
    {
        if (level.SourceWadEntry < 1) continue;
        var prot = NativeSpyroLook.ProtectedVram(args[1], level, disc.EntryBytes(level.SourceWadEntry));
        var alloc = new UniversalVramAllocator(prot);
        var used = new bool[0x80000];
        foreach (var (o, l) in prot) for (long i = o; i < Math.Min(0x80000, o + l); i++) used[i] = true;
        // free 16-halfword-wide (32-byte) columns of 32 rows, per page
        int tiles = 0;
        for (int y = 0; y + 32 <= 512; y += 32)
            for (int x = 0; x < 1024; x += 16)
            {
                bool free = true;
                for (int r = 0; r < 32 && free; r++) for (int b = 0; b < 16; b++) if (used[(y + r) * 1024 + x + b]) { free = false; break; }
                if (free) tiles++;
            }
        Console.WriteLine($"{level.LevelId,3} {level.DisplayName,-20} free {alloc.FreeBytes,8:N0} bytes, free 8x32 tiles {tiles}");
    }
    return 0;
}
if (args.Length >= 3 && args[0] == "--room")
{
    // research: each level's free memory (2 MB and 8 MB layouts) in an image, by the level catalog of a workspace
    var disc = UniversalDiscImage.Read(args[1]);
    var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(args[2]);
    foreach (var level in catalog.Levels)
    {
        if (level.SourceWadEntry < 1) continue;
        var data = new UniversalLevelData(disc.EntryBytes(level.SourceWadEntry));
        uint copy = new UniversalOverlay(disc.EntryBytes(level.SourceWadEntry - 1), UniversalExeBindings.Read(disc.Exe, level.LevelId)).CopyBuffer;
        long two, eight;
        using (GameRam.Use(GameMemoryMode.PlayStation2MB)) two = -GameRam.Shortfall(data, copy);
        using (GameRam.Use(GameMemoryMode.Emulator8MB)) eight = -GameRam.Shortfall(data, copy);
        Console.WriteLine($"{level.LevelId,3} {level.DisplayName,-22} free 2MB {two,9:N0}  8MB {eight,9:N0}");
    }
    return 0;
}
if (args.Length >= 2 && args[0] == "--package")
{
    var disc = new Spyro2Disc(args[1]);
    var model = Spyro2SpyroModel.Read(disc, Spyro2SpyroModel.SwimmingLevel);
    Console.WriteLine($"faces {model.Faces.Count} (triangles {model.Faces.Count(f => f.Vertices.Length == 3)}), animations {string.Join(",", model.Available)}");
    Spyro2SpyroModel.Pick[] picks = [new(Spyro2SpyroModel.SurfaceIdle), new(Spyro2SpyroModel.SurfaceSwim), new(Spyro2SpyroModel.Dive),
        new(Spyro2SpyroModel.UnderwaterIdle), new(Spyro2SpyroModel.Dash), new(Spyro2SpyroModel.Hover)];
    foreach (var p in picks) Console.WriteLine($"  animation {p.Id}: {model.Frames(p.Id).Count} frames");
    var result = model.Package(picks);
    Console.WriteLine($"package {result.Package.Length:N0} bytes, vertices {result.VertexCount}, triangles {result.FaceCount}, scale shift {result.ScaleShift}, " +
        $"frames {string.Join(",", result.FrameCounts)}, height {result.Height}, depth {string.Join(",", result.DepthShifts)}");
    {
        var alloc = new UniversalVramAllocator([]);
        int before = alloc.FreeBytes;
        byte[] copy = result.Package.ToArray(); byte[] dest = new byte[0x80000];
        var report = UniversalAssetImport.ImportTextures(copy, result.Vram, dest, alloc);
        Console.WriteLine($"texture memory taken {before - alloc.FreeBytes:N0} bytes; {report}");
    }
    if (args.Length > 2)
    {
        Directory.CreateDirectory(args[2]);
        File.WriteAllBytes(Path.Combine(args[2], "spyro2-package.bin"), result.Package);
        File.WriteAllBytes(Path.Combine(args[2], "spyro2-sheet.bin"), result.Vram);
    }
    return 0;
}
if (args.Length >= 2 && args[0] == "--source") return Checks.Source(args[1]);
if (args.Length >= 2 && args[0] == "--spyro2") return Checks.Spyro2(args[1]);
return Checks.Free();
