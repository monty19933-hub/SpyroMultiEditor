using Spyro.Editor.Core.Spyro2;

// Spyro 2: Ripto's Rage! ground (terrain) writer checks.
//   --source-free             the codec and writer on synthetic levels (no disc)
//   --disc SPYRO2.bin         every level's terrain round-trips byte for byte; sample edits on every level are written,
//                             read back and checked (manual: needs the user's disc)
//   --build SPYRO2.bin edits.json out.bin [--any-gems]   a playable image (for the emulator)
//   --faces SPYRO2.bin level x y radius                    near faces around a point (editor units), for research
//   --edit SPYRO2.bin edits.json level OP ...              adds ground edits to an edits file (emulator tests):
//        raise|lower|smooth|flatten x y z radius strength; paint x y z radius texture; ground x y z radius water|sink|deadly|hot|ice|solid
static int Fail(string message) { Console.WriteLine("FAILED: " + message); return 1; }

if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
if (args.Length == 2 && args[0] == "--disc") return Disc.Run(args[1]);
if (args.Length is 4 or 5 && args[0] == "--build")
{
    var edits = Spyro2Edits.Read(args[2]);
    var result = Spyro2Export.Build(args[1], edits, args[3], new Spyro2ExportOptions { AllowGemTotalChange = args.Length == 5 && args[4] == "--any-gems" });
    foreach (var l in result.Levels)
        Console.WriteLine($"{l.Level.Name}: memory +{l.MemoryGrowth} of {l.MemoryRoom}, entry {l.ReleaseEntryBytes} -> {l.EntryBytes}");
    Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors), WAD {result.ReleaseWadBytes} -> {result.WadBytes}");
    return 0;
}
if (args.Length >= 5 && args[0] == "--edit") return Disc.Edit(args[1], args[2], args[3], args[4], [.. args.Skip(5)]);
if (args.Length == 4 && args[0] == "--pictures")
{
    // --pictures SPYRO2.bin level folder: the level's textures as 64x64 PNGs (as the view shows them)
    var r = Spyro2Scene.Build(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]), args[3]);
    Console.WriteLine(string.Join("\n", r.Report));
    // and a sheet of them all, 8 to a row, texture n at column n % 8, row n / 8
    int n = r.Data.Textures.Count, rows = (n + 7) / 8, w = 8 * 68, h = rows * 68;
    var sheet = new Spyro.Editor.Core.Editing.Rgba32[w * h];
    for (int t = 0; t < n; t++)
    {
        var pic = r.Data.Picture(t);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) sheet[(t / 8 * 68 + y) * w + t % 8 * 68 + x] = pic[y * 64 + x];
    }
    await Spyro.Editor.Core.Editing.TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(args[3], "sheet.png"), w, h, sheet);
    return 0;
}
if (args.Length == 9 && args[0] == "--view")
    // --view SPYRO2.bin edits.json level x y radius out.png heading(-1: from above): the editor's view of a level's
    // ground with the edits applied, around a point
    return await View.RunAsync(args[1], args[2], args[3], float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6]), args[7], int.Parse(args[8]));
if (args.Length == 6 && args[0] == "--faces") return Disc.Faces(args[1], args[2], float.Parse(args[3]), float.Parse(args[4]), float.Parse(args[5]));
return Fail("usage: --source-free | --disc SPYRO2.bin | --build SPYRO2.bin edits.json out.bin | --faces SPYRO2.bin level x y radius");
